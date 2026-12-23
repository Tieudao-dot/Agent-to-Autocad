using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    /// <summary>Một bộ quy tắc của dự án trên chip / menu / thẻ.</summary>
    public sealed class RuleChip
    {
        public readonly string Id, Name, Review;
        public readonly int Rules;
        public readonly bool On;
        public readonly List<string> Tags;
        /// <param name="review">khác null: máy khác sửa / chưa duyệt trên máy này, chưa dùng.</param>
        public RuleChip(string id, string name, int rules, bool on, List<string> tags = null, string review = null) { Id = id; Name = name; Rules = rules; On = on; Tags = tags ?? new List<string>(); Review = review; }
        public string Label => string.Join(" ", new[] { Name }.Concat(Tags));
    }

    // ChatControl, part: thẻ chọn bộ quy tắc của dự án, các cách thêm bộ quy tắc (FB-13).
    public sealed partial class ChatControl
    {
        public event Action RuleFileImportRequested, RuleRescanRequested, RuleTemplateRequested, RuleAskCadRequested;
        /// <summary>Bản xem (.md / .docx) plugin từng xuất mà mất file dữ liệu: đọc lại thành bộ quy tắc.</summary>
        public event Action<string> RuleViewRestoreRequested;

        /// <summary>Các mục thêm bộ quy tắc, có trong menu 📏 dù dự án đã có bộ quy tắc hay chưa.</summary>
        private List<MenuItem> RuleAddItems()
        {
            var items = new List<MenuItem>();
            void Add(string header, string tip, Action a) { var m = new MenuItem { Header = header, ToolTip = tip }; m.Click += (s, e) => a(); items.Add(m); }
            Add("Thêm bộ quy tắc từ file…", "Excel đúng cột mẫu: vào thẳng bảng duyệt, không tốn token. Word / PDF tiêu chuẩn: CAD đọc rồi đề xuất bảng", () => RuleFileImportRequested?.Invoke());
            Add("Tìm điều khoản để tạo quy tắc (🔍)…", "Tìm trong tài liệu dự án, tích điều khoản rồi bấm Tạo quy tắc", () => SearchRequested?.Invoke());
            Add("Nhờ CAD lập từ tài liệu dự án", "Soạn sẵn câu nhờ CAD rà soát tài liệu; cậu xem rồi mới gửi", () => RuleAskCadRequested?.Invoke());
            Add("Tải file Excel mẫu…", "File có sẵn đúng cột để điền quy tắc", () => RuleTemplateRequested?.Invoke());
            Add("Quét lại thư mục quy tắc", "Đọc lại các bộ quy tắc trong thư mục \"" + RuleExport.FolderName + "\" của dự án", () => RuleRescanRequested?.Invoke());
            return items;
        }

        /// <summary>Chữ các mục thêm bộ quy tắc (test).</summary>
        public List<string> RuleAddItemsForTest() => RuleAddItems().Select(m => (string)m.Header).ToList();

        /// <summary>Thẻ "Dự án có N bộ quy tắc": mọi bộ đã duyệt tự bật, mỗi bộ một nút tắt / dùng lại.</summary>
        public void AddRuleSetsCard(string project, string folder, List<RuleChip> sets, List<string> views, List<string> others, List<string> problems) => Ui(() =>
        {
            var stack = new StackPanel();
            stack.Children.Add(IconLine("📏", Theme.Fg, sets.Count == 0 ? $"Dự án \"{project}\" chưa có bộ quy tắc nào" : $"Dự án \"{project}\" có {sets.Count} bộ quy tắc" + (sets.Any(s => s.On && s.Review == null) ? $", đã bật {sets.Count(s => s.On && s.Review == null)} bộ" : ", chưa bật bộ nào"), true));
            void Line(string text, string color)
            {
                var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 11, Margin = new Thickness(0, 3, 0, 0) };
                Theme.Ref(t, TextBlock.ForegroundProperty, color);
                stack.Children.Add(t);
            }
            Button Row(string text, string detail, string button, string tip, Action a)
            {
                var row = new DockPanel { Margin = new Thickness(0, 5, 0, 0) };
                var b = new Button { Content = button, ToolTip = tip, Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
                DockPanel.SetDock(b, Dock.Right);
                b.Click += (s, e) => a();
                row.Children.Add(b);
                var info = new StackPanel();
                var n = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
                Theme.Ref(n, TextBlock.ForegroundProperty, Theme.Fg);
                info.Children.Add(n);
                if (detail != null)
                {
                    var d = new TextBlock { Text = detail, TextWrapping = TextWrapping.Wrap, FontSize = 11 };
                    Theme.Ref(d, TextBlock.ForegroundProperty, Theme.WarnFg);
                    info.Children.Add(d);
                }
                row.Children.Add(info);
                stack.Children.Add(row);
                return b;
            }
            foreach (var s in sets)
            {
                if (s.Review != null)
                {
                    Row($"{s.Label} · {s.Rules} quy tắc", "⚠ Bộ này do máy khác tạo hoặc sửa: cần cậu xem lại trước khi dùng", "Xem lại và dùng", "Mở bảng duyệt; bấm Lưu ở đó thì bộ này mới được dùng", () => RuleSetEditRequested?.Invoke(s.Id));
                    continue;
                }
                bool on = s.On;
                Button me = null;
                me = Row($"{s.Label} · {s.Rules} quy tắc", null, on ? "Tắt" : "Dùng", "Bật / tắt bộ này cho đoạn chat này: CAD vẽ theo và kiểm bản vẽ theo các bộ đang bật",
                    () => { on = !on; me.Content = on ? "Tắt" : "Dùng"; RuleSetSwitched?.Invoke(s.Id, on); });
            }
            foreach (var v in views)
                Row(Path.GetFileName(v), "Bản xem của một bộ quy tắc, file dữ liệu đã mất", "Khôi phục", "Đọc lại bảng trong file này; xem bảng duyệt rồi Lưu", () => RuleViewRestoreRequested?.Invoke(v));
            if (others.Count > 0)
                Line($"Trong thư mục quy tắc còn file chưa dùng được: {string.Join(", ", others)}. Plugin không tự đọc file cậu đặt vào đó: bấm Thêm từ file…", Theme.WarnFg);
            foreach (var x in problems.Take(5)) Line("⚠ " + x, Theme.WarnFg);
            if (sets.Count == 0)
            {
                Line("Plugin tìm bộ quy tắc ở: " + (folder ?? "(dự án chưa có thư mục)") + "\\*" + ProjectRules.DataExtension + ". File này do plugin tạo khi cậu bấm Lưu trong bảng duyệt.", Theme.MutedFg);
                Line("Ba cách tạo bộ quy tắc:", Theme.Fg);
            }
            var row2 = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            foreach (var m in RuleAddItems())
            {
                string h = (string)m.Header;
                if (sets.Count > 0 && !h.StartsWith("Thêm bộ", StringComparison.Ordinal)) continue;   // đã có bộ: chỉ cần lối thêm từ file
                var b = SmallButton(h, (string)m.ToolTip);
                b.Margin = new Thickness(0, 0, 6, 4);
                b.Click += (s, e) => m.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                row2.Children.Add(b);
            }
            stack.Children.Add(row2);
            AppendMessage(NoticeCard(stack, "rule-sets"));
            ScrollToEnd();
        });
    }
}
