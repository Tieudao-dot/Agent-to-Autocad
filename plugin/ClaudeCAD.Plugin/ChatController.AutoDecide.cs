using System;
using System.Collections.Generic;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.UI;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: ô tick "Tự động làm" (FB-24, docs/spec-tu-dong-lam.md). Tắt thì mọi chốt hỏi giữ nguyên: mọi nhánh mới đều nằm
    // sau AutoOn (đoạn chat, giữa hai lượt) hoặc _turnAuto (lượt đang chạy / vừa xong).
    public sealed partial class ChatController
    {
        public const string AutoTool = "auto_decision";

        private readonly AutoDecisions _decisions = new AutoDecisions();
        private ChatTranscript _decisionsOf;     // đoạn chat của danh sách trên
        private bool _decisionsKept;             // lượt vừa rồi dừng ở kế hoạch / câu hỏi: danh sách đi tiếp sang lượt làm
        private bool _decisionsShown = true;
        private readonly List<AutoDecision> _decisionsBefore = new List<AutoDecision>();   // quyết lúc gửi tin, dòng Thao tác ghi khi lượt mở
        private volatile bool _turnAuto;
        private string _outputAllowed;           // lệnh in / lưu gần nhất đã qua chốt: công cụ|đường dẫn
        private AutoDecision _outputDecision;    // in / lưu khi còn vi phạm: ghi khi lệnh chạy xong

        private bool AutoOn => _transcript?.AutoDecide == true;

        private void InitAutoDecide(ChatControl ui)
        {
            ui.AutoDecideChanged += on => Guard("auto decide", () => SetAutoDecide(on));
            _folderTools.DeviationDecided = DecideDeviation;
        }

        private void SetAutoDecide(bool on)
        {
            var t = _transcript;
            if (t == null || _busy) { Ui.SetAutoDecide(AutoOn); return; }
            t.AutoDecide = on;
            Ui.SetAutoDecide(on);
            if (on && !t.AutoWarned)
            {
                t.AutoWarned = true;
                const string note = "Đã bật Tự động làm cho đoạn chat này: sau khi cậu duyệt kế hoạch, CAD tự quyết cả việc xóa / sửa nhiều đối tượng. Xem lại ở báo cáo cuối, hoàn tác được.";
                Ui.AddNote(note);
                t.Entries.Add(new ChatEntry { Role = "note", Text = note });
            }
            SaveTranscript();
        }

        /// <summary>Chỗ hai bộ quy tắc trái nhau theo bên nào: người dùng đã chọn; đang tự động thì phần còn lại tự chọn (không lưu).</summary>
        private IDictionary<string, string> RuleChoicesFor(List<RuleSet> sets) =>
            AutoOn ? RuleGroup.WithAuto(sets, _transcript.RuleChoices) : _transcript?.RuleChoices;

        // ------------------------------------------------------------------ gửi tin

        private void AddAutoToContext(Dictionary<string, object> ctx)
        {
            ctx.Remove("auto_decide");
            if (_transcript == null) return;
            var say = AutoDecisions.ForMessage(AutoOn, _transcript.AutoTold);
            if (say.HasValue) ctx["auto_decide"] = say.Value;
            _transcript.AutoTold = AutoOn;
        }

        private static bool AutoIn(Dictionary<string, object> payload) =>
            payload != null && payload.TryGetValue("context", out var c) && c is Dictionary<string, object> ctx && ctx.TryGetValue("auto_decide", out var v) && v is bool b && b;

        /// <summary>Thử lại dùng tin cũ: ô tick có thể đã đổi. false = tin cũ đã lược câu hỏi mà nay ô tick tắt, phải gửi lại từ đầu.</summary>
        private bool RefreshAuto(Dictionary<string, object> payload)
        {
            if (AutoIn(payload) && !AutoOn) return false;
            if (!(payload.TryGetValue("context", out var c) && c is Dictionary<string, object> ctx)) payload["context"] = ctx = new Dictionary<string, object>();
            AddAutoToContext(ctx);
            if (ctx.Count == 0) payload.Remove("context");
            return true;
        }

        /// <summary>Tin mới: bỏ danh sách của lượt trước (báo nốt nếu chưa hiện), trừ khi lượt trước dừng ở kế hoạch hoặc câu hỏi.</summary>
        private void StartDecisions()
        {
            _decisionsBefore.Clear();
            if (_decisionsKept && ReferenceEquals(_decisionsOf, _transcript)) return;
            if (ReferenceEquals(_decisionsOf, _transcript)) ReportDecisions();
            ForgetDecisions();
        }

        private void ForgetDecisions()
        {
            _decisions.Clear();
            _decisionsOf = _transcript;
            _decisionsKept = false;
            _decisionsShown = true;
        }

        /// <summary>Các chốt trước khi gửi: tự quyết thay vì hiện thẻ. Trả về lựa chọn gửi kèm tin; null = tin không đụng gì.</summary>
        private DeviationChoice DecideBeforeSend(ComposedMessage m)
        {
            try
            {
                if (_transcript == null || _transcript.ReadOnly) return null;
                var sets = ActiveSets();
                foreach (var c in RuleGroup.ToAsk(sets, RuleGroup.Merge(sets, _transcript.RuleChoices), m.Text)) DecideBefore(RuleGroup.Decision(c));
                var items = DeviationsIn(m);
                if (items.Count == 0) return null;
                foreach (var i in items) DecideBefore(i.Decision());
                return new DeviationChoice { AsRequested = false, Items = items };
            }
            catch (Exception ex) { Logger.Warn("auto decide: " + ex.Message); return null; }   // CAD vẫn được dặn vẽ theo quy tắc
        }

        private void DecideBefore(AutoDecision d)
        {
            if (!_decisions.Add(d)) return;
            _decisionsShown = false;
            _decisionsBefore.Add(d);
        }

        // ------------------------------------------------------------------ trong lượt

        private void ShowDecisionsBefore()
        {
            foreach (var d in _decisionsBefore) LogDecision(d);
            _decisionsBefore.Clear();
        }

        /// <summary>Tin auto_decision của trợ lý.</summary>
        private void OnAutoDecision(Dictionary<string, object> msg)
        {
            var d = AutoDecisions.Parse(msg);
            if (d != null && _busy) Decide(d);   // không tick vẫn có: chỗ mức vừa CAD tự quyết (FB-26)
        }

        private void Decide(AutoDecision d)
        {
            _decisionsShown = false;
            if (_decisions.Add(d)) LogDecision(d);
        }

        /// <summary>Một dòng Thao tác, ghi ngay lúc quyết.</summary>
        private void LogDecision(AutoDecision d)
        {
            lock (_gate) if (!_busy || _assistant == null) return;
            Logger.Info("auto decision: " + d.Basis);
            AddToolLog(new ToolLogEntry { Tool = AutoTool, State = "running" });
            AddToolLog(new ToolLogEntry { Tool = AutoTool, State = "done", Summary = AutoDecisions.Mark(d) });
        }

        /// <summary>confirm_rule_deviation khi đang tự động: vẽ theo quy tắc, ghi lại. null = hỏi như thường.</summary>
        private string DecideDeviation(List<RequestConflict> items)
        {
            if (!_turnAuto || !_busy || _sentDeviation?.AsRequested == true) return null;
            foreach (var i in items) Decide(i.Decision());
            return "\"Tự động làm\" is on: the user is not asked. Draw by the rule / base drawing values (" + string.Join("; ", items.Select(i => RuleLogic.Clean(i.Object + " " + i.Required))) +
                "); this is already in the report, no record_decision needed. Go on in this turn.";
        }

        /// <summary>In / lưu mà người dùng chưa yêu cầu: từ chối để AI hỏi bằng thẻ (mọi chế độ). null = được chạy.</summary>
        private string NotRequested(string tool, Dictionary<string, object> msg)
        {
            if (_macroRunning || !_busy) return null;
            var p = msg.TryGetValue("params", out var pv) ? pv as Dictionary<string, object> : null;
            string S(string k) => p != null && p.TryGetValue(k, out var v) ? v as string : null;
            string path = S(tool == "plot_pdf" ? "output" : "path");
            if (tool == "export_excel") path = Drawing.DrawingService.ExcelPath(S("name"), _turnStartDoc?.Name);
            if (tool == "plot_pdf" && path != null && OutputGate.IsDefaultPdf(path, _turnStartDoc?.Name, S("layout"))) path = null;
            // cậu vừa chọn "Vẫn lưu" cho đúng lệnh đã được phép ở lượt trước (FB-15 đợt 3)
            if (_outputOk && _outputAllowed == tool + "|" + path) return null;
            string why = OutputGate.OverwriteRefusal(tool, p, _turnAgreedTool) ?? OutputGate.Refusal(tool, path, _turnStartDoc?.Name, System.IO.File.Exists, _turnLabel, _turnAgreed, _turnAgreedTool);
            if (why == null) { _outputAllowed = tool + "|" + path; return null; }
            Logger.Info($"{tool} not run: not requested");
            return $"{tool}: chưa chạy, {why}. " + (_turnAuto ? "\"Tự động làm\" không áp dụng cho việc ghi ra ngoài bản vẽ. " : "") +
                $"If the task really needs it, finish the drawing first, then call request_confirmation with tool = \"{tool}\" and a text naming the file (say \"ghi đè\" when it exists), and end your turn. Otherwise go on without it.";
        }

        /// <summary>Lệnh in / lưu vừa chạy xong dù còn vi phạm.</summary>
        private void NoteOutput(Dictionary<string, object> response)
        {
            var d = _outputDecision;
            _outputDecision = null;
            if (d != null && _turnAuto && response.TryGetValue("ok", out var ok) && ok is bool b && b) Decide(d);
        }

        // ------------------------------------------------------------------ khớp đối tượng

        /// <summary>Bộ quy tắc gộp + phần CAD tự khớp trong phiên.</summary>
        private RuleSet WithAutoMaps(RuleSet set)
        {
            if (set != null && _transcript != null && _transcript.AutoMaps.Count > 0 && (AutoOn || !_settings.AskCareful))
                ObjectMatch.Apply(set, _transcript.AutoMaps.Where(m => AutoOn || !_transcript.UnsureMaps.Contains(m.Key)).Select(m => ObjectMap.FromJson(m.ToJson())), new List<DrawingName>(), true);
            return set;
        }

        /// <summary>Dùng phương án CAD đoán cho lần kiểm này và cả phiên; không ghi vào bộ quy tắc.</summary>
        private RuleSet AcceptGuesses(RuleSet set, IEnumerable<ObjectMatchAsk.Item> items)
        {
            foreach (var i in items.Where(i => i.Proposal != null && !i.Proposal.IsEmpty).ToList())
            {
                _transcript.AutoMaps.Add(i.Proposal);
                if (AutoOn && !i.Sure) _transcript.UnsureMaps.Add(i.Proposal.Key);
                _decisionsShown = false;
                _decisions.Add(new AutoDecision
                {
                    Key = "map:" + TextMatch.Fold(i.Object), Problem = $"Đối tượng \"{i.Object}\" của bộ quy tắc nằm ở layer / block nào", Choice = i.Proposal.Describe(), Basis = "assumption", Source = "CAD đoán theo bản vẽ, chưa ai xác nhận",
                });
            }
            return WithAutoMaps(set);
        }

        // ------------------------------------------------------------------ báo cáo

        /// <summary>Ghi mục "CAD đã tự quyết" vào khung chat (một lần) và trả về các dòng cho popup.</summary>
        private List<AskRow> ReportDecisions()
        {
            var items = _decisions.Report();
            if (items.Count == 0) return new List<AskRow>();
            if (!_decisionsShown)
            {
                _decisionsShown = true;
                string note = AutoDecisions.Note(items);
                Ui.AddNote(note);
                _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = note });
                SaveTranscript();
            }
            var rows = new List<AskRow> { new AskRow(AutoDecisions.Title(items), bold: true) };
            rows.AddRange(items.Select(d => new AskRow(AutoDecisions.Mark(d), warn: d.Assumed, handles: d.Handles.Count > 0 ? d.Handles.ToList() : null)));
            return rows;
        }
    }
}
