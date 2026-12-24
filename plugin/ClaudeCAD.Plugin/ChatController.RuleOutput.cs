using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Autodesk.AutoCAD.ApplicationServices;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: kiểm theo bộ quy tắc khi in PDF / lưu bản vẽ (FB-15 đợt 3, docs/spec-kiem-tra-ban-ve.md 4.8).
    // CAD in / lưu hộ: dừng lại hỏi trước. Người dùng tự lưu / in: AutoCAD làm ngay như thường, plugin báo sau (chủ dự án chọn 23/12/2026).
    public sealed partial class ChatController
    {
        /// <summary>Lượt đang chạy định in / lưu mà bản vẽ còn vi phạm: lệnh nào.</summary>
        private volatile string _heldTool;
        private bool _outputGo;                  // tin sắp gửi: cậu đã chọn vẫn in / lưu
        private volatile bool _outputOk;         // lượt đang chạy
        private bool _changedSinceCheck = true;
        private string _shownViolations = "";

        private static readonly HashSet<string> SaveCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "QSAVE", "SAVE", "SAVEAS" };
        private static readonly HashSet<string> PlotCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "PLOT", "EXPORTPDF", "PUBLISH" };

        private static string Keys(IEnumerable<RuleFinding> f) => string.Join("\n", f.Select(RuleGate.Key).OrderBy(k => k, StringComparer.Ordinal));

        private List<RuleFinding> NotKept(RuleCheckReport rep) =>
            rep.Violations.Where(v => _transcript == null || !_transcript.KeptViolations.Contains(RuleGate.Key(v))).ToList();

        private void StartOutputGate()
        {
            _heldTool = null;
            _outputOk = _outputGo;
            _outputGo = false;
        }

        // ------------------------------------------------------------------ CAD in / lưu hộ

        /// <summary>Trước plot_pdf / save_drawing: còn vi phạm chưa được chọn giữ nguyên thì trả lời từ chối cho AI; null = cứ làm.</summary>
        private async Task<string> HoldOutput(string tool)
        {
            bool print = tool == "plot_pdf";
            if (_macroRunning || _outputOk || !_busy || (print && !PrintAsked)) return null;
            try
            {
                var (set, read, scale, absent) = await MainThread.InvokeAsync(() =>
                {
                    var s = RulesToCheck();
                    return (s, s == null ? null : ReadShapes(ResolveDocument(), null), PrintScale, s == null ? null : AbsentIn(s));
                }).ConfigureAwait(false);
                if (set == null || read.Error != null) return null;
                var rep = await Task.Run(() => Measure(read, set, scale, absent)).ConfigureAwait(false);
                int n = NotKept(rep).Count;
                if (n == 0) return null;
                if (_turnAuto)
                {
                    _outputDecision = new AutoDecision { Key = "output:" + tool, Problem = $"Bản vẽ còn {n} vi phạm bộ quy tắc lúc {(print ? "in" : "lưu")}", Choice = $"Vẫn {(print ? "in" : "lưu")} như cậu yêu cầu", Basis = "auto" };
                    return null;
                }
                _heldTool = tool;
                Logger.Info($"{tool} held: {n} rule violation(s)");
                return $"{tool}: chưa {(print ? "in" : "lưu")}, bản vẽ còn {n} vi phạm bộ quy tắc của dự án. Sau câu trả lời của bạn, khung chat hỏi người dùng có {(print ? "in" : "lưu")} không. " +
                    "End your turn now with one short sentence saying so: do not retry, do not fix the violations, do not call ask_user. If the user agrees you get a new message; then call the same tool again with the same parameters.";
            }
            catch (Exception ex) { Logger.Warn("rules before output: " + ex.Message); return null; }   // không kiểm được thì không cản việc in / lưu
        }

        /// <summary>Hết lượt đã dừng lại trước khi in / lưu: kiểm lại rồi hỏi. false = lượt này không có gì bị dừng.</summary>
        private bool TakeHeldOutput(ChatEntry a, bool wrote, Document doc)
        {
            string tool = _heldTool;
            _heldTool = null;
            var set = tool == null ? null : RulesToCheck();
            if (set == null) return false;
            bool print = tool == "plot_pdf";
            string verb = print ? "in" : "lưu";
            int seq = _turnSeq, gen = _chatGen;
            void Go()
            {
                if (_busy || _compacting) { Ui.ShowToast($"CAD đang làm, xong lượt thì nhắn \"{(print ? "in PDF" : "lưu bản vẽ")}\".", ChatControl.ToastKind.Info); return; }
                _outputGo = true;
                Send(new ComposedMessage { Text = print ? "Vẫn in PDF, giữ nguyên các vi phạm quy tắc." : "Vẫn lưu bản vẽ, giữ nguyên các vi phạm quy tắc." }, false);
                if (!_busy) _outputGo = false;   // chưa gửi được (mất kết nối, sai bản vẽ…): không để dành cho tin khác
            }
            void Cancelled() { Ui.AddNote(print ? "Chưa in PDF." : "Chưa lưu bản vẽ."); if (wrote) ShowTurnDone(a, wrote); }
            Ui.SetToolStatus("Đang kiểm bản vẽ theo bộ quy tắc…");
            BeginFinish();
            Check(doc, set, null, () => !_busy && seq == _turnSeq && gen == _chatGen, (read, rep) =>
            {
                EndFinish();
                Ui.SetToolStatus("");
                var open = rep == null ? new List<RuleFinding>() : NotKept(rep);
                if (open.Count == 0) { Go(); return; }
                var rows = open.Take(30).Select(f => new AskRow("• " + f.Message, warn: true, handles: f.Handles.ToList())).ToList();
                if (open.Count > 30) rows.Add(new AskRow($"… và {open.Count - 30} chỗ khác", muted: true));
                _trayAttention = "còn vi phạm quy tắc, chờ cậu chọn";
                Ui.AddChoice("⚠", $"Còn {open.Count} vi phạm quy tắc", $"Vẫn {verb}?", rows,
                    ($"Vẫn {verb}", "Giữ nguyên các vi phạm này", () => Guard("output", Go)),
                    ("Xem vi phạm", $"Xem, sửa hoặc giữ nguyên; chưa {verb}", () => Guard("output", () => AskViolations(doc, set, rep, read, "cả bản vẽ", $"Còn {open.Count} vi phạm quy tắc", Groups(("Vi phạm", open)),
                        _ => Ui.AddChoice("❓", $"Đã giữ nguyên {open.Count} vi phạm", $"{(print ? "In PDF" : "Lưu bản vẽ")} luôn?", null, ($"{(print ? "In" : "Lưu")} luôn", "", () => Guard("output", Go)), ("Chưa", "", () => Guard("output", Cancelled)))))),
                    ("Hủy", $"Chưa {verb}", () => Guard("output", Cancelled)));
            });
            return true;
        }

        // ------------------------------------------------------------------ người dùng tự lưu / in

        /// <summary>
        /// Người dùng vừa tự lưu / in xong. Còn vi phạm thì báo một lần; các lần sau chỉ báo lại khi danh sách vi phạm đổi (lưu mỗi phút không
        /// bị hỏi mỗi phút). Không đánh dấu lên bản vẽ: vừa lưu xong mà lại thành chưa lưu thì phiền.
        /// </summary>
        private void RulesAfterCommand(string command)
        {
            bool save = SaveCommands.Contains(command);
            if ((!save && !PlotCommands.Contains(command)) || !_changedSinceCheck || _busy || _compacting) return;
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var set = doc != null && doc == _transcriptDoc && _transcript != null && !IsVersionDoc(doc) ? RulesToCheck() : null;
            if (set == null) return;
            _changedSinceCheck = false;
            int seq = _turnSeq, gen = _chatGen;
            bool Current() => !_busy && seq == _turnSeq && gen == _chatGen;
            MainThread.Post(() => Guard("rules after save", () =>
            {
                if (!Current() || doc.IsDisposed) return;
                var read = ReadShapes(doc, null);
                if (read.Error != null) return;
                Measured(doc, set, read, Current, (r, rep) =>
                {
                    if (rep == null) return;
                    var open = NotKept(rep);
                    string keys = Keys(open);
                    if (open.Count == 0 || keys == _shownViolations) { if (open.Count == 0) _shownViolations = ""; return; }
                    _shownViolations = keys;
                    Ui.ShowDone(new DoneItem
                    {
                        Glyph = "⚠", Title = $"{(save ? "Đã lưu" : "Lệnh in đã chạy")}, còn {open.Count} vi phạm quy tắc", Summary = "Bộ \"" + set.Name + "\"",
                        Rows = open.Take(30).Select(f => new AskRow("• " + f.Message, warn: true, handles: f.Handles.ToList())).ToList(),
                        MoreLabel = "Xem vi phạm",
                        More = () => Guard("rules after save", () =>
                        {
                            if (!Current() || doc.IsDisposed) { Ui.ShowToast("Bản vẽ hoặc đoạn chat đã đổi: bấm 📏 ▸ Kiểm tra bản vẽ để xem lại.", ChatControl.ToastKind.Info); return; }
                            AskViolations(doc, set, rep, read, "cả bản vẽ", $"Còn {open.Count} vi phạm quy tắc", Groups(("Vi phạm", open)), _ => { });
                        }),
                    });
                }, mark: false);
            }));
        }
    }
}
