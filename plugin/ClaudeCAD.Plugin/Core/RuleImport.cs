using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// FB-13: bảng quy tắc có sẵn cột (Excel theo mẫu, csv, bảng trong Word / Markdown, bản xem plugin từng xuất) → quy tắc, không
    /// gọi AI. File không có bảng như vậy (văn bản tiêu chuẩn) thì trả danh sách trống: CAD phải đọc và đề xuất.
    /// </summary>
    public static class RuleImport
    {
        public const string TemplateName = "Mau bo quy tac ClaudeCAD.xlsx";
        private static readonly string[] Template = { "Đối tượng", "Thông số", "Điều kiện", "Giá trị", "Đến", "Đơn vị", "Layer", "Phạm vi", "Nguồn", "Chữ nguồn" };

        // cột → các tên đã bỏ dấu
        private static readonly Dictionary<string, string[]> Names = new Dictionary<string, string[]>
        {
            ["object"] = new[] { "doi tuong", "cau kien", "hang muc" },
            ["param"] = new[] { "thong so", "dai luong" },
            ["op"] = new[] { "dieu kien", "phep so", "yeu cau" },
            ["value"] = new[] { "gia tri", "gia tri tu", "tu", "gioi han" },
            ["value2"] = new[] { "den", "gia tri den", "gia tri 2" },
            ["unit"] = new[] { "don vi", "dvt" },
            ["layer"] = new[] { "layer", "lop" },
            ["scope"] = new[] { "pham vi", "ap dung" },
            ["kind"] = new[] { "loai" },
            ["source"] = new[] { "nguon", "tai lieu", "tieu chuan" },
            ["text"] = new[] { "chu nguon", "ghi chu", "noi dung", "trich dan", "dien giai" },
            ["no"] = new[] { "#", "stt", "tt" },
        };

        private const string Num = @"(\d[\d ]*(?:[.,]\d+)?)";
        private static readonly Regex Between = new Regex(@"^(?:tu |trong khoang )?" + Num + @"\s*(mm|cm|m2|m²|m)?\s*(?:den|-|–|—|−|~|÷)\s*" + Num + @"\s*([^\d].*)?$", RegexOptions.Compiled);
        private static readonly Regex One = new Regex(@"^(.*?)\s*" + Num + @"\s*(m2|[^\d]*)$", RegexOptions.Compiled);   // "≤ 12,5 m2": số 2 thuộc đơn vị

        /// <summary>Quy tắc trong các bảng của file; trống = file không có bảng quy tắc. skipped = số dòng trong bảng không dùng được.</summary>
        public static List<Rule> FromFile(string path, string sourceName, string sourcePath, out int skipped)
        {
            skipped = 0;
            var list = new List<Rule>();
            foreach (var table in Tables(path)) Read(table, sourceName, sourcePath, list, ref skipped);
            RuleLogic.MarkConflicts(list);
            return list;
        }

        /// <summary>Tên bộ gợi ý: tiêu đề của bản xem, không có thì tên file.</summary>
        public static string NameOf(string path) => Path.GetFileNameWithoutExtension(path);

        private static List<List<string[]>> Tables(string path)
        {
            var res = new List<List<string[]>>();
            switch (DocFormats.KindOf(path))
            {
                case "xlsx":
                    DocFormats.RefuseOle(path);
                    foreach (var g in FolderReader.ReadXlsxRows(path, ImportRules.MaxRows).GroupBy(r => r.Item1))
                        res.Add(g.Select(r => r.Item3.Split(new[] { " | " }, StringSplitOptions.None)).ToList());
                    break;
                case "docx":
                    DocFormats.RefuseOle(path);
                    var d = DocxToMarkdown.Convert(path);
                    if (string.IsNullOrEmpty(d.Markdown) && d.Error != null) throw new FolderException(d.Error);
                    res.AddRange(MarkdownTables(d.Markdown));
                    break;
                case "text":
                    string t = FolderReader.ReadText(path);
                    if (path.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) res.AddRange(MarkdownTables(t));
                    else res.Add(ImportRules.ReadDelimited(t).Select(r => r.ToArray()).ToList());
                    break;
            }
            return res;
        }

        private static List<List<string[]>> MarkdownTables(string md)
        {
            var res = new List<List<string[]>>();
            List<string[]> cur = null;
            foreach (var raw in (md ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                string l = raw.Trim();
                if (!l.StartsWith("|", StringComparison.Ordinal)) { cur = null; continue; }
                if (cur == null) res.Add(cur = new List<string[]>());
                var cells = l.Trim('|').Split('|').Select(c => c.Replace("**", "").Replace("`", "").Trim()).ToArray();
                if (cells.All(c => c.Trim('-', ':', ' ').Length == 0) && cells.Any(c => c.Contains("-"))) continue;   // dòng "| --- |"
                cur.Add(cells);
            }
            return res;
        }

        /// <summary>Dòng tiêu đề (trong 20 dòng đầu): phải có Đối tượng, Thông số và Điều kiện hoặc Giá trị.</summary>
        private static Dictionary<string, int> Header(List<string[]> rows, out int at)
        {
            for (at = 0; at < Math.Min(20, rows.Count); at++)
            {
                var map = new Dictionary<string, int>();
                for (int c = 0; c < rows[at].Length; c++)
                {
                    string h = TextMatch.Fold(rows[at][c]).Trim();
                    int paren = h.IndexOf('(');
                    if (paren > 0) h = h.Substring(0, paren).Trim();
                    foreach (var n in Names) if (!map.ContainsKey(n.Key) && (n.Value.Contains(h) || rows[at][c].Trim() == n.Value[0])) { map[n.Key] = c; break; }
                }
                if (map.ContainsKey("object") && map.ContainsKey("param") && (map.ContainsKey("op") || map.ContainsKey("value"))) return map;
            }
            return null;
        }

        private static void Read(List<string[]> rows, string sourceName, string sourcePath, List<Rule> list, ref int skipped)
        {
            var map = Header(rows, out int head);
            if (map == null) return;
            foreach (var row in rows.Skip(head + 1))
            {
                string C(string k, int max = 160) { string v = map.TryGetValue(k, out var i) && i < row.Length ? RuleLogic.Clean(row[i]).Trim() : ""; return v.Length > max ? v.Substring(0, max) : v; }
                if (row.All(x => string.IsNullOrWhiteSpace(x))) continue;
                var r = new Rule { Id = RuleLogic.NewId(), Object = C("object", 60), Param = C("param", 40), Scope = C("scope", 80), Source = C("source"), SourceText = C("text", 400), Enabled = C("no").IndexOf("tắt", StringComparison.OrdinalIgnoreCase) < 0 };
                if (r.Object.Length == 0 || list.Count >= RuleLogic.MaxRules) { skipped++; continue; }
                if (r.Source.Length == 0) r.Source = sourceName;
                r.SourcePath = sourcePath;
                r.Layers.AddRange(C("layer", 400).Split(',', ';').Select(x => x.Trim()).Where(x => x.Length > 0).Take(20));
                string cond = C("op"), unit = C("unit", 20);
                bool ok = Condition(r, cond, C("value", 40), C("value2", 40), unit);
                if (!ok || r.Param.Length == 0 || TextMatch.Fold(C("kind")).Trim() == "ghi chu")
                {
                    // không hiểu số / đơn vị: giữ nguyên chữ làm ghi chú, không đoán
                    r.Kind = "note";
                    if (!ok) { r.Value = r.Value2 = null; string raw = string.Join(" ", new[] { cond, C("value", 40), C("value2", 40), unit }.Where(x => x.Length > 0)); if (raw.Length > 0 && r.SourceText.IndexOf(raw, StringComparison.OrdinalIgnoreCase) < 0) r.SourceText = (raw + (r.SourceText.Length > 0 ? " — " + r.SourceText : "")).Trim(); }
                }
                list.Add(r);
            }
        }

        /// <summary>Điều kiện viết gộp ("≥ 1,4 m", "từ 1 đến 2 m") hoặc tách cột. false = không đọc được chắc chắn.</summary>
        private static bool Condition(Rule r, string cond, string value, string value2, string unit)
        {
            string op;
            if (value.Length == 0)
            {
                // bỏ dấu tiếng Việt nhưng giữ dấu phẩy / chấm của số: Fold đổi "0,9" thành "0 9", đọc ra 9 (FB-35)
                var b = Between.Match(TextMatch.Plain(cond).ToLowerInvariant().Trim());
                if (b.Success)
                {
                    if (!Number(b.Groups[1].Value, out var lo) || !Number(b.Groups[3].Value, out var hi)) return false;
                    r.Op = "between"; r.Value = lo; r.Value2 = hi;
                    string u = b.Groups[4].Value.Trim().TrimEnd('.', ';', ',');
                    if (b.Groups[2].Success)
                    {
                        // "từ 0,9 m đến 1,2 m": hai đơn vị phải như nhau, khác thì không đoán
                        string first = RuleLogic.NormUnit(b.Groups[2].Value);
                        if (first == null || first != RuleLogic.NormUnit(u.Length > 0 ? u : unit.Length > 0 ? unit : b.Groups[2].Value)) return false;
                        if (u.Length == 0) u = b.Groups[2].Value;
                    }
                    return hi > lo && Unit(r, u, unit);
                }
                // dấu so sánh có thể bị Fold bỏ: lấy từ chữ gốc
                var m = One.Match(cond.Trim());
                if (!m.Success || !Number(m.Groups[2].Value, out var v)) return false;
                op = Op(m.Groups[1].Value);
                if (op == null || op == "between") return false;
                r.Op = op; r.Value = v;
                return v > 0 && Unit(r, m.Groups[3].Value, unit);
            }
            if (!Number(value, out var one)) return false;
            r.Value = one;
            if (value2.Length > 0)
            {
                if (!Number(value2, out var two) || two <= one) return false;
                r.Op = "between"; r.Value2 = two;
                return Unit(r, unit, "");
            }
            op = Op(cond);
            if (op == null || op == "between") return false;
            r.Op = op;
            return one > 0 && Unit(r, unit, "");
        }

        private static string Op(string s)
        {
            string direct = RuleLogic.NormOp(s);
            if (direct != null) return direct;
            switch (TextMatch.Fold(s ?? "").Trim())
            {
                case "toi thieu": case "khong nho hon": case "it nhat": case "lon hon hoac bang": case "tu": case "min": return ">=";
                case "toi da": case "khong lon hon": case "khong qua": case "khong vuot qua": case "nho hon hoac bang": case "max": return "<=";
                case "bang": case "dung bang": return "=";
                default: return null;
            }
        }

        private static bool Unit(Rule r, string a, string b)
        {
            string u = string.IsNullOrWhiteSpace(a) ? b : a;
            r.Unit = RuleLogic.NormUnit(u);
            if (r.Unit != null) return true;
            r.Unit = "m";
            return false;   // thiếu đơn vị hoặc đơn vị lạ (kN, %…): không tự coi là mét
        }

        // "1.200" kiểu Việt Nam là 1200, kiểu Anh là 1,2: không đoán, để người dùng sửa
        private static readonly Regex Ambiguous = new Regex(@"^[1-9]\d{0,2}\.\d{3}$", RegexOptions.Compiled);

        private static bool Number(string s, out double v) =>
            !Ambiguous.IsMatch(((s ?? "").Trim())) & double.TryParse((s ?? "").Replace(" ", "").Replace("\u00A0", "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !double.IsInfinity(v);

        /// <summary>File Excel mẫu: đúng các cột, ba dòng ví dụ.</summary>
        public static byte[] TemplateXlsx()
        {
            var rows = new List<string[]>
            {
                Template,
                new[] { "Hành lang", "chiều rộng", "≥", "1,4", "", "m", "A-WALL", "tầng hầm", "QCVN 06 · Điều 3.3", "(ví dụ, xóa dòng này)" },
                new[] { "Lan can", "chiều cao", "≥", "1100", "", "mm", "A-RAIL", "", "", "(ví dụ, xóa dòng này)" },
                new[] { "Bậc thang", "chiều cao", "từ", "150", "180", "mm", "A-STAIR", "", "", "(ví dụ, xóa dòng này)" },
            };
            string X(string s) => SecurityElement.Escape(s) ?? "";
            var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><cols><col min=\"1\" max=\"10\" width=\"18\" customWidth=\"1\"/></cols><sheetData>");
            for (int i = 0; i < rows.Count; i++)
                sb.Append($"<row r=\"{i + 1}\">").Append(string.Concat(rows[i].Select((v, c) => v.Length == 0 ? "" : $"<c r=\"{(char)('A' + c)}{i + 1}\" t=\"inlineStr\"><is><t>{X(v)}</t></is></c>"))).Append("</row>");
            sb.Append("</sheetData></worksheet>");
            using (var ms = new MemoryStream())
            {
                using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
                {
                    void Add(string name, string text) { using (var w = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false))) w.Write(text); }
                    const string head = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>", rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships", pkg = "http://schemas.openxmlformats.org/package/2006/";
                    Add("[Content_Types].xml", head + $"<Types xmlns=\"{pkg}content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
                    Add("_rels/.rels", head + $"<Relationships xmlns=\"{pkg}relationships\"><Relationship Id=\"rId1\" Type=\"{rel}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
                    Add("xl/workbook.xml", head + $"<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"{rel}\"><sheets><sheet name=\"Quy tắc\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
                    Add("xl/_rels/workbook.xml.rels", head + $"<Relationships xmlns=\"{pkg}relationships\"><Relationship Id=\"rId1\" Type=\"{rel}/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
                    Add("xl/worksheets/sheet1.xml", sb.ToString());
                }
                return ms.ToArray();
            }
        }

        /// <summary>Thư mục "Quy tắc ClaudeCAD" có gì mà plugin không dùng: bản xem mất file dữ liệu (khôi phục được) và file người dùng tự đặt.</summary>
        public static void Leftovers(string folder, out List<string> views, out List<string> others)
        {
            views = new List<string>(); others = new List<string>();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            foreach (var f in Directory.GetFiles(folder).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                string name = Path.GetFileName(f), stem = Path.GetFileNameWithoutExtension(f);
                if (name.StartsWith("~$", StringComparison.Ordinal) || name.EndsWith(ProjectRules.DataExtension, StringComparison.OrdinalIgnoreCase)) continue;
                if (File.Exists(ProjectRules.DataFile(folder, stem))) continue;   // bản xem của một bộ đang có
                string ext = Path.GetExtension(f).ToLowerInvariant();
                bool view = false;
                if (ext == ".md" || ext == ".docx")
                    try { view = (ext == ".md" ? FolderReader.ReadText(f) : DocxToMarkdown.Convert(f).Markdown ?? "").Contains(RuleExport.ViewNote); } catch (Exception) { }
                if (view) { if (!views.Any(v => Path.GetFileNameWithoutExtension(v) == stem)) views.Add(f); }
                else if (ext != ".pdf" || !File.Exists(Path.Combine(folder, stem + ".md")) && !File.Exists(Path.Combine(folder, stem + ".docx"))) others.Add(f);
            }
        }
    }
}
