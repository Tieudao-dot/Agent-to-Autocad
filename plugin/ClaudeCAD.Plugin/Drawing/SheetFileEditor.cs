using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>Sửa khung tên của một bản vẽ đang đóng: mở ngầm, sửa, ghi ra file khác. Không bao giờ ghi thẳng lên file nguồn (SheetBatch thay file sau khi so).</summary>
    public static class SheetFileEditor
    {
        public static void Edit(string source, string target, FileEdit e) => MainThread.InvokeAsync(() => { OnMain(source, target, e); return true; }).GetAwaiter().GetResult();

        private static void OnMain(string source, string target, FileEdit e)
        {
            var before = HostApplicationServices.WorkingDatabase;
            using (var db = new Database(false, true))
            {
                db.ReadDwgFile(source, FileOpenMode.OpenForReadAndAllShare, true, "");
                db.CloseInput(true);
                db.RetainOriginalThumbnailBitmap = true;
                var version = db.OriginalFileVersion;
                try
                {
                    HostApplicationServices.WorkingDatabase = db;   // canh chữ, đổi tên trang cần bản vẽ này là bản đang làm
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        foreach (var b in e.Blocks)
                        {
                            if (!(tr.GetObject(Acad.IdFromHandle(db, b.Key), OpenMode.ForRead) is BlockReference br)) throw ToolException.Invalid("không thấy khung tên / ký hiệu " + b.Key);
                            var done = DrawingService.WriteAttributes(tr, br, b.Value, "folder_edit", true);
                            if (done.Count < b.Value.Count) throw ToolException.Invalid("thiếu ô trong khung tên " + b.Key);
                            foreach (ObjectId aid in br.AttributeCollection)
                                if (tr.GetObject(aid, OpenMode.ForWrite, false, true) is AttributeReference ar && done.Contains(ar.Tag)) ar.AdjustAlignment(db);
                        }
                        if (e.Erase.Count + e.Close.Count > 0) Clean(db, tr, e);
                        // đổi qua tên tạm để hoán đổi được tên hai trang
                        var tabs = new List<(Layout lo, string name)>();
                        foreach (DBDictionaryEntry entry in (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead))
                            if (e.Tabs.TryGetValue(entry.Key, out var name)) tabs.Add(((Layout)tr.GetObject(entry.Value, OpenMode.ForWrite), name));
                        for (int i = 0; i < tabs.Count; i++) tabs[i].lo.LayoutName = "~ccad" + i;
                        foreach (var (lo, name) in tabs) lo.LayoutName = name;
                        if (e.BaseFull.Length > 0) AttachBase(db, tr, e);
                        tr.Commit();
                    }
                    db.SaveAs(target, Known(version) ? version : throw ToolException.Invalid("file lưu ở đời DWG quá cũ (" + version + "), ghi lại sẽ đổi đời file: mở ra sửa tay"));
                }
                finally { HostApplicationServices.WorkingDatabase = before; }
            }
        }

        /// <summary>Dọn nét trùng, nét dài gần 0, polyline chưa đóng. Có gì khác nhau hay đang được đối tượng khác dùng thì để nguyên và ghi vào Kept.</summary>
        private static void Clean(Database db, Transaction tr, FileEdit e)
        {
            e.Gone.Clear(); e.Kept.Clear();
            foreach (var kv in e.Erase)
            {
                string no = null;
                try
                {
                    var x = tr.GetObject(Acad.IdFromHandle(db, kv.Key), OpenMode.ForRead) as Entity;
                    no = x == null ? "không còn" : Used(tr, x);
                    // nét trùng: bản được giữ phải còn và giống cả màu, nét, bề rộng
                    if (no == null && kv.Value.Length > 0)
                        no = !(tr.GetObject(Acad.IdFromHandle(db, kv.Value), OpenMode.ForRead) is Entity y) ? "bản trùng không còn" : Same(x, y) ? null : "khác màu / nét / bề rộng với bản trùng";
                    if (no == null)
                    {
                        var owner = (BlockTableRecord)tr.GetObject(x.OwnerId, OpenMode.ForRead);
                        string where = owner.ObjectId == SymbolUtilityServices.GetBlockModelSpaceId(db) ? "" : ((Layout)tr.GetObject(owner.LayoutId, OpenMode.ForRead)).LayoutName;
                        x.UpgradeOpen();
                        x.Erase();
                        e.Gone[where] = (e.Gone.TryGetValue(where, out var n) ? n : 0) + 1;
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception ex) { no = ErrorText.Reason(ex); }
                if (no != null) e.Kept.Add(kv.Key + " " + no);
            }
            foreach (var h in e.Close)
            {
                string no = null;
                try
                {
                    var pl = tr.GetObject(Acad.IdFromHandle(db, h), OpenMode.ForRead) as Polyline;
                    no = pl == null || pl.Closed || pl.NumberOfVertices < 4 ? "không còn như lúc soát" : Used(tr, pl);
                    if (no == null)
                    {
                        pl.UpgradeOpen();
                        pl.RemoveVertexAt(pl.NumberOfVertices - 1);
                        pl.Closed = true;
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception ex) { no = ErrorText.Reason(ex); }
                if (no != null) e.Kept.Add(h + " " + no);
            }
        }

        /// <summary>Vì sao không đụng vào đối tượng này; null = không ai dùng tới nó.</summary>
        private static string Used(Transaction tr, Entity x)
        {
            if (((LayerTableRecord)tr.GetObject(x.LayerId, OpenMode.ForRead)).IsLocked) return "nằm trên layer đang khóa";
            foreach (ObjectId id in x.GetPersistentReactorIds() ?? new ObjectIdCollection())
                if (!id.IsNull && !id.IsErased) return "đang được hatch / kích thước / group dùng";
            if (!x.ExtensionDictionary.IsNull) return "có gắn dữ liệu riêng";
            using (var data = x.XData) return data == null ? null : "có gắn dữ liệu riêng";
        }

        private static bool Same(Entity a, Entity b)
        {
            if (a.GetType() != b.GetType() || a.OwnerId != b.OwnerId || a.LayerId != b.LayerId || !a.Color.Equals(b.Color) || a.LinetypeId != b.LinetypeId || a.LineWeight != b.LineWeight || Math.Abs(a.LinetypeScale - b.LinetypeScale) > 1e-9
                || a.Transparency != b.Transparency || a.Visible != b.Visible) return false;
            var p = a.GeometricExtents; var q = b.GeometricExtents;
            if (!p.MinPoint.IsEqualTo(q.MinPoint, new Tolerance(1e-6, 0.02)) || !p.MaxPoint.IsEqualTo(q.MaxPoint, new Tolerance(1e-6, 0.02))) return false;
            switch (a)
            {
                case Line l: return l.Thickness == ((Line)b).Thickness;
                case Arc c: return c.Thickness == ((Arc)b).Thickness;
                case Circle c: return c.Thickness == ((Circle)b).Thickness;
                case Polyline l:
                    var o = (Polyline)b;
                    if (l.Thickness != o.Thickness || l.NumberOfVertices != o.NumberOfVertices || Math.Abs(l.Elevation - o.Elevation) > 1e-6) return false;
                    // có bề rộng thì phải cùng một bề rộng đều; bề rộng đổi dọc nét thì để người dùng tự xem
                    for (int i = 0; i < l.NumberOfVertices; i++)
                        if (l.GetStartWidthAt(i) != l.GetStartWidthAt(0) || l.GetEndWidthAt(i) != l.GetStartWidthAt(0) || o.GetStartWidthAt(i) != l.GetStartWidthAt(0) || o.GetEndWidthAt(i) != l.GetStartWidthAt(0)) return false;
                    return true;
                default: return false;
            }
        }

        private static bool Known(DwgVersion v) => v == DwgVersion.AC1015 || v == DwgVersion.AC1800 || v == DwgVersion.AC1800a || v == DwgVersion.AC1021 || v == DwgVersion.AC1024 || v == DwgVersion.AC1027 || v == DwgVersion.AC1032;

        private static void AttachBase(Database db, Transaction tr, FileEdit e)
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            var id = db.OverlayXref(e.BaseFull, BaseRef.XrefName(e.BaseFull, n => bt.Has(n)));
            var x = (BlockTableRecord)tr.GetObject(id, OpenMode.ForWrite);
            int units = 0;
            try { var xdb = x.GetXrefDatabase(false); if (xdb != null) units = (int)xdb.Insunits; } catch (Exception) { }
            string rel = Relative(Path.GetDirectoryName(e.Full), e.BaseFull);
            if (rel != null) x.PathName = rel;   // chép cả thư mục dự án đi nơi khác vẫn thấy nền
            var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
            var br = new BlockReference(Point3d.Origin, id) { ScaleFactors = new Scale3d(BaseRef.UnitScale(units, (int)db.Insunits, out _)) };
            ms.AppendEntity(br);
            tr.AddNewlyCreatedDBObject(br, true);
        }

        private static string Relative(string dir, string file)
        {
            try
            {
                var u = new Uri(dir.TrimEnd('\\') + "\\").MakeRelativeUri(new Uri(file));
                if (u.IsAbsoluteUri) return null;
                string r = Uri.UnescapeDataString(u.ToString()).Replace('/', '\\');
                return r.StartsWith("..", StringComparison.Ordinal) ? r : ".\\" + r;
            }
            catch (Exception) { return null; }
        }
    }
}
