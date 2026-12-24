using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    // Trang in và khung tên (docs/ke-hoach-ve-shop.md, việc 14, 2, 4a). Phần nhận khung tên / số tờ không phụ thuộc AutoCAD.

    public sealed class CadViewport
    {
        /// <summary>Mẫu số tỷ lệ thật (1:100 → 100); 0 = không rõ (bản vẽ không đặt đơn vị).</summary>
        public double Scale;
        public double Width, Height;
        public double[] Center;
        /// <summary>Vùng mô hình nhìn thấy [x1, y1, x2, y2]; null = không tính được.</summary>
        public double[] Window;
    }

    /// <summary>Một trang in (layout) đã đọc.</summary>
    public sealed class CadSheet
    {
        public string Name = "";
        public int Order;
        /// <summary>Khổ giấy (mm) đặt trong trang; 0 = không rõ.</summary>
        public double PaperW, PaperH;
        public readonly List<CadViewport> Viewports = new List<CadViewport>();
        public readonly List<CadEntity> Entities = new List<CadEntity>();
        public int Total;
    }

    /// <summary>Kiểu kích thước (dimstyle) của bản vẽ.</summary>
    public sealed class CadDimStyle
    {
        public string Name = "", TextStyle = "", Arrow = "";
        public double TextHeight, ArrowSize, Scale = 1, ExtOffset, ExtBeyond;
        public int Decimals;
        public bool Annotative;
        /// <summary>Số kích thước đang dùng kiểu này.</summary>
        public int Count;
    }

    /// <summary>Khung tên = block có thuộc tính nhận ra được số tờ hoặc tên tờ.</summary>
    public sealed class TitleBlock
    {
        public string Block = "", Handle = "";
        /// <summary>number | name | scale | date | revision | project | drawn | checked → tên ô (tag) trong block.</summary>
        public readonly Dictionary<string, string> Tags = new Dictionary<string, string>();
        public List<KeyValuePair<string, string>> Attributes = new List<KeyValuePair<string, string>>();
        public string Value(string field) => Tags.TryGetValue(field, out var tag) ? Attributes.Where(a => a.Key.Equals(tag, StringComparison.OrdinalIgnoreCase)).Select(a => (a.Value ?? "").Trim()).FirstOrDefault() ?? "" : "";
        public string Number => Value("number");
        public string Name => Value("name");
    }

    public static class SheetInfo
    {
        public const int MaxSheetsShown = 60;
        public static readonly string[] Fields = { "number", "name", "scale", "date", "revision", "project", "drawn", "checked" };

        // tên ô khung tên hay gặp, đã bỏ dấu và mọi ký tự không phải chữ / số; so nguyên tên, rồi mới so phần chứa
        private static readonly (string field, string[] exact, string[] contains)[] Known =
        {
            ("revision", new[] { "rev", "ls", "lansua", "phienban" }, new[] { "revision", "revno", "lanhieuchinh", "hieuchinh", "solansua", "lansua" }),
            ("scale", new[] { "tl", "tyle", "tile", "scale" }, new[] { "scale", "tyle", "tylebv" }),
            ("date", new[] { "date", "ngay" }, new[] { "ngay", "date", "hoanthanh" }),
            ("checked", new[] { "kt", "kiem", "check", "chk" }, new[] { "kiemtra", "nguoikiem", "checked" }),
            ("drawn", new[] { "ve", "drawn", "drw" }, new[] { "nguoive", "drawnby", "theohien", "thehien" }),
            ("number", new[] { "sobv", "sbv", "kh", "khbv", "sh", "shbv", "no", "sheet", "dwgno", "so", "sohieu", "kyhieu", "mabv" },
                       new[] { "sobanve", "kyhieubanve", "sohieubanve", "sheetno", "sheetnumber", "drawingno", "drawingnumber", "dwgno", "dwgnum", "kyhieubv", "sohieubv", "sobv", "mabanve" }),
            ("name", new[] { "tenbv", "tbv", "title", "ten", "tieude" },
                     new[] { "tenbanve", "sheetname", "sheettitle", "drawingtitle", "drawingname", "dwgtitle", "dwgname", "tenbv" }),
            ("project", new[] { "duan", "project", "congtrinh", "ct" }, new[] { "tenduan", "projectname", "congtrinh" }),
        };

        private static string Key(string s) => new string(TextMatch.Fold(s ?? "").Where(char.IsLetterOrDigit).ToArray());

        /// <summary>Ô khung tên này là gì (theo tên ô, rồi theo câu nhắc của ô); null = không nhận ra.</summary>
        public static string FieldOf(string tag, string prompt = null)
        {
            foreach (var s in new[] { Key(tag), Key(prompt) })
            {
                if (s.Length == 0) continue;
                foreach (var (field, exact, _) in Known) if (exact.Contains(s)) return field;
                foreach (var (field, _, contains) in Known) if (contains.Any(c => s.Contains(c))) return field;
            }
            return null;
        }

        /// <summary>Ghép ô → trường của một block; map = chuẩn dự án (thắng phần tự nhận).</summary>
        public static TitleBlock Read(CadEntity e, IDictionary<string, string> map = null)
        {
            if (e?.Attributes == null || e.Attributes.Count == 0) return null;
            var t = new TitleBlock { Block = e.Block ?? "", Handle = e.Handle, Attributes = e.Attributes };
            if (map != null)
                foreach (var kv in map)
                    if (e.Attributes.Any(a => a.Key.Equals(kv.Value, StringComparison.OrdinalIgnoreCase))) t.Tags[kv.Key] = kv.Value;
            for (int i = 0; i < e.Attributes.Count; i++)
            {
                var f = FieldOf(e.Attributes[i].Key, e.Prompts != null && i < e.Prompts.Count ? e.Prompts[i] : null);
                if (f != null && !t.Tags.ContainsKey(f) && !t.Tags.Values.Contains(e.Attributes[i].Key, StringComparer.OrdinalIgnoreCase)) t.Tags[f] = e.Attributes[i].Key;
            }
            return t;
        }

        /// <summary>
        /// Các khung tên trong một trang (hoặc trong mô hình). block = tên block khung tên theo chuẩn dự án: chỉ nhận block đó. Không có chuẩn thì
        /// nhận block có đủ ô số tờ VÀ ô tên tờ; hoặc có một trong hai cùng ít nhất 3 ô nhận ra được. Block ghi trục, cao độ không lọt vào đây.
        /// </summary>
        public static List<TitleBlock> TitleBlocks(IEnumerable<CadEntity> ents, string block = null, IDictionary<string, string> map = null)
        {
            var res = new List<TitleBlock>();
            foreach (var e in ents.Where(x => x.Type == "INSERT" && x.Attributes != null && x.Attributes.Count > 0))
            {
                bool mine = !string.IsNullOrEmpty(block) && string.Equals(e.Block, block, StringComparison.OrdinalIgnoreCase);
                var t = Read(e, mine ? map : null);
                if (mine) { res.Add(t); continue; }
                bool n = t.Tags.ContainsKey("number"), m = t.Tags.ContainsKey("name");
                if ((n && m) || ((n || m) && t.Tags.Count >= 3)) res.Add(t);
            }
            // chuẩn đã chỉ rõ block nào và trang có block đó: bỏ các block khác
            if (!string.IsNullOrEmpty(block) && res.Any(t => t.Block.Equals(block, StringComparison.OrdinalIgnoreCase))) res.RemoveAll(t => !t.Block.Equals(block, StringComparison.OrdinalIgnoreCase));
            return res;
        }

        public static Dictionary<string, object> ToJson(TitleBlock t, bool attributes = true)
        {
            var r = new Dictionary<string, object> { ["block"] = t.Block, ["handle"] = t.Handle };
            foreach (var f in Fields) if (t.Tags.ContainsKey(f)) r[f] = t.Value(f);
            r["tags"] = t.Tags.ToDictionary(kv => kv.Key, kv => (object)kv.Value);
            if (attributes) r["attributes"] = t.Attributes.GroupBy(a => a.Key).ToDictionary(g => g.Key, g => (object)Clip(g.First().Value, 120));
            return r;
        }

        private static string Clip(string s, int n)
        {
            s = (s ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
            return s.Length <= n ? s : s.Substring(0, n) + "…";
        }

        /// <summary>Phần "trang in" của hồ sơ bản vẽ.</summary>
        public static List<object> Profile(CadDrawing d) => d.Sheets.OrderBy(s => s.Order).Take(MaxSheetsShown).Select(s =>
        {
            var row = new Dictionary<string, object> { ["name"] = s.Name, ["entities"] = s.Total };
            if (s.PaperW > 0 && s.PaperH > 0) row["paper_mm"] = new List<object> { Math.Round(s.PaperW, 1), Math.Round(s.PaperH, 1) };
            if (s.Viewports.Count > 0)
                row["viewports"] = s.Viewports.Select(v => (object)new Dictionary<string, object>
                    { ["scale"] = v.Scale > 0 ? "1:" + ProjectStandard.Num(Math.Round(v.Scale, 2)) : "?", ["size_mm"] = new List<object> { Math.Round(v.Width, 1), Math.Round(v.Height, 1) } }).ToList();
            var tb = TitleBlocks(s.Entities);
            if (tb.Count > 0) row["title_blocks"] = tb.Take(20).Select(t => (object)ToJson(t)).ToList();
            else if (s.Total > 0)
            {
                // khung tên là chữ rời, hoặc block không nhận ra ô: đưa dữ liệu thô, không đoán đâu là số tờ
                var atts = s.Entities.Where(e => e.Attributes != null && e.Attributes.Count > 0).Take(5).ToList();
                if (atts.Count > 0)
                    row["blocks_with_attributes"] = atts.Select(e => (object)new Dictionary<string, object>
                        { ["block"] = e.Block, ["attributes"] = e.Attributes.GroupBy(a => a.Key).ToDictionary(g => g.Key, g => (object)Clip(g.First().Value, 80)) }).ToList();
                var texts = s.Entities.Where(e => (e.Type == "TEXT" || e.Type == "MTEXT") && !string.IsNullOrWhiteSpace(e.Text)).OrderByDescending(e => e.Height).Take(25).ToList();
                if (texts.Count > 0) row["texts"] = texts.Select(e => (object)Clip(e.Text, 80)).ToList();
                row["title_note"] = "Không thấy khung tên có ô số tờ / tên tờ: khung tên là chữ rời, nằm trong bản vẽ nền, hoặc tên ô lạ. Không đoán số tờ; hỏi người dùng.";
            }
            return (object)row;
        }).ToList();
    }

    /// <summary>Cách đánh số tờ: rút mẫu, tìm số trùng, số thiếu trong dãy.</summary>
    public static class SheetNumbering
    {
        private static readonly Regex Split = new Regex(@"^(.*?)(\d+)(\D*)$", RegexOptions.Singleline);

        public static bool TrySplit(string number, out string prefix, out int value, out int width, out string suffix)
        {
            prefix = suffix = ""; value = width = 0;
            var m = Split.Match((number ?? "").Trim());
            if (!m.Success || m.Groups[2].Value.Length > 6) return false;
            prefix = m.Groups[1].Value; suffix = m.Groups[3].Value; width = m.Groups[2].Value.Length;
            value = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            return true;
        }

        public static string Key(string number) => Regex.Replace((number ?? "").Trim().ToUpperInvariant(), @"\s+", "");

        /// <summary>Mẫu đánh số: "KT-##" (số ký tự # = số chữ số), nhiều tờ dùng nhất trước.</summary>
        public static List<KeyValuePair<string, int>> Patterns(IEnumerable<string> numbers) => numbers
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => TrySplit(n, out var p, out _, out var w, out var s) ? p + new string('#', w) + s : null)
            .Where(x => x != null).GroupBy(x => x, StringComparer.OrdinalIgnoreCase)
            .Select(g => new KeyValuePair<string, int>(g.Key, g.Count())).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase).ToList();

        public static List<string> Duplicates(IEnumerable<string> numbers) => numbers.Where(n => !string.IsNullOrWhiteSpace(n))
            .GroupBy(Key).Where(g => g.Count() > 1).Select(g => g.First().Trim()).ToList();

        /// <summary>
        /// Số bị thiếu giữa số nhỏ nhất và lớn nhất của từng dãy cùng đầu (KT-01, KT-03 → KT-02). Dãy phải có từ 2 số; khoảng trống quá 50 số
        /// liền nhau là chuyển nhóm (101 → 201), không tính là thiếu.
        /// </summary>
        public static List<string> Missing(IEnumerable<string> numbers, int max = 100)
        {
            var res = new List<string>();
            var rows = numbers.Select(n => TrySplit(n, out var p, out var v, out var w, out var s) ? (ok: true, p, v, w, s) : (ok: false, p: "", v: 0, w: 0, s: "")).Where(x => x.ok && x.s.Trim().Length == 0);
            foreach (var g in rows.GroupBy(x => Key(x.p)))
            {
                var by = g.GroupBy(x => x.v).OrderBy(x => x.Key).ToList();
                for (int i = 1; i < by.Count && res.Count < max; i++)
                {
                    int a = by[i - 1].Key, b = by[i].Key;
                    if (b - a > 51 || (a / 100 != b / 100 && b - a > 1)) continue;
                    var like = by[i - 1].First();
                    for (int v = a + 1; v < b && res.Count < max; v++) res.Add(like.p + v.ToString(CultureInfo.InvariantCulture).PadLeft(like.w, '0'));
                }
            }
            return res;
        }
    }
}
