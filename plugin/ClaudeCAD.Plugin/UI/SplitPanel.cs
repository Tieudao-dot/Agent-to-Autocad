using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace ClaudeCAD.Plugin.UI
{
    /// <summary>
    /// Ruột popup 2 phần (FB-23): tiêu đề, phần giải thích, thanh kéo, phần câu hỏi + nút. Đủ chỗ thì mỗi phần cao đúng nội dung. Thiếu chỗ thì
    /// phần giải thích được ưu tiên: phần câu hỏi chỉ được tối đa Share chiều cao, các lựa chọn tự cuộn; nhưng câu hỏi và hàng nút dưới cùng luôn
    /// thấy. Kéo thanh ở giữa để tự chia lại.
    /// </summary>
    public sealed class SplitPanel : Panel
    {
        public const double DefaultShare = 0.42, MinShare = 0.15, MaxShare = 0.8;
        private const double BarHeight = 7;

        private UIElement _head, _top, _bottom, _options;
        private readonly Thumb _bar;
        private double _share = DefaultShare, _headH, _topH, _barH, _bottomH;

        /// <summary>Phần câu hỏi được cao tới bao nhiêu khi thiếu chỗ.</summary>
        public double Share
        {
            get => _share;
            set { _share = double.IsNaN(value) || value <= 0 ? DefaultShare : Math.Max(MinShare, Math.Min(MaxShare, value)); InvalidateMeasure(); }
        }
        /// <summary>Người dùng đã kéo thanh chia.</summary>
        public event Action Dragged;

        public SplitPanel()
        {
            _bar = new Thumb { Height = BarHeight, Cursor = Cursors.SizeNS, Tag = "split", ToolTip = "Kéo để chia lại hai phần", Focusable = false };
            var grip = new FrameworkElementFactory(typeof(Border));
            grip.SetValue(FrameworkElement.WidthProperty, 44.0);
            grip.SetValue(FrameworkElement.HeightProperty, 3.0);
            grip.SetValue(Border.CornerRadiusProperty, new CornerRadius(1.5));
            grip.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            grip.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            grip.SetResourceReference(Border.BackgroundProperty, Theme.MutedFg);
            var back = new FrameworkElementFactory(typeof(Border));
            back.SetResourceReference(Border.BackgroundProperty, Theme.Border);
            back.AppendChild(grip);
            _bar.Template = new ControlTemplate(typeof(Thumb)) { VisualTree = back };
            _bar.DragDelta += (s, e) =>
            {
                double rest = _topH + _bottomH;
                if (rest <= 0 || Math.Abs(e.VerticalChange) < 0.5) return;
                Share = (_bottomH - e.VerticalChange) / rest;   // tính từ chỗ đang thấy, không phải từ mức tối đa
                Dragged?.Invoke();
            };
        }

        /// <param name="top">null = popup không có phần giải thích.</param>
        /// <param name="options">phần cuộn được nằm trong bottom.</param>
        public void Set(UIElement head, UIElement top, UIElement bottom, UIElement options)
        {
            Children.Clear();
            _head = head; _top = top; _bottom = bottom; _options = options;
            Children.Add(head);
            if (top != null) Children.Add(top);
            Children.Add(bottom);
            if (top != null) Children.Add(_bar);
        }

        protected override Size MeasureOverride(Size size)
        {
            if (_head == null) return new Size();
            var free = new Size(size.Width, double.PositiveInfinity);
            _head.Measure(free);
            _bottom.Measure(free);
            _top?.Measure(free);
            _headH = _head.DesiredSize.Height;
            double top = _top?.DesiredSize.Height ?? 0, bottom = _bottom.DesiredSize.Height;
            double width = Math.Max(_head.DesiredSize.Width, Math.Max(_bottom.DesiredSize.Width, _top?.DesiredSize.Width ?? 0));
            _barH = 0;
            if (double.IsInfinity(size.Height)) { _topH = top; _bottomH = bottom; return new Size(width, _headH + top + bottom); }

            double rest = Math.Max(0, size.Height - _headH);
            if (_top == null) { _topH = 0; _bottomH = rest; }
            else if (top + bottom <= rest) { _bottomH = bottom; _topH = rest - bottom; }
            else
            {
                _barH = Math.Min(BarHeight, rest);
                rest -= _barH;
                double options = _options?.DesiredSize.Height ?? 0;
                double least = Math.Min(bottom - options + Math.Min(options, 60), rest * MaxShare);   // câu hỏi + hàng nút + ít nhất một lựa chọn
                _bottomH = Math.Min(bottom, Math.Max(least, Math.Max(_share * rest, rest - top)));
                _topH = rest - _bottomH;
            }
            _bar.Visibility = _barH > 0 ? Visibility.Visible : Visibility.Collapsed;   // đủ chỗ thì không có gì để chia
            _top?.Measure(new Size(size.Width, _topH));
            _bottom.Measure(new Size(size.Width, _bottomH));
            _bar.Measure(new Size(size.Width, _barH));
            return new Size(width, size.Height);
        }

        protected override Size ArrangeOverride(Size size)
        {
            if (_head == null) return size;
            double y = 0;
            void Put(UIElement e, double h) { if (e != null) e.Arrange(new Rect(0, y, size.Width, Math.Max(0, h))); y += Math.Max(0, h); }
            Put(_head, _headH);
            if (_top != null) { Put(_top, _topH); Put(_bar, _barH); }
            Put(_bottom, Math.Max(_bottomH, size.Height - y));
            return size;
        }
    }
}
