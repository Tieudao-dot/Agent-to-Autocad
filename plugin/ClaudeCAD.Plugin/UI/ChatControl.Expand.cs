using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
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

        public const string ExpandText = "⤢ Mở rộng";
        /// <summary>Vùng chat hẹp hơn mức này thì nút chỉ còn icon (palette hẹp nhất là 300).</summary>
        internal const double NarrowChat = 320;

        private sealed class ExpandLabel : IValueConverter
        {
            public static readonly ExpandLabel Instance = new ExpandLabel();
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is double w && w > 0 && w < NarrowChat ? "⤢" : ExpandText;
            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
        }

        /// <summary>tag: "expand" = góc trên của thẻ / tin, "expand-end" = cuối thẻ / tin, "expand-sticky" = nút theo khi cuộn.</summary>
        private Button ExpandButton(string tag = "expand")
        {
            var b = new Button
            {
                ToolTip = "Mở trong cửa sổ lớn", Tag = tag, FontSize = 11, Padding = new Thickness(3, 0, 3, 1), MinWidth = 18, Cursor = System.Windows.Input.Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
            };
            b.SetBinding(ContentProperty, new Binding(nameof(ActualWidth)) { Source = _scroll, Converter = ExpandLabel.Instance });
            if (tag == "expand")
            {
                b.BorderThickness = new Thickness(0);
                b.Background = Brushes.Transparent;
                Theme.Ref(b, ForegroundProperty, Theme.MutedFg);
            }
            else if (tag == "expand-end")
            {
                b.Padding = new Thickness(6, 0, 6, 1);
                b.HorizontalAlignment = HorizontalAlignment.Left;
                b.Visibility = Visibility.Collapsed;
            }
            return b;
        }

        // ================================================================= nút theo khi cuộn

        /// <summary>Phần dài mở được ở cửa sổ lớn: chữ của câu trả lời, hoặc cả thẻ.</summary>
        private sealed class ExpandTarget
        {
            public Action Open;
            /// <summary>Đủ dài (hoặc có bảng) và chưa mở ở cửa sổ lớn.</summary>
            public Func<bool> Can;
            /// <summary>Xét lại có hiện nút không khi vùng chat cao / thấp đi.</summary>
            public Action Refresh;
        }

        private static readonly DependencyProperty ExpandTargetProperty = DependencyProperty.RegisterAttached("ExpandTarget", typeof(ExpandTarget), typeof(ChatControl));

        /// <summary>Phần còn lại của tin ít hơn mức này thì thôi: nút cuối tin đã ở ngay đó.</summary>
        private const double StickyTail = 60;

        private ExpandTarget _stickyTarget;

        private Button StickyExpand()
        {
            var b = ExpandButton("expand-sticky");
            b.Visibility = Visibility.Collapsed;
            b.Focusable = false;
            Theme.Ref(b, BackgroundProperty, Theme.CardBg);   // nền đặc: chữ của tin chạy phía dưới nút
            Grid.SetRow(b, 1);
            b.Click += (s, e) => _stickyTarget?.Open();
            _scroll.ScrollChanged += (s, e) =>
            {
                if (!ReferenceEquals(e.OriginalSource, _scroll)) return;   // khung cuộn nhỏ trong thẻ cũng báo lên đây
                if (e.ViewportHeightChange != 0)
                    foreach (var area in _messages.Children.OfType<DependencyObject>().SelectMany(ExpandAreas).ToList()) TargetOf(area).Refresh();
                UpdateSticky();
            };
            return b;
        }

        private static ExpandTarget TargetOf(DependencyObject o) => (ExpandTarget)o.GetValue(ExpandTargetProperty);

        private static IEnumerable<FrameworkElement> ExpandAreas(DependencyObject o)
        {
            if (o is UIElement u && u.Visibility != Visibility.Visible) yield break;
            if (o is FrameworkElement f && TargetOf(f) != null) { yield return f; yield break; }
            if (o is TextBlock || o is TextBoxBase || o is ButtonBase) yield break;
            for (int i = 0, n = VisualTreeHelper.GetChildrenCount(o); i < n; i++)
                foreach (var x in ExpandAreas(VisualTreeHelper.GetChild(o, i))) yield return x;
        }

        /// <summary>Nửa vùng chat đang hiện: dài hơn thế mới cần nút ở cuối và nút theo khi cuộn.</summary>
        private bool IsTall(double height) => _scroll.ViewportHeight > 0 && height > _scroll.ViewportHeight / 2;

        /// <summary>Đầu của tin dài đã cuộn khuất mà tin còn trên màn hình: hiện nút ở góc phải trên vùng nhìn.</summary>
        private void UpdateSticky()
        {
            ExpandTarget found = null;
            if (_scroll.VerticalOffset > 0 && _scroll.ViewportHeight > 0)
            {
                double y0 = _messages.TranslatePoint(new Point(0, 0), _scroll).Y;
                foreach (var m in _messages.Children.OfType<FrameworkElement>())
                {
                    if (m.Visibility != Visibility.Visible) continue;
                    double y = y0 + VisualTreeHelper.GetOffset(m).Y;
                    if (y >= 0) break;
                    if (y + m.ActualHeight <= StickyTail) continue;
                    foreach (var area in ExpandAreas(m))
                    {
                        double top = area.TranslatePoint(new Point(0, 0), _scroll).Y;
                        if (top < 0 && top + area.ActualHeight > StickyTail && TargetOf(area).Can()) { found = TargetOf(area); break; }
                    }
                    if (found != null) break;
                }
            }
            _stickyTarget = found;
            _sticky.Margin = new Thickness(0, 2, Math.Max(0, _scroll.ActualWidth - _scroll.ViewportWidth), 0);   // không đè thanh cuộn
            _sticky.Visibility = found != null ? Visibility.Visible : Visibility.Collapsed;
        }

        // ================================================================= thẻ

        /// <summary>
        /// Gắn ⤢ vào góc thẻ. Bấm thì CHÍNH nội dung thẻ chuyển sang cửa sổ (chỗ cũ còn một dòng báo), đóng thì trả về: chỉ có một
        /// bộ nút nên bấm ở đâu cũng như nhau và trạng thái không lệch. big: đổi giữa bản gọn (khung chat) và bản đầy đủ (cửa sổ).
        /// </summary>
        private Border MakeExpandable(Border card, string title, Action<bool> big = null)
        {
            var content = card.Child as FrameworkElement;
            if (content == null) return card;
            card.Child = null;
            var open = ExpandButton();
            var end = ExpandButton("expand-end");
            end.Margin = new Thickness(6, 4, 0, 2);
            // hàng 0: nút của thẻ không có dòng tiêu đề · hàng 1: nội dung · hàng 2: nút cuối thẻ dài
            var grid = new Grid();
            for (int i = 0; i < 3; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(content, 1);
            Grid.SetRow(end, 2);
            if (content is Panel p && p.Children.Count > 0 && p.Children[0] is FrameworkElement first)
            {
                // chừa chỗ cho nút ở dòng đầu (rộng theo nhãn đang hiện), không bóp cả thẻ
                Grid.SetRow(open, 1);
                var m = first.Margin;
                var pad = (first as Border)?.Padding ?? new Thickness();
                open.SizeChanged += (s, e) =>
                {
                    double w = open.ActualWidth;
                    if (first is Border head) head.Padding = new Thickness(pad.Left, pad.Top, pad.Right + w, pad.Bottom);
                    else first.Margin = new Thickness(m.Left, m.Top, m.Right + w, m.Bottom);
                };
            }
            grid.Children.Add(content);
            grid.Children.Add(open);
            grid.Children.Add(end);
            card.Child = grid;
            void Refresh() => end.Visibility = content.Parent == grid && IsTall(content.ActualHeight) ? Visibility.Visible : Visibility.Collapsed;
            void Open() => OpenCard(card, grid, content, open, end, title, big);
            content.SizeChanged += (s, e) => Refresh();
            open.Click += (s, e) => Open();
            end.Click += (s, e) => Open();
            card.SetValue(ExpandTargetProperty, new ExpandTarget { Open = Open, Can = () => end.Visibility == Visibility.Visible, Refresh = Refresh });
            return card;
        }

        private void OpenCard(Border card, Grid grid, FrameworkElement content, Button open, Button end, string title, Action<bool> big)
        {
            if (_cardWindows.TryGetValue(card, out var there)) { there.BringUp(); return; }
            var note = new Button { Content = $"⤢ \"{title}\" đang mở ở cửa sổ lớn", ToolTip = "Đưa cửa sổ đó lên trước", Tag = "expanded-note", Padding = new Thickness(8, 3, 8, 3), HorizontalAlignment = HorizontalAlignment.Left };
            Grid.SetRow(note, 1);
            CardWindow w = null;
            try
            {
                grid.Children.Remove(content);
                w = new CardWindow(title, content, Resources, FontFamily, FontSize, () => VisibleText(content));
                note.Click += (s, e) => w.BringUp();
                grid.Children.Insert(0, note);
                open.Visibility = end.Visibility = Visibility.Collapsed;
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
                TargetOf(card)?.Refresh();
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
            var box = new ScrollViewer { Content = tb, MaxHeight = LongNoteHeight, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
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
        public ScrollViewer ScrollForTest => _scroll;
        public int CardWindowsForTest => _cardWindows.Count;
        public IEnumerable<CardWindow> OpenCardWindowsForTest => _cardWindows.Values.ToList();
    }
}
