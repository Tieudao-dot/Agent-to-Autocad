using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>
    /// Temporarily turns undo recording off, so palette-side view changes (Xem kết quả,
    /// handle links) do not push an undo step between the chat turn and "Hoàn tác lượt này".
    /// </summary>
    internal sealed class UndoSuppressor : IDisposable
    {
        private readonly Database _db;
        private readonly bool _active;

        public UndoSuppressor(Database db, bool active)
        {
            _db = db;
            _active = active;
            if (_active) _db.DisableUndoRecording(true);
        }

        public void Dispose()
        {
            if (_active) _db.DisableUndoRecording(false);
        }
    }

    /// <summary>Spec §7.7 — view and document.</summary>
    public static partial class DrawingService
    {
        private static void RegisterView(ToolDispatcher d, ITurnHost host)
        {
            d.Register(new ToolDef("zoom_extents", true, ZoomExtents, noTransaction: true));
            d.Register(new ToolDef("zoom_window", true, ZoomWindowTool, noTransaction: true));
            d.Register(new ToolDef("regen", false, (ctx, p) => { RegenQueue.Request(ctx.Doc); return new Dictionary<string, object> { ["ok"] = true }; }, noTransaction: true));
            d.Register(new ToolDef("save_drawing", false, SaveDrawing, noTransaction: true));
            d.Register(new ToolDef("purge_unused", true, PurgeUnused, batchForbidden: true));
            d.Register(new ToolDef("undo_last_turn", false, (ctx, p) => UndoLastTurn(ctx, p, host), noTransaction: true));
        }

        /// <summary>Sets the current view to a WCS window (plan view assumed, like ZOOM W).</summary>
        // Claude's zooms are not in the turn's undo group (v0.9.4): they must not push an undo step either, or the
        // U queued by undo_last_turn would revert the zoom instead of the previous turn
        private static void ZoomTo(ToolContext ctx, Point3d min, Point3d max, double margin) => ZoomTo(ctx.Doc, min, max, margin, recordUndo: false);

        /// <summary>Shared with the palette (Xem kết quả / handle links).</summary>
        internal static void ZoomTo(Document doc, Point3d min, Point3d max, double margin, bool recordUndo = true)
        {
            var ed = doc.Editor;
            using (doc.LockDocument())
            using (new UndoSuppressor(doc.Database, !recordUndo))
            using (var view = ed.GetCurrentView())
            {
                var wcs2dcs = (Matrix3d.Rotation(-view.ViewTwist, view.ViewDirection, view.Target)
                    * Matrix3d.Displacement(view.Target - Point3d.Origin)
                    * Matrix3d.PlaneToWorld(view.ViewDirection)).Inverse();
                var ext = new Extents3d(min, max);
                ext.TransformBy(wcs2dcs);
                double w = Math.Max(ext.MaxPoint.X - ext.MinPoint.X, 1) * margin;
                double h = Math.Max(ext.MaxPoint.Y - ext.MinPoint.Y, 1) * margin;
                view.CenterPoint = new Point2d((ext.MinPoint.X + ext.MaxPoint.X) / 2, (ext.MinPoint.Y + ext.MaxPoint.Y) / 2);
                // keep the window's aspect ratio inside the viewport
                double ratio = view.Width / Math.Max(view.Height, 1e-9);
                if (w / h > ratio) { view.Width = w; view.Height = w / ratio; }
                else { view.Height = h; view.Width = h * ratio; }
                ed.SetCurrentView(view);
            }
        }

        private static object ZoomExtents(ToolContext ctx, Params p)
        {
            // on a sheet the coordinates are those of the paper: 0.9.18 sent its view to the model, and the sheet looked blank (FB-1)
            if (Convert.ToInt32(Autodesk.AutoCAD.ApplicationServices.Application.GetSystemVariable("TILEMODE")) == 0) return ZoomSheet(ctx);
            Extents3d? ext = null;
            using (var tr = ctx.Doc.TransactionManager.StartOpenCloseTransaction())
            {
                var bt = (BlockTable)tr.GetObject(ctx.Db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Entity e)) continue;
                    var x = EntityInfo.Extents(e);
                    if (!x.HasValue) continue;
                    if (ext.HasValue) { var a = ext.Value; a.AddExtents(x.Value); ext = a; } else ext = x;
                }
                tr.Commit();
            }
            if (!ext.HasValue) return new Dictionary<string, object> { ["ok"] = true, ["note"] = "Drawing is empty; view unchanged." };
            ZoomTo(ctx, ext.Value.MinPoint, ext.Value.MaxPoint, 1.05);
            return new Dictionary<string, object> { ["ok"] = true, ["min"] = Acad.J(ext.Value.MinPoint), ["max"] = Acad.J(ext.Value.MaxPoint) };
        }

        private static object ZoomSheet(ToolContext ctx)
        {
            string name = LayoutManager.Current.CurrentLayout;
            // inside a viewport the zoom would change its scale
            if (Convert.ToInt32(Autodesk.AutoCAD.ApplicationServices.Application.GetSystemVariable("CVPORT")) != 1) ctx.Ed.SwitchToPaperSpace();
            var w = Capture.SheetWindow(ctx.Db, name);
            ZoomTo(ctx, new Point3d(w.MinX, w.MinY, 0), new Point3d(w.MaxX, w.MaxY, 0), 1.02);
            return new Dictionary<string, object>
            {
                ["ok"] = true, ["layout"] = name, ["min"] = new List<object> { Acad.R(w.MinX), Acad.R(w.MinY) }, ["max"] = new List<object> { Acad.R(w.MaxX), Acad.R(w.MaxY) },
                ["note"] = "The user is on this sheet, so the sheet was zoomed, not the model.",
            };
        }

        private static object ZoomWindowTool(ToolContext ctx, Params p)
        {
            var a = p.Point("p1");
            var b = p.Point("p2");
            if (Math.Abs(a[0] - b[0]) < Geometry.Eps && Math.Abs(a[1] - b[1]) < Geometry.Eps) throw ToolException.Invalid("zoom_window: p1 và p2 phải khác nhau.");
            ZoomTo(ctx, new Point3d(Math.Min(a[0], b[0]), Math.Min(a[1], b[1]), 0), new Point3d(Math.Max(a[0], b[0]), Math.Max(a[1], b[1]), 0), 1.0);
            return new Dictionary<string, object> { ["ok"] = true };
        }

        private static object SaveDrawing(ToolContext ctx, Params p)
        {
            dynamic acadDoc = ctx.Doc.GetAcadDocument();
            var path = p.Str("path", null);
            bool named = Convert.ToInt32(Autodesk.AutoCAD.ApplicationServices.Application.GetSystemVariable("DWGTITLED")) != 0;
            if (!string.IsNullOrEmpty(path))
            {
                if (!path.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase))
                    throw ToolException.Invalid("save_drawing: 'path' phải kết thúc bằng .dwg.");
                Writable(path, SaveCheck.SameFile(path, ctx.Doc.Name), ctx.Doc.IsReadOnly);
                Write(() => acadDoc.SaveAs(path), path);
                return Saved(ctx, path);
            }
            if (!named)
                throw ToolException.Invalid("save_drawing: bản vẽ này chưa được lưu lần nào. Hỏi người dùng đường dẫn đầy đủ (…\\name.dwg) rồi đưa vào 'path'.");
            Writable(ctx.Doc.Name, true, ctx.Doc.IsReadOnly);
            Write(() => acadDoc.Save(), ctx.Doc.Name);
            return Saved(ctx, ctx.Doc.Name);
        }

        /// <summary>FB-22: AutoCAD answers a file it cannot write with a dialog (the call never returns) or with "Error saving the document".</summary>
        private static void Writable(string path, bool open, bool readOnly)
        {
            var why = SaveCheck.Problem(path, open, readOnly);
            if (why != null) throw NotSaved(path, why);
        }

        private static void Write(Action save, string path)
        {
            try { save(); }
            catch (System.Runtime.InteropServices.COMException ex)
            {
                Logger.Error("save_drawing", ex);
                throw NotSaved(path, "AutoCAD không ghi được file (đĩa đầy, mất ổ mạng, hoặc chương trình khác đang giữ file)");
            }
        }

        private static ToolException NotSaved(string path, string why) =>
            new ToolException(ErrorCodes.AcadError, $"save_drawing: chưa lưu được {path}: {why}. Đừng gọi lại y như cũ: nói lý do cho người dùng và hỏi lưu ra file khác ('path') hay để họ xử lý file.");

        /// <summary>
        /// The answer of save_drawing, with the sheets that would open blank (FB-1): Claude must not report them as done. The file is
        /// saved as the user asked, nothing is repaired behind their back.
        /// </summary>
        private static object Saved(ToolContext ctx, string path)
        {
            var r = new Dictionary<string, object> { ["saved"] = true, ["path"] = path };
            try
            {
                var all = SheetProblems(ctx.Db);
                // people keep notes beside the paper: those sheets are named once, not reported as broken
                var off = all.Where(b => b.Value.Contains(SheetRules.OffPaper)).Select(b => (object)b.Key).ToList();
                if (off.Count > 0)
                {
                    r["off_paper"] = off;
                    r["off_paper_note"] = SheetRules.Explain(SheetRules.OffPaper);
                }
                var bad = all.Select(b => (name: b.Key, problem: string.Join(" ", b.Value.Where(v => v != SheetRules.OffPaper).Select(SheetRules.Explain))))
                    .Where(b => b.problem.Length > 0).ToList();
                if (bad.Count == 0) return r;
                r["sheet_problems"] = bad.Select(b => (object)new Dictionary<string, object> { ["name"] = b.name, ["problem"] = b.problem }).ToList();
                r["note"] = "Saved, but something is wrong with these sheets. Say so. Repair the ones this chat made, check them with capture_view, then ask the user before saving again.";
            }
            catch (Exception ex) { Logger.Warn("sheets not checked after saving: " + ex.Message); }
            return r;
        }

        private static object PurgeUnused(ToolContext ctx, Params p)
        {
            var db = ctx.Db;
            var tables = new (string kind, ObjectId tableId)[]
            {
                ("blocks", db.BlockTableId), ("layers", db.LayerTableId), ("linetypes", db.LinetypeTableId),
                ("text_styles", db.TextStyleTableId), ("dim_styles", db.DimStyleTableId),
            };
            var purged = new Dictionary<string, List<object>>();
            int total = 0;
            // repeat: purging a block can make its layers/linetypes purgeable
            for (int pass = 0; pass < 5; pass++)
            {
                int thisPass = 0;
                foreach (var (kind, tableId) in tables)
                {
                    var ids = new ObjectIdCollection();
                    var table = (SymbolTable)ctx.Tr.GetObject(tableId, OpenMode.ForRead);
                    foreach (ObjectId id in table)
                    {
                        var rec = ctx.Tr.GetObject(id, OpenMode.ForRead);
                        if (rec is BlockTableRecord btr && (btr.IsLayout || btr.IsAnonymous || btr.IsFromExternalReference)) continue;
                        ids.Add(id);
                    }
                    db.Purge(ids);
                    foreach (ObjectId id in ids)
                    {
                        var rec = (SymbolTableRecord)ctx.Tr.GetObject(id, OpenMode.ForWrite);
                        if (!purged.ContainsKey(kind)) purged[kind] = new List<object>();
                        purged[kind].Add(rec.Name);
                        rec.Erase();
                        thisPass++;
                    }
                }
                total += thisPass;
                if (thisPass == 0) break;
            }
            var r = new Dictionary<string, object> { ["purged_count"] = total };
            foreach (var kv in purged) r[kv.Key] = kv.Value;
            return r;
        }

        public const int MaxUndoTurns = 10;

        private static object UndoLastTurn(ToolContext ctx, Params p, ITurnHost host)
        {
            if (host.Undo.IsOpen)
                throw ToolException.Invalid("undo_last_turn: lượt này đã sửa bản vẽ rồi. Gọi undo_last_turn ở đầu lượt, trước mọi thay đổi, hoặc nhờ người dùng gõ U.");
            int turns = p.Int("turns", 1, 1, MaxUndoTurns);
            int safe = host.UndoableTurns;
            // several turns: only when they are the top of the undo stack, with no manual change in between
            if (turns > 1 && turns > safe)
                throw ToolException.Invalid(safe == 0
                    ? "undo_last_turn: bản vẽ đã được sửa tay sau các lượt chat (hoặc các lượt đó không đổi gì), nên hoàn tác nhiều lượt có thể mất phần người dùng tự vẽ. Hoàn tác tối đa một lượt, hoặc nhờ người dùng gõ U."
                    : $"undo_last_turn: chỉ hoàn tác an toàn được {safe} lượt cuối (trước đó có phần sửa tay). Hoàn tác {safe} lượt, hoặc nhờ người dùng gõ U.");
            // one U per turn: each reverts one turn's undo group once AutoCAD is idle
            int steps = host.UndoSteps(turns);
            for (int i = 0; i < steps; i++) ctx.Doc.SendStringToExecute("_.U ", true, false, false);
            return new Dictionary<string, object>
            {
                ["queued"] = true,
                ["turns"] = turns,
                ["note"] = $"AutoCAD will run U {steps} time(s) right after this tool call; the last {turns} chat turn(s) are undone. Do not draw anything else in this turn.",
            };
        }
    }
}
