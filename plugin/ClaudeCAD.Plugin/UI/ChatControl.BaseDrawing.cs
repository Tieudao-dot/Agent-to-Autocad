using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace ClaudeCAD.Plugin.UI
{
    // ChatControl, part: "Bản vẽ gốc" — thẻ chuẩn rút từ bản vẽ gốc để khách duyệt (docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md, G2).
    public sealed partial class ChatControl
    {
        /// <summary>id đề xuất: áp làm chuẩn dự án.</summary>
        public event Action<string> BaseStandardApplyRequested;
        /// <summary>id đề xuất: đưa cỡ chữ vào bộ quy tắc (mở bảng duyệt quy tắc).</summary>
        public event Action<string> BaseStandardRulesRequested;
        /// <summary>id đề xuất: xem bảng chuẩn đầy đủ.</summary>
        public event Action<string> BaseStandardViewRequested;

        /// <summary>Số thẻ chuẩn bản vẽ gốc đã hiện (test).</summary>
        public int BaseStandardCards { get; private set; }

        /// <summary>Thẻ "Chuẩn từ bản vẽ gốc": tóm tắt, chỗ lệch với skill, mục bị bỏ, nút duyệt. Chưa áp dụng cho tới khi bấm.</summary>
        public void AddBaseStandardCard(string id, string file, List<string> layers, List<string> texts, List<string> differences, List<string> rejected, List<string> sheet = null) => Ui(() =>
        {
            var stack = new StackPanel();
            var t = new TextBlock { Text = "Chuẩn từ bản vẽ gốc: " + file, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            Theme.Ref(t, TextBlock.ForegroundProperty, Theme.Fg);
            stack.Children.Add(t);
            // khung chat hiện vài dòng đầu; cửa sổ lớn (⤢) hiện đủ
            var onlyBig = new List<UIElement>();
            var onlySmall = new List<UIElement>();
            void Line(string text, bool warn = false, List<UIElement> where = null)
            {
                var b = MutedText(text);
                b.TextWrapping = TextWrapping.Wrap;
                b.FontSize = 11;
                if (warn) Theme.Ref(b, TextBlock.ForegroundProperty, Theme.WarnFg);
                stack.Children.Add(b);
                if (where != null) where.Add(b);
                if (where == onlyBig) b.Visibility = Visibility.Collapsed;
            }
            void Rows(List<string> items, int show, string lead, string rest, bool warn = false)
            {
                for (int i = 0; i < items.Count; i++) Line(lead + items[i], warn, i < show ? null : onlyBig);
                if (items.Count > show) Line(string.Format(rest, items.Count - show), warn, onlySmall);
            }
            Line($"{layers.Count} layer · {texts.Count} cỡ chữ. Màu / nét lấy từ bản vẽ; \"dùng cho\" do CAD diễn giải, cậu kiểm lại.");
            Rows(layers, 8, "• ", "• … và {0} layer khác (bấm ⤢ hoặc Xem bảng)");
            Rows(texts, 6, "• ", "• … và {0} cỡ chữ khác (bấm ⤢)");
            sheet = sheet ?? new List<string>();
            Rows(sheet, 6, "• ", "• … và {0} mục trình bày tờ khác (bấm ⤢)");
            if (differences.Count > 0)
            {
                Line($"Khác chuẩn của skill ({differences.Count}): khi vẽ, bản vẽ gốc thắng skill (bộ quy tắc đứng trên cả hai).", true);
                Rows(differences, 6, "  – ", "  – … và {0} chỗ khác (bấm ⤢)", true);
            }
            if (rejected.Count > 0) Line("Bỏ (không có trong bản vẽ): " + string.Join("; ", rejected.Take(5)) + (rejected.Count > 5 ? "…" : ""), false, onlySmall);
            if (rejected.Count > 0) Line("Bỏ (không có trong bản vẽ): " + string.Join("; ", rejected), false, onlyBig);
            var row = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            var apply = new Button { Content = "Dùng làm chuẩn dự án", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 6, 4), FontWeight = FontWeights.SemiBold,
                ToolTip = "Lưu thành chuẩn của dự án: công cụ vẽ theo bảng layer này, chữ tự lấy chiều cao, Tự kiểm báo chỗ sai (thắng skill khi khác; bộ quy tắc đứng trên)" };
            var rules = new Button { Content = "Thêm cỡ chữ vào bộ quy tắc", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 6, 4), IsEnabled = texts.Count > 0,
                ToolTip = "Mở bảng duyệt quy tắc với các cỡ chữ này (đo được: kiểm sau lượt vẽ và nút Kiểm tra bản vẽ)" };
            var view = new Button { Content = "Xem bảng", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 6, 4), ToolTip = "Mở bảng chuẩn đầy đủ (Markdown)" };
            var status = MutedText("");
            apply.Click += (s, e) => { apply.IsEnabled = false; status.Text = "  → đã lưu làm chuẩn dự án"; BaseStandardApplyRequested?.Invoke(id); };
            rules.Click += (s, e) => BaseStandardRulesRequested?.Invoke(id);
            view.Click += (s, e) => BaseStandardViewRequested?.Invoke(id);
            row.Children.Add(apply);
            row.Children.Add(rules);
            row.Children.Add(view);
            row.Children.Add(status);
            stack.Children.Add(row);
            PlaceCard(Card(stack, "base-standard", big => Swap(onlyBig, onlySmall, big)));
            BaseStandardCards++;
            var ask = new List<AskRow> { new AskRow($"{layers.Count} layer · {texts.Count} cỡ chữ. \"Dùng cho\" do CAD diễn giải, cậu kiểm lại.") };
            void Group(string title, List<string> items, bool warn = false)
            {
                if (items.Count == 0) return;
                ask.Add(new AskRow(title, bold: true));
                ask.AddRange(items.Select(x => new AskRow("• " + x, warn: warn)));
            }
            Group("Layer", layers);
            Group("Cỡ chữ", texts);
            Group("Trình bày tờ", sheet);
            Group("Khác chuẩn của skill (bản vẽ gốc thắng)", differences, true);
            Group("Bỏ vì không có trong bản vẽ", rejected);
            AskByCard("❓", "Chuẩn từ bản vẽ gốc: " + file, "Dùng bảng này làm chuẩn dự án?", "", ask, null, new[] { apply },
                (apply, "Dùng làm chuẩn dự án", "CAD vẽ theo từ lượt sau"), (rules, "Thêm cỡ chữ vào bộ quy tắc", "Mở bảng duyệt quy tắc"));
        });
    }
}
