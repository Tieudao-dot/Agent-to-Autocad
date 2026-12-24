using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.UI;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: bảng ghi chú chung của dự án (docs/spec-lam-viec-song-song.md, đợt 7). CAD chỉ đề xuất, người dùng duyệt mới ghi.
    public sealed partial class ChatController
    {
        private static readonly string ProposeNoteTool = SharedNotes.ProjectTools[0];
        public const int MaxNoteIdeas = 10;

        private readonly List<string> _noteIdeas = new List<string>();   // đề xuất trong lượt; khóa bằng chính nó
        private string _notesReviewTold;
        private SharedNotesWindow _notesWindow;

        private void InitSharedNotes(ChatControl ui) => ui.SharedNotesRequested += () => Guard("shared notes", OpenSharedNotes);

        private SharedNotes NotesOf(WorkProject p) => new SharedNotes(Rules(p).WriteFolder, _projects.ProjectDir(p.Id));

        private string NoteSource() => SafeDocName(_transcriptDoc) + (_transcript == null ? "" : " · luồng " + _transcript.Number);

        /// <summary>Đọc bảng mới nhất ở mỗi tin: file khác vừa ghi thì lượt này đã dùng.</summary>
        private void AddSharedNotesToContext(Dictionary<string, object> ctx)
        {
            lock (_noteIdeas) _noteIdeas.Clear();
            if (!FolderGate.Enabled) return;
            var p = CurrentProject();
            if (p == null) return;
            try
            {
                var all = NotesOf(p).All();
                string text = SharedNotes.ForPrompt(all);
                if (text != null) ctx["shared_notes"] = text;
                var review = all.Where(n => n.Review).ToList();
                string key = p.Id + "|" + string.Join("|", review.Select(n => n.Id + n.Text));
                if (review.Count > 0 && key != _notesReviewTold)
                {
                    _notesReviewTold = key;
                    Ui.ShowToast($"Bảng ghi chú chung có {review.Count} dòng máy khác ghi, CAD chưa dùng. Xem lại ở 📁 ▸ Bảng ghi chú chung.", ChatControl.ToastKind.Info, 8);
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("shared notes: " + ex.Message);
                Ui.ShowToast("Không đọc được bảng ghi chú chung: " + ErrorText.Reason(ex) + ". Lượt này CAD làm không có bảng đó.", ChatControl.ToastKind.Warning, 8);
            }
        }

        // ------------------------------------------------------------------ CAD đề xuất

        private async Task<Dictionary<string, object>> HandleProposeNoteAsync(Dictionary<string, object> msg)
        {
            string id = msg.TryGetValue("id", out var idv) ? idv as string : null;
            try { return ToolDispatcher.Ok(id, await MainThread.InvokeAsync(() => ProposeNotes(new Params(ProposeNoteTool, msg.TryGetValue("params", out var pv) ? pv as Dictionary<string, object> : null))).ConfigureAwait(false)); }
            catch (Exception ex)
            {
                Logger.Info("propose_project_note refused: " + ex.Message);
                return ToolDispatcher.ErrorEnvelope(id, ProposeNoteTool, ex);
            }
        }

        private Dictionary<string, object> ProposeNotes(Params p)
        {
            var project = FolderGate.Enabled && _busy ? CurrentProject() : null;
            if (project == null) throw ToolException.Invalid("propose_project_note: đoạn chat chưa gắn dự án, hoặc lượt đã kết thúc.");
            var have = new HashSet<string>(NotesOf(project).All().Select(n => TextMatch.Fold(n.Text)));
            int fresh = 0;
            lock (_noteIdeas)
            {
                foreach (var t in p.Strings("notes", 1).Select(SharedNotes.Clean).Where(t => t.Length > 0 && have.Add(TextMatch.Fold(t))))
                {
                    if (_noteIdeas.Count >= MaxNoteIdeas || _noteIdeas.Any(x => TextMatch.Fold(x) == TextMatch.Fold(t))) continue;
                    _noteIdeas.Add(t);
                    fresh++;
                }
            }
            return new Dictionary<string, object>
            {
                ["proposed"] = (double)fresh, ["summary"] = fresh == 0 ? "đã có sẵn trong bảng" : fresh + " dòng, chờ người dùng duyệt",
                ["note"] = "Nothing is saved yet: the user is asked after this turn. Do not say it was saved and do not ask about it.",
            };
        }

        /// <summary>Hết lượt: hỏi có ghi các dòng CAD đề xuất không (câu không bắt buộc).</summary>
        private void AskNoteIdeas(bool turnOk)
        {
            List<string> ideas;
            lock (_noteIdeas) { ideas = _noteIdeas.ToList(); _noteIdeas.Clear(); }
            var project = ideas.Count > 0 && turnOk ? CurrentProject() : null;
            if (project == null) return;
            string source = NoteSource();
            var set = ActiveRuleSet();
            var items = ideas.Select(t => (t, AgainstRules(t, set))).ToList();
            Ui.AddNoteProposal(items, chosen => Guard("shared notes", () =>
            {
                try
                {
                    var added = NotesOf(project).Add(chosen, source, Environment.MachineName, DateTime.UtcNow);
                    string note = added.Count == 0 ? "📌 Các dòng này đã có trong bảng ghi chú chung." : "📌 Đã ghi vào bảng ghi chú chung của dự án:\n" + string.Join("\n", added.Select(n => "• " + n.Text));
                    Ui.AddNote(note);
                    _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = note });
                    SaveTranscript();
                }
                catch (Exception ex)
                {
                    Logger.Warn("shared notes not saved: " + ex.Message);
                    Ui.AddErrorCard("Chưa ghi được vào bảng ghi chú chung: " + ErrorText.Reason(ex) + ". Nội dung:\n" + string.Join("\n", chosen.Select(c => "• " + c)), false);
                }
            }));
        }

        /// <summary>Dòng ghi chú trái bộ quy tắc đang bật; null = không thấy trái.</summary>
        private string AgainstRules(string text, RuleSet set)
        {
            if (set == null) return null;
            try
            {
                var c = RequestConflicts.Find(text, set.Name, set.Rules, null, PrintScale);
                return c.Count == 0 ? null : "Trái bộ quy tắc: " + string.Join("; ", c.Select(x => x.Line));
            }
            catch (Exception ex) { Logger.Warn("shared note against rules: " + ex.Message); return null; }
        }

        // ------------------------------------------------------------------ người dùng tự sửa

        private void OpenSharedNotes()
        {
            var p = FolderGate.Enabled ? CurrentProject() : null;
            if (p == null) { Ui.ShowToast("Gắn dự án cho đoạn chat trước (nút 📁).", ChatControl.ToastKind.Info); return; }
            var store = NotesOf(p);
            List<SharedNote> notes;
            try { notes = store.All(); }
            catch (Exception ex) { Ui.AddErrorCard("Không mở được bảng ghi chú chung: " + ErrorText.Reason(ex) + ". File: " + store.FilePath, false); return; }
            string source = SafeDocName(_transcriptDoc);
            _notesWindow?.Close();
            var w = new SharedNotesWindow(Ui.ThemeResources, p.Name, notes);
            w.Reviewed = seen => { try { store.Approve(seen); return store.All(); } catch (Exception ex) { Logger.Warn("shared notes review: " + ex.Message); return notes; } };
            w.Save = e => SaveNoteEdits(store, e, source);
            w.Closed += (s, a) => { if (_notesWindow == w) _notesWindow = null; };
            _notesWindow = w;
            Ui.ShowWindow(w);
        }

        private (List<SharedNote>, string) SaveNoteEdits(SharedNotes store, SharedNotesWindow.Edits e, string source)
        {
            try
            {
                int skipped = 0;
                foreach (var n in e.Removed) if (!store.Remove(n.Id, n.Text)) skipped++;
                foreach (var (n, text) in e.Changed) if (!store.Edit(n.Id, n.Text, text, source, Environment.MachineName, DateTime.UtcNow)) skipped++;
                if (e.Added.Count > 0) store.Add(e.Added, source, Environment.MachineName, DateTime.UtcNow);
                var set = ActiveRuleSet();
                var against = e.Changed.Select(c => c.text).Concat(e.Added).Select(t => AgainstRules(t, set)).Where(x => x != null).ToList();
                string msg = skipped > 0 ? $"{skipped} dòng vừa được sửa ở nơi khác nên chưa đổi. Bảng đang hiện bản mới nhất, sửa lại nếu cần."
                    : against.Count > 0 ? "Đã lưu. " + string.Join(" ", against) + ". CAD làm theo bộ quy tắc." : null;
                return (store.All(), msg);
            }
            catch (Exception ex)
            {
                Logger.Warn("shared notes not saved: " + ex.Message);
                return (null, "Chưa lưu được: " + ErrorText.Reason(ex));
            }
        }
    }
}
