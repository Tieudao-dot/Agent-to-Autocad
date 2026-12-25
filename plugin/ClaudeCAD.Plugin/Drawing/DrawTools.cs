using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>Spec §7.1 — geometry creation. Every handler returns {"handles": [...]}.</summary>
    public static partial class DrawingService
    {
        private static void RegisterDraw(ToolDispatcher d)
        {
            d.Register("draw_line", true, DrawLine);
            d.Register("draw_polyline", true, DrawPolyline);
            d.Register("draw_circle", true, DrawCircle);
            d.Register("draw_arc", true, DrawArc);
            d.Register("draw_ellipse", true, DrawEllipse);
            d.Register("draw_spline", true, DrawSpline);
            d.Register("draw_rectangle", true, DrawRectangle);
            d.Register("draw_polygon", true, DrawPolygon);
            d.Register("draw_point", true, DrawPoint);
            d.Register("draw_xline", true, (ctx, p) => DrawInfinite(ctx, p, false));
            d.Register("draw_ray", true, (ctx, p) => DrawInfinite(ctx, p, true));
            d.Register("draw_hatch", true, DrawHatch);
            d.Register("draw_wipeout", true, DrawWipeout);
            d.Register("draw_revcloud", true, DrawRevcloud);
        }

        private static object DrawLine(ToolContext ctx, Params p)
        {
            var s = p.Point("start");
            var e = p.Point("end");
            if (Geometry.Dist(s, e) < Geometry.Eps) throw ToolException.Invalid("draw_line: 'start' và 'end' là cùng một điểm.");
            return Acad.Handles(Acad.Add(ctx, new Line(Acad.P3(s), Acad.P3(e)), p));
        }

        private static object DrawPolyline(ToolContext ctx, Params p)
        {
            var verts = p.Points("vertices", 2);
            bool closed = p.Bool("closed", false);
            var bulges = p.NumbersOpt("bulges");
            if (bulges != null && bulges.Count != verts.Count && bulges.Count != verts.Count - 1)
                throw ToolException.Invalid($"draw_polyline: 'bulges' phải có một giá trị cho mỗi đoạn ({verts.Count - 1} nếu hở / {verts.Count} nếu kín), hiện có {bulges.Count}.");
            double width = p.Num("width", 0);
            if (width < 0) throw ToolException.Invalid("draw_polyline: 'width' phải >= 0.");
            var pl = Acad.MakePolyline(verts, closed, bulges, width);
            return Acad.Handles(Acad.Add(ctx, pl, p));
        }

        private static object DrawCircle(ToolContext ctx, Params p)
        {
            var c = p.Point("center");
            double r = p.Has("radius") ? p.Positive("radius") : p.Positive("diameter") / 2;
            return Acad.Handles(Acad.Add(ctx, new Circle(Acad.P3(c), Vector3d.ZAxis, r), p));
        }

        private static object DrawArc(ToolContext ctx, Params p)
        {
            Arc arc;
            if (p.Has("p1") || p.Has("p2") || p.Has("p3"))
            {
                var (center, radius, start, end) = Geometry.ArcFrom3Points(p.Point("p1"), p.Point("p2"), p.Point("p3"));
                arc = new Arc(Acad.P3(center), Vector3d.ZAxis, radius, start, end);
            }
            else
            {
                var c = p.Point("center");
                double r = p.Positive("radius");
                double a1 = Geometry.DegToRad(p.Num("start_angle"));
                double a2 = Geometry.DegToRad(p.Num("end_angle"));
                if (Math.Abs(Geometry.NormalizeRad(a2 - a1)) < Geometry.Eps)
                    throw ToolException.Invalid("draw_arc: start_angle và end_angle bằng nhau; vẽ cả đường tròn thì dùng draw_circle.");
                arc = new Arc(Acad.P3(c), Vector3d.ZAxis, r, a1, a2);
            }
            return Acad.Handles(Acad.Add(ctx, arc, p));
        }

        private static object DrawEllipse(ToolContext ctx, Params p)
        {
            var c = p.Point("center");
            var end = p.Point("major_axis_end");
            double ratio = p.Positive("ratio");
            if (ratio > 1) throw ToolException.Invalid("draw_ellipse: 'ratio' (trục nhỏ / trục lớn) phải trong khoảng (0, 1]. Trục nhỏ dài hơn thì đổi hai trục.");
            var major = new Vector3d(end[0] - c[0], end[1] - c[1], 0);
            if (major.Length < Geometry.Eps) throw ToolException.Invalid("draw_ellipse: 'major_axis_end' phải khác 'center'.");
            double a1 = Geometry.DegToRad(p.Num("start_angle", 0));
            double a2 = Geometry.DegToRad(p.Num("end_angle", 360));
            var el = new Ellipse(Acad.P3(c), Vector3d.ZAxis, major, ratio, a1, a2);
            return Acad.Handles(Acad.Add(ctx, el, p));
        }

        private static object DrawSpline(ToolContext ctx, Params p)
        {
            var pts = p.Points("fit_points", 2);
            if (p.Bool("closed", false) && Geometry.Dist(pts[0], pts[pts.Count - 1]) > Geometry.Eps) pts.Add(pts[0]);
            var col = new Point3dCollection();
            foreach (var pt in pts) col.Add(Acad.P3(pt));
            var sp = new Spline(col, 4, 0.0);
            return Acad.Handles(Acad.Add(ctx, sp, p));
        }

        private static object DrawRectangle(ToolContext ctx, Params p)
        {
            List<double[]> verts;
            if (p.Has("corner1") || p.Has("corner2"))
                verts = Geometry.Rectangle(p.Point("corner1"), p.Point("corner2"));
            else
                verts = Geometry.Rectangle(p.Point("corner"), p.Num("width"), p.Num("height"), p.Num("rotation", 0));
            var pl = Acad.MakePolyline(verts, true, null, p.Num("width_line", 0));
            return Acad.Handles(Acad.Add(ctx, pl, p));
        }

        private static object DrawPolygon(ToolContext ctx, Params p)
        {
            var verts = Geometry.RegularPolygon(p.Point("center"), p.Int("sides"), p.Positive("radius"),
                p.Bool("inscribed", true), p.Num("rotation", 0));
            return Acad.Handles(Acad.Add(ctx, Acad.MakePolyline(verts, true), p));
        }

        private static object DrawPoint(ToolContext ctx, Params p)
        {
            if (p.Has("positions"))
            {
                var ids = p.Points("positions", 1, 5000).Select(pt => Acad.Add(ctx, new DBPoint(Acad.P3(pt)), p)).ToList();
                return Acad.Handles(ids);
            }
            return Acad.Handles(Acad.Add(ctx, new DBPoint(Acad.P3(p.Point("position"))), p));
        }

        private static object DrawInfinite(ToolContext ctx, Params p, bool ray)
        {
            var b = p.Point("base");
            double[] dirVec = null;
            if (p.Has("direction")) dirVec = p.Point("direction");
            else if (p.Has("through")) { var t = p.Point("through"); dirVec = new[] { t[0] - b[0], t[1] - b[1], t[2] - b[2] }; }
            var dir = Geometry.Direction(dirVec, p.NumOpt("angle"));
            Curve c;
            if (ray) c = new Ray { BasePoint = Acad.P3(b), UnitDir = Acad.V3(dir) };
            else c = new Xline { BasePoint = Acad.P3(b), UnitDir = Acad.V3(dir) };
            return Acad.Handles(Acad.Add(ctx, c, p));
        }

        private static object DrawHatch(ToolContext ctx, Params p)
        {
            string pattern = p.Str("pattern", "SOLID").Trim().ToUpperInvariant();
            double scale = p.Positive("scale", 1);
            double angle = Geometry.DegToRad(p.Num("angle", 0));
            var handles = p.Has("boundary_handles") ? p.Handles("boundary_handles") : null;
            var inside = handles == null && p.Has("inside_points") ? p.Points("inside_points", 1, 50) : null;
            var points = handles == null && inside == null ? p.Points("boundary_points", 3) : null;
            // pick points: find the closed area around each point like HATCH / BOUNDARY (islands included)
            List<Curve> traced = null;
            if (inside != null)
            {
                traced = new List<Curve>();
                foreach (var ip in inside)
                {
                    DBObjectCollection found;
                    try { found = ctx.Ed.TraceBoundary(Acad.P3(ip), true); }
                    catch (Autodesk.AutoCAD.Runtime.Exception) { found = null; }
                    if (found == null || found.Count == 0)
                        throw ToolException.Invalid($"draw_hatch: không có vùng kín quanh [{ip[0]}, {ip[1]}]. Điểm phải nằm trong vùng được bao kín bởi đối tượng đang thấy trên màn hình; nếu không thì đưa boundary_points hoặc boundary_handles.");
                    foreach (DBObject o in found) if (o is Curve cv) traced.Add(cv); else o.Dispose();
                }
            }

            var hatch = new Hatch();
            var id = Acad.Add(ctx, hatch, p); // must be database-resident before loops are added
            // the order of Autodesk's own sample: into the space, pattern, Associative, boundaries, EvaluateHatch. Nothing else is set
            // before the pattern (normal and elevation are Z and 0 already)
            try
            {
                SetPattern(hatch, pattern, scale, angle);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                Logger.Warn($"draw_hatch: pattern {pattern} x{scale}: {ex.ErrorStatus}");
                throw ToolException.Invalid($"draw_hatch: không có mẫu '{pattern}'. Dùng SOLID hoặc tên chuẩn trong acadiso.pat (ANSI31, ANSI32, AR-CONC, AR-SAND, AR-BRSTD, GRAVEL, NET, DOTS...).");
            }

            if (traced != null)
            {
                bool keep = p.Bool("keep_boundary", false);
                var space = (BlockTableRecord)ctx.Tr.GetObject(hatch.OwnerId, OpenMode.ForWrite);
                var ids = new List<ObjectId>();
                foreach (var cv in traced)
                {
                    cv.LayerId = hatch.LayerId;
                    ids.Add(space.AppendEntity(cv));
                    ctx.Tr.AddNewlyCreatedDBObject(cv, true);
                }
                hatch.Associative = keep;
                for (int i = 0; i < ids.Count; i++)
                    hatch.AppendLoop(i == 0 ? HatchLoopTypes.Outermost : HatchLoopTypes.Default, new ObjectIdCollection { ids[i] });
                hatch.EvaluateHatch(true);
                var res = Acad.Handles(id);
                if (keep) res["boundary_handles"] = ids.Select(x => (object)x.Handle.ToString()).ToList();
                else foreach (var bid in ids) ((Entity)ctx.Tr.GetObject(bid, OpenMode.ForWrite)).Erase();
                return res;
            }
            if (handles != null)
            {
                hatch.Associative = p.Bool("associative", true);
                foreach (var h in handles)
                {
                    var bid = Acad.IdFromHandle(ctx.Db, h);
                    var ent = ctx.Tr.GetObject(bid, OpenMode.ForRead) as Curve;
                    if (ent == null || !ent.Closed && !(ent is Circle) && !(ent is Ellipse))
                        throw ToolException.Invalid($"draw_hatch: biên {h} phải là đường kín (polyline kín, đường tròn, elip, spline kín).");
                    hatch.AppendLoop(HatchLoopTypes.Outermost, new ObjectIdCollection { bid });
                }
            }
            else
            {
                var bulges = p.NumbersOpt("boundary_bulges");
                var pts2 = new Point2dCollection();
                var bs = new DoubleCollection();
                for (int i = 0; i < points.Count; i++)
                {
                    pts2.Add(Acad.P2(points[i]));
                    bs.Add(bulges != null && i < bulges.Count ? bulges[i] : 0);
                }
                if (Geometry.Dist(points[0], points[points.Count - 1]) > Geometry.Eps)
                {
                    pts2.Add(Acad.P2(points[0]));
                    bs.Add(0);
                }
                hatch.AppendLoop(HatchLoopTypes.Polyline, pts2, bs);
            }
            hatch.EvaluateHatch(true);
            return Acad.Handles(id);
        }

        /// <summary>
        /// FB-26: a new hatch has no pattern yet, and AutoCAD refuses a scale or an angle for it (InvalidInput). So: the pattern, then
        /// what differs from its defaults, then the pattern again, which is what applies them.
        /// </summary>
        internal static void SetPattern(Hatch hatch, string pattern, double scale, double angle)
        {
            hatch.SetHatchPattern(HatchPatternType.PreDefined, pattern);
            if (pattern == "SOLID" || (scale == 1 && angle == 0)) return;
            if (scale != 1) hatch.PatternScale = scale;
            if (angle != 0) hatch.PatternAngle = angle;
            hatch.SetHatchPattern(HatchPatternType.PreDefined, pattern);
        }

        /// <summary>
        /// For CLAUDECHATSELFTEST: draw_hatch itself, the ways that failed on 0.9.18 (rectangle, closed polyline, circle, point; ANSI31, SOLID,
        /// no pattern; with and without a scale), in a millimetre and in an inch drawing. Nothing is kept.
        /// </summary>
        internal static (int ok, int all, string failed) HatchSelfTest(Document doc)
        {
            int ok = 0, all = 0;
            var failed = new List<string>();
            List<object> Pt(double x, double y) => new List<object> { x, y };
            using (doc.LockDocument())
                foreach (var units in new[] { UnitsValue.Millimeters, UnitsValue.Inches })
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        doc.Database.Insunits = units;
                        var ctx = new ToolContext(doc, tr, true, null);
                        string Keep(Entity e) { var id = ctx.ModelSpace.AppendEntity(e); tr.AddNewlyCreatedDBObject(e, true); return id.Handle.ToString(); }
                        string poly = Keep(Acad.MakePolyline(new List<double[]> { new[] { 20000.0, 0 }, new[] { 21000.0, 0 }, new[] { 21000.0, 800 }, new[] { 20000.0, 1000 } }, true));
                        string circle = Keep(new Circle(new Point3d(23000, 500, 0), Vector3d.ZAxis, 500));
                        using (var view = doc.Editor.GetCurrentView())
                        {
                            view.CenterPoint = new Point2d(21500, 500);   // chọn theo điểm: vùng phải đang thấy trên màn hình
                            view.Width = 6000;
                            view.Height = 4000;
                            doc.Editor.SetCurrentView(view);
                        }
                        doc.Editor.UpdateScreen();
                        var borders = new Dictionary<string, (string key, object value)>
                        {
                            ["hình chữ nhật"] = ("boundary_points", new List<object> { Pt(25000, 0), Pt(26000, 0), Pt(26000, 1000), Pt(25000, 1000) }),
                            ["polyline kín"] = ("boundary_handles", new List<object> { poly }),
                            ["đường tròn"] = ("boundary_handles", new List<object> { circle }),
                            ["theo điểm"] = ("inside_points", new List<object> { Pt(20500, 400) }),
                        };
                        foreach (var b in borders)
                            foreach (var (pattern, scale) in new[] { ("ANSI31", 20.0), ("ANSI31", 0.0), ("SOLID", 0.0), (null, 0.0) })
                            {
                                all++;
                                var args = new Dictionary<string, object> { [b.Value.key] = b.Value.value };
                                if (pattern != null) args["pattern"] = pattern;
                                if (scale > 0) args["scale"] = scale;
                                try
                                {
                                    var r = (Dictionary<string, object>)DrawHatch(ctx, new Params("draw_hatch", args));
                                    var h = (Hatch)tr.GetObject(Acad.IdFromHandle(doc.Database, (string)r["handle"]), OpenMode.ForRead);
                                    if (h.NumberOfLoops < 1 || !(h.Area > 1000)) throw new InvalidOperationException($"hatch rỗng (diện tích {h.Area:0})");
                                    ok++;
                                }
                                catch (Exception ex)
                                {
                                    Logger.Error($"selftest hatch {units} {b.Key} {pattern} {scale}", ex);
                                    failed.Add($"{units} · {b.Key} · {pattern ?? "không mẫu"}{(scale > 0 ? " tỷ lệ " + scale : "")}: {ErrorText.Reason(ex)}");
                                }
                            }
                        tr.Abort();
                    }
            return (ok, all, string.Join("; ", failed.Take(4)) + (failed.Count > 4 ? $"; và {failed.Count - 4} cách nữa" : ""));
        }

        private static object DrawWipeout(ToolContext ctx, Params p)
        {
            var pts = p.Points("points", 3);
            var col = new Point2dCollection();
            foreach (var pt in pts) col.Add(Acad.P2(pt));
            if (Geometry.Dist(pts[0], pts[pts.Count - 1]) > Geometry.Eps) col.Add(Acad.P2(pts[0]));
            var w = new Wipeout();
            w.SetDatabaseDefaults(ctx.Db);
            w.SetFrom(col, Vector3d.ZAxis);
            return Acad.Handles(Acad.Add(ctx, w, p, defaults: false));
        }

        private static object DrawRevcloud(ToolContext ctx, Params p)
        {
            var poly = p.Points("points", 3);
            double arc = p.Positive("arc_length", 500);
            var (verts, bulges) = Geometry.RevCloud(poly, arc);
            var pl = Acad.MakePolyline(verts, true, bulges);
            return Acad.Handles(Acad.Add(ctx, pl, p));
        }
    }
}
