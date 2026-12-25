using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    // ChatControl, part: thẻ dùng lại đoạn chat cũ của bản vẽ (FB-12).
    public sealed partial class ChatControl
    {
        /// <summary>Khóa đoạn chat → đã gắn chưa.</summary>
        public Func<string, bool> OldChatChosen;
        /// <summary>Bỏ qua; true = danh sách là các đoạn chat của bản vẽ chưa lưu.</summary>
        public event Action<bool> OldChatsSkipped;

        public void AddOldChatsCard(string title, List<ChatFound> chats, string skipText) => Ui(() =>
        {
            var stack = new StackPanel();
            stack.Children.Add(IconLine("↺", Theme.WarnFg, title, true));
            var buttons = new List<Button>();
            foreach (var c in chats)
            {
                var info = new StackPanel();
                info.Children.Add(new TextBlock { Text = $"{c.Name} · {c.Last.ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture)} · {c.Messages} tin", FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                foreach (var line in new[] { c.Why.Length > 0 ? "↺ " + c.Why : "", c.Where, c.FirstRequest.Length > 0 ? "\"" + c.FirstRequest + "\"" : "" }.Where(x => x.Length > 0))
                {
                    var m = MutedText(line);
                    m.FontSize = 11; m.TextWrapping = TextWrapping.Wrap; m.TextTrimming = TextTrimming.None;
                    info.Children.Add(m);
                }
                var b = new Button { Content = info, Tag = "old-chat", ToolTip = "Dùng lịch sử, skill, dự án và bộ quy tắc của đoạn chat này cho bản vẽ đang mở", Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 4, 0, 0), HorizontalContentAlignment = HorizontalAlignment.Left };
                b.Click += (s, e) => { if (OldChatChosen?.Invoke(c.Key) == true) foreach (var x in buttons) x.IsEnabled = false; };
                buttons.Add(b);
                stack.Children.Add(b);
            }
            Border card = null;
            var skip = SmallButton(skipText, "Không dùng đoạn chat nào ở trên; chúng vẫn được giữ trên máy (tìm lại bằng lệnh CLAUDECHATHISTORY)");
            skip.Margin = new Thickness(0, 6, 0, 0);
            skip.HorizontalAlignment = HorizontalAlignment.Left;
            skip.Click += (s, e) => { foreach (var x in buttons) x.IsEnabled = false; _messages.Children.Remove(card); OldChatsSkipped?.Invoke(chats.All(c => c.Unsaved)); };
            stack.Children.Add(skip);
            card = NoticeCard(stack, "old-chats");
            AppendMessage(card);
            ScrollToEnd();
            // FB-14: hỏi bằng popup; thẻ chi tiết vẫn ở khung chat
            var rows = chats.Select(c => new AskRow($"{c.Name} · {c.Last.ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture)} · {c.Messages} tin · {c.Where}" + (c.Why.Length > 0 ? " · " + c.Why : "") + (c.FirstRequest.Length > 0 ? $" · \"{c.FirstRequest}\"" : ""))).ToList();
            var picks = chats.Take(6).Select((c, i) => (buttons[i], "Dùng " + c.Name + " · " + c.Last.ToString("HH:mm dd/MM", CultureInfo.InvariantCulture), "")).ToList();
            if (chats.Count > 0) AskByCard("↺", title, "Dùng lại đoạn chat nào cho bản vẽ này?", "", rows, null, buttons.ToArray(), picks.Concat(new[] { (skip, skipText, "Các đoạn chat này vẫn giữ trên máy") }).ToArray());
        });
    }
}
