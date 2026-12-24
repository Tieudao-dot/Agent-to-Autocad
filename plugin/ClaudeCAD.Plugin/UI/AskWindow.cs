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
        private readonly SplitPanel _root = new SplitPanel();
        private readonly WindowTools _tools;
        private readonly Border _frame;
        private readonly string _key;
        private string _sizeKey;            // popup ngắn và popup dài nhớ kích thước riêng
        private Rect _placed;               // chỗ và kích thước plugin đặt lần cuối
        private bool _hasTop, _userSized, _viewChanged, _placing;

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
            var frame = _frame = new Border { Child = _root, BorderThickness = new Thickness(3) };
            Theme.Ref(frame, Border.BorderBrushProperty, done ? Theme.OkFg : Theme.WarnFg);
            Content = frame;
            _key = done ? "done" : "ask";
            _tools = new WindowTools(this, _root, null, 0, 0);
            _tools.ZoomChanged += () => _viewChanged = true;
            _root.Dragged += () => _viewChanged = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            SizeChanged += (s, e) =>
            {
                if (!_placing && IsLoaded && WindowState == WindowState.Normal && (Math.Abs(ActualWidth - _placed.Width) > 2 || Math.Abs(ActualHeight - _placed.Height) > 2)) _userSized = true;
            };
            Loaded += (s, e) => Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() => FitToContent(true)));   // đo lại khi cửa sổ đã có khung thật
            Closing += (s, e) => { if (!e.Cancel) Remember(); };
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };
        }

        public AskView View { get; private set; }

        // ------------------------------------------------------------------ kích thước theo nội dung (FB-23)

        /// <summary>Phần không phải nội dung: thanh tiêu đề, viền.</summary>
        private Size Chrome()
        {
            if (IsLoaded && WindowState == WindowState.Normal && _frame.ActualWidth > 0) return new Size(ActualWidth - _frame.ActualWidth, ActualHeight - _frame.ActualHeight);
            return new Size(2 * SystemParameters.ResizeFrameVerticalBorderWidth + 8, SystemParameters.WindowCaptionHeight + 2 * SystemParameters.ResizeFrameHorizontalBorderHeight + 8);
        }

        private double HeightAt(double width)
        {
            var c = Chrome();
            _frame.Measure(new Size(Math.Max(50, width - c.Width), double.PositiveInfinity));
            double h = _frame.DesiredSize.Height + c.Height;
            _frame.InvalidateMeasure();
            return h;
        }

        private static Rect Area()
        {
            try { var r = WindowTools.WorkArea(); if (r.Width > 100 && r.Height > 100) return r; } catch (Exception ex) { Logger.Warn("work area: " + ex.Message); }
            return SystemParameters.WorkArea;
        }

        private void Place()
        {
            var view = WindowPlacement.Load(_key + "-view");
            if (view != null) { _tools.SetZoom(view.Zoom); _root.Share = view.Split; }
            _viewChanged = false;
            var area = Area();
            var size = WindowPlacement.SizeFor(HeightAt(Math.Min(WindowPlacement.NarrowWidth, area.Width)), HeightAt, _hasTop, area.Width, area.Height, MinWidth, MinHeight);
            _sizeKey = size.isLong ? _key + "-long" : _key + "-short";
            var saved = WindowPlacement.Load(_sizeKey);
            if (saved != null)
            {
                _userSized = !saved.Auto;
                if (saved.Auto) { saved.Width = size.width; saved.Height = size.height; }
                saved = saved.Fit(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight, MinWidth, MinHeight);
                Put(new Rect(saved.Left, saved.Top, saved.Width, saved.Height));
                if (saved.Maximized) WindowState = WindowState.Maximized;
            }
            else Put(new Rect(area.Left + (area.Width - size.width) / 2, area.Top + (area.Height - size.height) / 2, size.width, size.height));
        }

        private void Put(Rect r)
        {
            // đổi Width xong là SizeChanged chạy ngay, lúc đó Height còn cũ: không phải người dùng kéo
            _placing = true;
            try { _placed = r; Left = r.Left; Top = r.Top; Width = r.Width; Height = r.Height; }
            finally { _placing = false; }
        }

        /// <summary>Đổi nội dung khi popup đang mở (câu kế, việc xong kế): chỉ nới ra cho đủ, không co lại; đã tự kéo kích thước thì giữ nguyên.</summary>
        private void FitToContent(bool exact)
        {
            if (_sizeKey == null || _userSized || WindowState != WindowState.Normal) return;
            var area = Area();
            var size = WindowPlacement.SizeFor(HeightAt(Math.Min(WindowPlacement.NarrowWidth, area.Width)), HeightAt, _hasTop, area.Width, area.Height, MinWidth, MinHeight);
            if (size.isLong) _sizeKey = _key + "-long";   // popup ngắn vừa thành dài: không nhớ cỡ này cho popup ngắn
            double w = exact ? size.width : Math.Max(size.width, _placed.Width), h = exact ? size.height : Math.Max(size.height, _placed.Height);
            if (Math.Abs(w - _placed.Width) <= 2 && Math.Abs(h - _placed.Height) <= 2) return;
            // nở đều từ giữa, không ra ngoài màn hình
            double left = Left - (w - _placed.Width) / 2, top = Top - (h - _placed.Height) / 2;
            var moved = new Vector(Left - _placed.Left, Top - _placed.Top);
            var r = new Rect(Math.Max(area.Left, Math.Min(left, area.Right - w)), Math.Max(area.Top, Math.Min(top, area.Bottom - h)), w, h);
            Put(r);
            _placed.Offset(-moved);   // đã dời chỗ thì lúc đóng vẫn được nhớ là đã dời
        }

        private void Remember()
        {
            if (_viewChanged) new WindowPlacement { Width = 1, Height = 1, Zoom = _tools.Zoom, Split = _root.Share }.Save(_key + "-view");   // cỡ chữ và thanh chia: chung cho popup ngắn và dài
            var b = RestoreBounds;
            if (_sizeKey == null || b.IsEmpty || b.Width <= 0) return;
            bool max = WindowState == WindowState.Maximized, moved = Math.Abs(b.Left - _placed.Left) > 2 || Math.Abs(b.Top - _placed.Top) > 2;
            if (_userSized || moved || max || WindowPlacement.Load(_sizeKey) != null)
                new WindowPlacement { Left = b.Left, Top = b.Top, Width = b.Width, Height = b.Height, Maximized = max, Auto = !_userSized }.Save(_sizeKey);
        }

        public void Set(AskView v)
        {
            View = v;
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
            var top = TopPart(v);
            _hasTop = top != null;
            var bottom = BottomPart(v, out var options);
            var line = new Border { Child = bottom, BorderThickness = new Thickness(0, top != null ? 1 : 0, 0, 0) };
            Theme.Ref(line, Border.BorderBrushProperty, Theme.Border);
            if (top != null) Theme.Ref(line, Border.BackgroundProperty, Theme.CardBg);
            _root.Set(head, top == null ? null : new ScrollViewer { Content = top, Tag = "top", VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }, line, options);
            if (_sizeKey == null) Place(); else FitToContent(false);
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

        /// <summary>Câu hỏi đứng yên ở trên, "Khác…" và hàng nút đứng yên ở dưới, các lựa chọn ở giữa tự cuộn khi thiếu chỗ.</summary>
        private DockPanel BottomPart(AskView v, out ScrollViewer options)
        {
            var body = new DockPanel { Tag = "bottom", Margin = new Thickness(16, 8, 16, 10), LastChildFill = true };
            if (v.Text.Length > 0)
            {
                // câu hỏi dài bất thường (hơn khoảng 10 dòng) thì cuộn, để các nút vẫn còn chỗ
                var q = new ScrollViewer { Content = T(v.Text, Theme.Fg, v.Options.Count > 0 || v.Other != null), Tag = "question", MaxHeight = Math.Max(140, FontSize * 14), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
                DockPanel.SetDock(q, Dock.Top);
                body.Children.Add(q);
            }
            var foot = new StackPanel();
            DockPanel.SetDock(foot, Dock.Bottom);
            body.Children.Add(foot);
            var opts = new StackPanel { Margin = new Thickness(0, 7, 0, 0) };
            foreach (var o in v.Options)
            {
                var inner = new StackPanel();
                inner.Children.Add(T(o.label, Theme.Fg, true));
                if (!string.IsNullOrWhiteSpace(o.detail)) { var d = T(o.detail, Theme.MutedFg); d.FontSize = Math.Max(10, FontSize - 2); inner.Children.Add(d); }
                var b = new Button { Content = inner, Tag = o.label, Padding = new Thickness(10, 3, 10, 4), Margin = new Thickness(0, 0, 0, 3), HorizontalContentAlignment = HorizontalAlignment.Left };
                var pick = o.pick;
                b.Click += (s, e) => pick();
                opts.Children.Add(b);
            }

            if (v.Other != null)
            {
                var row = new DockPanel { Margin = new Thickness(0, 3, 0, 0) };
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
                foot.Children.Add(row);
            }

            var links = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            void Link(string t, string tip, Action a)
            {
                if (a == null) return;
                var b = new Button { Content = t, ToolTip = tip, Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 6, 4) };
                b.Click += (s, e) => a();
                links.Children.Add(b);
            }
            foreach (var b in v.Buttons) Link(b.label, b.tip, b.click);
            Link("‹ Quay lại", "Về bước trước", v.Back);
            Link("⌖ Xem trên bản vẽ", "Phóng tới và tô sáng các đối tượng liên quan", v.Zoom);
            if (links.Children.Count > 0) foot.Children.Add(links);
            options = new ScrollViewer { Content = opts, Tag = "options", VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            body.Children.Add(options);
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
