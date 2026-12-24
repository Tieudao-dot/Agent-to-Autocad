using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Autodesk.AutoCAD.ApplicationServices;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.Ipc;
using ClaudeCAD.Plugin.Sidecar;
using ClaudeCAD.Plugin.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: settings / theme, skills (+ Add skill), "Sửa" a skill.
    public sealed partial class ChatController
    {
        // ================================================================= settings / theme (9, 14, 19)

        private void OnSettingsChanged(PaletteSettings s)
        {
            string oldModel = _settings.Model, oldEffort = _settings.Effort, oldTheme = _settings.Theme;
            _settings.Scale = s.Scale;
            _settings.Model = s.Model;
            _settings.Effort = s.Effort;
            _settings.Theme = s.Theme;
            _settings.Notify = s.Notify;
            _settings.FontSize = s.FontSize;
            _settings.VisualCheck = s.VisualCheck;
            _settings.PlanFirst = s.PlanFirst;
            _settings.AskCareful = s.AskCareful;
            _settings.Suggestions = s.Suggestions;
            _settings.Hotkey = s.Hotkey;
            PluginApp.HotkeyEnabled = s.Hotkey;
            _settings.Versions = s.Versions;
            _settings.SnapshotNextToDrawing = s.SnapshotNextToDrawing;
            History.NextToDrawing = s.SnapshotNextToDrawing;
            _settings.Save();
            if (oldModel != s.Model || oldEffort != s.Effort) SendOptions();
            if (oldTheme != s.Theme) ApplyTheme();
            _hub.SettingsChanged(this);
        }

        private void SendOptions()
        {
            // "default" = back to the sidecar's model / the model's default effort
            _ipc.Send(new Dictionary<string, object>
            {
                ["type"] = "set_options",
                ["model"] = string.IsNullOrEmpty(_settings.Model) ? "default" : _settings.Model,
                ["effort"] = string.IsNullOrEmpty(_settings.Effort) ? "default" : _settings.Effort,
            });
        }

        private void ApplyTheme()
        {
            // Colors and font come from AutoCAD's own palette theme; COLORTHEME (and our built-in set)
            // are the fallback when that API is not reachable.
            var acad = AcadTheme.Read();
            bool dark = _settings.Theme == "dark"
                || (_settings.Theme != "light" && (acad?.IsDark ?? Theme.AutoCadIsDark()));
            // AutoCAD's colors only fit the theme they came from; its font fits either way.
            var paint = acad == null || acad.IsDark == null || acad.IsDark == dark ? acad : acad.FontOnly();
            Ui.SetDark(dark, paint);
            StatusTray.OnThemeChanged();
        }

        private void OnSystemVariableChanged(object sender, Autodesk.AutoCAD.ApplicationServices.SystemVariableChangedEventArgs e) =>
            Quiet("system variable", () => OnSystemVariableChangedCore(sender, e));

        private void OnSystemVariableChangedCore(object sender, Autodesk.AutoCAD.ApplicationServices.SystemVariableChangedEventArgs e)
        {
            if (e.Name.Equals("COLORTHEME", StringComparison.OrdinalIgnoreCase) && _settings.Theme == "auto") ApplyTheme();
        }

        // ================================================================= skills (+ Add skill)

        /// <summary>Skill folder of the plugin (Contents\skills in the bundle, repo\skills in dev).</summary>
        private string SkillsRoot => PluginPaths.SkillsDirectory ?? Path.Combine(PluginPaths.DllDirectory, "skills");

        private static bool _skillsTidied;

        private void InitSkills()
        {
            _skillStore = new SkillStore(SkillsRoot);
            string pristineDir = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(SkillsRoot)) ?? "", SampleSkills.PristineFolderName);
            if (_skillsTidied) _skillStore.PristineDir = pristineDir;   // dọn dẹp một lần mỗi phiên: khung chat khác có thể đang mở bản sửa
            else try
            {
                _skillsTidied = true;
                // after an update: newer sample skills replace the installed ones the user never edited
                string pristine = pristineDir;
                var samples = _skillStore.RefreshSamples(pristine);
                _skillStore.PristineDir = pristine; // an edited Default skill is put back from here (its edit moves to <name>-sua)
                var cleaned = SkillEditSession.CleanWorkRoot(SkillEditRoot); // "Sửa" working copies older than 7 days
                if (cleaned > 0) Logger.Info($"old skill working copies removed: {cleaned}");
                var untouched = _skillStore.DiscardUntouchedCopies(); // "Sửa" opened and closed without a change
                if (untouched.Count > 0) Logger.Info("untouched skill copies removed: " + string.Join(", ", untouched));
                if (samples.Updated.Count > 0) Logger.Info("sample skills updated: " + string.Join(", ", samples.Updated));
                if (samples.Kept.Count > 0) Logger.Info("sample skills kept (edited by the user): " + string.Join(", ", samples.Kept));
            }
            catch (Exception ex)
            {
                Logger.Warn("sample skills not refreshed: " + ex.Message);
            }
            Ui.WordAvailable = WordInstalled();
            Ui.SkillEditMode = _settings.SkillEditMode;
            RefreshSkills();
            // v0.9.6: skills the owner assigns to this machine in the Google Sheet arrive with the status check
            Activation.Skills = _skillStore;
            Activation.SkillsPushed -= OnSkillsPushed;
            Activation.SkillsPushed += OnSkillsPushed;
            try
            {
                Directory.CreateDirectory(_skillStore.Root);
                // edits made with "Sửa" (or in Explorer) are picked up automatically
                _skillWatcher = new FileSystemWatcher(_skillStore.Root, "*.md") { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.DirectoryName };
                FileSystemEventHandler h = (s, e) => ScheduleSkillReload();
                _skillWatcher.Changed += h;
                _skillWatcher.Created += h;
                _skillWatcher.Deleted += h;
                _skillWatcher.Renamed += (s, e) => ScheduleSkillReload();
                _skillWatcher.EnableRaisingEvents = true;
            }
            catch (Exception ex)
            {
                Logger.Warn("skills watcher unavailable: " + ex.Message);
            }
        }

        private readonly object _skillDebounceLock = new object();
        private DateTime _quietSkillReloadUntil; // a pushed pack shows its own toast, not "Skill đã thay đổi"

        private void OnSkillsPushed(List<PackChange> changes)
        {
            if (changes.Count == 0) return;
            _quietSkillReloadUntil = DateTime.UtcNow.AddSeconds(10);
            var msg = SkillPackLogic.Summary(changes);
            Ui.Enqueue(() =>
            {
                if (_disposed) return;
                RefreshSkills();
                ReloadSkillsInAgent();
                if (msg == null) return;
                Ui.AddNote(msg);
                Ui.ShowToast(msg, ChatControl.ToastKind.Info, 10);
            });
        }

        /// <summary>
        /// File watcher events come on several threads at once: one timer, pushed back 1.5 s by every event,
        /// so one save = one reload (two unlocked timers both fired before: two toasts, two restarts).
        /// </summary>
        private bool _disposed;

        private void ScheduleSkillReload()
        {
            lock (_skillDebounceLock)
            {
                if (_disposed) return; // a watcher event still in flight while AutoCAD closes
                if (_skillDebounce == null)
                    _skillDebounce = new System.Threading.Timer(_ => Ui.Enqueue(() =>
                    {
                        RefreshSkills();
                        ReloadSkillsInAgent();
                        if (DateTime.UtcNow >= _quietSkillReloadUntil)
                            Ui.ShowToast("Skill đã thay đổi — CAD dùng bản mới từ tin nhắn tiếp theo.", ChatControl.ToastKind.Info);
                    }), null, System.Threading.Timeout.Infinite, System.Threading.Timeout.Infinite);
                try { _skillDebounce.Change(1500, System.Threading.Timeout.Infinite); }
                catch (ObjectDisposedException) { }
            }
        }

        private List<SkillInfo> _library = new List<SkillInfo>();

        /// <summary>Re-reads the library (skill folder) and shows it with the skills of the current chat.</summary>
        private List<SkillInfo> RefreshSkills()
        {
            _library = _skillStore?.Scan() ?? new List<SkillInfo>();
            SwitchChatToEditedCopies();
            Ui.SetSkills(_library, ChatSkills());
            return _library;
        }

        /// <summary>
        /// A Default / Admin skill the user edited lives on as a You copy (&lt;name&gt;-sua): the current chat moves from
        /// the original to the copy (never both — two standards that disagree). Other chats keep what they use.
        /// </summary>
        private void SwitchChatToEditedCopies()
        {
            var switches = _skillStore?.TakeSwitches();
            if (switches == null || switches.Count == 0 || _transcript == null) return;
            var list = ChatSkillChoice();
            var moved = new List<string>();
            foreach (var (copy, original) in switches)
            {
                if (!list.Contains(original)) continue;
                list = SkillSelection.Toggle(SkillSelection.Toggle(list, original, false), copy, true);
                moved.Add($"{original} → {copy}");
            }
            if (moved.Count == 0) return;
            RememberChatSkills(list);
            SaveTranscript();
            ReloadSkillsInAgent();
            Ui.AddNote("Đoạn chat này chuyển sang bản cậu sửa: " + string.Join(", ", moved) + " (bản gốc vẫn giữ nguyên trong thư viện).");
        }

        /// <summary>
        /// Skills of the current chat: its own list ("−" / "+"), else those of the most recent chat (first time:
        /// the skills the user had added and enabled before; never the shipped samples). Missing skills are dropped.
        /// </summary>
        private List<string> ChatSkills() => SkillSelection.ForChat(_transcript?.Skills, _settings.LastSkills, _library);

        /// <summary>
        /// The chat's choice as the user made it, before dropping skills that are missing or broken right now
        /// (a SKILL.md being edited must not fall out of the chat for good). Stored on send / − / + / import only,
        /// so a drawing without a chat of its own keeps following the most recent chat until it is used.
        /// </summary>
        private List<string> ChatSkillChoice() => SkillSelection.Choice(_transcript?.Skills, _settings.LastSkills, _library);

        /// <summary>The chat's skill list changed (or a message was sent): it is the "most recent chat" for new chats.</summary>
        private void RememberChatSkills(List<string> list)
        {
            if (_transcript != null) _transcript.Skills = list.ToList();
            if (_settings.LastSkills == null || !_settings.LastSkills.SequenceEqual(list))
            {
                _settings.LastSkills = list.ToList();
                _settings.Save();
            }
        }

        private void ReloadSkillsInAgent() => _ipc.Send(new Dictionary<string, object> { ["type"] = "reload_skills" });

        /// <summary>"+ Add skill": pick .md files (default: the plugin's skill folder), copy, register, report.</summary>
        private void AddSkill()
        {
            if (_skillStore == null) InitSkills();
            if (!_skillStore.IsWritable())
            {
                Ui.AddErrorCard($"Không ghi được vào thư mục skill của plugin ({_skillStore.Root}). Nếu cậu cài cho mọi người dùng (ProgramData), hãy cài lại cho riêng tài khoản của cậu bằng Setup.exe.", false);
                return;
            }
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Chọn file skill (.md hoặc Word .docx)",
                Filter = "Skill (*.md; *.docx)|*.md;*.docx|Skill Markdown (*.md)|*.md|Word (*.docx)|*.docx",
                Multiselect = true,
                InitialDirectory = _skillStore.Root,
            };
            if (dlg.ShowDialog() != true) return;
            ImportSkillFiles(dlg.FileNames);
        }

        /// <summary>Imports skill files (+ Add skill, or a draft Claude wrote): conflict prompt, status notes, reload.</summary>
        private void ImportSkillFiles(IEnumerable<string> files)
        {
            if (_skillStore == null) InitSkills();
            if (!_skillStore.IsWritable())
            {
                Ui.AddErrorCard($"Không ghi được vào thư mục skill của plugin ({_skillStore.Root}).", false);
                return;
            }
            if (_skillWatcher != null) _skillWatcher.EnableRaisingEvents = false; // our own copies are not "edits"
            var added = new List<string>();
            try
            {
                foreach (var file in files)
                {
                    // v0.9.8: a Word file becomes SKILL.md (DocxToMarkdown), then the same checks as a .md file
                    var ext = Path.GetExtension(file).ToLowerInvariant();
                    bool word = ext == ".docx" || ext == ".doc";
                    string wordMd = null, dropped = null;
                    if (word && !FromWord(file, out wordMd, out dropped)) continue;
                    var suggested = Path.GetFileNameWithoutExtension(file);
                    var r = word ? _skillStore.ImportText(wordMd, suggested, file, false) : _skillStore.Import(file, false);
                    if (r.Status == SkillImportStatus.Conflict)
                    {
                        var answer = System.Windows.MessageBox.Show(
                            $"Plugin đã có skill \"{r.Name}\".\n\nThay bằng nội dung của file:\n{file} ?",
                            "ClaudeCAD — skill đã tồn tại", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question);
                        if (answer != System.Windows.MessageBoxResult.Yes) { Ui.AddNote($"Giữ nguyên skill \"{r.Name}\" (không thay)."); continue; }
                        r = word ? _skillStore.ImportText(wordMd, suggested, file, true) : _skillStore.Import(file, true);
                    }
                    if (word && dropped != null && r.Status != SkillImportStatus.Invalid)
                        Ui.AddNote($"Skill \"{r.Name}\" lấy từ Word; phần bị bỏ khi chuyển: {dropped}.");
                    switch (r.Status)
                    {
                        case SkillImportStatus.Invalid:
                            Ui.AddErrorCard(r.Message + "\n\nFile skill cần bắt đầu bằng:\n---\nname: ten-skill\ndescription: Khi nào dùng skill, các từ khóa...\n---", false);
                            break;
                        default:
                            added.Add(r.Name);
                            Ui.AddNote("✓ " + r.Message + " Đã dùng trong đoạn chat này; CAD áp dụng từ tin nhắn tiếp theo (vẫn nhớ cuộc chat).");
                            if (r.Warning != null)
                                Ui.AddErrorCard($"Skill \"{r.Name}\": plugin không đọc được bảng chuẩn, nên chưa tự áp chuẩn và tự kiểm theo bảng này. {r.Warning}\n\nSửa bằng nút Sửa trong danh sách Skill (định dạng bảng: xem skill mẫu ve-kien-truc).", false);
                            break;
                    }
                }
            }
            finally
            {
                if (_skillWatcher != null) _skillWatcher.EnableRaisingEvents = true;
            }
            if (added.Count == 0) return;
            _library = _skillStore.Scan();
            // a skill added with "+ Add skill" is used in the current chat right away
            var list = ChatSkillChoice();
            foreach (var n in added) list = SkillSelection.Toggle(list, n, true);
            RememberChatSkills(list);
            SaveTranscript();
            RefreshSkills();
            ReloadSkillsInAgent();
        }

        /// <summary>
        /// A Word file → skill Markdown. Without its own frontmatter the user names and describes the skill in a
        /// dialog (Cancel = not added). False when it cannot be used (the reason is shown).
        /// </summary>
        private bool FromWord(string file, out string md, out string dropped)
        {
            md = null;
            dropped = null;
            var c = DocxToMarkdown.Convert(file);
            if (c.Error != null)
            {
                Ui.AddErrorCard($"Không thêm được \"{Path.GetFileName(file)}\": {c.Error}.", false);
                return false;
            }
            dropped = c.Dropped.Count > 0 ? string.Join("; ", c.Dropped) : null;
            if (c.HasFrontmatter) { md = c.Markdown; return true; }
            var suggestion = SkillStore.Slugify(Path.GetFileNameWithoutExtension(file));
            var dlg = new UI.SkillInfoDialog(file, suggestion, dropped);
            if (dlg.ShowDialog() != true)
            {
                Ui.AddNote($"Chưa thêm \"{Path.GetFileName(file)}\" (đã hủy).");
                return false;
            }
            md = SkillStore.WithFrontmatter(dlg.SkillName, dlg.Description, c.Markdown);
            return true;
        }

        /// <summary>"+" / "−" in the skill list: use the skill in this chat or not (the library keeps it).</summary>
        private void ToggleSkill(string name, bool use)
        {
            if (_transcript == null) { Ui.SetToolStatus("Mở một bản vẽ trước."); return; }
            var list = SkillSelection.Toggle(ChatSkillChoice(), name, use);
            RememberChatSkills(list);
            SaveTranscript();
            RefreshSkills();
            Ui.SetToolStatus(use
                ? $"Đoạn chat này dùng skill {name} từ tin nhắn tiếp theo."
                : $"Đoạn chat này không dùng skill {name} nữa (vẫn còn trong thư viện, bấm + để dùng lại).");
        }

        // ================================================================= "Sửa" a skill: app / Open with / Word (v0.9.8)

        private static string SkillEditRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudeCAD", "skill-edit");
        private readonly Dictionary<string, (SkillEditSession session, FileSystemWatcher watcher)> _edits =
            new Dictionary<string, (SkillEditSession, FileSystemWatcher)>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _editPromptOpen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static bool WordInstalled()
        {
            try { using (var k = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey("Word.Application")) return k != null; }
            catch { return false; }
        }

        private static SkillEditMode ParseEditMode(string m) =>
            m == "word" ? SkillEditMode.Word : m == "openwith" ? SkillEditMode.OpenWith : SkillEditMode.App;

        /// <summary>
        /// "Sửa" (mode null = as chosen last time) / "▾ ▸ …". A You skill in an app opens in place; anything else opens a
        /// working copy, and its saves come back through <see cref="OnSkillEditSaved"/>: You → written into the skill,
        /// Default / Admin → "Tạo skill mới từ skill gốc" (the original is never written).
        /// </summary>
        private void EditSkill(string name, string mode)
        {
            if (_skillStore == null) return;
            if (mode != null && mode != _settings.SkillEditMode)
            {
                _settings.SkillEditMode = mode;
                _settings.Save();
                Ui.SkillEditMode = mode;
                RefreshSkills();
            }
            var m = ParseEditMode(mode ?? _settings.SkillEditMode);
            if (m == SkillEditMode.Word && !WordInstalled())
            {
                Ui.SetToolStatus("Máy này chưa cài Microsoft Word — bấm ▾ ở nút Sửa để chọn cách mở khác.");
                return;
            }
            SkillEditSession session;
            try { session = SkillEditSession.Start(_skillStore, name, m, SkillEditRoot); }
            catch (Exception ex)
            {
                Ui.AddErrorCard($"Không mở được skill \"{name}\" để sửa: {ErrorText.Reason(ex)}", false);
                return;
            }
            if (!session.InPlace) WatchSkillEdit(session);
            var file = session.WorkFile;
            try
            {
                if (m == SkillEditMode.OpenWith)
                    Process.Start(new ProcessStartInfo("rundll32.exe", "shell32.dll,OpenAs_RunDLL " + file) { UseShellExecute = false });
                else if (m == SkillEditMode.Word)
                {
                    try { Process.Start(new ProcessStartInfo("winword.exe", "\"" + file + "\"") { UseShellExecute = true }); }
                    catch { Process.Start(new ProcessStartInfo(file) { UseShellExecute = true }); }
                }
                else Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
            }
            catch
            {
                if (m == SkillEditMode.Word) { Ui.AddErrorCard("Không mở được Word.", false); return; }
                Process.Start("notepad.exe", "\"" + file + "\""); // no .md editor associated
            }
            string how = m == SkillEditMode.Word ? "bằng Word" : m == SkillEditMode.OpenWith ? "bằng ứng dụng cậu chọn" : "";
            Ui.SetToolStatus(session.Target != null
                ? $"Đang mở {name} {how} — lưu file là xong, plugin tự nạp lại.".Replace("  ", " ")
                : $"Đang mở bản sao của {name} ({session.Label}) {how}. Bản gốc giữ nguyên; lưu xong plugin hỏi tên + mô tả để tạo skill mới.".Replace("  ", " "));
        }

        private void WatchSkillEdit(SkillEditSession session)
        {
            var dir = Path.GetDirectoryName(session.WorkFile);
            var fileName = Path.GetFileName(session.WorkFile);
            var w = new FileSystemWatcher(dir) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
            System.Threading.Timer debounce = null;
            void Poke(string changed)
            {
                if (!string.Equals(Path.GetFileName(changed), fileName, StringComparison.OrdinalIgnoreCase)) return;
                // Word saves through temp files and renames: wait until it is done
                if (debounce == null) debounce = new System.Threading.Timer(_ => Ui.Enqueue(() => Guard("skill edit saved", () => OnSkillEditSaved(session, 0))), null, 2000, System.Threading.Timeout.Infinite);
                else debounce.Change(2000, System.Threading.Timeout.Infinite);
            }
            w.Changed += (s, e) => Poke(e.FullPath);
            w.Created += (s, e) => Poke(e.FullPath);
            w.Renamed += (s, e) => Poke(e.FullPath);
            w.EnableRaisingEvents = true;
            _edits[session.WorkFile] = (session, w);
        }

        /// <summary>A working copy was saved: write it into the You skill, or offer "Tạo skill mới" for Default / Admin.</summary>
        private void OnSkillEditSaved(SkillEditSession session, int attempt)
        {
            if (_disposed || _skillStore == null) return;
            var r = session.Read();
            if (r.Error != null)
            {
                if (attempt < 3) // still being written (Word keeps the file busy for a moment)
                {
                    System.Threading.Tasks.Task.Delay(3000).ContinueWith(_ => Ui.Enqueue(() => Guard("skill edit saved", () => OnSkillEditSaved(session, attempt + 1))));
                    return;
                }
                Ui.AddErrorCard($"Không đọc được bản sửa của \"{session.Original}\": {r.Error}.", false);
                return;
            }
            if (!r.Changed) return;
            var extra = (r.Dropped != null ? $"\n\nPhần bị bỏ khi chuyển từ Word: {r.Dropped}." : "");
            if (session.Target != null)
            {
                if (r.Warning != null)
                {
                    var answer = System.Windows.MessageBox.Show(
                        $"Bản sửa của skill \"{session.Target}\" có lỗi:\n\n{r.Warning}\n\nPlugin không tự áp chuẩn theo phần bảng bị lỗi. Vẫn lưu?" + extra,
                        "ClaudeCAD — kiểm skill", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning);
                    if (answer != System.Windows.MessageBoxResult.Yes) { Ui.AddNote($"Chưa lưu bản sửa vào \"{session.Target}\" — sửa lại rồi lưu lần nữa."); return; }
                }
                try
                {
                    _quietSkillReloadUntil = DateTime.UtcNow.AddSeconds(10);
                    _skillStore.SaveBody(session.Target, r.Body);
                    session.Accept(r);
                }
                catch (Exception ex) { Ui.AddErrorCard($"Không lưu được vào skill \"{session.Target}\": {ErrorText.Reason(ex)}", false); return; }
                RefreshSkills();
                ReloadSkillsInAgent();
                Ui.AddNote($"✓ Đã lưu bản sửa vào skill \"{session.Target}\"; CAD dùng bản mới từ tin nhắn tiếp theo." + (r.Dropped != null ? $" Phần bị bỏ khi chuyển từ Word: {r.Dropped}." : ""));
                return;
            }
            if (!_editPromptOpen.Add(session.WorkFile)) return; // one popup at a time per working copy
            try
            {
                var notice = (r.Warning != null ? "Lưu ý: " + r.Warning + "." : null);
                if (r.Dropped != null) notice = (notice == null ? "" : notice + " ") + "Bỏ khi chuyển từ Word: " + r.Dropped + ".";
                var dlg = UI.SkillInfoDialog.ForEditedSkill(session.Original, session.Label, r.SuggestedName, r.SuggestedDescription, notice,
                    (n, d) =>
                    {
                        var why = SkillStore.CheckNewSkillInfo(n, d);
                        if (why != null) return why;
                        var slug = SkillStore.Slugify(n);
                        return _skillStore.Scan().Any(k => k.Name == slug) ? $"Thư viện đã có skill \"{slug}\": đặt tên khác." : null;
                    });
                if (dlg.ShowDialog() != true)
                {
                    Ui.AddNote($"Chưa tạo skill mới từ \"{session.Original}\". Bản sửa vẫn giữ: lưu lần nữa là plugin hỏi lại.");
                    return;
                }
                _quietSkillReloadUntil = DateTime.UtcNow.AddSeconds(10);
                var (made, error) = _skillStore.CreateEditedCopy(session.Original, dlg.SkillName, dlg.Description, r.Body);
                if (error != null) { Ui.AddErrorCard($"Chưa tạo được skill mới: {error}", false); return; }
                session.Target = made; // later saves of this copy go to the new skill
                session.Accept(r);
                RefreshSkills(); // the current chat moves from the original to the new skill
                ReloadSkillsInAgent();
                Ui.AddNote($"✓ Đã tạo skill \"{made}\" (nhãn You) từ \"{session.Original}\"; bản gốc giữ nguyên. Lưu tiếp trong cửa sổ đang mở là cập nhật vào \"{made}\".");
            }
            finally { _editPromptOpen.Remove(session.WorkFile); }
        }
    }
}
