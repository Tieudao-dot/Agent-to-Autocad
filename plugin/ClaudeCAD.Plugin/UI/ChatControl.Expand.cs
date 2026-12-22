using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    // ChatControl, part: nút ⤢ mở thẻ / câu trả lời trong cửa sổ lớn (FB-9, docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md mục 19).
    public sealed partial class ChatControl
    {
        /// <summary>Hiện cửa sổ không chặn AutoCAD (bộ điều khiển đặt: Application.ShowModelessWindow).</summary>
        public Action<Window> ShowWindow = w => w.Show();

        /// <summary>Thẻ / câu trả lời → cửa sổ đang mở (mỗi thứ tối đa một cửa sổ).</summary>
        private readonly Dictionary<object, CardWindow> _cardWindows = new Dictionary<object, CardWindow>();

        private static readonly Dictionary<string, string> CardTitles = new Dictionary<string, string>
        {
            ["plan"] = "Kế hoạch", ["skill-draft"] = "Bản nháp skill", ["base-standard"] = "Chuẩn từ bản vẽ gốc", ["deviation"] = "Yêu cầu trái quy tắc", ["confirm"] = "Xác nhận thay đổi", ["ask"] = "Câu hỏi của CAD",
        };

        private static Button ExpandButton()
        {
            var b = new Button
            {
                Content = "⤢", ToolTip = "Mở trong cửa sổ lớn", Tag = "expand", FontSize = 12, Padding = new Thickness(4, 0, 4, 1), Width = 20,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, BorderThickness = new Thickness(0), Background = Brushes.Transparent,
            };
            Theme.Ref(b, ForegroundProperty, Theme.MutedFg);
            return b;
        }

        /// <summary>
        /// Gắn ⤢ vào góc thẻ. Bấm thì CHÍNH nội dung thẻ chuyển sang cửa sổ (chỗ cũ còn một dòng báo), đóng thì trả về: chỉ có một
        /// bộ nút nên bấm ở đâu cũng như nhau và trạng thái không lệch. big: đổi giữa bản gọn (khung chat) và bản đầy đủ (cửa sổ).
        /// </summary>
        private Border MakeExpandable(Border card, string title, Action<bool> big = null)
        {
            var content = card.Child as FrameworkElement;
            if (content == null) return card;
            card.Child = null;
            // chừa chỗ cho ⤢ ở dòng đầu, không bóp cả thẻ
            if (content is Panel p && p.Children.Count > 0 && p.Children[0] is FrameworkElement first && !(first is Border))
                first.Margin = new Thickness(first.Margin.Left, first.Margin.Top, first.Margin.Right + 20, first.Margin.Bottom);
            var grid = new Grid();
            grid.Children.Add(content);
            var open = ExpandButton();
            grid.Children.Add(open);
            card.Child = grid;
            open.Click += (s, e) => OpenCard(card, grid, content, open, title, big);
            return card;
        }

        private void OpenCard(Border card, Grid grid, FrameworkElement content, Button open, string title, Action<bool> big)
        {
            if (_cardWindows.TryGetValue(card, out var there)) { there.BringUp(); return; }
            var note = new Button { Content = $"⤢ \"{title}\" đang mở ở cửa sổ lớn", ToolTip = "Đưa cửa sổ đó lên trước", Tag = "expanded-note", Padding = new Thickness(8, 3, 8, 3), HorizontalAlignment = HorizontalAlignment.Left };
            CardWindow w = null;
            try
            {
                grid.Children.Remove(content);
                w = new CardWindow(title, content, Resources, FontFamily, FontSize, () => VisibleText(content));
                note.Click += (s, e) => w.BringUp();
                grid.Children.Insert(0, note);
                open.Visibility = Visibility.Collapsed;
                big?.Invoke(true);
                w.Closed += (s, e) => Back();
                _cardWindows[card] = w;
                ShowWindow(w);
            }
            catch (Exception ex)
            {
                Logger.Warn("card window: " + ex.Message);
                Back();
                ShowToast("Không mở được cửa sổ lớn: " + ErrorText.Reason(ex), ToastKind.Error);
            }

            void Back()
            {
                if (content.Parent == grid) return;
                w?.Release();
                grid.Children.Remove(note);
                big?.Invoke(false);
                grid.Children.Insert(0, content);
                open.Visibility = Visibility.Visible;
                _cardWindows.Remove(card);
            }
        }

        private static void Swap(List<UIElement> onlyBig, List<UIElement> onlySmall, bool big)
        {
            foreach (var x in onlyBig) x.Visibility = big ? Visibility.Visible : Visibility.Collapsed;
            foreach (var x in onlySmall) x.Visibility = big ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>Đoạn chat đóng / đổi: cửa sổ của thẻ cũ không còn chỗ để trả về.</summary>
        private void CloseCardWindows()
        {
            foreach (var w in _cardWindows.Values.ToList())
                try { w.Close(); } catch (InvalidOperationException) { }
            _cardWindows.Clear();
        }

        // ================================================================= câu trả lời

        /// <summary>Số cột của bảng rộng nhất trong câu trả lời; 0 = không có bảng.</summary>
        internal static int TableColumns(string markdown)
        {
            if (string.IsNullOrEmpty(markdown) || markdown.IndexOf('|') < 0) return 0;
            return MarkdownLite.Parse(markdown).Where(b => b.Kind == MarkdownLite.BlockKind.Table).Select(b => b.Header.Count).DefaultIfEmpty(0).Max();
        }

        /// <summary>Mở (hoặc đưa lên trước) câu trả lời trong cửa sổ lớn. Trả về cửa sổ và phần chữ để cập nhật khi còn đang viết.</summary>
        private void OpenAnswer(object key, string markdown, Action<MarkdownView> view)
        {
            if (_cardWindows.TryGetValue(key, out var there)) { there.BringUp(); return; }
            var md = new MarkdownView { FontSize = FontSize, FontFamily = FontFamily };
            md.HandleLinkClicked += h => ZoomRequested?.Invoke(h);
            var w = new CardWindow("Câu trả lời", md, Resources, FontFamily, FontSize, () => MarkdownLite.ToPlainText(md.Markdown), "answer");
            void Set(string text) { md.Markdown = text; w.MinContentWidth = TableColumns(text) * 120; }
            Set(markdown);
            view(md);
            w.Closed += (s, e) => { view(null); _cardWindows.Remove(key); };
            _cardWindows[key] = w;
            try { ShowWindow(w); }
            catch (Exception ex) { view(null); _cardWindows.Remove(key); Logger.Warn("answer window: " + ex.Message); ShowToast("Không mở được cửa sổ lớn: " + ErrorText.Reason(ex), ToastKind.Error); }
        }

        private void AnswerChanged(object key, MarkdownView md, string text)
        {
            md.Markdown = text;
            if (_cardWindows.TryGetValue(key, out var w)) w.MinContentWidth = TableColumns(text) * 120;
        }

        // ================================================================= thông báo dài (bảng rà soát 📋)

        public const int LongNoteChars = 500;
        private const double LongNoteHeight = 230;

        private Border LongNote(string text)
        {
            var tb = new TextBox { Text = text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Padding = new Thickness(0) };
            Theme.Ref(tb, ForegroundProperty, Theme.Fg);
            ForwardWheel(tb);
            var box = new ScrollViewer { Content = tb, MaxHeight = LongNoteHeight, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Margin = new Thickness(0, 0, 22, 0) };
            var card = Card(box, "note");
            string title = text.Split('\n')[0];
            return MakeExpandable(card, title.StartsWith("📋") ? "Bảng rà soát" : "Thông báo", big =>
            {
                box.MaxHeight = big ? double.PositiveInfinity : LongNoteHeight;
                box.VerticalScrollBarVisibility = big ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
            });
        }

        // ================================================================= tiện ích

        /// <summary>Chữ đang hiện của một thẻ (nút Copy trong cửa sổ).</summary>
        internal static string VisibleText(DependencyObject root)
        {
            var sb = new StringBuilder();
            void Walk(DependencyObject o)
            {
                if (o is UIElement u && u.Visibility != Visibility.Visible) return;
                if (o is ButtonBase && !(o is ToggleButton)) return;
                if (o is MarkdownView md) { sb.AppendLine(MarkdownLite.ToPlainText(md.Markdown)); return; }
                if (o is TextBlock t) { if (t.Text.Trim().Length > 0) sb.AppendLine(t.Text.Trim()); return; }
                if (o is TextBox x) { sb.AppendLine(x.Text); return; }
                foreach (var c in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>()) Walk(c);
            }
            Walk(root);
            return sb.ToString().Trim();
        }

        // ---- test
        public int CardWindowsForTest => _cardWindows.Count;
        public IEnumerable<CardWindow> OpenCardWindowsForTest => _cardWindows.Values.ToList();
    }
}
