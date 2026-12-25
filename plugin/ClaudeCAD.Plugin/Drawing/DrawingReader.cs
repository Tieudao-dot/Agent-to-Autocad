using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>Đối tượng đọc được để kiểm theo bộ quy tắc.</summary>
    public sealed class DrawingRead
    {
        public List<VShape> Shapes = new List<VShape>();
        public long Total;
        public double MmPerUnit = 1;
        public bool NoUnits;
        public string Error;
        public List<string> Notes = new List<string>();
    }

    /// <summary>
    /// Đọc bản vẽ để kiểm theo bộ quy tắc (FB-15): Model, nội dung block lồng nhau, bản vẽ nền (xref) đã nạp, các trang in. Mỗi block chỉ mở
    /// một lần dù chèn bao nhiêu chỗ (<see cref="NestedShapes"/> suy ra từng chỗ). Gọi trên luồng chính AutoCAD.
    /// </summary>
    public static class DrawingReader
    {
        // FB-6: phần đã đọc của bản vẽ nền, giữ cho bản vẽ vừa kiểm (đổi bản vẽ thì đọc lại một lần). Chỉ luồng chính đụng tới.
        private static XrefReadCache<ObjectId> _xrefCache;
        private static string _xrefCacheOf;

        private static XrefReadCache<ObjectId> CacheFor(Database db, Transaction tr)
        {
            string of = db.UnmanagedObject.ToInt64().ToString(CultureInfo.InvariantCulture) + "|" + db.FingerprintGuid;
            if (_xrefCache == null || _xrefCacheOf != of) { _xrefCache = new XrefReadCache<ObjectId>(); _xrefCacheOf = of; }
            _xrefCache.Validate(XrefStamp(db, tr));
            return _xrefCache;
        }

        private static string XrefStamp(Database db, Transaction tr)
        {
            var sb = new System.Text.StringBuilder();
            foreach (ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
            {
                if (!(tr.GetObject(id, OpenMode.ForRead) is BlockTableRecord btr) || !(btr.IsFromExternalReference || btr.IsFromOverlayReference)) continue;
                sb.Append(btr.Name).Append('|').Append(btr.PathName);
                try
                {
                    var path = DrawingService.XrefFile(btr);
                    if (string.IsNullOrEmpty(path) || !File.Exists(path)) path = HostApplicationServices.Current.FindFile(btr.PathName, db, FindFileHint.Default);
                    var f = new FileInfo(path);
                    sb.Append('|').Append(f.LastWriteTimeUtc.Ticks).Append('|').Append(f.Length);
                }
                catch (Exception) { }   // không tìm thấy file: dấu theo tên và đường dẫn
                sb.Append(';');
            }
            return sb.ToString();
        }

        /// <param name="handles">null = cả bản vẽ; khác null = các đối tượng này (kèm phần trong block của chúng).</param>
        public static DrawingRead Read(Document doc, List<string> handles, int max)
        {
            var r = new DrawingRead();
            if (doc == null || doc.IsDisposed) { r.Error = "không có bản vẽ nào đang mở"; return r; }
            var db = doc.Database;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int reused = 0;
            try
            {
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    XrefReadCache<ObjectId> cache = null;
                    try { cache = CacheFor(db, tr); }
                    catch (Exception ex) { Logger.Warn("xref cache: " + ex.Message); }   // đọc lại như cũ
                    var c = new Reader(tr, max, cache);
                    var items = new List<BlockItem>();
                    int unread = 0;
                    if (handles != null)
                    {
                        var ids = new List<ObjectId>();
                        foreach (var h in handles)
                            if (long.TryParse(h, NumberStyles.HexNumber, null, out var hv) && db.TryGetObjectId(new Handle(hv), out var id) && !id.IsErased) ids.Add(id);
                        unread = c.Add(ids, items, 0, false);
                    }
                    else
                    {
                        unread = c.Add(((BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead)).Cast<ObjectId>(), items, 0, false);
                        foreach (DBDictionaryEntry e in (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead))
                        {
                            if (!(tr.GetObject(e.Value, OpenMode.ForRead) is Layout lo) || lo.ModelType) continue;
                            var sheet = new List<BlockItem>();
                            unread += c.Add(((BlockTableRecord)tr.GetObject(lo.BlockTableRecordId, OpenMode.ForRead)).Cast<ObjectId>(), sheet, 0, false);
                            foreach (var i in sheet) { i.Shape.Layout = lo.LayoutName; i.Shape.PaperMm = lo.PlotPaperUnits == PlotPaperUnit.Inches ? 25.4 : 1; }
                            items.AddRange(sheet);
                        }
                    }
                    c.ReadContents();
                    reused = c.Reused;
                    var all = NestedShapes.Expand(items, max);
                    r.Shapes = all.Shapes;
                    r.Total = all.Total + unread;
                    r.Notes = all.Notes;
                    tr.Commit();
                }
                r.MmPerUnit = MmPerUnit(db.Insunits);
                r.NoUnits = db.Insunits == UnitsValue.Undefined;
            }
            catch (Exception ex) { Logger.Warn("rule check: " + ex.Message); r.Error = ErrorText.Reason(ex); }
            if (handles == null) Logger.Info($"rule read: {r.Shapes.Count} object(s), {reused} reused from xrefs, {watch.ElapsedMilliseconds} ms");
            return r;
        }

        private static double MmPerUnit(UnitsValue u)
        {
            switch (u)
            {
                case UnitsValue.Centimeters: return 10;
                case UnitsValue.Meters: return 1000;
                case UnitsValue.Inches: return 25.4;
                case UnitsValue.Feet: return 304.8;
                case UnitsValue.Decimeters: return 100;
                default: return 1;
            }
        }

        private sealed class Reader
        {
            private readonly Transaction _tr;
            private readonly Dictionary<ObjectId, BlockContent> _known = new Dictionary<ObjectId, BlockContent>();
            /// <summary>
            /// Nội dung block còn phải mở, bản vẽ nền sau cùng: hết mức thì phần chưa đọc là nền, không phải phần vẽ trực tiếp.
            /// </summary>
            private readonly Queue<(BlockContent c, ObjectId btr, int depth)> _blocks = new Queue<(BlockContent, ObjectId, int)>(), _xrefs = new Queue<(BlockContent, ObjectId, int)>();
            private int _left;   // số đối tượng còn được mở (đọc nền rất lớn không làm đứng AutoCAD)

            private readonly XrefReadCache<ObjectId> _cache;
            private readonly Dictionary<BlockContent, ObjectId> _ids = new Dictionary<BlockContent, ObjectId>();

            /// <summary>Số đối tượng của nền lấy lại từ lần đọc trước.</summary>
            public int Reused { get; private set; }

            public Reader(Transaction tr, int max, XrefReadCache<ObjectId> cache) { _tr = tr; _left = max; _cache = cache; }

            /// <summary>Trả số đối tượng chưa đọc vì hết mức.</summary>
            public int Add(IEnumerable<ObjectId> ids, List<BlockItem> to, int depth, bool inXref)
            {
                int skipped = 0;
                foreach (var id in ids)
                {
                    if (_left <= 0) { skipped++; continue; }
                    _left--;
                    try { One(id, to, depth, inXref); }
                    catch (Exception) { }   // một đối tượng lạ / hỏng không làm hỏng cả lần kiểm
                }
                return skipped;
            }

            private void One(ObjectId id, List<BlockItem> to, int depth, bool inXref)
            {
                if (!(_tr.GetObject(id, OpenMode.ForRead) is Entity e) || e is Viewport) return;
                if (e.Layer.Equals(RuleGate.MarkLayer, StringComparison.OrdinalIgnoreCase)) return;
                if (e is AttributeDefinition ad && !ad.Constant) return;   // mẫu nhập: chữ thật nằm ở thuộc tính của từng chỗ chèn
                var item = new BlockItem { Shape = DrawingService.ToShape(e) };
                to.Add(item);
                if (!(e is BlockReference br)) return;
                item.Shape.Block = ((BlockTableRecord)_tr.GetObject(br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord, OpenMode.ForRead)).Name;
                var m = br.BlockTransform;
                item.Matrix = new Affine2(m[0, 0], m[1, 0], m[0, 1], m[1, 1], m[0, 3], m[1, 3]);
                item.Content = Content(br.BlockTableRecord, item.Shape.Block, depth + 1, inXref);
                foreach (ObjectId aid in br.AttributeCollection)
                    if (_tr.GetObject(aid, OpenMode.ForRead) is AttributeReference at && !at.Invisible) to.Add(new BlockItem { Shape = DrawingService.ToShape(at) });
            }

            private BlockContent Content(ObjectId btrId, string name, int depth, bool inXref)
            {
                if (_known.TryGetValue(btrId, out var c)) return c;
                var btr = (BlockTableRecord)_tr.GetObject(btrId, OpenMode.ForRead);
                bool xref = btr.IsFromExternalReference || btr.IsFromOverlayReference;
                c = _known[btrId] = new BlockContent { Name = name, XrefFile = xref ? FileOf(btr) : null };
                _ids[c] = btrId;
                if (xref && (btr.IsUnloaded || !btr.IsResolved)) { c.Problem = "chưa nạp hoặc không tìm thấy file"; return c; }
                if (depth > NestedShapes.MaxDepth) { c.Problem = $"lồng quá {NestedShapes.MaxDepth} cấp"; return c; }
                (xref || inXref ? _xrefs : _blocks).Enqueue((c, btrId, depth));
                return c;
            }

            public void ReadContents()
            {
                while (_blocks.Count + _xrefs.Count > 0)
                {
                    bool fromXref = _blocks.Count == 0;
                    var (c, id, depth) = fromXref ? _xrefs.Dequeue() : _blocks.Dequeue();
                    var btr = (BlockTableRecord)_tr.GetObject(id, OpenMode.ForRead);
                    if (!fromXref || _cache == null) c.Unread = Add(btr.Cast<ObjectId>(), c.Items, depth, fromXref);
                    else ReadXref(c, id, btr, depth);
                }
            }

            /// <summary>Block của bản vẽ nền: danh sách đối tượng chưa đổi thì lấy lại phần đã đọc, không mở lại từng đối tượng.</summary>
            private void ReadXref(BlockContent c, ObjectId id, BlockTableRecord btr, int depth)
            {
                long signature = 17;
                // đối tượng của nền giữ nguyên handle khi nạp lại (handle là của file nền), chỉ ObjectId đổi
                foreach (ObjectId oid in btr) signature = unchecked((signature * 1000003 + oid.Handle.Value) * 1000003 + oid.OldIdPtr.ToInt64());
                var hit = _cache.Find(id, signature, _left);
                if (hit != null)
                {
                    foreach (var i in hit.Items)
                    {
                        var item = new BlockItem { Shape = i.Shape, Matrix = i.Matrix };
                        if (i.HasChild)
                            try { item.Content = Content(i.Child, i.Shape.Block, depth + 1, true); }
                            catch (Exception) { }
                        c.Items.Add(item);
                    }
                    c.Unread = hit.Unread;
                    _left -= Math.Min(hit.Read, _left);   // cùng mức như đọc thật, để phần còn lại được chia như cũ
                    Reused += hit.Items.Count;
                    return;
                }
                int before = _left;
                c.Unread = Add(btr.Cast<ObjectId>(), c.Items, depth, true);
                var entry = new CachedContent<ObjectId> { Signature = signature, Read = before - _left, Unread = c.Unread };
                foreach (var i in c.Items)
                {
                    var kept = new CachedItem<ObjectId> { Shape = i.Shape, Matrix = i.Matrix };
                    if (i.Content != null && _ids.TryGetValue(i.Content, out var child)) { kept.HasChild = true; kept.Child = child; }
                    entry.Items.Add(kept);
                }
                _cache.Store(id, entry);
            }

            private static string FileOf(BlockTableRecord btr)
            {
                try { var n = Path.GetFileName(btr.PathName); if (!string.IsNullOrEmpty(n)) return n; } catch (Exception) { }
                return btr.Name;
            }
        }
    }
}
