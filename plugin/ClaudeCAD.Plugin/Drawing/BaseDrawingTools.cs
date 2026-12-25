using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>
    /// "Bản vẽ gốc" G3 (docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md): bản vẽ gốc trong dự án gắn làm NỀN (xref overlay, tại 0,0,
    /// đổi đơn vị) vào bản vẽ đang mở; đọc và bắt điểm vào đối tượng bên trong nền ("TÊN-NỀN|handle"). File nền không bao giờ bị
    /// ghi: overlay chỉ tham chiếu, không bind, không detach nếu khách không yêu cầu.
    /// </summary>
    public static partial class DrawingService
    {
        /// <summary>
        /// Đường dẫn ảo trong dự án → đường dẫn đầy đủ của một .dwg / .dxf đã kiểm (cổng, phạm vi, đường dẫn, loại, cỡ; đếm vào số
        /// lần đọc của lượt). Bộ điều khiển đặt (FolderTools.ResolveCadPath); null = tính năng không có trên máy này.
        /// </summary>
        public static Func<string, string> BasePathResolver;

        public const string BaseLayerDimColor = "8";

        /// <summary>Tool bản vẽ chỉ có khi đoạn chat có dự án (trợ lý khai báo cùng nhóm tool thư mục; test folder.test.ts đối chiếu).</summary>
        public static readonly string[] FolderOnlyTools = { "attach_base_drawing" };

        private static void RegisterBaseDrawing(ToolDispatcher d)
        {
            foreach (var name in FolderOnlyTools) d.Register(name, true, AttachBaseDrawing);
            d.Register("list_base_entities", false, ListBaseEntities);
        }

        // ------------------------------------------------------------------ gắn nền

        private static object AttachBaseDrawing(ToolContext ctx, Params p)
        {
            if (BasePathResolver == null) throw new ToolException("FOLDER_OFF", "Tính năng Thư mục làm việc đang tắt trên máy này: không gắn được bản vẽ gốc.");
            string full = BasePathResolver(p.Str("path"));
            bool dim = p.Bool("dim", true);
            var bt = (BlockTable)ctx.Tr.GetObject(ctx.Db.BlockTableId, OpenMode.ForRead);

            // đã gắn file này rồi: trả lại nền cũ, không gắn trùng
            var old = AttachedAs(ctx.Tr, ctx.Doc, ctx.Db, full);
            if (old != null)
            {
                var r0 = BaseInfo(ctx, old);
                r0["already"] = true;
                r0["summary"] = "đã gắn " + old.Name;
                return r0;
            }

            string name = BaseRef.XrefName(full, n => bt.Has(n));
            ObjectId xid = ctx.Db.OverlayXref(full, name);
            var xbtr = (BlockTableRecord)ctx.Tr.GetObject(xid, OpenMode.ForRead);
            int baseIns = 0;
            try { var xdb = xbtr.GetXrefDatabase(false); if (xdb != null) baseIns = (int)xdb.Insunits; } catch (Exception) { }
            double scale = BaseRef.UnitScale(baseIns, (int)ctx.Db.Insunits, out string note);
            var br = new BlockReference(Point3d.Origin, xid) { ScaleFactors = new Scale3d(scale) };
            ctx.ModelSpace.AppendEntity(br);
            ctx.Tr.AddNewlyCreatedDBObject(br, true);

            // layer của nền: khóa (không sửa nhầm) + xám (phân biệt với phần mới); chỉ trong bản vẽ đang mở, file nền không đổi
            int locked = 0;
            var lt = (LayerTable)ctx.Tr.GetObject(ctx.Db.LayerTableId, OpenMode.ForRead);
            foreach (ObjectId lid in lt)
            {
                var l = (LayerTableRecord)ctx.Tr.GetObject(lid, OpenMode.ForRead);
                if (!l.IsDependent || !l.Name.StartsWith(name + "|", StringComparison.OrdinalIgnoreCase)) continue;
                l.UpgradeOpen();
                l.IsLocked = true;
                if (dim) l.Color = Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci, 8);
                locked++;
            }
            var r = BaseInfo(ctx, xbtr, br);
            r["layers_locked"] = locked;
            r["handles"] = new List<object> { br.Handle.ToString() };
            if (note != null) r["note"] = note;
            r["summary"] = $"gắn nền {name}" + (Math.Abs(scale - 1) > 1e-12 ? $" · tỷ lệ {ProjectStandard.Num(scale)}" : "");
            Logger.Info($"attach_base_drawing: {Path.GetFileName(full)} as {name}, scale {scale}, {locked} layer(s) locked");
            return r;
        }

        /// <summary>
        /// Nền đang gắn của file này; null = chưa gắn. FB-30: với bản vẽ chưa lưu, Database.Filename là file mẫu (acadiso.dwt) còn đường dẫn nền
        /// ghi theo thư mục làm việc, nên hỏi thẳng nền nó được nạp từ file nào.
        /// </summary>
        internal static BlockTableRecord AttachedAs(Transaction tr, Document doc, Database db, string full)
        {
            foreach (ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
            {
                var b = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                if (b.IsFromExternalReference && BaseRef.IsSameFile(full, XrefFile(b), b.PathName, doc.IsNamedDrawing ? db.Filename : null, Environment.CurrentDirectory)) return b;
            }
            return null;
        }

        /// <summary>File AutoCAD đã nạp cho nền này; null = chưa nạp.</summary>
        internal static string XrefFile(BlockTableRecord xref)
        {
            try { return xref.GetXrefDatabase(false)?.Filename; }
            catch (Exception) { return null; }
        }

        private static Dictionary<string, object> BaseInfo(ToolContext ctx, BlockTableRecord xbtr, BlockReference br = null)
        {
            br = br ?? FirstReference(ctx.Tr, xbtr);
            var r = new Dictionary<string, object> { ["xref"] = xbtr.Name, ["ref_hint"] = $"Đối tượng trong nền: \"{xbtr.Name}|handle\" (list_base_entities)." };
            if (br != null)
            {
                r["scale"] = br.ScaleFactors.X;
                var e = Extents(br);
                if (e != null) r["extents"] = new Dictionary<string, object> { ["min"] = new List<object> { Math.Round(e[0], 1), Math.Round(e[1], 1) }, ["max"] = new List<object> { Math.Round(e[2], 1), Math.Round(e[3], 1) } };
            }
            return r;
        }

        private static double[] Extents(BlockReference br)
        {
            try { var x = br.GeometricExtents; return new[] { x.MinPoint.X, x.MinPoint.Y, x.MaxPoint.X, x.MaxPoint.Y }; }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// Tham chiếu của xref đặt THẲNG trong model space của bản vẽ đang mở. Xref lồng bên trong một nền (tham chiếu nằm trong khối
        /// của nền) không phải nền: BlockTransform của nó tính theo nền cha, không theo bản vẽ đang mở.
        /// </summary>
        private static BlockReference FirstReference(Transaction tr, BlockTableRecord xbtr)
        {
            var ms = SymbolUtilityServices.GetBlockModelSpaceId(xbtr.Database);
            foreach (ObjectId id in xbtr.GetBlockReferenceIds(true, false))
            {
                var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                if (br != null && !br.IsErased && br.OwnerId == ms) return br;
            }
            return null;
        }

        private static void RequireGate(string where)
        {
            if (!FolderGate.Enabled)
                throw new ToolException("FOLDER_OFF", $"{where}: tính năng Thư mục làm việc đang tắt trên máy này: không đọc được bản vẽ nền. Báo khách bằng tiếng Việt, đừng thử lại.");
        }

        /// <summary>Các nền (xref) đã gắn và còn tham chiếu trong bản vẽ.</summary>
        private static List<(BlockTableRecord btr, BlockReference br)> Bases(Transaction tr, Database db)
        {
            var list = new List<(BlockTableRecord, BlockReference)>();
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            foreach (ObjectId id in bt)
            {
                var b = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                if (!b.IsFromExternalReference || b.IsUnloaded) continue;
                var br = FirstReference(tr, b);
                if (br != null) list.Add((b, br));
            }
            return list;
        }

        /// <summary>Phạm vi các nền (tọa độ bản vẽ đang mở) cho Tự kiểm OUT_OF_BASE; rỗng khi chưa gắn nền.</summary>
        internal static List<double[]> BaseExtents(Transaction tr, Database db)
        {
            var res = new List<double[]>();
            try { foreach (var (_, br) in Bases(tr, db)) { var e = Extents(br); if (e != null) res.Add(e); } }
            catch (Exception) { }
            return res;
        }

        /// <summary>Handle các khối tham chiếu nền: không phải "đối tượng vẽ" của lượt (Tự kiểm bỏ qua).</summary>
        internal static HashSet<string> BaseReferenceHandles(Transaction tr, Database db)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                foreach (ObjectId id in bt)
                {
                    var b = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (!b.IsFromExternalReference) continue;
                    var ms = SymbolUtilityServices.GetBlockModelSpaceId(db);
                    foreach (ObjectId rid in b.GetBlockReferenceIds(true, false))
                        if (tr.GetObject(rid, OpenMode.ForRead) is BlockReference r && r.OwnerId == ms) set.Add(rid.Handle.ToString());
                }
            }
            catch (Exception) { }
            return set;
        }

        private static (BlockTableRecord btr, BlockReference br) FindBase(Transaction tr, Database db, string name, string where)
        {
            var all = Bases(tr, db);
            if (all.Count == 0) throw ToolException.Invalid($"{where}: bản vẽ chưa gắn nền nào (attach_base_drawing).");
            if (string.IsNullOrWhiteSpace(name))
            {
                if (all.Count == 1) return all[0];
                throw ToolException.Invalid($"{where}: có {all.Count} nền ({string.Join(", ", all.Select(x => x.btr.Name))}): truyền xref.");
            }
            var hit = all.FirstOrDefault(x => string.Equals(x.btr.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
            if (hit.btr == null) throw ToolException.Invalid($"{where}: không có nền \"{name}\". Nền đang gắn: {string.Join(", ", all.Select(x => x.btr.Name))}.");
            return hit;
        }

        // ------------------------------------------------------------------ đọc trong nền

        private static object ListBaseEntities(ToolContext ctx, Params p)
        {
            RequireGate("list_base_entities");
            var (xbtr, br) = FindBase(ctx.Tr, ctx.Db, p.Has("xref") ? p.Str("xref") : null, "list_base_entities");
            var d = new CadDrawing { File = xbtr.Name, InsUnits = (int)ctx.Db.Insunits };
            string prefix = xbtr.Name + "|";
            var m = br.BlockTransform;
            foreach (ObjectId id in xbtr)
            {
                d.Total++;
                if (d.Entities.Count >= CadProfile.MaxEntities) { d.Truncated = $"quá {CadProfile.MaxEntities} đối tượng"; continue; }
                Entity copy = null;
                try
                {
                    var e = ctx.Tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e == null) continue;
                    copy = e.GetTransformedCopy(m);
                    var c = FolderCadTools.Map(copy, ctx.Tr);
                    c.Handle = BaseRef.Make(xbtr.Name, e.Handle.ToString());
                    c.Layer = e.Layer.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? e.Layer.Substring(prefix.Length) : e.Layer;
                    d.Entities.Add(c);
                }
                catch (Exception) { /* đối tượng không biến đổi được (tỷ lệ không đều…): bỏ qua */ }
                finally { copy?.Dispose(); }
            }
            var r = CadProfile.Query(d, Strings(p, "layers"), Strings(p, "types"), Window(p), p.Int("limit", CadProfile.DefaultQueryLimit, 1, CadProfile.MaxQueryLimit));
            r["xref"] = xbtr.Name;
            r["coords"] = "Tọa độ đã đổi về bản vẽ đang mở (sau tỷ lệ / vị trí chèn nền). Bắt điểm: {\"snap\": \"end\", \"of\": \"" + xbtr.Name + "|handle\"}.";
            r.Remove("data_notice");
            r["data_notice"] = FolderTools.DataNotice;
            return r;
        }

        private static List<string> Strings(Params p, string name) =>
            p.Get(name) is List<object> l ? l.OfType<string>().Where(s => s.Trim().Length > 0).Select(s => s.Trim()).ToList() : null;

        private static double[] Window(Params p)
        {
            if (!(p.Get("window") is List<object> l)) return null;
            var n = l.Select(x => x is double dd ? dd : double.NaN).ToList();
            if (n.Count != 4 || n.Any(double.IsNaN)) throw ToolException.Invalid("list_base_entities: window phải là [x1, y1, x2, y2].");
            return new[] { Math.Min(n[0], n[2]), Math.Min(n[1], n[3]), Math.Max(n[0], n[2]), Math.Max(n[1], n[3]) };
        }

        /// <summary>Hình của một đối tượng trong nền ("TÊN-NỀN|handle"), tọa độ bản vẽ đang mở: cho bắt điểm và get_snap_points.</summary>
        internal static VShape BaseShape(Transaction tr, Database db, string reference, string where)
        {
            if (!BaseRef.TrySplit(reference, out var name, out var handle)) throw ToolException.Invalid($"{where}: \"{reference}\" không phải tham chiếu nền.");
            RequireGate(where);
            var (xbtr, br) = FindBase(tr, db, name, where);
            // FB-14: đối tượng trong nền thuộc cơ sở dữ liệu của file nền, tra handle trong bản vẽ đang mở thì không thấy (hoặc trúng đối tượng
            // khác). Tìm đúng chỗ list_base_entities đã đọc.
            long hv = Convert.ToInt64(handle, 16);
            var id = xbtr.Cast<ObjectId>().FirstOrDefault(x => x.Handle.Value == hv);
            var e = id.IsNull ? null : tr.GetObject(id, OpenMode.ForRead, false) as Entity;
            if (e == null)
                throw new ToolException(ErrorCodes.EntityNotFound, $"{where}: nền {name} không có đối tượng {handle} (lấy từ list_base_entities).");
            using (var copy = e.GetTransformedCopy(br.BlockTransform))
            {
                var s = ToShape(copy);
                s.Handle = BaseRef.Make(xbtr.Name, handle);
                return s;
            }
        }
    }
}
