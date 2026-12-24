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
        public static CadDrawing ReadCad(string fullPath) => Read(fullPath, false);

        /// <summary>Như ReadCad nhưng chỉ lấy trang in và khung tên (quét danh sách tờ nhiều file).</summary>
        public static CadDrawing ReadSheetsOnly(string fullPath) => Read(fullPath, true);

        private static CadDrawing Read(string fullPath, bool sheetsOnly)
        {
            if (MainThread.IsMainThread) return ReadOnMain(fullPath, sheetsOnly);
            return MainThread.InvokeAsync(() => ReadOnMain(fullPath, sheetsOnly)).GetAwaiter().GetResult();
        }

        /// <summary>Các file đang mở trong AutoCAD (đường dẫn đầy đủ), gọi từ luồng bất kỳ.</summary>
        public static HashSet<string> OpenFiles()
        {
            HashSet<string> Get()
            {
                var r = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (Autodesk.AutoCAD.ApplicationServices.Document doc in Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager) r.Add(doc.Name);
                return r;
            }
            return MainThread.IsMainThread ? Get() : MainThread.InvokeAsync(Get).GetAwaiter().GetResult();
        }

        /// <summary>Bản vẽ đang mở ở AutoCAD này và có phần chưa lưu. Không hỏi được AutoCAD thì coi như chưa lưu.</summary>
        internal static bool Unsaved(string fullPath)
        {
            foreach (Autodesk.AutoCAD.ApplicationServices.Document doc in Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager)
            {
                if (!string.Equals(doc.Name, fullPath, StringComparison.OrdinalIgnoreCase)) continue;
                try { dynamic com = Autodesk.AutoCAD.ApplicationServices.DocumentExtension.GetAcadDocument(doc); return !(bool)com.Saved; }
                catch (Exception ex) { Logger.Warn("unsaved: " + ex.Message); return true; }
            }
            return false;
        }

        internal static T OnMain<T>(Func<T> f) => MainThread.IsMainThread ? f() : MainThread.InvokeAsync(f).GetAwaiter().GetResult();

        /// <summary>Mở chỉ đọc một file (bản vẽ đang mở thì dùng luôn phần đang có trên màn hình) rồi chạy f. Gọi trên luồng chính.</summary>
        internal static T WithDatabase<T>(string fullPath, bool resolveXrefs, Func<Database, bool, T> f)
        {
            foreach (Autodesk.AutoCAD.ApplicationServices.Document doc in Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager)
                if (string.Equals(doc.Name, fullPath, StringComparison.OrdinalIgnoreCase)) return f(doc.Database, true);
            using (var db = new Database(false, true))
            {
                if (Path.GetExtension(fullPath).Equals(".dxf", StringComparison.OrdinalIgnoreCase)) db.DxfIn(fullPath, null);
                else
                {
                    db.ReadDwgFile(fullPath, FileOpenMode.OpenForReadAndAllShare, true, "");
                    db.CloseInput(true);
                }
                if (resolveXrefs) try { db.ResolveXrefs(false, false); } catch (Autodesk.AutoCAD.Runtime.Exception) { }
                return f(db, false);
            }
        }

        public static CadDrawing ReadOnMain(string fullPath, bool sheetsOnly = false)
        {
            // bản vẽ đang mở: đọc đúng những gì đang có trên màn hình, gồm cả phần chưa lưu
            foreach (Autodesk.AutoCAD.ApplicationServices.Document doc in Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager)
                if (string.Equals(doc.Name, fullPath, StringComparison.OrdinalIgnoreCase))
                {
                    var live = ReadDatabase(doc.Database, Path.GetFileName(fullPath), sheetsOnly);
                    live.Live = true;
                    return live;
                }
            using (var db = new Database(false, true))
            {
                if (Path.GetExtension(fullPath).Equals(".dxf", StringComparison.OrdinalIgnoreCase)) db.DxfIn(fullPath, null);
                else
                {
                    db.ReadDwgFile(fullPath, FileOpenMode.OpenForReadAndAllShare, true, "");
                    db.CloseInput(true);   // nạp hết rồi nhả file: không giữ khóa đọc trên file của khách
                }
                return ReadDatabase(db, Path.GetFileName(fullPath), sheetsOnly);
            }
        }

        /// <param name="outer">giao dịch đang mở của lệnh (thấy cả phần vừa sửa); null = tự mở.</param>
        internal static CadDrawing ReadDatabase(Database db, string name, bool sheetsOnly = false, Transaction outer = null)
        {
            var d = new CadDrawing { File = name };
            var sw = Stopwatch.StartNew();
            d.InsUnits = (int)db.Insunits;
            var own = outer == null ? db.TransactionManager.StartOpenCloseTransaction() : null;
            var tr = outer ?? own;
            try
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
                    if (s.IsDependent) continue;
                    d.DimStyles.Add(s.Name);
                    d.DimStyleRows.Add(DimStyle(s, tr));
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
                        if (sheetsOnly && !IsBlock(id)) continue;
                        var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (e != null) d.Entities.Add(Map(e, tr, d));
                    }
                    catch (Exception) { /* một đối tượng hỏng không làm hỏng cả bản vẽ */ }
                }
                ReadSheets(db, tr, d, sw, sheetsOnly);
                foreach (var g in d.Entities.Concat(d.Sheets.SelectMany(s => s.Entities)).Where(e => e.Style != null).GroupBy(e => e.Style))
                {
                    var row = d.DimStyleRows.FirstOrDefault(s => s.Name.Equals(g.Key, StringComparison.OrdinalIgnoreCase));
                    if (row != null) row.Count = g.Count();
                }
                own?.Commit();
            }
            finally { own?.Dispose(); }
            return d;
        }

        /// <summary>Đối tượng trên các trang in (việc 14): khung tên, ô thuộc tính, khung nhìn. Dùng chung giới hạn số đối tượng / thời gian với Model.</summary>
        private static void ReadSheets(Database db, Transaction tr, CadDrawing d, Stopwatch sw, bool sheetsOnly)
        {
            double mm = CadProfile.Units(d.InsUnits).mm;
            int read = d.Entities.Count;
            foreach (DBDictionaryEntry entry in (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead))
            {
                if (!(tr.GetObject(entry.Value, OpenMode.ForRead) is Layout lo) || lo.ModelType) continue;
                double pu = lo.PlotPaperUnits == PlotPaperUnit.Inches ? 25.4 : 1;
                var sheet = new CadSheet { Name = lo.LayoutName, Order = lo.TabOrder };
                try
                {
                    // PlotPaperSize luôn theo mm, chưa tính xoay giấy
                    bool turned = lo.PlotRotation == PlotRotation.Degrees090 || lo.PlotRotation == PlotRotation.Degrees270;
                    sheet.PaperW = turned ? lo.PlotPaperSize.Y : lo.PlotPaperSize.X;
                    sheet.PaperH = turned ? lo.PlotPaperSize.X : lo.PlotPaperSize.Y;
                }
                catch (Exception) { }
                d.Sheets.Add(sheet);
                bool overall = true;   // khung nhìn đầu tiên của trang là chính tờ giấy
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(lo.BlockTableRecordId, OpenMode.ForRead))
                {
                    try
                    {
                        if ((d.Truncated != null || (sheetsOnly && !IsViewport(id))) && !IsBlock(id)) { sheet.Total++; continue; }
                        var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (e is Viewport vp)
                        {
                            if (overall) { overall = false; continue; }
                            double cs = vp.CustomScale * pu;
                            sheet.Viewports.Add(new CadViewport { Scale = cs > 1e-12 && mm > 0 ? mm / cs : 0, Width = vp.Width * pu, Height = vp.Height * pu, Center = P(vp.CenterPoint), Window = Window(vp) });
                            continue;
                        }
                        sheet.Total++;
                        if (e == null) continue;
                        if (++read > CadProfile.MaxEntities) d.Truncated = d.Truncated ?? $"quá {CadProfile.MaxEntities} đối tượng";
                        else if ((read & 255) == 0 && sw.Elapsed.TotalSeconds > MaxSeconds) d.Truncated = d.Truncated ?? $"đọc quá {MaxSeconds} giây";
                        sheet.Entities.Add(Map(e, tr, d));   // hết mức vẫn đọc block (khung tên) để không sót số tờ
                    }
                    catch (Exception) { /* một đối tượng hỏng không làm hỏng cả trang */ }
                }
            }
        }

        /// <summary>Vùng mô hình một khung nhìn thấy được (khung xoay thì lấy hình bao).</summary>
        internal static double[] Window(Viewport vp)
        {
            try
            {
                if (!vp.ViewDirection.IsParallelTo(Vector3d.ZAxis)) return null;   // nhìn nghiêng / 3D
                double h = vp.ViewHeight / 2, w = vp.Height > 0 ? h * vp.Width / vp.Height : h;
                double c = Math.Cos(-vp.TwistAngle), s = Math.Sin(-vp.TwistAngle);
                double x = vp.ViewCenter.X * c - vp.ViewCenter.Y * s + vp.ViewTarget.X, y = vp.ViewCenter.X * s + vp.ViewCenter.Y * c + vp.ViewTarget.Y;
                double bw = Math.Abs(w * c) + Math.Abs(h * s), bh = Math.Abs(w * s) + Math.Abs(h * c);
                return h > 0 ? new[] { x - bw, y - bh, x + bw, y + bh } : null;
            }
            catch (Exception) { return null; }
        }

        private static bool IsBlock(ObjectId id) => id.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference)));
        private static bool IsViewport(ObjectId id) => id.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Viewport)));

        private static CadDimStyle DimStyle(DimStyleTableRecord s, Transaction tr)
        {
            var r = new CadDimStyle { Name = s.Name };
            try
            {
                r.TextHeight = s.Dimtxt; r.ArrowSize = s.Dimasz; r.Scale = s.Dimscale; r.ExtOffset = s.Dimexo; r.ExtBeyond = s.Dimexe; r.Decimals = s.Dimdec;
                r.Annotative = s.Annotative == AnnotativeStates.True;
                if (!s.Dimtxsty.IsNull) r.TextStyle = ((TextStyleTableRecord)tr.GetObject(s.Dimtxsty, OpenMode.ForRead)).Name;
                r.Arrow = s.Dimblk.IsNull ? "ClosedFilled" : ((BlockTableRecord)tr.GetObject(s.Dimblk, OpenMode.ForRead)).Name.TrimStart('_');
            }
            catch (Exception) { }
            return r;
        }

        /// <summary>Chữ đã đổi font cũ sang Unicode; đếm vào bản vẽ để báo.</summary>
        private static string Text(VnText t, CadDrawing d)
        {
            if (d != null && t.Converted) d.LegacyTexts++;
            if (d != null && t.Unsure) d.UnsureTexts++;
            return t.Text;
        }

        private static double[] P(Point3d p) => new[] { p.X, p.Y };

        private static double Len(Curve c)
        {
            try { return c.GetDistanceAtParameter(c.EndParam) - c.GetDistanceAtParameter(c.StartParam); }
            catch (Exception) { return 0; }
        }

        private static void Attributes(BlockReference br, CadEntity r, Transaction tr, CadDrawing d)
        {
            Dictionary<string, string> prompts = null;
            foreach (ObjectId id in br.AttributeCollection)
            {
                if (!(tr.GetObject(id, OpenMode.ForRead) is AttributeReference ar)) continue;
                if (r.Attributes == null)
                {
                    r.Attributes = new List<KeyValuePair<string, string>>();
                    r.Prompts = new List<string>();
                    string key = br.BlockTableRecord.Handle.ToString();
                    if (d == null || !d.PromptCache.TryGetValue(key, out prompts))
                    {
                        prompts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        foreach (ObjectId did in (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead))
                            if (tr.GetObject(did, OpenMode.ForRead) is AttributeDefinition def) prompts[def.Tag] = LegacyVietnamese.Decode(def.Prompt, LegacyText.StyleEncoding(def.TextStyleId)).Text;
                        if (d != null) d.PromptCache[key] = prompts;
                    }
                }
                r.Attributes.Add(new KeyValuePair<string, string>(ar.Tag, Text(LegacyText.Read(ar), d)));
                r.Prompts.Add(prompts.TryGetValue(ar.Tag, out var pr) ? pr : "");
            }
        }

        internal static CadEntity Map(Entity e, Transaction tr, CadDrawing d = null)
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
                    r.Type = "TEXT"; r.P1 = P(t.Position); r.Text = Text(LegacyText.Read(t), d); r.Height = t.Height; r.Rotation = t.Rotation * 180 / Math.PI;
                    break;
                case MText mt:
                    r.Type = "MTEXT"; r.P1 = P(mt.Location); r.Text = Text(LegacyText.Read(mt), d); r.Height = mt.TextHeight; r.Rotation = mt.Rotation * 180 / Math.PI;
                    break;
                case Dimension dim:
                    r.Type = "DIMENSION"; r.P1 = P(dim.TextPosition);
                    try { r.Text = Text(LegacyText.Read(dim), d); r.Style = dim.DimensionStyleName; r.Length = dim.Measurement; } catch (Exception) { }
                    break;
                case BlockReference br:
                    r.Type = "INSERT"; r.P1 = P(br.Position); r.Rotation = br.Rotation * 180 / Math.PI;
                    if (br is MInsertBlock mi) r.Copies = Math.Max(1, (int)mi.Rows) * Math.Max(1, (int)mi.Columns);
                    try
                    {
                        var btr = (BlockTableRecord)tr.GetObject(br.DynamicBlockTableRecord, OpenMode.ForRead);
                        r.Block = btr.Name;
                        r.Xref = btr.IsFromExternalReference || btr.IsFromOverlayReference;
                    }
                    catch (Exception) { r.Block = br.Name; }
                    if (!r.Xref) Attributes(br, r, tr, d);
                    if (!r.Xref && !br.ExtensionDictionary.IsNull) r.SheetRef = DrawingService.ReadData(tr, br, DrawingService.PointerKey);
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
