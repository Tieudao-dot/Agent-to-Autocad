using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using ClaudeCAD.Plugin.Core;
using Polyline = Autodesk.AutoCAD.DatabaseServices.Polyline;
using Viewport = Autodesk.AutoCAD.DatabaseServices.Viewport;

namespace ClaudeCAD.Plugin.Drawing
{
    // Góp ý của tư vấn trong bản vẽ đang mở: nhảy tới chỗ góp ý, và làm trọn các việc đi kèm khi đã sửa xong.
    public static partial class DrawingService
    {
        private static void RegisterComments(ToolDispatcher d)
        {
            d.Register(new ToolDef("finish_comments", false, FinishComments, batchForbidden: true) { WritesWhen = p => p.Str("action", "plan") == "run" });
            d.Register(new ToolDef("go_to_comment", false, (ctx, p) => GoToComment(ctx.Doc, p.Int("no", 1, 1, 100000)), noTransaction: true));
        }

        // ------------------------------------------------------------------ xong góp ý

        private sealed class FinishPlan { public string Drawing; public Dictionary<string, object> Raw; public List<string> Lines; public bool Shown; }
        private static FinishPlan _finish;

        /// <summary>Phần plugin ghi vào thẻ hỏi: đúng các việc sẽ làm. Chỉ kế hoạch đã hiện ở đây mới chạy được.</summary>
        internal static string ShowFinishPlan()
        {
            var f = _finish;
            if (f == null) return "\n(Chưa có kế hoạch nào.)";
            f.Shown = true;
            return "\n\nCAD sẽ làm:\n" + string.Join("\n", f.Lines.Select(l => "• " + l));
        }

        private static object FinishComments(ToolContext ctx, Params p)
        {
            string action = p.Str("action", "plan");
            if (action != "plan" && action != "run") throw ToolException.Invalid("finish_comments: action phải là plan hoặc run.");
            var store = StoreOf(ctx) ?? throw ToolException.Invalid("finish_comments: bản vẽ đang mở không thuộc dự án của đoạn chat này.");
            bool run = action == "run";
            var saved = _finish;
            if (run)
            {
                if (saved == null || !saved.Shown || saved.Drawing != ctx.Doc.Name) throw ToolException.Invalid("finish_comments: chưa có kế hoạch được duyệt cho bản vẽ này. Gọi action plan, rồi request_confirmation với tool = \"finish_comments\".");
                p = new Params("finish_comments", saved.Raw);
            }
            else _finish = null;

            string file = ProjectPath(ctx.Doc.Name), date = p.Has("date") ? ShopRecords.Day(p.Str("date")) : DateTime.Now.ToString("dd/MM/yyyy");
            var items = p.Array("items").OfType<double>().Select(x => (int)x).ToList();
            var f = CommentFinish.Plan(store.Load(), items, p.Str("text", ""), date, p.Str("no", null), p.Bool("revise", true), file);

            var titles = new Dictionary<CommentFinish.Row, (BlockReference br, Dictionary<string, object> values, string say)>();
            foreach (var r in f.Rows.Where(r => r.Here && r.Revision.Length > 0))
            {
                var (br, title, _) = FindTitle(ctx, new Params("finish_comments", r.Sheet.Handle.Length > 0 ? new Dictionary<string, object> { ["handle"] = r.Sheet.Handle } : new Dictionary<string, object> { ["layout"] = r.Sheet.Layout }), "finish_comments");
                var values = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                var said = new List<string>();
                foreach (var (field, name, text) in new[] { ("revision", "lần sửa", r.Revision), ("date", "ngày", date) })
                    if (title.Tags.TryGetValue(field, out var tag)) { values[tag] = text; said.Add($"{name} \"{title.Value(field)}\" → \"{text}\""); }
                    else said.Add($"không có ô {name}, phải điền tay");
                titles[r] = (br, values, "khung tên " + string.Join(", ", said));
            }
            var clouds = p.Bool("cloud", true) ? Clouds(ctx, f, p) : new List<(double[] box, string layout, double k, string rev)>();
            string cloud = clouds.Count > 0 ? $"Khoanh mây sửa đổi {clouds.Count} chỗ" : p.Bool("cloud", true) ? "Không khoanh mây: chưa rõ đối tượng nào đã sửa" : null;
            var lines = f.Lines(r => titles[r].say, cloud);

