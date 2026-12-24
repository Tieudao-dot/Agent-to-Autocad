using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: hỏi trước khi vẽ trái bộ quy tắc / bản vẽ gốc (FB-6, docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md mục 14).
    public sealed partial class ChatController
    {
        /// <summary>Câu trả lời trên thẻ, chỉ cho một tin: AsRequested = "vẽ theo yêu cầu (trái quy tắc)".</summary>
        private sealed class DeviationChoice
        {
            public bool AsRequested;
            public List<RequestConflict> Items;
        }

        private sealed class PendingDeviation
        {
            public string Id;
            public ComposedMessage Message;
            public bool Edited;
            public List<RequestConflict> Items;
            public ChatTranscript Transcript;
            public string SessionId;
            public Document Doc;
        }

        /// <summary>Mỗi đoạn chat nhiều nhất một câu.</summary>
        private readonly List<PendingDeviation> _pendingDeviations = new List<PendingDeviation>();
        /// <summary>Lựa chọn đi cùng tin đang gửi / vừa gửi (Thử lại dùng lại); tin sau đặt lại, không nhớ sang lần khác.</summary>
        private DeviationChoice _sentDeviation;

        private const string WaitForChoice = "The user is choosing on a card between the project rule and their own request. Nothing may be drawn now: stop calling tools and end your turn; the user's choice arrives as the next message.";

        private void InitDeviation(ChatControl ui)
        {
            ui.DeviationChosen = OnDeviationChosen;
            ui.ShowWindow = ShowModeless;   // FB-9: cửa sổ lớn của thẻ
            ui.OldChatChosen = UseOldChat;  // FB-12
            ui.OldChatsSkipped += lost => Guard("old chats", () => SkipOldChats(lost));
            ui.AskShown += OnAskShown;      // FB-10: popup hỏi
            _folderTools.DeviationAsked = OnDeviationAskedByAi;
            // FB-8: sổ rà soát theo từng đoạn chat; bảng báo cáo do plugin lập, hiện thẳng vào khung chat
            _folderTools.ReviewKey = () => _transcript;
            _folderTools.CoverageReported += text => Ui.Enqueue(() => Ui.AddNote(text));
            FolderTools.IndexWaitMs = 25_000;
            InitReview(ui);   // FB-18
            InitAutoDecide(ui);   // FB-24
        }

        private const string WaitForAnswer = "The user is answering your question in a popup. Nothing may be drawn now: stop calling tools and end your turn; the answer arrives as the next message.";

        /// <summary>ask_user (FB-10): CAD thiếu thông tin. Khóa lệnh tới hết lượt; popup hiện khi lượt dừng.</summary>
        private void OnAskRequest(Dictionary<string, object> msg)
        {
            var flow = QuestionFlow.Parse(msg.TryGetValue("questions", out var q) ? q : null, msg.TryGetValue("context", out var cx) ? cx : null);
            if (flow == null) { Logger.Warn("ask_request without a usable question"); return; }
            lock (_gate) { if (_busy) _turnInvalidReason = WaitForAnswer; }
            _turnAsked = true;
            _trayAttention = "có câu hỏi chờ cậu trả lời";
            Ui.AddAskCard(flow);
            Ui.Enqueue(() => _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = "CAD hỏi:\n" + (flow.Context.Length > 0 ? flow.Context + "\n" : "") + string.Join("\n", flow.Items.Select(x => "• " + x.Text)) }));
        }

        /// <summary>AutoCAD ở nền: nháy taskbar; khung chat đang mở thì thêm thông báo Windows (khung chat đóng đã có bóng báo ở khay).</summary>
        private void OnAskShown(string title, string text)
        {
            _hub.StateChanged();
            if (!InFront && _hub.FrontOrNull != null)
            {
                System.Media.SystemSounds.Asterisk.Play();
                _hub.FrontOrNull.Ui.ShowToast($"⏸ {SafeDocName(Home)} chờ cậu trả lời: {title}.", ChatControl.ToastKind.Warning, 8);
            }
            if (!Notifier.AutoCadInBackground()) return;
            Notifier.Flash(AcApp.MainWindow.Handle);
            if (_settings.Notify && Shown) Notifier.Show("ClaudeCAD: " + title, text);
        }

        /// <summary>Tin trái quy tắc / bản vẽ gốc: giữ lại, hiện thẻ, chưa gửi gì cho AI. true = đã giữ.</summary>
        private bool HoldForDeviation(ComposedMessage m, bool edited, Document doc)
        {
            try
            {
                if (_transcript == null || _transcript.ReadOnly) return false;
                var items = DeviationsIn(m);
                if (items.Count == 0) return false;
                Logger.Info($"request held: {items.Count} conflict(s) with the project rules / base drawing");
                AskDeviation(m, edited, items, doc);
                return true;
            }
            catch (Exception ex) { Logger.Warn("request conflicts: " + ex.Message); return false; }
        }

        /// <summary>Chỗ tin này trái bộ quy tắc / bản vẽ gốc.</summary>
        private List<RequestConflict> DeviationsIn(ComposedMessage m)
        {
            if (!FolderGate.Enabled) return new List<RequestConflict>();
            var set = ActiveRuleSet();
            return RequestConflicts.Find(m.Text, ActiveSets().Count > 1 ? null : set?.Name, set?.Rules, RuleSkillConflicts.Apply(LoadProjectStandard(), set?.Rules), PrintScale);
        }

        private void AskDeviation(ComposedMessage m, bool edited, List<RequestConflict> items, Document doc)
        {
            var p = new PendingDeviation
            {
                Id = Guid.NewGuid().ToString("N"), Message = m, Edited = edited, Items = items,
                Transcript = _transcript, SessionId = _transcript?.SessionId, Doc = doc,
            };
            _pendingDeviations.RemoveAll(x => x.Transcript == p.Transcript);
            _pendingDeviations.Add(p);   // câu hỏi mới thay câu cũ: thẻ cũ bấm vào sẽ báo đã cũ
            _trayAttention = "cần cậu chọn cách vẽ";
            Ui.AddDeviationCard(p.Id, m?.Text, items);
        }

        /// <summary>confirm_rule_deviation: AI thấy yêu cầu trái quy tắc mà plugin không dò ra. null = đã hiện thẻ, khác null = lý do từ chối.</summary>
        private string OnDeviationAskedByAi(List<RequestConflict> items)
        {
            if (_sentDeviation != null)
                return "The user already chose for this message (see the bracketed line with their choice). Do not ask again; draw accordingly.";
            lock (_gate)
            {
                if (!_busy) return "The turn has ended.";
                _turnInvalidReason = WaitForChoice;   // chốt cứng: không lệnh vẽ nào chạy nữa trong lượt này
            }
            _turnAsked = true;
            Ui.Enqueue(() => Guard("deviation", () => AskDeviation(null, false, items, _turnStartDoc)));
            return null;
        }

        /// <summary>Bấm một nút trên thẻ. false = chưa nhận (thẻ giữ nguyên để bấm lại).</summary>
        private bool OnDeviationChosen(string id, bool asRequested)
        {
            var p = _pendingDeviations.FirstOrDefault(x => x.Id == id);
            if (p == null || !ReferenceEquals(p.Transcript, _transcript) || (p.SessionId != null && p.SessionId != _transcript?.SessionId))
            {
                Ui.ShowToast("Câu hỏi này đã cũ. Gõ lại yêu cầu nếu cậu vẫn muốn vẽ.", ChatControl.ToastKind.Info);
                return false;
            }
            if (_busy || _compacting) { Ui.ShowToast("CAD đang làm, chờ xong lượt rồi chọn.", ChatControl.ToastKind.Info); return false; }
            if (!_ipc.IsConnected) { Ui.ShowToast("Chưa kết nối được với trợ lý, thử lại sau vài giây.", ChatControl.ToastKind.Warning); _sidecar.EnsureStarted(); return false; }
            if (p.Doc != null && ActiveDoc != p.Doc)
            {
                Ui.ShowToast("Mở lại đúng bản vẽ lúc cậu gửi yêu cầu rồi chọn.", ChatControl.ToastKind.Info);
                return false;
            }
            _pendingDeviations.Remove(p);
            var m = p.Message ?? new ComposedMessage { Text = asRequested ? "Vẽ theo yêu cầu của tớ (trái quy tắc)." : "Vẽ theo quy tắc." };
            Send(m, p.Edited, choice: new DeviationChoice { AsRequested = asRequested, Items = p.Items });
            if (asRequested && _busy)
            {
                string note = "⚠ Lượt này vẽ trái theo lựa chọn của cậu: " + string.Join("; ", p.Items.Select(i => i.Line)) + ". Kiểm tra bản vẽ vẫn báo các chỗ này.";
                Ui.AddNote(note);
                _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = note });
            }
            return true;
        }

        private void AddDeviationToContext(Dictionary<string, object> ctx, DeviationChoice choice)
        {
            if (choice == null) return;
            ctx["deviation"] = new Dictionary<string, object>
            {
                ["choice"] = choice.AsRequested ? "request" : "rule",
                ["items"] = choice.Items.Select(i => (object)RuleLogic.Clean(i.Line)).ToList(),
            };
        }

        /// <summary>Chuẩn từ bản vẽ gốc của dự án đang gắn (null = chưa có).</summary>
        private DrawingStandard LoadProjectStandard()
        {
            if (!FolderGate.Enabled) return null;
            var p = CurrentProject();
            return p == null ? null : ProjectStandard.Load(_projects.ProjectDir(p.Id));
        }

        /// <summary>Chuẩn của lượt (FB-6): bộ quy tắc &gt; bản vẽ gốc &gt; giá trị chốt trong chat &gt; skill; + chỗ cậu vừa chọn vẽ trái.</summary>
        private void ComputeTurnStandard()
        {
            var skill = LoadStandard(ChatSkills());
            _turnSkillOnlyStandard = skill;
            _turnProjectStandard = LoadProjectStandard();
            _turnRules = ActiveRuleSet()?.Rules.Where(r => !r.Undecided).ToList();
            _turnSkillStandard = ProjectStandard.Effective(skill, _turnProjectStandard, null, _turnRules);
            ApplyChatStandard();
        }

        private DrawingStandard _turnProjectStandard;
        private List<Rule> _turnRules;

        private void ApplyChatStandard() =>
            _turnStandard = ProjectStandard.Effective(_turnSkillOnlyStandard, _turnProjectStandard, _transcript?.Confirmed, _turnRules,
                _sentDeviation?.AsRequested == true ? _sentDeviation.Items : null);
    }
}
