using System;
using System.Collections.Generic;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>2D similarity transform of align: p' = dst1 + R(angle) · scale · (p − src1).</summary>
    public sealed class AlignTransform
    {
        public double[] Src1, Dst1;
        public double Angle;   // radians, CCW
        public double Scale = 1;

        public double[] Apply(double[] p)
        {
            double x = (p[0] - Src1[0]) * Scale, y = (p[1] - Src1[1]) * Scale;
            double c = Math.Cos(Angle), s = Math.Sin(Angle);
            return new[] { Dst1[0] + x * c - y * s, Dst1[1] + x * s + y * c };
        }
    }

    /// <summary>One merged run of collinear, overlapping lines (overkill): the kept line gets the union.</summary>
    public sealed class OverkillMerge
    {
        public string Keep;
        public double[] Start, End;
        public List<string> Erase = new List<string>();
    }

    public sealed class OverkillPlan
    {
        /// <summary>Exact duplicates and zero-length objects.</summary>
        public List<string> Erase = new List<string>();
        public List<OverkillMerge> Merges = new List<OverkillMerge>();
        public int Count => Erase.Count + Merges.Sum(m => m.Erase.Count);
    }

    /// <summary>
    /// AutoCAD-independent geometry of edit_geometry (align, lengthen, stretch) and overkill_entities
    /// (docs/ke-hoach-nang-cap-tool-2d.md, round 1). Points are [x, y].
    /// </summary>
    public static class EditRules
    {
        private static double Dist(double[] a, double[] b) => Math.Sqrt((b[0] - a[0]) * (b[0] - a[0]) + (b[1] - a[1]) * (b[1] - a[1]));

        // ------------------------------------------------------------------ align

        /// <summary>One pair: move only. Two pairs: move + rotate, and scale when asked (like ALIGN).</summary>
        public static AlignTransform Align(double[] src1, double[] dst1, double[] src2, double[] dst2, bool scale)
        {
            var t = new AlignTransform { Src1 = src1, Dst1 = dst1 };
            if (src2 == null || dst2 == null) return t;
            double ls = Dist(src1, src2), ld = Dist(dst1, dst2);
            if (ls < 1e-9 || ld < 1e-9) throw ToolException.Invalid("edit_geometry align: the two source (or the two destination) points must differ.");
            t.Angle = Math.Atan2(dst2[1] - dst1[1], dst2[0] - dst1[0]) - Math.Atan2(src2[1] - src1[1], src2[0] - src1[0]);
            if (scale) t.Scale = ld / ls;
            return t;
        }

        // ------------------------------------------------------------------ lengthen

        /// <summary>New length for mode delta (+/− mm), total (mm) or percent (of the current length).</summary>
        public static double NewLength(double current, string mode, double value)
        {
            double r;
            switch ((mode ?? "delta").ToLowerInvariant())
            {
                case "delta": r = current + value; break;
                case "total": r = value; break;
                case "percent": r = current * value / 100.0; break;
                default: throw ToolException.Invalid("edit_geometry lengthen: 'mode' must be delta, total or percent.");
            }
            if (!(r > 1e-6)) throw ToolException.Invalid($"edit_geometry lengthen: the new length would be {r:0.###} mm; it must stay above 0.");
            return r;
        }

        /// <summary>The moving end of a straight piece fixed..moving, placed so that the piece has the new length.</summary>
        public static double[] EndAtLength(double[] fixedEnd, double[] moving, double length)
        {
            double l = Dist(fixedEnd, moving);
            if (l < 1e-12) throw ToolException.Invalid("edit_geometry lengthen: the segment has no length, so no direction.");
            return new[] { fixedEnd[0] + (moving[0] - fixedEnd[0]) * length / l, fixedEnd[1] + (moving[1] - fixedEnd[1]) * length / l };
        }

        // ------------------------------------------------------------------ stretch

        public static bool InWindow(double[] p, double[] min, double[] max) =>
            p[0] >= min[0] - 1e-9 && p[0] <= max[0] + 1e-9 && p[1] >= min[1] - 1e-9 && p[1] <= max[1] + 1e-9;

        /// <summary>Indices of the points inside the crossing window (they move by the displacement).</summary>
        public static List<int> InsideIndices(IList<double[]> pts, double[] min, double[] max)
        {
            var r = new List<int>();
            for (int i = 0; i < pts.Count; i++) if (InWindow(pts[i], min, max)) r.Add(i);
            return r;
        }

        // ------------------------------------------------------------------ overkill

        /// <summary>
        /// Duplicates (same type, layer, geometry), zero-length objects, and runs of collinear LINEs on one layer that
        /// overlap by more than tol (merged into the first line of the run). End-to-end lines are left apart, like
        /// OVERKILL's default.
        /// </summary>
        public static OverkillPlan Overkill(IList<VShape> shapes, double tol = VerifyRules.DefaultTol)
        {
            var plan = new OverkillPlan();
            var gone = new HashSet<VShape>();
            foreach (var s in shapes)
            {
                double len = s.Type == "LINE" && s.Pts.Count >= 2 ? Dist(s.Pts[0], s.Pts[1]) : double.NaN;
                if (!double.IsNaN(len) && len <= tol) { plan.Erase.Add(s.Handle); gone.Add(s); }
            }
            for (int i = 0; i < shapes.Count; i++)
            {
                if (gone.Contains(shapes[i])) continue;
                for (int j = i + 1; j < shapes.Count; j++)
                {
                    var a = shapes[i];
                    var b = shapes[j];
                    if (gone.Contains(b) || a.Type != b.Type || !string.Equals(a.Layer, b.Layer, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!VerifyRules.SameGeometry(a, b, tol)) continue;
                    plan.Erase.Add(b.Handle);
                    gone.Add(b);
                }
            }

            var lines = shapes.Where(s => s.Type == "LINE" && !gone.Contains(s) && s.Pts.Count >= 2).ToList();
            var used = new HashSet<VShape>();
            foreach (var a in lines)
            {
                if (used.Contains(a)) continue;
                var dir = Unit(a.Pts[0], a.Pts[1]);
                // every line on the same infinite line and layer
                var run = lines.Where(b => !used.Contains(b) && string.Equals(a.Layer, b.Layer, StringComparison.OrdinalIgnoreCase) && Collinear(a, b, dir, tol)).ToList();
                if (run.Count < 2) continue;
                var origin = a.Pts[0];
                var spans = run.Select(b =>
                {
                    double t0 = Dot(b.Pts[0], origin, dir), t1 = Dot(b.Pts[1], origin, dir);
                    return (shape: b, lo: Math.Min(t0, t1), hi: Math.Max(t0, t1));
                }).OrderBy(x => x.lo).ToList();
                // sweep: merge spans that overlap by more than tol
                var group = new List<(VShape shape, double lo, double hi)> { spans[0] };
                double hiNow = spans[0].hi;
                void Flush()
                {
                    if (group.Count > 1)
                    {
                        var keep = group.OrderBy(g => shapes.IndexOf(g.shape)).First().shape;
                        double lo = group.Min(g => g.lo), hi = group.Max(g => g.hi);
                        plan.Merges.Add(new OverkillMerge
                        {
                            Keep = keep.Handle,
                            Start = new[] { origin[0] + dir[0] * lo, origin[1] + dir[1] * lo },
                            End = new[] { origin[0] + dir[0] * hi, origin[1] + dir[1] * hi },
                            Erase = group.Where(g => !ReferenceEquals(g.shape, keep)).Select(g => g.shape.Handle).ToList(),
                        });
                    }
                    foreach (var g in group) used.Add(g.shape);
                }
                for (int k = 1; k < spans.Count; k++)
                {
                    if (spans[k].lo < hiNow - tol) { group.Add(spans[k]); hiNow = Math.Max(hiNow, spans[k].hi); }
                    else { Flush(); group = new List<(VShape, double, double)> { spans[k] }; hiNow = spans[k].hi; }
                }
                Flush();
            }
            return plan;
        }

        private static double[] Unit(double[] a, double[] b)
        {
            double l = Dist(a, b);
            return new[] { (b[0] - a[0]) / l, (b[1] - a[1]) / l };
        }

        private static double Dot(double[] p, double[] o, double[] d) => (p[0] - o[0]) * d[0] + (p[1] - o[1]) * d[1];

        private static bool Collinear(VShape a, VShape b, double[] dir, double tol)
        {
            // both ends of b lie on a's infinite line
            foreach (var p in b.Pts.Take(2))
            {
                double off = Math.Abs((p[0] - a.Pts[0][0]) * dir[1] - (p[1] - a.Pts[0][1]) * dir[0]);
                if (off > tol) return false;
            }
            return true;
        }
    }
}
