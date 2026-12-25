using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Một dòng mục lục: cấp (1 = cao nhất), nhãn ("Chương II", "Điều 5", "3.2.1"), tiêu đề ngắn, trang (PDF).</summary>
    public sealed class OutlineEntry
    {
        public int Level;
        public string Label;
        public string Title;
        public int Page;
        public int Order;
        /// <summary>Chữ của đoạn tiêu đề (tích trong ô Tìm để gửi CAD / tạo quy tắc).</summary>
        public string Text;
        public string Where => Label + (Page > 0 ? " · trang " + Page : "");
    }

    /// <summary>
    /// Mục lục tài liệu (FB-5, docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md mục 13): lấy từ các đoạn mà <see cref="Segmenter"/>
    /// đã cắt khi lập chỉ mục (không đọc lại file). Giữ các đoạn tiêu đề: Phần / Phụ lục / Chương → Mục → Điều → tiêu đề đánh số
    /// (3.2.1) / tiêu đề Markdown của docx; bỏ khoản, điểm, phần "(tiếp)", "Trang n", "Đoạn n", dòng Excel.
    /// </summary>
    public static class DocOutline
    {
        public const int MaxEntries = 300;
        public const int MaxPerFileInProject = 8;

        private static readonly Regex NumLabel = new Regex(@"^\d{1,2}(?:\.\d{1,3}){1,4}$");

        /// <summary>"3. Quy định trình bày": tiêu đề Word đánh số một cấp, đứng trên "3.2".</summary>
        private static readonly Regex OneNumber = new Regex(@"^\d{1,2}[.)]\s*\p{L}");

        /// <summary>Cấp của một nhãn; 0 = không phải tiêu đề (không vào mục lục).</summary>
        public static int LevelOf(string label)
        {
            string l = (label ?? "").Trim();
            if (l.Length == 0 || l.EndsWith("(tiếp)", StringComparison.Ordinal)) return 0;
            if (l.StartsWith("Trang ", StringComparison.Ordinal) || l.StartsWith("Đoạn ", StringComparison.Ordinal) || l.Contains(" · dòng ")) return 0;
            if (l.Contains(" khoản ") || l.Contains(" điểm ")) return 0;
            if (l.StartsWith("Phần ", StringComparison.Ordinal) || l.StartsWith("Phụ lục ", StringComparison.Ordinal) || l.StartsWith("Chương ", StringComparison.Ordinal)) return 1;
            if (l.StartsWith("Mục ", StringComparison.Ordinal)) return 2;
            if (l.StartsWith("Điều ", StringComparison.Ordinal)) return 3;
            if (NumLabel.IsMatch(l)) return Math.Min(4, l.Count(c => c == '.') + 1);
            if (OneNumber.IsMatch(l)) return 1;
            return 2;   // tiêu đề Markdown của docx (Heading) / tiêu đề khác
        }

        /// <summary>Mục lục của một file đã cắt; max = số dòng tối đa (cắt ở cấp sâu trước khi phải bỏ dòng).</summary>
        public static List<OutlineEntry> Build(IndexedFile f, int max = MaxEntries) => Build(f?.Segments, max);

        public static List<OutlineEntry> Build(IEnumerable<IndexSegment> segments, int max = MaxEntries)
        {
            var list = new List<OutlineEntry>();
            if (segments == null) return list;
            foreach (var s in segments)
            {
                int lv = LevelOf(s.Label);
                if (lv == 0) continue;
                string title = (s.Title ?? "").Trim();
                if (title.Length > 140) title = title.Substring(0, 140) + "…";
                list.Add(new OutlineEntry { Level = lv, Label = s.Label.Trim(), Title = title, Page = s.Page, Order = s.Order, Text = s.Text ?? "" });
            }
            if (list.Count == 0) return list;
            // cấp nhỏ nhất thành 1 (văn bản chỉ có Điều thì Điều là cấp 1)
            int min = list.Min(e => e.Level);
            foreach (var e in list) e.Level = e.Level - min + 1;
            // quá dài: bỏ dần cấp sâu nhất
            for (int deepest = list.Max(e => e.Level); list.Count > max && deepest > 1; deepest--)
                list = list.Where(e => e.Level < deepest).ToList();
            return list.Take(max).ToList();
        }

        /// <summary>Một file theo đường dẫn ảo: lấy từ chỉ mục nếu đã có, không thì đọc + cắt ngay (không lưu).</summary>
        public static IndexedFile FileOf(FolderSet set, string vpath)
        {
            var (root, rel) = set.Split(vpath);
            if (rel == "." || rel.Length == 0) throw new FolderException("Cần đường dẫn của một file (lấy từ folder_list).");
            var idx = FolderIndex.Peek(root.Full);
            var f = idx?.Find(rel);
            if (f != null && f.Status == "ok") return f;
            string full = FolderReader.Resolve(root.Full, rel);
            if (!File.Exists(full)) throw new FolderException("Không có file \"" + vpath + "\".");
            var fi = new FileInfo(full);
            return FolderIndex.IndexAt(root.Full, new FolderFile { Path = rel.Replace('\\', '/'), Bytes = fi.Length, Kind = FolderReader.KindOf(rel) }, fi.LastWriteTimeUtc.Ticks);
        }

        /// <summary>Một dòng mục lục thành "kết quả tìm" để tích / gửi CAD / tạo quy tắc trong ô Tìm.</summary>
        public static SearchHit ToHit(OutlineEntry e, string vpath, string folder) => new SearchHit
        {
            VPath = vpath, Folder = folder, File = Path.GetFileName(vpath), Label = e.Label, Title = e.Title, Page = e.Page,
            Snippet = e.Title, Matched = e.Title.Length > 60 ? e.Title.Substring(0, 60) : e.Title, Kind = "outline", Variant = "",
            Text = e.Text, Order = e.Order,
        };

        /// <summary>Tiêu đề bỏ phần trùng nhãn ("Điều 5. Lối ra" → "Lối ra").</summary>
        public static string TitleWithoutLabel(OutlineEntry e)
        {
            string t = e.Title ?? "";
            if (t.StartsWith(e.Label, StringComparison.OrdinalIgnoreCase)) t = t.Substring(e.Label.Length).TrimStart(' ', '.', ':', '-', '–', '—');
            return t;
        }

        /// <summary>Dòng chữ cho CAD: thụt lề theo cấp, "nhãn — tiêu đề (tr. n)".</summary>
        public static string Format(IEnumerable<OutlineEntry> entries) =>
            string.Join("\n", entries.Select(e =>
            {
                string t = TitleWithoutLabel(e);
                return new string(' ', (e.Level - 1) * 2) + e.Label + (t.Length > 0 ? " — " + t : "") + (e.Page > 0 ? " (tr. " + e.Page + ")" : "");
            }));
    }

    /// <summary>FB-5 B1: câu gốc CAD ghi cho một quy tắc có thật trong file nguồn không (không phân biệt dấu / hoa thường).</summary>
    public static class RuleSourceCheck
    {
        private static readonly Regex NumRx = new Regex(@"\d+(?:[.,]\d+)?");

        /// <summary>
        /// Câu ngắn (≤ 3 từ): phải có nguyên cụm. Câu dài: ≥ 80 % số từ (từ 3 chữ cái trở lên) có trong file — CAD được phép rút
        /// gọn câu nhưng không được bịa. Không có câu gốc → false.
        /// </summary>
        public static bool QuoteFound(string fileText, string quote)
        {
            if (string.IsNullOrWhiteSpace(fileText) || string.IsNullOrWhiteSpace(quote)) return false;
            // mọi con số của câu gốc phải có trong file (CAD không được đổi số: "1,2 m" bịa thay "1,4 m")
            string N(string x) => x.Replace(',', '.');
            var fileNums = new HashSet<string>(NumRx.Matches(fileText).Cast<Match>().Select(m => N(m.Value)));
            foreach (Match m in NumRx.Matches(quote)) if (!fileNums.Contains(N(m.Value))) return false;
            string body = " " + TextMatch.Fold(fileText) + " ";
            string q = TextMatch.Fold(quote).Trim();
            var words = q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(w => w.Trim('.', ',', ';', ':', '(', ')', '"', '“', '”')).Where(w => w.Length > 0).ToList();
            if (words.Count <= 3) return body.Contains(" " + string.Join(" ", words)) || body.Contains(string.Join(" ", words));
            var fileWords = new HashSet<string>(body.Split(new[] { ' ', '\n', '\t', '.', ',', ';', ':', '(', ')', '"' }, StringSplitOptions.RemoveEmptyEntries));
            var check = words.Where(w => w.Length >= 3).ToList();
            if (check.Count == 0) return body.Contains(q);
            return check.Count(w => fileWords.Contains(w)) >= Math.Ceiling(check.Count * 0.8);
        }
    }
}
