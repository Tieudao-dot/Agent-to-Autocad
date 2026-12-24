using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>
    /// Mây đỏ + nhãn trên layer CLAUDECAD-KIEMTRA (không in) cho các chỗ vi phạm quy tắc (FB-15). Mỗi lần gọi là một bước hoàn tác.
    /// Không tính là thay đổi của người dùng hay của lượt chat (DrawingHistory bỏ qua layer này). Gọi trên luồng chính AutoCAD.
    /// </summary>
    public static class RuleMarker
    {
        /// <summary>Xóa đánh dấu cũ, vẽ đánh dấu mới. false = không có gì để đổi (không tạo bước hoàn tác).</summary>
        public static bool Replace(Document doc, IReadOnlyList<RuleGate.Mark> marks)
        {
            if (doc == null || doc.IsDisposed) return false;
            var db = doc.Database;
            var old = Existing(db);
            if (old.Count == 0 && marks.Count == 0) return false;
            DrawingHistory.Muted = true;
            try
            {
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (var id in old) tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
                    if (marks.Count > 0)
                    {
                        Layer(tr, db);
                        var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                        foreach (var m in marks)
                        {
                            var pl = new Polyline { Layer = RuleGate.MarkLayer, Closed = true };
                            for (int i = 0; i < m.Cloud.Count; i++) pl.AddVertexAt(i, new Point2d(m.Cloud[i][0], m.Cloud[i][1]), m.Bulge, 0, 0);
                            ms.AppendEntity(pl);
                            tr.AddNewlyCreatedDBObject(pl, true);
                            // Arial: font shx của bản vẽ có thể không có dấu tiếng Việt
                            string text = m.Text.Replace("\\", "\\\\").Replace("{", "\\{").Replace("}", "\\}");
                            var t = new MText { Layer = RuleGate.MarkLayer, Location = new Point3d(m.TextAt[0], m.TextAt[1], 0), Attachment = AttachmentPoint.BottomLeft, TextHeight = m.TextHeight, Contents = "{\\fArial;" + text + "}" };
                            ms.AppendEntity(t);
                            tr.AddNewlyCreatedDBObject(t, true);
                        }
                    }
                    tr.Commit();
                }
                try { if (doc == Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument) doc.Editor.UpdateScreen(); } catch (Autodesk.AutoCAD.Runtime.Exception) { }
                return true;
            }
            finally { DrawingHistory.Muted = false; }
        }

        private static List<ObjectId> Existing(Database db)
        {
            var ids = new List<ObjectId>();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                if (lt.Has(RuleGate.MarkLayer))
                {
                    var layer = lt[RuleGate.MarkLayer];
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                    foreach (ObjectId id in ms)
                        if (tr.GetObject(id, OpenMode.ForRead) is Entity e && e.LayerId == layer) ids.Add(id);
                }
                tr.Commit();
            }
            return ids;
        }

        private static void Layer(Transaction tr, Database db)
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            LayerTableRecord r;
            if (lt.Has(RuleGate.MarkLayer)) r = (LayerTableRecord)tr.GetObject(lt[RuleGate.MarkLayer], OpenMode.ForWrite);
            else
            {
                lt.UpgradeOpen();
                r = new LayerTableRecord { Name = RuleGate.MarkLayer, Color = Color.FromColorIndex(ColorMethod.ByAci, 1) };
                lt.Add(r);
                tr.AddNewlyCreatedDBObject(r, true);
            }
            r.IsPlottable = false;
            r.IsOff = false;
            if (r.IsFrozen && db.Clayer != r.ObjectId) r.IsFrozen = false;
        }
    }
}
