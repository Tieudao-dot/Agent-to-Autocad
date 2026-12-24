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
        /// <param name="handles">null = cả bản vẽ; khác null = các đối tượng này (kèm phần trong block của chúng).</param>
        public static DrawingRead Read(Document doc, List<string> handles, int max)
        {
            var r = new DrawingRead();
            if (doc == null || doc.IsDisposed) { r.Error = "không có bản vẽ nào đang mở"; return r; }
            return Read(doc.Database, handles, max);
        }

        /// <summary>Một file của dự án, chỉ đọc, kể cả bản vẽ nền gắn trong đó (kiểm cả bộ).</summary>
        public static FileShapes ReadFile(string fullPath, int max) => FolderCadTools.WithDatabase(fullPath, true, (db, live) =>
        {
            var r = Read(db, null, max);
            var f = new FileShapes { Shapes = r.Shapes, MmPerUnit = r.MmPerUnit, Notes = r.Notes, Incomplete = r.Error ?? (r.Total > r.Shapes.Count ? $"đọc {r.Shapes.Count:#,0} / {r.Total:#,0} đối tượng" : null) };
            using (var tr = db.TransactionManager.StartOpenCloseTransaction()) { f.Stale = DrawingService.StaleDims(tr, db); tr.Commit(); }
            if (r.NoUnits) f.Notes.Add("bản vẽ chưa đặt đơn vị (INSUNITS = 0), coi 1 đơn vị = 1 mm");
            return f;
        });

        /// <summary>File gắn thẳng trong một bản vẽ: nền, ảnh, PDF / DWF / DGN đặt dưới. Nền lồng nhau do nơi gọi đi tiếp.</summary>
        public static List<(string saved, string full)> ReadAttachments(string fullPath) => FolderCadTools.WithDatabase(fullPath, false, (db, live) =>
        {
            var res = new List<(string, string)>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Add(string saved) { if (!string.IsNullOrWhiteSpace(saved) && seen.Add(saved)) res.Add((saved, DrawingService.FindXref(saved, fullPath))); }
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
                {
                    var b = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (b.IsFromExternalReference && !b.Name.Contains("|")) Add(b.PathName);
                }
                var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
                foreach (var key in new[] { "ACAD_IMAGE_DICT", "ACAD_PDFDEFINITIONS", "ACAD_DWFDEFINITIONS", "ACAD_DGNDEFINITIONS" })
                {
                    if (!nod.Contains(key) || !(tr.GetObject(nod.GetAt(key), OpenMode.ForRead) is DBDictionary d)) continue;
                    foreach (DBDictionaryEntry e in d)
                    {
                        var o = tr.GetObject(e.Value, OpenMode.ForRead);
                        if (o is RasterImageDef img) Add(img.SourceFileName); else if (o is UnderlayDefinition un) Add(un.SourceFileName);
                    }
                }
                tr.Commit();
            }
            return res;
        });

        /// <summary>Chỉ các chuỗi kích thước lệch hình của một file (nhắc trước khi in cả bộ).</summary>
        public static List<(string layout, double[] at, string text)> ReadStale(string fullPath) => FolderCadTools.WithDatabase(fullPath, true, (db, live) =>
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction()) { var r = DrawingService.StaleDims(tr, db); tr.Commit(); return r; }
        });

        private static DrawingRead Read(Database db, List<string> handles, int max)
        {
            var r = new DrawingRead();
            try
            {
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var c = new Reader(tr, max);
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

            public Reader(Transaction tr, int max) { _tr = tr; _left = max; }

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
                    c.Unread = Add(((BlockTableRecord)_tr.GetObject(id, OpenMode.ForRead)).Cast<ObjectId>(), c.Items, depth, fromXref);
                }
            }

            private static string FileOf(BlockTableRecord btr)
            {
                try { var n = Path.GetFileName(btr.PathName); if (!string.IsNullOrEmpty(n)) return n; } catch (Exception) { }
                return btr.Name;
            }
        }
    }
}
