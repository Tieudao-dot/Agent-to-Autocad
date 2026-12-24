using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.Drawing
{
    // Bản vẽ shop trong file đang mở (docs/ke-hoach-ve-shop.md, việc 4a và 5): đổi khung tên, bảng danh mục, bảng khối lượng, đánh số, xuất Excel.
    public static partial class DrawingService
    {
        /// <summary>Dữ liệu shop của dự án đang gắn với đoạn chat; null = không có dự án (chỉ làm trên bản vẽ đang mở).</summary>
        public static Func<ShopStore> Shop;
        /// <summary>Phần trình bày tờ của chuẩn dự án; null = chưa chốt.</summary>
        public static Func<SheetStandard> ProjectSheet;
        /// <summary>Đường dẫn đầy đủ → đường dẫn trong dự án; null = ngoài dự án.</summary>
        public static Func<string, string> ProjectPath;

        private const string TableKey = "CLAUDECAD_TABLE";
        public const int CollectSeconds = 60;

        // kết quả shop_table gần nhất, để export_excel khỏi phải tính lại
        private static (string drawing, TableData table) _lastTable;

        private static void RegisterShop(ToolDispatcher d)
        {
            d.Register("update_sheet", true, UpdateSheet);
            d.Register(new ToolDef("shop_table", false, ShopTable) { WritesWhen = p => p.Bool("refresh", false) || p.Str("to", "answer") == "drawing" });
            d.Register("number_blocks", true, NumberBlocks);
            RegisterComments(d);
            d.Register(new ToolDef("export_excel", false, ExportExcel, batchForbidden: true));
        }

        private static ShopStore StoreOf(ToolContext ctx) => ProjectPath?.Invoke(ctx.Doc.Name) == null ? null : Shop?.Invoke();

        // ------------------------------------------------------------------ khung tên

        private static (BlockReference br, TitleBlock title, string layout) FindTitle(ToolContext ctx, Params p, string tool)
        {
            var std = ProjectSheet?.Invoke();
            if (p.Has("handle"))
            {
                var br0 = GetBlockRef(ctx, p.Handle("handle"), true);
                var t0 = SheetInfo.Read(FolderCadTools.Map(br0, ctx.Tr), std?.TitleTags) ?? throw ToolException.Invalid($"{tool}: block này không có ô thuộc tính nào.");
                var owner = (BlockTableRecord)ctx.Tr.GetObject(br0.OwnerId, OpenMode.ForRead);
                return (br0, t0, owner.IsLayout ? ((Layout)ctx.Tr.GetObject(owner.LayoutId, OpenMode.ForRead)).LayoutName : "Model");
            }
            string layout = p.Str("layout", LayoutManager.Current.CurrentLayout);
            var ents = new List<CadEntity>();
            foreach (ObjectId id in ctx.SpaceFor(layout))
                if (ctx.Tr.GetObject(id, OpenMode.ForRead) is BlockReference b) ents.Add(FolderCadTools.Map(b, ctx.Tr));
            var titles = SheetInfo.TitleBlocks(ents, std?.TitleBlock, std?.TitleTags);
            if (titles.Count == 0) throw ToolException.Invalid($"{tool}: trang \"{layout}\" không có khung tên nhận ra được (chữ rời, nằm trong nền, hoặc tên ô lạ). Truyền handle của block khung tên, hoặc sửa chữ bằng edit_text.");
            if (titles.Count > 1) throw ToolException.Invalid($"{tool}: trang \"{layout}\" có {titles.Count} khung tên: " + string.Join("; ", titles.Take(20).Select(t => $"{t.Handle} = {t.Number} {t.Name}")) + ". Truyền handle của khung cần sửa.");
            return (GetBlockRef(ctx, titles[0].Handle, true), titles[0], layout);
        }

        private static object UpdateSheet(ToolContext ctx, Params p)
        {
            var (br, title, layout) = FindTitle(ctx, p, "update_sheet");
            var set = p.Obj("set").Raw;
            var values = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            var changed = new Dictionary<string, object>();
            foreach (var kv in set)
            {
                string tag = title.Tags.TryGetValue(kv.Key, out var t) ? t : title.Attributes.Select(a => a.Key).FirstOrDefault(a => a.Equals(kv.Key, StringComparison.OrdinalIgnoreCase));
                if (tag == null) throw ToolException.Invalid($"update_sheet: khung tên không có ô \"{kv.Key}\". Các ô: " + string.Join(", ", title.Attributes.Select(a => a.Key)) + ". Đã nhận ra: " + string.Join(", ", title.Tags.Select(x => x.Key + " = " + x.Value)) + ".");
                values[tag] = kv.Value;
                changed[kv.Key] = new List<object> { title.Attributes.First(a => a.Key.Equals(tag, StringComparison.OrdinalIgnoreCase)).Value, Convert.ToString(kv.Value, System.Globalization.CultureInfo.InvariantCulture) };
            }
            var done = WriteAttributes(ctx, br, values, "update_sheet");
            var r = new Dictionary<string, object> { ["handles"] = new List<object> { Acad.H(br.ObjectId) }, ["layout"] = layout, ["changed"] = changed };
            if (done.Count < values.Count) r["not_written"] = values.Keys.Where(k => !done.Contains(k)).Cast<object>().ToList();
            string tab = p.Str("rename_tab", null);
            if (tab != null)
            {
                if (layout.Equals("Model", StringComparison.OrdinalIgnoreCase)) throw ToolException.Invalid("update_sheet: khung tên này nằm trong Model, không có tab để đổi tên.");
                ValidateSymbolName(tab.Trim(), "layout");
                var lo = FindLayout(ctx.Tr, ctx.Db, layout, OpenMode.ForWrite);
                if (!tab.Trim().Equals(layout, StringComparison.OrdinalIgnoreCase) && LayoutManager.Current.LayoutExists(tab.Trim())) throw ToolException.Invalid($"Đã có layout '{tab.Trim()}'.");
                lo.LayoutName = tab.Trim();
                r["layout"] = tab.Trim();
            }
            var stale = new List<string>();
            int tables = RefreshTables(ctx, "sheets", null, stale);
            if (StoreOf(ctx) != null) tables += RefreshTables(ctx, "revisions", null, stale);
            if (stale.Count > 0) r["tables_not_updated"] = stale.Cast<object>().ToList();
            var refs = RefreshPointers(ctx, null);
            if (refs.Count > 0) r["symbols_updated"] = refs;
            if (tables > 0) r["index_tables_updated"] = tables;
            if (StoreOf(ctx) != null) r["next"] = "Danh sách tờ chung của dự án: gọi folder_sheets action scan để cập nhật.";
            r["summary"] = $"{title.Number} · {string.Join(", ", changed.Keys)}";
            return r;
        }

        // ------------------------------------------------------------------ dữ liệu bảng

        /// <summary>Danh mục tờ: danh sách của dự án, riêng file đang mở thì lấy đúng nội dung đang có trên màn hình.</summary>
        private static TableData SheetTable(ToolContext ctx, string title, List<string> notes)
        {
            var std = ProjectSheet?.Invoke();
            string file = ProjectPath?.Invoke(ctx.Doc.Name);
            var rows = SheetScan.Rows(FolderCadTools.ReadDatabase(ctx.Db, ctx.Doc.Name, true, ctx.Tr), file ?? Path.GetFileName(ctx.Doc.Name), std, notes);
            var data = StoreOf(ctx)?.Load() ?? new ShopProject();
            data.ReplaceFile(file ?? Path.GetFileName(ctx.Doc.Name), rows);
            var list = data.Ordered().Where(s => s.Number.Trim().Length > 0 || s.Name.Trim().Length > 0).ToList();
            if (list.Count == 0) throw ToolException.Invalid("Chưa có tờ nào có số / tên để lập danh mục. " + string.Join("; ", notes.Take(5)));
            foreach (var i in SheetScan.Check(data).Where(i => i.code == "DUPLICATE_NUMBER" || i.code == "MISSING_NUMBER").Take(20)) notes.Add(i.message);
            return TableData.Sheets(list, title);
        }

        private sealed class Collected
        {
            public readonly List<CadEntity> Entities = new List<CadEntity>();
            public int Hidden, Xrefs, Uneven;
            public string Incomplete;
        }

        /// <summary>Đối tượng để cộng khối lượng: Model (hoặc một trang), có thể đi vào bản vẽ nền và vào trong block. Dài / diện tích đã nhân tỷ lệ chèn.</summary>
        private static Collected Collect(ToolContext ctx, string layout, bool xrefs, bool nested, bool hidden) => Collect(ctx.Tr, ctx.Db, ctx.SpaceFor(layout), xrefs, nested, hidden);

        private static Collected Collect(Transaction tr, Database db, BlockTableRecord space, bool xrefs, bool nested, bool hidden)
        {
            var res = new Collected();
            var sw = Stopwatch.StartNew();
            var off = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ObjectId id in (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead))
            {
                var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                if (l.IsOff || l.IsFrozen) off.Add(l.Name);
            }
            void Walk(BlockTableRecord btr, double k, int copies, string parentLayer, bool inXref, int depth)
            {
                foreach (ObjectId id in btr)
                {
                    if (res.Incomplete != null) return;
                    if (res.Entities.Count >= CadProfile.MaxEntities) { res.Incomplete = $"quá {CadProfile.MaxEntities} đối tượng"; return; }
                    if ((res.Entities.Count & 255) == 255 && sw.Elapsed.TotalSeconds > CollectSeconds) { res.Incomplete = $"đọc quá {CollectSeconds} giây"; return; }
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Entity e) || e is Viewport || e is AttributeDefinition) continue;
                    string layer = e.Layer == "0" && parentLayer != null ? parentLayer : e.Layer;
                    if (!hidden && (!e.Visible || off.Contains(layer))) { res.Hidden++; continue; }
                    CadEntity c;
                    try { c = FolderCadTools.Map(e, tr); } catch (Exception) { continue; }
                    c.Layer = layer.Substring(layer.LastIndexOf('|') + 1);
                    if (c.Block != null) c.Block = c.Block.Substring(c.Block.LastIndexOf('|') + 1);
                    c.Length *= k; c.Radius *= k; c.Area *= k * k; c.Copies *= copies;
                    if (!c.Xref) res.Entities.Add(c); else res.Xrefs++;
                    if (!(e is BlockReference br) || depth >= 8 || !(c.Xref ? xrefs : nested || (inXref && nested))) continue;
                    var sf = br.ScaleFactors;
                    double s = Math.Abs(sf.X);
                    if (Math.Abs(Math.Abs(sf.Y) - s) > s * 1e-6) res.Uneven++;
                    var def = (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead);
                    if (c.Xref && !def.IsResolved) { res.Incomplete = "bản vẽ nền " + def.Name + " chưa nạp được"; return; }
                    Walk(def, k * s, c.Copies, layer, inXref || c.Xref, depth + 1);
                }
            }
            Walk(space, 1, 1, null, false, 0);
            return res;
        }

        /// <summary>Phần đếm được trong Model của một file, không vào bản vẽ nền; kèm danh sách nền để cộng riêng, mỗi nền một lần.</summary>
        internal static FileQuantity ReadQuantities(string fullPath, bool nested, bool hidden) => FolderCadTools.WithDatabase(fullPath, false, (db, live) =>
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var c = Collect(tr, db, (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead), false, nested, hidden);
                var r = new FileQuantity { Entities = c.Entities, Hidden = c.Hidden, Uneven = c.Uneven, Incomplete = c.Incomplete, Mm = CadProfile.Units((int)db.Insunits).mm };
                foreach (ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
                {
                    var b = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    // chỉ nền gắn thẳng trong file này và đang được chèn; nền lồng bên trong do file nền kia khai
                    if (!b.IsFromExternalReference || b.Name.Contains("|") || b.GetBlockReferenceIds(true, false).Count == 0) continue;
                    r.Bases.Add((b.Name, FindXref(b.PathName, fullPath), b.IsFromOverlayReference));
                }
                tr.Commit();
                return r;
            }
        });

        internal static string FindXref(string path, string host)
        {
            try
            {
                string dir = Path.GetDirectoryName(host);
                foreach (var f in new[] { Path.IsPathRooted(path) ? path : Path.Combine(dir, path), Path.Combine(dir, Path.GetFileName(path)) })
                    if (File.Exists(f)) return Path.GetFullPath(f);
            }
            catch (Exception) { }
            return null;
        }

        internal static void SetLastTable(TableData t) => _lastTable = (Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument?.Name, t);

        private static TableData QuantityTable(ToolContext ctx, Dictionary<string, object> raw, List<string> notes, out List<QuantityRow> rows)
        {
            var p = new Params("shop_table", raw);
            var groups = p.Has("groups") ? p.Array("groups").OfType<Dictionary<string, object>>().Select(QuantityGroup.FromJson).ToList() : Quantities.Default();
            if (groups.Count == 0) throw ToolException.Invalid("shop_table: groups trống.");
            var c = Collect(ctx, p.Str("layout_source", null), p.Bool("xrefs", false), p.Bool("nested", false), p.Bool("hidden", false));
            if (c.Incomplete != null) throw ToolException.Invalid($"Chưa đọc hết bản vẽ ({c.Incomplete}) nên không cộng, tránh ra số thiếu.");
            double mm = p.Has("unit_mm") ? p.Positive("unit_mm") : CadProfile.Units((int)ctx.Db.Insunits).mm;
            rows = Quantities.Compute(c.Entities, groups, mm);
            notes.AddRange(Quantities.Doubts(rows));
            if (c.Hidden > 0) notes.Add($"Không tính {c.Hidden} đối tượng đang ẩn / trên layer tắt, đóng băng (hidden: true để tính)");
            if (c.Xrefs > 0 && !p.Bool("xrefs", false)) notes.Add($"Chưa tính {c.Xrefs} bản vẽ nền (xrefs: true để tính)");
            if (c.Uneven > 0) notes.Add($"{c.Uneven} block chèn co giãn lệch X / Y: chiều dài, diện tích bên trong lấy theo tỷ lệ X, cần kiểm lại");
            return TableData.Quantity(rows, p.Str("title", null));
        }

        private static TableData BuildTable(ToolContext ctx, Dictionary<string, object> raw, List<string> notes, out List<QuantityRow> rows)
        {
            rows = null;
            var p = new Params("shop_table", raw);
            switch (p.Str("kind"))
            {
                case "sheets": return SheetTable(ctx, p.Str("title", null), notes);
                case "quantities": return QuantityTable(ctx, raw, notes, out rows);
                case "revisions":
                {
                    var data = StoreOf(ctx)?.Load() ?? throw ToolException.Invalid("shop_table: bản vẽ này không thuộc dự án của đoạn chat nên không có danh sách lần sửa.");
                    if (!raw.TryGetValue("title_handle", out var h) || !(h is string)) raw["title_handle"] = h = FindTitle(ctx, new Params("shop_table", p.Has("layout_source") ? new Dictionary<string, object> { ["layout"] = p.Str("layout_source") } : new Dictionary<string, object>()), "shop_table").title.Handle;
                    string file = ProjectPath(ctx.Doc.Name);
                    var s = data.Sheets.FirstOrDefault(x => x.File.Equals(file, StringComparison.OrdinalIgnoreCase) && x.Handle.Equals((string)h, StringComparison.OrdinalIgnoreCase))
                        ?? throw ToolException.Invalid("shop_table: tờ này chưa có trong danh sách. Gọi folder_sheets scan trước.");
                    return ShopRecords.RevisionTable(s, p.Str("title", null));
                }
                case "submittals": return ShopRecords.SubmittalTable((StoreOf(ctx)?.Load() ?? throw ToolException.Invalid("shop_table: bản vẽ này không thuộc dự án của đoạn chat.")).Ordered(), p.Str("title", null));
                case "project_quantities":
                {
                    if (!(StoreOf(ctx)?.Load().Extra.TryGetValue("project_quantities", out var q) == true && q is Dictionary<string, object> qd)) throw ToolException.Invalid("shop_table: chưa có khối lượng cả bộ. Gọi folder_quantities trước.");
                    notes.Add("Số của lần chạy folder_quantities gần nhất; bản vẽ đã sửa thì chạy lại lệnh đó trước.");
                    return TableData.FromJson(qd);
                }
                default: throw ToolException.Invalid("shop_table: kind phải là sheets, quantities, revisions, submittals hoặc project_quantities.");
            }
        }

        // ------------------------------------------------------------------ shop_table

        /// <summary>Tham số quyết định nội dung bảng, nhớ trong bảng để cập nhật lại.</summary>
        private static readonly string[] ContentKeys = { "kind", "title", "groups", "xrefs", "nested", "hidden", "unit_mm", "layout_source", "title_handle" };

        private static object ShopTable(ToolContext ctx, Params p)
        {
            var notes = new List<string>();
            if (p.Bool("refresh", false))
            {
                var failed = new List<string>();
                int n = RefreshTables(ctx, p.Str("kind", null), notes, failed);
                if (n == 0 && failed.Count > 0) throw ToolException.Invalid("shop_table: " + string.Join("; ", failed.Take(5)));
                notes.InsertRange(0, failed);
                if (n == 0) throw ToolException.Invalid("Bản vẽ này chưa có bảng nào do shop_table chèn để cập nhật.");
                return new Dictionary<string, object> { ["tables_updated"] = n, ["notes"] = notes.Cast<object>().ToList(), ["summary"] = $"cập nhật {n} bảng" };
            }
            string to = p.Str("to", "answer");
            if (to != "answer" && to != "drawing") throw ToolException.Invalid("shop_table: to phải là answer hoặc drawing (Excel: export_excel sau khi có bảng).");
            var raw = ContentKeys.Where(p.Raw.ContainsKey).ToDictionary(k => k, k => p.Raw[k]);
            var t = BuildTable(ctx, raw, notes, out var rows);
            _lastTable = (ctx.Doc.Name, t);
            var r = new Dictionary<string, object> { ["title"] = t.Title, ["headers"] = t.Headers.Cast<object>().ToList(), ["row_count"] = t.Rows.Count, ["notes"] = notes.Cast<object>().ToList(), ["summary"] = $"{t.Title}: {t.Rows.Count} dòng" };
            r["rows"] = t.Rows.Take(200).Select(x => (object)x).ToList();
            if (rows != null) r["counted"] = rows.Take(200).Select(x => (object)new Dictionary<string, object> { ["name"] = x.Name, ["objects"] = x.Count, ["types"] = x.Types.ToDictionary(k => k.Key, k => (object)k.Value) }).ToList();
            if (to != "drawing") return r;

            string layout = p.Str("layout", null);
            bool paper = !string.IsNullOrEmpty(layout) && !layout.Equals("Model", StringComparison.OrdinalIgnoreCase);
            double th = p.Has("text_height") ? p.Positive("text_height") : paper ? 2.5 : 2.5 * PaperScale(ctx);
            var tb = new Table();
            tb.SetDatabaseDefaults(ctx.Db);
            tb.TableStyle = ctx.Db.Tablestyle;
            tb.Position = Acad.P3(p.Point("position"));
            tb.SetSize(t.Rows.Count + 2, t.Headers.Count);
            var id = Acad.Add(ctx, tb, p, defaults: false);
            FillTable(tb, t, th, true);
            Remember(ctx, tb, raw, th);
            r["handles"] = new List<object> { Acad.H(id) };
            r["size"] = new List<object> { Acad.R(tb.Width), Acad.R(tb.Height) };
            r.Remove("rows"); r.Remove("counted");
            return r;
        }

        private static void FillTable(Table tb, TableData t, double th, bool fresh)
        {
            int cols = t.Headers.Count, rows = t.Rows.Count + 2;
            if (!fresh)
            {
                if (tb.Columns.Count < cols) tb.InsertColumns(tb.Columns.Count, tb.Columns[tb.Columns.Count - 1].Width, cols - tb.Columns.Count);
                else if (tb.Columns.Count > cols) tb.DeleteColumns(cols, tb.Columns.Count - cols);
                if (tb.Rows.Count < rows) tb.InsertRows(tb.Rows.Count, tb.Rows[tb.Rows.Count - 1].Height, rows - tb.Rows.Count);
                else if (tb.Rows.Count > rows) tb.DeleteRows(rows, tb.Rows.Count - rows);
            }
            else
            {
                tb.SetRowHeight(th * 2);
                var w = t.ColumnWidths(th);
                for (int c = 0; c < cols; c++) tb.Columns[c].Width = w[c];
                try { tb.MergeCells(CellRange.Create(tb, 0, 0, 0, cols - 1)); } catch (Exception) { }
            }
            void Put(int r, int c, object v, double h, CellAlignment? a)
            {
                var cell = tb.Cells[r, c];
                string text = TableData.CellText(v);
                if ((cell.TextString ?? "") != text) cell.TextString = text;
                if (fresh || r >= 2) { cell.TextHeight = h; if (a.HasValue) cell.Alignment = a.Value; }
            }
            Put(0, 0, t.Title, th * 1.4, CellAlignment.MiddleCenter);
            for (int c = 0; c < cols; c++) Put(1, c, t.Headers[c], th, CellAlignment.MiddleCenter);
            for (int r = 0; r < t.Rows.Count; r++)
                for (int c = 0; c < cols; c++)
                {
                    object v = c < t.Rows[r].Count ? t.Rows[r][c] : "";
                    Put(r + 2, c, v, th, v is double && c > 0 ? CellAlignment.MiddleRight : c == 0 ? CellAlignment.MiddleCenter : CellAlignment.MiddleLeft);
                }
            tb.GenerateLayout();
        }

        private static void Remember(ToolContext ctx, Table tb, Dictionary<string, object> raw, double th)
        {
            WriteData(ctx.Tr, tb, TableKey, new Dictionary<string, object>(raw) { ["_th"] = th });
        }

        /// <summary>Dữ liệu của plugin gắn vào một đối tượng (đi theo khi chép, lưu, mở lại).</summary>
        internal static void WriteData(Transaction tr, DBObject o, string key, Dictionary<string, object> data)
        {
            if (o.ExtensionDictionary.IsNull) o.CreateExtensionDictionary();
            var dict = (DBDictionary)tr.GetObject(o.ExtensionDictionary, OpenMode.ForWrite);
            var rec = Record(data);
            dict.SetAt(key, rec);
            tr.AddNewlyCreatedDBObject(rec, true);
        }

        private static Xrecord Record(Dictionary<string, object> data)
        {
            string json = JsonCodec.Serialize(data);
            var values = new List<TypedValue>();
            for (int i = 0; i < json.Length; i += 250) values.Add(new TypedValue((int)DxfCode.Text, json.Substring(i, Math.Min(250, json.Length - i))));
            return new Xrecord { Data = new ResultBuffer(values.ToArray()) };
        }

        internal static Dictionary<string, object> ReadData(Transaction tr, DBObject o, string key) =>
            o.ExtensionDictionary.IsNull ? null : ReadData(tr, (DBDictionary)tr.GetObject(o.ExtensionDictionary, OpenMode.ForRead), key);

        private static Dictionary<string, object> ReadData(Transaction tr, DBDictionary dict, string key)
        {
            if (!dict.Contains(key) || !(tr.GetObject(dict.GetAt(key), OpenMode.ForRead) is Xrecord rec) || rec.Data == null) return null;
            try { return JsonCodec.ParseObject(string.Concat(rec.Data.AsArray().Select(v => v.Value as string))); } catch (Exception) { return null; }
        }

        private static Dictionary<string, object> Recall(ToolContext ctx, Table tb) => ReadData(ctx.Tr, tb, TableKey);

        /// <summary>Cập nhật mọi bảng shop_table đã chèn (kind = null: mọi loại). Vị trí, bề rộng cột người dùng đã chỉnh được giữ.</summary>
        private static int RefreshTables(ToolContext ctx, string kind, List<string> notes, List<string> failed)
        {
            int n = 0;
            foreach (DBDictionaryEntry entry in (DBDictionary)ctx.Tr.GetObject(ctx.Db.LayoutDictionaryId, OpenMode.ForRead))
            {
                var lo = (Layout)ctx.Tr.GetObject(entry.Value, OpenMode.ForRead);
                foreach (ObjectId id in (BlockTableRecord)ctx.Tr.GetObject(lo.BlockTableRecordId, OpenMode.ForRead))
                {
                    if (!(ctx.Tr.GetObject(id, OpenMode.ForRead) is Table tb)) continue;
                    var raw = Recall(ctx, tb);
                    if (raw == null || (kind != null && !(raw.TryGetValue("kind", out var k) && k as string == kind))) continue;
                    Acad.EnsureLayerUnlocked(ctx, tb, Acad.H(id));
                    double th = raw.TryGetValue("_th", out var h) && h is double hd && hd > 0 ? hd : 2.5;
                    raw.Remove("_th");
                    TableData t;
                    try { t = BuildTable(ctx, raw, notes ?? new List<string>(), out _); }
                    catch (ToolException ex)
                    {
                        // một bảng không tính lại được: giữ nguyên bảng đó và nói ra, không chặn việc đang làm
                        failed?.Add($"Bảng {Acad.H(id)} chưa cập nhật: {ex.Message}");
                        continue;
                    }
                    tb.UpgradeOpen();
                    FillTable(tb, t, th, false);
                    _lastTable = (ctx.Doc.Name, t);
                    n++;
                }
            }
            return n;
        }

        // ------------------------------------------------------------------ đánh số ký hiệu

        private static object NumberBlocks(ToolContext ctx, Params p)
        {
            string tag = p.Str("tag").Trim(), prefix = p.Str("prefix", "");
            int digits = p.Int("digits", 1, 1, 6);
            bool onlyEmpty = p.Bool("only_empty", false);
            var refs = new List<(BlockReference br, string old)>();
            var ids = p.Has("handles") ? p.Strings("handles", 1).Select(h => Acad.IdFromHandle(ctx.Db, h)).ToList() : ctx.SpaceFor(p.Str("layout", null)).Cast<ObjectId>().ToList();
            var blocks = p.Has("blocks") ? p.Strings("blocks", 1) : null;
            if (blocks == null && !p.Has("handles")) throw ToolException.Invalid("number_blocks: cần blocks (tên block) hoặc handles.");
            foreach (var id in ids)
            {
                if (!(ctx.Tr.GetObject(id, OpenMode.ForRead) is BlockReference br)) continue;
                var e = FolderCadTools.Map(br, ctx.Tr);
                if (blocks != null && !blocks.Any(b => Quantities.Like(e.Block, b))) continue;
                var a = e.Attributes?.Where(x => x.Key.Equals(tag, StringComparison.OrdinalIgnoreCase)).ToList();
                if (a == null || a.Count == 0) continue;
                refs.Add((br, (a[0].Value ?? "").Trim()));
            }
            if (refs.Count == 0) throw ToolException.Invalid($"number_blocks: không có block nào có ô \"{tag}\". Xem get_block_attributes.");
            var pts = refs.Select(r => new[] { r.br.Position.X, r.br.Position.Y }).ToList();
            double span = Math.Max(pts.Max(q => q[1]) - pts.Min(q => q[1]), pts.Max(q => q[0]) - pts.Min(q => q[0]));
            string order = p.Str("order", "rows");
            if (order != "rows" && order != "columns") throw ToolException.Invalid("order phải là rows hoặc columns.");
            var seq = BlockNumbering.Order(pts, order == "columns", p.Has("tolerance") ? p.Positive("tolerance") : span * 0.02);
            int next = p.Has("start") ? p.Int("start", 1, 0, 999999) : onlyEmpty ? BlockNumbering.Max(refs.Select(r => r.old), prefix) + 1 : 1;
            var taken = new HashSet<string>(onlyEmpty ? refs.Select(r => r.old.ToUpperInvariant()) : Enumerable.Empty<string>());
            var done = new List<object>();
            string first = null, last = null;
            foreach (int i in seq)
            {
                var (br, old) = refs[i];
                if (onlyEmpty && old.Length > 0) continue;
                string v;
                do v = BlockNumbering.Format(prefix, next++, digits); while (taken.Contains(v.ToUpperInvariant()));
                Acad.EnsureLayerUnlocked(ctx, br, Acad.H(br.ObjectId));
                WriteAttributes(ctx, br, new Dictionary<string, object> { [tag] = v }, "number_blocks");
                first = first ?? v; last = v;
                done.Add(Acad.H(br.ObjectId));
            }
            return new Dictionary<string, object> { ["handles"] = done, ["count"] = done.Count, ["first"] = first, ["last"] = last, ["kept"] = refs.Count - done.Count, ["summary"] = $"đánh số {done.Count} ký hiệu" };
        }

        // ------------------------------------------------------------------ xuất Excel

        /// <summary>Chỗ ghi file xuất: thư mục "Shop ClaudeCAD" của dự án, bản vẽ ngoài dự án thì cạnh bản vẽ. create = tạo thư mục nếu chưa có.</summary>
        public static string OutputFolder(string drawing, bool create)
        {
            var store = ProjectPath?.Invoke(drawing) == null ? null : Shop?.Invoke();
            if (store?.Folder != null) return create ? store.EnsureFolder() : store.Folder;
            string dir = null;
            try { if (Path.IsPathRooted(drawing ?? "")) dir = Path.GetDirectoryName(drawing); } catch (Exception) { }
            return string.IsNullOrEmpty(dir) || !Directory.Exists(dir) ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) : dir;
        }

        /// <summary>Tên người dùng / AI đưa → đường dẫn đầy đủ trong thư mục xuất (chỉ nhận tên file, không nhận đường dẫn).</summary>
        public static string ExcelPath(string name, string drawing, bool create = false)
        {
            string n = Path.GetFileName((name ?? "").Trim());
            if (n.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 5);
            n = new string(n.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c).ToArray()).Trim(' ', '.');
            if (n.Length == 0) n = Path.GetFileNameWithoutExtension(drawing) + "-bang";
            return Path.Combine(OutputFolder(drawing, create), n + ".xlsx");
        }

        private static object ExportExcel(ToolContext ctx, Params p)
        {
            var tables = new List<TableData>();
            if (p.Has("tables"))
                foreach (var h in p.Strings("tables", 1))
                {
                    if (!(Acad.GetEntity(ctx, h, false) is Table tb)) throw ToolException.Invalid($"{h} không phải bảng.");
                    tables.Add(FromTable(tb));
                }
            else if (_lastTable.table != null && _lastTable.drawing == ctx.Doc.Name) tables.Add(_lastTable.table);
            else throw ToolException.Invalid("export_excel: chưa có bảng nào. Gọi shop_table trước, hoặc truyền tables (handle của bảng trong bản vẽ).");
            string path = ExcelPath(p.Str("name", null), ctx.Doc.Name, true);
            bool there = File.Exists(path);
            try { SafeFile.WriteAllBytes(path, XlsxWriter.Write(tables)); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { throw ToolException.Invalid($"Không ghi được {path}: file đang mở trong Excel, hoặc thư mục không cho ghi. Nhờ người dùng đóng file rồi thử lại."); }
            Logger.Info("export_excel: " + Path.GetFileName(path) + $" ({tables.Count} bảng)");
            return new Dictionary<string, object> { ["output"] = path, ["replaced"] = there, ["tables"] = tables.Count, ["rows"] = tables.Sum(t => t.Rows.Count), ["summary"] = Path.GetFileName(path) };
        }

        /// <summary>Bảng bất kỳ trong bản vẽ → dữ liệu: hàng đầu gộp hết cột là tiêu đề, hàng kế là đầu cột. Số viết gọn thành số.</summary>
        private static TableData FromTable(Table tb)
        {
            int cols = tb.Columns.Count, r = 0;
            string Cell(int row, int c) => LegacyText.Read(tb, row, c).Text ?? "";
            var t = new TableData();
            if (tb.Rows.Count > 1 && Enumerable.Range(1, cols - 1).All(c => Cell(0, c).Length == 0) && cols > 1) { t.Title = Cell(0, 0); r = 1; }
            t.Headers = Enumerable.Range(0, cols).Select(c => Cell(r, c)).ToList();
            for (r++; r < tb.Rows.Count; r++)
                t.Rows.Add(Enumerable.Range(0, cols).Select(c =>
                {
                    string s = Cell(r, c).Trim();
                    // "007", "1.234,5" giữ nguyên là chữ để không đổi nghĩa
                    return double.TryParse(s, System.Globalization.NumberStyles.AllowLeadingSign | System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var d) && ProjectStandard.Num(d) == s ? (object)d : s;
                }).ToList());
            return t;
        }
    }
}
