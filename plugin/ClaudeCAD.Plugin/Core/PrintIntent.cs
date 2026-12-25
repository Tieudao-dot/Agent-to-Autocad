using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// FB-16: người dùng có yêu cầu in / xuất PDF không. Chỉ nhận câu rõ ràng; "chuẩn bị trang để in", "khung in", "đọc file PDF"
    /// không phải yêu cầu in. Không chắc thì false: CAD hỏi lại, không tự in.
    /// </summary>
    public static class PrintIntent
    {
        private const RegexOptions O = RegexOptions.Compiled | RegexOptions.CultureInvariant;
        private static readonly Regex MakePdf = new Regex(@"\b(xuat|plot|export|print|in|luu|chuyen|tao|ra|sang|thanh)( (file|ban|ra|thanh|sang|lai|cho|to|tat|ca|moi|cac|trang|ban ve|layout|dang))* pdf\b", O);
        private static readonly Regex Export = new Regex(@"\b(xuat|plot|export|print)\b( \w+){0,8} pdf\b", O);
        private static readonly Regex Plot = new Regex(@"\b(plot|print)\b", O);
        private static readonly Regex No = new Regex(@"\b(khong|chua|dung|khoi|thoi)( \w+){0,2} (in|xuat|plot|print|export)\b", O);
        // từ đứng trước "in" làm nó thành danh từ / mục đích chứ không phải lệnh in
        private static readonly HashSet<string> NotBefore = new HashSet<string> { "may", "khung", "vung", "kho", "ban", "net", "le", "chu", "de", "khi", "luc", "truoc", "sau", "mau", "co", "thiet", "phong", "giay", "layer", "bang", "kieu", "khong", "chua", "dung", "muc", "duoc", "bi", "san", "sang" };

        /// <summary>Tin của người dùng. Dòng "câu hỏi → trả lời" (popup hỏi): câu trả lời quyết định.</summary>
        public static bool Asked(string message)
        {
            foreach (var line in (message ?? "").Split('\n', '.', ';'))
            {
                int arrow = line.IndexOf('→');
                if (arrow < 0) { if (Sentence(line)) return true; continue; }
                string answer = TextMatch.Fold(line.Substring(arrow + 1));
                if (Regex.IsMatch(answer, @"^(khong|chua|thoi|de sau|huy|dung)\b")) continue;
                if (Sentence(line.Substring(arrow + 1)) || Sentence(line.Substring(0, arrow))) return true;
            }
            return false;
        }

        private static bool Sentence(string s)
        {
            string text = (s ?? "").Normalize(System.Text.NormalizationForm.FormC);
            string f = TextMatch.Fold(text, out int[] map);
            if (f.Length == 0 || No.IsMatch(f)) return false;
            if (MakePdf.IsMatch(f) || Export.IsMatch(f) || Plot.IsMatch(f)) return true;
            var w = f.Split(' ');
            for (int i = 0, at = 0; i < w.Length; at += w[i].Length + 1, i++)
            {
                if (w[i] != "in" || (i > 0 && NotBefore.Contains(w[i - 1]))) continue;
                // "tạo trang in A3": trang in là danh từ; "chọn trang, in A3" thì có dấu phẩy ngăn
                if (i > 0 && w[i - 1] == "trang" && text.IndexOf(',', map[at - 2], map[at] - map[at - 2]) < 0) continue;
                if (i + 1 < w.Length)
                {
                    int a = at + w[i].Length + 1;
                    string typed = text.Substring(map[a], map[a + w[i + 1].Length - 1] - map[a] + 1).ToLowerInvariant();
                    if (IsStyle(w[i + 1], typed, i + 2 < w.Length ? w[i + 2] : "")) continue;
                }
                return true;
            }
            return false;
        }

        /// <summary>
        /// FB-33: "in đậm / nghiêng / hoa / thường" là kiểu chữ, không phải lệnh in. Gõ có dấu thì theo đúng dấu ("in dầm D1" là in bản vẽ dầm); gõ không dấu
        /// mà có thể là kiểu chữ thì coi là kiểu chữ, trừ "in hoa don", "in thuong ngay".
        /// </summary>
        private static bool IsStyle(string word, string typed, string next)
        {
            bool Is(string full) => typed == full || typed == word;   // đúng dấu, hoặc gõ không dấu
            switch (word)
            {
                case "dam": return Is("đậm") || typed == "đam";
                case "nghieng": return Is("nghiêng");
                case "hoa": return typed == "hoa" && next != "don";
                case "thuong": return Is("thường") && next != "ngay" && next != "xuyen" && next != "le" && next != "ky";
                default: return false;
            }
        }
    }

    /// <summary>Khổ giấy trong tên của AutoCAD ("ISO_full_bleed_A3_(420.00_x_297.00_MM)") và cách tìm khổ tương ứng ở máy in khác.</summary>
    public static class PaperMedia
    {
        private static readonly Regex Size = new Regex(@"\(([\d.]+)_x_([\d.]+)_(MM|Inches)\)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>(rộng, cao) mm; null = tên không ghi khổ.</summary>
        public static (double w, double h)? SizeOf(string canonical)
        {
            var m = Size.Match(canonical ?? "");
            if (!m.Success || !double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var w) || !double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var h)) return null;
            double k = m.Groups[3].Value.Equals("MM", StringComparison.OrdinalIgnoreCase) ? 1 : 25.4;
            return (w * k, h * k);
        }

        /// <summary>Tên giống hệt, không có thì cùng khổ và cùng chiều (ưu tiên full bleed), rồi cùng khổ khác chiều. null = máy in không có khổ này.</summary>
        public static string Match(IEnumerable<string> available, string wanted) =>
            available.FirstOrDefault(a => a.Equals(wanted, StringComparison.OrdinalIgnoreCase)) ?? (SizeOf(wanted) is (double w, double h) ? Match(available, w, h) : null);

        public static string Match(IEnumerable<string> available, double w, double h)
        {
            bool Near(double a, double b) => Math.Abs(a - b) <= 1.5;
            var same = available.Select(a => (name: a, size: SizeOf(a))).Where(x => x.size != null).ToList();
            string Pick(Func<(double w, double h), bool> fits) => same.Where(x => fits(x.size.Value)).OrderByDescending(x => x.name.IndexOf("full_bleed", StringComparison.OrdinalIgnoreCase) >= 0).Select(x => x.name).FirstOrDefault();
            return Pick(s => Near(s.w, w) && Near(s.h, h)) ?? Pick(s => Near(s.w, h) && Near(s.h, w));
        }
    }
}
