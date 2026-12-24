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
