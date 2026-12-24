using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Một đối tượng nằm thẳng trong bản vẽ (block tính cả phần bên trong) đã đổi giữa hai bản.</summary>
    public sealed class ShapeChange
    {
        /// <summary>added | changed | removed</summary>
        public string Kind;
        public VShape Old, New;
        public VShape Shape => New ?? Old;

        public string Say()
        {
            var s = Shape;
            string what;
            switch (s.Type)
            {
                case "LINE": what = "đường"; break;
                case "POLY": what = "polyline"; break;
                case "ARC": what = "cung"; break;
                case "CIRCLE": what = "đường tròn"; break;
                case "TEXT": what = "chữ"; break;
                case "DIM": what = "kích thước"; break;
                case "HATCH": what = "hatch"; break;
                default: what = s.Block != null ? "block " + s.Block : "đối tượng"; break;
            }
            string Cut(string t) { t = (t ?? "").Replace("\r", " ").Replace("\n", " ").Trim(); return t.Length > 60 ? t.Substring(0, 60) + "…" : t; }
            string a = Old?.Text ?? Old?.Content, b = New?.Text ?? New?.Content, text = "";
            if (Kind == "changed" && a != b) text = $" \"{Cut(a)}\" → \"{Cut(b)}\"";
            else if (s.Type == "TEXT") text = $" \"{Cut(s.Text)}\"";
            return (Kind == "added" ? "thêm " : Kind == "removed" ? "xóa " : "sửa ") + what + text + $" (layer {s.Layer})";
        }
    }

    /// <summary>So hình của một bản vẽ ở hai thời điểm, theo handle. Không xét phần trong bản vẽ nền, màu, nét, lực nét.</summary>
    public static class ShopDiff
    {
        public static List<ShapeChange> Compare(FileShapes before, FileShapes now)
        {
            var a = Units(before); var b = Units(now);
            var res = new List<ShapeChange>();
            var gone = new List<(VShape s, string sig)>(); var fresh = new List<(VShape s, string sig)>();
            foreach (var kv in a)
                if (!b.TryGetValue(kv.Key, out var n)) gone.Add(kv.Value);
                else if (n.sig != kv.Value.sig) res.Add(new ShapeChange { Kind = "changed", Old = kv.Value.s, New = n.s });
            foreach (var kv in b) if (!a.ContainsKey(kv.Key)) fresh.Add(kv.Value);
            // xóa đi vẽ lại y như cũ, hoặc cắt dán: hình không đổi thì không phải thay đổi
            var pool = fresh.GroupBy(x => x.sig).ToDictionary(g => g.Key, g => g.Count());
            var same = new Dictionary<string, int>();
            foreach (var g in gone)
                if (pool.TryGetValue(g.sig, out var n) && n > 0) { pool[g.sig] = n - 1; same[g.sig] = (same.TryGetValue(g.sig, out var k) ? k : 0) + 1; }
                else res.Add(new ShapeChange { Kind = "removed", Old = g.s });
            foreach (var f in fresh)
                if (same.TryGetValue(f.sig, out var k) && k > 0) same[f.sig] = k - 1;
                else res.Add(new ShapeChange { Kind = "added", New = f.s });
            return res;
        }

        private static Dictionary<string, (VShape s, string sig)> Units(FileShapes f)
        {
            double step = 0.1 / (f.MmPerUnit > 0 ? f.MmPerUnit : 1);
            var res = new Dictionary<string, (VShape, string)>(StringComparer.OrdinalIgnoreCase);
            foreach (var g in f.Shapes.Where(s => s.Handle != null && s.InXref == null).GroupBy(s => NestedShapes.Top(s.Handle), StringComparer.OrdinalIgnoreCase))
            {
                var top = g.FirstOrDefault(s => s.Parent == null);
                if (top == null) continue;
                double st = top.Layout == null ? step : 0.1;
                var inner = g.Where(s => s.Parent != null).Select(s => Sig(s, st)).OrderBy(x => x, StringComparer.Ordinal).ToList();
                res[g.Key] = (top, DrawingSnapshot.Sig(new[] { Sig(top, st) }.Concat(inner)));
            }
            return res;
        }

        private static string Sig(VShape s, double step)
        {
            var p = new List<string> { s.Type, (s.Layer ?? "").ToUpperInvariant(), s.Layout ?? "", s.Block != null && s.Block.StartsWith("*", StringComparison.Ordinal) ? "*" : s.Block ?? "", s.Text ?? "", s.Content ?? "", s.Closed ? "1" : "" };
            void N(double v, double st) { double r = Math.Round(v / st); p.Add(r == 0 ? "0" : r.ToString("0", CultureInfo.InvariantCulture)); }
            void P(double[] v) { if (v == null) p.Add("-"); else { N(v[0], step); N(v[1], step); } }
            foreach (var v in s.Pts) P(v);
            foreach (var v in s.Bulges ?? new List<double>()) N(v, 1e-4);
            P(s.Center); P(s.Insert);
            N(s.Radius, step); N(s.TextHeight, step); N(s.StartAngle, 1e-4); N(s.EndAngle, 1e-4);
            // chữ và nét đã đủ bằng số liệu riêng; phạm vi của chữ còn tùy font từng máy
            if (s.Pts.Count == 0 && s.Center == null && s.Type != "TEXT") { P(s.Min); P(s.Max); }
            return DrawingSnapshot.Sig(p);
        }

        /// <summary>Gom các chỗ đổi gần nhau thành ít vùng để xem / khoanh mây.</summary>
        public static List<double[]> Regions(IEnumerable<double[]> boxes, double near)
        {
            var res = new List<double[]>();
            foreach (var box in boxes)
            {
                var c = (double[])box.Clone();
                for (int i = 0; i < res.Count; i++)
                {
                    var r = res[i];
                    if (r[0] > c[2] + near || r[2] < c[0] - near || r[1] > c[3] + near || r[3] < c[1] - near) continue;
                    c = new[] { Math.Min(r[0], c[0]), Math.Min(r[1], c[1]), Math.Max(r[2], c[2]), Math.Max(r[3], c[3]) };
                    res.RemoveAt(i);
                    i = -1;   // vùng vừa lớn lên có thể chạm vùng đã xét
                }
                res.Add(c);
            }
            return res;
        }
    }
}
