using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsSystem;
using ClaudeCAD.Plugin.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using GsView = Autodesk.AutoCAD.GraphicsSystem.View;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>A rendered picture of the drawing (PNG) and the WCS window it shows.</summary>
    public sealed class CaptureResult
    {
        public byte[] Png;
        public int Width, Height;
        public Point3d Min, Max;
        public string Region;    // view | extents | window | handles | layout
        /// <summary>The time limit was reached: something that belongs in the picture is missing.</summary>
        public bool Cut;
        /// <summary>Extra facts for Claude (sheet pictures: the viewports), null = none.</summary>
        public Dictionary<string, object> More;
        public double MmPerPixel => Width > 0 ? (Max.X - Min.X) / Width : 0;
    }

    /// <summary>
    /// "Claude tự nhìn bản vẽ": renders model space (or a sheet, FB-2) into an off-screen graphics device, so
    /// the user's own view is never changed (no zoom, no undo step), and returns a PNG.
    /// </summary>
    public static class Capture
    {
        public const int DefaultSize = 1024;
        public const int MinSize = 384;
        public const int MaxSize = 1568;   // Claude downsizes larger images anyway

        /// <summary>Renders model space. min/max = WCS window; null = the current view (or the drawing extents in a layout).</summary>
        public static CaptureResult Render(Document doc, Point3d? min, Point3d? max, int longSide, string region)
        {
            longSide = Math.Max(MinSize, Math.Min(MaxSize, longSide <= 0 ? DefaultSize : longSide));
            var db = doc.Database;
            if (!min.HasValue)
            {
                bool inModel = Convert.ToInt32(AcApp.GetSystemVariable("TILEMODE")) == 1 || Convert.ToInt32(AcApp.GetSystemVariable("CVPORT")) > 1;
                if (inModel && CurrentViewWindow(doc, out var vmin, out var vmax)) { min = vmin; max = vmax; region = region ?? "view"; }
                else
                {
                    var ext = ModelExtents(doc);
                    if (!ext.HasValue) throw ToolException.Invalid("capture_view: model đang trống, không có gì để xem.");
                    min = Pad(ext.Value, out var mx); max = mx;
                    region = "extents";
                }
            }
            var a = min.Value;
            var b = max.Value;
            double w = Math.Max(b.X - a.X, 1), h = Math.Max(b.Y - a.Y, 1);
            CaptureRules.PixelSize(w, h, longSide, out int pw, out int ph);
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var frame = new Frame { Center = new Point3d((a.X + b.X) / 2, (a.Y + b.Y) / 2, 0), Up = Vector3d.YAxis, Width = w, Height = h, PixelsX = pw, PixelsY = ph };
                using (var bmp = Draw(doc, tr, SymbolUtilityServices.GetBlockModelSpaceId(db), frame, null, CaptureRules.MaxDrawMs, out bool cut))
                {
                    tr.Commit();
                    return new CaptureResult { Png = ToPng(bmp), Width = pw, Height = ph, Min = a, Max = b, Region = region ?? "window", Cut = cut };
                }
            }
        }

        private static byte[] ToPng(System.Drawing.Bitmap bmp)
        {
            using (var stream = new MemoryStream())
            {
                bmp.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
                return stream.ToArray();
            }
        }

        private static readonly System.Drawing.Color Background = System.Drawing.Color.FromArgb(33, 40, 48);

        /// <summary>What a picture shows: a rectangle seen from above, Up = the direction of its upper edge.</summary>
        private struct Frame
        {
            public Point3d Center;
            public Vector3d Up;
            public double Width, Height;
            public int PixelsX, PixelsY;

            public Box2 Bounds
            {
                get
                {
                    var up = Up.GetNormal() * (Height / 2);
                    var right = Up.GetNormal().CrossProduct(Vector3d.ZAxis) * (Width / 2);
                    double x = Math.Abs(up.X) + Math.Abs(right.X), y = Math.Abs(up.Y) + Math.Abs(right.Y);
                    return new Box2(Center.X - x, Center.Y - y, Center.X + x, Center.Y + y);
                }
            }
        }

        // Drawing only what is visible (VisibleOnly) has a way back: when it leaves a picture empty that should not be, the
        // picture is drawn the old way, and if that shows something, the old way is used until AutoCAD closes.
        private static bool _visibleOnlyProven, _visibleOnlyFailed;

        /// <summary>One off-screen picture of a space (model or sheet). The caller disposes the bitmap.</summary>
        private static System.Drawing.Bitmap Draw(Document doc, Transaction tr, ObjectId spaceId, Frame f, IEnumerable<ObjectId> hiddenLayers, int limitMs, out bool cut)
        {
            cut = false;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var space = (BlockTableRecord)tr.GetObject(spaceId, OpenMode.ForRead);
            VisibleOnly rules = null;
            if (!_visibleOnlyFailed)
            {
                try { rules = new VisibleOnly(tr, space, f.Bounds, f.Width / f.PixelsX, limitMs, hiddenLayers); }
                catch (Exception ex) { Logger.Warn("capture: visible objects not worked out: " + ex.Message); }
            }
            long looked = sw.ElapsedMilliseconds;
            try
            {
                bool used = rules != null && rules.Needed;
                System.Drawing.Bitmap bmp;
                if (used) rules.Start();
                try { bmp = Snapshot(doc, space, f); }
                finally { if (used) rules.Stop(); }
                if (used)
                {
                    cut = rules.Cut;
                    Logger.Info($"capture: {f.PixelsX}x{f.PixelsY} looked {looked} ms, drawn {sw.ElapsedMilliseconds - looked} ms, shown {rules.Shown} + {rules.DrawnInXrefs} in xrefs{(cut ? ", cut by the time limit" : "")}");
                    if (!_visibleOnlyProven && !IsBlank(bmp)) _visibleOnlyProven = true;
                    if (!_visibleOnlyProven && rules.Shown + rules.DrawnInXrefs > 0)
                    {
                        var whole = Snapshot(doc, space, f);
                        if (IsBlank(whole)) { whole.Dispose(); return bmp; }
                        _visibleOnlyFailed = true;
                        cut = false;
                        Logger.Warn("capture: drawing only the visible objects gave an empty picture; whole space from now on");
                        bmp.Dispose();
                        return whole;
                    }
                }
                else Logger.Info($"capture: {f.PixelsX}x{f.PixelsY} looked {looked} ms, drawn {sw.ElapsedMilliseconds - looked} ms, whole space");
                return bmp;
            }
            finally { rules?.Dispose(); }
        }

        /// <summary>Renders a space into an off-screen device of its own. 24 bit: the alpha AutoCAD leaves in a snapshot means nothing.</summary>
        private static System.Drawing.Bitmap Snapshot(Document doc, BlockTableRecord space, Frame f)
        {
            var gsm = doc.GraphicsManager;
            var descriptor = new KernelDescriptor();
            descriptor.addRequirement(Autodesk.AutoCAD.UniqueString.Intern("3D Drawing"));
            var kernel = Manager.AcquireGraphicsKernel(descriptor);
            try
            {
                using (var view = new GsView())
                {
                    int cvport = Convert.ToInt32(AcApp.GetSystemVariable("CVPORT"));
                    try { gsm.SetViewFromViewport(view, cvport > 1 ? cvport : 2); }
                    catch (Exception ex) { Logger.Warn("capture: SetViewFromViewport failed: " + ex.Message); }
                    // always a plan (top) view of the window
                    view.SetView(f.Center + Vector3d.ZAxis, f.Center, f.Up, f.Width, f.Height);
                    using (var dev = gsm.CreateAutoCADOffScreenDevice(kernel))
                    {
                        dev.OnSize(new System.Drawing.Size(f.PixelsX, f.PixelsY));
                        dev.DeviceRenderType = RendererType.Default;
                        dev.BackgroundColor = Background;
                        dev.Add(view);
                        dev.Update();
                        try
                        {
                            using (var model = gsm.CreateAutoCADModel(kernel))
                            {
                                view.Add(space, model);
                                if (f.Up.IsParallelTo(Vector3d.YAxis) && f.Up.Y > 0)
                                    view.ZoomExtents(new Point3d(f.Center.X - f.Width / 2, f.Center.Y - f.Height / 2, 0), new Point3d(f.Center.X + f.Width / 2, f.Center.Y + f.Height / 2, 0));
                                else view.SetView(f.Center + Vector3d.ZAxis, f.Center, f.Up, f.Width, f.Height);
                                dev.Update();
                                var all = new System.Drawing.Rectangle(0, 0, f.PixelsX, f.PixelsY);
                                try
                                {
                                    using (var bmp = view.GetSnapshot(all))
                                        return bmp.Clone(new System.Drawing.Rectangle(0, 0, Math.Min(bmp.Width, f.PixelsX), Math.Min(bmp.Height, f.PixelsY)), System.Drawing.Imaging.PixelFormat.Format24bppRgb);
                                }
                                finally { view.EraseAll(); }
                            }
                        }
                        finally { dev.Erase(view); }
                    }
                }
            }
            finally
            {
                // one reference per capture_view (every visual check) otherwise
                try { Manager.ReleaseGraphicsKernel(kernel); } catch (Exception ex) { Logger.Warn("capture: kernel not released: " + ex.Message); }
            }
        }

        /// <summary>Every pixel has the same color.</summary>
        private static bool IsBlank(System.Drawing.Bitmap bmp)
        {
            var data = bmp.LockBits(new System.Drawing.Rectangle(0, 0, bmp.Width, bmp.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            try
            {
                var row = new byte[bmp.Width * 3];
                byte r0 = 0, g0 = 0, b0 = 0;
                for (int y = 0; y < bmp.Height; y++)
                {
                    System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                    if (y == 0) { b0 = row[0]; g0 = row[1]; r0 = row[2]; }
                    for (int i = 0; i < row.Length; i += 3)
                        if (row[i] != b0 || row[i + 1] != g0 || row[i + 2] != r0) return false;
                }
                return true;
            }
            finally { bmp.UnlockBits(data); }
        }

        // ------------------------------------------------------------------ sheets (FB-2)

        /// <summary>
        /// Picture of a sheet as its tab would show it, without opening the tab: the model through each viewport, then what is drawn
        /// on the sheet itself. window = part of the sheet (sheet units), null = the whole sheet.
        /// </summary>
        public static CaptureResult RenderSheet(Document doc, string layout, Box2? window, int longSide)
        {
            longSide = Math.Max(MinSize, Math.Min(MaxSize, longSide <= 0 ? DefaultSize : longSide));
            var db = doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var lo = DrawingService.FindLayout(tr, db, layout);
                if (lo.ModelType) throw ToolException.Invalid("capture_view: 'layout' là tên trang giấy; bỏ 'layout' để xem Model.");
                var sheet = (BlockTableRecord)tr.GetObject(lo.BlockTableRecordId, OpenMode.ForRead);
                var viewports = Contents(tr, sheet, out Box2? objects);
                var read = viewports.Select(DrawingService.ReadViewport).ToList();
                string problem = DrawingService.SheetProblem(tr, lo);
                if (read.Count > 0 && SheetRules.IsPaperView(read[0])) viewports.RemoveAt(0);
                foreach (var v in viewports) objects = Join(objects, Around(v));

                var shown = CaptureRules.SheetWindow(Paper(lo), objects, out bool outside);
                if (window.HasValue) shown = window.Value;
                CaptureRules.PixelSize(shown.Width, shown.Height, longSide, out int pw, out int ph);
                var list = new List<object>();
                bool cut = false;
                using (var bmp = new System.Drawing.Bitmap(pw, ph, System.Drawing.Imaging.PixelFormat.Format24bppRgb))
                {
                    using (var g = System.Drawing.Graphics.FromImage(bmp))
                    using (var frame = new System.Drawing.Pen(System.Drawing.Color.FromArgb(110, 120, 130)))
                    using (var edge = new System.Drawing.Pen(System.Drawing.Color.FromArgb(70, 80, 90)))
                    {
                        g.Clear(Background);
                        var paper = Paper(lo);
                        if (paper.HasValue && CaptureRules.PixelRect(paper.Value, shown, pw, ph, out int px, out int py, out int pdx, out int pdy)) g.DrawRectangle(edge, px, py, pdx - 1, pdy - 1);
                        int limit = Math.Max(1500, CaptureRules.MaxDrawMs / Math.Max(1, viewports.Count));
                        var spent = System.Diagnostics.Stopwatch.StartNew();
                        foreach (var v in viewports)
                        {
                            string note = null;
                            if (!v.On) note = "off: shows an empty frame";
                            else if (v.ViewDirection.GetNormal().DotProduct(Vector3d.ZAxis) < 0.9999) note = "not a plan view: not drawn in this picture";
                            else if (spent.ElapsedMilliseconds > 2 * CaptureRules.MaxDrawMs) note = "not drawn in this picture (too many viewports): capture a part of the sheet with p1/p2";
                            else cut |= DrawThrough(doc, tr, v, g, shown, pw, ph, limit);
                            if (CaptureRules.PixelRect(Around(v), shown, pw, ph, out int x, out int y, out int w, out int h)) g.DrawRectangle(frame, x, y, w - 1, h - 1);
                            var row = new Dictionary<string, object>
                            {
                                ["handle"] = v.Handle.ToString(), ["on"] = v.On,
                                ["scale"] = v.CustomScale > 0 ? $"1:{Acad.R(1 / v.CustomScale)}" : "",
                                ["center"] = Acad.J(v.CenterPoint), ["width"] = Acad.R(v.Width), ["height"] = Acad.R(v.Height),
                            };
                            if (note != null) row["note"] = note;
                            list.Add(row);
                        }
                        var whole = new Frame { Center = new Point3d((shown.MinX + shown.MaxX) / 2, (shown.MinY + shown.MaxY) / 2, 0), Up = Vector3d.YAxis, Width = shown.Width, Height = shown.Height, PixelsX = pw, PixelsY = ph };
                        using (var top = Draw(doc, tr, sheet.ObjectId, whole, null, CaptureRules.MaxDrawMs, out bool cutTop))
                        {
                            cut |= cutTop;
                            top.MakeTransparent(Background);
                            g.DrawImage(top, new System.Drawing.Rectangle(0, 0, pw, ph));
                        }
                    }
                    var more = new Dictionary<string, object> { ["layout"] = lo.LayoutName, ["viewports"] = list };
                    if (viewports.Count == 0) more["viewports_note"] = "The sheet has no viewport: nothing of the model is on it.";
                    if (problem != null) more["problem"] = problem;
                    if (outside && !window.HasValue) more["outside"] = "Some objects lie outside the paper.";
                    tr.Commit();
                    return new CaptureResult
                    {
                        Png = ToPng(bmp), Width = pw, Height = ph, Min = new Point3d(shown.MinX, shown.MinY, 0), Max = new Point3d(shown.MaxX, shown.MaxY, 0),
                        Region = "layout", Cut = cut, More = more,
                    };
                }
            }
        }

        /// <summary>The viewports of a sheet, in its order, and the box around everything else on it.</summary>
        private static List<Viewport> Contents(Transaction tr, BlockTableRecord sheet, out Box2? objects)
        {
            var viewports = new List<Viewport>();
            objects = null;
            foreach (ObjectId id in sheet)
            {
                if (!(tr.GetObject(id, OpenMode.ForRead) is Entity e)) continue;
                if (e is Viewport v) { viewports.Add(v); continue; }
                if (!e.Visible) continue;
                var x = EntityInfo.Extents(e);
                if (x.HasValue) objects = Join(objects, VisibleOnly.Flat(x.Value));
            }
            return viewports;
        }

        private static Box2 Join(Box2? a, Box2 b) => a.HasValue
            ? new Box2(Math.Min(a.Value.MinX, b.MinX), Math.Min(a.Value.MinY, b.MinY), Math.Max(a.Value.MaxX, b.MaxX), Math.Max(a.Value.MaxY, b.MaxY)) : b;

        /// <summary>The box around everything on a sheet, model viewports included; null = nothing on it.</summary>
        internal static Box2? OnSheet(Transaction tr, Layout lo)
        {
            var viewports = Contents(tr, (BlockTableRecord)tr.GetObject(lo.BlockTableRecordId, OpenMode.ForRead), out Box2? objects);
            if (viewports.Count > 0 && SheetRules.IsPaperView(DrawingService.ReadViewport(viewports[0]))) viewports.RemoveAt(0);
            foreach (var v in viewports) objects = Join(objects, Around(v));
            return objects;
        }

        /// <summary>The whole sheet in sheet units: the paper and what lies just around it (zoom_extents on a sheet).</summary>
        internal static Box2 SheetWindow(Database db, string layout)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var lo = DrawingService.FindLayout(tr, db, layout);
                Contents(tr, (BlockTableRecord)tr.GetObject(lo.BlockTableRecordId, OpenMode.ForRead), out Box2? objects);
                var w = CaptureRules.SheetWindow(Paper(lo), objects, out _);
                tr.Commit();
                return w;
            }
        }

        private static Box2 Around(Viewport v) => new Box2(v.CenterPoint.X - v.Width / 2, v.CenterPoint.Y - v.Height / 2, v.CenterPoint.X + v.Width / 2, v.CenterPoint.Y + v.Height / 2);

        /// <summary>The paper in sheet units, as the tab shows it (<see cref="SheetRules.Paper"/>).</summary>
        internal static Box2? Paper(Layout lo)
        {
            double unit = lo.PlotPaperUnits == PlotPaperUnit.Inches ? 1 / 25.4 : 1;
            double w = lo.PlotPaperSize.X * unit, h = lo.PlotPaperSize.Y * unit;
            if (w <= 0 || h <= 0) return null;
            // PLOTOFFSET 1: the user measures the plot offset from the edge of the paper, margins do not count
            double k = DrawingService.OffsetFromEdge() ? 0 : unit;
            var m = lo.PlotPaperMargins;
            int turn = lo.PlotRotation == PlotRotation.Degrees090 ? 90 : lo.PlotRotation == PlotRotation.Degrees180 ? 180 : lo.PlotRotation == PlotRotation.Degrees270 ? 270 : 0;
            return SheetRules.Paper(w, h, m.MinPoint.X * k, m.MinPoint.Y * k, m.MaxPoint.X * k, m.MaxPoint.Y * k, turn, lo.PlotOrigin.X * unit, lo.PlotOrigin.Y * unit);
        }

        /// <summary>The model as seen through one viewport, only the part inside the picture. Returns true when it was cut by the time limit.</summary>
        private static bool DrawThrough(Document doc, Transaction tr, Viewport v, System.Drawing.Graphics g, Box2 shown, int pw, int ph, int limitMs)
        {
            var a = Around(v);
            var part = new Box2(Math.Max(a.MinX, shown.MinX), Math.Max(a.MinY, shown.MinY), Math.Min(a.MaxX, shown.MaxX), Math.Min(a.MaxY, shown.MaxY));
            if (!a.Touches(shown) || v.Height <= 0 || v.ViewHeight <= 0) return false;
            if (!CaptureRules.PixelRect(part, shown, pw, ph, out int x, out int y, out int w, out int h) || w < 8 || h < 8) return false;
            double f = v.ViewHeight / v.Height;
            var dcs2wcs = Matrix3d.Rotation(-v.TwistAngle, v.ViewDirection, v.ViewTarget)
                * Matrix3d.Displacement(v.ViewTarget - Point3d.Origin)
                * Matrix3d.PlaneToWorld(v.ViewDirection);
            var seen = new Point3d(
                v.ViewCenter.X + ((part.MinX + part.MaxX) / 2 - v.CenterPoint.X) * f,
                v.ViewCenter.Y + ((part.MinY + part.MaxY) / 2 - v.CenterPoint.Y) * f, 0).TransformBy(dcs2wcs);
            var frame = new Frame
            {
                Center = new Point3d(seen.X, seen.Y, 0), Up = Vector3d.YAxis.TransformBy(dcs2wcs).GetNormal(),
                Width = part.Width * f, Height = part.Height * f, PixelsX = w, PixelsY = h,
            };
            var frozen = v.GetFrozenLayers();
            using (var bmp = Draw(doc, tr, SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), frame, frozen?.Cast<ObjectId>(), limitMs, out bool cut))
            {
                g.DrawImage(bmp, new System.Drawing.Rectangle(x, y, w, h));
                return cut;
            }
        }

        /// <summary>WCS window of the current model-space view (plan view assumed, like ZoomTo).</summary>
        public static bool CurrentViewWindow(Document doc, out Point3d min, out Point3d max)
        {
            min = max = Point3d.Origin;
            try
            {
                using (var view = doc.Editor.GetCurrentView())
                {
                    var dcs2wcs = Matrix3d.Rotation(-view.ViewTwist, view.ViewDirection, view.Target)
                        * Matrix3d.Displacement(view.Target - Point3d.Origin)
                        * Matrix3d.PlaneToWorld(view.ViewDirection);
                    var c = view.CenterPoint;
                    var p1 = new Point3d(c.X - view.Width / 2, c.Y - view.Height / 2, 0).TransformBy(dcs2wcs);
                    var p2 = new Point3d(c.X + view.Width / 2, c.Y + view.Height / 2, 0).TransformBy(dcs2wcs);
                    min = new Point3d(Math.Min(p1.X, p2.X), Math.Min(p1.Y, p2.Y), 0);
                    max = new Point3d(Math.Max(p1.X, p2.X), Math.Max(p1.Y, p2.Y), 0);
                    return max.X - min.X > 1e-6 && max.Y - min.Y > 1e-6;
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("capture: current view unavailable: " + ex.Message);
                return false;
            }
        }

        public static Extents3d? ModelExtents(Document doc)
        {
            Extents3d? ext = null;
            var db = doc.Database;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Entity e) || !e.Visible) continue;
                    var x = EntityInfo.Extents(e);
                    if (!x.HasValue) continue;
                    if (ext.HasValue) { var t = ext.Value; t.AddExtents(x.Value); ext = t; } else ext = x;
                }
                tr.Commit();
            }
            if (sw.ElapsedMilliseconds > 300) Logger.Info($"capture: size of the drawing worked out in {sw.ElapsedMilliseconds} ms");
            return ext;
        }

        /// <summary>Extents grown by 5 % (at least 300 mm) so objects on the border stay visible.</summary>
        public static Point3d Pad(Extents3d e, out Point3d max)
        {
            var mn = e.MinPoint;
            var mx = e.MaxPoint;
            double pad = Math.Max(300, 0.05 * Math.Max(mx.X - mn.X, mx.Y - mn.Y));
            max = new Point3d(mx.X + pad, mx.Y + pad, 0);
            return new Point3d(mn.X - pad, mn.Y - pad, 0);
        }

        public static Dictionary<string, object> ToJson(CaptureResult r)
        {
            bool sheet = r.Region == "layout";
            var d = new Dictionary<string, object>
            {
                ["image_png_base64"] = Convert.ToBase64String(r.Png),
                ["width"] = r.Width,
                ["height"] = r.Height,
                ["region"] = r.Region,
                ["min"] = Acad.J(r.Min),
                ["max"] = Acad.J(r.Max),
                [sheet ? "sheet_units_per_pixel" : "mm_per_pixel"] = Acad.R(r.MmPerPixel),
                ["note"] = (sheet ? "The sheet (paper space) with the model seen through its viewports" : "Plan view of model space") + " on a dark background (ACI 7 shows white). Image x grows to the right (+X), y grows upwards (+Y); " +
                           "pixel (0,0) is the top-left corner = " + (sheet ? "sheet" : "WCS") + " [min.x, max.y].",
            };
            if (r.Cut) d["incomplete"] = "Drawing took too long and was stopped: objects are missing in this picture. Do not report anything as missing from it; look at a smaller window.";
            if (r.More != null) foreach (var kv in r.More) d[kv.Key] = kv.Value;
            return d;
        }
    }

    public static partial class DrawingService
    {
        private static void RegisterCapture(ToolDispatcher d)
        {
            // read-only: renders off-screen, the user's view is not touched
            d.Register(new ToolDef("capture_view", false, CaptureView, noTransaction: true));
        }

        private static object CaptureView(ToolContext ctx, Params p)
        {
            int size = p.Has("size") ? (int)p.Num("size") : Capture.DefaultSize;
            Point3d? min = null, max = null;
            string region = null;
            string layout = p.Str("layout", null);
            if (!string.IsNullOrEmpty(layout) && !layout.Trim().Equals("Model", StringComparison.OrdinalIgnoreCase))
            {
                Box2? part = null;
                if (p.Has("handles")) throw ToolException.Invalid("capture_view: 'handles' dùng cho Model; với 'layout' thì dùng p1/p2 (tọa độ trên trang giấy) hoặc bỏ trống để xem cả trang.");
                if (p.Has("p1") || p.Has("p2"))
                {
                    var s1 = p.Point("p1");
                    var s2 = p.Point("p2");
                    part = new Box2(s1[0], s1[1], s2[0], s2[1]);
                    if (part.Value.Width < 1e-3 || part.Value.Height < 1e-3) throw ToolException.Invalid("capture_view: p1 và p2 phải tạo thành một cửa sổ (khác nhau cả x lẫn y).");
                }
                return Capture.ToJson(Capture.RenderSheet(ctx.Doc, layout.Trim(), part, size));
            }
            if (p.Has("handles"))
            {
                Extents3d? ext = null;
                int found = 0;
                using (var tr = ctx.Doc.TransactionManager.StartOpenCloseTransaction())
                {
                    foreach (var h in p.Handles("handles", 5000))
                    {
                        ObjectId id;
                        try { id = Acad.IdFromHandle(ctx.Db, h); } catch (ToolException) { continue; }
                        if (!(tr.GetObject(id, OpenMode.ForRead) is Entity e)) continue;
                        found++;
                        var x = EntityInfo.Extents(e);
                        if (x.HasValue) { if (ext.HasValue) { var t = ext.Value; t.AddExtents(x.Value); ext = t; } else ext = x; }
                    }
                    tr.Commit();
                }
                if (found == 0) throw new ToolException(ErrorCodes.EntityNotFound, "capture_view: không có handle nào tồn tại. Gọi list_entities để lấy handle hiện tại.");
                if (!ext.HasValue) throw ToolException.Invalid("capture_view: các đối tượng này không có kích thước bao (chữ rỗng?). Dùng p1/p2 thay thế.");
                var mn = ext.Value.MinPoint;
                var mx = ext.Value.MaxPoint;
                double pad = Math.Max(500, 0.15 * Math.Max(mx.X - mn.X, mx.Y - mn.Y));
                min = new Point3d(mn.X - pad, mn.Y - pad, 0);
                max = new Point3d(mx.X + pad, mx.Y + pad, 0);
                region = "handles";
            }
            else if (p.Has("p1") || p.Has("p2"))
            {
                var a = p.Point("p1");
                var b = p.Point("p2");
                if (Math.Abs(a[0] - b[0]) < 1 || Math.Abs(a[1] - b[1]) < 1) throw ToolException.Invalid("capture_view: p1 và p2 phải tạo thành một cửa sổ (khác nhau cả x lẫn y).");
                min = new Point3d(Math.Min(a[0], b[0]), Math.Min(a[1], b[1]), 0);
                max = new Point3d(Math.Max(a[0], b[0]), Math.Max(a[1], b[1]), 0);
                region = "window";
            }
            else if (p.Bool("extents", false))
            {
                var ext = Capture.ModelExtents(ctx.Doc);
                if (!ext.HasValue) throw ToolException.Invalid("capture_view: model đang trống, không có gì để xem.");
                min = Capture.Pad(ext.Value, out var mx);
                max = mx;
                region = "extents";
            }
            var r = Capture.Render(ctx.Doc, min, max, size, region);
            return Capture.ToJson(r);
        }
    }
}
