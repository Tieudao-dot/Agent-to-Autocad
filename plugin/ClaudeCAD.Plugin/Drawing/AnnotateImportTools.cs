using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>
    /// Round 3 of docs/ke-hoach-nang-cap-tool-2d.md: add_annotation_extra (arc length, centre mark, area field,
    /// numbering), divide_curve, combine_entities (groups, regions), import_file (points, image, drawing).
    /// </summary>
    public static partial class DrawingService
    {
        private static void RegisterAnnotateImport(ToolDispatcher d)
        {
            d.Register("add_annotation_extra", true, AddAnnotationExtra);
            d.Register("divide_curve", true, DivideCurve);
            d.Register("combine_entities", true, CombineEntities);
            d.Register("import_file", true, ImportFile);
        }

        private static double PaperScale(ToolContext ctx) => ctx.Dispatcher?.Host?.PrintScale ?? 100;

        /// <summary>Default text height: the skill's note height × print scale, else 2.5 mm on paper.</summary>
        private static double NoteHeight(ToolContext ctx)
        {
            double s = PaperScale(ctx);
            return ctx.Standard?.DefaultTextHeight(s) ?? 2.5 * s;
        }

        private static ObjectId AddCenteredText(ToolContext ctx, string text, double[] at, double height, Params props)
        {
            var t = new DBText { TextString = text, Height = height, HorizontalMode = TextHorizontalMode.TextCenter, VerticalMode = TextVerticalMode.TextVerticalMid };
            var id = Acad.Add(ctx, t, props);
            t.AlignmentPoint = new Point3d(at[0], at[1], 0);
            t.AdjustAlignment(ctx.Db);
            return id;
        }

        // ------------------------------------------------------------------ annotations

        private static object AddAnnotationExtra(ToolContext ctx, Params p)
        {
            switch (p.Str("kind").Trim().ToLowerInvariant())
            {
                case "arc_length": return ArcLengthDim(ctx, p);
                case "center_mark": return CenterMarks(ctx, p);
                case "area_field": return AreaField(ctx, p);
                case "numbering": return Numbering(ctx, p);
                default: throw ToolException.Invalid("add_annotation_extra: 'kind' must be arc_length, center_mark, area_field or numbering.");
            }
        }

        private static object ArcLengthDim(ToolContext ctx, Params p)
        {
            var h = p.Handle("handle");
            if (!(Acad.GetEntity(ctx, h, false) is Arc a)) throw ToolException.Invalid($"add_annotation_extra arc_length: {h} must be an ARC.");
            var at = p.PointOpt("position");
            // default: the dimension arc 10 mm (paper) outside the arc
            var mid = a.GetPointAtParameter((a.StartParam + a.EndParam) / 2);
            var dir = (mid - a.Center).GetNormal();
            var arcPt = at != null ? Acad.P3(at) : mid + dir * (10 * PaperScale(ctx));
            var dim = new ArcDimension(a.Center, a.StartPoint, a.EndPoint, arcPt, p.Str("text", ""), ObjectId.Null);
            var id = AddDim(ctx, dim, p);
            return DimResult(id, dim);
        }

        private static object CenterMarks(ToolContext ctx, Params p)
        {
            double size = p.Positive("size", 2.5 * PaperScale(ctx));
            bool lines = p.Bool("center_lines", true);
            var created = new List<ObjectId>();
            foreach (var h in p.Handles("handles", 500))
            {
                var e = Acad.GetEntity(ctx, h, false);
                Point3d c;
                double r;
                if (e is Circle ci) { c = ci.Center; r = ci.Radius; }
                else if (e is Arc ar) { c = ar.Center; r = ar.Radius; }
                else throw ToolException.Invalid($"add_annotation_extra center_mark: {h} must be a circle or an arc.");
                double half = size / 2;
                // the cross, then (like DIMCEN < 0) centre lines from a gap past the cross to beyond the circle
                created.Add(Acad.Add(ctx, new Line(c + new Vector3d(-half, 0, 0), c + new Vector3d(half, 0, 0)), p));
                created.Add(Acad.Add(ctx, new Line(c + new Vector3d(0, -half, 0), c + new Vector3d(0, half, 0)), p));
                if (lines && r > size)
                {
                    double from = size, to = r + size;
                    foreach (var v in new[] { Vector3d.XAxis, -Vector3d.XAxis, Vector3d.YAxis, -Vector3d.YAxis })
                        created.Add(Acad.Add(ctx, new Line(c + v * from, c + v * to), p));
                }
            }
            return Acad.Handles(created);
        }

        /// <summary>MText with a field showing the area of a closed object in m², updated by AutoCAD on regen.</summary>
        private static object AreaField(ToolContext ctx, Params p)
        {
            var h = p.Handle("handle");
            var e = Acad.GetEntity(ctx, h, false);
            double area;
            switch (e)
            {
                case Polyline pl when pl.Closed: area = pl.Area; break;
                case Circle ci: area = ci.Area; break;
                case Hatch ha: area = ha.Area; break;
                case Region rg: area = rg.Area; break;
                case Ellipse el: area = el.Area; break;
                default: throw ToolException.Invalid($"add_annotation_extra area_field: {h} must be a closed polyline, circle, ellipse, hatch or region.");
            }
            int dec = p.Int("decimals", 2, 0, 6);
            string prefix = p.Str("prefix", "S = ");
            string unit = p.Str("unit", " m²");
            double[] at = p.PointOpt("position");
            if (at == null)
            {
                var ext = EntityInfo.Extents(e);
                at = ext.HasValue ? new[] { (ext.Value.MinPoint.X + ext.Value.MaxPoint.X) / 2, (ext.Value.MinPoint.Y + ext.Value.MaxPoint.Y) / 2 } : new[] { 0.0, 0 };
            }
            var mt = new MText { Location = Acad.P3(at), Attachment = AttachmentPoint.MiddleCenter, TextHeight = p.Positive("height", NoteHeight(ctx)) };
            string code = $"%<\\AcObjProp Object(%<\\_ObjId {e.ObjectId.OldIdPtr.ToInt64().ToString(CultureInfo.InvariantCulture)}>%).Area \\f \"%lu2%pr{dec}%ct8[1e-006]\">%";
            string plain = (area / 1e6).ToString("F" + dec, CultureInfo.InvariantCulture);
            mt.Contents = prefix + plain + unit;
            var id = Acad.Add(ctx, mt, p, defaults: true);
            mt.TextHeight = p.Positive("height", NoteHeight(ctx));
            bool live = false;
            try
            {
                var fld = new Field(prefix + code + unit);
                fld.Evaluate();
                mt.SetField(fld);
                ctx.Tr.AddNewlyCreatedDBObject(fld, true);
                live = true;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex) { Logger.Warn("area field not created: " + ex.Message); }
            var r = Acad.Handles(id);
            r["area_m2"] = Acad.R(area / 1e6);
            r["field"] = live;
            if (!live) r["note"] = "The field could not be created: the text shows today's area and will not update by itself.";
            return r;
        }

        private static object Numbering(ToolContext ctx, Params p)
        {
            var at = new List<double[]>();
            if (p.Has("handles"))
            {
                foreach (var h in p.Handles("handles", 2000))
                {
                    var e = Acad.GetEntity(ctx, h, false);
                    if (e is Polyline pl && pl.Closed)
                    {
                        var poly = new List<double[]>();
                        for (int i = 0; i < pl.NumberOfVertices; i++) { var v = pl.GetPoint2dAt(i); poly.Add(new[] { v.X, v.Y }); }
                        at.Add(ImportRules.Centroid(poly));
                    }
                    else if (e is Circle ci) at.Add(D2(ci.Center));
                    else if (e is BlockReference br) at.Add(D2(br.Position));
                    else
                    {
                        var ext = EntityInfo.Extents(e);
                        if (!ext.HasValue) throw ToolException.Invalid($"add_annotation_extra numbering: {h} has no position.");
                        at.Add(new[] { (ext.Value.MinPoint.X + ext.Value.MaxPoint.X) / 2, (ext.Value.MinPoint.Y + ext.Value.MaxPoint.Y) / 2 });
                    }
                }
            }
            else at.AddRange(p.Points("points", 1, 2000).Select(q => new[] { q[0], q[1] }));
            double height = p.Positive("height", NoteHeight(ctx));
            var order = ImportRules.Order(at, p.Str("order", "as_given"), Math.Max(height, 1));
            var labels = ImportRules.Numbers(at.Count, p.Str("prefix", ""), p.Int("start", 1), p.Int("step", 1), p.Int("digits", 1, 1, 6), p.Str("suffix", ""));
            var created = new List<ObjectId>();
            var list = new List<object>();
            for (int k = 0; k < order.Count; k++)
            {
                var pt = at[order[k]];
                created.Add(AddCenteredText(ctx, labels[k], pt, height, p));
                list.Add(new Dictionary<string, object> { ["label"] = labels[k], ["at"] = new List<object> { Acad.R(pt[0]), Acad.R(pt[1]) } });
            }
            var r = Acad.Handles(created);
            r["labels"] = list;
            return r;
        }

        // ------------------------------------------------------------------ divide / measure

        private static object DivideCurve(ToolContext ctx, Params p)
        {
            var h = p.Handle("handle");
            if (!(Acad.GetEntity(ctx, h, false) is Curve c)) throw ToolException.Invalid($"divide_curve: {h} must be a line, arc, circle, polyline, ellipse or spline.");
            double total = c.GetDistanceAtParameter(c.EndParam);
            var stations = ImportRules.Stations(total, p.Str("kind").Trim().ToLowerInvariant(), p.Num("value"), c.Closed);
            string block = p.Str("block", null);
            bool align = p.Bool("align", true);
            ObjectId btrId = ObjectId.Null;
            if (!string.IsNullOrEmpty(block))
            {
                var bt = (BlockTable)ctx.Tr.GetObject(ctx.Db.BlockTableId, OpenMode.ForRead);
                if (!bt.Has(block)) throw ToolException.Invalid($"divide_curve: block '{block}' is not defined (list_block_defs, define_block).");
                btrId = bt[block];
            }
            var created = new List<ObjectId>();
            foreach (var d in stations)
            {
                var pt = c.GetPointAtDist(d);
                if (btrId.IsNull) { created.Add(Acad.Add(ctx, new DBPoint(pt), p)); continue; }
                double rot = 0;
                if (align)
                {
                    var der = c.GetFirstDerivative(c.GetParameterAtDistance(d));
                    rot = Math.Atan2(der.Y, der.X);
                }
                created.Add(Acad.Add(ctx, new BlockReference(pt, btrId) { Rotation = rot }, p));
            }
            var r = Acad.Handles(created);
            r["count"] = created.Count;
            r["length"] = Acad.R(total);
            return r;
        }

        // ------------------------------------------------------------------ groups and regions

        private static object CombineEntities(ToolContext ctx, Params p)
        {
            switch (p.Str("kind").Trim().ToLowerInvariant())
            {
                case "group":
                    {
                        var hs = p.Handles("handles", MaxModifyHandles);
                        var gd = (DBDictionary)ctx.Tr.GetObject(ctx.Db.GroupDictionaryId, OpenMode.ForWrite);
                        string name = p.Str("name", null);
                        if (string.IsNullOrEmpty(name)) { int i = 1; do name = "CC-GROUP-" + i++; while (gd.Contains(name)); }
                        if (gd.Contains(name)) throw ToolException.Invalid($"combine_entities group: a group named '{name}' already exists.");
                        var g = new Group(p.Str("description", ""), true);
                        gd.SetAt(name, g);
                        ctx.Tr.AddNewlyCreatedDBObject(g, true);
                        g.Append(new ObjectIdCollection(hs.Select(h => Acad.IdFromHandle(ctx.Db, h)).ToArray()));
                        return new Dictionary<string, object> { ["group"] = name, ["count"] = hs.Count };
                    }
                case "ungroup":
                    {
                        var gd = (DBDictionary)ctx.Tr.GetObject(ctx.Db.GroupDictionaryId, OpenMode.ForWrite);
                        string name = p.Str("name");
                        if (!gd.Contains(name)) throw ToolException.Invalid($"combine_entities ungroup: no group named '{name}'.");
                        var g = (Group)ctx.Tr.GetObject(gd.GetAt(name), OpenMode.ForWrite);
                        int n = g.NumEntities;
                        g.Erase();
                        return new Dictionary<string, object> { ["ungrouped"] = name, ["count"] = n };
                    }
                case "region":
                    {
                        var hs = p.Handles("handles", 1000);
                        var curves = new DBObjectCollection();
                        var srcs = hs.Select(h => Acad.GetEntity(ctx, h, false)).ToList();
                        foreach (var e in srcs)
                        {
                            if (!(e is Curve cv) || !(cv.Closed || cv is Circle)) throw ToolException.Invalid($"combine_entities region: {e.Handle} must be a closed curve.");
                            curves.Add(cv);
                        }
                        var regs = Region.CreateFromCurves(curves);
                        var created = new List<ObjectId>();
                        foreach (DBObject o in regs) created.Add(Acad.Add(ctx, (Entity)o, p));
                        if (!p.Bool("keep_sources", true))
                            foreach (var e in srcs) { Acad.EnsureLayerUnlocked(ctx, e, e.Handle.ToString()); e.UpgradeOpen(); e.Erase(); }
                        var r = Acad.Handles(created);
                        r["area_m2"] = Acad.R(regs.Cast<Region>().Sum(x => x.Area) / 1e6);
                        return r;
                    }
                case "union":
                case "subtract":
                case "intersect":
                    {
                        var kind = p.Str("kind").Trim().ToLowerInvariant();
                        var hs = p.Handles("handles", 1000);
                        if (hs.Count < 2) throw ToolException.Invalid($"combine_entities {kind}: give at least 2 regions (the first is the base).");
                        var regs = hs.Select(h => Acad.GetEntity(ctx, h, true) as Region).ToList();
                        if (regs.Any(x => x == null)) throw ToolException.Invalid($"combine_entities {kind}: every handle must be a REGION (make them with kind \"region\").");
                        var op = kind == "union" ? BooleanOperationType.BoolUnite : kind == "subtract" ? BooleanOperationType.BoolSubtract : BooleanOperationType.BoolIntersect;
                        var baseReg = regs[0];
                        foreach (var o in regs.Skip(1)) baseReg.BooleanOperation(op, o); // the others become empty
                        foreach (var o in regs.Skip(1)) if (!o.IsErased) o.Erase();
                        return new Dictionary<string, object>
                        {
                            ["handles"] = new List<object> { baseReg.Handle.ToString() },
                            ["area_m2"] = Acad.R(baseReg.Area / 1e6),
                            ["erased"] = hs.Count - 1,
                        };
                    }
                default:
                    throw ToolException.Invalid("combine_entities: 'kind' must be group, ungroup, region, union, subtract or intersect.");
            }
        }

        // ------------------------------------------------------------------ import

        private static string ExistingFile(Params p, string[] exts, string what)
        {
            var path = p.Str("path").Trim().Trim('"');
            if (!Path.IsPathRooted(path)) throw ToolException.Invalid($"import_file: 'path' must be a full path ({what}).");
            if (!exts.Contains(Path.GetExtension(path).ToLowerInvariant()))
                throw ToolException.Invalid($"import_file: {what} must be one of {string.Join(", ", exts)}.");
            if (!File.Exists(path)) throw ToolException.Invalid($"import_file: file not found: {path}. Ask the user for the right path.");
            return path;
        }

        private static object ImportFile(ToolContext ctx, Params p)
        {
            switch (p.Str("kind").Trim().ToLowerInvariant())
            {
                case "points": return ImportPoints(ctx, p);
                case "image": return ImportImage(ctx, p);
                case "drawing": return ImportDrawing(ctx, p);
                default: throw ToolException.Invalid("import_file: 'kind' must be points, image or drawing.");
            }
        }

        private static object ImportPoints(ToolContext ctx, Params p)
        {
            var path = ExistingFile(p, new[] { ".csv", ".txt", ".tsv", ".xlsx" }, "a coordinate table");
            int? Col(string n) => p.Has(n) ? p.Int(n, 0, 0, 255) : (int?)null;
            var pts = ImportRules.Points(ImportRules.ReadTable(path), Col("x_column"), Col("y_column"), Col("z_column"), Col("name_column"),
                p.Bool("swap_xy", false), p.Positive("scale", 1), p.PointOpt("origin"));
            string draw = p.Str("draw", "points").ToLowerInvariant();
            var created = new List<ObjectId>();
            double th = p.Positive("text_height", NoteHeight(ctx));
            switch (draw)
            {
                case "points":
                    foreach (var q in pts) created.Add(Acad.Add(ctx, new DBPoint(new Point3d(q.X, q.Y, q.Z)), p));
                    break;
                case "polyline":
                    created.Add(Acad.Add(ctx, Acad.MakePolyline(pts.Select(q => new[] { q.X, q.Y, 0.0 }).ToList(), p.Bool("closed", false)), p));
                    break;
                case "block":
                    {
                        var block = p.Str("block");
                        var bt = (BlockTable)ctx.Tr.GetObject(ctx.Db.BlockTableId, OpenMode.ForRead);
                        if (!bt.Has(block)) throw ToolException.Invalid($"import_file points: block '{block}' is not defined.");
                        foreach (var q in pts) created.Add(Acad.Add(ctx, new BlockReference(new Point3d(q.X, q.Y, q.Z), bt[block]), p));
                        break;
                    }
                default: throw ToolException.Invalid("import_file points: 'draw' must be points, polyline or block.");
            }
            if (p.Bool("labels", false))
                foreach (var q in pts.Where(x => !string.IsNullOrEmpty(x.Name)))
                    created.Add(Acad.Add(ctx, new DBText { TextString = q.Name, Height = th, Position = new Point3d(q.X + th / 2, q.Y + th / 2, 0) }, p));
            var r = Acad.Handles(created);
            r["points"] = pts.Count;
            r["first"] = new List<object> { Acad.R(pts[0].X), Acad.R(pts[0].Y) };
            return r;
        }

        private static object ImportImage(ToolContext ctx, Params p)
        {
            var path = ExistingFile(p, new[] { ".png", ".jpg", ".jpeg", ".bmp", ".tif", ".tiff", ".gif" }, "an image");
            var at = Acad.P3(p.Point("position"));
            var dictId = RasterImageDef.GetImageDictionary(ctx.Db);
            if (dictId.IsNull) dictId = RasterImageDef.CreateImageDictionary(ctx.Db);
            var dict = (DBDictionary)ctx.Tr.GetObject(dictId, OpenMode.ForWrite);
            string name = Path.GetFileNameWithoutExtension(path);
            for (int i = 2; dict.Contains(name); i++) name = Path.GetFileNameWithoutExtension(path) + "-" + i;
            var def = new RasterImageDef { SourceFileName = path };
            def.Load();
            var defId = dict.SetAt(name, def);
            ctx.Tr.AddNewlyCreatedDBObject(def, true);
            var size = def.Size;
            double width = p.Positive("width", size.X);
            double height = width * size.Y / Math.Max(size.X, 1e-9);
            double rot = Geometry.DegToRad(p.Num("rotation", 0));
            var u = new Vector3d(Math.Cos(rot), Math.Sin(rot), 0) * width;
            var v = new Vector3d(-Math.Sin(rot), Math.Cos(rot), 0) * height;
            var img = new RasterImage { ImageDefId = defId, ShowImage = true };
            img.Orientation = new CoordinateSystem3d(at, u, v);
            var id = Acad.Add(ctx, img, p);
            img.AssociateRasterDef(def); // links the image to its definition (and the definition's reactor)
            var r = Acad.Handles(id);
            r["size_mm"] = new List<object> { Acad.R(width), Acad.R(height) };
            r["note"] = "The image is linked by its path: keep the file next to the drawing when sending it.";
            return r;
        }

        private static object ImportDrawing(ToolContext ctx, Params p)
        {
            var path = ExistingFile(p, new[] { ".dwg", ".dxf" }, "a drawing");
            var at = Acad.P3(p.Point("position"));
            string name = p.Str("block_name", null) ?? Path.GetFileNameWithoutExtension(path);
            var bt = (BlockTable)ctx.Tr.GetObject(ctx.Db.BlockTableId, OpenMode.ForRead);
            if (bt.Has(name)) throw ToolException.Invalid($"import_file drawing: a block named '{name}' already exists; pass block_name.");
            ObjectId btrId;
            using (var src = new Database(false, true))
            {
                if (Path.GetExtension(path).Equals(".dxf", StringComparison.OrdinalIgnoreCase)) src.DxfIn(path, null);
                else src.ReadDwgFile(path, FileOpenMode.OpenForReadAndAllShare, true, "");
                btrId = ctx.Db.Insert(name, src, true);
            }
            var br = new BlockReference(at, btrId) { ScaleFactors = new Scale3d(p.Positive("scale", 1)) };
            var id = Acad.Add(ctx, br, p);
            if (!p.Bool("explode", false))
            {
                var r0 = Acad.Handles(id);
                r0["block"] = name;
                return r0;
            }
            var parts = new DBObjectCollection();
            br.Explode(parts);
            var space = (BlockTableRecord)ctx.Tr.GetObject(br.OwnerId, OpenMode.ForWrite);
            var created = new List<ObjectId>();
            foreach (DBObject o in parts)
            {
                if (!(o is Entity en)) { o.Dispose(); continue; }
                created.Add(space.AppendEntity(en));
                ctx.Tr.AddNewlyCreatedDBObject(en, true);
            }
            br.Erase();
            var r = Acad.Handles(created);
            r["block"] = name;
            return r;
        }
    }
}
