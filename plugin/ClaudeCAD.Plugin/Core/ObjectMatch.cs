using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// FB-15 đợt 2: "cửa thoát nạn" của bộ quy tắc là những layer / block nào trong bản vẽ. Người dùng xác nhận rồi mới dùng; lưu kèm
    /// bộ quy tắc nên bản vẽ khác cùng dự án dùng lại.
    /// </summary>
    public sealed class ObjectMap
    {
        public const int MaxNames = 40;
        public string Object = "";
        /// <summary>Tên hoặc mẫu có * và ? ("CUA-*").</summary>
        public List<string> Layers = new List<string>(), Blocks = new List<string>();
        /// <summary>"" = mọi dạng; closed = polyline kín, line = đường thẳng / polyline (tường, mép hành lang), text, hatch.</summary>
        public string Shape = "";

        public static readonly string[] Shapes = { "", "closed", "line", "text", "hatch" };

        public string Key => TextMatch.Fold(Object);
        public bool IsEmpty => Layers.Count + Blocks.Count == 0;

        public string Describe()
        {
            var parts = new List<string>();
            if (Layers.Count > 0) parts.Add("layer " + string.Join(", ", Layers) + (Shape == "closed" ? " (polyline kín)" : Shape == "line" ? " (đường)" : Shape == "text" ? " (chữ)" : Shape == "hatch" ? " (hatch)" : ""));
            if (Blocks.Count > 0) parts.Add("block " + string.Join(", ", Blocks));
            return string.Join(" / ", parts);
        }

        /// <summary>Block: theo tên block. Còn lại: theo layer + dạng. Có tên block rồi thì block khác tên trên cùng layer không tính.</summary>
        public bool Matches(VShape s)
        {
            if (s.Block != null && Blocks.Any(b => Like(b, s.Block))) return true;
            if (s.Block != null && Blocks.Count > 0) return false;
            if (!Layers.Any(l => Like(l, s.Layer))) return false;
            switch (Shape)
            {
                case "closed": return s.Type == "POLY" && s.Closed;
                case "line": return s.Type == "LINE" || s.Type == "POLY";
                case "text": return s.Type == "TEXT";
                case "hatch": return s.Type == "HATCH";
                default: return true;
            }
        }

        public static bool Like(string pattern, string name)
        {
            if (string.IsNullOrEmpty(pattern) || name == null) return false;
            if (pattern.IndexOfAny(new[] { '*', '?' }) < 0) return pattern.Equals(name, StringComparison.OrdinalIgnoreCase);
            return Regex.IsMatch(name, "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        public Dictionary<string, object> ToJson() => new Dictionary<string, object>
        {
            ["object"] = Object, ["layers"] = Layers.Cast<object>().ToList(), ["blocks"] = Blocks.Cast<object>().ToList(), ["shape"] = Shape,
        };

        /// <summary>Đọc từ file hoặc từ AI; null = không dùng được.</summary>
        public static ObjectMap FromJson(Dictionary<string, object> d)
        {
            if (d == null) return null;
            string S(string k) => d.TryGetValue(k, out var v) && v is string s ? RuleLogic.Clean(s) : "";
            List<string> L(string k) => d.TryGetValue(k, out var v) && v is List<object> l
                ? l.OfType<string>().Select(x => x.Trim()).Where(x => x.Trim('*', '?', ' ').Length > 0 && x.Length <= 255).Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxNames).ToList() : new List<string>();
            var m = new ObjectMap { Object = S("object"), Layers = L("layers"), Blocks = L("blocks"), Shape = Shapes.Contains(S("shape")) ? S("shape") : "" };
            return m.Object.Length == 0 ? null : m;
        }
    }

    /// <summary>Một layer hoặc block của bản vẽ, kèm số đối tượng theo dạng.</summary>
    public sealed class DrawingName
    {
        public string Name;
        public bool IsBlock;
        public int Count;
        public string Kinds = "";
        public List<string> Handles = new List<string>();
        public string Label => (IsBlock ? "Block " : "Layer ") + Name;
    }

    public static class ObjectMatch
    {
        public const int MaxHandles = 200, MaxSeen = 2000, MaxNamesToAi = 250;

        public static List<DrawingName> Inventory(IEnumerable<VShape> shapes)
        {
            var list = shapes as IList<VShape> ?? shapes.ToList();
            DrawingName One(string name, bool block, IEnumerable<VShape> g)
            {
                var l = g.ToList();
                string Kind(VShape s) => s.Block != null ? "block" : s.Type == "POLY" ? (s.Closed ? "polyline kín" : "polyline") : s.Type == "LINE" ? "line" : s.Type == "TEXT" ? "chữ" : s.Type == "HATCH" ? "hatch" : s.Type == "DIM" ? "dim" : s.Type == "ARC" || s.Type == "CIRCLE" ? "cung / tròn" : "khác";
                return new DrawingName
                {
                    Name = name, IsBlock = block, Count = l.Count, Handles = l.Where(s => s.Handle != null).Take(MaxHandles).Select(s => s.Handle).ToList(),
                    Kinds = string.Join(", ", l.GroupBy(Kind).OrderByDescending(x => x.Count()).Take(4).Select(x => x.Count() + " " + x.Key)),
                };
            }
            return list.GroupBy(s => s.Layer ?? "0", StringComparer.OrdinalIgnoreCase).Select(g => One(g.Key, false, g))
                .Concat(list.Where(s => !string.IsNullOrEmpty(s.Block)).GroupBy(s => s.Block, StringComparer.OrdinalIgnoreCase).Select(g => One(g.Key, true, g)))
                .OrderBy(n => n.IsBlock).ThenByDescending(n => n.Count).ToList();
        }

        /// <summary>Bộ lọc của một quy tắc: layer ghi trong quy tắc + bảng khớp của đối tượng. null = chưa xác định đối tượng.</summary>
        public static Func<VShape, bool> Filter(Rule r, IEnumerable<ObjectMap> maps)
        {
            var m = MapOf(r.Object, maps);
            if (r.Layers.Count == 0 && (m == null || m.IsEmpty)) return null;
            return s => r.Layers.Any(l => l.Equals(s.Layer, StringComparison.OrdinalIgnoreCase)) || (m != null && m.Matches(s));
        }

        /// <summary>Bộ lọc cho một đối tượng của quy tắc: đối tượng chính (kèm layer ghi trong quy tắc) hoặc đối tượng thứ hai ("tới cửa thoát").</summary>
        public static Func<VShape, bool> Filter(Rule r, string obj, IEnumerable<ObjectMap> maps)
        {
            if (TextMatch.Fold(obj) == TextMatch.Fold(r.Object)) return Filter(r, maps);
            var m = MapOf(obj, maps);
            return m == null || m.IsEmpty ? (Func<VShape, bool>)null : m.Matches;
        }

        public static ObjectMap MapOf(string obj, IEnumerable<ObjectMap> maps)
        {
            string key = TextMatch.Fold(obj);
            return maps?.FirstOrDefault(m => m.Key == key);
        }

        /// <summary>"layer A-DOOR / block CUA-*": nơi quy tắc tìm đối tượng.</summary>
        public static string Where(Rule r, IEnumerable<ObjectMap> maps)
        {
            var m = MapOf(r.Object, maps);
            var parts = new List<string>();
            if (r.Layers.Count > 0) parts.Add("layer " + string.Join(", ", r.Layers));
            if (m != null && !m.IsEmpty) parts.Add(m.Describe());
            return string.Join(" / ", parts);
        }

        /// <summary>
        /// Đối tượng cần hỏi: quy tắc đo được mà bản vẽ không có gì khớp, hoặc bản vẽ có layer / block mới (chưa từng hỏi) tên gần với
        /// đối tượng. absent = đối tượng người dùng nói là không có trong bản vẽ này.
        /// </summary>
        public static List<string> Needed(RuleSet set, IList<VShape> shapes, List<DrawingName> names, ICollection<string> absent)
        {
            var seen = new HashSet<string>(set.SeenNames, StringComparer.OrdinalIgnoreCase);
            var fresh = seen.Count == 0 ? new List<string>() : names.Where(n => !seen.Contains(n.Name)).Select(n => n.Name).ToList();
            var res = new List<string>();
            foreach (var g in set.Rules.Where(r => r.Enabled && r.Measurable).SelectMany(r => RuleLogic.ObjectsOf(r).Select(o => (rule: r, obj: o))).GroupBy(x => TextMatch.Fold(x.obj)))
            {
                var filters = g.Select(x => Filter(x.rule, x.obj, set.Objects)).ToList();
                bool NewName() => fresh.Count > 0 && RuleLogic.SuggestLayers(g.First().obj, fresh).Any(n => !names.Where(x => x.Name.Equals(n, StringComparison.OrdinalIgnoreCase))
                    .All(x => shapes.Where(s => (x.IsBlock ? s.Block : s.Layer)?.Equals(x.Name, StringComparison.OrdinalIgnoreCase) == true).All(s => filters.Any(f => f != null && f(s)))));
                bool found = filters.All(f => f != null && shapes.Any(f));
                if (found || absent?.Contains(g.Key) == true ? NewName() : true) res.Add(g.First().obj);
            }
            return res;
        }

        /// <summary>Danh sách gửi AI: tên và số lượng, không gửi hình. Bản vẽ quá nhiều tên thì lấy các tên nhiều đối tượng nhất.</summary>
        public static string ForAi(RuleSet set, List<string> objects, List<DrawingName> names)
        {
            object Row(DrawingName n) => new Dictionary<string, object> { ["name"] = n.Name, ["count"] = n.Count, ["has"] = n.Kinds };
            return JsonCodec.Serialize(new Dictionary<string, object>
            {
                ["objects"] = objects.Select(o => (object)new Dictionary<string, object>
                {
                    ["object"] = RuleLogic.Clean(o),
                    ["rules"] = set.Rules.Where(r => r.Enabled && r.Measurable && RuleLogic.ObjectsOf(r).Any(x => TextMatch.Fold(x) == TextMatch.Fold(o))).Take(5).Select(r => (object)RuleLogic.Clean((TextMatch.Fold(r.Object) == TextMatch.Fold(o) ? "" : r.Object + ": ") + r.Param + " " + RuleLogic.Condition(r))).ToList(),
                }).ToList(),
                ["layers"] = names.Where(n => !n.IsBlock).Take(MaxNamesToAi).Select(Row).ToList(),
                ["blocks"] = names.Where(n => n.IsBlock).Take(MaxNamesToAi).Select(Row).ToList(),
            });
        }

        /// <summary>Đề xuất của AI cho các đối tượng đang hỏi; tên không có trong bản vẽ bị bỏ.</summary>
        public static Dictionary<string, (ObjectMap map, string why)> FromAi(IEnumerable<object> rows, List<string> objects, List<DrawingName> names)
        {
            var res = new Dictionary<string, (ObjectMap, string)>();
            foreach (var d in (rows ?? new List<object>()).OfType<Dictionary<string, object>>())
            {
                var m = ObjectMap.FromJson(d);
                var asked = m == null ? null : objects.FirstOrDefault(o => TextMatch.Fold(o) == m.Key);
                if (asked == null || res.ContainsKey(m.Key)) continue;
                m.Object = asked;
                m.Layers.RemoveAll(l => !names.Any(n => !n.IsBlock && ObjectMap.Like(l, n.Name)));
                m.Blocks.RemoveAll(b => !names.Any(n => n.IsBlock && ObjectMap.Like(b, n.Name)));
                string why = d.TryGetValue("why", out var w) && w is string ws ? RuleLogic.Clean(ws) : "";
                if (!m.IsEmpty) res[m.Key] = (m, why.Length > 200 ? why.Substring(0, 200) + "…" : why);
            }
            return res;
        }

        /// <summary>Đoán tại máy theo tên (AI không trả lời được, hoặc AI bỏ sót); null = không đoán được.</summary>
        public static ObjectMap Guess(string obj, List<DrawingName> names)
        {
            var m = new ObjectMap { Object = obj };
            m.Blocks = RuleLogic.SuggestLayers(obj, names.Where(n => n.IsBlock).Select(n => n.Name));
            m.Layers = RuleLogic.SuggestLayers(obj, names.Where(n => !n.IsBlock).Select(n => n.Name)).Take(1).ToList();
            return m.IsEmpty ? null : m;
        }

        /// <summary>
        /// Đoán khá chắc (FB-26): AI và phép đoán theo tên cùng chỉ ra một chỗ, và AI không chọn thêm gì ngoài đó hay kiểu hình học riêng.
        /// </summary>
        public static bool Sure(ObjectMap ai, string obj, List<DrawingName> names)
        {
            var g = ai == null || ai.IsEmpty ? null : Guess(obj, names);
            if (g == null || ai.Shape.Length > 0) return false;
            bool Within(List<string> mine, List<string> guess, bool block) =>
                names.Where(n => n.IsBlock == block && mine.Any(p => ObjectMap.Like(p, n.Name))).All(n => guess.Contains(n.Name, StringComparer.OrdinalIgnoreCase));
            return Within(ai.Layers, g.Layers, false) && Within(ai.Blocks, g.Blocks, true);
        }

        /// <summary>Ghi các kết quả đã xác nhận vào bộ quy tắc, nhớ các tên đã hỏi. Đối tượng đã có bảng khớp thì gộp thêm (add) hoặc thay.</summary>
        public static void Apply(RuleSet set, IEnumerable<ObjectMap> confirmed, IEnumerable<DrawingName> names, bool add)
        {
            foreach (var m in confirmed)
            {
                var old = MapOf(m.Object, set.Objects);
                if (old == null) { set.Objects.Add(m); continue; }
                old.Layers = (add ? old.Layers.Concat(m.Layers) : m.Layers).Distinct(StringComparer.OrdinalIgnoreCase).Take(ObjectMap.MaxNames).ToList();
                old.Blocks = (add ? old.Blocks.Concat(m.Blocks) : m.Blocks).Distinct(StringComparer.OrdinalIgnoreCase).Take(ObjectMap.MaxNames).ToList();
                if (!add || old.Shape != m.Shape) old.Shape = add ? "" : m.Shape;
            }
            var seen = new HashSet<string>(set.SeenNames, StringComparer.OrdinalIgnoreCase);
            foreach (var n in names) if (seen.Count < MaxSeen && seen.Add(n.Name)) set.SeenNames.Add(n.Name);
        }

        /// <summary>Bỏ dạng hình học khi người dùng tự chọn lại tên.</summary>
        public static ObjectMap Picked(string obj, IEnumerable<DrawingName> chosen)
        {
            var l = chosen.ToList();
            return new ObjectMap { Object = obj, Layers = l.Where(n => !n.IsBlock).Select(n => n.Name).ToList(), Blocks = l.Where(n => n.IsBlock).Select(n => n.Name).ToList() };
        }
    }
}
