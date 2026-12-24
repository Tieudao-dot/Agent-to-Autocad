using System;
using System.Diagnostics;
using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>
    /// "Bản vẽ gốc" (docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md, G1): đọc một .dwg / .dxf trong thư mục dự án thành
    /// <see cref="CadDrawing"/>. CHỈ ĐỌC: database phụ mở bằng OpenForReadAndAllShare (DWG) / DxfIn (DXF), không chèn vào bản vẽ
    /// đang mở, không SaveAs, không ghi gì; đóng file ngay sau khi đọc. Chạy trên luồng chính AutoCAD (API database).
    /// </summary>
    public static class FolderCadTools
    {
        /// <summary>Dừng đọc sau chừng này giây (bản vẽ rất lớn): trả phần đã đọc kèm ghi chú.</summary>
        public const int MaxSeconds = 20;

        /// <summary>Gọi từ luồng bất kỳ: chuyển sang luồng chính AutoCAD rồi đọc.</summary>
        public static CadDrawing ReadCad(string fullPath)
        {
            if (MainThread.IsMainThread) return ReadOnMain(fullPath);
            return MainThread.InvokeAsync(() => ReadOnMain(fullPath)).GetAwaiter().GetResult();
        }

        /// <summary>Bản vẽ đang mở trong cửa sổ này; null = không mở.</summary>
        private static Autodesk.AutoCAD.ApplicationServices.Document OpenDoc(string fullPath)
        {
            foreach (Autodesk.AutoCAD.ApplicationServices.Document doc in Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager)
                if (doc.IsNamedDrawing && !doc.IsReadOnly && string.Equals(doc.Name, fullPath, StringComparison.OrdinalIgnoreCase)) return doc;
            return null;
        }

        public static bool IsOpen(string fullPath)
        {
            if (MainThread.IsMainThread) return OpenDoc(fullPath) != null;
            return MainThread.InvokeAsync(() => OpenDoc(fullPath) != null).GetAwaiter().GetResult();
        }

        public static CadDrawing ReadOnMain(string fullPath)
        {
            var d = new CadDrawing { File = Path.GetFileName(fullPath) };
            var open = OpenDoc(fullPath);
            if (open != null)
            {
                d.Live = true;
                d.ReadFrom = "bản đang mở trong AutoCAD (gồm cả phần chưa lưu)";
                Fill(d, open.Database);
                return d;
            }
            bool locked = File.Exists(Path.ChangeExtension(fullPath, ".dwl"));
            d.ReadFrom = $"bản lưu lúc {File.GetLastWriteTime(fullPath):HH:mm dd/MM/yyyy}" + (locked ? "; file đang được mở ở cửa sổ hoặc máy khác nên phần chưa lưu không có ở đây, báo người dùng biết" : "");
            using (var db = new Database(false, true))
            {
                if (Path.GetExtension(fullPath).Equals(".dxf", StringComparison.OrdinalIgnoreCase)) db.DxfIn(fullPath, null);
                else
                {
                    db.ReadDwgFile(fullPath, FileOpenMode.OpenForReadAndAllShare, true, "");
                    db.CloseInput(true);   // nạp hết rồi nhả file: không giữ khóa đọc trên file của khách
                }
                Fill(d, db);
            }
            return d;
        }

        private static void Fill(CadDrawing d, Database db)
        {
            var sw = Stopwatch.StartNew();
            d.InsUnits = (int)db.Insunits;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                foreach (ObjectId id in lt)
                {
                    var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (l.IsDependent) continue;   // layer của xref lồng trong file gốc
                    var row = new CadLayer { Name = l.Name, Off = l.IsOff, Frozen = l.IsFrozen, Locked = l.IsLocked };
                    if (l.Color.IsByAci) row.Color = l.Color.ColorIndex;
                    else if (l.Color.IsByColor) { row.Color = -1; row.Rgb = l.Color.Red + "," + l.Color.Green + "," + l.Color.Blue; }
                    try { row.Linetype = ((LinetypeTableRecord)tr.GetObject(l.LinetypeObjectId, OpenMode.ForRead)).Name; } catch (Exception) { }
                    int lw = (int)l.LineWeight;
                    if (lw >= 0) row.Lineweight = lw / 100.0;
                    d.Layers.Add(row);
                }
                var ts = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
                foreach (ObjectId id in ts)
                {
                    var s = (TextStyleTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (!s.IsShapeFile && !s.IsDependent && s.Name.Length > 0) d.TextStyles.Add(s.Name);
                }
                var ds = (DimStyleTable)tr.GetObject(db.DimStyleTableId, OpenMode.ForRead);
                foreach (ObjectId id in ds)
                {
                    var s = (DimStyleTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (!s.IsDependent) d.DimStyles.Add(s.Name);
                }

                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    d.Total++;
                    if (d.Truncated != null) continue;   // vẫn đếm cho đủ tổng
                    if (d.Entities.Count >= CadProfile.MaxEntities) { d.Truncated = $"quá {CadProfile.MaxEntities} đối tượng"; continue; }
                    if ((d.Total & 255) == 0 && sw.Elapsed.TotalSeconds > MaxSeconds) { d.Truncated = $"đọc quá {MaxSeconds} giây"; continue; }
                    try
                    {
                        var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (e != null) d.Entities.Add(Map(e, tr));
                    }
                    catch (Exception) { /* một đối tượng hỏng không làm hỏng cả bản vẽ */ }
                }
                tr.Commit();
            }
        }

        private static double[] P(Point3d p) => new[] { p.X, p.Y };

        private static double Len(Curve c)
        {
            try { return c.GetDistanceAtParameter(c.EndParam) - c.GetDistanceAtParameter(c.StartParam); }
            catch (Exception) { return 0; }
        }

        internal static CadEntity Map(Entity e, Transaction tr)
        {
            var r = new CadEntity { Layer = e.Layer, Handle = e.Handle.ToString() };
            switch (e)
            {
                case Line l:
                    r.Type = "LINE"; r.P1 = P(l.StartPoint); r.P2 = P(l.EndPoint); r.Length = l.Length;
                    break;
                case Polyline pl:
                    r.Type = "POLYLINE"; r.P1 = P(pl.StartPoint); r.P2 = P(pl.EndPoint); r.Length = pl.Length;
                    r.Closed = pl.Closed; r.Vertices = pl.NumberOfVertices;
                    if (pl.Closed) try { r.Area = pl.Area; } catch (Exception) { }
                    break;
                case Polyline2d p2:
                    r.Type = "POLYLINE"; r.P1 = P(p2.StartPoint); r.P2 = P(p2.EndPoint); r.Length = Len(p2); r.Closed = p2.Closed;
                    break;
                case Polyline3d p3:
                    r.Type = "POLYLINE"; r.P1 = P(p3.StartPoint); r.P2 = P(p3.EndPoint); r.Length = Len(p3); r.Closed = p3.Closed;
                    break;
                case Circle c:
                    r.Type = "CIRCLE"; r.P1 = P(c.Center); r.Radius = c.Radius; r.Area = Math.PI * c.Radius * c.Radius;
                    break;
                case Arc a:
                    r.Type = "ARC"; r.P1 = P(a.StartPoint); r.P2 = P(a.EndPoint); r.Radius = a.Radius; r.Length = a.Length;
                    break;
                case Ellipse el:
                    r.Type = "ELLIPSE"; r.P1 = P(el.Center); r.Length = Len(el);
                    break;
                case Spline sp:
                    r.Type = "SPLINE"; r.P1 = P(sp.StartPoint); r.P2 = P(sp.EndPoint); r.Length = Len(sp); r.Closed = sp.Closed;
                    break;
                case DBText t:
                    r.Type = "TEXT"; r.P1 = P(t.Position); r.Text = t.TextString; r.Height = t.Height; r.Rotation = t.Rotation * 180 / Math.PI;
                    break;
                case MText mt:
                    r.Type = "MTEXT"; r.P1 = P(mt.Location); r.Text = mt.Text; r.Height = mt.TextHeight; r.Rotation = mt.Rotation * 180 / Math.PI;
                    break;
                case Dimension dim:
                    r.Type = "DIMENSION"; r.P1 = P(dim.TextPosition);
                    try { r.Text = dim.DimensionText; r.Length = dim.Measurement; } catch (Exception) { }
                    break;
                case BlockReference br:
                    r.Type = "INSERT"; r.P1 = P(br.Position); r.Rotation = br.Rotation * 180 / Math.PI;
                    try
                    {
                        var btr = (BlockTableRecord)tr.GetObject(br.DynamicBlockTableRecord, OpenMode.ForRead);
                        r.Block = btr.Name;
                        r.Xref = btr.IsFromExternalReference || btr.IsFromOverlayReference;
                    }
                    catch (Exception) { r.Block = br.Name; }
                    break;
                case Hatch h:
                    r.Type = "HATCH";
                    try { r.Area = h.Area; } catch (Exception) { }
                    try { var ext = h.GeometricExtents; r.P1 = P(ext.MinPoint); r.P2 = P(ext.MaxPoint); } catch (Exception) { }
                    r.Text = h.PatternName;
                    break;
                case DBPoint pt:
                    r.Type = "POINT"; r.P1 = P(pt.Position);
                    break;
                case ProxyEntity _:
                    r.Type = "PROXY";
                    break;
                default:
                    r.Type = "OTHER";
                    break;
            }
            return r;
        }
    }
}
