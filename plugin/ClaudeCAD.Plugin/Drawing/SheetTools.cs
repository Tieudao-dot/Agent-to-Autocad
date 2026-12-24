using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ClaudeCAD.Plugin.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>
    /// FB-1 (0.9.18): sheets made by the chat must not be blank. Every sheet gets its paper view before anything else
    /// (<see cref="SheetRules"/>), viewports are checked to be switched on, and sheets already damaged can be repaired.
    /// </summary>
    public static partial class DrawingService
    {
        /// <summary>Viewports of a sheet in the order the sheet holds them (the first one is the paper view).</summary>
        private static List<ObjectId> ViewportIds(BlockTableRecord sheet)
        {
            var ids = new List<ObjectId>();
            foreach (ObjectId id in sheet)
                if (id.ObjectClass.DxfName == "VIEWPORT") ids.Add(id);
            return ids;
        }

        internal static SheetViewport ReadViewport(Viewport v) => new SheetViewport
        {
            Handle = v.Handle.ToString(),
            CenterX = v.CenterPoint.X, CenterY = v.CenterPoint.Y, Width = v.Width, Height = v.Height,
            ViewCenterX = v.ViewCenter.X, ViewCenterY = v.ViewCenter.Y, ViewHeight = v.ViewHeight,
            On = v.On, Number = v.Number,
        };

        internal static List<SheetViewport> ReadViewports(Transaction tr, Layout lo)
        {
            var sheet = (BlockTableRecord)tr.GetObject(lo.BlockTableRecordId, OpenMode.ForRead);
            return ViewportIds(sheet).Select(id => ReadViewport((Viewport)tr.GetObject(id, OpenMode.ForRead))).ToList();
        }

        /// <summary>
        /// Gives a sheet nobody has opened yet its paper view, so the next viewport is a view of the model. Works inside the
        /// caller's transaction, without switching tabs.
        /// </summary>
        private static void EnsurePaperView(Transaction tr, Database db, Layout lo)
        {
            if (lo.ModelType) return;
            var sheet = (BlockTableRecord)tr.GetObject(lo.BlockTableRecordId, OpenMode.ForRead);
            if (ViewportIds(sheet).Count > 0) return;
            if (!lo.IsWriteEnabled) lo.UpgradeOpen();
            try { lo.Initialize(); }
            catch (Exception ex) { Logger.Warn($"sheet '{lo.LayoutName}': Initialize failed: {ex.Message}"); }
            if (ViewportIds(sheet).Count > 0) return;

            // the first viewport of a sheet is its paper view, whoever made it
            if (!sheet.IsWriteEnabled) sheet.UpgradeOpen();
            var vp = new Viewport();
            vp.SetDatabaseDefaults(db);
            sheet.AppendEntity(vp);
            tr.AddNewlyCreatedDBObject(vp, true);
            SetPaperView(vp, lo, db);
            Logger.Info($"sheet '{lo.LayoutName}': paper view made by hand");
        }

        private static void SetPaperView(Viewport vp, Layout lo, Database db)
        {
            double unit = lo.PlotPaperUnits == PlotPaperUnit.Inches ? 1 / 25.4 : 1;   // PlotPaperSize is always in mm
            double w = lo.PlotPaperSize.X * unit, h = lo.PlotPaperSize.Y * unit;
            if (lo.PlotRotation == PlotRotation.Degrees090 || lo.PlotRotation == PlotRotation.Degrees270) { var t = w; w = h; h = t; }
            if (w <= 0 || h <= 0) { w = 420 * unit; h = 297 * unit; }
            vp.Locked = false;
            vp.LayerId = db.LayerZero;
            vp.CenterPoint = new Point3d(w / 2, h / 2, 0);
            vp.Width = w * 1.1;
            vp.Height = h * 1.1;
            vp.ViewDirection = Vector3d.ZAxis;
            vp.ViewTarget = Point3d.Origin;
            vp.TwistAngle = 0;
            vp.ViewCenter = new Point2d(w / 2, h / 2);
            vp.ViewHeight = h * 1.1;
        }

        /// <summary>AutoCAD adds a viewport of its own to a sheet opened for the first time (LAYOUTCREATEVIEWPORT); not on our sheets.</summary>
        private sealed class NoAutoViewport : IDisposable
        {
            private const string Name = "LAYOUTCREATEVIEWPORT";
            private readonly object _old;

            public NoAutoViewport()
            {
                try
                {
                    _old = AcApp.GetSystemVariable(Name);
                    AcApp.SetSystemVariable(Name, (short)0);
                }
                catch (Exception ex) { _old = null; Logger.Warn(Name + " not set: " + ex.Message); }
            }

            public void Dispose()
            {
                if (_old == null) return;
                try { AcApp.SetSystemVariable(Name, _old); } catch (Exception ex) { Logger.Warn(Name + " not restored: " + ex.Message); }
            }
        }

        /// <summary>Opens a tab and returns to the one the user was on, whatever happens.</summary>
        private static void VisitLayouts(IEnumerable<string> names, Action<string> visit)
        {
            var lm = LayoutManager.Current;
            string before = lm.CurrentLayout;
            using (new NoAutoViewport())
            {
                try
                {
                    foreach (var name in names)
                    {
                        if (!lm.CurrentLayout.Equals(name, StringComparison.OrdinalIgnoreCase)) lm.CurrentLayout = name;
                        visit(name);
                    }
                }
                finally
                {
                    try { if (!lm.CurrentLayout.Equals(before, StringComparison.OrdinalIgnoreCase)) lm.CurrentLayout = before; }
                    catch (Exception ex) { Logger.Warn($"tab '{before}' not restored: {ex.Message}"); }
                }
            }
        }

        private const string StillOff = "The viewport could not be switched on; the sheet will show an empty frame there. Tell the user to open that tab once and check it.";

        /// <summary>
        /// Switches on viewports that stayed off because their sheet was not on screen: opens each sheet once, after the
        /// transaction of the call. result → "on", for Claude. Nothing to do (no tab switch) when all of them are on.
        /// </summary>
        internal static void SwitchOnViewports(Document doc, List<(string layout, ObjectId id, Dictionary<string, object> result)> added)
        {
            var off = new List<(string layout, ObjectId id, Dictionary<string, object> result)>();
            using (var tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var a in added)
                {
                    if (a.id.IsNull || a.id.IsErased) continue;
                    if (tr.GetObject(a.id, OpenMode.ForRead) is Viewport v && !v.On) off.Add(a);
                }
                tr.Commit();
            }
            if (off.Count == 0) return;
            // tabs belong to the drawing on screen: another one cannot be opened here without disturbing the user
            if (AcApp.DocumentManager.MdiActiveDocument != doc)
            {
                foreach (var a in off) { a.result["on"] = false; a.result["viewport_note"] = StillOff; }
                return;
            }
            try
            {
                VisitLayouts(off.Select(a => a.layout).Distinct(StringComparer.OrdinalIgnoreCase).ToList(), name =>
                {
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        foreach (var a in off.Where(x => x.layout.Equals(name, StringComparison.OrdinalIgnoreCase)))
                        {
                            var v = (Viewport)tr.GetObject(a.id, OpenMode.ForWrite);
                            if (!v.On) v.On = true;
                        }
                        tr.Commit();
                    }
                });
            }
            catch (Exception ex) { Logger.Warn("viewports not switched on: " + ex.Message); }
            using (var tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var a in off)
                {
                    bool on = tr.GetObject(a.id, OpenMode.ForRead) is Viewport v && v.On;
                    a.result["on"] = on;
                    if (!on) a.result["viewport_note"] = StillOff;
                }
                tr.Commit();
            }
        }

        /// <summary>Sheets that would show blank or with an empty frame: layout → verdict of <see cref="SheetRules"/>.</summary>
        internal static List<KeyValuePair<string, string>> SheetProblems(Database db)
        {
            var bad = new List<KeyValuePair<string, string>>();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var dict = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
                foreach (DBDictionaryEntry e in dict)
                {
                    var lo = (Layout)tr.GetObject(e.Value, OpenMode.ForRead);
                    if (lo.ModelType) continue;
                    string verdict = SheetRules.Judge(ReadViewports(tr, lo), Capture.Paper(lo));
                    if (SheetRules.Explain(verdict) != null) bad.Add(new KeyValuePair<string, string>(lo.LayoutName, verdict));
                }
                tr.Commit();
            }
            return bad;
        }

        /// <summary>
        /// Repairs sheets that are blank because their first viewport looks at the model: that viewport becomes the paper view
        /// AutoCAD takes it for, and a copy of it shows the model again. Viewports that are off are switched on, a tab that opens far
        /// from the paper gets its view back.
        /// </summary>
        private static object RepairLayouts(ToolContext ctx, Params p)
        {
            var only = p.StringsOpt("names");
            var done = new List<object>();
            var dict = (DBDictionary)ctx.Tr.GetObject(ctx.Db.LayoutDictionaryId, OpenMode.ForRead);
            if (only != null)
                foreach (var n in only)
                    if (!dict.Contains(n)) throw ToolException.Invalid($"Không có layout '{n}'. Gọi list_layouts.");
            foreach (DBDictionaryEntry e in dict)
            {
                if (only != null && !only.Any(n => n.Equals(e.Key, StringComparison.OrdinalIgnoreCase))) continue;
                var lo = (Layout)ctx.Tr.GetObject(e.Value, OpenMode.ForRead);
                if (lo.ModelType) continue;
                var paper = Capture.Paper(lo);
                var before = ReadViewports(ctx.Tr, lo);
                string verdict = SheetRules.Judge(before, paper);
                if (SheetRules.Explain(verdict) == null) continue;
                var sheet = (BlockTableRecord)ctx.Tr.GetObject(lo.BlockTableRecordId, OpenMode.ForWrite);
                var ids = ViewportIds(sheet);
                var row = new Dictionary<string, object> { ["name"] = lo.LayoutName, ["problem"] = verdict };
                if (verdict == SheetRules.NoPaperView)
                {
                    var first = (Viewport)ctx.Tr.GetObject(ids[0], OpenMode.ForWrite);
                    var copy = (Viewport)first.Clone();
                    var copyId = sheet.AppendEntity(copy);
                    ctx.Tr.AddNewlyCreatedDBObject(copy, true);
                    var frozen = first.GetFrozenLayers();
                    if (frozen != null && frozen.Count > 0) copy.FreezeLayersInViewport(frozen.Cast<ObjectId>().ToList().GetEnumerator());
                    SetPaperView(first, lo, ctx.Db);
                    ids[0] = copyId;
                    row["new_viewport"] = copyId.Handle.ToString();
                }
                else
                {
                    if (paper.HasValue && SheetRules.LooksAway(before[0], paper.Value)) SetPaperView((Viewport)ctx.Tr.GetObject(ids[0], OpenMode.ForWrite), lo, ctx.Db);
                    ids.RemoveAt(0);
                }
                foreach (var id in ids) ctx.NewViewports.Add((lo.LayoutName, id, row));
                done.Add(row);
            }
            var r = new Dictionary<string, object> { ["repaired"] = done };
            r["note"] = done.Count == 0
                ? "No sheet needed a repair. A sheet that is still blank has no viewport of the model (list_layouts: viewports 0) or its viewport looks at an empty area: check with capture_view {\"layout\": name}."
                : "Look at each repaired sheet with capture_view {\"layout\": name} before telling the user it is fixed.";
            return r;
        }

        /// <summary>
        /// For CLAUDECHATSELFTEST: makes a sheet the way the chat does, puts a viewport on it without opening it, checks both and
        /// takes the picture; then damages a sheet as 0.9.18 did and repairs it. The sheets are deleted again.
        /// </summary>
        internal static (bool ok, string detail, byte[] png) SheetSelfTest(Document doc, string name)
        {
            string broken = name + "-HONG";
            var lm = LayoutManager.Current;
            var added = new List<(string layout, ObjectId id, Dictionary<string, object> result)>();

            ObjectId Put(Transaction tr, string layout, bool paperView)
            {
                var lo = FindLayout(tr, doc.Database, layout, OpenMode.ForWrite);
                if (paperView) EnsurePaperView(tr, doc.Database, lo);
                var sheet = (BlockTableRecord)tr.GetObject(lo.BlockTableRecordId, OpenMode.ForWrite);
                var vp = new Viewport();
                vp.SetDatabaseDefaults(doc.Database);
                vp.CenterPoint = new Point3d(150, 100, 0);
                vp.Width = 200;
                vp.Height = 150;
                var id = sheet.AppendEntity(vp);
                tr.AddNewlyCreatedDBObject(vp, true);
                vp.ViewTarget = Point3d.Origin;
                vp.ViewCenter = new Point2d(2500, 1500);
                vp.CustomScale = 1.0 / 40;
                try { vp.On = true; } catch (Autodesk.AutoCAD.Runtime.Exception) { }
                return id;
            }

            string State(string layout, out string verdict, out int count)
            {
                using (var tr = doc.TransactionManager.StartOpenCloseTransaction())
                {
                    var all = ReadViewports(tr, FindLayout(tr, doc.Database, layout));
                    verdict = SheetRules.Judge(all);
                    count = SheetRules.ModelViewports(all);
                    tr.Commit();
                    return $"{verdict}, {count} khung nhìn, {all.Count(v => v.On)}/{all.Count} bật";
                }
            }

            using (doc.LockDocument())
            {
                try
                {
                    lm.CreateLayout(name);
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        added.Add((name, Put(tr, name, true), new Dictionary<string, object>()));
                        tr.Commit();
                    }
                    SwitchOnViewports(doc, added);
                    string made = State(name, out var v1, out int n1);
                    var shot = Capture.RenderSheet(doc, name, null, 800);

                    lm.CreateLayout(broken);
                    using (var tr = doc.TransactionManager.StartTransaction()) { Put(tr, broken, false); tr.Commit(); }
                    string bad = State(broken, out var v2, out _);
                    var ctxDone = new List<(string, ObjectId, Dictionary<string, object>)>();
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        var ctx = new ToolContext(doc, tr, true, null);
                        RepairLayouts(ctx, new Params("repair_layouts", new Dictionary<string, object> { ["names"] = new List<object> { broken } }));
                        tr.Commit();
                        ctxDone.AddRange(ctx.NewViewports);
                    }
                    SwitchOnViewports(doc, ctxDone);
                    string mended = State(broken, out var v3, out int n3);
                    // v2 only tells how this AutoCAD treats a sheet made the 0.9.18 way ("ok" = it adds the paper view itself)
                    bool ok = v1 == SheetRules.Ok && n1 == 1 && v3 == SheetRules.Ok && n3 == 1 && shot.Png.Length > 500;
                    return (ok, $"tờ mới: {made}; tờ làm theo cách cũ: {bad}{(v2 == SheetRules.Ok ? " (AutoCAD này tự thêm)" : "")}; sau khi sửa: {mended}; ảnh {shot.Width}×{shot.Height}", shot.Png);
                }
                finally
                {
                    foreach (var n in new[] { name, broken })
                        try { if (lm.LayoutExists(n)) lm.DeleteLayout(n); } catch (Exception ex) { Logger.Warn($"self-test sheet '{n}' not deleted: {ex.Message}"); }
                }
            }
        }
    }
}
