using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    // Cộng khối lượng theo layer / block / ký hiệu (docs/ke-hoach-ve-shop.md, việc 5).

    public sealed class QuantityGroup
    {
        public string Name = "";
        /// <summary>count | length | area</summary>
        public string Measure = "count";
        public List<string> Layers, Blocks, Types;
        public string Text;
        /// <summary>null | block | layer | tên ô thuộc tính: tách nhóm thành từng dòng theo giá trị này.</summary>
        public string Split;

        public static QuantityGroup FromJson(Dictionary<string, object> d)
        {
            string S(string k) => d.TryGetValue(k, out var v) && v is string s && s.Trim().Length > 0 ? s.Trim() : null;
            List<string> L(string k) => d.TryGetValue(k, out var v) ? (v is List<object> l ? l.OfType<string>().Where(x => x.Trim().Length > 0).Select(x => x.Trim()).ToList() : v is string s ? new List<string> { s.Trim() } : null) : null;
            var g = new QuantityGroup { Name = S("name") ?? "", Measure = S("measure") ?? "count", Layers = L("layers"), Blocks = L("blocks"), Types = L("types"), Text = S("text"), Split = S("split") };
            if (g.Measure != "count" && g.Measure != "length" && g.Measure != "area") throw ToolException.Invalid("measure phải là count, length hoặc area.");
            if (Empty(g.Layers) && Empty(g.Blocks) && Empty(g.Types) && g.Text == null) throw ToolException.Invalid($"Nhóm \"{g.Name}\" chưa nói đếm gì: cần layers, blocks, types hoặc text.");
            return g;
        }

        public Dictionary<string, object> ToJson()
        {
            var d = new Dictionary<string, object> { ["name"] = Name, ["measure"] = Measure };
            void L(string k, List<string> v) { if (!Empty(v)) d[k] = v.Cast<object>().ToList(); }
            L("layers", Layers); L("blocks", Blocks); L("types", Types);
            if (Text != null) d["text"] = Text;
            if (Split != null) d["split"] = Split;
            return d;
        }

        internal static bool Empty(List<string> l) => l == null || l.Count == 0;
    }

    public sealed class QuantityRow
    {
        public string Name = "", Unit = "";
        public double Value;
        /// <summary>Chưa làm tròn, và thứ tự nhóm: để cộng nhiều file.</summary>
        internal double Raw;
        internal int Group;
        public int Count;
        public readonly Dictionary<string, int> Types = new Dictionary<string, int>();
        public readonly List<string> Handles = new List<string>();
    }

    public static class Quantities
    {
        private static readonly HashSet<string> Curves = new HashSet<string> { "LINE", "POLYLINE", "ARC", "CIRCLE", "ELLIPSE", "SPLINE" };
        private static readonly HashSet<string> Areas = new HashSet<string> { "POLYLINE", "CIRCLE", "HATCH" };

        public static bool Like(string value, string pattern) =>
            Regex.IsMatch(value ?? "", "^" + Regex.Escape(pattern).Replace("\\*", ".*") + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);

        private static bool Any(List<string> patterns, string value) => QuantityGroup.Empty(patterns) || patterns.Any(p => Like(value, p));

        private static bool Matches(QuantityGroup g, CadEntity e)
        {
            if (e.Xref || !Any(g.Layers, e.Layer) || !Any(g.Types, e.Type)) return false;
            if (!QuantityGroup.Empty(g.Blocks) && (e.Type != "INSERT" || !Any(g.Blocks, e.Block))) return false;
            if (g.Text != null && !((e.Type == "TEXT" || e.Type == "MTEXT") && Like((e.Text ?? "").Trim(), g.Text)) && !(e.Attributes != null && e.Attributes.Any(a => Like((a.Value ?? "").Trim(), g.Text)))) return false;
            if (g.Measure == "length") return Curves.Contains(e.Type);
            if (g.Measure == "area") return Areas.Contains(e.Type) && e.Area > 0;
            return true;
        }

        private static string Key(QuantityGroup g, CadEntity e)
        {
            if (g.Split == null) return "";
            if (g.Split == "layer") return e.Layer;
            if (g.Split == "block") return e.Block ?? e.Type;
            string v = e.Attributes?.Where(a => a.Key.Equals(g.Split, StringComparison.OrdinalIgnoreCase)).Select(a => (a.Value ?? "").Trim()).FirstOrDefault();
            return string.IsNullOrEmpty(v) ? "(trống)" : v;
        }

        /// <param name="mm">1 đơn vị bản vẽ = bao nhiêu mm; 0 = bản vẽ không đặt đơn vị (chỉ đếm được số lượng).</param>
        public static List<QuantityRow> Compute(IEnumerable<CadEntity> ents, IList<QuantityGroup> groups, double mm)
        {
            if (mm <= 0 && groups.Any(g => g.Measure != "count"))
                throw ToolException.Invalid("Bản vẽ không đặt đơn vị nên không đổi được ra m / m². Hỏi người dùng 1 đơn vị là bao nhiêu mm rồi truyền unit_mm.");
            var list = ents as IList<CadEntity> ?? ents.ToList();
            var res = new List<QuantityRow>();
            for (int gi = 0; gi < groups.Count; gi++)
            {
                var g = groups[gi];
                var rows = new Dictionary<string, QuantityRow>(StringComparer.OrdinalIgnoreCase);
                if (g.Split == null) rows[""] = new QuantityRow();   // nhóm không có gì vẫn ra dòng 0
                foreach (var e in list)
                {
                    if (!Matches(g, e)) continue;
                    string k = Key(g, e);
                    if (!rows.TryGetValue(k, out var r)) rows[k] = r = new QuantityRow { Name = k };
                    r.Count += e.Copies;
                    r.Types[e.Type] = (r.Types.TryGetValue(e.Type, out var n) ? n : 0) + e.Copies;
                    r.Value += g.Measure == "count" ? e.Copies : g.Measure == "length" ? (e.Type == "CIRCLE" ? 2 * Math.PI * e.Radius : e.Length) * mm / 1000 * e.Copies : e.Area * mm * mm / 1e6 * e.Copies;
                    r.Handles.Add(e.Handle);
                }
                foreach (var r in rows.OrderBy(x => ShopProject.NaturalKey(x.Key), StringComparer.Ordinal).Select(x => x.Value))
                {
                    r.Name = r.Name.Length == 0 ? g.Name : g.Name.Length == 0 ? r.Name : g.Name + " " + r.Name;
                    r.Unit = g.Measure == "count" ? "cái" : g.Measure == "length" ? "m" : "m²";
                    r.Raw = r.Value; r.Group = gi;
                    r.Value = Math.Round(r.Value, g.Measure == "count" ? 0 : 2);
                    res.Add(r);
                }
            }
            return res;
        }

        /// <summary>Cộng kết quả của nhiều file (cùng groups): cộng số chưa làm tròn rồi mới làm tròn.</summary>
        public static List<QuantityRow> Sum(IEnumerable<List<QuantityRow>> parts) => parts.SelectMany(x => x)
            .GroupBy(r => r.Group + "|" + r.Name.ToUpperInvariant() + "|" + r.Unit).Select(g =>
            {
                var a = g.First();
                var s = new QuantityRow { Name = a.Name, Unit = a.Unit, Group = a.Group, Raw = g.Sum(x => x.Raw), Count = g.Sum(x => x.Count) };
                s.Value = Math.Round(s.Raw, a.Unit == "cái" ? 0 : 2);
                foreach (var t in g.SelectMany(x => x.Types)) s.Types[t.Key] = (s.Types.TryGetValue(t.Key, out var n) ? n : 0) + t.Value;
                return s;
            }).OrderBy(r => r.Group).ThenBy(r => ShopProject.NaturalKey(r.Name), StringComparer.Ordinal).ToList();

        /// <summary>Người dùng chưa nói nhóm nào: đếm theo từng block, không tính bản vẽ nền.</summary>
        public static List<QuantityGroup> Default() => new List<QuantityGroup> { new QuantityGroup { Name = "", Measure = "count", Types = new List<string> { "INSERT" }, Split = "block" } };

        /// <summary>Chỗ dễ cộng hai lần, để nói cho người dùng: diện tích lấy cả hatch lẫn đường bao.</summary>
        public static List<string> Doubts(IList<QuantityRow> rows) => rows
            .Where(r => r.Unit == "m²" && r.Types.ContainsKey("HATCH") && r.Types.Keys.Any(t => t != "HATCH"))
            .Select(r => $"\"{r.Name}\": có cả hatch lẫn đường bao, diện tích có thể bị cộng hai lần; chọn types [\"HATCH\"] hoặc [\"POLYLINE\"]").ToList();
    }

    /// <summary>Bảng để chèn vào bản vẽ hoặc xuất Excel.</summary>
    public sealed class TableData
    {
        public string Kind = "", Title = "";
        public List<string> Headers = new List<string>();
        /// <summary>string hoặc double.</summary>
        public List<List<object>> Rows = new List<List<object>>();

        public Dictionary<string, object> ToJson() => new Dictionary<string, object> { ["kind"] = Kind, ["title"] = Title, ["headers"] = Headers.Cast<object>().ToList(), ["rows"] = Rows.Select(r => (object)r).ToList() };

        public static TableData FromJson(Dictionary<string, object> d) => new TableData
        {
            Kind = ShopRecords.S(d, "kind"), Title = ShopRecords.S(d, "title"), Headers = d.TryGetValue("headers", out var h) && h is List<object> hl ? hl.OfType<string>().ToList() : new List<string>(),
            Rows = d.TryGetValue("rows", out var v) && v is List<object> rl ? rl.OfType<List<object>>().ToList() : new List<List<object>>(),
        };

        public static string CellText(object v) => v is double d ? ProjectStandard.Num(d) : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) ?? "";

        public static TableData Quantity(IList<QuantityRow> rows, string title) => new TableData
        {
            Kind = "quantities", Title = title ?? "BẢNG KHỐI LƯỢNG", Headers = new List<string> { "STT", "Tên", "Đơn vị", "Khối lượng" },
            Rows = rows.Select((r, i) => new List<object> { (double)(i + 1), r.Name, r.Unit, r.Value }).ToList(),
        };

        public static TableData Sheets(IList<ShopSheet> rows, string title)
        {
            bool files = rows.Select(s => s.File.ToLowerInvariant()).Where(f => f.Length > 0).Distinct().Count() > 1;
            var t = new TableData { Kind = "sheets", Title = title ?? "DANH MỤC BẢN VẼ", Headers = new List<string> { "STT", "Số bản vẽ", "Tên bản vẽ", "Tỷ lệ", "Khổ giấy", "Lần sửa" } };
            if (files) t.Headers.Add("File");
            t.Rows = rows.Select((s, i) =>
            {
                var r = new List<object> { (double)(i + 1), s.Number, s.Name, s.ScaleText.Trim().Length > 0 ? s.ScaleText.Trim() : string.Join(", ", s.Scales.Take(3).Select(x => "1:" + ProjectStandard.Num(x))), s.Paper, s.Revision };
                if (files) r.Add(s.File);
                return r;
            }).ToList();
            return t;
        }

        /// <summary>Bề rộng từng cột theo số ký tự dài nhất (tính bằng chiều cao chữ).</summary>
        public List<double> ColumnWidths(double textHeight) => Headers.Select((h, c) =>
            Math.Min(60, Math.Max(h.Length, Rows.Select(r => c < r.Count ? CellText(r[c]).Split('\n').Max(x => x.Length) : 0).DefaultIfEmpty(0).Max()) + 2) * textHeight * 0.85).ToList();
    }
}
