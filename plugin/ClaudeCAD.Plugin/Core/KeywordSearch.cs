using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Tab "Theo từ khóa" của cửa sổ Tìm trong dự án (FB-21, docs/spec-tim-theo-tu-khoa.md): các từ khóa có trong tài liệu, tích nhiều từ
    /// để gom đoạn. Chạy trên chỉ mục có sẵn, trên máy, không hỏi CAD. Bản vẽ không nằm trong chỉ mục chữ nên không tính.
    /// </summary>
    public static class KeywordSearch
    {
        /// <summary>Cụm từ liên quan: số cụm tối đa, số chữ tối đa, số lần xuất hiện tối thiểu.</summary>
        public const int MaxRelated = 30, MaxWords = 6, MinTimes = 2;
        private const int MaxCandidates = 600;

        /// <summary>Một điều / khoản chứa ít nhất một từ khóa.</summary>
        public sealed class Passage
        {
            internal int Id;
            internal IndexSegment Segment;
            public string VPath, Folder, File;
            public string Key => VPath + "#" + Segment.Order;
        }

        public sealed class Keyword
        {
            public string Text, Folded;
            /// <summary>true = cụm plugin rút từ tài liệu; false = từ khách gõ / viết tắt / cùng nghĩa.</summary>
            public bool Related;
            /// <summary>exact | number | abbr | meaning | related</summary>
            public string Kind;
            internal int NumberAt;
            internal int Find(IndexSegment s, IndexSegment.FoldCache fc, int start = 0) => NumberVariants.Find(fc.Folded, fc.Map, s.Text, Folded, Kind == "number", NumberAt, start);
            public readonly List<Passage> Passages = new List<Passage>();
            public int Files => Passages.Select(p => p.VPath).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        }

        public sealed class Result
        {
            public readonly List<Keyword> Keywords = new List<Keyword>();
            public IEnumerable<Keyword> Asked => Keywords.Where(k => !k.Related);
            public IEnumerable<Keyword> Related => Keywords.Where(k => k.Related);

            /// <summary>Mọi đoạn chứa ít nhất một từ trong picked, không lặp, theo thứ tự file và thứ tự trong file.</summary>
            public List<(Passage passage, SearchHit hit)> Collect(ICollection<Keyword> picked)
            {
                var all = new SortedDictionary<int, (Passage p, List<Keyword> ks)>();
                foreach (var k in picked)
                    foreach (var p in k.Passages)
                    {
                        if (!all.TryGetValue(p.Id, out var x)) all[p.Id] = x = (p, new List<Keyword>());
                        x.ks.Add(k);
                    }
                return all.Values.Select(x => (x.p, ToHit(x.p, x.ks))).ToList();
            }

            private static SearchHit ToHit(Passage p, List<Keyword> ks)
            {
                var fc = p.Segment.Fold();
                var first = ks.Select(k => (at: k.Find(p.Segment, fc), len: k.Folded.Length)).Where(x => x.at >= 0).OrderBy(x => x.at).First();
                var h = FolderSearch.Make(p.Segment, fc, first.at, first.len, "keyword", string.Join(", ", ks.Select(k => k.Text)), 0);
                h.VPath = p.VPath; h.Folder = p.Folder; h.File = p.File;
                return h;
            }
        }

        /// <summary>Một file tài liệu đã lập chỉ mục.</summary>
        public sealed class Doc
        {
            public string VPath, Folder, File;
            public IReadOnlyList<IndexSegment> Segments;
        }

        public static Result Run(FolderSet set, IReadOnlyList<QueryVariant> variants, Func<string, bool> allow = null)
        {
            var docs = new List<Doc>();
            if (set != null)
                foreach (var root in set.Roots)
                {
                    var idx = FolderIndex.Peek(root.Full);
                    if (idx == null) continue;
                    foreach (var f in idx.Snapshot().Where(x => x.Status == "ok").OrderBy(x => x.Path, StringComparer.OrdinalIgnoreCase))
                    {
                        string v = set.Join(root, f.Path);
                        if (DocFormats.IsDocument(f.Path) && (allow == null || allow(v))) docs.Add(new Doc { VPath = v, Folder = root.Alias, File = System.IO.Path.GetFileName(f.Path), Segments = f.Segments });
                    }
                }
            return Build(docs, variants);
        }

        private sealed class Phrase
        {
            public string Folded;
            public int Times;
            public readonly List<Passage> Passages = new List<Passage>();
            public readonly Dictionary<string, int> Written = new Dictionary<string, int>(StringComparer.Ordinal);
        }

        public static Result Build(IEnumerable<Doc> docs, IReadOnlyList<QueryVariant> variants)
        {
            var res = new Result();
            var asked = new List<Keyword>();
            foreach (var v in variants ?? new List<QueryVariant>())
                if (!string.IsNullOrEmpty(v.Folded) && v.Folded.Length >= 2 && asked.All(k => k.Folded != v.Folded)) asked.Add(new Keyword { Text = v.Text, Folded = v.Folded, Kind = v.Kind, NumberAt = v.NumberAt });
            if (asked.Count == 0) return res;
            var cores = Cores(asked);
            var mine = new HashSet<string>(asked.Select(k => k.Folded), StringComparer.Ordinal);
            var phrases = new Dictionary<string, Phrase>(StringComparer.Ordinal);
            int id = 0;
            foreach (var d in docs)
                foreach (var s in d.Segments)
                {
                    var fc = s.Fold();
                    var at = new List<(int pos, int len)>();
                    foreach (var c in cores)
                        for (int i = TextMatch.IndexOfWords(fc.Folded, c); i >= 0; i = TextMatch.IndexOfWords(fc.Folded, c, i + 1)) at.Add((i, c.Length));
                    foreach (var k in asked.Where(x => x.Kind == "number")) for (int i = k.Find(s, fc); i >= 0; i = k.Find(s, fc, i + 1)) at.Add((i, k.Folded.Length));
                    if (at.Count == 0) continue;
                    var p = new Passage { Id = id++, Segment = s, VPath = d.VPath, Folder = d.Folder, File = d.File };
                    foreach (var k in asked) if (k.Find(s, fc) >= 0) k.Passages.Add(p);
                    Mine(s, fc, at, p, mine, phrases);
                }
            // từ khách gõ luôn hiện (kể cả 0 chỗ); cách viết khác không có trong tài liệu thì bỏ
            res.Keywords.AddRange(asked.Where(k => k.Kind == "exact" || k.Passages.Count > 0));
            res.Keywords.AddRange(Pick(phrases.Values));
            return res;
        }

        /// <summary>Phần lõi để dò cụm liên quan: cả cụm, và phần đầu / đuôi từ 2 chữ của từ khách gõ ("lối thoát nạn" → "thoát nạn" → "cửa thoát nạn").</summary>
        private static List<string> Cores(List<Keyword> asked)
        {
            var l = asked.Where(k => k.Kind != "number").Select(k => k.Folded).ToList();
            foreach (var k in asked.Where(x => x.Kind == "exact"))
            {
                var w = k.Folded.Split(' ');
                for (int n = w.Length - 1; n >= 2; n--)
                {
                    l.Add(string.Join(" ", w.Take(n)));
                    l.Add(string.Join(" ", w.Skip(w.Length - n)));
                }
            }
            return l.Distinct(StringComparer.Ordinal).ToList();
        }

        /// <summary>So bằng chữ có dấu: "của" là hư từ, "cửa" thì không.</summary>
        private static readonly HashSet<string> Stop = new HashSet<string>(StringComparer.Ordinal)
        {
            "và", "của", "các", "những", "một", "được", "bị", "phải", "không", "là", "có", "cho", "theo", "tại", "trong", "ngoài", "với", "từ", "đến", "tới", "khi", "nếu", "hoặc", "hay",
            "thì", "mà", "này", "đó", "để", "do", "về", "như", "bằng", "trên", "dưới", "ở", "ra", "vào", "mỗi", "mọi", "cần", "nên", "sẽ", "đã", "đang", "cũng", "nhưng", "nhỏ", "lớn", "hơn",
            "ít", "nhất", "qua", "bởi", "tính", "gồm", "quy", "định", "yêu", "cầu", "sau", "trước", "đối", "chỉ", "thể", "rằng", "vì", "nhằm", "giữa",
        };

        /// <summary>"số" chỉ thừa ở cuối ("cửa thoát nạn số 1"); ở đầu thì có nghĩa ("số lối thoát nạn").</summary>
        private static bool StopLast(string w) => w == "số" || Stop.Contains(w);

        private static void Mine(IndexSegment s, IndexSegment.FoldCache fc, List<(int pos, int len)> at, Passage p, HashSet<string> mine, Dictionary<string, Phrase> phrases)
        {
            string f = fc.Folded;
            var a = new List<int>(); var z = new List<int>();   // đầu / cuối từng chữ trong chữ đã bỏ dấu
            for (int i = 0; i < f.Length;)
            {
                int e = f.IndexOf(' ', i);
                if (e < 0) e = f.Length;
                a.Add(i); z.Add(e);
                i = e + 1;
            }
            var seen = new HashSet<(int, int)>();
            foreach (var (pos, len) in at)
            {
                int i0 = a.BinarySearch(pos), j0 = z.BinarySearch(pos + len);
                if (i0 < 0 || j0 < 0) continue;
                int left = i0, right = j0;
                while (left > 0 && right - left + 1 < MaxWords * 2 && i0 - left < MaxWords && Joined(s.Text, fc.Map, z[left - 1], a[left]) && !char.IsDigit(f[a[left - 1]])) left--;
                while (right + 1 < a.Count && right - j0 < MaxWords && Joined(s.Text, fc.Map, z[right], a[right + 1]) && !char.IsDigit(f[a[right + 1]])) right++;
                for (int i = left; i <= i0; i++)
                    for (int j = j0; j <= right; j++)
                    {
                        int n = j - i + 1;
                        if (n < 2 || n > MaxWords || !seen.Add((i, j))) continue;
                        string key = f.Substring(a[i], z[j] - a[i]);
                        if (mine.Contains(key)) continue;
                        if (i < i0 && Stop.Contains(Written(s.Text, fc.Map, a[i], z[i])) || j > j0 && StopLast(Written(s.Text, fc.Map, a[j], z[j]))) continue;
                        if (!phrases.TryGetValue(key, out var ph)) phrases[key] = ph = new Phrase { Folded = key };
                        ph.Times++;
                        if (ph.Passages.Count == 0 || ph.Passages[ph.Passages.Count - 1] != p) ph.Passages.Add(p);
                        string w = Written(s.Text, fc.Map, a[i], z[j]);
                        ph.Written[w] = ph.Written.TryGetValue(w, out var c) ? c + 1 : 1;
                    }
            }
        }

        /// <summary>Hai chữ liền nhau trong cùng một câu: giữa chúng chỉ có khoảng trắng hoặc một lần xuống dòng (PDF ngắt dòng giữa cụm).</summary>
        private static bool Joined(string text, int[] map, int end, int next)
        {
            int lines = 0;
            for (int i = map[end - 1] + 1; i < map[next]; i++)
            {
                char c = text[i];
                if (c == '\n') { if (++lines > 1) return false; }
                else if (!char.IsWhiteSpace(c) && TextMatch.Fold("a" + c + "b") != "ab") return false;   // dấu tổ hợp thì không phải ngắt
            }
            return true;
        }

        private static string Written(string text, int[] map, int a, int z)
        {
            int from = map[a], to = map[z - 1] + 1;
            while (to < text.Length && TextMatch.Fold("a" + text[to] + "b") == "ab") to++;   // dấu tổ hợp của chữ cuối
            return string.Join(" ", text.Substring(from, to - from).Normalize(NormalizationForm.FormC).ToLowerInvariant().Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
        }

        private static IEnumerable<Keyword> Pick(IEnumerable<Phrase> all)
        {
            var c = all.Where(p => p.Times >= MinTimes).OrderByDescending(p => p.Times).ThenByDescending(p => p.Folded.Length).ThenBy(p => p.Folded, StringComparer.Ordinal).Take(MaxCandidates).ToList();
            // mảnh của một cụm dài hơn mà hầu như lúc nào cũng đi cùng cụm đó: bỏ ("rộng lối thoát nạn" khi có "chiều rộng lối thoát nạn")
            return c.Where(p => !c.Any(q => q.Folded.Length > p.Folded.Length && q.Times * 5 >= p.Times * 4 && TextMatch.IndexOfWords(q.Folded, p.Folded) >= 0))
                .Take(MaxRelated).Select(p =>
                {
                    var k = new Keyword { Folded = p.Folded, Related = true, Kind = "related", Text = p.Written.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).First().Key };
                    k.Passages.AddRange(p.Passages);
                    return k;
                });
        }

        /// <summary>Các khoảng (đầu, dài) trong text cần tô đậm; đã gộp chỗ chồng nhau.</summary>
        public static List<(int start, int length)> Highlights(string text, IEnumerable<string> folded)
        {
            string f = TextMatch.Fold(text, out var map);
            var spans = new List<(int a, int z)>();
            foreach (var k in folded.Where(x => !string.IsNullOrEmpty(x)))
                for (int i = TextMatch.IndexOfWords(f, k); i >= 0; i = TextMatch.IndexOfWords(f, k, i + 1)) spans.Add((map[i], map[i + k.Length - 1] + 1));
            var res = new List<(int start, int length)>();
            foreach (var (a, z) in spans.OrderBy(x => x.a).ThenByDescending(x => x.z))
            {
                int n = res.Count - 1;
                if (n >= 0 && a <= res[n].start + res[n].length) res[n] = (res[n].start, Math.Max(res[n].length, z - res[n].start));
                else res.Add((a, z - a));
            }
            return res;
        }
    }
}
