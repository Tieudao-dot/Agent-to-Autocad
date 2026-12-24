using System;
using System.Windows;
using System.Windows.Controls;

namespace ClaudeCAD.Plugin.UI
{
    // ChatControl, part: ô tick "Tự động làm" cạnh nút Gửi (FB-24, docs/spec-tu-dong-lam.md).
    public sealed partial class ChatControl
    {
        private CheckBox _autoBox;
        private TextBlock _autoLine;
        private bool _settingAuto;

        /// <summary>Người dùng vừa tick / bỏ tick.</summary>
        public event Action<bool> AutoDecideChanged;

        private const string AutoTip = "Tự động làm: cậu duyệt kế hoạch xong thì CAD làm một mạch, không hỏi giữa chừng. Chỗ chưa rõ CAD tự quyết theo bộ quy tắc, bản vẽ gốc, skill, " +
            "kể cả xóa / sửa nhiều đối tượng, rồi liệt kê trong báo cáo cuối. Chỉ áp dụng cho đoạn chat này, tới khi bỏ tick.";

        private CheckBox BuildAutoBox()
        {
            _autoBox = new CheckBox { Content = "Tự động", Tag = "auto-decide", ToolTip = AutoTip, VerticalAlignment = VerticalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 8, 0) };
            ToolTipService.SetShowOnDisabled(_autoBox, true);
            Theme.Ref(_autoBox, ForegroundProperty, Theme.Fg);
            _autoBox.Checked += (s, e) => AutoClicked();
            _autoBox.Unchecked += (s, e) => AutoClicked();
            return _autoBox;
        }

        private TextBlock BuildAutoLine()
        {
            _autoLine = new TextBlock { Text = "⚡ Tự động làm đang bật: duyệt kế hoạch xong CAD không hỏi nữa", Tag = "auto-line", FontSize = 11, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 3), Visibility = Visibility.Collapsed, ToolTip = AutoTip };
            Theme.Ref(_autoLine, TextBlock.ForegroundProperty, Theme.WarnFg);
            return _autoLine;
        }

        private void AutoClicked()
        {
            ShowAuto();
            if (!_settingAuto) AutoDecideChanged?.Invoke(_autoBox.IsChecked == true);
        }

        private void ShowAuto()
        {
            bool on = _autoBox.IsChecked == true;
            _autoBox.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
            _autoLine.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>Trạng thái của đoạn chat vừa mở; không báo ngược lại.</summary>
        public void SetAutoDecide(bool on) => Ui(() =>
        {
            _settingAuto = true;
            try { _autoBox.IsChecked = on; ShowAuto(); }
            finally { _settingAuto = false; }
        });

        /// <summary>Lượt đang chạy giữ nguyên chế độ lúc gửi: đổi được khi lượt xong.</summary>
        private void AutoBusy(bool busy)
        {
            _autoBox.IsEnabled = !busy;
            _autoBox.ToolTip = busy ? "Đổi được khi lượt này xong. Muốn CAD ngừng ngay thì bấm ■ Dừng." : AutoTip;
        }
    }
}
