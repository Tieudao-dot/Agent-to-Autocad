using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Lớp 1 của tìm theo từ khóa (docs/ke-hoach-tim-kiem-bo-quy-tac.md): bỏ dấu tiếng Việt (kể cả đ), không phân biệt hoa
    /// thường, gộp dấu câu / khoảng trắng. Giữ bảng vị trí để cắt đoạn trích đúng chỗ trong chữ gốc.
    /// </summary>
    public static class TextMatch
    {
        /// <summary>Một ký tự → ký tự đã bỏ dấu, thường ('\0' = dấu câu / khoảng trắng).</summary>
        public static char FoldChar(char c)
        {
            if (c == 'đ' || c == 'Đ') return 'd';
            if (c < 128)
            {
                if (char.IsLetterOrDigit(c)) return char.ToLowerInvariant(c);
                return '\0';
            }
            if (!char.IsLetterOrDigit(c)) return '\0';
            string d = c.ToString().Normalize(NormalizationForm.FormD);
            foreach (char x in d)
                if (CharUnicodeInfo.GetUnicodeCategory(x) != UnicodeCategory.NonSpacingMark) return char.ToLowerInvariant(x);
            return char.ToLowerInvariant(c);
        }

        /// <summary>Bỏ dấu tiếng Việt, giữ nguyên dấu câu, khoảng trắng và hoa / thường ("Phòng KHÁCH 1/A" → "Phong KHACH 1/A").</summary>
        public static string Plain(string s)
        {
            if (string.IsNullOrEmpty(s)) return s ?? "";
            var sb = new StringBuilder(s.Length);
            foreach (char c in s.Normalize(NormalizationForm.FormD))
                if (c == 'đ') sb.Append('d'); else if (c == 'Đ') sb.Append('D'); else if (!IsMark(c)) sb.Append(c);
            return sb.ToString();
        }

        private static bool IsMark(char c)
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(c);
            return cat == UnicodeCategory.NonSpacingMark || cat == UnicodeCategory.SpacingCombiningMark || cat == UnicodeCategory.EnclosingMark;
        }

        /// <summary>Chữ đã bỏ dấu, các từ cách nhau đúng một dấu cách, không có dấu cách đầu / cuối.</summary>
        public static string Fold(string s) => Fold(s, out _);

        /// <summary>Như <see cref="Fold(string)"/>; map[i] = vị trí trong chữ gốc của ký tự thứ i.</summary>
        public static string Fold(string s, out int[] map)
        {
            if (string.IsNullOrEmpty(s)) { map = new int[0]; return ""; }
            var sb = new StringBuilder(s.Length);
            var m = new List<int>(s.Length);
            bool space = true;
            for (int i = 0; i < s.Length; i++)
            {
                // dấu tổ hợp (chữ dạng NFD: PDF, file từ macOS) thuộc chữ đứng trước: bỏ, KHÔNG thành ngắt từ
                if (s[i] >= 0x300 && IsMark(s[i])) continue;
                char f = FoldChar(s[i]);
                if (f == '\0')
                {
                    if (!space) { sb.Append(' '); m.Add(i); space = true; }
                    continue;
                }
                sb.Append(f); m.Add(i); space = false;
            }
            if (sb.Length > 0 && sb[sb.Length - 1] == ' ') { sb.Length--; m.RemoveAt(m.Count - 1); }
            map = m.ToArray();
            return sb.ToString();
        }

        /// <summary>
        /// Vị trí của cụm (đã fold) trong chữ đã fold, khớp nguyên từ ở hai đầu ("pccc" không khớp trong "pcccx").
        /// -1 = không có.
        /// </summary>
        public static int IndexOfWords(string folded, string phrase, int start = 0)
        {
            if (string.IsNullOrEmpty(phrase)) return -1;
            int i = start;
            while ((i = folded.IndexOf(phrase, i, StringComparison.Ordinal)) >= 0)
            {
                bool left = i == 0 || folded[i - 1] == ' ';
                int end = i + phrase.Length;
                bool right = end == folded.Length || folded[end] == ' ';
                if (left && right) return i;
                i++;
            }
            return -1;
        }

        /// <summary>Mọi từ của cụm đều có trong chữ (không cần liền nhau).</summary>
        public static bool HasAllWords(string folded, string phrase)
        {
            var words = phrase.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return words.Length > 0 && words.All(w => IndexOfWords(folded, w) >= 0);
        }

        /// <summary>Đoạn trích ~width ký tự quanh vị trí khớp (vị trí trong chữ đã fold → chữ gốc).</summary>
        public static string Snippet(string original, int[] map, int foldedPos, int foldedLen, int width = 90)
        {
            if (string.IsNullOrEmpty(original)) return "";
            int a, z;
            if (foldedPos < 0 || map.Length == 0) { a = 0; z = Math.Min(original.Length, width * 2); }
            else
            {
                int s = map[Math.Min(foldedPos, map.Length - 1)];
                int e = map[Math.Min(foldedPos + Math.Max(0, foldedLen - 1), map.Length - 1)] + 1;
                a = Math.Max(0, s - width);
                z = Math.Min(original.Length, e + width);
            }
            string t = original.Substring(a, z - a).Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
            while (t.Contains("  ")) t = t.Replace("  ", " ");
            return (a > 0 ? "…" : "") + t.Trim() + (z < original.Length ? "…" : "");
        }
    }

    /// <summary>Một cách viết của từ khóa sẽ dò: kind = "exact" (đúng chữ / bỏ dấu), "abbr" (viết tắt), "meaning" (theo nghĩa, lớp 3).</summary>
    public sealed class QueryVariant
    {
        public string Text;     // chữ hiện cho người dùng
        public string Folded;   // chữ đã fold để dò
        public string Kind;
        /// <summary>Kind "number": chỗ của con số trong Folded, để không nhận "4 m" ở giữa "1,4 m".</summary>
        public int NumberAt;
    }

    /// <summary>
    /// FB-38: "1400 mm", "140 cm", "1.4m" tìm ra tài liệu ghi "1,4 m". Chỉ thêm cách viết CÓ đơn vị; số trần từ 100 trở lên coi là mm ("1400"), số trần nhỏ hơn
    /// không quy đổi.
    /// </summary>
    public static class NumberVariants
    {
        private static readonly System.Text.RegularExpressions.Regex Rx = new System.Text.RegularExpressions.Regex(@"(?<![\p{L}\p{N}.,:/])(\d{1,6}(?:[.,]\d{1,3})?)(?:\s*(mm|cm|m))?(?![\p{L}\p{N}²])(?![.,:/]\d)", System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        public static List<QueryVariant> Of(string query)
        {
            var res = new List<QueryVariant>();
            string q = (query ?? "").Normalize(NormalizationForm.FormC);
            var m = Rx.Match(q);
            if (!m.Success || !double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) || v <= 0) return res;
            string unit = m.Groups[2].Value.ToLowerInvariant();
            if (unit.Length == 0 && (v < 100 || v != Math.Floor(v))) return res;
            double mm = Math.Round(unit == "m" ? v * 1000 : unit == "cm" ? v * 10 : v, 3);
            string before = TextMatch.Fold(q.Substring(0, m.Index)), after = TextMatch.Fold(q.Substring(m.Index + m.Length)), whole = TextMatch.Fold(q);
            void Add(string number, string u)
            {
                foreach (var sep in new[] { " ", "" })
                {
                    string f = (before.Length > 0 ? before + " " : "") + TextMatch.Fold(number + sep + u) + (after.Length > 0 ? " " + after : "");
                    if (f != whole && res.All(x => x.Folded != f))
                        res.Add(new QueryVariant { Text = (q.Substring(0, m.Index) + number + " " + u + q.Substring(m.Index + m.Length)).Trim(), Folded = f, Kind = "number", NumberAt = before.Length > 0 ? before.Length + 1 : 0 });
                }
            }
            string N(double x, string format) => x.ToString(format, CultureInfo.InvariantCulture).Replace('.', ',');
            Add(N(mm / 1000, "0.######"), "m");
            if (mm % 1000 != 0 && mm % 100 == 0) Add(N(mm / 1000, "0.00"), "m");   // "1,40 m"
            Add(N(mm / 10, "0.####"), "cm");
            Add(N(mm, "0.###"), "mm");
            if (mm >= 1000 && mm == Math.Floor(mm)) Add(((long)mm / 1000).ToString(CultureInfo.InvariantCulture) + "." + ((long)mm % 1000).ToString("000", CultureInfo.InvariantCulture), "mm");   // "1.400 mm"
            return res;
        }

        /// <summary>Vị trí khớp của một cách viết trong chữ đã fold; với cách viết quy đổi, số phải là cả con số chứ không phải phần đuôi của "1,4".</summary>
        public static int Find(string folded, int[] map, string text, string phrase, bool number, int numberAt, int start = 0)
        {
            for (int i = TextMatch.IndexOfWords(folded, phrase, start); i >= 0; i = TextMatch.IndexOfWords(folded, phrase, i + 1))
            {
                if (!number) return i;
                int k = map[i + numberAt];
                bool tail = k >= 2 && (text[k - 1] == ',' || text[k - 1] == '.') && char.IsDigit(text[k - 2]);
                if (!tail) return i;
            }
            return -1;
        }
    }

    /// <summary>
    /// Lớp 2: từ điển viết tắt. Mặc định có sẵn vài dòng ngành xây dựng; người dùng thêm dòng trong file
    /// "viet-tat.txt" (mỗi dòng "PCCC = phòng cháy chữa cháy"; dòng bắt đầu bằng # là ghi chú).
    /// </summary>
    public sealed class Abbreviations
    {
        public static readonly string[] Defaults =
        {
            "PCCC = phòng cháy chữa cháy",
            "PCCC = phòng cháy và chữa cháy",
            "CNCH = cứu nạn cứu hộ",
            "TCVN = tiêu chuẩn Việt Nam",
            "QCVN = quy chuẩn Việt Nam",
            "QCVN = quy chuẩn kỹ thuật quốc gia",
            "QCXDVN = quy chuẩn xây dựng Việt Nam",
            "TCXDVN = tiêu chuẩn xây dựng Việt Nam",
            "BTCT = bê tông cốt thép",
            "HTKT = hạ tầng kỹ thuật",
            "NĐ-CP = nghị định chính phủ",
            "NĐ = nghị định",
            "TT-BXD = thông tư bộ xây dựng",
            "BXD = bộ xây dựng",
            "CĐT = chủ đầu tư",
            "TVTK = tư vấn thiết kế",
            "TKCS = thiết kế cơ sở",
            "TKKT = thiết kế kỹ thuật",
            "TKBVTC = thiết kế bản vẽ thi công",
            "XD = xây dựng",
            "MEP = cơ điện",
            "HVAC = điều hòa thông gió",
            "ĐHKK = điều hòa không khí",
        };

        private readonly List<KeyValuePair<string, string>> _pairs = new List<KeyValuePair<string, string>>(); // (viết tắt, đầy đủ) đã fold
        private readonly List<KeyValuePair<string, string>> _display = new List<KeyValuePair<string, string>>();

        public int Count => _pairs.Count;
        public IReadOnlyList<KeyValuePair<string, string>> Entries => _display;

        public Abbreviations(IEnumerable<string> lines = null)
        {
            Add(Defaults);
            if (lines != null) Add(lines);
        }

        /// <summary>Thêm dòng "A = B" (hoặc "A: B"); dòng sai bỏ qua.</summary>
        public void Add(IEnumerable<string> lines)
        {
            foreach (var raw in lines)
            {
                var line = (raw ?? "").Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq < 0) eq = line.IndexOf(':');
                if (eq <= 0 || eq >= line.Length - 1) continue;
                string a = line.Substring(0, eq).Trim(), b = line.Substring(eq + 1).Trim();
                string fa = TextMatch.Fold(a), fb = TextMatch.Fold(b);
                if (fa.Length == 0 || fb.Length == 0 || fa == fb) continue;
                if (_pairs.Any(p => p.Key == fa && p.Value == fb)) continue;
                _pairs.Add(new KeyValuePair<string, string>(fa, fb));
                _display.Add(new KeyValuePair<string, string>(a, b));
            }
        }

        public static Abbreviations Load(string file)
        {
            try
            {
                if (!string.IsNullOrEmpty(file) && File.Exists(file)) return new Abbreviations(File.ReadAllLines(file, Encoding.UTF8));
            }
            catch (Exception) { }
            return new Abbreviations();
        }

        /// <summary>Nội dung mẫu cho file viet-tat.txt khi người dùng mở lần đầu.</summary>
        public static string Template =>
            "# Từ điển viết tắt cho ô Tìm trong dự án (ClaudeCAD).\r\n" +
            "# Mỗi dòng: VIẾT TẮT = cụm đầy đủ. Dòng bắt đầu bằng # là ghi chú. Lưu file rồi tìm lại là dùng được.\r\n" +
            "# Các dòng có sẵn trong ClaudeCAD (không cần chép lại): " + string.Join("; ", Defaults.Take(6)) + "…\r\n" +
            "# Ví dụ:\r\n# KC = kết cấu\r\n";

        /// <summary>
        /// Các cách viết sẽ dò cho từ khóa: chính từ khóa (lớp 1), rồi thay viết tắt ↔ cụm đầy đủ ở mọi chỗ có (lớp 2).
        /// </summary>
        public List<QueryVariant> Expand(string query)
        {
            var list = Words(query);
            if (list.Count > 0) list.AddRange(NumberVariants.Of(query).Where(n => list.All(x => x.Folded != n.Folded)));
            return list;
        }

        private List<QueryVariant> Words(string query)
        {
            var list = new List<QueryVariant>();
            string q = TextMatch.Fold(query);
            if (q.Length == 0) return list;
            list.Add(new QueryVariant { Text = query.Trim(), Folded = q, Kind = "exact" });
            foreach (var p in _pairs)
            {
                foreach (var (from, to) in new[] { (p.Key, p.Value), (p.Value, p.Key) })
                {
                    int i = TextMatch.IndexOfWords(q, from);
                    if (i < 0) continue;
                    string v = q.Substring(0, i) + to + q.Substring(i + from.Length);
                    if (list.Any(x => x.Folded == v)) continue;
                    list.Add(new QueryVariant { Text = v, Folded = v, Kind = "abbr" });
                    if (list.Count >= 12) return list;
                }
            }
            return list;
        }
    }
}
