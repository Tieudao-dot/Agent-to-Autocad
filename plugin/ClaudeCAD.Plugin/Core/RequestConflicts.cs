using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Một chỗ câu chat trái bộ quy tắc hoặc chuẩn bản vẽ gốc (FB-6): hiện trên thẻ hỏi, gửi kèm lựa chọn của người dùng.</summary>
    public sealed class RequestConflict
    {
        public string Kind = "rule";      // rule | base
        public string Object = "";
        public string Param = "";
        public string Requested = "";     // "1,2 m"
        public string Required = "";      // "≥ 1,4 m"
        public string Source = "";        // "Bộ quy tắc "PCCC" · QCVN06.pdf · Điều 3.2.9"
        /// <summary>Cỡ chữ người dùng yêu cầu (mm trên giấy): chọn "theo yêu cầu" thì Tự kiểm nhận cỡ này trong lượt.</summary>
        public double? PaperMm;
        /// <summary>Tên layer người dùng yêu cầu (chỗ trái là layer).</summary>
        public string Layer;

        public string Line => $"{Object} · {Param}: yêu cầu {Requested}, {(Kind == "base" ? "bản vẽ gốc" : "quy tắc")} {Required}" + (Source.Length > 0 ? $" ({Source})" : "");

        /// <summary>"Tự động làm" (FB-24): vẽ theo quy tắc / bản vẽ gốc, ghi lại chỗ đã đổi.</summary>
        public AutoDecision Decision() => new AutoDecision
        {
            Key = "deviation:" + TextMatch.Fold(Object + "|" + Param), Basis = Kind == "base" ? "base" : "rule", Source = Source,
            Problem = $"{Object} · {Param}: yêu cầu {Requested}, {(Kind == "base" ? "bản vẽ gốc" : "quy tắc")} {Required}", Choice = "Vẽ theo " + (Kind == "base" ? "bản vẽ gốc" : "quy tắc") + ": " + Required,
        };
    }

    /// <summary>
    /// FB-6 (docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md mục 14): thứ tự bộ quy tắc &gt; chuẩn bản vẽ gốc &gt; câu chat &gt; skill. Dò
    /// trong câu chat cụm "đối tượng + thông số + số + đơn vị" trái một quy tắc đo được, hoặc cỡ chữ / layer trái bản vẽ gốc,
    /// TRƯỚC khi gửi cho AI. Chỉ nhận cụm rõ ràng: thà sót (AI còn công cụ confirm_rule_deviation) hơn là hỏi nhầm.
    /// </summary>
    public static class RequestConflicts
    {
        public const int Max = 6;

        private sealed class Tok { public string Text; public int Start, End; }

        private sealed class Num { public double Value; public string Unit; public int Start, End; public string Raw; }

        private static readonly Regex WordRx = new Regex(@"[\p{L}\p{N}]+", RegexOptions.Compiled);
        // không nhận "4x6m", "1:100", "3/4", "A1", phần thập phân của số khác
        private static readonly Regex NumRx = new Regex(@"(?<![\p{L}\p{N}.,:/×*])(\d+(?:[.,]\d+)?)(?:\s*(mm|cm|m2|m²|mét|m))?(?![\p{L}\p{N}²])(?![.,:/]\d)(?!\s*[x×*]\s*\d)", RegexOptions.Compiled);
        // cửa ghi "rộng x cao": 700x2100, 0,7×2,1m; ba số ("300x200x10") thì không phải
        private static readonly Regex SizeRx = new Regex(@"(?<![\p{L}\p{N}.,:/×*])(\d+(?:[.,]\d+)?)\s*(mm|cm|m)?\s*[x×*]\s*(\d+(?:[.,]\d+)?)\s*(mm|cm|m)?(?![\p{L}\p{N}²])(?!\s*[x×*]\s*\d)(?![.,:/]\d)", RegexOptions.Compiled);
        private static readonly HashSet<string> SizeWords = new HashSet<string> { "kich", "thuoc", "kt", "co", "kho", "loai", "la", "moi", "canh", "don", "doi", "mot", "hai", "rong", "cao" };
        private static readonly Regex ClauseRx = new Regex(@"[;\n]|[,.](?=\s|$)|\s(?:và|rồi)\s", RegexOptions.Compiled);
        private static readonly Regex LayerRx = new Regex(@"\blayer\s+[""“']?([A-Za-z0-9_\-$|]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // ------------------------------------------------------------------ ý vẽ / sửa

        private static readonly HashSet<string> DrawVerbs = new HashSet<string> { "vẽ", "thêm", "tạo", "đặt", "chèn", "sửa", "đổi", "làm", "dựng", "bố", "kéo", "nới", "thu", "mở", "chỉnh", "ghi", "viết", "chia" };
        private static readonly HashSet<string> DrawVerbsPlain = new HashSet<string> { "ve", "them", "tao", "dat", "chen", "sua", "doi", "lam", "bo", "keo", "noi", "chinh", "ghi", "viet", "chia" };
        private static readonly HashSet<string> AskVerbs = new HashSet<string> { "kiểm", "đo", "liệt", "tìm", "hỏi", "tại", "vì", "xem", "đọc", "so", "phân", "giải", "đếm", "tính", "tóm" };
        private static readonly HashSet<string> AskVerbsPlain = new HashSet<string> { "kiem", "liet", "tim", "hoi", "xem", "doc", "phan", "giai", "dem", "tinh", "tom" };

        /// <summary>+1 = nhờ vẽ / sửa, −1 = hỏi / kiểm tra, 0 = không rõ (theo động từ đầu tiên của câu).</summary>
        public static int Intent(string text)
        {
            string t = Norm(text);
            bool accented = Accented(t);
            foreach (var w in Words(t))
            {
                if ((accented ? DrawVerbs : DrawVerbsPlain).Contains(w.Text)) return 1;
                if ((accented ? AskVerbs : AskVerbsPlain).Contains(w.Text)) return -1;
            }
            return t.TrimEnd().EndsWith("?") ? -1 : 0;
        }

        // ------------------------------------------------------------------ dò

        /// <param name="baseStd">chuẩn từ bản vẽ gốc (đã áp bộ quy tắc); null = dự án chưa có.</param>
        /// <param name="scale">mẫu số tỷ lệ in: đổi chữ ghi theo chiều cao trong bản vẽ ("cao 250") ra mm trên giấy.</param>
        public static List<RequestConflict> Find(string text, string setName, IEnumerable<Rule> rules, DrawingStandard baseStd, double? scale)
        {
            var res = new List<RequestConflict>();
            if (string.IsNullOrWhiteSpace(text) || Intent(text) < 0) return res;
            string t = Norm(text);
            bool accented = Accented(t);
            var measurable = (rules ?? Enumerable.Empty<Rule>()).Where(r => r.Enabled && r.Measurable && !r.Undecided).ToList();
            foreach (var (from, to) in Clauses(t))
            {
                string clause = t.Substring(from, to - from);
                var words = Words(clause);
                var nums = NumRx.Matches(clause).Cast<Match>().Select(ToNum).ToList();
                foreach (var r in measurable)
                    foreach (var n in DoorWidths(clause, words, r, accented))
                    {
                        double? mm = InBase(n, "width", scale);
                        if (mm == null || RuleSkillConflicts.Satisfies(r, mm.Value)) continue;
                        Add(res, new RequestConflict
                        {
                            Object = r.Object, Param = r.Param, Requested = n.Raw, Required = RuleLogic.Condition(r),
                            Source = string.IsNullOrEmpty(setName) ? r.Source : $"bộ quy tắc \"{setName}\"" + (string.IsNullOrEmpty(r.Source) ? "" : " · " + r.Source),
                        });
                    }
                foreach (var r in measurable)
                    foreach (var n in nums)
                    {
                        string key = RuleLogic.ParamKey(r.Param);
                        if (!Applies(words, r.Object, key, n, r.Op, accented)) continue;
                        double? mm = InBase(n, key, scale);
                        if (mm == null || RuleSkillConflicts.Satisfies(r, mm.Value) || SameDirection(clause, n, r.Op)) continue;
                        Add(res, new RequestConflict
                        {
                            Object = r.Object, Param = r.Param, Requested = n.Raw, Required = RuleLogic.Condition(r),
                            Source = string.IsNullOrEmpty(setName) ? r.Source : $"bộ quy tắc \"{setName}\"" + (string.IsNullOrEmpty(r.Source) ? "" : " · " + r.Source),   // nhiều bộ: nguồn đã ghi tên bộ
                            PaperMm = key == "text_height" ? mm : null,
                        });
                    }
                if (baseStd == null) continue;
                foreach (var (label, paper) in BaseTexts(baseStd))
                    foreach (var n in nums)
                    {
                        if (!Applies(words, label, "text_height", n, "=", accented)) continue;
                        double? mm = InBase(n, "text_height", scale);
                        if (mm == null || Math.Abs(mm.Value - paper) <= Math.Max(0.01, paper * 0.01)) continue;
                        if (res.Any(x => x.Kind == "rule" && x.PaperMm == mm)) continue;   // quy tắc đứng trên: hỏi theo quy tắc
                        Add(res, new RequestConflict { Kind = "base", Object = label, Param = "chiều cao chữ", Requested = n.Raw, Required = RuleLogic.Fmt(paper) + " mm trên giấy", Source = "chuẩn dự án", PaperMm = mm });
                    }
            }
            if (baseStd != null) FindLayers(text, accented, baseStd, res);
            return res.Take(Max).ToList();
        }

        private static IEnumerable<(string, double)> BaseTexts(DrawingStandard s)
        {
            foreach (var x in s.Texts) yield return (x.Label, x.PaperMm);
            if (s.DimTextMm is double d && !s.Texts.Any(x => TextMatch.Fold(x.Label).Contains("kich thuoc"))) yield return ("Chữ kích thước", d);
        }

        /// <summary>"vẽ tường trên layer X": bản vẽ gốc đã có layer cho tường mà X không phải layer đó.</summary>
        private static void FindLayers(string text, bool accented, DrawingStandard baseStd, List<RequestConflict> res)
        {
            string raw = (text ?? "").Normalize(NormalizationForm.FormC);
            foreach (var (from, to) in Clauses(raw.ToLowerInvariant()))
            {
                string clause = raw.Substring(from, Math.Min(to, raw.Length) - from);
                var words = Words(Norm(clause));
                foreach (Match m in LayerRx.Matches(clause))
                {
                    string asked = m.Groups[1].Value;
                    var fits = baseStd.Layers.Where(kv => Purposes(kv.Value.Content).Any(p => Find(words, p, accented) != null)).ToList();
                    if (fits.Count == 0 || fits.Any(kv => string.Equals(kv.Key, asked, StringComparison.OrdinalIgnoreCase))) continue;
                    string obj = Purposes(fits[0].Value.Content).First(p => Find(words, p, accented) != null);
                    Add(res, new RequestConflict { Kind = "base", Object = obj, Param = "layer", Requested = asked, Required = string.Join(" / ", fits.Take(3).Select(kv => kv.Key)), Source = "chuẩn dự án", Layer = asked });
                }
            }
        }

        private static IEnumerable<string> Purposes(string content) =>
            (content ?? "").Split(',', '/', ';', '(', ')').Select(x => x.Trim()).Where(x => x.Length >= 3);

        private static void Add(List<RequestConflict> res, RequestConflict c)
        {
            if (!res.Any(x => x.Kind == c.Kind && x.Object == c.Object && x.Param == c.Param && x.Requested == c.Requested && x.Required == c.Required)) res.Add(c);
        }

        // ------------------------------------------------------------------ khớp một số với đối tượng + thông số

        /// <summary>
        /// FB-39: "cửa thoát nạn 700x2100" = rộng 700. Chỉ với cửa / cửa sổ và khi cụm số đứng ngay sau tên cửa: "cửa cạnh cột 700x700", dầm, ống gió thì không.
        /// Cửa đi mà số đầu lớn hẳn hơn số sau (2100x700) là ghi ngược, không đoán.
        /// </summary>
        private static IEnumerable<Num> DoorWidths(string clause, List<Tok> words, Rule r, bool accented)
        {
            string obj = " " + TextMatch.Fold(r.Object) + " ";
            if (RuleLogic.ParamKey(r.Param) != "width" || !obj.Contains(" cua ")) yield break;
            foreach (Match m in SizeRx.Matches(clause))
            {
                var hit = FindLast(words.Where(w => w.End <= m.Index).ToList(), r.Object, accented);
                if (hit == null || words.Any(w => w.Start >= hit.End && w.End <= m.Index && !SizeWords.Contains(TextMatch.Fold(w.Text)) && !w.Text.All(char.IsDigit))) continue;
                double V(int g) => double.Parse(m.Groups[g].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
                string unit = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[4].Success ? m.Groups[4].Value : null;
                if (!obj.Contains(" cua so ") && V(1) > V(3) * 1.5) continue;
                yield return new Num { Value = V(1), Unit = unit, Start = m.Index, End = m.Index + m.Length, Raw = m.Value.Trim() };
            }
        }

        private static bool Applies(List<Tok> words, string obj, string key, Num n, string op, bool accented)
        {
            if (key == "text_height") obj = Regex.Replace(Norm(obj), @"^chữ\s+", "");
            string[] phrase = Words(Norm(obj)).Select(w => w.Text).ToArray();
            if (phrase.Length == 0 || phrase.All(w => w.Length < 2)) return false;
            if (key == "count")
            {
                // "2 cái cửa", "1 lối thoát nạn": số đứng ngay trước đối tượng, không có đơn vị dài
                if (n.Unit != null) return false;
                var after = words.Where(w => w.Start >= n.End).ToList();
                if (after.Count > 0 && Is(after[0].Text, accented, "cái", "chiếc", "bộ")) after.RemoveAt(0);
                return after.Count > 0 && Find(after, obj, accented)?.Start == after[0].Start;
            }
            var before = words.Where(w => w.End <= n.Start).ToList();
            var hit = FindLast(before, obj, accented);
            if (hit == null) return false;
            var between = before.Where(w => w.Start >= hit.End).ToList();
            // thông số gần số nhất, cách số tối đa 3 từ ("rộng khoảng 1,2 m", "cao là 2,5")
            string kw = null;
            for (int i = between.Count - 1; i >= 0 && between.Count - 1 - i <= 3 && kw == null; i--) kw = KeyOf(between, i, accented);
            if (kw != null) return kw == key && between.Count <= 9;
            // "hành lang 1,2 m": không nói thông số thì chỉ hiểu là bề rộng với quy tắc tối thiểu
            return key == "width" && op == ">=" && n.Unit != null && between.Count == 0;
        }

        private static string KeyOf(List<Tok> w, int i, bool accented)
        {
            string prev = i > 0 ? w[i - 1].Text : "";
            if (Is(w[i].Text, accented, "rộng", "thủy", "thuỷ")) return "width";
            if (Is(w[i].Text, accented, "dài")) return "length";
            if (Is(w[i].Text, accented, "cao", "cỡ")) return "text_height";
            if (Is(w[i].Text, accented, "cách")) return "gap";
            if (Is(w[i].Text, accented, "kính")) return Is(prev, accented, "bán") ? "radius" : "diameter";
            if (Is(w[i].Text, accented, "tích")) return "area";
            if (Is(w[i].Text, accented, "sâu", "dày", "dốc")) return "other";
            return null;
        }

        private static bool Is(string word, bool accented, params string[] any) => any.Any(a => accented ? word == a : word == TextMatch.Fold(a));

        /// <summary>Số → mm (độ dài), mm² (diện tích), cái; chữ → mm trên giấy. null = không chắc đơn vị, không so.</summary>
        private static double? InBase(Num n, string key, double? scale)
        {
            string u = n.Unit == "mét" ? "m" : n.Unit == "m²" ? "m2" : n.Unit;
            if (key == "count") return n.Value;
            if (key == "area") return u == "m2" ? n.Value * 1e6 : (double?)null;
            if (u == "m2") return null;
            if (key == "text_height")
            {
                if (u != null && u != "mm") return null;
                if (n.Value < 20) return n.Value;                       // "cao 2,5": mm trên giấy
                return scale > 0 ? n.Value / scale.Value : (double?)null; // "cao 250": chiều cao trong bản vẽ
            }
            if (u != null) return RuleLogic.ToBase(n.Value, u);
            if (n.Value >= 100) return n.Value;                         // "rộng 1200": mm
            return n.Value < 20 ? n.Value * 1000 : (double?)null;       // "rộng 1,2": m
        }

        /// <summary>"rộng tối thiểu 1,2 m" với quy tắc ≥ 1,4 m: vẽ 1,4 m là thỏa cả hai, không phải trái quy tắc.</summary>
        private static bool SameDirection(string clause, Num n, string op)
        {
            string left = " " + TextMatch.Fold(clause.Substring(0, n.Start)) + " ";
            if (left.Length > 26) left = left.Substring(left.Length - 26);
            string sign = clause.Substring(0, n.Start).TrimEnd();
            bool min = left.Contains(" toi thieu ") || left.Contains(" it nhat ") || left.Contains(" khong nho hon ") || left.Contains(" tro len ") || left.Contains(" lon hon ") || sign.EndsWith("≥") || sign.EndsWith(">=") || sign.EndsWith(">");
            bool max = left.Contains(" toi da ") || left.Contains(" khong qua ") || left.Contains(" khong lon hon ") || (left.Contains(" nho hon ") && !left.Contains(" khong nho hon ")) || sign.EndsWith("≤") || sign.EndsWith("<=") || sign.EndsWith("<");
            return op == ">=" && min && !max || op == "<=" && max;
        }

        // ------------------------------------------------------------------ chữ

        private static string Norm(string s) => (s ?? "").Normalize(NormalizationForm.FormC).ToLowerInvariant();

        /// <summary>Câu có dấu thì so có dấu ("cửa" ≠ "của"); gõ không dấu thì so không dấu.</summary>
        private static bool Accented(string s) => s.Any(c => c >= 128 && char.IsLetter(c));

        private static List<Tok> Words(string s) => WordRx.Matches(s).Cast<Match>().Select(m => new Tok { Text = m.Value, Start = m.Index, End = m.Index + m.Length }).ToList();

        private static Num ToNum(Match m) => new Num
        {
            Value = double.Parse(m.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture),
            Unit = m.Groups[2].Success ? m.Groups[2].Value : null, Start = m.Index, End = m.Index + m.Length, Raw = m.Value.Trim(),
        };

        private static IEnumerable<(int, int)> Clauses(string s)
        {
            int start = 0;
            foreach (Match m in ClauseRx.Matches(s))
            {
                if (m.Index > start) yield return (start, m.Index);
                start = m.Index + m.Length;
            }
            if (start < s.Length) yield return (start, s.Length);
        }

        /// <summary>Đối tượng trong câu: cả cụm, hoặc hai từ đầu của cụm từ ba từ trở lên ("hành lang" của "hành lang thoát nạn").</summary>
        private static Tok Find(List<Tok> words, string obj, bool accented) => All(words, obj, accented).FirstOrDefault();
        private static Tok FindLast(List<Tok> words, string obj, bool accented) => All(words, obj, accented).LastOrDefault();

        private static IEnumerable<Tok> All(List<Tok> words, string obj, bool accented)
        {
            string[] full = Words(Norm(obj)).Select(w => accented ? w.Text : TextMatch.Fold(w.Text)).ToArray();
            if (full.Length == 0) yield break;
            string[] head = full.Length >= 3 ? full.Take(2).ToArray() : full;
            for (int i = 0; i + head.Length <= words.Count; i++)
            {
                if (!head.Select((h, k) => words[i + k].Text == h).All(x => x)) continue;
                int len = i + full.Length <= words.Count && full.Select((h, k) => words[i + k].Text == h).All(x => x) ? full.Length : head.Length;
                yield return new Tok { Text = "", Start = words[i].Start, End = words[i + len - 1].End };
            }
        }
    }
}
