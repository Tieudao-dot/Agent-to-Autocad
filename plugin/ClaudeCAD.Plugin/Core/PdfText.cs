using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Chữ của một file PDF theo trang (PdfPig, Apache-2.0). Chỉ lấy chữ có sẵn trong file, không OCR.</summary>
    public sealed class PdfPages
    {
        public int PageCount;
        /// <summary>Chữ các trang đã đọc (trang trống = "").</summary>
        public readonly List<string> Pages = new List<string>();
        /// <summary>Số trang đã đọc không có chữ nào (ảnh quét).</summary>
        public int BlankPages;
        /// <summary>File là bản scan: mọi trang đã xét đều không có chữ.</summary>
        public bool Scanned;
        public string Error;
    }

    public static class PdfText
    {
        /// <summary>Đọc chữ các trang first..last (1-based, gồm cả hai đầu). Không bao giờ ném lỗi.</summary>
        public static PdfPages Read(string path, int first, int last)
        {
            var r = new PdfPages();
            try
            {
                using (var doc = PdfDocument.Open(path))
                {
                    r.PageCount = doc.NumberOfPages;
                    if (first < 1) first = 1;
                    if (last > r.PageCount) last = r.PageCount;
                    for (int n = first; n <= last; n++)
                    {
                        string t = Lines(doc.GetPage(n)).Trim();
                        if (t.Length == 0) r.BlankPages++;
                        r.Pages.Add(t);
                    }
                    r.Scanned = r.PageCount > 0 && r.Pages.Count > 0 && r.BlankPages == r.Pages.Count;
                }
            }
            catch (Exception ex)
            {
                r.Error = ex.GetType().Name.Contains("Encrypt") ? "file PDF có mật khẩu, chưa đọc được" : "không đọc được file PDF (file hỏng hoặc dạng chưa hỗ trợ)";
            }
            return r;
        }

        // ------------------------------------------------------------------ ghép chữ thành dòng (FB-36)

        private sealed class Line
        {
            public readonly StringBuilder Text = new StringBuilder();
            public double X0, X1, Y, Size;
            /// <summary>Bề rộng chữ đầu tiên của dòng (để biết nó có vừa cuối dòng trên không).</summary>
            public double FirstWord;
            public bool Flat;   // chữ nằm ngang
        }

        /// <summary>
        /// Chữ của trang theo dòng. Page.Text của PdfPig nối mọi chữ theo thứ tự trong file, không có xuống dòng: chữ cuối dòng dính chữ đầu dòng sau và
        /// "Điều 5" giữa trang không còn đứng đầu dòng. Giữ thứ tự trong file (trang nhiều cột: hết cột này tới cột kia), xuống dòng khi chữ sang đường chân
        /// khác. Dòng do hết chỗ mới xuống thì nối lại thành câu bằng dấu cách.
        /// </summary>
        private static string Lines(Page page)
        {
            var lines = Split(page.Letters);
            if (lines.Count == 0) return "";
            var sb = new StringBuilder(lines[0].Text.ToString());
            for (int i = 1; i < lines.Count; i++)
            {
                sb.Append(Wrapped(lines, i, page.Width) ? ' ' : '\n');
                sb.Append(lines[i].Text);
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        private static List<Line> Split(IReadOnlyList<Letter> letters)
        {
            var res = new List<Line>();
            Line cur = null;
            Letter prev = null;
            bool firstWord = false;
            foreach (var l in letters)
            {
                string v = l.Value;
                if (string.IsNullOrEmpty(v)) continue;
                // dấu rời đi theo chữ đứng trước, đặt ở đâu cũng vậy
                if (cur != null && v.All(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark)) { cur.Text.Append(v); continue; }
                bool blank = string.IsNullOrWhiteSpace(v);
                double size = Math.Abs(l.PointSize) > 0.1 ? Math.Abs(l.PointSize) : Math.Max(1, l.GlyphRectangle.Height);
                double x = l.StartBaseLine.X, y = l.StartBaseLine.Y;
                if (prev != null)
                {
                    // hướng chữ chạy (trang xoay, chữ dọc lề): so theo hướng đó chứ không theo trục giấy
                    double dx = prev.EndBaseLine.X - prev.StartBaseLine.X, dy = prev.EndBaseLine.Y - prev.StartBaseLine.Y, d = Math.Sqrt(dx * dx + dy * dy);
                    if (d < 1e-6) { dx = 1; dy = 0; } else { dx /= d; dy /= d; }
                    double gx = x - prev.EndBaseLine.X, gy = y - prev.EndBaseLine.Y;
                    double along = gx * dx + gy * dy, across = Math.Abs(gx * dy - gy * dx), s = Math.Max(size, cur.Size);
                    if (across > 0.6 * s || along < -s) cur = null;                 // chỉ số trên / dưới lệch ít hơn thế
                    else if (!blank && along > 0.2 * size && !EndsBlank(cur.Text))   // chữ rời không có dấu cách trong file; cách xa là ô bảng / cột
                    {
                        cur.Text.Append(along > 3 * s ? '\t' : ' ');
                        firstWord = false;
                    }
                }
                if (cur == null)
                {
                    if (blank) { prev = null; continue; }
                    res.Add(cur = new Line { X0 = x, Y = y, Flat = Math.Abs(l.EndBaseLine.Y - y) <= 0.05 * size });
                    firstWord = true;
                }
                if (blank) { if (!EndsBlank(cur.Text)) cur.Text.Append(' '); firstWord = false; }
                else
                {
                    cur.Text.Append(v);
                    cur.X1 = Math.Max(cur.X1, l.EndBaseLine.X);
                    cur.Size = Math.Max(cur.Size, size);
                    if (firstWord) cur.FirstWord = l.EndBaseLine.X - cur.X0;
                }
                prev = l;
            }
            foreach (var l in res) while (EndsBlank(l.Text)) l.Text.Length--;
            return res.Where(l => l.Text.Length > 0).ToList();
        }

        private static bool EndsBlank(StringBuilder sb) => sb.Length > 0 && char.IsWhiteSpace(sb[sb.Length - 1]);

        private static readonly Regex Heading = new Regex(@"^(?:(?:Điều|ĐIỀU)\s+\d{1,3}[a-zđ]?\.|(?:Chương|CHƯƠNG|Phụ lục|PHỤ LỤC|Phần|PHẦN)\s+(?:[IVXLCDM]+|\d{1,3}|[A-Z])\b|\d{1,2}(?:\.\d{1,3}){0,4}[.)]?\s+\p{Lu}|[-–•+*]\s|[a-zđ]\)\s)", RegexOptions.Compiled);
        private static readonly Regex Refers = new Regex(@"(?:tại|theo|của|và|hoặc|trong|với|ở|các|này|khoản \d+|điểm \w|,)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // "… theo quy định tại" + "Điều 5 của Quy chuẩn này": chắc chắn là một câu
        private static readonly Regex PointsAt = new Regex(@"\s(?:tại|theo|của|và|hoặc|trong)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex Clause = new Regex(@"^(?:Điều|Chương|Mục|Phụ lục)\s+\w|^\d{1,2}\.\d", RegexOptions.Compiled);

        /// <summary>
        /// Dòng i chỉ là phần nối tiếp của dòng trên: dòng trên dài tới mép phải của khối chữ nên chữ đầu dòng này không vừa. Nhờ vậy "… theo quy định tại
        /// Điều 5 của Quy chuẩn này" xuống dòng đúng trước chữ "Điều" không bị hiểu là tiêu đề. Không chắc thì để xuống dòng.
        /// </summary>
        private static bool Wrapped(List<Line> lines, int i, double pageWidth)
        {
            Line a = lines[i - 1], b = lines[i];
            if (!Follows(a, b) || a.X1 - a.X0 < 0.3 * pageWidth) return false;
            string t = a.Text.ToString();
            if (".;:!?".IndexOf(t[t.Length - 1]) >= 0) return false;
            if (t.IndexOf('\t') >= 0 || b.Text.ToString().IndexOf('\t') >= 0) return false;   // hàng của bảng
            if (PointsAt.IsMatch(t) && Clause.IsMatch(b.Text.ToString())) return true;
            if (Heading.IsMatch(b.Text.ToString()) && !Refers.IsMatch(t)) return false;
            double right = Math.Max(a.X1, b.X1);
            for (int k = i - 1; k > 0 && Follows(lines[k - 1], lines[k]); k--) right = Math.Max(right, lines[k - 1].X1);
            for (int k = i; k + 1 < lines.Count && Follows(lines[k], lines[k + 1]); k++) right = Math.Max(right, lines[k + 1].X1);
            return a.X1 + 0.2 * a.Size + b.FirstWord > right + 0.5;
        }

        /// <summary>Dòng b ngay dưới dòng a, cùng cỡ chữ, cùng khối chữ.</summary>
        private static bool Follows(Line a, Line b) => Near(a, b) && Math.Abs(a.Size - b.Size) <= 0.1 * a.Size && a.Y - b.Y <= 2 * a.Size;

        private static bool Near(Line a, Line b) => a.Flat && b.Flat && a.Y > b.Y && a.Y - b.Y <= 4 * Math.Max(a.Size, b.Size) && a.X0 < b.X1 && b.X0 < a.X1;
    }
}
