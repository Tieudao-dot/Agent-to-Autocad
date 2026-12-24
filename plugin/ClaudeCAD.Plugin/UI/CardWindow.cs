using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    /// <summary>
    /// Cửa sổ lớn của một thẻ / câu trả lời (FB-9): không chặn AutoCAD, đổi kích thước, phóng toàn màn hình, Ctrl + lăn chuột hoặc
    /// A− / A+ đổi cỡ chữ, Esc đóng, nhớ vị trí và cỡ chữ. Nội dung dùng chung bảng màu của khung chat nên đổi theme là đổi theo.
    /// </summary>
    public sealed class CardWindow : Window
    {
        private readonly Border _host;
        private readonly ScrollViewer _scroll;
        private readonly WindowTools _tools;

        /// <summary>Bề rộng tối thiểu của nội dung (bảng nhiều cột): hẹp hơn thì cuộn ngang thay vì bóp cột.</summary>
        public double MinContentWidth { get; set; }
        public double Zoom => _tools.Zoom;
        public double ContentWidth => _host.Width;

        public CardWindow(string title, UIElement content, ResourceDictionary theme, FontFamily font, double fontSize, Func<string> copyText, string key = "card")
        {
            Title = "ClaudeCAD — " + title;
            MinWidth = 400; MinHeight = 260;
            if (theme != null) Resources.MergedDictionaries.Add(theme);
            Theme.Ref(this, BackgroundProperty, Theme.PanelBg);
            Theme.Ref(this, ForegroundProperty, Theme.Fg);
            if (font != null) FontFamily = font;
            if (fontSize > 0) FontSize = fontSize;
            ShowInTaskbar = false;

            _host = new Border { Child = content, Padding = new Thickness(14, 10, 14, 14), HorizontalAlignment = HorizontalAlignment.Left };
            _scroll = new ScrollViewer { Content = _host, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
            _tools = new WindowTools(this, _host, key, 900, 640);
            _tools.ZoomChanged += FitContent;
            _scroll.ScrollChanged += (s, e) => { if (e.ViewportWidthChange != 0) FitContent(); };

            var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(8, 5, 8, 5) };
            Button B(string text, string tip, Action click)
            {
                var b = new Button { Content = text, ToolTip = tip, Padding = new Thickness(8, 1, 8, 2), Margin = new Thickness(4, 0, 0, 0) };
                b.Click += (s, e) => click();
                bar.Children.Add(b);
                return b;
            }
            B("A−", "Chữ nhỏ hơn (Ctrl + lăn chuột)", () => _tools.SetZoom(Zoom - 0.1));
            B("A+", "Chữ to hơn (Ctrl + lăn chuột)", () => _tools.SetZoom(Zoom + 0.1));
            B("⛶ Toàn màn hình", "Phóng toàn màn hình / thu lại", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
            if (copyText != null) B("Copy", "Copy toàn bộ nội dung", () => { try { Clipboard.SetText(copyText() ?? ""); } catch (Exception) { } });
            var top = new Border { Child = bar, BorderThickness = new Thickness(0, 0, 0, 1) };
            Theme.Ref(top, Border.BackgroundProperty, Theme.HeaderBg);
            Theme.Ref(top, Border.BorderBrushProperty, Theme.Border);
            var dock = new DockPanel();
            DockPanel.SetDock(top, Dock.Top);
            dock.Children.Add(top);
            dock.Children.Add(_scroll);
            Content = dock;
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };
        }

        public void SetZoom(double z) => _tools.SetZoom(z);

        private void FitContent()
        {
            if (_scroll.ViewportWidth <= 0) return;
            _host.Width = Math.Max(MinContentWidth, Math.Floor(_scroll.ViewportWidth / Zoom));
        }

        /// <summary>Gỡ nội dung ra để trả về khung chat.</summary>
        public UIElement Release()
        {
            var c = _host.Child;
            _host.Child = null;
            return c;
        }

        public void BringUp()
        {
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }
    }

    /// <summary>Phần dùng chung của các cửa sổ: Ctrl + lăn chuột đổi cỡ chữ, nhớ vị trí / kích thước / cỡ chữ theo tên.</summary>
    public sealed class WindowTools
    {
        private readonly Window _w;
        private readonly FrameworkElement _target;
        private static int _open;

        public double Zoom { get; private set; } = 1;
        public event Action ZoomChanged;

        /// <summary>Vùng làm việc của màn hình đang chứa AutoCAD, đơn vị WPF (bộ điều khiển đặt).</summary>
        public static Func<Rect> WorkArea = () => SystemParameters.WorkArea;

        /// <param name="key">null = cửa sổ tự lo vị trí và kích thước (AskWindow); ở đây chỉ còn cỡ chữ.</param>
        public WindowTools(Window w, FrameworkElement zoomTarget, string key, double width, double height)
        {
            _w = w; _target = zoomTarget;
            w.PreviewMouseWheel += (s, e) =>
            {
                if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
                e.Handled = true;
                SetZoom(Zoom + (e.Delta > 0 ? 0.1 : -0.1));
            };
            if (key == null) return;
            var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            var p = WindowPlacement.Load(key)?.Fit(screen.X, screen.Y, screen.Width, screen.Height, w.MinWidth, w.MinHeight);
            if (p == null) { w.Width = width; w.Height = height; w.WindowStartupLocation = WindowStartupLocation.CenterScreen; }
            else
            {
                w.WindowStartupLocation = WindowStartupLocation.Manual;
                int shift = Math.Min(_open, 6) * 26;   // nhiều cửa sổ cùng loại: xếp so le, không đè khít lên nhau
                w.Left = p.Left + shift; w.Top = p.Top + shift; w.Width = p.Width; w.Height = p.Height;
                if (p.Maximized) w.WindowState = WindowState.Maximized;
                SetZoom(p.Zoom);
            }
            bool counted = false;
            w.Loaded += (s, e) => { if (!counted) { counted = true; _open++; } };
            w.Closing += (s, e) =>
            {
                if (e.Cancel) return;
                var b = w.RestoreBounds;
                if (b.IsEmpty || b.Width <= 0) return;
                new WindowPlacement { Left = b.Left, Top = b.Top, Width = b.Width, Height = b.Height, Zoom = Zoom, Maximized = w.WindowState == WindowState.Maximized }.Save(key);
            };
            w.Closed += (s, e) => { if (counted) { counted = false; _open--; } };
        }

        public void SetZoom(double z)
        {
            Zoom = WindowPlacement.ClampZoom(z);
            _target.LayoutTransform = Zoom == 1 ? Transform.Identity : new ScaleTransform(Zoom, Zoom);
            ZoomChanged?.Invoke();
        }
    }
}