            if (!run)
            {
                _finish = new FinishPlan { Drawing = ctx.Doc.Name, Raw = new Dictionary<string, object>(p.Raw), Lines = lines };
                _finish.Raw.Remove("action"); _finish.Raw["date"] = date;
                return new Dictionary<string, object>
                {
                    ["plan"] = lines.Cast<object>().ToList(), ["summary"] = $"{items.Count} góp ý, {f.Rows.Count} tờ",
                    ["next"] = "Nothing is written yet. Call request_confirmation with tool = \"finish_comments\" and a short text (the card lists every step by itself), end your turn; after the yes call finish_comments action run.",
                };
            }
            if (!lines.SequenceEqual(saved.Lines)) { _finish = null; throw ToolException.Invalid("finish_comments: bản vẽ hoặc sổ đã đổi từ lúc người dùng duyệt nên không làm. Gọi lại action plan rồi hỏi lại."); }

            var handles = new List<object>();
            var miss = new List<object>();
            foreach (var kv in titles)
            {
                if (kv.Value.values.Count == 0) continue;
                Acad.EnsureLayerUnlocked(ctx, kv.Value.br, Acad.H(kv.Value.br.ObjectId));
                var done = WriteAttributes(ctx, kv.Value.br, kv.Value.values, "finish_comments");
                handles.Add(Acad.H(kv.Value.br.ObjectId));
                foreach (var tag in kv.Value.values.Keys.Where(t => !done.Contains(t))) miss.Add(kv.Key.Sheet.Number + ": ô " + tag);
            }
            foreach (var c in clouds)
            {
                List<object> Pt(double x, double y) => new List<object> { x, y };
                var raw = new Dictionary<string, object>
                {
                    ["points"] = new List<object> { Pt(c.box[0], c.box[1]), Pt(c.box[2], c.box[1]), Pt(c.box[2], c.box[3]), Pt(c.box[0], c.box[3]) },
                    ["arc_length"] = Math.Max(6 * c.k, (c.box[2] - c.box[0] + c.box[3] - c.box[1]) / 200), ["scale"] = c.k,
                };
                if (c.rev.Length > 0) raw["rev"] = c.rev;
                if (c.layout != null) raw["layout"] = c.layout;
                if (p.Has("layer")) raw["layer"] = p.Str("layer");
                if (DrawRevcloud(ctx, new Params("finish_comments", raw)) is Dictionary<string, object> made && made.TryGetValue("handles", out var hv) && hv is List<object> hl) handles.AddRange(hl);
            }
            // sổ ghi sau cùng: khung tên hoặc mây lỗi thì cả lệnh bỏ, sổ chưa đổi
            string warn = store.Update(f.Apply);
            _finish = null;
            var stale = new List<string>();
            int tables = RefreshTables(ctx, "sheets", null, stale) + RefreshTables(ctx, "revisions", null, stale);
            var res = new Dictionary<string, object> { ["handles"] = handles, ["done"] = lines.Cast<object>().ToList(), ["tables_updated"] = tables, ["summary"] = $"xong {items.Count} góp ý, {f.Rows.Count} tờ" };
            if (miss.Count > 0) res["not_written"] = miss;
            if (stale.Count > 0) res["tables_not_updated"] = stale.Cast<object>().ToList();
            if (warn != null) res["warning"] = warn;
            var closed = f.Rows.Where(r => !r.Here && r.Revision.Length > 0).Select(r => (object)new Dictionary<string, object> { ["number"] = r.Sheet.Number, ["set"] = new Dictionary<string, object> { ["revision"] = r.Revision, ["date"] = date } }).ToList();
            if (closed.Count > 0) { res["closed_files"] = closed; res["next"] = "Title blocks of these closed files still show the old revision: folder_edit plan with changes = closed_files, then its own confirmation."; }
            res["undo_note"] = "U hoàn tác phần trên bản vẽ. Sổ góp ý và lần sửa không theo U: gỡ bằng folder_sheets unrevise và comment status open.";
            return res;
        }

