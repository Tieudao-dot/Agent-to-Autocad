using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>draw_wall and draw_grid (docs/ke-hoach-nang-cap-tool-2d.md, round 2).</summary>
    public static partial class DrawingService
    {
        private static void RegisterWallGrid(ToolDispatcher d)
        {
            d.Register("draw_wall", true, DrawWall);
            d.Register("draw_grid", true, DrawGrid);
        }

        // ------------------------------------------------------------------ walls

        /// <summary>
        /// Double-line walls: every run is outlined (mitred corners), runs meeting end to end are chained, and all
        /// outlines are united as regions, so T and X junctions come out clean. Result: closed polylines.
        /// </summary>
        private static object DrawWall(ToolContext ctx, Params p)
        {
            double thickness = p.Positive("thickness");
            string justify = p.Str("justify", "center");
            var runs = new List<WallPath>();
            if (p.Has("walls"))
            {
                int i = 0;
                foreach (var w in p.Array("walls"))
                {
                    if (!(w is Dictionary<string, object> wd)) throw ToolException.Invalid($"draw_wall: walls[{i}] phải có dạng {{\"points\": [...]}}.");
                    var wp = new Params("draw_wall", wd) { Snap = p.Snap };
                    runs.Add(new WallPath
                    {
                        Points = wp.Points("points", 2).Select(q => new[] { q[0], q[1] }).ToList(),
                        Closed = wp.Bool("closed", false),
                        Thickness = wp.Positive("thickness", thickness),
                    });
                    i++;
                }
            }
            if (p.Has("path_handles"))
            {
                foreach (var h in p.Handles("path_handles", 500))
                {
                    var e = Acad.GetEntity(ctx, h, false);
                    if (e is Line l) runs.Add(new WallPath { Points = { D2(l.StartPoint), D2(l.EndPoint) }, Thickness = thickness });
                    else if (e is Polyline pl)
                    {
                        var run = new WallPath { Closed = pl.Closed, Thickness = thickness };
                        for (int k = 0; k < pl.NumberOfVertices; k++)
                        {
                            if (Math.Abs(pl.GetBulgeAt(k)) > 1e-9 && (pl.Closed || k < pl.NumberOfVertices - 1))
                                throw ToolException.Invalid($"draw_wall: {h} có đoạn cung; chỉ vẽ được tường thẳng.");
                            var v = pl.GetPoint2dAt(k);
                            run.Points.Add(new[] { v.X, v.Y });
                        }
                        runs.Add(run);
                    }
                    else throw ToolException.Invalid($"draw_wall: tim tường {h} phải là đường thẳng hoặc polyline.");
                }
            }
            if (runs.Count == 0) throw ToolException.Invalid("draw_wall: cần \"walls\": [{\"points\": [...]}] hoặc \"path_handles\".");
            if (runs.Count > 500) throw ToolException.Invalid("draw_wall: tối đa 500 đoạn tường mỗi lần gọi.");

            var outlines = WallGridRules.Chain(runs).Select(r => WallGridRules.Outline(r, justify)).ToList();
            Region total = null;
            var temps = new List<DBObject>();
            try
            {
                foreach (var o in outlines)
                {
                    var reg = RegionOf(o.Outer, temps);
                    if (o.Inner != null) reg.BooleanOperation(BooleanOperationType.BoolSubtract, RegionOf(o.Inner, temps));
                    if (total == null) total = reg;
                    else total.BooleanOperation(BooleanOperationType.BoolUnite, reg);
                }
                var pieces = new DBObjectCollection();
                total.Explode(pieces);
                var segs = new List<(double[] a, double[] b)>();
                var other = new List<Entity>();
                foreach (DBObject o in pieces)
                {
                    if (o is Line ln) { segs.Add((D2(ln.StartPoint), D2(ln.EndPoint))); ln.Dispose(); }
                    else if (o is Entity en) other.Add(en);
                }
                var created = new List<ObjectId>();
                var loops = other.Count == 0 ? WallGridRules.Loops(segs) : null;
                if (loops != null)
                {
                    foreach (var loop in loops) created.Add(Acad.Add(ctx, Acad.MakePolyline(loop.Select(q => new[] { q[0], q[1], 0.0 }).ToList(), true), p));
                }
                else
                {
                    foreach (var s in segs) created.Add(Acad.Add(ctx, new Line(Acad.P3(s.a), Acad.P3(s.b)), p));
                    foreach (var en in other) created.Add(Acad.Add(ctx, en, p));
                }
                var r = Acad.Handles(created);
                r["runs"] = outlines.Count;
                return r;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                throw ToolException.Invalid($"draw_wall: AutoCAD không gộp được các đường bao tường ({ex.ErrorStatus}). Kiểm tra xem có tuyến tường nào gập đè lên chính nó không, hoặc vẽ từng tuyến ở lần gọi riêng.");
            }
            finally
            {
                foreach (var t in temps) if (!t.IsDisposed) t.Dispose();
            }
        }

        private static Region RegionOf(List<double[]> poly, List<DBObject> temps)
        {
            var pl = Acad.MakePolyline(poly.Select(q => new[] { q[0], q[1], 0.0 }).ToList(), true);
            temps.Add(pl);
            var regs = Region.CreateFromCurves(new DBObjectCollection { pl });
            if (regs.Count == 0) throw ToolException.Invalid("draw_wall: đường bao tường không tạo thành vùng kín hợp lệ (kiểm tra lại các điểm).");
            var reg = (Region)regs[0];
            temps.Add(reg);
            for (int i = 1; i < regs.Count; i++) { temps.Add(regs[i]); reg.BooleanOperation(BooleanOperationType.BoolUnite, (Region)regs[i]); }
            return reg;
        }

        // ------------------------------------------------------------------ grid

        /// <summary>Standard layer of the chat's skill whose name contains one of the words (axis / tag layer defaults).</summary>
        private static string StandardLayerLike(ToolContext ctx, string[] want, string[] avoid)
        {
            var std = ctx.Standard;
            if (std == null) return null;
            return std.Layers.Keys.FirstOrDefault(n => want.Any(w => n.ToUpperInvariant().Contains(w)) && !avoid.Any(a => n.ToUpperInvariant().Contains(a)));
        }

        private static object DrawGrid(ToolContext ctx, Params p)
        {
            var origin = p.Point("origin");
            var xs = p.Numbers("x_spacings");
            var ys = p.Numbers("y_spacings");
            double scale = ctx.Dispatcher?.Host?.PrintScale ?? 100;
            double bubble = p.Positive("bubble_diameter", 8 * scale);
            double extend = p.Num("extend", 15 * scale);
            double th = p.Positive("text_height", 3.5 * scale);
            var axes = WallGridRules.Grid(origin, xs, ys, extend, bubble, p.Str("bubbles", "start"), p.StringsOpt("x_labels"), p.StringsOpt("y_labels"));

            string axisLayer = p.Str("layer", null) ?? StandardLayerLike(ctx, new[] { "AXIS", "GRID", "TRUC" }, new[] { "TAG", "BUBBLE", "TEXT" });
            string tagLayer = p.Str("tag_layer", null) ?? StandardLayerLike(ctx, new[] { "AXIS-TAG", "GRID-TAG", "TAG", "BUBBLE" }, new string[0]) ?? axisLayer;
            Params Props(string layer)
            {
                var d = new Dictionary<string, object>();
                if (!string.IsNullOrEmpty(layer)) d["layer"] = layer;
                return new Params("draw_grid", d);
            }
            var axisProps = Props(axisLayer);
            var tagProps = Props(tagLayer);
            var created = new List<ObjectId>();
            var list = new List<object>();
            foreach (var a in axes)
            {
                var lid = Acad.Add(ctx, new Line(Acad.P3(a.Start), Acad.P3(a.End)), axisProps);
                created.Add(lid);
                var bubbleHandles = new List<object>();
                foreach (var c in a.Bubbles)
                {
                    var cid = Acad.Add(ctx, new Circle(Acad.P3(c), Vector3d.ZAxis, bubble / 2), tagProps);
                    var t = new DBText { TextString = a.Label, Height = th, HorizontalMode = TextHorizontalMode.TextCenter, VerticalMode = TextVerticalMode.TextVerticalMid };
                    var tid = Acad.Add(ctx, t, tagProps);
                    t.AlignmentPoint = Acad.P3(c);
                    t.AdjustAlignment(ctx.Db);
                    created.Add(cid);
                    created.Add(tid);
                    bubbleHandles.Add(cid.Handle.ToString());
                }
                list.Add(new Dictionary<string, object> { ["label"] = a.Label, ["line"] = lid.Handle.ToString(), ["bubbles"] = bubbleHandles });
            }
            var r = Acad.Handles(created);
            r["axes"] = list;
            return r;
        }
    }
}
