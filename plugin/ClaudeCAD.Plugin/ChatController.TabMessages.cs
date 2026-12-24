using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.UI;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: chuyển tin sang luồng khác khi người dùng gọi tên luồng đó (docs/spec-lam-viec-song-song.md, đợt 6).
    public sealed partial class ChatController
    {
        private const string SendToTabTool = "send_to_tab";
        public const int MaxTabMessage = 4000;

        /// <summary>Luồng người dùng gọi tên ở việc đang làm, theo từng đoạn chat: chỉ các luồng này nhận được tin.</summary>
        private readonly Dictionary<ChatTranscript, List<string>> _namedTabs = new Dictionary<ChatTranscript, List<string>>();
        /// <summary>Tin của lượt là tin chuyển từ luồng khác (tên luồng gửi); null = người dùng tự gõ.</summary>
        private string _turnFrom;

        /// <summary>Chữ người dùng tự gõ cho lượt này: tin chuyển từ luồng khác không cho phép in, lưu hay chọn layer.</summary>
        private string TurnWords => _turnFrom == null ? _turnLabel : "";

        private static string TabLabel(ChatTranscript t) => "luồng " + t.Title;

        private void AddTabsToContext(Dictionary<string, object> ctx, ComposedMessage m, bool byCard)
        {
            var chat = _transcript;
            if (chat == null || !Parallel) return;
            if (m.From != null) { _namedTabs.Remove(chat); ctx["from_tab"] = m.From; return; }   // tin chuyển không gọi được luồng nào
            // bấm "Đồng ý" / "Làm", trả lời câu hỏi, đọc tiếp: vẫn là việc cậu đã giao ở tin trước
            if (!byCard && !m.Auto && !m.Answers)
                _namedTabs[chat] = TabMention.Find(m.Text, chat.Tabs.Where(x => x != chat).Select(x => (x.TabId, x.Number, x.Topic)), chat.DrawingName);
            var named = _namedTabs.TryGetValue(chat, out var ids) ? ids.Select(TabOf).Where(x => x != null).ToList() : new List<ChatTranscript>();
            if (named.Count > 0) ctx["tabs"] = named.Select(x => (object)new Dictionary<string, object> { ["number"] = (double)x.Number, ["name"] = x.Topic }).ToList();
        }

        private async Task<Dictionary<string, object>> HandleSendToTabAsync(Dictionary<string, object> msg)
        {
            string id = msg.TryGetValue("id", out var idv) ? idv as string : null;
            try { return ToolDispatcher.Ok(id, await MainThread.InvokeAsync(() => SendToTab(new Params(SendToTabTool, msg.TryGetValue("params", out var pv) ? pv as Dictionary<string, object> : null))).ConfigureAwait(false)); }
            catch (Exception ex)
            {
                Logger.Info("send_to_tab refused: " + ex.Message);
                return ToolDispatcher.ErrorEnvelope(id, SendToTabTool, ex);
            }
        }

        private Dictionary<string, object> SendToTab(Params p)
        {
            var from = _transcript;
            lock (_gate)
            {
                if (!Parallel || !_busy || from == null) throw ToolException.Invalid("send_to_tab: lượt này đã kết thúc hoặc tính năng đang tắt.");
                if (_turnInvalidReason != null) throw new FatalToolException(_turnInvalidReason);
            }
            int number = p.Int("tab");
            string text = (p.Str("text") ?? "").Trim();
            if (text.Length == 0 || text.Length > MaxTabMessage) throw ToolException.Invalid($"send_to_tab: text phải có từ 1 đến {MaxTabMessage} ký tự.");
            var to = from.Tabs.FirstOrDefault(x => x.Number == number);
            if (to == null || to == from || !_namedTabs.TryGetValue(from, out var named) || !named.Contains(to.TabId))
                throw ToolException.Invalid($"send_to_tab: người dùng không gọi tên luồng {number} trong tin của họ nên không chuyển được. Không thử lại; nếu thấy cần, nói với người dùng ở câu trả lời.");
            named.Remove(to.TabId);   // mỗi lần nhờ một tin
            _waiting.Add(to.TabId, new WaitingItem { Message = new ComposedMessage { Text = text, TabId = to.TabId, From = TabLabel(from) } });
            string note = $"✉ Đã chuyển cho {TabLabel(to)}:\n{text}";
            Ui.AddNote(note);
            from.Entries.Add(new ChatEntry { Role = "note", Text = note });
            WaitingChanged();
            Logger.Info($"message passed to tab {number}");
            return new Dictionary<string, object> { ["sent"] = true, ["tab"] = to.Title, ["summary"] = "đã chuyển cho luồng " + to.Number };
        }

        /// <summary>Việc bấm trên thẻ, làm sau khi AutoCAD rảnh: luồng khác vừa chen vào thì chờ tới lượt đúng luồng của thẻ.</summary>
        private void PostHere(Action act)
        {
            var chat = _transcript;
            MainThread.Post(() =>
            {
                if (chat == _transcript) { act(); return; }
                if (chat == null || _transcript == null || !_transcript.Tabs.Contains(chat)) return;
                _waiting.Add(chat.TabId, new WaitingItem { Run = act });
                WaitingChanged();
                Drain(true);
            });
        }
    }
}
