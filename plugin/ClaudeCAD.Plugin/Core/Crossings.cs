using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Một đoạn thẳng trên mặt bằng (cung, spline đã chia nhỏ).</summary>
    public sealed class PlanSeg
    {
        public double X1, Y1, X2, Y2;
        public string Handle, Layer;
    }

    public sealed class PlanText
    {
        public double X, Y;
        public string Text, Layer;
    }

    public sealed class Crossing
    {
        public double X, Y;
        public PlanSeg A, B;
        /// <summary>Hai nét nằm chồng lên nhau chứ không cắt ngang.</summary>
        public bool Overlap;
        /// <summary>Số chỗ cắt gộp vào đây (ống vẽ hai nét cắt nhau ra 4 giao điểm).</summary>
        public int Merged = 1;
        public List<(PlanText text, double distance)> Levels = new List<(PlanText, double)>();
    }

    /// <summary>Tìm chỗ nét của hai nhóm layer cắt nhau trên mặt bằng (docs/ke-hoach-ve-shop.md, việc 7). Không phải dò va chạm 3D.</summary>
    public static class Crossings
    {
        /// <summary>Chia hình thành các đoạn thẳng. Cung: sai lệch tối đa khoảng 0,1% bán kính.</summary>
        public static List<PlanSeg> Segments(VShape s, string handle = null, string layer = null)
        {
            var r = new List<PlanSeg>();
            void Add(double[] a, double[] b) => r.Add(new PlanSeg { X1 = a[0], Y1 = a[1], X2 = b[0], Y2 = b[1], Handle = handle ?? s.Handle, Layer = layer ?? s.Layer });
            void Arc(double[] c, double rad, double from, double sweep)
            {
                int n = Math.Max(2, (int)Math.Ceiling(Math.Abs(sweep) / (Math.PI / 36)));
                double[] At(int i) => new[] { c[0] + rad * Math.Cos(from + sweep * i / n), c[1] + rad * Math.Sin(from + sweep * i / n) };
                for (int i = 0; i < n; i++) Add(At(i), At(i + 1));
            }
            switch (s.Type)
            {
                case "LINE": if (s.Pts.Count > 1) Add(s.Pts[0], s.Pts[1]); break;
                case "ARC": case "CIRCLE":
                    if (s.Center == null) break;
                    double sw = s.EndAngle - s.StartAngle;
                    while (sw <= 1e-12) sw += 2 * Math.PI;
                    if (s.Type == "CIRCLE") Arc(s.Center, s.Radius, 0, 2 * Math.PI); else Arc(s.Center, s.Radius, s.StartAngle, sw);
                    break;
                case "POLY":
                    for (int i = 0; i + 1 < s.Pts.Count || (s.Closed && i < s.Pts.Count && s.Pts.Count > 1); i++)
                    {
                        double[] a = s.Pts[i], b = s.Pts[(i + 1) % s.Pts.Count];
                        double k = s.Bulges != null && i < s.Bulges.Count ? s.Bulges[i] : 0;
                        double chord = Math.Sqrt((b[0] - a[0]) * (b[0] - a[0]) + (b[1] - a[1]) * (b[1] - a[1]));
                        if (Math.Abs(k) < 1e-9 || chord < 1e-12) { Add(a, b); continue; }
                        double h = (1 - k * k) / (4 * k);   // tâm cách trung điểm dây h × dây, về bên trái hướng đi
                        var c = new[] { (a[0] + b[0]) / 2 - (b[1] - a[1]) * h, (a[1] + b[1]) / 2 + (b[0] - a[0]) * h };
                        Arc(c, Math.Sqrt((a[0] - c[0]) * (a[0] - c[0]) + (a[1] - c[1]) * (a[1] - c[1])), Math.Atan2(a[1] - c[1], a[0] - c[0]), 4 * Math.Atan(k));
                    }
                    break;
            }
            return r;
        }

        /// <summary>Giao của hai đoạn (kể cả chạm đầu); chồng nhau thì điểm giữa phần chồng. null = không gặp nhau.</summary>
        public static double[] Meet(PlanSeg a, PlanSeg b, out bool overlap)
        {
            overlap = false;
            double dx = a.X2 - a.X1, dy = a.Y2 - a.Y1, ex = b.X2 - b.X1, ey = b.Y2 - b.Y1;
            double la = Math.Sqrt(dx * dx + dy * dy), lb = Math.Sqrt(ex * ex + ey * ey);
            if (la < 1e-9 || lb < 1e-9) return null;
            double cross = dx * ey - dy * ex, wx = b.X1 - a.X1, wy = b.Y1 - a.Y1;
            if (Math.Abs(cross) > 1e-9 * la * lb)
            {
                double t = (wx * ey - wy * ex) / cross, u = (wx * dy - wy * dx) / cross;
                const double e = 1e-9;
                return t >= -e && t <= 1 + e && u >= -e && u <= 1 + e ? new[] { a.X1 + dx * t, a.Y1 + dy * t } : null;
            }
            double tol = 1e-6 * Math.Max(la, lb);
            if (Math.Abs(wx * dy - wy * dx) / la > tol) return null;   // song song, không cùng đường
            double p = (wx * dx + wy * dy) / la, q = ((b.X2 - a.X1) * dx + (b.Y2 - a.Y1) * dy) / la;
            double lo = Math.Max(0, Math.Min(p, q)), hi = Math.Min(la, Math.Max(p, q));
            if (hi - lo <= tol) return null;   // chỉ nối đuôi nhau
            overlap = true;
            double m = (lo + hi) / 2 / la;
            return new[] { a.X1 + dx * m, a.Y1 + dy * m };
        }

        /// <param name="merge">gộp các chỗ cắt cách nhau dưới chừng này (đơn vị bản vẽ); 0 = chỉ gộp trong cùng một cặp đối tượng khi trùng điểm.</param>
        /// <param name="max">dừng sau chừng này chỗ cắt thô; full = false khi bị dừng.</param>
        public static List<Crossing> Find(IList<PlanSeg> a, IList<PlanSeg> b, double merge, int max, out bool full)
        {
            full = true;
            var res = new List<Crossing>();
            if (a.Count == 0 || b.Count == 0) return res;
            double x0 = b.Min(s => Math.Min(s.X1, s.X2)), x1 = b.Max(s => Math.Max(s.X1, s.X2)), y0 = b.Min(s => Math.Min(s.Y1, s.Y2)), y1 = b.Max(s => Math.Max(s.Y1, s.Y2));
            int n = Math.Max(1, Math.Min(400, (int)Math.Sqrt(b.Count)));
            double cw = Math.Max((x1 - x0) / n, 1e-6), ch = Math.Max((y1 - y0) / n, 1e-6);
            int Cell(double v, double from, double size) => Math.Max(0, Math.Min(n - 1, (int)Math.Floor((v - from) / size)));
            IEnumerable<int> Cells(PlanSeg s)
            {
                double ax = s.X1, ay = s.Y1, bx = s.X2, by = s.Y2;
                if (ax > bx) { (ax, bx) = (bx, ax); (ay, by) = (by, ay); }
                if (bx < x0 - cw || ax > x1 + cw || Math.Max(ay, by) < y0 - ch || Math.Min(ay, by) > y1 + ch) yield break;
                int c0 = Cell(ax - cw * 1e-6, x0, cw), c1 = Cell(bx + cw * 1e-6, x0, cw);
                for (int c = c0; c <= c1; c++)
                {
                    double l = c == c0 ? ax : Math.Max(ax, x0 + c * cw), r = c == c1 ? bx : Math.Min(bx, x0 + (c + 1) * cw);
                    double k = bx - ax < 1e-12 ? 0 : (by - ay) / (bx - ax);
                    double yl = bx - ax < 1e-12 ? ay : ay + (l - ax) * k, yr = bx - ax < 1e-12 ? by : ay + (r - ax) * k;
                    int r0 = Cell(Math.Min(yl, yr) - ch * 1e-6, y0, ch), r1 = Cell(Math.Max(yl, yr) + ch * 1e-6, y0, ch);
                    for (int q = r0; q <= r1; q++) yield return q * n + c;
                }
            }
            var grid = new Dictionary<int, List<int>>();
            for (int i = 0; i < b.Count; i++)
                foreach (int c in Cells(b[i])) { if (!grid.TryGetValue(c, out var l)) grid[c] = l = new List<int>(); l.Add(i); }
            var seen = new HashSet<int>();
            foreach (var s in a)
            {
                seen.Clear();
                foreach (int c in Cells(s))
                {
                    if (!grid.TryGetValue(c, out var l)) continue;
                    foreach (int i in l)
                    {
                        if (!seen.Add(i) || (s.Handle != null && s.Handle == b[i].Handle)) continue;
                        var m = Meet(s, b[i], out bool over);
                        if (m == null) continue;
                        if (res.Count >= max) { full = false; return Merge(res, merge); }
                        res.Add(new Crossing { X = m[0], Y = m[1], A = s, B = b[i], Overlap = over });
                    }
                }
            }
            return Merge(res, merge);
        }

        private static List<Crossing> Merge(List<Crossing> all, double d)
        {
            var res = new List<Crossing>();
            double near = Math.Max(d, 1e-3);
            var grid = new Dictionary<(long, long), List<Crossing>>();
            foreach (var c in all.OrderBy(c => c.Overlap ? 1 : 0))
            {
                long gx = (long)Math.Floor(c.X / near), gy = (long)Math.Floor(c.Y / near);
                Crossing hit = null;
                for (long i = gx - 1; i <= gx + 1 && hit == null; i++)
                    for (long j = gy - 1; j <= gy + 1 && hit == null; j++)
                        if (grid.TryGetValue((i, j), out var l))
                            hit = l.FirstOrDefault(o => Math.Abs(o.X - c.X) <= near && Math.Abs(o.Y - c.Y) <= near && (d > 0 ? o.A.Layer == c.A.Layer && o.B.Layer == c.B.Layer : o.A.Handle == c.A.Handle && o.B.Handle == c.B.Handle));
                if (hit != null) { hit.Merged++; continue; }
                if (!grid.TryGetValue((gx, gy), out var g)) grid[(gx, gy)] = g = new List<Crossing>();
                g.Add(c);
                res.Add(c);
            }
            return res.OrderByDescending(c => Math.Round(c.Y / Math.Max(near, 1))).ThenBy(c => c.X).ToList();
        }

        // số có dấu + ± − hoặc đứng sau chữ chỉ cao độ; "D200", "1:100", "3200" trơn thì không tính
        private static readonly Regex SignedLevel = new Regex(@"(?:^|[\s(=:])(?:[+±]|%%[pP]|^\s*[-−])\s*\d+(?:[.,]\d+)?(?![\w/:])", RegexOptions.CultureInvariant);
        private static readonly Regex NamedLevel = new Regex(@"(?<![a-z0-9])(?:cao do(?: [a-z]+){0,3}|cos|cot|cote|el|elev|lv|fl|ffl|sfl|bop|bod|bot|btm|top|tod|day ong|dinh ong|tim ong|h)[\s.:=]*[+\-]?\s*\d+(?:[.,]\d+)?(?![\w/:])", RegexOptions.CultureInvariant);

        public static bool IsLevel(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > 60) return false;
            // bỏ dấu tiếng Việt nhưng giữ dấu câu, dấu cộng trừ
            var plain = new string(text.ToLowerInvariant().Replace('đ', 'd').Normalize(System.Text.NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
            return SignedLevel.IsMatch(text) || NamedLevel.IsMatch(plain);
        }

        /// <summary>Cao độ ghi gần mỗi chỗ cắt: tối đa 3 chữ gần nhất trong bán kính. Chỉ đưa chữ, không tự kết luận của hệ nào.</summary>
        public static void AttachLevels(IList<Crossing> items, IList<PlanText> texts, double radius)
        {
            var lv = texts.Where(t => IsLevel(t.Text)).ToList();
            foreach (var c in items)
                c.Levels = lv.Select(t => (t, Math.Sqrt((t.X - c.X) * (t.X - c.X) + (t.Y - c.Y) * (t.Y - c.Y)))).Where(x => x.Item2 <= radius).OrderBy(x => x.Item2).Take(3).ToList();
        }

        public static TableData Table(IList<Crossing> items, string title) => new TableData
        {
            Kind = "crossings", Title = title ?? "DANH SÁCH GIAO CẮT", Headers = new List<string> { "STT", "X", "Y", "Hệ A (layer)", "Hệ B (layer)", "Kiểu", "Cao độ ghi gần đó" },
            Rows = items.Select((c, i) => new List<object> { (double)(i + 1), Math.Round(c.X, 1), Math.Round(c.Y, 1), c.A.Layer, c.B.Layer, c.Overlap ? "chồng nét" : "cắt nhau", string.Join("; ", c.Levels.Select(l => l.text.Text.Trim() + " (" + l.text.Layer + ")")) }).ToList(),
        };
    }

    /// <summary>Một chỗ đo của chuỗi kích thước.</summary>
    public sealed class Station
    {
        /// <summary>Vị trí dọc theo hướng đo.</summary>
        public double At;
        /// <summary>Gốc đường gióng.</summary>
        public double[] Origin;
        public string Handle;
    }

    /// <summary>Phần dim_chain nhớ trong bản vẽ về một chuỗi kích thước.</summary>
    public sealed class DimChainData
    {
        public List<string> Sources = new List<string>(), Dims = new List<string>();
        public bool Horizontal;
        public double? Through;
        public double[] Range;

        public static DimChainData Read(Dictionary<string, object> c)
        {
            List<string> L(string k) => c.TryGetValue(k, out var v) && v is List<object> l ? l.OfType<string>().ToList() : new List<string>();
            return new DimChainData
            {
                Sources = L("sources"), Dims = L("dims"), Horizontal = c.TryGetValue("horizontal", out var h) && h is bool b && b,
                Through = c.TryGetValue("through", out var t) && t is double d ? d : (double?)null, Range = c.TryGetValue("range", out var r) && r is List<object> rl ? rl.OfType<double>().ToArray() : null,
            };
        }

        /// <summary>So chuỗi đang vẽ với hình. lines = hai gốc đường gióng của từng kích thước (x1, y1, x2, y2), null = đã bị xóa. null = còn khớp.</summary>
        public string Compare(IList<VShape> shapes, IList<double[]> lines, double[] at)
        {
            var st = DimStations.Find(shapes, Horizontal, Through, Horizontal ? at[1] : at[0], Range);
            if (st.Count != Dims.Count + 1) return $"có {Dims.Count} kích thước nhưng hình nay có {st.Count} chỗ đo";
            double tol = Math.Max(1e-6, (st[st.Count - 1].At - st[0].At) * 1e-7);
            int o = Horizontal ? 0 : 1, off = 0;
            for (int i = 0; i < lines.Count; i++) if (lines[i] != null && (Math.Abs(lines[i][o] - st[i].At) > tol || Math.Abs(lines[i][o + 2] - st[i + 1].At) > tol)) off++;
            return off > 0 ? $"có {off} kích thước lệch với hình đang vẽ" : null;
        }
    }

    /// <summary>Các điểm đo của chuỗi kích thước theo trục, tường (docs/ke-hoach-ve-shop.md, việc 6).</summary>
    public static class DimStations
    {
        /// <param name="horizontal">đo theo phương ngang (X) hay đứng (Y).</param>
        /// <param name="through">vị trí đường cắt qua các đối tượng (Y nếu đo ngang); null = chỉ lấy nét vuông góc với hướng đo (trục, mép tường thẳng).</param>
        /// <param name="line">vị trí đường kích thước, để lấy đầu gần làm gốc đường gióng.</param>
        public static List<Station> Find(IList<VShape> shapes, bool horizontal, double? through, double line, double[] range = null)
        {
            var all = new List<Station>();
            double A(double x, double y) => horizontal ? x : y;    // dọc hướng đo
            double C(double x, double y) => horizontal ? y : x;    // vuông góc
            double[] Pt(double a, double c) => horizontal ? new[] { a, c } : new[] { c, a };
            foreach (var s in shapes)
                foreach (var g in Crossings.Segments(s))
                {
                    double a1 = A(g.X1, g.Y1), c1 = C(g.X1, g.Y1), a2 = A(g.X2, g.Y2), c2 = C(g.X2, g.Y2);
                    if (through.HasValue)
                    {
                        if (Math.Abs(c2 - c1) < 1e-9 || through < Math.Min(c1, c2) - 1e-9 || through > Math.Max(c1, c2) + 1e-9) continue;
                        double at = a1 + (a2 - a1) * (through.Value - c1) / (c2 - c1);
                        all.Add(new Station { At = at, Origin = Pt(at, through.Value), Handle = s.Handle });
                    }
                    else if (Math.Abs(a2 - a1) <= 1e-4 * Math.Abs(c2 - c1) && Math.Abs(c2 - c1) > 1e-9)
                        all.Add(new Station { At = (a1 + a2) / 2, Origin = Math.Abs(c1 - line) < Math.Abs(c2 - line) ? Pt(a1, c1) : Pt(a2, c2), Handle = s.Handle });
                }
            if (range != null) all.RemoveAll(s => s.At < Math.Min(range[0], range[1]) || s.At > Math.Max(range[0], range[1]));
            if (all.Count == 0) return all;
            double tol = Math.Max(1e-6, (all.Max(s => s.At) - all.Min(s => s.At)) * 1e-5);
            var res = new List<Station>();
            foreach (var s in all.OrderBy(s => s.At))
            {
                if (res.Count > 0 && s.At - res[res.Count - 1].At <= tol)
                {
                    // trùng chỗ: giữ gốc gần đường kích thước hơn
                    var last = res[res.Count - 1];
                    if (Math.Abs(C(s.Origin[0], s.Origin[1]) - line) < Math.Abs(C(last.Origin[0], last.Origin[1]) - line)) res[res.Count - 1] = s;
                    continue;
                }
                res.Add(s);
            }
            return res;
        }
    }
}
