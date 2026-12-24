using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.Drawing
{
    // Kích thước, ký hiệu cắt / chi tiết, giao cắt, đổi font cũ (docs/ke-hoach-ve-shop.md, việc 6, 7, 13b).
    public static partial class DrawingService
    {
        internal const string PointerKey = "CLAUDECAD_SHEETREF";
        private const string ChainKey = "CLAUDECAD_DIMCHAINS";

        private static void RegisterShopDetail(ToolDispatcher d)
        {
            d.Register("dim_chain", true, DimChain);
            d.Register(new ToolDef("sheet_ref", false, SheetRefTool) { WritesWhen = p => p.Str("action", "insert") != "check" });
            d.Register("find_crossings", false, FindCrossings);
            d.Register(new ToolDef("convert_fonts", false, ConvertFonts, batchForbidden: true) { WritesWhen = p => p.Str("action", "preview") == "apply" });
        }

        // ------------------------------------------------------------------ chuỗi kích thước

        private static VShape ShapeByRef(ToolContext ctx, string h) =>
            BaseRef.TrySplit(h, out _, out _) ? BaseShape(ctx.Tr, ctx.Db, h, "dim_chain") : ToShape(Acad.GetEntity(ctx, h, false));

        /// <summary>
        /// Các chuỗi dim_chain không còn khớp hình, chỉ đọc: người dùng kéo hình bằng tay rồi chưa cập nhật. Dùng khi kiểm cả bộ và trước khi in.
        /// </summary>
        internal static List<(string layout, double[] at, string text)> StaleDims(Transaction tr, Database db)
        {
            var res = new List<(string, double[], string)>();
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            if (!nod.Contains(ChainKey)) return res;
            var dict = (DBDictionary)tr.GetObject(nod.GetAt(ChainKey), OpenMode.ForRead);
            foreach (DBDictionaryEntry entry in dict)
            {
                try
                {
                    var c = ReadData(tr, dict, entry.Key);
                    if (c == null) continue;
                    T Get<T>(string h) where T : class { try { var id = Acad.IdFromHandle(db, h); return id.IsErased ? null : tr.GetObject(id, OpenMode.ForRead) as T; } catch (Exception) { return null; } }
                    var chain = DimChainData.Read(c);
                    var dims = chain.Dims.Select(Get<RotatedDimension>).ToList();
                    var first = dims.FirstOrDefault(d => d != null);
                    if (first == null) continue;
                    var shapes = new List<VShape>();
                    bool noBase = false;
                    foreach (var h in chain.Sources)
                    {
                        if (BaseRef.TrySplit(h, out _, out _)) { try { shapes.Add(BaseShape(tr, db, h, "dim_chain")); } catch (Exception) { noBase = true; } }
                        else if (Get<Entity>(h) is Entity e) shapes.Add(ToShape(e));
                    }
                    if (noBase) continue;   // nền chưa nạp: không biết, không báo lệch
                    var owner = (BlockTableRecord)tr.GetObject(first.OwnerId, OpenMode.ForRead);
                    string layout = owner.IsLayout ? ((Layout)tr.GetObject(owner.LayoutId, OpenMode.ForRead)).LayoutName : null;
                    if (layout == "Model") layout = null;
                    var at = new[] { first.DimLinePoint.X, first.DimLinePoint.Y };
                    string bad = chain.Compare(shapes, dims.Select(d => d == null ? null : new[] { d.XLine1Point.X, d.XLine1Point.Y, d.XLine2Point.X, d.XLine2Point.Y }).ToList(), at);
                    if (bad != null) res.Add((layout, at, $"Chuỗi kích thước [{chain.Dims.FirstOrDefault()}] {bad}: cập nhật bằng dim_chain refresh"));
                }
                catch (Exception ex) { Logger.Warn("stale dims: " + ex.Message); }
            }
            return res;
        }

        private static object DimChain(ToolContext ctx, Params p)
        {
            if (p.Bool("refresh", false))
            {
                int n = UpdateDimChains(ctx, null);
                return new Dictionary<string, object> { ["dims_updated"] = n, ["summary"] = $"cập nhật {n} kích thước" };
            }
            bool horizontal;
            switch (p.Str("direction", "horizontal")) { case "horizontal": horizontal = true; break; case "vertical": horizontal = false; break; default: throw ToolException.Invalid("dim_chain: direction phải là horizontal hoặc vertical."); }
            string layout = p.Str("layout", null);
            var handles = p.Has("handles") ? p.Strings("handles", 1) : new List<string>();
            if (p.Has("layers"))
            {
                var layers = p.Strings("layers", 1);
                var w = p.Has("window") ? Window(p) : null;
                foreach (ObjectId id in ctx.SpaceFor(layout))
                {
                    if (!(ctx.Tr.GetObject(id, OpenMode.ForRead) is Curve c) || !layers.Any(l => Quantities.Like(c.Layer, l))) continue;
                    if (w != null) { var x = EntityInfo.Extents(c); if (!x.HasValue || x.Value.MaxPoint.X < w[0] || x.Value.MinPoint.X > w[2] || x.Value.MaxPoint.Y < w[1] || x.Value.MinPoint.Y > w[3]) continue; }
                    handles.Add(Acad.H(id));
                }
            }
            handles = handles.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (handles.Count == 0) throw ToolException.Invalid("dim_chain: không có đối tượng nào để đo (handles hoặc layers + window).");
            if (handles.Count > 1000) throw ToolException.Invalid($"dim_chain: {handles.Count} đối tượng, tối đa 1000. Thu nhỏ window.");
            var dl = p.Point("line_point");
            double line = horizontal ? dl[1] : dl[0];
            double? through = p.Has("through") ? (horizontal ? p.Point("through")[1] : p.Point("through")[0]) : (double?)null;
            double[] range = null;
            if (p.Has("range")) { var l = p.Array("range").OfType<double>().ToArray(); if (l.Length != 2) throw ToolException.Invalid("dim_chain: range phải là [từ, đến]."); range = l; }
            var st = DimStations.Find(handles.Select(h => ShapeByRef(ctx, h)).ToList(), horizontal, through, line, range);
            if (st.Count < 2) throw ToolException.Invalid($"dim_chain: chỉ thấy {st.Count} chỗ đo. " + (through.HasValue ? "Đường qua through có cắt các đối tượng không?" : "Không có nét nào vuông góc với hướng đo; truyền through để đo theo đường cắt qua tường."));
            if (st.Count > 300) throw ToolException.Invalid($"dim_chain: {st.Count} chỗ đo, quá nhiều cho một chuỗi. Thu nhỏ vùng.");

            var styleId = DimStyleFor(ctx, p);
            var style = (DimStyleTableRecord)ctx.Tr.GetObject(styleId, OpenMode.ForRead);
            bool paper = !string.IsNullOrEmpty(layout) && !layout.Equals("Model", StringComparison.OrdinalIgnoreCase);
            // kiểu kích thước viết theo mm giấy (DIMSCALE 1): nhân tỷ lệ để chữ in ra đúng cỡ
            double? scale = p.Has("scale") ? p.Positive("scale") : !paper && style.Annotative != AnnotativeStates.True && Math.Abs(style.Dimscale - 1) < 1e-9 ? ctx.Dispatcher?.Host?.PrintScale : null;
            var dims = new List<ObjectId>();
            ObjectId Make(Station a, Station b, double at)
            {
                var dim = new RotatedDimension(horizontal ? 0 : Math.PI / 2, Acad.P3(a.Origin), Acad.P3(b.Origin), horizontal ? new Point3d(b.At, at, 0) : new Point3d(at, b.At, 0), "", styleId);
                var id = Acad.Add(ctx, dim, p);
                dim.DimensionStyle = styleId;
                if (scale.HasValue) dim.Dimscale = scale.Value;
                dim.RecomputeDimensionBlock(true);
                return id;
            }
            for (int i = 0; i + 1 < st.Count; i++) dims.Add(Make(st[i], st[i + 1], line));
            ObjectId total = ObjectId.Null;
            if (p.Bool("overall", st.Count > 2) && st.Count > 2)
            {
                // đường tổng nằm ngoài chuỗi, cách một bước DIMDLI
                double gap = p.Has("spacing") ? p.Positive("spacing") : Math.Max(style.Dimdli, style.Dimtxt * 2.5) * (scale ?? (style.Dimscale > 0 ? style.Dimscale : 1));
                double mid = st.Average(s => horizontal ? s.Origin[1] : s.Origin[0]);
                total = Make(st[0], st[st.Count - 1], line + (line >= mid ? gap : -gap));
            }
            SaveChain(ctx, new Dictionary<string, object>
            {
                ["sources"] = handles.Cast<object>().ToList(), ["horizontal"] = horizontal, ["through"] = through, ["range"] = range?.Cast<object>().ToList(),
                ["dims"] = dims.Select(i => (object)Acad.H(i)).ToList(), ["total"] = total.IsNull ? "" : Acad.H(total), ["at"] = st.Select(s => (object)s.At).ToList(),
            });
            var all = total.IsNull ? dims : dims.Concat(new[] { total }).ToList();
            var r = Acad.Handles(all);
            r["values"] = Enumerable.Range(0, st.Count - 1).Select(i => (object)Acad.R(st[i + 1].At - st[i].At)).ToList();
            r["total"] = Acad.R(st[st.Count - 1].At - st[0].At);
            r["note"] = "These dimensions follow the measured objects when a tool edits them; after manual edits: refresh.";
            r["summary"] = $"{dims.Count} kích thước, tổng {ProjectStandard.Num(st[st.Count - 1].At - st[0].At)}";
            return r;
        }

        private static DBDictionary Chains(ToolContext ctx, bool create)
        {
            var nod = (DBDictionary)ctx.Tr.GetObject(ctx.Db.NamedObjectsDictionaryId, OpenMode.ForRead);
            if (nod.Contains(ChainKey)) return (DBDictionary)ctx.Tr.GetObject(nod.GetAt(ChainKey), create ? OpenMode.ForWrite : OpenMode.ForRead);
            if (!create) return null;
            nod.UpgradeOpen();
            var d = new DBDictionary();
            nod.SetAt(ChainKey, d);
            ctx.Tr.AddNewlyCreatedDBObject(d, true);
            return d;
        }

        private static void SaveChain(ToolContext ctx, Dictionary<string, object> data)
        {
            var rec = Record(data);
            Chains(ctx, true).SetAt("C" + Guid.NewGuid().ToString("N").Substring(0, 12), rec);
            ctx.Tr.AddNewlyCreatedDBObject(rec, true);
        }

        private static readonly HashSet<string> NoFollow = new HashSet<string>(StringComparer.Ordinal) { "dim_chain", "undo_last_turn", "save_drawing", "zoom_extents", "zoom_window", "regen", "update_sheet", "shop_table", "finish_comments", "go_to_comment" };

        /// <summary>
        /// Đưa các chuỗi kích thước về đúng hình hiện tại. tool = lệnh vừa chạy (null = người dùng yêu cầu cập nhật, có lỗi thì báo). Chỗ đặt đường kích thước
        /// người dùng đã kéo được giữ. Số chỗ đo đổi thì không đoán: giữ nguyên và ghi log / báo.
        /// </summary>
        internal static int UpdateDimChains(ToolContext ctx, string tool)
        {
            if (tool != null && NoFollow.Contains(tool)) return 0;
            int n = 0;
            var broken = new List<string>();
            try
            {
                var dict = Chains(ctx, false);
                if (dict == null) return 0;
                foreach (DBDictionaryEntry entry in dict)
                {
                    var c = ReadData(ctx.Tr, dict, entry.Key);
                    if (c == null) continue;
                    List<string> L(string k) => c.TryGetValue(k, out var v) && v is List<object> l ? l.OfType<string>().ToList() : new List<string>();
                    RotatedDimension Dim(string h, OpenMode m) { try { var id = Acad.IdFromHandle(ctx.Db, h); return id.IsErased ? null : ctx.Tr.GetObject(id, m, false, true) as RotatedDimension; } catch (Exception) { return null; } }
                    var dims = L("dims").Select(h => Dim(h, OpenMode.ForRead)).ToList();
                    if (dims.All(d => d == null)) continue;   // người dùng đã xóa chuỗi này
                    bool hor = c.TryGetValue("horizontal", out var hv) && hv is bool hb && hb;
                    double? through = c.TryGetValue("through", out var tv) && tv is double td ? td : (double?)null;
                    var range = c.TryGetValue("range", out var rv) && rv is List<object> rl ? rl.OfType<double>().ToArray() : null;
                    var shapes = new List<VShape>();
                    foreach (var h in L("sources")) try { shapes.Add(ShapeByRef(ctx, h)); } catch (Exception) { }
                    var first = dims.First(d => d != null);
                    var st = DimStations.Find(shapes, hor, through, hor ? first.DimLinePoint.Y : first.DimLinePoint.X, range);
                    if (st.Count != dims.Count + 1) { broken.Add(string.Join(", ", L("dims").Take(3))); continue; }
                    bool Put(RotatedDimension d, Station a, Station b)
                    {
                        if (d == null) return false;
                        double A(Point3d q) => hor ? q.X : q.Y;
                        if (Math.Abs(A(d.XLine1Point) - a.At) < 1e-6 && Math.Abs(A(d.XLine2Point) - b.At) < 1e-6) return false;
                        d.UpgradeOpen();
                        var keep = d.DimLinePoint;
                        bool auto = d.UsingDefaultTextPosition;
                        d.XLine1Point = Acad.P3(a.Origin); d.XLine2Point = Acad.P3(b.Origin);
                        d.DimLinePoint = hor ? new Point3d(b.At, keep.Y, 0) : new Point3d(keep.X, b.At, 0);
                        if (auto) d.UsingDefaultTextPosition = true;
                        d.RecomputeDimensionBlock(true);
                        return true;
                    }
                    for (int i = 0; i < dims.Count; i++) if (Put(dims[i], st[i], st[i + 1])) n++;
                    if (c.TryGetValue("total", out var t) && t is string ts && ts.Length > 0 && Put(Dim(ts, OpenMode.ForRead), st[0], st[st.Count - 1])) n++;
                }
            }
            catch (Exception ex) when (tool != null) { Logger.Warn("dim chains: " + ex.Message); }
            if (broken.Count > 0)
            {
                string m = $"{broken.Count} chuỗi kích thước không còn khớp số chỗ đo (kích thước đầu: {string.Join("; ", broken.Take(5))}): xóa chuỗi cũ rồi ghi lại.";
                if (tool == null) throw ToolException.Invalid("dim_chain: " + m);
                Logger.Info(m);
            }
            return n;
        }

        // ------------------------------------------------------------------ ký hiệu trỏ tờ

        /// <summary>Danh sách tờ của dự án, riêng file đang mở lấy theo màn hình. File đang mở ghi là "" khi không thuộc dự án.</summary>
        private static (ShopProject data, string file) LiveSheets(ToolContext ctx)
        {
            string file = ProjectPath?.Invoke(ctx.Doc.Name) ?? Path.GetFileName(ctx.Doc.Name);
            var d = FolderCadTools.ReadDatabase(ctx.Db, ctx.Doc.Name, true, ctx.Tr);
            var data = StoreOf(ctx)?.Load() ?? new ShopProject();
            data.ReplaceFile(file, SheetScan.Rows(d, file, ProjectSheet?.Invoke(), new List<string>()));
            data.ReplacePointers(file, SheetScan.Pointers(d, file));
            return (data, file);
        }

        private static object SheetRefTool(ToolContext ctx, Params p)
        {
            string action = p.Str("action", "insert");
            if (action == "check" || action == "refresh")
            {
                var changed = action == "refresh" ? RefreshPointers(ctx, null) : new List<object>();
                var (d, _) = LiveSheets(ctx);
                var bad = SheetScan.Check(d).Where(i => i.code.StartsWith("REF_", StringComparison.Ordinal)).Select(i => (object)i.message).ToList();
                return new Dictionary<string, object> { ["changed"] = changed, ["pointers"] = d.Pointers.Count, ["wrong"] = bad, ["note"] = bad.Count > 0 ? "Symbols in other files: folder_edit plan with fix_refs." : "", ["summary"] = $"{d.Pointers.Count} ký hiệu, {bad.Count} lệch" };
            }
            var (data, file) = LiveSheets(ctx);
            string number = p.Str("sheet").Trim();
            var hits = data.Sheets.Where(s => SheetNumbering.Key(s.Number) == SheetNumbering.Key(number)).ToList();
            if (hits.Count == 0) throw ToolException.Invalid($"sheet_ref: danh sách tờ không có số \"{number}\". Có: {string.Join(", ", data.Ordered().Select(s => s.Number).Where(n => n.Length > 0).Take(60))}. Tờ sẽ vẽ sau thì thêm bằng folder_sheets plan.");
            if (hits.Count > 1) throw ToolException.Invalid($"sheet_ref: số \"{number}\" đang trùng ở {hits.Count} tờ; sửa số trùng trước.");
            var target = hits[0];
            Dictionary<string, object> Link(string tag) => new Dictionary<string, object> { ["tag"] = tag, ["file"] = target.Planned || target.File.Equals(file, StringComparison.OrdinalIgnoreCase) ? "" : target.File, ["handle"] = target.Handle, ["number"] = target.Number };
            if (action == "link")
            {
                var br = GetBlockRef(ctx, p.Handle("handle"), true);
                string tag = p.Str("sheet_tag").Trim();
                if (WriteAttributes(ctx, br, new Dictionary<string, object> { [tag] = target.Number }, "sheet_ref").Count == 0) throw ToolException.Invalid($"sheet_ref: block này không có ô \"{tag}\".");
                WriteData(ctx.Tr, br, PointerKey, Link(tag));
                return new Dictionary<string, object> { ["handles"] = new List<object> { Acad.H(br.ObjectId) }, ["sheet"] = target.Number, ["summary"] = "trỏ tới tờ " + target.Number };
            }
            if (action != "insert") throw ToolException.Invalid("sheet_ref: action phải là insert, link, refresh hoặc check.");

            string kind = p.Str("kind", "detail"), label = p.Str("label").Trim();
            string layout = p.Str("layout", null);
            bool paper = !string.IsNullOrEmpty(layout) && !layout.Equals("Model", StringComparison.OrdinalIgnoreCase);
            double k = paper ? 1 : p.Has("scale") ? p.Positive("scale") : PaperScale(ctx);
            string block = p.Str("block", null), labelTag = "KH", sheetTag = "TO";
            if (block != null) { labelTag = p.Str("label_tag").Trim(); sheetTag = p.Str("sheet_tag").Trim(); }
            else block = DefaultSymbol(ctx);
            var btr = (BlockTableRecord)ctx.Tr.GetObject(BlockDefId(ctx, block), OpenMode.ForRead);
            var handles = new List<object>();
            void Symbol(Point3d at)
            {
                var br = new BlockReference(at, btr.ObjectId) { ScaleFactors = new Scale3d(k) };
                Acad.Add(ctx, br, p);
                var made = AddAttributes(ctx, br, btr, new Dictionary<string, object> { [labelTag] = label, [sheetTag] = target.Number });
                if (!made.ContainsKey(sheetTag) || !made.ContainsKey(labelTag)) throw ToolException.Invalid($"sheet_ref: block {block} không có ô {labelTag} / {sheetTag}.");
                WriteData(ctx.Tr, br, PointerKey, Link(sheetTag));
                handles.Add(Acad.H(br.ObjectId));
            }
            if (kind == "detail") Symbol(Acad.P3(p.Point("position")));
            else if (kind == "section")
            {
                Point3d a = Acad.P3(p.Point("p1")), b = Acad.P3(p.Point("p2"));
                if (a.DistanceTo(b) < 1e-6) throw ToolException.Invalid("sheet_ref: p1 và p2 trùng nhau.");
                string look = p.Str("look", "left");
                if (look != "left" && look != "right") throw ToolException.Invalid("sheet_ref: look phải là left hoặc right (nhìn từ p1 sang p2).");
                var dir = (b - a).GetNormal();
                var side = new Vector3d(-dir.Y, dir.X, 0) * (look == "left" ? 1 : -1);
                foreach (var (end, inward) in new[] { (a, dir), (b, -dir) })
                {
                    // nét cắt đậm 8 mm giấy + mũi tên theo hướng nhìn, vòng tròn ở cuối mũi tên
                    var pl = new Polyline();
                    Point2d At(Point3d q) => new Point2d(q.X, q.Y);
                    pl.AddVertexAt(0, At(end + inward * 8 * k), 0, 0.6 * k, 0.6 * k);
                    pl.AddVertexAt(1, At(end), 0, 0, 0);
                    pl.AddVertexAt(2, At(end + side * 4 * k), 0, 2 * k, 0);
                    pl.AddVertexAt(3, At(end + side * 7 * k), 0, 0, 0);
                    handles.Add(Acad.H(Acad.Add(ctx, pl, p)));
                    Symbol(end + side * 12 * k);
                }
            }
            else throw ToolException.Invalid("sheet_ref: kind phải là detail hoặc section.");
            return new Dictionary<string, object> { ["handles"] = handles, ["sheet"] = target.Number, ["block"] = block, ["summary"] = $"ký hiệu {label} / {target.Number}" };
        }

        /// <summary>Ký hiệu mặc định khi dự án không có block riêng: vòng tròn 10 mm giấy, trên là tên chi tiết, dưới là số tờ.</summary>
        private static string DefaultSymbol(ToolContext ctx)
        {
            const string name = "CCAD_KYHIEU_TO";
            var bt = (BlockTable)ctx.Tr.GetObject(ctx.Db.BlockTableId, OpenMode.ForRead);
            if (bt.Has(name)) return name;
            bt.UpgradeOpen();
            var b = new BlockTableRecord { Name = name };
            bt.Add(b);
            ctx.Tr.AddNewlyCreatedDBObject(b, true);
            void Put(Entity e) { e.SetDatabaseDefaults(ctx.Db); e.LayerId = ctx.Db.LayerZero; b.AppendEntity(e); ctx.Tr.AddNewlyCreatedDBObject(e, true); }
            Put(new Circle(Point3d.Origin, Vector3d.ZAxis, 5));
            Put(new Line(new Point3d(-5, 0, 0), new Point3d(5, 0, 0)));
            foreach (var (tag, prompt, y, h) in new[] { ("KH", "Tên mặt cắt / chi tiết", 2.2, 2.5), ("TO", "Số tờ", -2.2, 1.8) })
            {
                var d = new AttributeDefinition();
                d.SetDatabaseDefaults(ctx.Db);
                d.LayerId = ctx.Db.LayerZero;
                d.Tag = tag; d.Prompt = prompt; d.TextString = ""; d.Height = h; d.TextStyleId = ctx.Db.Textstyle;
                d.Justify = AttachmentPoint.MiddleCenter; d.AlignmentPoint = new Point3d(0, y, 0);
                b.AppendEntity(d);
                ctx.Tr.AddNewlyCreatedDBObject(d, true);
            }
            return name;
        }

        /// <summary>Ký hiệu trong bản vẽ đang mở: ghi lại số tờ hiện tại của tờ đích.</summary>
        private static List<object> RefreshPointers(ToolContext ctx, List<string> lost)
        {
            var res = new List<object>();
            var (data, file) = LiveSheets(ctx);
            foreach (var r in data.Pointers.Where(r => r.File.Equals(file, StringComparison.OrdinalIgnoreCase)))
            {
                var t = r.Find(data.Sheets);
                if (t == null) { lost?.Add(r.Handle); continue; }
                bool drawn = !t.Planned && (!t.Handle.Equals(r.TargetHandle, StringComparison.OrdinalIgnoreCase) || !t.File.Equals(r.TargetFile.Length > 0 ? r.TargetFile : r.File, StringComparison.OrdinalIgnoreCase));   // tờ dự kiến nay đã vẽ, hoặc file đích đổi tên: nối lại vào tờ thật
                if (t.Number.Length == 0 || (t.Number == r.Value && !drawn)) continue;
                var br = GetBlockRef(ctx, r.Handle, true);
                if (t.Number != r.Value)
                {
                    WriteAttributes(ctx, br, new Dictionary<string, object> { [r.Tag] = t.Number }, "sheet_ref");
                    res.Add($"{r.Handle}: {r.Value} → {t.Number}");
                }
                WriteData(ctx.Tr, br, PointerKey, new Dictionary<string, object> { ["tag"] = r.Tag, ["file"] = t.Planned || t.File.Equals(file, StringComparison.OrdinalIgnoreCase) ? "" : t.File, ["handle"] = t.Handle, ["number"] = t.Number });
            }
            return res;
        }

        // ------------------------------------------------------------------ giao cắt

        public const int MaxSegments = 200000;

        private static object FindCrossings(ToolContext ctx, Params p)
        {
            var ga = Group(p, "a");
            var gb = Group(p, "b");
            var w = p.Has("window") ? Window(p) : null;
            List<PlanSeg> sa = new List<PlanSeg>(), sb = new List<PlanSeg>();
            var texts = new List<PlanText>();
            int skipped = 0;
            string stop = null;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var off = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ObjectId id in (LayerTable)ctx.Tr.GetObject(ctx.Db.LayerTableId, OpenMode.ForRead))
            {
                var l = (LayerTableRecord)ctx.Tr.GetObject(id, OpenMode.ForRead);
                if (l.IsOff || l.IsFrozen) off.Add(l.Name);
            }
            int seen = 0;
            void Walk(BlockTableRecord btr, Matrix3d m, string parent, string xref, int depth)
            {
                foreach (ObjectId id in btr)
                {
                    if (stop != null) return;
                    if ((++seen & 255) == 0 && sw.Elapsed.TotalSeconds > CollectSeconds) { stop = $"đọc quá {CollectSeconds} giây"; return; }
                    if (sa.Count + sb.Count > MaxSegments) { stop = $"quá {MaxSegments} nét"; return; }
                    if (!(ctx.Tr.GetObject(id, OpenMode.ForRead) is Entity e) || !e.Visible) continue;
                    string layer = e.Layer == "0" && parent != null ? parent : e.Layer;
                    if (off.Contains(layer)) continue;
                    if (e is BlockReference br && !(e is Table))
                    {
                        if (depth >= 8) continue;
                        var def = (BlockTableRecord)ctx.Tr.GetObject(br.BlockTableRecord, OpenMode.ForRead);
                        if (def.IsFromExternalReference && !def.IsResolved) { stop = "bản vẽ nền " + def.Name + " chưa nạp được"; return; }
                        Walk(def, m * br.BlockTransform, layer, def.IsFromExternalReference ? def.Name : xref, depth + 1);
                        continue;
                    }
                    bool text = e is DBText || e is MText;
                    bool ia = !text && In(ga, layer, xref), ib = !text && In(gb, layer, xref);
                    if (!text && !ia && !ib) continue;
                    if (e is AttributeDefinition) continue;
                    Entity c = null;
                    try
                    {
                        c = depth == 0 ? e : e.GetTransformedCopy(m);
                        if (text)
                        {
                            var at = c is DBText dt ? dt.Position : ((MText)c).Location;
                            texts.Add(new PlanText { X = at.X, Y = at.Y, Text = c is DBText t1 ? LegacyText.Of(t1) : LegacyText.Of((MText)c), Layer = layer });
                            continue;
                        }
                        var segs = Lines(c, Acad.H(id), layer);
                        if (w != null) segs.RemoveAll(s => Math.Max(s.X1, s.X2) < w[0] || Math.Min(s.X1, s.X2) > w[2] || Math.Max(s.Y1, s.Y2) < w[1] || Math.Min(s.Y1, s.Y2) > w[3]);
                        if (ia) sa.AddRange(segs);
                        if (ib) sb.AddRange(segs);
                    }
                    catch (Exception) { skipped++; }
                    finally { if (c != null && !ReferenceEquals(c, e)) c.Dispose(); }
                }
            }
            Walk(ctx.SpaceFor(p.Str("layout", null)), Matrix3d.Identity, null, null, 0);
            if (stop != null) throw ToolException.Invalid($"find_crossings: {stop} nên chưa có danh sách đủ. Chia vùng bằng window.");
            if (sa.Count == 0 || sb.Count == 0) throw ToolException.Invalid($"find_crossings: nhóm {(sa.Count == 0 ? "a" : "b")} không có nét nào đang hiện. Layer trong nền viết \"TÊN-NỀN|layer\" hoặc truyền xref. Xem list_layers.");
            double mm = CadProfile.Units((int)ctx.Db.Insunits).mm, unit = mm > 0 ? 1 / mm : 1;
            var found = Crossings.Find(sa, sb, p.Has("merge") ? p.Positive("merge") : 0, 20000, out bool full);
            if (w != null) found.RemoveAll(c => c.X < w[0] || c.X > w[2] || c.Y < w[1] || c.Y > w[3]);
            Crossings.AttachLevels(found, texts, p.Has("level_radius") ? p.Positive("level_radius") : 1500 * unit);
            _lastTable = (ctx.Doc.Name, Crossings.Table(found, p.Str("title", null)));
            int limit = p.Int("limit", 100, 1, 500);
            var r = new Dictionary<string, object>
            {
                ["count"] = found.Count,
                ["crossings"] = found.Take(limit).Select((c, i) => (object)new Dictionary<string, object>
                {
                    ["no"] = i + 1, ["at"] = new List<object> { Acad.R(c.X), Acad.R(c.Y) }, ["a"] = c.A.Layer + " " + c.A.Handle, ["b"] = c.B.Layer + " " + c.B.Handle, ["overlap"] = c.Overlap,
                    ["levels"] = c.Levels.Select(l => (object)(l.text.Text.Trim() + " (" + l.text.Layer + ")")).ToList(),
                }).ToList(),
                ["note"] = "Plan view only, not a 3D clash check. levels = elevation notes written nearby, not proof of the real height: say so. No levels = no note nearby. export_excel writes the full list.",
                ["summary"] = $"{found.Count} chỗ giao cắt",
            };
            if (!full) r["truncated"] = "Quá nhiều giao điểm: danh sách chưa đủ, chia vùng bằng window hoặc đặt merge.";
            if (skipped > 0) r["skipped"] = $"{skipped} đối tượng không đổi được tọa độ, chưa xét";
            if (found.Count > limit) r["more"] = found.Count - limit;
            return r;
        }

        private static (List<string> layers, string xref) Group(Params p, string name)
        {
            var g = p.Obj(name);
            return (g.Strings("layers", 1), g.Str("xref", null));
        }

        private static bool In((List<string> layers, string xref) g, string layer, string xref)
        {
            if (g.xref != null && !g.xref.Equals(xref ?? "", StringComparison.OrdinalIgnoreCase)) return false;
            string bare = layer.Substring(layer.LastIndexOf('|') + 1);
            return g.layers.Any(l => Quantities.Like(l.Contains("|") ? layer : bare, l));
        }

        /// <summary>Nét của một đối tượng; elip, spline chia nhỏ theo tham số.</summary>
        private static List<PlanSeg> Lines(Entity e, string handle, string layer)
        {
            var s = ToShape(e);
            var r = Crossings.Segments(s, handle, layer);
            if (r.Count > 0 || !(e is Curve c) || e is Xline || e is Ray) return r;
            double from = c.StartParam, to = c.EndParam;
            const int n = 72;
            var prev = c.GetPointAtParameter(from);
            for (int i = 1; i <= n; i++)
            {
                var q = c.GetPointAtParameter(i == n ? to : from + (to - from) * i / n);
                r.Add(new PlanSeg { X1 = prev.X, Y1 = prev.Y, X2 = q.X, Y2 = q.Y, Handle = handle, Layer = layer });
                prev = q;
            }
            return r;
        }

        // ------------------------------------------------------------------ đổi font cũ

        private static object ConvertFonts(ToolContext ctx, Params p)
        {
            bool apply = p.Str("action", "preview") == "apply";
            string font = p.Str("font", null);
            var styles = new Dictionary<ObjectId, (TextStyleTableRecord st, VnEncoding enc, string old)>();
            foreach (ObjectId id in (TextStyleTable)ctx.Tr.GetObject(ctx.Db.TextStyleTableId, OpenMode.ForRead))
            {
                var st = (TextStyleTableRecord)ctx.Tr.GetObject(id, OpenMode.ForRead);
                if (st.IsDependent) continue;
                string old = string.IsNullOrWhiteSpace(st.Font.TypeFace) ? st.FileName : st.Font.TypeFace;
                var enc = LegacyVietnamese.OfFont(old);
                if (enc != VnEncoding.None) styles[id] = (st, enc, old);
            }
            int total = 0;
            var samples = new List<object>();
            var changed = new List<object>();
            var blocked = new List<string>();
            var keep = new HashSet<ObjectId>();     // kiểu chữ còn chữ chưa đổi được: không đổi font của nó
            var counts = new Dictionary<string, int>();
            var work = new List<(ObjectId style, Action run)>();
            VnEncoding Enc(ObjectId style) => styles.TryGetValue(style, out var x) ? x.enc : VnEncoding.None;

            void Note(string kind, string text, Entity top, string why, ObjectId style)
            {
                if (why != null) { blocked.Add($"{Acad.H(top.ObjectId)}: {why}"); if (!style.IsNull) keep.Add(style); return; }
                total++;
                counts[kind] = counts.TryGetValue(kind, out var n) ? n + 1 : 1;
                if (samples.Count < 20 && !string.IsNullOrWhiteSpace(text)) samples.Add(text.Length > 80 ? text.Substring(0, 80) : text);
            }
            // chữ thường: đọc ra Unicode; chữ có trường tự động (FIELD) thì ghi vào sẽ mất trường
            void Plain(DBText t, Entity top, string kind)
            {
                var enc = Enc(t.TextStyleId);
                if (t is AttributeReference ar && ar.IsMTextAttribute)
                {
                    using (var m = ar.MTextAttribute)
                    {
                        if (!LegacyVietnamese.MTextIsLegacy(m.Contents, enc)) return;
                        string to = LegacyVietnamese.ToUnicodeMText(m.Contents, enc, font, out bool un);
                        Note(kind, LegacyVietnamese.MTextPlain(m.Contents, enc).Text, top, un ? "không chắc bảng mã" : null, t.TextStyleId);
                        if (!un) work.Add((t.TextStyleId, () => { ar.UpgradeOpen(); using (var m2 = ar.MTextAttribute) { m2.Contents = to; ar.MTextAttribute = m2; } }));
                    }
                    return;
                }
                if (enc == VnEncoding.None) return;
                string raw = t.TextString;
                var v = LegacyVietnamese.Decode(raw, enc);
                string why = v.Unsure ? "không chắc bảng mã" : t.HasFields && v.Text != raw ? "chữ có trường tự động (FIELD)" : null;
                Note(kind, v.Text, top, why, t.TextStyleId);
                if (why == null && v.Text != raw) work.Add((t.TextStyleId, () => { t.UpgradeOpen(); t.TextString = v.Text; if (t.Justify != AttachmentPoint.BaseLeft) t.AdjustAlignment(ctx.Db); }));
            }
            void Rich(string contents, ObjectId style, Entity top, string kind, bool fields, Action<string> write)
            {
                var enc = Enc(style);
                if (string.IsNullOrEmpty(contents) || !LegacyVietnamese.MTextIsLegacy(contents, enc)) return;
                string to = LegacyVietnamese.ToUnicodeMText(contents, enc, font, out bool un);
                Note(kind, LegacyVietnamese.MTextPlain(contents, enc).Text, top, un ? "không chắc bảng mã" : fields && to != contents ? "chữ có trường tự động (FIELD)" : null, style);
                if (!un && to != contents && !fields) work.Add((style, () => { top.UpgradeOpen(); write(to); }));
            }
            var locked = new HashSet<ObjectId>();
            foreach (ObjectId id in (LayerTable)ctx.Tr.GetObject(ctx.Db.LayerTableId, OpenMode.ForRead)) if (((LayerTableRecord)ctx.Tr.GetObject(id, OpenMode.ForRead)).IsLocked) locked.Add(id);
            foreach (ObjectId bid in (BlockTable)ctx.Tr.GetObject(ctx.Db.BlockTableId, OpenMode.ForRead))
            {
                var btr = (BlockTableRecord)ctx.Tr.GetObject(bid, OpenMode.ForRead);
                if (btr.IsFromExternalReference || btr.IsDependent || btr.Name.StartsWith("*D", StringComparison.OrdinalIgnoreCase) || btr.Name.StartsWith("*T", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (ObjectId id in btr)
                {
                    if (!(ctx.Tr.GetObject(id, OpenMode.ForRead) is Entity e)) continue;
                    int before = work.Count, seenTotal = total;
                    switch (e)
                    {
                        case AttributeDefinition ad when ad.IsMTextAttributeDefinition: Note("", null, ad, Enc(ad.TextStyleId) == VnEncoding.None ? null : "ô thuộc tính nhiều dòng trong block", ad.TextStyleId); total = seenTotal; break;
                        case DBText t: Plain(t, t, t is AttributeDefinition ? "ô trong block" : "chữ"); break;
                        case MText m: Rich(m.Contents, m.TextStyleId, m, "đoạn chữ", m.HasFields, s => m.Contents = s); break;
                        case Dimension d: Rich(d.DimensionText, d.TextStyleId, d, "kích thước", false, s => { d.DimensionText = s; d.RecomputeDimensionBlock(true); }); break;
                        case MLeader ml when ml.ContentType == ContentType.MTextContent:
                            using (var mt = ml.MText) if (mt != null) Rich(mt.Contents, mt.TextStyleId, ml, "ghi chú có mũi tên", mt.HasFields, s => { using (var m2 = ml.MText) { m2.Contents = s; ml.MText = m2; } });
                            break;
                        case Table tb:
                            for (int r0 = 0; r0 < tb.Rows.Count; r0++)
                                for (int c0 = 0; c0 < tb.Columns.Count; c0++)
                                {
                                    int r1 = r0, c1 = c0;
                                    ObjectId ts = ObjectId.Null;
                                    try { ts = tb.Cells[r0, c0].TextStyleId ?? ObjectId.Null; } catch (Exception) { }
                                    Rich(tb.Cells[r0, c0].TextString, ts, tb, "ô bảng", false, s => tb.Cells[r1, c1].TextString = s);
                                }
                            break;
                        case BlockReference br:
                            foreach (ObjectId aid in br.AttributeCollection) if (ctx.Tr.GetObject(aid, OpenMode.ForRead) is AttributeReference ar) Plain(ar, br, "ô khung tên / block");
                            break;
                    }
                    if ((work.Count > before || total > seenTotal) && locked.Contains(e.LayerId)) blocked.Add($"{Acad.H(id)}: layer {e.Layer} đang khóa");
                    else if (work.Count > before && btr.IsLayout) changed.Add(Acad.H(id));
                }
            }
            var fonts = styles.Select(s => (object)$"{s.Value.st.Name}: {s.Value.old} → {(s.Value.enc == VnEncoding.Unsure || keep.Contains(s.Key) ? "giữ nguyên" : font ?? LegacyVietnamese.UnicodeFont(s.Value.old))}").ToList();
            var res = new Dictionary<string, object> { ["texts"] = total, ["by_kind"] = counts.ToDictionary(k => k.Key, k => (object)k.Value), ["styles"] = fonts, ["samples"] = samples };
            if (blocked.Count > 0) { res["not_converted"] = blocked.Take(40).Cast<object>().ToList(); res["not_converted_count"] = blocked.Count; }
            if (!apply)
            {
                res["next"] = total == 0 ? "No legacy-font text found." : "Nothing changed yet. Show the user the count and a few samples, then request_confirmation with tool = \"convert_fonts\"; after the yes call convert_fonts action apply with the same font.";
                res["summary"] = $"{total} chữ font cũ";
                return res;
            }
            if (total == 0) throw ToolException.Invalid("convert_fonts: không có chữ font cũ nào.");
            if (blocked.Any(b => b.EndsWith("đang khóa", StringComparison.Ordinal))) throw ToolException.Invalid("convert_fonts: còn chữ nằm trên layer khóa (" + string.Join("; ", blocked.Where(b => b.EndsWith("đang khóa", StringComparison.Ordinal)).Take(5)) + "). Chưa đổi gì; hỏi người dùng để mở khóa.");
            // cả kiểu chữ đổi font cùng lúc: còn một chữ chưa đổi được thì chữ đó thành ký tự lạ, nên giữ nguyên cả kiểu
            if (keep.Any(k => Enc(k) != VnEncoding.Unsure) && !p.Bool("skip_blocked", false))
                throw ToolException.Invalid($"convert_fonts: có chữ chưa đổi được ({string.Join("; ", blocked.Take(5))}). Chưa đổi gì. Hỏi người dùng: sửa tay các chữ đó trước, hay truyền skip_blocked: true để giữ nguyên các kiểu chữ dính tới chúng.");
            foreach (var (style, run) in work) if (!keep.Contains(style)) run();
            foreach (var s in styles.Where(s => s.Value.enc != VnEncoding.Unsure && !keep.Contains(s.Key)))
            {
                s.Value.st.UpgradeOpen();
                var f = s.Value.st.Font;
                s.Value.st.Font = new Autodesk.AutoCAD.GraphicsInterface.FontDescriptor(font ?? LegacyVietnamese.UnicodeFont(s.Value.old), f.Bold, f.Italic, 0, 0);
            }
            ctx.NeedsRegen = true;
            res["handles"] = changed;
            res["next"] = "Widths changed with the font: run verify_drawing (overlapping text) and look at the sheets with capture_view.";
            res["summary"] = $"đổi {total} chữ sang Unicode";
            return res;
        }
    }
}
