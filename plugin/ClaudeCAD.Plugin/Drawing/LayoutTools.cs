using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.PlottingServices;
using ClaudeCAD.Plugin.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>Phase 2 — layouts / paper space, viewports and PDF plotting.</summary>
    public static partial class DrawingService
    {
        public const string DefaultPdfDevice = "DWG To PDF.pc3";
        public const string DefaultPdfMedia = "ISO_full_bleed_A3_(420.00_x_297.00_MM)";

        private static void RegisterLayouts(ToolDispatcher d, ITurnHost host)
        {
            d.Register("list_layouts", false, ListLayouts);
            d.Register(new ToolDef("create_layout", true, (ctx, p) => CreateLayout(ctx, p, host), noTransaction: true));
            d.Register(new ToolDef("set_current_layout", true, SetCurrentLayout, noTransaction: true));
            d.Register(new ToolDef("delete_layout", true, DeleteLayout, noTransaction: true));
            d.Register("add_viewport", true, AddViewport);
            d.Register("set_viewport", true, SetViewport);
            d.Register("repair_layouts", true, RepairLayouts);
            d.Register(new ToolDef("plot_pdf", false, (ctx, p) => PlotPdf(ctx, p, host), noTransaction: true));
            d.Register(new ToolDef("list_plot_media", false, ListPlotMedia, noTransaction: true));
        }

        // ------------------------------------------------------------------ layouts

        internal static Layout FindLayout(Transaction tr, Database db, string name, OpenMode mode = OpenMode.ForRead)
        {
            var dict = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
            foreach (DBDictionaryEntry e in dict)
                if (e.Key.Equals(name, StringComparison.OrdinalIgnoreCase))
                    return (Layout)tr.GetObject(e.Value, mode);
            throw ToolException.Invalid($"Không có layout '{name}'. Gọi list_layouts để xem các layout.");
        }

        private static object ListLayouts(ToolContext ctx, Params p)
        {
            var dict = (DBDictionary)ctx.Tr.GetObject(ctx.Db.LayoutDictionaryId, OpenMode.ForRead);
            string current = LayoutManager.Current.CurrentLayout;
            var list = new List<object>();
            foreach (DBDictionaryEntry e in dict)
            {
                var lo = (Layout)ctx.Tr.GetObject(e.Value, OpenMode.ForRead);
                var btr = (BlockTableRecord)ctx.Tr.GetObject(lo.BlockTableRecordId, OpenMode.ForRead);
                int entities = btr.Cast<ObjectId>().Count();
                var viewports = lo.ModelType ? new List<SheetViewport>() : ReadViewports(ctx.Tr, lo);
                var row = new Dictionary<string, object>
                {
                    ["name"] = lo.LayoutName,
                    ["tab_order"] = lo.TabOrder,
                    ["current"] = lo.LayoutName.Equals(current, StringComparison.OrdinalIgnoreCase),
                    ["model"] = lo.ModelType,
                    ["device"] = lo.PlotConfigurationName,
                    ["media"] = lo.CanonicalMediaName,
                    ["viewports"] = SheetRules.ModelViewports(viewports),
                    ["entities"] = entities,
                };
                if (!lo.ModelType)
                {
                    PaperFacts(lo, row);
                    string problem = SheetProblem(ctx.Tr, lo);
                    if (problem != null) row["problem"] = problem;
                }
                list.Add(row);
            }
            return new Dictionary<string, object> { ["current"] = current, ["layouts"] = list.OrderBy(o => (int)((Dictionary<string, object>)o)["tab_order"]).ToList() };
        }

        public const string NoPrinter = "None";
        private const string LayoutNote = "The new sheet has no printer. End your reply with: \"Trang mới chưa gán máy in; bảo tớ khi cần in / xuất PDF. Tự in thì đặt Plot offset X, Y = 0.\"";

        /// <summary>
        /// Trang mới không gán máy in (FB-16): nếu không, bấm Plot là ra ngay hộp lưu PDF. Chỉ gán khi người dùng yêu cầu in và nói máy in.
        /// Khổ giấy chỉ đặt khi có media. Trả ghi chú khi không đặt được khổ.
        /// </summary>
        private static string SetUpSheet(Layout lo, string device, string media, bool copied)
        {
            var psv = PlotSettingsValidator.Current;
            // a copy keeps the paper where it lies under what is drawn on it; on a new sheet (0,0) is the corner of the paper
            var at = copied && lo.PlotPaperUnits != PlotPaperUnit.Inches ? Capture.Paper(lo) : null;
            psv.SetPlotConfigurationName(lo, device, null);
            psv.RefreshLists(lo);
            // sheet coordinates are mm for Claude; a new sheet of an inch template would put everything drawn on it far off the paper
            try { psv.SetPlotPaperUnits(lo, PlotPaperUnit.Millimeters); }
            catch (Autodesk.AutoCAD.Runtime.Exception ex) { Logger.Warn("sheet units not set to mm: " + ex.Message); }
            var list = psv.GetCanonicalMediaNameList(lo).Cast<string>().ToList();
            string match = media == null ? null : PaperMedia.Match(list, media);
            string note = media == null || match != null ? null : $"Paper size '{media}' is not available without a printer; the sheet keeps its default size. It can be chosen when printing.";
            // "(420.00_x_297.00_MM)" asks for a landscape page; without the size here the sheet keeps the turn of the template (FB-1)
            if (match != null) SetPage(lo, match, PaperMedia.SizeOf(media));
            else if (copied) return note;
            else if (Sideways(lo))
            {
                // the same page from a media that need not be turned
                var page = (w: lo.PlotPaperSize.Y, h: lo.PlotPaperSize.X);
                string same = PaperMedia.Match(list, page.w, page.h);
                if (same != null) SetPage(lo, same, page);
            }
            PaperTo(lo, at?.MinX ?? 0, at?.MinY ?? 0);
            return note;
        }

        private static bool Sideways(PlotSettings ps) => ps.PlotRotation == PlotRotation.Degrees090 || ps.PlotRotation == PlotRotation.Degrees270;

        /// <summary>The media, turned only when it lies the other way than the page wanted.</summary>
        private static void SetPage(PlotSettings ps, string media, (double w, double h)? wanted)
        {
            var psv = PlotSettingsValidator.Current;
            var units = ps.PlotPaperUnits;
            psv.SetCanonicalMediaName(ps, media);
            if (ps.PlotPaperUnits != units) psv.SetPlotPaperUnits(ps, units);
            Turn(ps, wanted);
        }

        private static void Turn(PlotSettings ps, (double w, double h)? wanted)
        {
            (double w, double h) got = (ps.PlotPaperSize.X, ps.PlotPaperSize.Y);   // the media as the device defines it, never turned
            if (got.w <= 0 || got.h <= 0) got = PaperMedia.SizeOf(ps.CanonicalMediaName) ?? got;
            var page = wanted ?? got;
            PlotSettingsValidator.Current.SetPlotRotation(ps, SheetRules.TurnFor(page.w, page.h, got.w, got.h) ? PlotRotation.Degrees090 : PlotRotation.Degrees000);
        }

        /// <summary>
        /// Moves the paper under the sheet so its lower left corner is at (x, y) mm, by the plot offset. A sheet without a printer
        /// has margins of 7.5 / 20 mm: a frame drawn from the corner of the paper stuck out at the top (FB-1). A turned page is
        /// left alone: which way its offset counts is not known for sure.
        /// </summary>
        private static bool PaperTo(PlotSettings ps, double x, double y)
        {
            if (ps.PlotRotation != PlotRotation.Degrees000) return false;
            var margin = OffsetFromEdge() ? Point2d.Origin : ps.PlotPaperMargins.MinPoint;
            var origin = new Point2d(-margin.X - x, -margin.Y - y);
            if (origin.IsEqualTo(ps.PlotOrigin)) return true;
            try { PlotSettingsValidator.Current.SetPlotOrigin(ps, origin); return true; }
            catch (Autodesk.AutoCAD.Runtime.Exception ex) { Logger.Warn("plot offset not set: " + ex.Message); return false; }
        }

        internal static bool OffsetFromEdge()
        {
            try { return Convert.ToInt32(AcApp.GetSystemVariable("PLOTOFFSET"), CultureInfo.InvariantCulture) == 1; }
            catch (Exception) { return false; }
        }

        private static object CreateLayout(ToolContext ctx, Params p, ITurnHost host)
        {
            string name = p.Str("name").Trim();
            ValidateSymbolName(name, "layout");
            var lm = LayoutManager.Current;
            string device = host.PrintAsked ? p.Str("device", null) : null, paperNote = null;
            bool copied = false;
            string problem;
            int viewports;
            var facts = new Dictionary<string, object>();
            using (ctx.Doc.LockDocument())
            {
                if (lm.LayoutExists(name)) throw ToolException.Invalid($"Đã có layout '{name}'.");
                var copyFrom = p.Str("copy_from", null);
                if (!string.IsNullOrEmpty(copyFrom))
                {
                    if (!lm.LayoutExists(copyFrom)) throw ToolException.Invalid($"Không có layout '{copyFrom}' (copy_from).");
                    lm.CopyLayout(copyFrom, name);
                    copied = true;
                }
                else lm.CreateLayout(name);
                // chép từ trang có sẵn: giữ thiết lập in của trang đó
                if (!copied || p.Has("media") || device != null)
                {
                    using (var tr = ctx.Doc.TransactionManager.StartTransaction())
                    {
                        var lo = FindLayout(tr, ctx.Db, name, OpenMode.ForWrite);
                        paperNote = SetUpSheet(lo, device ?? NoPrinter, p.Str("media", null), copied);
                        tr.Commit();
                    }
                }
                // before anything is put on it, and before it is opened: the sheet's own paper view (FB-1, blank sheets)
                using (var tr = ctx.Doc.TransactionManager.StartTransaction())
                {
                    var lo = FindLayout(tr, ctx.Db, name, OpenMode.ForWrite);
                    EnsurePaperView(tr, ctx.Db, lo);
                    viewports = SheetRules.ModelViewports(ReadViewports(tr, lo));
                    problem = SheetProblem(tr, lo);   // a copy brings the problems of its original along
                    PaperFacts(lo, facts);
                    tr.Commit();
                }
                if (p.Bool("activate", false))
                    using (new NoAutoViewport()) lm.CurrentLayout = name;
            }
            var r = new Dictionary<string, object> { ["name"] = name, ["created"] = true, ["viewports"] = viewports };
            foreach (var f in facts) r[f.Key] = f.Value;
            if (problem != null) r["problem"] = problem;
            if (device == null && !(copied && !p.Has("media"))) r["note"] = LayoutNote;
            if (paperNote != null) r["paper_note"] = paperNote;
            if (device == null && p.Has("device"))
                r["device_note"] = "device was not used: the user has not asked to print, so the sheet has no printer and its paper is the closest size AutoCAD offers without one. plot_pdf takes device and media when it is time to print.";
            return r;
        }

        private static object SetCurrentLayout(ToolContext ctx, Params p)
        {
            string name = p.Str("name").Trim();
            var lm = LayoutManager.Current;
            if (!name.Equals("Model", StringComparison.OrdinalIgnoreCase) && !lm.LayoutExists(name))
                throw ToolException.Invalid($"Không có layout '{name}'. Gọi list_layouts.");
            using (ctx.Doc.LockDocument()) lm.CurrentLayout = name.Equals("model", StringComparison.OrdinalIgnoreCase) ? "Model" : name;
            return new Dictionary<string, object> { ["current"] = lm.CurrentLayout };
        }

        private static object DeleteLayout(ToolContext ctx, Params p)
        {
            string name = p.Str("name").Trim();
            if (name.Equals("Model", StringComparison.OrdinalIgnoreCase)) throw ToolException.Invalid("Không xóa được layout Model.");
            var lm = LayoutManager.Current;
            if (!lm.LayoutExists(name)) throw ToolException.Invalid($"Không có layout '{name}'.");
            using (ctx.Doc.LockDocument()) lm.DeleteLayout(name);
            return new Dictionary<string, object> { ["deleted"] = name };
        }

        // ------------------------------------------------------------------ viewports

        /// <summary>"1:100", "1/100", 100 (denominator) or 0.01 (factor) → paper/model factor.</summary>
        internal static double ParseScale(object v, string param = "scale")
        {
            if (v is double d)
            {
                if (d <= 0) throw ToolException.Invalid($"'{param}' phải > 0.");
                return d >= 1 ? 1.0 / d : d;
            }
            if (v is string s)
            {
                var t = s.Trim().Replace(" ", "");
                var parts = t.Split(':', '/');
                if (parts.Length == 2
                    && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var a)
                    && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var b) && a > 0 && b > 0)
                    return a / b;
                if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) return ParseScale(n, param);
            }
            throw ToolException.Invalid($"'{param}' phải là tỷ lệ như \"1:100\" (hoặc 100, hoặc 0.01).");
        }

        private static object AddViewport(ToolContext ctx, Params p)
        {
            string layout = p.Str("layout").Trim();
            if (layout.Equals("Model", StringComparison.OrdinalIgnoreCase)) throw ToolException.Invalid("add_viewport: viewport đặt trên layout giấy, không đặt trong Model.");
            var space = ctx.SpaceFor(layout);
            double[] center;
            double w, h;
            if (p.Has("corner1"))
            {
                var c1 = p.Point("corner1");
                var c2 = p.Point("corner2");
                center = new[] { (c1[0] + c2[0]) / 2, (c1[1] + c2[1]) / 2, 0 };
                w = Math.Abs(c2[0] - c1[0]);
                h = Math.Abs(c2[1] - c1[1]);
            }
            else
            {
                center = p.Point("center");
                w = p.Positive("width");
                h = p.Positive("height");
            }
            var lo = (Layout)ctx.Tr.GetObject(space.LayoutId, OpenMode.ForRead);
            EnsurePaperView(ctx.Tr, ctx.Db, lo);   // without it AutoCAD takes this viewport for the paper and shows a blank sheet
            var vp = new Viewport();
            vp.SetDatabaseDefaults(ctx.Db);
            vp.CenterPoint = Acad.P3(center);
            vp.Width = w;
            vp.Height = h;
            Acad.ApplyCommon(ctx, vp, p);
            var id = space.AppendEntity(vp);
            ctx.Tr.AddNewlyCreatedDBObject(vp, true);
            ApplyViewportSettings(ctx, vp, p);
            try { vp.On = true; } catch (Autodesk.AutoCAD.Runtime.Exception) { /* turned on when the layout is first displayed */ }
            var r = Acad.Handles(id);
            r["scale"] = $"1:{Acad.R(1 / vp.CustomScale)}";
            r["model_area_mm"] = new List<object> { Acad.R(w / vp.CustomScale), Acad.R(h / vp.CustomScale) };
            string problem = SheetRules.Judge(ReadViewports(ctx.Tr, lo)) == SheetRules.NoPaperView ? SheetRules.Explain(SheetRules.NoPaperView) : null;
            if (problem != null) r["sheet_problem"] = problem;
            ctx.NewViewports.Add((lo.LayoutName, id, r));   // checked to be on after the commit
            return r;
        }

        private static void ApplyViewportSettings(ToolContext ctx, Viewport vp, Params p)
        {
            if (p.Has("view_center"))
            {
                var vc = p.Point("view_center");
                vp.ViewDirection = Vector3d.ZAxis;
                vp.ViewTarget = Point3d.Origin;
                vp.ViewCenter = new Point2d(vc[0], vc[1]);
            }
            if (p.Has("scale")) vp.CustomScale = ParseScale(p.Get("scale"));
            var locked = p.BoolOpt("locked");
            if (locked.HasValue) vp.Locked = locked.Value;
            var freeze = p.StringsOpt("freeze_layers");
            if (freeze != null && freeze.Count > 0)
                vp.FreezeLayersInViewport(freeze.Select(n => Acad.LayerId(ctx, n)).ToList().GetEnumerator());
            var thaw = p.StringsOpt("thaw_layers");
            if (thaw != null && thaw.Count > 0)
                vp.ThawLayersInViewport(thaw.Select(n => Acad.LayerId(ctx, n)).ToList().GetEnumerator());
        }

        private static object SetViewport(ToolContext ctx, Params p)
        {
            var h = p.Handle("handle");
            var e = Acad.GetEntity(ctx, h, true);
            if (!(e is Viewport vp)) throw ToolException.Invalid($"{h} là {Acad.TypeName(e)}, không phải viewport.");
            ApplyViewportSettings(ctx, vp, p);
            if (p.Has("width")) vp.Width = p.Positive("width");
            if (p.Has("height")) vp.Height = p.Positive("height");
            if (p.Has("center")) vp.CenterPoint = Acad.P3(p.Point("center"));
            var r = Acad.Handles(vp.ObjectId);
            r["scale"] = $"1:{Acad.R(1 / vp.CustomScale)}";
            return r;
        }

        // ------------------------------------------------------------------ plotting

        private static object ListPlotMedia(ToolContext ctx, Params p)
        {
            string device = p.Str("device", DefaultPdfDevice);
            var psv = PlotSettingsValidator.Current;
            using (var ps = new PlotSettings(true))
            {
                psv.SetPlotConfigurationName(ps, device, null);
                psv.RefreshLists(ps);
                var media = psv.GetCanonicalMediaNameList(ps).Cast<string>().ToList();
                string filter = p.Str("filter", null);
                var items = media
                    .Where(m => string.IsNullOrEmpty(filter) || m.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 || psv.GetLocaleMediaName(ps, m).IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    .Take(200)
                    .Select(m => (object)new Dictionary<string, object> { ["canonical"] = m, ["name"] = psv.GetLocaleMediaName(ps, m) })
                    .ToList();
                return new Dictionary<string, object>
                {
                    ["device"] = device,
                    ["media"] = items,
                    ["plot_styles"] = psv.GetPlotStyleSheetList().Cast<object>().ToList(),
                    ["devices"] = psv.GetPlotDeviceList().Cast<object>().ToList(),
                };
            }
        }

        private static object PlotPdf(ToolContext ctx, Params p, ITurnHost host)
        {
            if (!host.PrintAsked)
                throw ToolException.Invalid("plot_pdf: người dùng chưa yêu cầu in / xuất PDF nên không in. Nếu thấy cần, gọi request_confirmation (text ghi rõ: xuất PDF trang nào, lưu ở đâu) rồi kết thúc lượt; người dùng đồng ý mới in.");
            if (PlotFactory.ProcessPlotState != ProcessPlotState.NotPlotting)
                throw new ToolException(ErrorCodes.AcadError, "AutoCAD đang in. Chờ in xong rồi thử lại.");
            var lm = LayoutManager.Current;
            string layout = p.Str("layout", lm.CurrentLayout);
            if (!layout.Equals("Model", StringComparison.OrdinalIgnoreCase) && !lm.LayoutExists(layout))
                throw ToolException.Invalid($"Không có layout '{layout}'. Gọi list_layouts.");

            string output = p.Str("output", null);
            if (string.IsNullOrEmpty(output))
            {
                string dir = SafeString(() => Path.GetDirectoryName(ctx.Doc.Name));
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) dir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                output = Path.Combine(dir, Path.GetFileNameWithoutExtension(ctx.Doc.Name) + "-" + layout + ".pdf");
            }
            if (!output.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) throw ToolException.Invalid("plot_pdf: 'output' phải kết thúc bằng .pdf.");
            var outDir = Path.GetDirectoryName(Path.GetFullPath(output));
            if (!Directory.Exists(outDir)) throw ToolException.Invalid($"plot_pdf: không có thư mục '{outDir}'.");

            string device = p.Str("device", DefaultPdfDevice);
            string media = p.Str("media", null);
            string styleSheet = p.Str("plot_style", "monochrome.ctb");
            string area = p.Str("area", layout.Equals("Model", StringComparison.OrdinalIgnoreCase) ? "extents" : "layout").ToLowerInvariant();
            string scaleText = p.Get("scale") is double sn ? sn.ToString(CultureInfo.InvariantCulture) : p.Str("scale", "fit");

            string step = "đặt máy in và khổ giấy";   // FB-13: lỗi in phải nói hỏng ở đâu
            // FB-13: một trang mất khoảng 28 giây dù bản vẽ gần trống; log chỉ ra bước nào giữ
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var times = new List<string>();
            long last = 0;
            void Lap(string what) { long now = clock.ElapsedMilliseconds; times.Add($"{what} {now - last}"); last = now; }
            double pageW = 0, pageH = 0;
            string problem = null;
            string previousLayout = lm.CurrentLayout;
            object oldBackground = AcApp.GetSystemVariable("BACKGROUNDPLOT");
            using (ctx.Doc.LockDocument())
            {
                try
                {
                    AcApp.SetSystemVariable("BACKGROUNDPLOT", (short)0);
                    if (!previousLayout.Equals(layout, StringComparison.OrdinalIgnoreCase)) lm.CurrentLayout = layout;
                    Lap("switch tab");
                    using (var tr = ctx.Doc.TransactionManager.StartTransaction())
                    {
                        var lo = FindLayout(tr, ctx.Db, layout);
                        using (var ps = new PlotSettings(lo.ModelType))
                        {
                            ps.CopyFrom(lo);
                            var psv = PlotSettingsValidator.Current;
                            // không nói khổ giấy: in đúng khổ của trang (trang A1 không gán máy in vẫn ra A1), không biết khổ thì A3
                            var tab = lo.ModelType ? null : Capture.Paper(lo);
                            double mm = lo.PlotPaperUnits == PlotPaperUnit.Inches ? 25.4 : 1;
                            var page = SheetRules.PageFor(tab.HasValue ? (tab.Value.Width * mm, tab.Value.Height * mm) : ((double, double)?)null, PaperMedia.SizeOf(media),
                                p.Has("landscape") ? p.Bool("landscape", true) : (bool?)null, PaperMedia.SizeOf(DefaultPdfMedia).Value);
                            psv.SetPlotConfigurationName(ps, device, null);
                            psv.RefreshLists(ps);
                            media = media ?? PaperMedia.Match(psv.GetCanonicalMediaNameList(ps).Cast<string>(), page.w, page.h) ?? DefaultPdfMedia;
                            psv.SetPlotConfigurationName(ps, device, media);
                            psv.SetPlotPaperUnits(ps, PlotPaperUnit.Millimeters);
                            psv.RefreshLists(ps);
                            Turn(ps, page);
                            // the sheet's own printer and paper: AutoCAD prints it as set up. Any other has other margins, which would move
                            // the sheet on the paper: then the paper seen on the tab is what goes on the page.
                            bool own = ps.PlotConfigurationName.Equals(lo.PlotConfigurationName, StringComparison.OrdinalIgnoreCase)
                                && ps.CanonicalMediaName.Equals(lo.CanonicalMediaName, StringComparison.OrdinalIgnoreCase) && Sideways(ps) == Sideways(lo);
                            if (own) psv.SetPlotRotation(ps, lo.PlotRotation);
                            else if (!lo.ModelType) PaperOffsetOff(ps);
                            bool paperWindow = area == "layout" && tab.HasValue && !own;
                            // in "theo trang": AutoCAD không nhận canh giữa và co vừa giấy (InvalidInput), trang vốn đã nằm đúng 1:1 trên giấy (FB-13)
                            bool byLayout = area == "layout" && !paperWindow;
                            if (byLayout && own && lo.PlotPaperUnits != ps.PlotPaperUnits) psv.SetPlotPaperUnits(ps, lo.PlotPaperUnits);
                            step = "đặt vùng in";
                            switch (area)
                            {
                                case "layout" when paperWindow:
                                    psv.SetPlotWindowArea(ps, new Extents2d(tab.Value.MinX, tab.Value.MinY, tab.Value.MaxX, tab.Value.MaxY));
                                    psv.SetPlotType(ps, Autodesk.AutoCAD.DatabaseServices.PlotType.Window);
                                    break;
                                case "layout": psv.SetPlotType(ps, Autodesk.AutoCAD.DatabaseServices.PlotType.Layout); break;
                                case "extents": psv.SetPlotType(ps, Autodesk.AutoCAD.DatabaseServices.PlotType.Extents); break;
                                case "display": psv.SetPlotType(ps, Autodesk.AutoCAD.DatabaseServices.PlotType.Display); break;
                                case "window":
                                    var w1 = p.Point("window_p1");
                                    var w2 = p.Point("window_p2");
                                    psv.SetPlotWindowArea(ps, new Extents2d(Math.Min(w1[0], w2[0]), Math.Min(w1[1], w2[1]), Math.Max(w1[0], w2[0]), Math.Max(w1[1], w2[1])));
                                    psv.SetPlotType(ps, Autodesk.AutoCAD.DatabaseServices.PlotType.Window);
                                    break;
                                default: throw ToolException.Invalid("plot_pdf: area phải là layout, extents, display hoặc window.");
                            }
                            step = "đặt tỷ lệ in";
                            if (scaleText.Equals("fit", StringComparison.OrdinalIgnoreCase))
                            {
                                psv.SetUseStandardScale(ps, true);
                                psv.SetStdScaleType(ps, byLayout ? StdScaleType.StdScale1To1 : StdScaleType.ScaleToFit);
                            }
                            else
                            {
                                double f = ParseScale(scaleText);
                                psv.SetUseStandardScale(ps, false);
                                psv.SetCustomPrintScale(ps, new CustomScale(1, 1 / f));
                            }
                            if (!byLayout) psv.SetPlotCentered(ps, p.Bool("center", true));
                            try { psv.SetCurrentStyleSheet(ps, styleSheet); }
                            catch (Autodesk.AutoCAD.Runtime.Exception) { throw ToolException.Invalid($"plot_pdf: không thấy bảng nét in '{styleSheet}'. Dùng list_plot_media để xem các file .ctb/.stb hiện có."); }
                            step = "in ra file";
                            Lap("printer and page");
                            pageW = Math.Round(page.w); pageH = Math.Round(page.h);
                            if (!lo.ModelType) problem = SheetProblem(tr, lo);

                            var pi = new PlotInfo { Layout = lo.ObjectId, OverrideSettings = ps };
                            var piv = new PlotInfoValidator { MediaMatchingPolicy = MatchingPolicy.MatchEnabled };
                            piv.Validate(pi);
                            Lap("validate");

                            using (var pe = PlotFactory.CreatePublishEngine())
                            using (var ppi = new PlotPageInfo())
                            {
                                Lap("engine");
                                pe.BeginPlot(null, null);
                                Lap("begin plot");
                                pe.BeginDocument(pi, ctx.Doc.Name, null, 1, true, output);
                                Lap("begin document");
                                pe.BeginPage(ppi, pi, true, null);
                                Lap("begin page");
                                pe.BeginGenerateGraphics(null);
                                pe.EndGenerateGraphics(null);
                                Lap("graphics");
                                pe.EndPage(null);
                                Lap("end page");
                                pe.EndDocument(null);
                                Lap("end document");
                                pe.EndPlot(null);
                                Lap("end plot");
                            }
                            Lap("close engine");
                        }
                        tr.Commit();
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception ex)
                {
                    Logger.Error("plot_pdf: " + step, ex);
                    throw new ToolException(ErrorCodes.AcadError, $"plot_pdf: AutoCAD không in được trang '{layout}' ({ex.ErrorStatus}, bước: {step}). Không phải lỗi hình vẽ. Thử một lần với \"area\": \"extents\"; vẫn lỗi thì báo người dùng.");
                }
                finally
                {
                    Lap("rest");
                    Logger.Info($"plot_pdf '{layout}' on {device}: {clock.ElapsedMilliseconds} ms ({string.Join(", ", times)})");
                    try { AcApp.SetSystemVariable("BACKGROUNDPLOT", oldBackground); } catch { }
                    try { if (!lm.CurrentLayout.Equals(previousLayout, StringComparison.OrdinalIgnoreCase)) lm.CurrentLayout = previousLayout; } catch { }
                }
            }
            var r = new Dictionary<string, object>
            {
                ["output"] = output,
                ["exists"] = File.Exists(output),
                ["layout"] = layout,
                ["media"] = media,
                ["page_mm"] = new List<object> { pageW, pageH },
                ["scale"] = scaleText,
            };
            if (problem != null) r["problem"] = problem;   // the PDF shows it too
            return r;
        }

        private static void PaperOffsetOff(PlotSettings ps)
        {
            try { if (!ps.PlotOrigin.IsEqualTo(Point2d.Origin)) PlotSettingsValidator.Current.SetPlotOrigin(ps, Point2d.Origin); }
            catch (Autodesk.AutoCAD.Runtime.Exception ex) { Logger.Warn("plot offset not cleared: " + ex.Message); }
        }
    }
}
