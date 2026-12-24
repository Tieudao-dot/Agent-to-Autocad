using System;
using System.Windows;
using System.Windows.Controls;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    // ChatControl, part: thẻ tiến độ rà soát thư mục (FB-18). Một thẻ duy nhất, luôn ở cuối đoạn chat.
    public sealed partial class ChatControl
    {
        public event Action ReviewStopRequested;

        private Border _reviewCard;
        private TextBlock _reviewText, _reviewNote;
        private ProgressBar _reviewBar;
        private Button _reviewStop;

        /// <summary>text = null: gỡ thẻ.</summary>
        public void SetReviewProgress(string text, double fraction, string note) => Ui(() =>
        {
            if (text == null) { RemoveReviewCard(); return; }
            if (_reviewCard == null)
            {
                var stack = new StackPanel();
                var row = new DockPanel();
                _reviewStop = SmallButton("Dừng", "Dừng rà soát; phần đã đọc vẫn giữ, nhắn \"đọc tiếp\" để đọc nốt");
                _reviewStop.Tag = "review-stop";
                _reviewStop.Click += (s, e) => { _reviewStop.IsEnabled = false; _reviewStop.Content = "Đang dừng…"; ReviewStopRequested?.Invoke(); };
                DockPanel.SetDock(_reviewStop, Dock.Right);
                row.Children.Add(_reviewStop);
                _reviewText = new TextBlock { FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
                Theme.Ref(_reviewText, TextBlock.ForegroundProperty, Theme.Fg);
                row.Children.Add(_reviewText);
                stack.Children.Add(row);
                _reviewBar = new ProgressBar { Minimum = 0, Maximum = 1, Height = 4, Margin = new Thickness(0, 6, 0, 0), BorderThickness = new Thickness(0) };
                Theme.Ref(_reviewBar, ForegroundProperty, Theme.Accent);
                Theme.Ref(_reviewBar, BackgroundProperty, Theme.Border);
                stack.Children.Add(_reviewBar);
                _reviewNote = MutedText("");
                _reviewNote.FontSize = 11; _reviewNote.TextWrapping = TextWrapping.Wrap; _reviewNote.TextTrimming = TextTrimming.None; _reviewNote.Margin = new Thickness(0, 4, 0, 0);
                stack.Children.Add(_reviewNote);
                _reviewCard = NoticeCard(stack, "review");
                AppendMessage(_reviewCard);
                ScrollToEnd();
            }
            else if (_messages.Children.IndexOf(_reviewCard) != _messages.Children.Count - 1)
            {
                (_reviewCard.Parent as Panel)?.Children.Remove(_reviewCard);
                AppendMessage(_reviewCard);
            }
            _reviewText.Text = "📂 " + text;
            _reviewBar.Value = Math.Max(0, Math.Min(1, fraction));
            _reviewNote.Text = note ?? "";
            _reviewNote.Visibility = string.IsNullOrEmpty(note) ? Visibility.Collapsed : Visibility.Visible;
        });

        private void RemoveReviewCard()
        {
            (_reviewCard?.Parent as Panel)?.Children.Remove(_reviewCard);
            _reviewCard = null;
        }
    }
}
