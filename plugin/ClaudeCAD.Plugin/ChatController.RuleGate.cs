using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: kiểm cả bản vẽ theo bộ quy tắc trước khi báo xong (FB-15 đợt 1, docs/spec-kiem-tra-ban-ve.md).
    // Lượt có vẽ: verify_drawing kèm số vi phạm cho AI (không được nói "xong"); hết lượt kiểm lại, còn vi phạm thì hỏi bằng popup.
    // Người dùng chọn sửa → lượt 1 AI nêu cách sửa (khóa lệnh vẽ) → bấm Làm → lượt 2 sửa, tự kiểm lại tối đa 2 vòng.
    public sealed partial class ChatController
    {
        public const int MaxCheckEntities = 60000;

        private sealed class RuleFix
        {
            public List<RuleFinding> Targets;
            /// <summary>false = đang nêu cách sửa, true = đã đồng ý, đang sửa.</summary>
            public bool Apply;
            /// <summary>Lượt nêu cách sửa đầu tiên: mọi lệnh vẽ bị từ chối.</summary>
            public bool Lock;
        }

        private readonly UndoLedger _undos = new UndoLedger();
        private int _undosRunning;               // số lệnh U còn phải chạy của lần hoàn tác này
        private RuleFix _fixNext;                // gắn vào tin sắp gửi
        private volatile RuleFix _fixTurn;       // của lượt đang chạy
        private RuleFix _fixProposed;            // đã nêu cách sửa, chờ trả lời
        private bool _turnPlanned;               // lượt này có thẻ kế hoạch
        private bool _fixDiscuss;                // người dùng đang sửa cách sửa / trả lời câu hỏi về nó

        private void InitRuleGate(ChatControl ui)
        {
            ui.ObjectMatchRequested += () => Guard("object match", EditObjectMatch);
            ui.RuleMarksClearRequested += () => Guard("rule marks", ClearRuleMarks);
            Undo.Started += doc => Quiet("old rule marks", () => RuleMarker.Replace(doc, new List<RuleGate.Mark>()));   // trong nhóm hoàn tác của lượt
        }

        // ------------------------------------------------------------------ đọc + đo

        /// <summary>Luồng chính AutoCAD. handles = null → cả Model, trong block, trong nền và các trang in.</summary>
        private DrawingRead ReadShapes(Document doc, List<string> handles)
        {
            if (_places.Count > 20000) _places.Clear();   // chỗ của các lần kiểm cũ
            return DrawingReader.Read(doc, handles, MaxCheckEntities);
        }

        /// <summary>Chỗ của các đối tượng không phóng tới bằng handle được (trong block, trong nền, trên trang in), từ các lần kiểm của bản vẽ này.</summary>
        private readonly Dictionary<string, VShape> _places = new Dictionary<string, VShape>(StringComparer.OrdinalIgnoreCase);

        private void RememberPlaces(DrawingRead read, IEnumerable<string> handles)
        {
            var want = new HashSet<string>(handles, StringComparer.OrdinalIgnoreCase);
            foreach (var s in read.Shapes) if ((s.Parent != null || s.Layout != null) && s.Handle != null && want.Contains(s.Handle)) _places[s.Handle] = s;
        }

        /// <summary>Luồng nền: khoảng thông thủy là O(n²), AutoCAD không đứng.</summary>
        private static RuleCheckReport Measure(DrawingRead read, RuleSet set, double? scale, List<string> absent)
        {
            var rep = RuleCheck.Run(read.Shapes, set.Rules, read.MmPerUnit, scale, set.Objects, absent);
            if (read.Total > read.Shapes.Count) rep.Notes.Add($"Chỉ kiểm được {read.Shapes.Count:#,0} / {read.Total:#,0} đối tượng (đọc phần vẽ trực tiếp trước, rồi trong block, rồi bản vẽ nền). Phần còn lại chưa kiểm: chọn từng vùng rồi bấm Kiểm tra bản vẽ.");
            foreach (var n in read.Notes) rep.Notes.Add(n);
            if (read.NoUnits) rep.Notes.Add("Bản vẽ chưa đặt đơn vị (INSUNITS = 0): coi 1 đơn vị = 1 mm. Nếu bản vẽ vẽ theo mét / cm, gõ lệnh INSUNITS đặt 6 (m) / 5 (cm) rồi kiểm lại.");
            return rep;
        }

        /// <summary>Bộ quy tắc dùng để kiểm; null = không có gì để kiểm.</summary>
        private RuleSet RulesToCheck()
        {
            var set = WithAutoMaps(ActiveRuleSet());
            return set != null && set.Rules.Any(r => r.Enabled) ? set : null;
        }

        /// <summary>verify_drawing của lượt: thêm phần "rules" để AI biết còn vi phạm trước khi viết câu trả lời.</summary>
        private async Task<Dictionary<string, object>> AddRulesToVerify(Dictionary<string, object> msg, Dictionary<string, object> response)
        {
            try
            {
                if (_macroRunning || !(response.TryGetValue("ok", out var ok) && ok is bool b && b) || !(response["result"] is Dictionary<string, object> result)) return response;
                if (msg.TryGetValue("params", out var pv) && pv is Dictionary<string, object> pd && pd.TryGetValue("handles", out var hv) && hv is List<object> hl && hl.Count > 0) return response;
                var (set, read, turn, scale, absent) = await MainThread.InvokeAsync(() =>
                {
                    var changed = TurnChanges().Keys.ToList();
                    var s = changed.Count == 0 && !Undo.IsOpen ? null : RulesToCheck();
                    return (s, s == null ? null : ReadShapes(ResolveDocument(), null), changed, PrintScale, s == null ? null : AbsentIn(s));
                }).ConfigureAwait(false);
                if (set == null || read.Error != null) return response;
                var rep = await Task.Run(() => Measure(read, set, scale, absent)).ConfigureAwait(false);
                var fix = _fixTurn;
                result["rules"] = RuleGate.ForClaude(rep, set.Name, _transcript?.KeptViolations, fix?.Targets, turn, fix?.Apply == true, _turnAuto);
            }
            catch (Exception ex) { Logger.Warn("rules in verify: " + ex.Message); }   // lượt vẫn được kiểm lại lúc kết thúc
            return response;
        }

        // ------------------------------------------------------------------ hết lượt

        /// <summary>Hết lượt có vẽ: kiểm cả bản vẽ rồi mới báo xong (hoặc hỏi cách xử lý vi phạm).</summary>
        private void FinishTurn(ChatEntry a, bool drew, bool wrote, HashSet<string> handles, ChangeSummary changes, Document doc)
        {
            var fix = _fixTurn;
            _fixTurn = null;
            bool auto = _turnAuto;
            if (TakeHeldOutput(a, wrote, doc)) return;   // lượt dừng lại trước khi in / lưu: hỏi cậu
            var set = drew ? RulesToCheck() : null;
            if (set == null)
            {
                ShowTurnDone(a, wrote);
                if (drew && FolderGate.Enabled && CurrentProject() != null) Ui.SetToolStatus("Chưa kiểm theo quy tắc: chưa bật bộ quy tắc nào.");
                return;
            }
            int seq = _turnSeq, gen = _chatGen;
            var layers = changes?.Rows.Select(r => r.Layer).Distinct().ToList() ?? new List<string>();
            Ui.SetToolStatus("Đang kiểm bản vẽ theo bộ quy tắc…");
            BeginFinish();
            Check(doc, set, null, () => !_busy && seq == _turnSeq && gen == _chatGen, (read, rep) =>
            {
                EndFinish();
                Ui.SetToolStatus("");
                if (read.Error != null)
                {
                    Ui.AddNote("⚠ Chưa kiểm được bản vẽ theo quy tắc: " + read.Error + ". Bấm 📏 ▸ Kiểm tra bản vẽ để thử lại.", true);
                    ShowTurnDone(a, wrote);
                    return;
                }
                var open = rep.Violations.Where(v => !_transcript.KeptViolations.Contains(RuleGate.Key(v))).ToList();
                if (open.Count == 0) { ShowTurnDone(a, wrote, rep); return; }
                var mine = open.Where(v => RuleGate.FromTurn(v, handles, layers)).ToList();
                if (auto)
                {
                    // FB-24: không hỏi, chỉ liệt kê; muốn sửa / giữ thì bấm Xem vi phạm
                    string text = $"⚠ Đã xong, còn {open.Count} vi phạm quy tắc\n" + RuleCheck.Summary(rep, set.Name, "cả bản vẽ");
                    Ui.AddNote(text);
                    _transcript.Entries.Add(new ChatEntry { Role = "note", Text = text });
                    ShowTurnDone(a, wrote, rep, open, () => Guard("rule check", () =>
                    {
                        if (_busy || seq != _turnSeq || gen != _chatGen || doc.IsDisposed) { Ui.ShowToast("Bản vẽ hoặc đoạn chat đã đổi: bấm 📏 ▸ Kiểm tra bản vẽ để xem lại.", ChatControl.ToastKind.Info); return; }
                        AskViolations(doc, set, rep, read, "cả bản vẽ", $"Còn {open.Count} vi phạm quy tắc", Groups(("Do lượt này", mine), ("Đã có từ trước", open.Except(mine).ToList())), _ => { });
                    }));
                    return;
                }
                AskViolations(doc, set, rep, read, "cả bản vẽ",
                    fix?.Apply == true && RuleGate.StillOpen(open, fix.Targets, handles).Count > 0 ? $"Đã thử sửa, còn {open.Count} vi phạm quy tắc" : mine.Count > 0 ? $"Chưa xong: còn {open.Count} vi phạm quy tắc" : $"Bản vẽ có sẵn {open.Count} vi phạm quy tắc",
                    Groups(("Do lượt này", mine), ("Đã có từ trước", open.Except(mine).ToList())),
                    left => ShowTurnDone(a, wrote, rep, left));
            }, afterTurn: true);
        }

        /// <summary>Vi phạm nằm trong bản vẽ nền tách thành nhóm riêng: chỉ báo, không sửa.</summary>
        private static List<(string, List<RuleFinding>)> Groups(params (string header, List<RuleFinding> items)[] groups)
        {
            var res = groups.Select(g => (g.header, g.items.Where(f => !f.ReadOnly).ToList())).ToList();
            res.Add(("Trong bản vẽ nền: chỉ báo, không sửa ở đây", groups.SelectMany(g => g.items).Where(f => f.ReadOnly).ToList()));
            return res;
        }

        private void Check(Document doc, RuleSet set, List<string> handles, Func<bool> current, Action<DrawingRead, RuleCheckReport> done, bool afterTurn = false)
        {
            MainThread.Post(() => Guard("rule check", () =>
            {
                if (!current()) return;
                var read = ReadShapes(doc, handles);
                // vùng chọn: thiếu đối tượng là chuyện thường, không hỏi khớp
                if (read.Error != null || handles != null) Measured(doc, set, read, current, done);
                else MatchObjects(set, read, false, current, s => Measured(doc, s, read, current, done), afterTurn);
            }));
        }

        /// <param name="mark">false = không vẽ mây đỏ (vừa lưu xong: vẽ thêm là bản vẽ lại thành chưa lưu).</param>
        private void Measured(Document doc, RuleSet set, DrawingRead read, Func<bool> current, Action<DrawingRead, RuleCheckReport> done, bool mark = true)
        {
            var scale = PrintScale;
            var absent = AbsentIn(set);
            Task.Run(() =>
            {
                RuleCheckReport rep = null;
                if (read.Error == null)
                    try { rep = Measure(read, set, scale, absent); }
                    catch (Exception ex) { Logger.Error("rule check failed", ex); read.Error = ErrorText.Reason(ex); }
                MainThread.Post(() => Guard("rule check", () =>
                {
                    if (!current()) { Logger.Info("rule check dropped: the chat went on"); return; }
                    if (rep != null)
                    {
                        Logger.Info($"rule check: {read.Shapes.Count} object(s), {rep.Checked} measured, {rep.Violations.Count} violation(s), {rep.Unchecked.Count} unchecked");
                        RememberPlaces(read, rep.Violations.SelectMany(v => v.Handles));
                        if (mark && _transcript?.ReadOnly != true && RuleMarker.Replace(doc, RuleGate.Marks(rep.Violations, read.Shapes, read.MmPerUnit, scale))) _undos.AddMark();
                    }
                    done(read, rep);
                }));
            });
        }

        private void AskViolations(Document doc, RuleSet set, RuleCheckReport rep, DrawingRead read, string where, string title, List<(string, List<RuleFinding>)> groups, Action<List<RuleFinding>> kept)
        {
            string text = RuleCheck.Summary(rep, set.Name, where);
            int failed = rep.Violations.Select(v => v.Rule).Distinct().Count();
            var q = new ViolationAsk
            {
                Title = title, SetName = set.Name,
                Summary = $"Bộ \"{set.Name}\": {rep.Violations.Count + rep.Omitted} chỗ vi phạm ở {failed} quy tắc, {rep.Passed} chỗ đạt, {rep.Unchecked.Count} quy tắc không kiểm được · đã đọc {read.Shapes.Count} đối tượng.",
                ClearMarks = ClearRuleMarks,
            };
            q.Groups.AddRange(groups);
            if (rep.Unchecked.Count > 0) q.Extra.Add(new AskRow($"Không kiểm được ({rep.Unchecked.Count})", bold: true));
            q.Extra.AddRange(rep.Unchecked.Select(u => new AskRow($"• {RuleLogic.Describe(u.Key)}: {u.Value}", muted: true)));
            q.Extra.AddRange(rep.Notes.Distinct().Select(n => new AskRow(n, muted: true)));
            var all = q.All;
            _shownViolations = Keys(all);
            q.Fix = items => StartRuleFix(doc, set, items);
            q.Keep = () =>
            {
                if (_transcript == null) return;
                var keys = _transcript.KeptViolations;
                keys.AddRange(all.Select(RuleGate.Key).Where(k => !keys.Contains(k)));
                if (keys.Count > RuleGate.MaxKept) keys.RemoveRange(0, keys.Count - RuleGate.MaxKept);
                string note = $"Cậu chọn giữ nguyên {all.Count} vi phạm bộ quy tắc \"{set.Name}\":\n" + string.Join("\n", all.Take(20).Select(f => "• " + f.Message)) + (all.Count > 20 ? $"\n• … và {all.Count - 20} chỗ khác" : "");
                Ui.AddNote(note);
                _transcript.Entries.Add(new ChatEntry { Role = "note", Text = note });
                SaveTranscript();
                kept(all);
            };
            _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = title + "\n" + text });
            SaveTranscript();
            _trayAttention = "còn vi phạm quy tắc, chờ cậu chọn";
            Ui.AddViolations(q, text);
        }

        /// <summary>Nút "Kiểm tra bản vẽ": đối tượng đang chọn, hoặc cả không gian model nếu không chọn gì.</summary>
        private void CheckDrawing()
        {
            var set = ActiveRuleSet();
            if (set == null) { Ui.ShowToast("Chưa bật bộ quy tắc nào.", ChatControl.ToastKind.Info); return; }
            if (_busy) { Ui.ShowToast("CAD đang làm, chờ xong lượt rồi kiểm.", ChatControl.ToastKind.Info); return; }
            _turnAuto = false;   // cậu tự bấm kiểm: hỏi như thường
            MainThread.Post(() => Guard("rule check", () =>
            {
                List<string> picked = null;
                string where = "cả bản vẽ";
                var doc = AcApp.DocumentManager.MdiActiveDocument;
                try
                {
                    var sel = doc?.Editor.SelectImplied();
                    if (sel != null && sel.Status == PromptStatus.OK && sel.Value != null && sel.Value.Count > 0)
                    {
                        picked = sel.Value.GetObjectIds().Select(id => id.Handle.ToString()).ToList();
                        where = picked.Count + " đối tượng đang chọn";
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warn("rule check: selection: " + ex.Message);
                    where = "cả bản vẽ (không đọc được phần đang chọn)";
                }
                int seq = _turnSeq, gen = _chatGen;
                Check(doc, set, picked, () => !_busy && seq == _turnSeq && gen == _chatGen, (read, rep) =>
                {
                    if (read.Error != null) { Ui.ShowToast("Không đọc được bản vẽ để kiểm: " + read.Error, ChatControl.ToastKind.Warning); return; }
                    string text = RuleCheck.Summary(rep, set.Name, where);
                    if (rep.Violations.Count == 0)
                    {
                        Ui.AddRuleCheckResult(text, new List<string>(), new List<(string, List<string>)>(), null);
                        Ui.ShowDone(new DoneItem { Turn = true, Title = "Kiểm tra bản vẽ xong", Summary = text.Split('\n')[0].Replace("📏 ", ""), Rows = UncheckedRows(rep) });
                        return;
                    }
                    var kept = rep.Violations.Where(v => _transcript.KeptViolations.Contains(RuleGate.Key(v))).ToList();
                    AskViolations(doc, set, rep, read, where, $"Kiểm tra bản vẽ: {rep.Violations.Count + rep.Omitted} vi phạm",
                        Groups(("Vi phạm", rep.Violations.Except(kept).ToList()), ("Cậu đã chọn giữ nguyên trước đây", kept)), _ => { });
                });
            }));
        }

        private static List<AskRow> UncheckedRows(RuleCheckReport rep) =>
            rep.Unchecked.Select(u => new AskRow($"Không kiểm được: {RuleLogic.Describe(u.Key)}: {u.Value}", muted: true)).Concat(rep.Notes.Distinct().Select(n => new AskRow(n, muted: true))).ToList();

        // ------------------------------------------------------------------ sửa

        private bool StartRuleFix(Document doc, RuleSet set, List<RuleFinding> items)
        {
            if (_busy || _compacting) { Ui.ShowToast("CAD đang làm, chờ xong lượt rồi chọn.", ChatControl.ToastKind.Info); return false; }
            if (_transcript?.ReadOnly == true) { Ui.ShowToast("Đang bật Chỉ xem: tắt 🔒 rồi chọn sửa.", ChatControl.ToastKind.Info); return false; }
            if (!_ipc.IsConnected) { Ui.ShowToast("Chưa kết nối được với trợ lý, thử lại sau vài giây.", ChatControl.ToastKind.Warning); _sidecar.EnsureStarted(); return false; }
            if (AcApp.DocumentManager.MdiActiveDocument != doc) { Ui.ShowToast("Mở lại đúng bản vẽ vừa kiểm rồi chọn.", ChatControl.ToastKind.Info); return false; }
            var targets = items.Where(f => !f.ReadOnly).Take(RuleGate.MaxFixItems).ToList();
            string text = $"Sửa {targets.Count} vi phạm bộ quy tắc \"{set.Name}\"" + (items.Count > targets.Count ? $" (đợt đầu, còn {items.Count - targets.Count} chỗ làm sau)" : "") + ". Nêu cách sửa từng chỗ trước, tớ đồng ý rồi mới sửa:\n"
                + string.Join("\n", targets.Take(10).Select(f => "• " + f.Message)) + (targets.Count > 10 ? $"\n• … và {targets.Count - 10} chỗ khác" : "");
            SendWithFix(new RuleFix { Targets = targets, Lock = true }, () => Send(new ComposedMessage { Text = text }, false));
            return _busy;
        }

        private void SendWithFix(RuleFix fix, Action send)
        {
            _fixNext = fix;
            try { send(); }
            finally { _fixNext = null; }
        }

        /// <summary>Trả lời thẻ kế hoạch: nếu là cách sửa vi phạm thì tin "Làm" mang theo danh sách vi phạm.</summary>
        private void SendPlanGo()
        {
            var p = _fixProposed;
            SendWithFix(p == null ? null : new RuleFix { Targets = p.Targets, Apply = true }, () => Send(new ComposedMessage { Text = "Làm theo kế hoạch." }, false, null, "approved"));
        }

        private void AddRuleFixToContext(Dictionary<string, object> ctx)
        {
            var fix = _fixNext ?? (_fixDiscuss && _fixProposed != null ? new RuleFix { Targets = _fixProposed.Targets } : null);
            _fixProposed = null;
            _fixDiscuss = false;
            _fixTurn = fix;
            if (fix == null) return;
            ctx["rule_fix"] = new Dictionary<string, object> { ["phase"] = fix.Apply ? "apply" : "propose", ["items"] = fix.Targets.Select(f => (object)RuleGate.FixLine(f)).ToList() };
        }

        /// <summary>Hết lượt nêu cách sửa: nhớ lại để tin trả lời kế tiếp biết đang nói về cái gì.</summary>
        private void KeepProposedFix(bool plan)
        {
            var fix = _fixTurn;
            if (fix == null || fix.Apply || !_turnAsked) return;
            _fixTurn = null;
            _fixProposed = fix;
            _fixDiscuss = !plan;
        }

        private void ClearRuleMarks()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            MainThread.Post(() => Guard("rule marks", () =>
            {
                if (_busy) { Ui.ShowToast("CAD đang làm, chờ xong lượt rồi xóa đánh dấu.", ChatControl.ToastKind.Info); return; }
                if (RuleMarker.Replace(doc, new List<RuleGate.Mark>())) { _undos.AddMark(); Ui.ShowToast("Đã xóa đánh dấu vi phạm trên bản vẽ.", ChatControl.ToastKind.Success); }
                else Ui.ShowToast("Bản vẽ không có đánh dấu nào.", ChatControl.ToastKind.Info);
            }));
        }
    }
}
