using System;
using System.Collections.Generic;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>One wall run: its path (centre line, or a face with justify left / right), closed or not, thickness.</summary>
    public sealed class WallPath
    {
        public List<double[]> Points = new List<double[]>();
        public bool Closed;
        public double Thickness;
    }

    /// <summary>The outline of one run: one closed polygon (open run) or an outer and an inner ring (closed run).</summary>
    public sealed class WallOutline
    {
        public List<double[]> Outer;
        public List<double[]> Inner;
    }

    /// <summary>One grid axis with its label and the centres of its bubbles.</summary>
    public sealed class GridAxis
    {
        public string Label;
        public bool Vertical;
        public double[] Start, End;
        public List<double[]> Bubbles = new List<double[]>();
    }

    /// <summary>
    /// draw_wall and draw_grid geometry (docs/ke-hoach-nang-cap-tool-2d.md, round 2), AutoCAD-independent.
    /// Walls: each run becomes a mitred outline; runs that meet end to end are chained first so their corner is
    /// mitred too; T / X junctions are left to the region union in the plugin.
    /// </summary>
    public static class WallGridRules
    {
        private static double Dist(double[] a, double[] b) => Math.Sqrt((b[0] - a[0]) * (b[0] - a[0]) + (b[1] - a[1]) * (b[1] - a[1]));

        // ------------------------------------------------------------------ walls

        /// <summary>Joins open runs whose ends meet (only where exactly two ends meet), so their corner is mitred.</summary>
        public static List<WallPath> Chain(IList<WallPath> runs, double tol = 0.01)
        {
            var list = runs.Select(r => new WallPath { Points = r.Points.Select(p => new[] { p[0], p[1] }).ToList(), Closed = r.Closed, Thickness = r.Thickness }).ToList();
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int i = 0; i < list.Count && !changed; i++)
                {
                    var a = list[i];
                    if (a.Closed || a.Points.Count < 2) continue;
                    foreach (bool atEnd in new[] { true, false })
                    {
                        var p = atEnd ? a.Points[a.Points.Count - 1] : a.Points[0];
                        int ends = list.Where(x => !x.Closed && x.Points.Count >= 2).Sum(x => (Dist(x.Points[0], p) <= tol ? 1 : 0) + (Dist(x.Points[x.Points.Count - 1], p) <= tol ? 1 : 0));
                        if (ends != 2) continue; // a T, a free end, or three walls meeting
                        for (int j = 0; j < list.Count; j++)
                        {
                            var b = list[j];
                            if (j == i || b.Closed || b.Points.Count < 2 || Math.Abs(b.Thickness - a.Thickness) > 1e-9) continue;
                            bool bStart = Dist(b.Points[0], p) <= tol, bEnd = Dist(b.Points[b.Points.Count - 1], p) <= tol;
                            if (!bStart && !bEnd) continue;
                            var bp = b.Points.ToList();
                            if (atEnd && bEnd || !atEnd && bStart) bp.Reverse();
                            var merged = atEnd ? a.Points.Concat(bp.Skip(1)).ToList() : bp.Take(bp.Count - 1).Concat(a.Points).ToList();
                            bool closes = Dist(merged[0], merged[merged.Count - 1]) <= tol && merged.Count > 3;
                            if (closes) merged.RemoveAt(merged.Count - 1);
                            list[i] = new WallPath { Points = merged, Closed = closes, Thickness = a.Thickness };
                            list.RemoveAt(j);
                            changed = true;
                            break;
                        }
                        if (changed) break;
                    }
                }
            }
            return list;
        }

        /// <summary>
        /// The outline of one run. justify: "center" (default), "left" (the wall lies left of the path direction) or
        /// "right". Corners are mitred; a very sharp corner is limited to 4 × thickness.
        /// </summary>
        public static WallOutline Outline(WallPath run, string justify = "center")
        {
            var pts = Dedupe(run.Points, run.Closed);
            if (pts.Count < 2 || (run.Closed && pts.Count < 3))
                throw ToolException.Invalid("draw_wall: mỗi tường cần ít nhất 2 điểm khác nhau (tường khép kín cần 3).");
            double t = run.Thickness;
            if (!(t > 0)) throw ToolException.Invalid("draw_wall: chiều dày phải > 0.");
            double left, right; // distances of the two faces from the path, positive to the left
            switch ((justify ?? "center").ToLowerInvariant())
            {
                case "center": left = t / 2; right = -t / 2; break;
                case "left": left = t; right = 0; break;
                case "right": left = 0; right = -t; break;
                default: throw ToolException.Invalid("draw_wall: justify phải là center, left hoặc right.");
            }
            var faceL = Offset(pts, run.Closed, left, t);
            var faceR = Offset(pts, run.Closed, right, t);
            if (!run.Closed)
            {
                var poly = faceL.Concat(Enumerable.Reverse(faceR)).ToList();
                return new WallOutline { Outer = poly };
            }
            // closed: the ring with the larger area is outside
            bool lBigger = Math.Abs(Area(faceL)) >= Math.Abs(Area(faceR));
            return new WallOutline { Outer = lBigger ? faceL : faceR, Inner = lBigger ? faceR : faceL };
        }

        private static List<double[]> Dedupe(List<double[]> pts, bool closed)
        {
            var r = new List<double[]>();
            foreach (var p in pts) if (r.Count == 0 || Dist(r[r.Count - 1], p) > 1e-9) r.Add(new[] { p[0], p[1] });
            if (closed && r.Count > 1 && Dist(r[0], r[r.Count - 1]) <= 1e-9) r.RemoveAt(r.Count - 1);
            return r;
        }

        /// <summary>The path offset by d (positive = left), with mitred joints.</summary>
        private static List<double[]> Offset(List<double[]> pts, bool closed, double d, double t)
        {
            int n = pts.Count;
            var r = new List<double[]>();
            if (Math.Abs(d) < 1e-12) return pts.Select(p => new[] { p[0], p[1] }).ToList();
            double[] Normal(int i) // left normal of segment i → i+1
            {
                var a = pts[i];
                var b = pts[(i + 1) % n];
                double l = Dist(a, b);
                return new[] { -(b[1] - a[1]) / l, (b[0] - a[0]) / l };
            }
            int segs = closed ? n : n - 1;
            for (int i = 0; i < n; i++)
            {
                bool hasPrev = closed || i > 0, hasNext = closed || i < n - 1;
                if (!hasPrev || !hasNext)
                {
                    var nm = Normal(hasNext ? i : i - 1);
                    r.Add(new[] { pts[i][0] + nm[0] * d, pts[i][1] + nm[1] * d });
                    continue;
                }
                var n1 = Normal((i - 1 + segs) % segs);
                var n2 = Normal(i % segs);
                // mitre: the bisector direction scaled so both offset lines meet
                double bx = n1[0] + n2[0], by = n1[1] + n2[1];
                double bl = Math.Sqrt(bx * bx + by * by);
                if (bl < 1e-9) { r.Add(new[] { pts[i][0] + n2[0] * d, pts[i][1] + n2[1] * d }); continue; } // a U-turn
                bx /= bl; by /= bl;
                double cos = bx * n2[0] + by * n2[1];
                double len = d / Math.Max(cos, 1e-9);
                double cap = 4 * t;
                if (Math.Abs(len) > cap) len = Math.Sign(len) * cap;
                r.Add(new[] { pts[i][0] + bx * len, pts[i][1] + by * len });
            }
            return r;
        }

        public static double Area(IList<double[]> poly)
        {
            double a = 0;
            for (int i = 0; i < poly.Count; i++)
            {
                var p = poly[i];
                var q = poly[(i + 1) % poly.Count];
                a += p[0] * q[1] - q[0] * p[1];
            }
            return a / 2;
        }

        /// <summary>
        /// Chains straight segments (an exploded region) into closed loops, merging collinear neighbours; null when the
        /// segments do not close (the caller then keeps them as they are).
        /// </summary>
        public static List<List<double[]>> Loops(IList<(double[] a, double[] b)> segs, double tol = 0.01)
        {
            var left = segs.Where(s => Dist(s.a, s.b) > tol).ToList();
            var loops = new List<List<double[]>>();
            while (left.Count > 0)
            {
                var first = left[0];
                left.RemoveAt(0);
                var loop = new List<double[]> { first.a, first.b };
                while (Dist(loop[0], loop[loop.Count - 1]) > tol)
                {
                    var end = loop[loop.Count - 1];
                    int k = left.FindIndex(s => Dist(s.a, end) <= tol || Dist(s.b, end) <= tol);
                    if (k < 0) return null;
                    var s2 = left[k];
                    left.RemoveAt(k);
                    loop.Add(Dist(s2.a, end) <= tol ? s2.b : s2.a);
                }
                loop.RemoveAt(loop.Count - 1);
                loops.Add(Simplify(loop));
            }
            return loops;
        }

        /// <summary>Drops vertices that lie on the straight line between their neighbours.</summary>
        private static List<double[]> Simplify(List<double[]> loop)
        {
            var r = loop.ToList();
            bool changed = true;
            while (changed && r.Count > 3)
            {
                changed = false;
                for (int i = 0; i < r.Count; i++)
                {
                    var a = r[(i - 1 + r.Count) % r.Count];
                    var p = r[i];
                    var b = r[(i + 1) % r.Count];
                    double cross = (p[0] - a[0]) * (b[1] - a[1]) - (p[1] - a[1]) * (b[0] - a[0]);
                    if (Math.Abs(cross) / Math.Max(Dist(a, b), 1e-9) < 1e-6) { r.RemoveAt(i); changed = true; break; }
                }
            }
            return r;
        }

        // ------------------------------------------------------------------ grid

        /// <summary>1, 2, 3… for vertical axes; A, B, C… (without I and O, then AA, AB…) for horizontal ones.</summary>
        public static List<string> Labels(int count, bool letters, string start = null)
        {
            var r = new List<string>();
            if (!letters)
            {
                int s = int.TryParse(start, out var v) ? v : 1;
                for (int i = 0; i < count; i++) r.Add((s + i).ToString(System.Globalization.CultureInfo.InvariantCulture));
                return r;
            }
            var alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ"; // no I, O (they read as 1, 0)
            int k = 0;
            if (!string.IsNullOrEmpty(start))
            {
                int idx = -1;
                for (int i = 0; i < 2000 && idx < 0; i++) if (Letter(alphabet, i) == start.ToUpperInvariant()) idx = i;
                if (idx < 0) throw ToolException.Invalid($"draw_grid: nhãn bắt đầu '{start}' không phải chữ cái đặt tên trục (không dùng I và O).");
                k = idx;
            }
            for (int i = 0; i < count; i++) r.Add(Letter(alphabet, k + i));
            return r;
        }

        private static string Letter(string alphabet, int i)
        {
            int n = alphabet.Length;
            return i < n ? alphabet[i].ToString() : Letter(alphabet, i / n - 1) + alphabet[i % n];
        }

        /// <summary>
        /// Axes of a rectangular grid. xSpacings: distances between the vertical axes (left to right); ySpacings:
        /// between the horizontal ones (bottom to top). Axes overhang the grid by extend; bubbles (diameter) sit beyond
        /// the overhang at "start" (bottom / left), "end" (top / right) or "both".
        /// </summary>
        public static List<GridAxis> Grid(double[] origin, IList<double> xSpacings, IList<double> ySpacings, double extend, double bubble,
            string bubbles = "start", IList<string> xLabels = null, IList<string> yLabels = null)
        {
            if (xSpacings.Any(s => !(s > 0)) || ySpacings.Any(s => !(s > 0))) throw ToolException.Invalid("draw_grid: bước trục phải > 0.");
            var xs = new List<double> { origin[0] };
            foreach (var s in xSpacings) xs.Add(xs[xs.Count - 1] + s);
            var ys = new List<double> { origin[1] };
            foreach (var s in ySpacings) ys.Add(ys[ys.Count - 1] + s);
            var xl = xLabels != null && xLabels.Count > 0 ? xLabels : Labels(xs.Count, false);
            var yl = yLabels != null && yLabels.Count > 0 ? yLabels : Labels(ys.Count, true);
            if (xl.Count != xs.Count || yl.Count != ys.Count) throw ToolException.Invalid($"draw_grid: cần {xs.Count} x_labels và {ys.Count} y_labels (mỗi trục một nhãn).");
            bool atStart = bubbles != "end", atEnd = bubbles == "end" || bubbles == "both";
            if (bubbles != "start" && bubbles != "end" && bubbles != "both" && bubbles != "none") throw ToolException.Invalid("draw_grid: bubbles phải là start, end, both hoặc none.");
            if (bubbles == "none") { atStart = false; atEnd = false; }
            double r = bubble / 2;
            double y0 = ys[0] - extend, y1 = ys[ys.Count - 1] + extend, x0 = xs[0] - extend, x1 = xs[xs.Count - 1] + extend;
            var axes = new List<GridAxis>();
            for (int i = 0; i < xs.Count; i++)
            {
                var a = new GridAxis { Label = xl[i], Vertical = true, Start = new[] { xs[i], y0 }, End = new[] { xs[i], y1 } };
                if (atStart) a.Bubbles.Add(new[] { xs[i], y0 - r });
                if (atEnd) a.Bubbles.Add(new[] { xs[i], y1 + r });
                axes.Add(a);
            }
            for (int j = 0; j < ys.Count; j++)
            {
                var a = new GridAxis { Label = yl[j], Vertical = false, Start = new[] { x0, ys[j] }, End = new[] { x1, ys[j] } };
                if (atStart) a.Bubbles.Add(new[] { x0 - r, ys[j] });
                if (atEnd) a.Bubbles.Add(new[] { x1 + r, ys[j] });
                axes.Add(a);
            }
            return axes;
        }
    }
}