        private static List<(double[] box, string layout, double k, string rev)> Clouds(ToolContext ctx, CommentFinish f, Params p)
        {
            var res = new List<(double[], string, double, string)>();
            var handles = p.Has("handles") ? p.Strings("handles", 1) : new List<string>();
            var here = f.Rows.Where(r => r.Here).ToList();
            if (handles.Count == 0 || here.Count == 0) return res;
            var by = new Dictionary<string, List<double[]>>(StringComparer.OrdinalIgnoreCase);
            foreach (var h in handles.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var e = Acad.GetEntity(ctx, h, false);
                var x = EntityInfo.Extents(e);
                var owner = (BlockTableRecord)ctx.Tr.GetObject(e.OwnerId, OpenMode.ForRead);
                if (!x.HasValue || !owner.IsLayout) continue;
                string layout = ((Layout)ctx.Tr.GetObject(owner.LayoutId, OpenMode.ForRead)).LayoutName;
                if (!by.TryGetValue(layout, out var l)) by[layout] = l = new List<double[]>();
                l.Add(new[] { x.Value.MinPoint.X, x.Value.MinPoint.Y, x.Value.MaxPoint.X, x.Value.MaxPoint.Y });
            }
            double mm = CadProfile.Units((int)ctx.Db.Insunits).mm;
            foreach (var g in by)
            {
                bool model = g.Key.Equals("Model", StringComparison.OrdinalIgnoreCase);
                var on = model ? here : here.Where(r => r.Sheet.Layout.Equals(g.Key, StringComparison.OrdinalIgnoreCase)).ToList();
                if (on.Count == 0) throw ToolException.Invalid($"finish_comments: có đối tượng nằm ở trang \"{g.Key}\", không phải tờ của các góp ý này.");
                if (model && on.Select(r => r.Revision).Distinct().Count() > 1) throw ToolException.Invalid("finish_comments: các tờ này có số lần sửa khác nhau, không biết ghi số nào lên mây trong Model. Gọi riêng cho từng tờ.");
                double scale = on[0].Sheet.Scales.FirstOrDefault();
                double k = !model ? 1 : scale > 0 && mm > 0 ? scale / mm : PaperScale(ctx);
                foreach (var box in CommentFinish.Areas(g.Value, 4 * k)) res.Add((box, model ? null : g.Key, k, on[0].Revision));
            }
            return res;
        }

        // ------------------------------------------------------------------ nhảy tới góp ý

