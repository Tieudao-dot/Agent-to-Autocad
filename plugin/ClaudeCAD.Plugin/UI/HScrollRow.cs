using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ClaudeCAD.Plugin.UI
{
    /// <summary>Hàng ngang (StackPanel) báo khi thêm / bớt phần tử, để hàng cuộn tự ẩn khi trống.</summary>
    public sealed class RowPanel : StackPanel
    {
        public event Action ChildrenChanged;

        public RowPanel() { Orientation = Orientation.Horizontal; }

        protected override void OnVisualChildrenChanged(DependencyObject visualAdded, DependencyObject visualRemoved)
        {
            base.OnVisualChildrenChanged(visualAdded, visualRemoved);
            ChildrenChanged?.Invoke();
        }
    }

    /// <summary>
    /// Một hàng ngang không xuống dòng (FB-1 / FB-2, docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md mục 10): thiếu chỗ thì cuộn
    /// ngang, không có thanh cuộn của Windows; mũi tên ‹ › ở hai đầu chỉ hiện khi phía đó còn nội dung bị che; lăn chuột trên
    /// hàng (có hay không Shift) và kéo cảm ứng cũng cuộn. Hàng tự ẩn khi không có phần tử hoặc khi Items bị ẩn.
    /// </summary>
    public sealed class HScrollRow : Grid
    {
        public const double ArrowWidth = 18;

        public RowPanel Items { get; }
        public ScrollViewer Viewer { get; }
        public Button Left { get; }
        public Button Right { get; }

        public HScrollRow(RowPanel items)
        {
            Items = items;
            Viewer = new ScrollViewer
            {
                Content = items,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                PanningMode = PanningMode.HorizontalOnly,
                Focusable = false,
            };
            Children.Add(Viewer);
            Left = Arrow("‹", "Cuộn sang trái", HorizontalAlignment.Left, -1);
            Right = Arrow("›", "Cuộn sang phải", HorizontalAlignment.Right, 1);
            Children.Add(Left);
            Children.Add(Right);
            Viewer.ScrollChanged += (s, e) => UpdateArrows();
            Viewer.PreviewMouseWheel += OnWheel;
            items.ChildrenChanged += Sync;
            DependencyPropertyDescriptor.FromProperty(VisibilityProperty, typeof(RowPanel)).AddValueChanged(items, (s, e) => Sync());
            Sync();
        }

        private Button Arrow(string glyph, string tip, HorizontalAlignment side, int dir)
        {
            var b = new Button
            {
                Content = glyph,
                ToolTip = tip,
                Width = ArrowWidth,
                Padding = new Thickness(0, 0, 0, 2),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = side,
                VerticalAlignment = VerticalAlignment.Stretch,
                BorderThickness = new Thickness(side == HorizontalAlignment.Left ? 0 : 1, 0, side == HorizontalAlignment.Left ? 1 : 0, 0),
                Focusable = false,
                Cursor = Cursors.Hand,
                Visibility = Visibility.Collapsed,
            };
            Theme.Ref(b, Control.BackgroundProperty, Theme.HeaderBg);
            Theme.Ref(b, Control.ForegroundProperty, Theme.Fg);
            Theme.Ref(b, Control.BorderBrushProperty, Theme.Border);
            b.Click += (s, e) => ScrollBy(dir * Math.Max(60, Viewer.ViewportWidth * 0.8));
            return b;
        }

        public void ScrollBy(double dx) => Viewer.ScrollToHorizontalOffset(Math.Max(0, Math.Min(Viewer.ScrollableWidth, Viewer.HorizontalOffset + dx)));

        private void OnWheel(object sender, MouseWheelEventArgs e)
        {
            if (Viewer.ScrollableWidth <= 0 || (Keyboard.Modifiers & ModifierKeys.Control) != 0) return; // Ctrl+lăn = phóng chữ
            ScrollBy(-e.Delta * 0.5);
            e.Handled = true;
        }

        private void Sync()
        {
            Visibility = Items.Visibility == Visibility.Visible && Items.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateArrows();
        }

        /// <summary>‹ khi đã cuộn khỏi đầu hàng; › khi còn nội dung bên phải.</summary>
        public void UpdateArrows()
        {
            Left.Visibility = Viewer.HorizontalOffset > 0.5 ? Visibility.Visible : Visibility.Collapsed;
            Right.Visibility = Viewer.HorizontalOffset < Viewer.ScrollableWidth - 0.5 ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
