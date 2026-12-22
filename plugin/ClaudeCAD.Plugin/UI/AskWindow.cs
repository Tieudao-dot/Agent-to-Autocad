using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    /// <summary>Một dòng ở phần trên của popup; có Handles thì bấm để xem trên bản vẽ.</summary>
    public sealed class AskRow
    {
        public string Text = "";
        public bool Bold, Warn, Muted;
        public List<string> Handles;
        /// <summary>Khác null: dòng có ô tích (chọn từng mục).</summary>
        public bool? Checked;
        public AskRow() { }
        public AskRow(string text, bool bold = false, bool warn = false, bool muted = false, List<string> handles = null) { Text = text; Bold = bold; Warn = warn; Muted = muted; Handles = handles; }
    }

    /// <summary>Một khối ở phần trên: câu trả lời / bảng (Markdown) và các dòng.</summary>
    public sealed class AskSection
    {
        public string Markdown = "";
        public List<AskRow> Rows = new List<AskRow>();
    }

    /// <summary>Nội dung popup. Trên: Why + Top (giải thích, cuộn được). Dưới: Text + nút (luôn thấy).</summary>
    public sealed class AskView
    {
        public string Glyph = "❓", Title = "Cần thông tin", Counter = "", Text = "", Why = "";
        /// <summary>Chữ cho thông báo Windows; trống = Text.</summary>
        public string Notice = "";
        public readonly List<AskSection> Top = new List<AskSection>();
        public readonly List<(string label, string detail, Action pick)> Options = new List<(string, string, Action)>();
        /// <summary>Trả lời tự gõ; trả false = chưa nhận.</summary>
        public Func<string, bool> Other;
        public Action Zoom, Back;
        /// <summary>Nút một hàng ngang (popup làm xong): Đóng, Hoàn tác…</summary>
        public readonly List<(string label, string tip, Action click)> Buttons = new List<(string, string, Action)>();
        /// <summary>Bấm một dòng có đối tượng.</summary>
        public Action<List<string>> ZoomRow;
    }

    /// <summary>
    /// Popup 2 phần (FB-10, FB-14): trên là giải thích cuộn được, dưới là câu hỏi + nút luôn thấy. Không chặn AutoCAD, không cướp bàn
    /// phím lúc hiện ra. Không gán Enter cho nút nào: gõ dở lệnh AutoCAD không thể thành "Đồng ý".
    /// </summary>
    public sealed class AskWindow : Window
    {
        private readonly DockPanel _root = new DockPanel();
        private readonly WindowTools _tools;
        private ScrollViewer _bottom;

        public AskWindow(ResourceDictionary theme, System.Windows.Media.FontFamily font, double fontSize, bool done = false)
        {
            Title = done ? "ClaudeCAD — đã xong" : "ClaudeCAD — đang chờ cậu trả lời";
            MinWidth = 400; MinHeight = 260;
            ShowActivated = false; ShowInTaskbar = false;
            if (theme != null) Resources.MergedDictionaries.Add(theme);
            Theme.Ref(this, BackgroundProperty, Theme.PanelBg);
            Theme.Ref(this, ForegroundProperty, Theme.Fg);
            if (font != null) FontFamily = font;
            if (fontSize > 0) FontSize = fontSize + 1;
            var frame = new Border { Child = _root, BorderThickness = new Thickness(3) };
            Theme.Ref(frame, Border.BorderBrushProperty, done ? Theme.OkFg : Theme.WarnFg);
            Content = frame;
            _tools = new WindowTools(this, _root, done ? "done" : "ask", 560, 460);
            _tools.ZoomChanged += FitBottom;
            SizeChanged += (s, e) => FitBottom();
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };
        }

        public AskView View { get; private set; }

        /// <summary>Phần dưới không cao quá 65 % cửa sổ (tự cuộn khi quá nhiều lựa chọn), phần trên luôn còn chỗ.</summary>
        private void FitBottom()
        {
            if (_bottom != null && ActualHeight > 0) _bottom.MaxHeight = Math.Max(120, ActualHeight * 0.65 / _tools.Zoom);
        }

        public void Set(AskView v)
        {
            View = v;
            _root.Children.Clear();
            var head = new DockPanel { Margin = new Thickness(16, 12, 12, 6) };
            var big = new Button { Content = "⤢", ToolTip = "Phóng to / thu lại cửa sổ", Tag = "maximize", Padding = new Thickness(6, 0, 6, 1), VerticalAlignment = VerticalAlignment.Top };
            big.Click += (s, e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            DockPanel.SetDock(big, Dock.Right);
            head.Children.Add(big);
            if (v.Counter.Length > 0)
            {
                var n = T(v.Counter, Theme.MutedFg);
                n.Margin = new Thickness(0, 0, 8, 0);
                DockPanel.SetDock(n, Dock.Right);
                head.Children.Add(n);
            }
            var g = T(v.Glyph + "  ", v.Glyph == "✓" ? Theme.OkFg : Theme.WarnFg, true);
            g.FontSize = FontSize + 5;
            DockPanel.SetDock(g, Dock.Left);
            head.Children.Add(g);
            var title = T(v.Title, Theme.Fg, true);
            title.FontSize = FontSize + 3;
            title.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(title);
            DockPanel.SetDock(head, Dock.Top);
            _root.Children.Add(head);

            var bottom = BottomPart(v);
            _bottom = new ScrollViewer { Content = bottom, Tag = "bottom", VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            var top = TopPart(v);
            var line = new Border { Child = _bottom, BorderThickness = new Thickness(0, top != null ? 1 : 0, 0, 0) };
            Theme.Ref(line, Border.BorderBrushProperty, Theme.Border);
            if (top != null) Theme.Ref(line, Border.BackgroundProperty, Theme.CardBg);
            DockPanel.SetDock(line, top != null ? Dock.Bottom : Dock.Top);
            _root.Children.Add(line);
            // con cuối lấp chỗ còn lại
            _root.Children.Add(top != null
                ? (UIElement)new ScrollViewer { Content = top, Tag = "top", VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }
                : new Border());
            FitBottom();
        }

        private StackPanel TopPart(AskView v)
        {
            var p = new StackPanel { Margin = new Thickness(16, 2, 16, 12) };
            if (!string.IsNullOrWhiteSpace(v.Why)) p.Children.Add(T("Vì sao dừng: " + v.Why, Theme.MutedFg));
            foreach (var s in v.Top)
            {
                if (!string.IsNullOrWhiteSpace(s.Markdown))
                {
                    var md = new MarkdownView { FontSize = FontSize, FontFamily = FontFamily, Markdown = s.Markdown, Margin = new Thickness(0, 6, 0, 0) };
                    if (v.ZoomRow != null) md.HandleLinkClicked += h => v.ZoomRow(h);
                    p.Children.Add(md);
                }
                foreach (var r in s.Rows)
                {
                    bool link = r.Handles != null && r.Handles.Count > 0 && v.ZoomRow != null;
                    var t = T(r.Text, link ? Theme.LinkFg : r.Warn ? Theme.WarnFg : r.Muted ? Theme.MutedFg : Theme.Fg, r.Bold);
                    t.Margin = new Thickness(0, r.Bold ? 7 : 2, 0, 0);
                    if (link)
                    {
                        t.Cursor = Cursors.Hand;
                        t.ToolTip = "Bấm để xem trên bản vẽ";
                        t.MouseLeftButtonUp += (o, e) => { e.Handled = true; v.ZoomRow(r.Handles); };
                    }
                    if (r.Checked == null) { p.Children.Add(t); continue; }
                    var line = new DockPanel();
                    var c = new CheckBox { IsChecked = r.Checked, Tag = r, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 6, 0) };
                    c.Checked += (o, e) => r.Checked = true;
                    c.Unchecked += (o, e) => r.Checked = false;
                    DockPanel.SetDock(c, Dock.Left);
                    line.Children.Add(c);
                    line.Children.Add(t);
                    p.Children.Add(line);
                }
            }
            return p.Children.Count > 0 ? p : null;
        }

        private StackPanel BottomPart(AskView v)
        {
            var body = new StackPanel { Margin = new Thickness(16, 10, 16, 14) };
            if (v.Text.Length > 0) body.Children.Add(T(v.Text, Theme.Fg, v.Options.Count > 0 || v.Other != null));
            var opts = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            foreach (var o in v.Options)
            {
                var inner = new StackPanel();
                inner.Children.Add(T(o.label, Theme.Fg, true));
                if (!string.IsNullOrWhiteSpace(o.detail)) inner.Children.Add(T(o.detail, Theme.MutedFg));
                var b = new Button { Content = inner, Tag = o.label, Padding = new Thickness(10, 5, 10, 6), Margin = new Thickness(0, 0, 0, 6), HorizontalContentAlignment = HorizontalAlignment.Left };
                var pick = o.pick;
                b.Click += (s, e) => pick();
                opts.Children.Add(b);
            }
            if (opts.Children.Count > 0) body.Children.Add(opts);

            if (v.Other != null)
            {
                var row = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
                var send = new Button { Content = "Trả lời", Tag = "other-send", Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(6, 0, 0, 0) };
                DockPanel.SetDock(send, Dock.Right);
                row.Children.Add(send);
                var label = T("Khác… ", Theme.MutedFg);
                label.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(label, Dock.Left);
                row.Children.Add(label);
                var box = new TextBox { Tag = "other", Padding = new Thickness(4, 3, 4, 3), VerticalContentAlignment = VerticalAlignment.Center };
                Theme.Ref(box, BackgroundProperty, Theme.InputBg);
                Theme.Ref(box, ForegroundProperty, Theme.Fg);
                Theme.Ref(box, BorderBrushProperty, Theme.Border);
                row.Children.Add(box);
                send.Click += (s, e) => { if (!v.Other(box.Text)) box.Focus(); };
                box.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; v.Other(box.Text); } };
                body.Children.Add(row);
            }

            var links = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            void Link(string t, string tip, Action a)
            {
                if (a == null) return;
                var b = new Button { Content = t, ToolTip = tip, Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 6, 4) };
                b.Click += (s, e) => a();
                links.Children.Add(b);
            }
            foreach (var b in v.Buttons) Link(b.label, b.tip, b.click);
            Link("‹ Câu trước", "Trả lời lại câu trước", v.Back);
            Link("⌖ Xem trên bản vẽ", "Phóng tới và tô sáng các đối tượng liên quan", v.Zoom);
            if (links.Children.Count > 0) body.Children.Add(links);
            return body;
        }

        private static TextBlock T(string text, string color, bool bold = false)
        {
            var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
            if (bold) t.FontWeight = FontWeights.SemiBold;
            Theme.Ref(t, TextBlock.ForegroundProperty, color);
            return t;
        }
    }
}
