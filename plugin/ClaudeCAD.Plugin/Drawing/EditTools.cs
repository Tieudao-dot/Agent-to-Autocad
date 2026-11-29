using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>
    /// 2D editing tools of round 1 (docs/ke-hoach-nang-cap-tool-2d.md): edit_geometry (stretch, break, lengthen,
    /// align), match_properties, set_draw_order, overkill_entities.
    /// </summary>
    public static partial class DrawingService
    {
        private static void RegisterEdit(ToolDispatcher d)
        {
            d.Register("edit_geometry", true, EditGeometry);
            d.Register("match_properties", true, MatchProperties);
            d.Register("set_draw_order", true, SetDrawOrder);
            d.Register("overkill_entities", true, OverkillEntities);
        }

        private static double[] D2(Point3d p) => new[] { p.X, p.Y };

        private static object EditGeometry(ToolContext ctx, Params p)
        {
            var kind = p.Str("kind").Trim().ToLowerInvariant();
            switch (kind)
            {
                case "stretch": return Stretch(ctx, p);
                case "break": return Break(ctx, p);
                case "lengthen": return Lengthen(ctx, p);
                case "align": return Align(ctx, p);
                default: throw ToolException.Invalid("edit_geometry: 'kind' must be stretch, break, lengthen or align.");
            }
        }

        private static Vector3d Displacement(Params p, string tool)
        {
            if (p.Has("displacement")) return Acad.V3(p.Point("displacement"));
            throw ToolException.Invalid($"{tool}: give \"displacement\": [dx, dy].");
        }

        // ------------------------------------------------------------------ stretch

        /// <summary>Like STRETCH with a crossing window: what is fully inside moves, ends / vertices inside move.</summary>
        private static object Stretch(ToolContext ctx, Params p)
        {
            var win = p.Obj("window");
            var a = win.Point("p1");
            var b = win.Point("p2");
            var min = new[] { Math.Min(a[0], b[0]), Math.Min(a[1], b[1]) };
            var max = new[] { Math.Max(a[0], b[0]), Math.Max(a[1], b[1]) };
            var v = Displacement(p, "edit_geometry stretch");
            var m = Matrix3d.Displacement(v);

            IEnumerable<Entity> targets;
            if (p.Has("handles")) targets = OpenForWrite(ctx, p.Handles("handles", MaxModifyHandles));
            else
            {
                var f = new EntityFilter { WinMin = min, WinMax = max, Crossing = true };
                targets = f.Apply(ctx).ToList().Select(e => { Acad.EnsureLayerUnlocked(ctx, e, e.Handle.ToString()); e.UpgradeOpen(); return e; }).ToList();
            }

            var moved = new List<object>();
            var stretched = new List<object>();
            var skipped = new List<object>();
            foreach (var e in targets)
            {
                string h = e.Handle.ToString();
                var ext = EntityInfo.Extents(e);
                if (ext.HasValue && EditRules.InWindow(D2(ext.Value.MinPoint), min, max) && EditRules.InWindow(D2(ext.Value.MaxPoint), min, max))
                {
                    e.TransformBy(m);
                    moved.Add(h);
                    continue;
                }
                bool done = false;
                switch (e)
                {
                    case Line l:
                        if (EditRules.InWindow(D2(l.StartPoint), min, max)) { l.StartPoint += v; done = true; }
                        if (EditRules.InWindow(D2(l.EndPoint), min, max)) { l.EndPoint += v; done = true; }
                        break;
                    case Polyline pl:
                        for (int i = 0; i < pl.NumberOfVertices; i++)
                        {
                            var q = pl.GetPoint2dAt(i);
                            if (!EditRules.InWindow(new[] { q.X, q.Y }, min, max)) continue;
                            pl.SetPointAt(i, new Point2d(q.X + v.X, q.Y + v.Y));
                            done = true;
                        }
                        break;
                    case AlignedDimension ad:
                        if (EditRules.InWindow(D2(ad.XLine1Point), min, max)) { ad.XLine1Point += v; done = true; }
                        if (EditRules.InWindow(D2(ad.XLine2Point), min, max)) { ad.XLine2Point += v; done = true; }
                        if (EditRules.InWindow(D2(ad.DimLinePoint), min, max)) { ad.DimLinePoint += v; done = true; }
                        break;
                    case RotatedDimension rd:
                        if (EditRules.InWindow(D2(rd.XLine1Point), min, max)) { rd.XLine1Point += v; done = true; }
                        if (EditRules.InWindow(D2(rd.XLine2Point), min, max)) { rd.XLine2Point += v; done = true; }
                        if (EditRules.InWindow(D2(rd.DimLinePoint), min, max)) { rd.DimLinePoint += v; done = true; }
                        break;
                }
                (done ? stretched : skipped).Add(h);
            }
            var r = new Dictionary<string, object>
            {
                ["handles"] = moved.Concat(stretched).ToList(),
                ["moved"] = moved.Count,
                ["stretched"] = stretched.Count,
            };
            if (skipped.Count > 0)
            {
                r["skipped"] = skipped;
                r["note"] = "Skipped objects cross the window but cannot be stretched (arcs, circles, texts, blocks partly inside): move them or edit them separately.";
            }
            return r;
        }

        // ------------------------------------------------------------------ break

        /// <summary>BREAK: at one point (open curves) or removing the part between two points (counter-clockwise on closed curves).</summary>
        private static object Break(ToolContext ctx, Params p)
        {
            var h = p.Handle("handle");
            if (!(Acad.GetEntity(ctx, h, true) is Curve c)) throw ToolException.Invalid($"edit_geometry break: {h} is not a line, arc, circle, polyline, ellipse or spline.");
            double Param(double[] q) => c.GetParameterAtPoint(c.GetClosestPointTo(Acad.P3(q), false));
            double pa = Param(p.Point("point"));
            bool two = p.Has("point2");
            var pieces = new DBObjectCollection();
            int dropIndex = -1;
            if (!two)
            {
                if (c.Closed || c is Circle) throw ToolException.Invalid("edit_geometry break: a closed curve needs \"point2\" (the part from point to point2, counter-clockwise, is removed).");
                pieces = c.GetSplitCurves(new DoubleCollection(new[] { pa }));
                if (pieces.Count < 2) throw ToolException.Invalid("edit_geometry break: the point is at an end of the curve; nothing to break.");
            }
            else
            {
                double pb = Param(p.Point("point2"));
                if (Math.Abs(pa - pb) < 1e-9) throw ToolException.Invalid("edit_geometry break: point and point2 are the same place on the curve.");
                if (!(c.Closed || c is Circle) && pb < pa) { var t = pa; pa = pb; pb = t; }
                pieces = c.GetSplitCurves(new DoubleCollection(pb > pa ? new[] { pa, pb } : new[] { pb, pa }));
                // the removed piece is the one around the middle of point → point2 (forward along the curve)
                double mid = pb > pa ? (pa + pb) / 2 : WrapMid(c, pa, pb);
                var midPt = c.GetPointAtParameter(mid);
                double best = double.MaxValue;
                for (int i = 0; i < pieces.Count; i++)
                {
                    var pc = (Curve)pieces[i];
                    double dd = pc.GetClosestPointTo(midPt, false).DistanceTo(midPt);
                    if (dd < best) { best = dd; dropIndex = i; }
                }
            }
            var space = (BlockTableRecord)ctx.Tr.GetObject(c.OwnerId, OpenMode.ForWrite);
            var created = new List<object>();
            for (int i = 0; i < pieces.Count; i++)
            {
                var pc = (Entity)pieces[i];
                if (i == dropIndex) { pc.Dispose(); continue; }
                space.AppendEntity(pc);
                ctx.Tr.AddNewlyCreatedDBObject(pc, true);
                created.Add(pc.Handle.ToString());
            }
            c.Erase();
            return new Dictionary<string, object> { ["handles"] = created, ["erased"] = new List<object> { h }, ["note"] = $"{h} was replaced by {created.Count} piece(s)." };
        }

        /// <summary>Middle parameter going forward from a to b on a closed curve whose parameter wraps.</summary>
        private static double WrapMid(Curve c, double a, double b)
        {
            double start = c.StartParam, end = c.EndParam, period = end - start;
            double mid = a + ((b + period) - a) / 2;
            return mid > end ? mid - period : mid;
        }

        // ------------------------------------------------------------------ lengthen

        private static object Lengthen(ToolContext ctx, Params p)
        {
            var h = p.Handle("handle");
            var e = Acad.GetEntity(ctx, h, true);
            string mode = p.Str("mode", "delta");
            double value = p.Num("value");
            var near = p.PointOpt("point"); // a point near the end to change
            bool AtEnd(Point3d s, Point3d en) => near == null || Acad.P3(near).DistanceTo(en) <= Acad.P3(near).DistanceTo(s);
            double newLen;
            switch (e)
            {
                case Line l:
                    {
                        newLen = EditRules.NewLength(l.Length, mode, value);
                        if (AtEnd(l.StartPoint, l.EndPoint)) l.EndPoint = Acad.P3(EditRules.EndAtLength(D2(l.StartPoint), D2(l.EndPoint), newLen));
                        else l.StartPoint = Acad.P3(EditRules.EndAtLength(D2(l.EndPoint), D2(l.StartPoint), newLen));
                        break;
                    }
                case Arc a:
                    {
                        double sweep = Geometry.NormalizeRad(a.EndAngle - a.StartAngle);
                        newLen = EditRules.NewLength(a.Radius * sweep, mode, value);
                        double ns = newLen / a.Radius;
                        if (ns >= 2 * Math.PI) throw ToolException.Invalid("edit_geometry lengthen: the arc would close on itself; draw a circle instead.");
                        if (AtEnd(a.StartPoint, a.EndPoint)) a.EndAngle = a.StartAngle + ns;
                        else a.StartAngle = a.EndAngle - ns;
                        break;
                    }
                case Polyline pl when !pl.Closed && pl.NumberOfVertices >= 2:
                    {
                        newLen = EditRules.NewLength(pl.Length, mode, value);
                        double delta = newLen - pl.Length;
                        bool end = AtEnd(pl.GetPoint3dAt(0), pl.GetPoint3dAt(pl.NumberOfVertices - 1));
                        int iMove = end ? pl.NumberOfVertices - 1 : 0, iFix = end ? iMove - 1 : 1;
                        int seg = end ? iFix : 0;
                        if (Math.Abs(pl.GetBulgeAt(seg)) > 1e-9) throw ToolException.Invalid("edit_geometry lengthen: the end segment of this polyline is an arc; only a straight end segment can be lengthened.");
                        var fix = pl.GetPoint2dAt(iFix);
                        var mov = pl.GetPoint2dAt(iMove);
                        double segLen = fix.GetDistanceTo(mov) + delta;
                        if (segLen <= 1e-6) throw ToolException.Invalid("edit_geometry lengthen: shortening by this much would remove the whole end segment.");
                        var q = EditRules.EndAtLength(new[] { fix.X, fix.Y }, new[] { mov.X, mov.Y }, segLen);
                        pl.SetPointAt(iMove, new Point2d(q[0], q[1]));
                        break;
                    }
                default:
                    throw ToolException.Invalid($"edit_geometry lengthen: {h} must be a line, an arc or an open polyline.");
            }
            return new Dictionary<string, object> { ["handles"] = new List<object> { h }, ["length"] = Acad.R(newLen) };
        }

        // ------------------------------------------------------------------ align

        private static object Align(ToolContext ctx, Params p)
        {
            var src = p.Points("source_points", 1, 2);
            var dst = p.Points("target_points", 1, 2);
            if (src.Count != dst.Count) throw ToolException.Invalid("edit_geometry align: give as many target_points as source_points (1 or 2).");
            var t = EditRules.Align(src[0], dst[0], src.Count > 1 ? src[1] : null, dst.Count > 1 ? dst[1] : null, p.Bool("scale", false));
            var s1 = Acad.P3(src[0]);
            var m = Matrix3d.Displacement(Acad.P3(dst[0]) - s1) * Matrix3d.Rotation(t.Angle, Vector3d.ZAxis, s1) * Matrix3d.Scaling(t.Scale, s1);
            var hs = p.Handles("handles", MaxModifyHandles);
            foreach (var e in OpenForWrite(ctx, hs)) e.TransformBy(m);
            return new Dictionary<string, object>
            {
                ["handles"] = hs.Cast<object>().ToList(),
                ["rotation"] = Acad.R(Geometry.RadToDeg(t.Angle)),
                ["scale"] = Acad.R(t.Scale),
            };
        }

        // ------------------------------------------------------------------ match properties

        private static readonly string[] MatchKinds = { "layer", "color", "linetype", "lineweight", "linetype_scale", "text", "dimension", "hatch" };

        private static object MatchProperties(ToolContext ctx, Params p)
        {
            var src = Acad.GetEntity(ctx, p.Handle("source"), false);
            var kinds = p.StringsOpt("properties")?.Select(x => x.Trim().ToLowerInvariant()).ToList() ?? MatchKinds.ToList();
            var bad = kinds.Where(k => !MatchKinds.Contains(k)).ToList();
            if (bad.Count > 0) throw ToolException.Invalid($"match_properties: unknown properties {string.Join(", ", bad)}; use {string.Join(", ", MatchKinds)}.");
            var hs = p.Handles("handles", MaxModifyHandles);
            int n = 0;
            foreach (var e in OpenForWrite(ctx, hs))
            {
                if (kinds.Contains("layer")) { Acad.CheckStandardLayer(ctx, src.Layer, "match_properties"); e.LayerId = src.LayerId; }
                if (kinds.Contains("color")) e.Color = src.Color;
                if (kinds.Contains("linetype")) e.LinetypeId = src.LinetypeId;
                if (kinds.Contains("lineweight")) e.LineWeight = src.LineWeight;
                if (kinds.Contains("linetype_scale")) e.LinetypeScale = src.LinetypeScale;
                if (kinds.Contains("text"))
                {
                    if (src is DBText st && e is DBText dt) { dt.TextStyleId = st.TextStyleId; dt.Height = st.Height; dt.WidthFactor = st.WidthFactor; }
                    else if (src is MText sm && e is MText dm) { dm.TextStyleId = sm.TextStyleId; dm.TextHeight = sm.TextHeight; }
                    else if (src is DBText st2 && e is MText dm2) { dm2.TextStyleId = st2.TextStyleId; dm2.TextHeight = st2.Height; }
                    else if (src is MText sm2 && e is DBText dt2) { dt2.TextStyleId = sm2.TextStyleId; dt2.Height = sm2.TextHeight; }
                }
                if (kinds.Contains("dimension") && src is Dimension sd && e is Dimension dd) dd.DimensionStyle = sd.DimensionStyle;
                if (kinds.Contains("hatch") && src is Hatch sh && e is Hatch dh)
                {
                    dh.SetHatchPattern(sh.PatternType, sh.PatternName);
                    if (sh.PatternType != HatchPatternType.PreDefined || sh.PatternName != "SOLID") { dh.PatternScale = sh.PatternScale; dh.PatternAngle = sh.PatternAngle; }
                    dh.EvaluateHatch(true);
                }
                n++;
            }
            return new Dictionary<string, object> { ["handles"] = hs.Cast<object>().ToList(), ["count"] = n };
        }

        // ------------------------------------------------------------------ draw order

        private static object SetDrawOrder(ToolContext ctx, Params p)
        {
            var hs = p.Handles("handles", MaxModifyHandles);
            var kind = p.Str("kind").Trim().ToLowerInvariant();
            var ids = new ObjectIdCollection();
            ObjectId owner = ObjectId.Null;
            foreach (var h in hs)
            {
                var e = Acad.GetEntity(ctx, h, false);
                if (owner.IsNull) owner = e.OwnerId;
                else if (e.OwnerId != owner) throw ToolException.Invalid("set_draw_order: all objects must be in the same space (model or one layout).");
                ids.Add(e.ObjectId);
            }
            var btr = (BlockTableRecord)ctx.Tr.GetObject(owner, OpenMode.ForRead);
            var dot = (DrawOrderTable)ctx.Tr.GetObject(btr.DrawOrderTableId, OpenMode.ForWrite);
            switch (kind)
            {
                case "front": dot.MoveToTop(ids); break;
                case "back": dot.MoveToBottom(ids); break;
                case "above":
                case "below":
                    {
                        var target = Acad.GetEntity(ctx, p.Handle("target"), false);
                        if (target.OwnerId != owner) throw ToolException.Invalid("set_draw_order: target must be in the same space.");
                        if (kind == "above") dot.MoveAbove(ids, target.ObjectId); else dot.MoveBelow(ids, target.ObjectId);
                        break;
                    }
                default: throw ToolException.Invalid("set_draw_order: 'kind' must be front, back, above or below.");
            }
            ctx.NeedsRegen = true;
            return new Dictionary<string, object> { ["handles"] = hs.Cast<object>().ToList(), ["kind"] = kind };
        }

        // ------------------------------------------------------------------ overkill

        private static object OverkillEntities(ToolContext ctx, Params p)
        {
            List<Entity> ents;
            if (p.Has("handles")) ents = p.Handles("handles", MaxModifyHandles).Select(h => Acad.GetEntity(ctx, h, false)).ToList();
            else
            {
                var f = EntityFilter.From(p);
                if (f.Types == null && f.Layers == null && f.WinMin == null && f.Color == null && f.Blocks == null)
                    throw ToolException.Invalid("overkill_entities: give \"handles\" or a filter (layers, window, types...); it never runs on the whole drawing by itself.");
                ents = f.Apply(ctx).Take(MaxModifyHandles + 1).ToList();
                if (ents.Count > MaxModifyHandles) throw new ToolException(ErrorCodes.TooManyEntities, $"overkill_entities: more than {MaxModifyHandles} objects match; narrow the filter.");
            }
            var shapes = ents.Select(ToShape).ToList();
            var plan = EditRules.Overkill(shapes, p.Num("tolerance", VerifyRules.DefaultTol));
            var byHandle = ents.ToDictionary(e => e.Handle.ToString(), StringComparer.OrdinalIgnoreCase);
            void Erase(string h)
            {
                var e = byHandle[h];
                Acad.EnsureLayerUnlocked(ctx, e, h);
                e.UpgradeOpen();
                e.Erase();
            }
            foreach (var h in plan.Erase) Erase(h);
            foreach (var mg in plan.Merges)
            {
                var keep = (Line)byHandle[mg.Keep];
                Acad.EnsureLayerUnlocked(ctx, keep, mg.Keep);
                keep.UpgradeOpen();
                keep.StartPoint = new Point3d(mg.Start[0], mg.Start[1], keep.StartPoint.Z);
                keep.EndPoint = new Point3d(mg.End[0], mg.End[1], keep.EndPoint.Z);
                foreach (var h in mg.Erase) Erase(h);
            }
            return new Dictionary<string, object>
            {
                ["checked"] = ents.Count,
                ["erased"] = plan.Count,
                ["merged_runs"] = plan.Merges.Count,
                ["kept"] = plan.Merges.Select(m => (object)m.Keep).ToList(),
            };
        }
    }
}
