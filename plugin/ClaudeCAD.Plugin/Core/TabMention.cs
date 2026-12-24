using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Tin người dùng vừa gõ có gọi tên luồng (tab) nào không (docs/spec-lam-viec-song-song.md, đợt 6). CAD chỉ chuyển tin được sang luồng có tên
    /// ở đây. Phải có chữ "luồng" / "tab" / "đoạn chat" rồi tới số hoặc tên; không chắc thì coi như không nêu.
    /// </summary>
    public static class TabMention
    {
        private const RegexOptions O = RegexOptions.Compiled | RegexOptions.CultureInvariant;
        // không dấu ("bao luong 2") cũng nhận, trừ "so luong 2", "khoi luong 2"
        private static readonly Regex Word = new Regex(@"(?<![\p{L}\d])(?:luồng|(?<!(?:so|khoi|chat|trong|dung|nang)\s)luong|tab|đoạn chat|doan chat)(?:\s+(?:chat|số|so))?\s+", O);
        private static readonly Regex Number = new Regex(@"\G(?<n>\d{1,4})(?![\d]|[.,x×*]\d|\s*(?:mm|cm|m)(?!\p{L}))", O);
        private static readonly Regex More = new Regex(@"\G\s*(?:,|và|va|&)\s*(?:luồng\s+|luong\s+|tab\s+)?(?<n>\d{1,4})(?![\d]|[.,x×*]\d)", O);
        private static readonly Regex ListEnds = new Regex(@"\G\s*(?:$|[:;.,\n]|biết|biet|là|rằng|rang|(?:(?:của|cua|ở|o|trong|bên|ben)\s+)?(?:file|bản vẽ|ban ve)\s)", O);
        private static readonly Regex InFile = new Regex(@"\G\s*,?\s*(?:(?:của|cua|ở|o|trong|bên|ben)\s+)?(?:file|bản vẽ|ban ve)\s+[""“']?(?<f>[^\s""”',:;]+)", O);

        /// <param name="tabs">các luồng nhận được (không gồm luồng đang gõ).</param>
        /// <param name="drawing">tên file của bản vẽ này; tin nêu file khác thì không tính.</param>
        public static List<string> Find(string text, IEnumerable<(string id, int number, string name)> tabs, string drawing) => Find(text, tabs.Select(t => (t.id, t.number, t.name, drawing)), drawing);

        /// <summary>Kèm luồng của các file khác đang mở: phải nêu cả tên file ("luồng 1 của file KetCau.dwg").</summary>
        public static List<string> Find(string text, IEnumerable<(string id, int number, string name, string file)> tabs, string drawing)
        {
            var found = new List<string>();
            if (string.IsNullOrWhiteSpace(text)) return found;
            string s = text.Normalize(NormalizationForm.FormC).ToLowerInvariant();
            var all = tabs.ToList();
            foreach (Match w in Word.Matches(s))
            {
                int at = w.Index + w.Length;
                var hits = new List<string>();
                bool byName = false;
                void Take(string n) { int v = int.Parse(n, CultureInfo.InvariantCulture); hits.AddRange(all.Where(t => t.number == v).Select(t => t.id)); }
                var first = Number.Match(s, at);
                if (first.Success)
                {
                    at = first.Index + first.Length;
                    Take(first.Groups["n"].Value);
                    // "luồng 2 và 3: …", "luồng 2, 3 biết là …"; "luồng 2, 3 cột" thì 3 là số cột
                    var rest = new List<string>();
                    int end = at;
                    for (var m = More.Match(s, end); m.Success; m = More.Match(s, end)) { rest.Add(m.Groups["n"].Value); end = m.Index + m.Length; }
                    if (rest.Count > 0 && ListEnds.IsMatch(s, end)) { rest.ForEach(Take); at = end; }
                }
                else
                {
                    int from = at;
                    while (from < s.Length && "\"“'".IndexOf(s[from]) >= 0) from++;
                    var named = all.Where(t => StartsWithName(s, from, t.name)).OrderByDescending(t => t.name.Length).ToList();
                    if (named.Count == 0) continue;
                    hits.AddRange(named.Where(t => t.name.Length == named[0].name.Length).Select(t => t.id));
                    byName = true;
                    at = from + named[0].name.Length;
                    while (at < s.Length && "\"”'".IndexOf(s[at]) >= 0) at++;
                }
                // không nêu file: chỉ tính luồng của bản vẽ này
                string target = drawing;
                var word = FileWord.Match(s, at);
                if (word.Success)
                {
                    int f = word.Index + word.Length;
                    // tên file có thể có dấu cách: thử các file đang mở trước, tên dài trước
                    target = all.Select(t => t.file).Concat(new[] { drawing }).Where(x => !string.IsNullOrEmpty(x)).Distinct().OrderByDescending(x => x.Length).FirstOrDefault(x => StartsWithFile(s, f, x));
                    if (target == null)
                    {
                        var file = InFile.Match(s, at);
                        if (!file.Success || !SameFile(file.Groups["f"].Value, drawing)) continue;
                        target = drawing;
                    }
                }
                hits = hits.Where(h => all.Any(t => t.id == h && t.file == target)).ToList();
                if (hits.GroupBy(h => all.First(t => t.id == h).number).Any(g => g.Count() > 1)) continue;   // hai file trùng tên đang mở
                if (byName && hits.Count > 1) continue;   // hai luồng trùng tên: không biết luồng nào
                foreach (var h in hits) if (!found.Contains(h)) found.Add(h);
            }
            return found;
        }

        private static readonly Regex FileWord = new Regex(@"\G\s*,?\s*(?:(?:của|cua|ở|o|trong|bên|ben)\s+)?(?:file|bản vẽ|ban ve)\s+[""“']?", O);

        private static bool StartsWithFile(string s, int at, string file)
        {
            string n = file.Normalize(NormalizationForm.FormC).ToLowerInvariant();
            if (n.EndsWith(".dwg", StringComparison.Ordinal)) n = n.Substring(0, n.Length - 4);
            if (n.Length == 0 || string.CompareOrdinal(s, at, n, 0, n.Length) != 0) return false;
            int end = at + n.Length;
            return end == s.Length || !char.IsLetterOrDigit(s[end]) && s[end] != '-' && s[end] != '_';
        }

        private static bool StartsWithName(string s, int at, string name)
        {
            string n = (name ?? "").Normalize(NormalizationForm.FormC).ToLowerInvariant();
            if (n.Length < 2 || n == "chat mới" || string.CompareOrdinal(s, at, n, 0, n.Length) != 0) return false;
            return at + n.Length == s.Length || !char.IsLetterOrDigit(s[at + n.Length]);
        }

        private static bool SameFile(string mentioned, string drawing)
        {
            string N(string f) { f = (f ?? "").Trim().TrimEnd('.').ToLowerInvariant(); return f.EndsWith(".dwg", StringComparison.Ordinal) ? f.Substring(0, f.Length - 4) : f; }
            string m = N(mentioned);
            return m == "này" || m == "nay" || m == N((drawing ?? "").Normalize(NormalizationForm.FormC));
        }
    }
}
