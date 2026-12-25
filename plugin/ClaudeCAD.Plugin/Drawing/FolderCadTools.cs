using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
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
        /// <summary>Dừng đọc sau chừng này giây giữ AutoCAD (bản vẽ rất lớn): trả phần đã đọc kèm ghi chú.</summary>
        public const int MaxSeconds = 20;
        /// <summary>FB-5 (0.9.18): mỗi lần giữ AutoCAD chừng này rồi nhả ra cho chuột, phím và màn hình. Mở file vẫn là một lần liền.</summary>
        private const int SliceMs = 60;
        private const int RestMs = 25;

        /// <summary>Gọi từ luồng bất kỳ: đọc trên luồng chính AutoCAD, từng đoạn ngắn có nghỉ. Gọi ngay trên luồng chính thì đọc một mạch.</summary>
        public static CadDrawing ReadCad(string fullPath)
        {
            var r = new Reader(fullPath);
            if (MainThread.IsMainThread)
            {
                using (r) { while (!r.Step(int.MaxValue)) { } return r.Result; }
            }
            try
            {
                while (!MainThread.InvokeAsync(() => r.Step(SliceMs)).GetAwaiter().GetResult()) System.Threading.Thread.Sleep(RestMs);
                return r.Result;
            }
            finally { MainThread.InvokeAsync(() => r.Dispose()).GetAwaiter().GetResult(); }
        }

        /// <summary>Một lần đọc, chia thành nhiều bước. Database phụ là của riêng lần đọc này nên giữa hai bước người dùng làm gì cũng được.</summary>
        private sealed class Reader : IDisposable
        {
            private readonly string _path;
            private readonly Stopwatch _held = new Stopwatch();   // chỉ tính lúc giữ AutoCAD, không tính lúc nghỉ
            private Database _db;
            private Transaction _tr;
            private ObjectId[] _ids;
            private int _next;
            private long _longest;

            public CadDrawing Result { get; }

            public Reader(string path)
            {
                _path = path;
                Result = new CadDrawing { File = Path.GetFileName(path) };
            }

            /// <summary>Đọc tiếp chừng <paramref name="ms"/> mili giây. true = đã đọc hết.</summary>
            public bool Step(int ms)
            {
                var sw = Stopwatch.StartNew();
                _held.Start();
                try
                {
                    if (_db == null) { Open(); return false; }
                    if (_ids == null) { ReadTables(); return false; }
                    while (_next < _ids.Length)
                    {
                        ReadOne(_ids[_next++]);
                        if ((_next & 31) == 0 && sw.ElapsedMilliseconds >= ms) return false;
                    }
                    return true;
                }
                finally
                {
                    _held.Stop();
                    _longest = Math.Max(_longest, sw.ElapsedMilliseconds);
                }
            }

            private void Open()
            {
                var db = new Database(false, true);
                try
                {
                    if (Path.GetExtension(_path).Equals(".dxf", StringComparison.OrdinalIgnoreCase)) db.DxfIn(_path, null);
                    else
                    {
                        db.ReadDwgFile(_path, FileOpenMode.OpenForReadAndAllShare, true, "");
                        db.CloseInput(true);   // nạp hết rồi nhả file: không giữ khóa đọc trên file của khách
                    }
                }
                catch { db.Dispose(); throw; }
                _db = db;
            }

            private void ReadTables()
            {
                var d = Result;
                d.InsUnits = (int)_db.Insunits;
                var tr = _tr = _db.TransactionManager.StartOpenCloseTransaction();
                var lt = (LayerTable)tr.GetObject(_db.LayerTableId, OpenMode.ForRead);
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
                var ts = (TextStyleTable)tr.GetObject(_db.TextStyleTableId, OpenMode.ForRead);
                foreach (ObjectId id in ts)
                {
                    var s = (TextStyleTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (!s.IsShapeFile && !s.IsDependent && s.Name.Length > 0) d.TextStyles.Add(s.Name);
                }
                var ds = (DimStyleTable)tr.GetObject(_db.DimStyleTableId, OpenMode.ForRead);
                foreach (ObjectId id in ds)
                {
                    var s = (DimStyleTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (!s.IsDependent) d.DimStyles.Add(s.Name);
                }
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(_db), OpenMode.ForRead);
                _ids = ms.Cast<ObjectId>().ToArray();
            }

            private void ReadOne(ObjectId id)
            {
                var d = Result;
                d.Total++;
                if (d.Truncated != null) return;   // vẫn đếm cho đủ tổng
                if (d.Entities.Count >= CadProfile.MaxEntities) { d.Truncated = $"quá {CadProfile.MaxEntities} đối tượng"; return; }
                if ((d.Total & 255) == 0 && _held.Elapsed.TotalSeconds > MaxSeconds) { d.Truncated = $"đọc quá {MaxSeconds} giây"; return; }
                try
                {
                    if (_tr.GetObject(id, OpenMode.ForRead) is Entity e) { var c = Map(e, _tr); Box(e, c); d.Entities.Add(c); }
                }
                catch (Exception) { /* một đối tượng hỏng không làm hỏng cả bản vẽ */ }
            }

            public void Dispose()
            {
                if (_db == null) return;
                _tr?.Dispose();
                _db.Dispose();
                _db = null;
                Logger.Info($"read drawing: {Result.Total} objects, held AutoCAD {_held.ElapsedMilliseconds} ms, longest {_longest} ms at once");
            }
        }

        private static double[] P(Point3d p) => new[] { p.X, p.Y };

        private static double Len(Curve c)
        {
            try { return c.GetDistanceAtParameter(c.EndParam) - c.GetDistanceAtParameter(c.StartParam); }
            catch (Exception) { return 0; }
        }

        /// <summary>
        /// FB-31: khung bao thật cho phạm vi bản vẽ. Đường thẳng, đường tròn, điểm đã đủ từ P1 / P2 / bán kính (phần lớn đối tượng, khỏi hỏi AutoCAD);
        /// đường dài vô hạn (XLINE, RAY) không có phạm vi.
        /// </summary>
        private static void Box(Entity e, CadEntity r)
        {
            if (r.Xref || r.Type == "PROXY" || e is Line || e is Circle || e is DBPoint || e is Xline || e is Ray) return;
            try
            {
                var x = e.GeometricExtents;
                r.Min = P(x.MinPoint);
                r.Max = P(x.MaxPoint);
            }
            catch (Exception) { }   // không có khung bao (chữ rỗng, block trống…): dùng P1 / P2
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
