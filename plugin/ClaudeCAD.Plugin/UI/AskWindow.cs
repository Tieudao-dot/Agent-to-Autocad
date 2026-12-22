using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    /// <summary>Nội dung một câu trên popup.</summary>
    public sealed class AskView
    {
        public string Glyph = "❓", Title = "Cần thông tin", Counter = "", Text = "", Why = "";
        public readonly List<(string label, string detail, Action pick)> Options = new List<(string, string, Action)>();
        /// <summary>Trả lời tự gõ; trả false = chưa nhận.</summary>
        public Func<string, bool> Other;
        public Action Zoom, Detail, Back;
    }

    /// <summary>
    /// Popup hỏi khi lượt dừng chờ người dùng (FB-10): viền màu cảnh báo, mỗi lần một câu, không chặn AutoCAD và không cướp bàn phím
    /// lúc hiện ra. Không gán Enter cho nút nào: gõ dở lệnh AutoCAD không thể thành "Đồng ý".
    /// </summary>
    public sealed class AskWindow : Window
    {
        private readonly StackPanel _body = new StackPanel { Margin = new Thickness(16, 12, 16, 14) };

        public AskWindow(ResourceDictionary theme, System.Windows.Media.FontFamily font, double fontSize)
        {
            Title = "ClaudeCAD — đang chờ cậu trả lời";
            MinWidth = 400; MinHeight = 240;
            ShowActivated = false; ShowInTaskbar = false;
            if (theme != null) Resources.MergedDictionaries.Add(theme);
            Theme.Ref(this, BackgroundProperty, Theme.PanelBg);
            Theme.Ref(this, ForegroundProperty, Theme.Fg);
            if (font != null) FontFamily = font;
            if (fontSize > 0) FontSize = fontSize + 1;
            var scroll = new ScrollViewer { Content = _body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            var frame = new Border { Child = scroll, BorderThickness = new Thickness(3) };
            Theme.Ref(frame, Border.BorderBrushProperty, Theme.WarnFg);
            Content = frame;
            new WindowTools(this, _body, "ask", 520, 380);
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };
        }

        public AskView View { get; private set; }

        public void Set(AskView v)
        {
            View = v;
            _body.Children.Clear();
            var head = new DockPanel();
            if (v.Counter.Length > 0)
            {
                var n = T(v.Counter, Theme.MutedFg);
                DockPanel.SetDock(n, Dock.Right);
                head.Children.Add(n);
            }
            var g = T(v.Glyph + "  ", Theme.WarnFg, true);
            g.FontSize = FontSize + 5;
            DockPanel.SetDock(g, Dock.Left);
            head.Children.Add(g);
            var title = T(v.Title, Theme.Fg, true);
            title.FontSize = FontSize + 3;
            title.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(title);
            _body.Children.Add(head);

            var text = T(v.Text, Theme.Fg);
            text.Margin = new Thickness(0, 10, 0, 0);
            _body.Children.Add(text);
            if (!string.IsNullOrWhiteSpace(v.Why))
            {
                var why = T("Vì sao dừng: " + v.Why, Theme.MutedFg);
                why.Margin = new Thickness(0, 6, 0, 0);
                _body.Children.Add(why);
            }
            var opts = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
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
            _body.Children.Add(opts);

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
                _body.Children.Add(row);
            }

            var links = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            void Link(string t, string tip, Action a)
            {
                if (a == null) return;
                var b = new Button { Content = t, ToolTip = tip, Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(0, 0, 6, 0) };
                b.Click += (s, e) => a();
                links.Children.Add(b);
            }
            Link("‹ Câu trước", "Trả lời lại câu trước", v.Back);
            Link("⌖ Xem trên bản vẽ", "Phóng tới và tô sáng các đối tượng liên quan", v.Zoom);
            Link("Xem chi tiết ⤢", "Mở nội dung đầy đủ trong cửa sổ lớn", v.Detail);
            if (links.Children.Count > 0) _body.Children.Add(links);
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
