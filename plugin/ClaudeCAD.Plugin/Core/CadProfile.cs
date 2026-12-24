using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    // "Bản vẽ gốc" (docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md, G1): bản vẽ DWG / DXF trong thư mục dự án, đọc chỉ đọc ở nền
    // (Drawing/FolderCadTools.cs) thành mô hình trung tính dưới đây; phần tóm tắt / truy vấn ở đây không phụ thuộc AutoCAD.

    public sealed class CadLayer
    {
        public string Name = "";
        /// <summary>Màu ACI 1–255; 0 = không rõ; -1 = màu thật (TrueColor ghi ở Rgb).</summary>
        public int Color;
        public string Rgb;
        public string Linetype = "";
        /// <summary>Nét in (mm); null = mặc định.</summary>
        public double? Lineweight;
        public bool Off, Frozen, Locked;
    }

    public sealed class CadEntity
    {
        /// <summary>LINE | POLYLINE | CIRCLE | ARC | TEXT | MTEXT | INSERT | DIMENSION | HATCH | SPLINE | ELLIPSE | POINT | PROXY | OTHER</summary>
        public string Type = "OTHER";
        public string Layer = "";
        public string Handle = "";
        /// <summary>Điểm đầu (đường, polyline, cung) / tâm (đường tròn, ellipse) / điểm chèn (block) / vị trí chữ.</summary>
        public double[] P1;
        /// <summary>Điểm cuối (đường, polyline hở, cung).</summary>
        public double[] P2;
        public double Length;
        public double Radius;
        public bool Closed;
        public int Vertices;
        public double Area;
        public string Text;
        public double Height;
        public string Block;
        public bool Xref;
        public double Rotation;
        /// <summary>Thuộc tính của block đã chèn (tag → chữ), theo thứ tự trong block; null = không có.</summary>
        public List<KeyValuePair<string, string>> Attributes;
        /// <summary>Câu nhắc của từng thuộc tính (cùng thứ tự với <see cref="Attributes"/>).</summary>
        public List<string> Prompts;
        /// <summary>Số bản của đối tượng này (block chèn kiểu mảng: hàng × cột).</summary>
        public int Copies = 1;
        /// <summary>Ký hiệu cắt / chi tiết do sheet_ref gắn: đang trỏ tới tờ nào (tag, file, handle, number); null = không phải.</summary>
        public Dictionary<string, object> SheetRef;
        /// <summary>Kích thước: tên dimstyle.</summary>
        public string Style;
    }

    public sealed class CadDrawing
    {
        /// <summary>Đọc từ bản vẽ đang mở (gồm cả phần chưa lưu), không phải từ file: không nhớ lại cho lần sau.</summary>
        public bool Live;
        public string File = "";
        public int InsUnits;
        public double[] ExtMin, ExtMax;
        public readonly List<CadLayer> Layers = new List<CadLayer>();
        public readonly List<CadEntity> Entities = new List<CadEntity>();
        public readonly List<string> TextStyles = new List<string>();
        public readonly List<string> DimStyles = new List<string>();
        public readonly List<CadDimStyle> DimStyleRows = new List<CadDimStyle>();
        /// <summary>Các trang in (không gồm Model).</summary>
        public readonly List<CadSheet> Sheets = new List<CadSheet>();
        /// <summary>Số chữ font cũ đã đổi sang Unicode khi đọc / chữ có vẻ font cũ nhưng không chắc bảng mã (giữ nguyên).</summary>
        public int LegacyTexts, UnsureTexts;
        /// <summary>Câu nhắc thuộc tính theo block (handle của định nghĩa), để không đọc lại mỗi chỗ chèn.</summary>
        internal readonly Dictionary<string, Dictionary<string, string>> PromptCache = new Dictionary<string, Dictionary<string, string>>();
        /// <summary>Số đối tượng trong model space (kể cả phần không đọc vì quá giới hạn).</summary>
        public int Total;
        /// <summary>Dừng đọc trước khi hết (quá số đối tượng hoặc thời gian).</summary>
        public string Truncated;
    }

    public static class CadProfile
    {
        public const long MaxFileBytes = 100L * 1024 * 1024;
        public const int MaxEntities = 150000;
        public const int MaxLayersShown = 80;
        public const int MaxTextSamples = 80;
        public const int MaxLongest = 30;
        public const int DefaultQueryLimit = 200;
        public const int MaxQueryLimit = 1000;

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>INSUNITS → tên + số mm của một đơn vị (0 = không rõ).</summary>
        public static (string name, double mm) Units(int insUnits)
        {
            switch (insUnits)
            {
                case 1: return ("inch", 25.4);
                case 2: return ("foot", 304.8);
                case 4: return ("mm", 1);
                case 5: return ("cm", 10);
                case 6: return ("m", 1000);
                case 7: return ("km", 1e6);
                case 0: return ("không đặt đơn vị", 0);
                default: return ("mã " + insUnits, 0);
            }
        }

        private static double R(double v, int d = 3) => Math.Round(v, d);
        private static List<object> Pt(double[] p) => p == null ? null : p.Take(2).Select(v => (object)R(v)).ToList();

        /// <summary>Phạm vi thật từ các điểm đã đọc (EXTMIN / EXTMAX trong file có thể cũ).</summary>
        public static (double[] min, double[] max) Bounds(IEnumerable<CadEntity> ents)
        {
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            foreach (var e in ents.Where(x => !x.Xref && x.Type != "PROXY"))   // điểm chèn xref (thường 0,0) không phải hình học của bản vẽ
                foreach (var p in new[] { e.P1, e.P2 })
                {
                    if (p == null || p.Length < 2 || double.IsNaN(p[0]) || double.IsNaN(p[1])) continue;
                    double r = e.Type == "CIRCLE" ? e.Radius : 0;   // đường tròn: P1 là tâm; cung: P1 / P2 là hai đầu
                    x0 = Math.Min(x0, p[0] - r); y0 = Math.Min(y0, p[1] - r);
                    x1 = Math.Max(x1, p[0] + r); y1 = Math.Max(y1, p[1] + r);
                }
            return x0 > x1 ? (null, null) : (new[] { x0, y0 }, new[] { x1, y1 });
        }

        /// <summary>
        /// Hồ sơ gọn cho Claude: đơn vị, phạm vi, layer (màu, nét, số đối tượng, loại chủ yếu), chiều cao chữ, block, chữ tiêu biểu
        /// theo layer, các đường dài nhất. Chỉ số liệu đọc được từ file; không suy diễn "file này để làm gì" (việc của Claude).
        /// </summary>
        public static Dictionary<string, object> Build(CadDrawing d)
        {
            var (uname, umm) = Units(d.InsUnits);
            var (bmin, bmax) = Bounds(d.Entities);
            var byLayer = d.Entities.GroupBy(e => e.Layer ?? "", StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

            var layers = d.Layers
                .Select(l => new { L = l, Ents = byLayer.TryGetValue(l.Name, out var es) ? es : new List<CadEntity>() })
                .OrderByDescending(x => x.Ents.Count).ThenBy(x => x.L.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var layerRows = layers.Take(MaxLayersShown).Select(x =>
            {
                var row = new Dictionary<string, object> { ["name"] = x.L.Name, ["count"] = x.Ents.Count };
                if (x.L.Color != 0) row["color"] = x.L.Color == -1 ? (object)x.L.Rgb : x.L.Color;
                if (!string.IsNullOrEmpty(x.L.Linetype) && !x.L.Linetype.Equals("Continuous", StringComparison.OrdinalIgnoreCase)) row["linetype"] = x.L.Linetype;
                if (x.L.Lineweight.HasValue) row["lineweight_mm"] = R(x.L.Lineweight.Value, 2);
                var flags = new List<string>();
                if (x.L.Off) flags.Add("tắt");
                if (x.L.Frozen) flags.Add("đóng băng");
                if (x.L.Locked) flags.Add("khóa");
                if (flags.Count > 0) row["state"] = string.Join(", ", flags);
                if (x.Ents.Count > 0)
                    row["types"] = string.Join(", ", x.Ents.GroupBy(e => e.Type).OrderByDescending(g => g.Count()).Take(3).Select(g => g.Key + " " + g.Count()));
                return (object)row;
            }).ToList();

            var texts = d.Entities.Where(e => (e.Type == "TEXT" || e.Type == "MTEXT") && !string.IsNullOrWhiteSpace(e.Text)).ToList();
            var heights = texts.Where(t => t.Height > 0).GroupBy(t => R(t.Height, 2)).OrderByDescending(g => g.Count()).Take(12)
                .Select(g => (object)new Dictionary<string, object> { ["height"] = g.Key, ["count"] = g.Count(), ["layers"] = string.Join(", ", g.Select(t => t.Layer).Distinct().Take(4)) }).ToList();

            // chữ tiêu biểu: mỗi layer vài chữ khác nhau (tên trục, tên đường, cao độ…), lần lượt từng layer cho đều
            var samples = new List<object>();
            var perLayer = texts.GroupBy(t => t.Layer).OrderByDescending(g => g.Count())
                .Select(g => g.GroupBy(t => Clip(t.Text, 60)).Select(x => x.First()).Take(5).ToList()).ToList();
            for (int i = 0; i < 5 && samples.Count < MaxTextSamples; i++)
                foreach (var list in perLayer)
                    if (i < list.Count && samples.Count < MaxTextSamples)
                        samples.Add(new Dictionary<string, object> { ["layer"] = list[i].Layer, ["text"] = Clip(list[i].Text, 60), ["at"] = Pt(list[i].P1), ["height"] = R(list[i].Height, 2) });

            var blocks = d.Entities.Where(e => e.Type == "INSERT" && !e.Xref && !string.IsNullOrEmpty(e.Block)).GroupBy(e => e.Block, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(g => g.Count()).Take(40)
                .Select(g => (object)new Dictionary<string, object>
                {
                    ["name"] = g.Key, ["count"] = g.Count(), ["layers"] = string.Join(", ", g.Select(b => b.Layer).Distinct().Take(3)),
                    ["at"] = g.Take(3).Select(b => (object)Pt(b.P1)).ToList(),
                }).ToList();
            var xrefs = d.Entities.Where(e => e.Type == "INSERT" && e.Xref).Select(e => e.Block).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            // đường dài nhất: tối đa 2 mỗi layer, rồi lấy dài nhất toàn bản vẽ (tim đường, mép đường, ranh lô, trục…)
            var longest = d.Entities.Where(e => (e.Type == "LINE" || e.Type == "POLYLINE" || e.Type == "ARC" || e.Type == "SPLINE") && e.Length > 0)
                .GroupBy(e => e.Layer).SelectMany(g => g.OrderByDescending(e => e.Length).Take(2))
                .OrderByDescending(e => e.Length).Take(MaxLongest)
                .Select(e =>
                {
                    var row = new Dictionary<string, object> { ["layer"] = e.Layer, ["type"] = e.Type, ["handle"] = e.Handle, ["length"] = R(e.Length, 1), ["start"] = Pt(e.P1), ["end"] = Pt(e.P2) };
                    if (e.Closed) row["closed"] = true;
                    if (e.Vertices > 0) row["vertices"] = e.Vertices;
                    return (object)row;
                }).ToList();

            var r = new Dictionary<string, object>
            {
                ["file"] = d.File,
                ["units"] = uname,
                ["entities"] = d.Total,
                ["by_type"] = d.Entities.GroupBy(e => e.Type).OrderByDescending(g => g.Count()).ToDictionary(g => g.Key, g => (object)g.Count()),
                ["layers_total"] = d.Layers.Count,
                ["layers_empty"] = layers.Count(x => x.Ents.Count == 0),
                ["layers"] = layerRows,
                ["text_heights"] = heights,
                ["text_samples"] = samples,
                ["blocks"] = blocks,
                ["longest"] = longest,
            };
            if (umm > 0) r["mm_per_unit"] = umm;
            if (bmin != null) r["extents"] = new Dictionary<string, object> { ["min"] = Pt(bmin), ["max"] = Pt(bmax), ["size"] = new List<object> { R(bmax[0] - bmin[0], 1), R(bmax[1] - bmin[1], 1) } };
            if (d.TextStyles.Count > 0) r["text_styles"] = d.TextStyles.Take(20).Cast<object>().ToList();
            if (d.DimStyles.Count > 0) r["dim_styles"] = d.DimStyles.Take(20).Cast<object>().ToList();
            var used = d.DimStyleRows.Where(s => s.Count > 0).OrderByDescending(s => s.Count).Take(10).ToList();
            if (used.Count > 0)
                r["dim_styles_used"] = used.Select(s => (object)new Dictionary<string, object>
                    { ["name"] = s.Name, ["count"] = s.Count, ["text_height"] = R(s.TextHeight), ["dimscale"] = R(s.Scale), ["arrow"] = s.Arrow, ["arrow_size"] = R(s.ArrowSize) }).ToList();
            if (d.Sheets.Count > 0) r["sheets"] = SheetInfo.Profile(d);
            var inModel = SheetInfo.TitleBlocks(d.Entities);
            if (inModel.Count > 0) r["title_blocks_in_model"] = inModel.Take(SheetInfo.MaxSheetsShown).Select(t => (object)SheetInfo.ToJson(t, inModel.Count <= 10)).ToList();
            if (xrefs.Count > 0) r["xrefs"] = xrefs.Cast<object>().ToList();
            int proxies = d.Entities.Count(e => e.Type == "PROXY");
            var notes = new List<object>();
            if (layers.Count > MaxLayersShown) notes.Add($"Chỉ liệt kê {MaxLayersShown}/{layers.Count} layer nhiều đối tượng nhất.");
            if (proxies > 0) notes.Add($"{proxies} đối tượng proxy (của ứng dụng khác, vd. Civil 3D): không đọc được hình học.");
            if (d.Truncated != null) notes.Add("Đọc chưa hết bản vẽ: " + d.Truncated + ". Số liệu tính trên phần đã đọc.");
            if (d.Sheets.Count > SheetInfo.MaxSheetsShown) notes.Add($"Chỉ liệt kê {SheetInfo.MaxSheetsShown}/{d.Sheets.Count} trang in đầu.");
            notes.AddRange(FontNotes(d));
            if (umm == 0) notes.Add("Bản vẽ không đặt đơn vị (INSUNITS): hỏi khách đơn vị trước khi dựng theo tọa độ.");
            if (notes.Count > 0) r["notes"] = notes;
            r["data_notice"] = FolderTools.DataNotice;
            r["summary"] = $"{System.IO.Path.GetFileName(d.File)} · {d.Total} đối tượng, {d.Layers.Count} layer" + (d.Sheets.Count > 0 ? $", {d.Sheets.Count} trang in" : "");
            return r;
        }

        /// <summary>Ghi chú về chữ font cũ (TCVN3, VNI).</summary>
        public static IEnumerable<object> FontNotes(CadDrawing d)
        {
            if (d.LegacyTexts > 0) yield return $"{d.LegacyTexts} chữ dùng font cũ (TCVN3 / VNI) đã đọc ra Unicode; bản vẽ không đổi.";
            if (d.UnsureTexts > 0) yield return $"{d.UnsureTexts} chữ dùng font tiếng Việt không rõ bảng mã: để nguyên ký tự gốc, không đoán. Nói cho người dùng biết.";
        }

        private static string Clip(string s, int n)
        {
            s = (s ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
            return s.Length <= n ? s : s.Substring(0, n) + "…";
        }

        /// <summary>
        /// Đối tượng của bản vẽ gốc theo layer / loại / vùng (khung chữ nhật, đối tượng có điểm nằm trong khung). Kết quả gọn như
        /// list_entities; limit mặc định 200, tối đa 1000.
        /// </summary>
        public static Dictionary<string, object> Query(CadDrawing d, IList<string> layers, IList<string> types, double[] window, int limit, string layout = null)
        {
            limit = Math.Max(1, Math.Min(MaxQueryLimit, limit <= 0 ? DefaultQueryLimit : limit));
            var lset = layers == null || layers.Count == 0 ? null : new HashSet<string>(layers, StringComparer.OrdinalIgnoreCase);
            var tset = types == null || types.Count == 0 ? null : new HashSet<string>(types.Select(t => t.ToUpperInvariant()));
            bool In(double[] p) => p != null && p.Length >= 2 && p[0] >= window[0] && p[0] <= window[2] && p[1] >= window[1] && p[1] <= window[3];
            var source = d.Entities;
            if (!string.IsNullOrEmpty(layout) && !layout.Equals("Model", StringComparison.OrdinalIgnoreCase))
                source = (d.Sheets.FirstOrDefault(s => s.Name.Equals(layout, StringComparison.OrdinalIgnoreCase))
                    ?? throw ToolException.Invalid($"Bản vẽ không có trang in \"{layout}\". Có: {string.Join(", ", d.Sheets.Take(30).Select(s => s.Name))}.")).Entities;
            var hits = source.Where(e => (lset == null || lset.Contains(e.Layer)) && (tset == null || tset.Contains(e.Type))
                                            && (window == null || In(e.P1) || In(e.P2))).ToList();
            var rows = hits.Take(limit).Select(e =>
            {
                var row = new Dictionary<string, object> { ["h"] = e.Handle, ["t"] = e.Type, ["l"] = e.Layer };
                if (e.P1 != null) row["p1"] = Pt(e.P1);
                if (e.P2 != null) row["p2"] = Pt(e.P2);
                if (e.Length > 0) row["len"] = R(e.Length, 1);
                if (e.Radius > 0) row["r"] = R(e.Radius);
                if (e.Closed) row["closed"] = true;
                if (e.Area > 0) row["area"] = R(e.Area, 1);
                if (e.Vertices > 0) row["n"] = e.Vertices;
                if (!string.IsNullOrEmpty(e.Text)) row["text"] = Clip(e.Text, 120);
                if (e.Height > 0) row["ht"] = R(e.Height, 2);
                if (!string.IsNullOrEmpty(e.Block)) row["block"] = e.Block;
                if (e.Xref) row["xref"] = true;
                if (e.Attributes != null && e.Attributes.Count > 0) row["attributes"] = e.Attributes.GroupBy(a => a.Key).ToDictionary(g => g.Key, g => (object)Clip(g.First().Value, 80));
                if (Math.Abs(e.Rotation) > 1e-9) row["rot"] = R(e.Rotation, 2);
                return (object)row;
            }).ToList();
            var r = new Dictionary<string, object>
            {
                ["file"] = d.File,
                ["matched"] = hits.Count,
                ["count"] = rows.Count,
                ["entities"] = rows,
                ["data_notice"] = FolderTools.DataNotice,
                ["summary"] = $"{System.IO.Path.GetFileName(d.File)} · {hits.Count} đối tượng",
            };
            var (_, mm) = Units(d.InsUnits);
            r["units"] = Units(d.InsUnits).name;
            if (mm > 0) r["mm_per_unit"] = mm;
            if (hits.Count > rows.Count) r["truncated"] = $"Còn {hits.Count - rows.Count} đối tượng: thu hẹp bằng layers / types / window.";
            if (d.Truncated != null) r["note"] = "Đọc chưa hết bản vẽ: " + d.Truncated + ".";
            return r;
        }
    }
}