        /// <summary>Mở đúng trang, phóng tới chỗ góp ý và khoanh đỏ vài giây (không vẽ gì vào bản vẽ). Dùng cho Claude và khi bấm liên kết góp ý.</summary>
        internal static Dictionary<string, object> GoToComment(Document doc, int no)
        {
            var store = ProjectPath?.Invoke(doc.Name) == null ? null : Shop?.Invoke();
            if (store == null) throw ToolException.Invalid("Bản vẽ đang mở không thuộc dự án của đoạn chat này.");
            var data = store.Load();
            var c = ShopComments.All(data).FirstOrDefault(x => x.No == no) ?? throw ToolException.Invalid($"Sổ không có góp ý số {no}.");
            var s = c.Sheet(data) ?? throw ToolException.Invalid($"Chưa rõ góp ý {no} thuộc tờ nào (trang {c.Page} của {c.File}).");
            if (!s.File.Equals(ProjectPath(doc.Name), StringComparison.OrdinalIgnoreCase)) throw ToolException.Invalid($"Góp ý {no} ở tờ {s.Number}, trong file {s.File}. Mở file đó rồi thử lại.");

            string layout = s.Layout;
            double[] page = null, box, model = null;
            var region = c.Region;
            using (var tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                double[] frame = null;
                if (s.Handle.Length > 0)
                    try
                    {
                        // tab có thể đã đổi tên từ lần quét: đi theo khung tên
                        var br = (BlockReference)tr.GetObject(Acad.IdFromHandle(doc.Database, s.Handle), OpenMode.ForRead);
                        layout = ((Layout)tr.GetObject(((BlockTableRecord)tr.GetObject(br.OwnerId, OpenMode.ForRead)).LayoutId, OpenMode.ForRead)).LayoutName;
                        var x = EntityInfo.Extents(br);
                        if (x.HasValue) frame = new[] { x.Value.MinPoint.X, x.Value.MinPoint.Y, x.Value.MaxPoint.X, x.Value.MaxPoint.Y };
                    }
                    catch (Exception ex) { Logger.Info("go to comment: title block " + ex.Message); }
                var lo = FindLayout(tr, doc.Database, layout);
                if (lo.ModelType)
                {
                    if (frame != null) page = frame;   // in vừa đúng vùng khung
                }
                else
                {
                    bool turned = lo.PlotRotation == PlotRotation.Degrees090 || lo.PlotRotation == PlotRotation.Degrees270;
                    double u = lo.PlotPaperUnits == PlotPaperUnit.Inches ? 25.4 : 1, w = lo.PlotPaperSize.X / u, h = lo.PlotPaperSize.Y / u;
                    if (turned) { double t = w; w = h; h = t; }
                    var lim = lo.Limits;
                    page = CommentPlace.Page(new[] { lim.MinPoint.X, lim.MinPoint.Y, lim.MaxPoint.X, lim.MaxPoint.Y }, frame, w, h) ?? (w > 0 && h > 0 ? new[] { 0, 0, w, h } : frame);
                }
                bool exact = region != null && page != null;
                box = page == null ? null : exact ? CommentPlace.OnPaper(region, page) : page;
                if (box != null && !lo.ModelType && exact)
                {
                    var views = new List<CadViewport>();
                    bool first = true;
                    foreach (ObjectId id in (BlockTableRecord)tr.GetObject(lo.BlockTableRecordId, OpenMode.ForRead))
                    {
                        if (!(tr.GetObject(id, OpenMode.ForRead) is Viewport vp)) continue;
                        if (first) { first = false; continue; }   // khung nhìn đầu là chính tờ giấy
                        views.Add(new CadViewport { Width = vp.Width, Height = vp.Height, Center = new[] { vp.CenterPoint.X, vp.CenterPoint.Y }, Window = FolderCadTools.Window(vp) });
                    }
                    model = CommentPlace.InModel(box, views);
                }
                tr.Commit();
            }
            if (box == null) throw ToolException.Invalid($"Không tính được chỗ của góp ý {no} trên tờ {s.Number}: xem trang {c.Page} của {c.File}.");

            bool inModel = layout.Equals("Model", StringComparison.OrdinalIgnoreCase);
            using (doc.LockDocument())
            {
                var lm = LayoutManager.Current;
                if (!lm.CurrentLayout.Equals(layout, StringComparison.OrdinalIgnoreCase)) lm.CurrentLayout = layout;
                if (!inModel) try { doc.Editor.SwitchToPaperSpace(); } catch (Autodesk.AutoCAD.Runtime.Exception) { }   // đang ở sẵn trên giấy
            }
            double side = page == null ? 1 : page[2] - page[0], pad = region == null ? side * 0.02 : Math.Max(side * 0.06, (box[2] - box[0]) * 0.5);
            ZoomTo(doc, new Point3d(box[0] - pad, box[1] - pad, 0), new Point3d(box[2] + pad, box[3] + pad, 0), 1.0, recordUndo: false);
            if (region != null) CommentMark.Show(box, side * 0.004);

            var r = new Dictionary<string, object> { ["sheet"] = s.Number, ["layout"] = layout, ["comment"] = c.Short, ["status"] = c.Status, ["box"] = box.Cast<object>().ToList(), ["summary"] = $"góp ý {no}, tờ {s.Number}" };
            if (model != null) r["model_box"] = model.Cast<object>().ToList();
            r["note"] = region == null ? "Góp ý này không ghi vị trí trên trang: chỉ mở đúng tờ." : "Vị trí tính theo tỷ lệ trang PDF, lệch vài mm nếu tư vấn in khổ hoặc lề khác. File PDF bị cắt, ghép thì có thể sai chỗ: đối chiếu nội dung góp ý với hình.";
            return r;
        }
    }

    /// <summary>Khung đỏ tạm quanh chỗ góp ý: chỉ hiện trên màn hình, tự mất.</summary>
    internal static class CommentMark
    {
        private static Polyline _mark;
        private static System.Windows.Forms.Timer _timer;

        public static void Show(double[] b, double grow)
        {
            Clear();
            try
            {
                var pl = new Polyline { Closed = true, ColorIndex = 1 };
                var pts = new[] { (b[0] - grow, b[1] - grow), (b[2] + grow, b[1] - grow), (b[2] + grow, b[3] + grow), (b[0] - grow, b[3] + grow) };
                for (int i = 0; i < 4; i++) pl.AddVertexAt(i, new Point2d(pts[i].Item1, pts[i].Item2), 0, grow / 2, grow / 2);
                TransientManager.CurrentTransientManager.AddTransient(pl, TransientDrawingMode.DirectTopmost, 128, new IntegerCollection());
                _mark = pl;
                if (_timer == null) { _timer = new System.Windows.Forms.Timer { Interval = 8000 }; _timer.Tick += (s, e) => Clear(); }
                _timer.Start();
            }
            catch (System.Exception ex) { Logger.Warn("comment mark: " + ex.Message); }
        }

        public static void Clear()
        {
            _timer?.Stop();
            var m = _mark;
            _mark = null;
            if (m == null) return;
            try { TransientManager.CurrentTransientManager.EraseTransient(m, new IntegerCollection()); }
            catch (System.Exception ex) { Logger.Warn("comment mark: " + ex.Message); }
            m.Dispose();
        }
    }
}
