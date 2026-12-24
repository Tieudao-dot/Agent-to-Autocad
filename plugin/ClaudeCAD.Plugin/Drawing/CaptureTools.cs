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
        public string Region;    // view | extents | window | handles
        public double MmPerPixel => Width > 0 ? (Max.X - Min.X) / Width : 0;
    }

    /// <summary>
    /// "Claude tự nhìn bản vẽ": renders model space into an off-screen graphics device, so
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
            int pw, ph;
            if (w >= h) { pw = longSide; ph = Math.Max(64, (int)Math.Round(longSide * h / w)); }
            else { ph = longSide; pw = Math.Max(64, (int)Math.Round(longSide * w / h)); }

            var gsm = doc.GraphicsManager;
            var descriptor = new KernelDescriptor();
            descriptor.addRequirement(Autodesk.AutoCAD.UniqueString.Intern("3D Drawing"));
            var kernel = Manager.AcquireGraphicsKernel(descriptor);
            byte[] png;
            try
            {
                using (var view = new GsView())
                {
                    int cvport = Convert.ToInt32(AcApp.GetSystemVariable("CVPORT"));
                    try { gsm.SetViewFromViewport(view, cvport > 1 ? cvport : 2); }
                    catch (Exception ex) { Logger.Warn("capture: SetViewFromViewport failed: " + ex.Message); }
                    // always a plan (top) view of the window
                    view.SetView(new Point3d((a.X + b.X) / 2, (a.Y + b.Y) / 2, 1), new Point3d((a.X + b.X) / 2, (a.Y + b.Y) / 2, 0), Vector3d.YAxis, w, h);
                    using (var dev = gsm.CreateAutoCADOffScreenDevice(kernel))
                    {
                        dev.OnSize(new System.Drawing.Size(pw, ph));
                        dev.DeviceRenderType = RendererType.Default;
                        dev.BackgroundColor = System.Drawing.Color.FromArgb(33, 40, 48);
                        dev.Add(view);
                        dev.Update();
                        using (var model = gsm.CreateAutoCADModel(kernel))
                        using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                        {
                            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                            var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                            view.Add(ms, model);
                            view.ZoomExtents(new Point3d(a.X, a.Y, 0), new Point3d(b.X, b.Y, 0));
                            dev.Update();
                            using (var bmp = view.GetSnapshot(new System.Drawing.Rectangle(0, 0, pw, ph)))
                            using (var stream = new MemoryStream())
                            {
                                bmp.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
                                png = stream.ToArray();
                            }
                            view.EraseAll();
                            tr.Commit();
                        }
                        dev.Erase(view);
                    }
                }
            }
            finally
            {
                // one reference per capture_view (every visual check) otherwise
                try { Manager.ReleaseGraphicsKernel(kernel); } catch (Exception ex) { Logger.Warn("capture: kernel not released: " + ex.Message); }
            }
            return new CaptureResult { Png = png, Width = pw, Height = ph, Min = a, Max = b, Region = region ?? "window" };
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

        public static Dictionary<string, object> ToJson(CaptureResult r) => new Dictionary<string, object>
        {
            ["image_png_base64"] = Convert.ToBase64String(r.Png),
            ["width"] = r.Width,
            ["height"] = r.Height,
            ["region"] = r.Region,
            ["min"] = Acad.J(r.Min),
            ["max"] = Acad.J(r.Max),
            ["mm_per_pixel"] = Acad.R(r.MmPerPixel),
            ["note"] = "Plan view of model space on a dark background (ACI 7 shows white). Image x grows to the right (+X), y grows upwards (+Y); " +
                       "pixel (0,0) is the top-left corner = WCS [min.x, max.y].",
        };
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
            if (p.Has("layout") && !p.Str("layout").Trim().Equals("Model", StringComparison.OrdinalIgnoreCase)) return CaptureSheet(ctx, p, size);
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

        /// <summary>
        /// Ảnh một trang in: in trang ra PDF tạm (đúng như plot_pdf: khung tên, khung nhìn, bảng nét in) rồi dựng thành ảnh, nên giống tờ in ra.
        /// p1 / p2 (mm trên giấy) = phóng to một vùng của trang. File tạm bị xóa ngay; không tạo file nào cho người dùng.
        /// </summary>
        private static object CaptureSheet(ToolContext ctx, Params p, int size)
        {
            var name = p.Str("layout").Trim();
            if (p.Has("handles") || p.Bool("extents", false)) throw ToolException.Invalid("capture_view: với layout chỉ dùng p1 / p2 (mm trên giấy) để phóng to một vùng, hoặc bỏ trống để xem cả trang.");
            if (!LayoutManager.Current.LayoutExists(name)) throw ToolException.Invalid($"Không có layout '{name}'. Gọi list_layouts.");
            if (!PdfRaster.Supported) throw ToolException.Invalid("capture_view: máy này chưa xem được trang in (cần Windows 10 trở lên). Kiểm bằng số liệu: list_layouts, get_block_attributes, verify_drawing.");
            if (Autodesk.AutoCAD.PlottingServices.PlotFactory.ProcessPlotState != Autodesk.AutoCAD.PlottingServices.ProcessPlotState.NotPlotting)
                throw new ToolException(ErrorCodes.AcadError, "AutoCAD đang in. Chờ in xong rồi thử lại.");
            var plot = new Dictionary<string, object>();
            if (p.Has("plot_style")) plot["plot_style"] = p.Str("plot_style");
            double[] window = null;
            if (p.Has("p1") || p.Has("p2"))
            {
                var a = p.Point("p1");
                var b = p.Point("p2");
                window = new[] { Math.Min(a[0], b[0]), Math.Min(a[1], b[1]), Math.Max(a[0], b[0]), Math.Max(a[1], b[1]) };
                if (window[2] - window[0] < 1 || window[3] - window[1] < 1) throw ToolException.Invalid("capture_view: p1 và p2 phải tạo thành một cửa sổ (khác nhau cả x lẫn y).");
                plot["area"] = "window";
                plot["window_p1"] = new List<object> { window[0], window[1] };
                plot["window_p2"] = new List<object> { window[2], window[3] };
            }
            string dir = Path.Combine(Path.GetTempPath(), "ClaudeCAD-xem");
            Directory.CreateDirectory(dir);
            string pdf = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".pdf");
            try
            {
                string media = Plot(ctx, new Params("capture_view", plot), name, pdf).media;
                if (!File.Exists(pdf)) throw new ToolException(ErrorCodes.AcadError, "capture_view: AutoCAD không dựng được trang này để xem.");
                var shot = new PdfShot { LongSide = Math.Max(Capture.MinSize, Math.Min(Capture.MaxSize, size)) };
                if (window != null && PaperMedia.SizeOf(media) is ValueTuple<double, double> paper)
                {
                    var f = PdfRaster.FitCentered(window[2] - window[0], window[3] - window[1], paper.Item1, paper.Item2);
                    shot.X = f[0]; shot.Y = f[1]; shot.W = f[2]; shot.H = f[3];
                }
                PdfRaster.Result r;
                try { r = PdfRaster.Render(pdf, new[] { shot }); }
                catch (InvalidOperationException ex) { throw ToolException.Invalid("capture_view: " + ex.Message + " Kiểm trang bằng số liệu thay cho ảnh."); }
                int w, h;
                using (var ms = new MemoryStream(r.Images[0]))
                using (var bmp = System.Drawing.Image.FromStream(ms)) { w = bmp.Width; h = bmp.Height; }
                var d = new Dictionary<string, object>
                {
                    ["image_png_base64"] = Convert.ToBase64String(r.Images[0]),
                    ["width"] = w,
                    ["height"] = h,
                    ["region"] = window == null ? "sheet" : "sheet window",
                    ["layout"] = name,
                    ["note"] = "The sheet as it prints (white paper, print style applied): title block and viewports included. Nothing was printed or saved for the user.",
                };
                if (window != null) { d["min"] = new List<object> { window[0], window[1] }; d["max"] = new List<object> { window[2], window[3] }; }
                if (PaperMedia.SizeOf(media) is ValueTuple<double, double> ps) d["paper_mm"] = new List<object> { ps.Item1, ps.Item2 };
                return d;
            }
            finally { try { File.Delete(pdf); } catch (Exception) { } }
        }
    }
}
