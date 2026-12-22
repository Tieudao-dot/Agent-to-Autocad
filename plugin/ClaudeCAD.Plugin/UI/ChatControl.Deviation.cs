using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    // ChatControl, part: thẻ hỏi khi câu chat trái bộ quy tắc / bản vẽ gốc (FB-6). Chưa bấm thì chưa vẽ gì.
    public sealed partial class ChatControl
    {
        /// <summary>(id thẻ, true = vẽ theo yêu cầu) → đã nhận chưa; false thì thẻ giữ nguyên để bấm lại.</summary>
        public Func<string, bool, bool> DeviationChosen;

        private Button _deviationByRule, _deviationByRequest;

        /// <param name="message">tin đang giữ lại chưa gửi (null = AI hỏi giữa lượt).</param>
        public void AddDeviationCard(string id, string message, List<RequestConflict> items) => Ui(() =>
        {
            ExpandForDecision();
            bool anyRule = items.Any(i => i.Kind != "base"), anyBase = items.Any(i => i.Kind == "base");
            string against = anyRule && anyBase ? "quy tắc và bản vẽ gốc" : anyBase ? "bản vẽ gốc" : "quy tắc";
            var stack = new StackPanel();
            void Text(string s, string color, bool bold = false, double size = 0)
            {
                var t = new TextBlock { Text = s, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 1) };
                if (bold) t.FontWeight = FontWeights.SemiBold;
                if (size > 0) t.FontSize = size;
                Theme.Ref(t, TextBlock.ForegroundProperty, color);
                stack.Children.Add(t);
            }
            Text("⚠ Yêu cầu trái " + against + " của dự án — chưa vẽ gì", Theme.Fg, true);
            if (!string.IsNullOrWhiteSpace(message)) Text("\"" + (message.Length > 200 ? message.Substring(0, 200) + "…" : message) + "\"", Theme.MutedFg, false, 11);
            foreach (var i in items)
            {
                Text($"{i.Object} · {i.Param}", Theme.Fg, true);
                Text($"Cậu yêu cầu: {i.Requested}", Theme.WarnFg);
                Text($"{(i.Kind == "base" ? "Bản vẽ gốc" : "Quy tắc")}: {i.Required}", Theme.Fg);
                if (i.Source.Length > 0) Text("Nguồn: " + i.Source, Theme.MutedFg, false, 11);
            }
            var byRule = new Button { Content = "Vẽ theo " + against, Padding = new Thickness(12, 3, 12, 3), Margin = new Thickness(0, 0, 6, 4), FontWeight = FontWeights.SemiBold,
                ToolTip = "Gửi yêu cầu, CAD dùng số của " + against };
            var byRequest = new Button { Content = "Vẽ theo yêu cầu (trái " + against + ")", Padding = new Thickness(12, 3, 12, 3), Margin = new Thickness(0, 0, 6, 4),
                ToolTip = "Gửi yêu cầu, CAD vẽ đúng số cậu ghi chỉ lần này; phần kiểm bản vẽ vẫn báo chỗ trái quy tắc" };
            var status = MutedText("");
            void Choose(bool asRequested)
            {
                if (DeviationChosen == null || !DeviationChosen(id, asRequested)) return;
                byRule.IsEnabled = byRequest.IsEnabled = false;
                status.Text = asRequested ? "→ vẽ theo yêu cầu, lần này" : "→ vẽ theo " + against;
            }
            byRule.Click += (s, e) => Choose(false);
            byRequest.Click += (s, e) => Choose(true);
            var row = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            row.Children.Add(byRule);
            row.Children.Add(byRequest);
            row.Children.Add(status);
            stack.Children.Add(row);
            _deviationByRule = byRule;
            _deviationByRequest = byRequest;
            var card = Card(stack, "deviation");
            PlaceCard(card);
            var rows = new List<AskRow>();
            if (!string.IsNullOrWhiteSpace(message)) rows.Add(new AskRow("Cậu nhắn: \"" + message + "\"", muted: true));
            foreach (var i in items)
            {
                rows.Add(new AskRow($"{i.Object} · {i.Param}", bold: true));
                rows.Add(new AskRow("Cậu yêu cầu: " + i.Requested, warn: true));
                rows.Add(new AskRow($"{(i.Kind == "base" ? "Bản vẽ gốc" : "Quy tắc")}: {i.Required}"));
                if (i.Source.Length > 0) rows.Add(new AskRow("Nguồn: " + i.Source, muted: true));
            }
            AskByCard("⚠", "Yêu cầu trái " + against, "Vẽ theo bên nào?", "chưa vẽ gì, chờ cậu chọn", rows, null, null, (byRule, "Vẽ theo " + against + "  (đề xuất)", ""), (byRequest, "Vẽ theo yêu cầu (trái " + against + ")", "Chỉ lần này; phần kiểm bản vẽ vẫn báo chỗ trái"));
        });

        public (string rule, string request, bool enabled) DeviationButtonsForTest =>
            _deviationByRule == null ? (null, null, false) : ((string)_deviationByRule.Content, (string)_deviationByRequest.Content, _deviationByRule.IsEnabled && _deviationByRequest.IsEnabled);
        public void ClickDeviationForTest(bool asRequested) =>
            (asRequested ? _deviationByRequest : _deviationByRule).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    }
}
