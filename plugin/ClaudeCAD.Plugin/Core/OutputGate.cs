using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Người dùng có yêu cầu lưu bản vẽ không (cùng cách với PrintIntent). Không chắc thì false: hỏi lại.</summary>
    public static class SaveIntent
    {
        private const RegexOptions O = RegexOptions.Compiled | RegexOptions.CultureInvariant;
        private static readonly Regex No = new Regex(@"\b(khong|chua|dung|khoi|thoi)( \w+){0,2} (luu|save|qsave|saveas)\b", O);
        // "lưu ý", "lưu thành skill", "bản lưu", "trước khi lưu"… không phải lệnh lưu bản vẽ
        private static readonly Regex Other = new Regex(@"^( (y|luong|tru|thong|vuc)\b|( \w+){0,6} (skill|macro)\b|( \w+){0,3} (mau|chuan|quy tac|bo quy|ghi chu|pdf|anh|layer|block|style)\b)", O);
        private static readonly HashSet<string> NotBefore = new HashSet<string> { "ban", "da", "khi", "luc", "truoc", "sau", "de", "duoc", "bi", "tu", "nut", "lenh", "can", "noi", "cho" };
        private static readonly Regex Verb = new Regex(@"\b(luu|save|qsave|saveas)\b", O);

        public static bool Asked(string text)
        {
            foreach (var line in (text ?? "").Split('\n', ';'))
            {
                int arrow = line.IndexOf('→');
                if (arrow >= 0 && Regex.IsMatch(TextMatch.Fold(line.Substring(arrow + 1)).Trim(), @"^(khong|chua|thoi|de sau|huy|dung)\b")) continue;
                string f = TextMatch.Fold(line);
                if (No.IsMatch(f)) continue;
                foreach (Match m in Verb.Matches(f))
                {
                    string before = f.Substring(0, m.Index).TrimEnd().Split(' ').Last();
                    if (!NotBefore.Contains(before) && !Other.IsMatch(f.Substring(m.Index + m.Length))) return true;
                }
            }
            return false;
        }
    }

    /// <summary>Người dùng có yêu cầu xuất ra Excel không. "đọc file excel này" thì không. ("khỏi" bỏ dấu trùng với "khối" lượng nên không xét.)</summary>
    public static class ExcelIntent
    {
        private const RegexOptions O = RegexOptions.Compiled | RegexOptions.CultureInvariant;
        private static readonly Regex Want = new Regex(@"\b(xuat|export|ghi|luu|chuyen|tao|lap|lam|ra|sang|thanh)\b( \w+){0,8} (excel|xlsx)\b", O);
        private static readonly Regex No = new Regex(@"\b(khong|chua|dung|thoi)( \w+){0,2} (xuat|export|ghi|luu|chuyen|tao|lap|lam|ra)\b", O);

        public static bool Asked(string text)
        {
            foreach (var line in (text ?? "").Split('\n', ';'))
            {
                int arrow = line.IndexOf('→');
                if (arrow >= 0 && Regex.IsMatch(TextMatch.Fold(line.Substring(arrow + 1)).Trim(), @"^(khong|chua|thoi|de sau|huy|dung)\b")) continue;
                string f = Regex.Replace(TextMatch.Fold(line), @"[^\w]+", " ");
                if (!No.IsMatch(f) && Want.IsMatch(f)) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Công cụ đưa thứ gì ra ngoài bản vẽ chỉ chạy khi người dùng đã yêu cầu, vì Hoàn tác lượt không gỡ được. Chặn theo tên công cụ, không theo chữ
    /// AI viết; nghi ngờ thì hỏi. Áp ở mọi chế độ, có tick Tự động làm hay không (chủ dự án chọn 23/12).
    /// </summary>
    public static class OutputGate
    {
        /// <summary>Mọi công cụ ghi file / in của trợ lý. Thêm công cụ loại này thì thêm vào đây (có test nhắc).</summary>
        public static readonly HashSet<string> Tools = new HashSet<string>(StringComparer.Ordinal) { "plot_pdf", "save_drawing", "export_excel", "folder_edit", "convert_fonts", "folder_plot", "sheet_rules", "finish_comments", "folder_submit" };

        /// <summary>Luôn phải hỏi bằng thẻ, dù tin nhắn đã nhắc tới: sửa file đang đóng (U không gỡ được), đổi hàng loạt chữ font cũ.</summary>
        public static readonly HashSet<string> CardOnly = new HashSet<string>(StringComparer.Ordinal) { "folder_edit", "convert_fonts", "sheet_rules", "finish_comments", "folder_submit" };

        /// <summary>Lần gọi này có thật sự ghi không: folder_edit plan, convert_fonts preview chỉ đọc.</summary>
        public static bool Applies(string tool, Dictionary<string, object> p)
        {
            if (!Tools.Contains(tool)) return false;
            string action = p != null && p.TryGetValue("action", out var a) ? a as string : null;
            switch (tool)
            {
                case "folder_edit": case "folder_plot": case "finish_comments": case "folder_submit": return action == "run";
                case "convert_fonts": return action == "apply";
                case "sheet_rules": return action == "save";
                default: return true;
            }
        }

        /// <summary>folder_plot ghi đè PDF đã có: phải được đồng ý trên thẻ (thẻ liệt kê các file sẽ bị thay).</summary>
        public static string OverwriteRefusal(string tool, Dictionary<string, object> p, string agreedTool) =>
            tool == "folder_plot" && p != null && p.TryGetValue("overwrite", out var o) && o is bool b && b && agreedTool != tool ? "người dùng chưa đồng ý ghi đè các file PDF đã có" : null;

        /// <param name="path">đường dẫn AI đưa vào (null = chỗ mặc định: lưu đè chính bản vẽ, PDF cạnh bản vẽ).</param>
        /// <param name="current">đường dẫn bản vẽ đang mở.</param>
        /// <param name="message">tin của lượt; <paramref name="agreed"/>: nội dung thẻ / kế hoạch vừa được đồng ý; <paramref name="agreedTool"/>: công cụ của thẻ đó.</param>
        /// <returns>null = được chạy; khác null = vì sao phải hỏi.</returns>
        public static string Refusal(string tool, string path, string current, Func<string, bool> exists, string message, string agreed, string agreedTool)
        {
            if (!Tools.Contains(tool)) return null;
            if (CardOnly.Contains(tool)) return agreedTool == tool ? null : "người dùng chưa đồng ý trên thẻ hỏi";
            bool plot = tool == "plot_pdf" || tool == "folder_plot";
            Func<string, bool> intent = plot ? PrintIntent.Asked : tool == "export_excel" ? ExcelIntent.Asked : (Func<string, bool>)SaveIntent.Asked;
            string verb = plot ? "in / xuất PDF" : tool == "export_excel" ? "xuất Excel" : "lưu bản vẽ";
            bool asked = agreedTool == tool || intent(message) || intent(agreed);
            if (!asked) return "người dùng chưa yêu cầu " + verb;
            if (string.IsNullOrWhiteSpace(path) || Same(path, current)) return null;
            string name = path.Split('\\', '/').Last();
            int dot = name.LastIndexOf('.');
            string stem = TextMatch.Fold(dot > 0 ? name.Substring(0, dot) : name).Trim(), said = TextMatch.Fold((message ?? "") + "\n" + (agreed ?? ""));
            bool named = stem.Length > 0 && Regex.IsMatch(said, @"(?<!\w)" + Regex.Escape(stem) + @"(?!\w)");
            bool there;
            try { there = exists(path); } catch (Exception) { there = true; }   // không xem được: coi như có
            if (there && !(named && Regex.IsMatch(said, @"\b(de len|ghi de|luu de|overwrite|thay file)\b"))) return "file " + name + " đã có, người dùng chưa đồng ý ghi đè";
            if (tool == "save_drawing" && !named) return "người dùng chưa nói lưu thành file " + name;
            return null;
        }

        /// <summary>AI ghi rõ đúng chỗ mặc định của plot_pdf (cạnh bản vẽ, "bản vẽ-layout.pdf"): in lại như thường, không phải ghi đè file lạ.</summary>
        public static bool IsDefaultPdf(string output, string drawing, string layout)
        {
            try { return !string.IsNullOrEmpty(layout) && Path.IsPathRooted(drawing ?? "") && Same(output, Path.Combine(Path.GetDirectoryName(drawing), Path.GetFileNameWithoutExtension(drawing) + "-" + layout + ".pdf")); }
            catch (Exception) { return false; }
        }

        /// <summary>Thẻ hỏi về một công cụ phải nói rõ việc đó: AI viết thiếu thì thêm vào, để người dùng biết đang đồng ý cái gì.</summary>
        public static string CardText(string text, string tool)
        {
            if ((tool == "plot_pdf" || tool == "folder_plot") && !PrintIntent.Asked(text)) return text + " (CAD sẽ in / xuất PDF)";
            if (tool == "save_drawing" && !SaveIntent.Asked(text)) return text + " (CAD sẽ lưu bản vẽ)";
            if (tool == "export_excel" && !ExcelIntent.Asked(text)) return text + " (CAD sẽ xuất file Excel)";
            return text;
        }

        internal static bool Same(string a, string b)
        {
            try { return !string.IsNullOrEmpty(b) && string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }
    }
}
