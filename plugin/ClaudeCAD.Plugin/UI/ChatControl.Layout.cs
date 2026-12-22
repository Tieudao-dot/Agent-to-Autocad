using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ClaudeCAD.Plugin.UI
{
    // ChatControl, part: bố cục gọn (FB-1 / FB-2, docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md mục 10): các hàng cuộn ngang
    // (thanh công cụ, gợi ý bước tiếp, chip), dòng trạng thái một dòng, dòng mờ "đang dùng: skill · quy tắc".
    public sealed partial class ChatControl
    {
        /// <summary>Chữ gợi ý bước tiếp dài hơn thì cắt "…" (tooltip có đủ câu).</summary>
        public const double SuggestionMaxWidth = 220;

        private HScrollRow _ctxRow, _suggestionRow, _chipRow;
        private Border _contextStrip;
        private TextBlock _contextText;
        private string _contextShort = "", _contextFull = "";

        /// <summary>Tooltip dòng trạng thái: trạng thái đầy đủ + dòng "Lượt vừa rồi…" (không còn chiếm một dòng riêng).</summary>
        private string StatusTip()
        {
            var parts = new[] { _connection.Text, _usage.Text }.Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
            return parts.Count == 0 ? null : string.Join("\n", parts);
        }

        // ---------------------------------------------------------------- dòng mờ "đang dùng"

        private Border BuildContextStrip()
        {
            _contextText = new TextBlock { FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap };
            Theme.Ref(_contextText, TextBlock.ForegroundProperty, Theme.MutedFg);
            var b = new Border
            {
                Child = _contextText,
                Padding = new Thickness(10, 3, 10, 3),
                Opacity = 0.5,
                Cursor = Cursors.Hand,
                Visibility = Visibility.Collapsed,
                Background = System.Windows.Media.Brushes.Transparent, // nhận chuột cả chỗ trống
                BorderThickness = new Thickness(0, 0, 0, 1),
                ToolTip = null,
            };
            b.MouseEnter += (s, e) => ShowContextFull(true);
            b.MouseLeave += (s, e) => ShowContextFull(false);
            b.MouseLeftButtonUp += (s, e) => { RefreshSkillsPanel(); _skillsPopup.IsOpen = true; };
            return b;
        }

        private void ShowContextFull(bool full)
        {
            _contextStrip.Opacity = full ? 1 : 0.5;
            _contextText.Text = full ? _contextFull : _contextShort;
            _contextText.TextWrapping = full ? TextWrapping.Wrap : TextWrapping.NoWrap;
            if (full)
            {
                Theme.Ref(_contextStrip, Border.BackgroundProperty, Theme.CardBg);
                Theme.Ref(_contextStrip, Border.BorderBrushProperty, Theme.Border);
                Theme.Ref(_contextText, TextBlock.ForegroundProperty, Theme.Fg);
            }
            else
            {
                _contextStrip.Background = System.Windows.Media.Brushes.Transparent;
                _contextStrip.BorderBrush = null;
                Theme.Ref(_contextText, TextBlock.ForegroundProperty, Theme.MutedFg);
            }
        }

        /// <summary>Skill và bộ quy tắc đoạn chat đang dùng; ẩn khi không dùng gì.</summary>
        private void RefreshContextStrip()
        {
            if (_contextStrip == null) return;
            var skills = _skills.Where(k => k.Error == null && _chatSkills.Contains(k.Name)).Select(k => k.Name).ToList();
            bool rules = RuleChipWanted && _ruleName != null && _ruleReview == null; // bộ chờ xem lại: chưa dùng
            var shortParts = new List<string>();
            var fullLines = new List<string> { "Đang dùng trong đoạn chat này:" };
            if (skills.Count > 0)
            {
                shortParts.Add("✦ " + string.Join(", ", skills));
                fullLines.Add("✦ Skill: " + string.Join("; ", skills));
            }
            if (rules)
            {
                shortParts.Add($"📏 {_ruleName} ({_ruleCount})" + (_ruleOn ? "" : " · tắt"));
                fullLines.Add($"📏 Bộ quy tắc: {_ruleName} · {_ruleCount} quy tắc" + (_ruleOn ? " (đang bật)" : " (đang tắt)"));
            }
            fullLines.Add("Bấm để mở bảng skill; quy tắc đổi ở chip 📏 dưới ô nhập.");
            _contextShort = shortParts.Count == 0 ? "" : "Đang dùng: " + string.Join(" · ", shortParts);
            _contextFull = string.Join("\n", fullLines);
            _contextStrip.Visibility = shortParts.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            ShowContextFull(_contextStrip.IsMouseOver);
        }

        // ---------------------------------------------------------------- cho test

        public bool ContextStripVisible => _contextStrip.Visibility == Visibility.Visible;
        public string ContextStripText => _contextShort;
        public string ContextStripFullText => _contextFull;
        public void HoverContextStripForTest(bool on) => ShowContextFull(on);
        public double ContextStripOpacity => _contextStrip.Opacity;
    }
}
