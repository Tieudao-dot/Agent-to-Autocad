using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Thư mục file quy tắc trong thư mục dự án (FB-3 / FB-4, docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md mục 11, 12): mỗi bộ quy
    /// tắc có &lt;tên&gt;.quytac.json (dữ liệu, <see cref="ProjectRules"/>) và bản xem &lt;tên&gt;.md, .docx, .pdf (sửa trong bảng duyệt
    /// rồi Lưu; sửa tay bản xem không đổi quy tắc). Plugin chỉ ghi / xóa đúng các file của bộ quy tắc (tên trong
    /// <see cref="RuleSet.ExportName"/>); đây là chỗ DUY NHẤT plugin ghi vào thư mục của người dùng.
    /// </summary>
    public static class RuleExport
    {
        /// <summary>Tên thư mục con; <see cref="FolderReader"/> bỏ qua nó (không liệt kê, không tìm, AI không đọc).</summary>
        public const string FolderName = "Quy tắc ClaudeCAD";
        public static readonly string[] Extensions = { ".md", ".docx", ".pdf" };
        public const int MaxBaseName = 80;
        public const string ViewNote = "Bản xem do ClaudeCAD tạo. Sửa trong bảng duyệt bộ quy tắc rồi Lưu; sửa tay file này không đổi quy tắc.";

        public static string FolderOf(WorkProject p) =>
            p == null || p.Folders.Count == 0 ? null : Path.Combine(p.Folders[0], FolderName);

        public static bool IsFolderName(string name) =>
            string.Equals((name ?? "").Trim(), FolderName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(TextMatch.Fold(name ?? "").Trim(), TextMatch.Fold(FolderName), StringComparison.OrdinalIgnoreCase);

        // ------------------------------------------------------------------ tên

        /// <summary>Tên bộ quy tắc → tên file an toàn trên Windows (bỏ ký tự cấm, tên thiết bị, dấu chấm / khoảng trắng cuối).</summary>
        public static string BaseName(string setName)
        {
            var sb = new StringBuilder();
            foreach (char c in (setName ?? "").Trim())
                sb.Append(c < 32 || "<>:\"/\\|?*".IndexOf(c) >= 0 ? ' ' : c);
            string s = string.Join(" ", sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            if (s.Length > MaxBaseName) s = s.Substring(0, MaxBaseName);
            s = s.TrimEnd('.', ' ');
            if (s.Length == 0) s = "Bo quy tac";
            string up = s.ToUpperInvariant();
            string stem = up.Contains('.') ? up.Substring(0, up.IndexOf('.')) : up;
            if (new[] { "CON", "PRN", "AUX", "NUL" }.Contains(stem) || (stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) && char.IsDigit(stem[3])))
                s = "_" + s;
            return s;
        }

        /// <summary>Tên file đọc từ dữ liệu: chỉ nhận đúng tên BaseName tạo ra (không có đường dẫn, không "..").</summary>
        public static bool IsSafeBaseName(string name) =>
            !string.IsNullOrWhiteSpace(name) && name == BaseName(name) && name != "." && name != "..";

        private static string Key(string s) => TextMatch.Fold(s ?? "").Trim();

        /// <summary>
        /// Bộ khác của dự án trùng tên (không phân biệt hoa / dấu) hoặc trùng tên file sau khi bỏ ký tự cấm; null = không trùng.
        /// </summary>
        public static RuleSet DuplicateOf(IEnumerable<RuleSet> sets, string id, string name)
        {
            string k = Key(name), f = Key(BaseName(name));
            return (sets ?? Enumerable.Empty<RuleSet>()).FirstOrDefault(s => s.Id != id && (Key(s.Name) == k || Key(BaseName(s.Name)) == f));
        }

        public static string DuplicateMessage(RuleSet other) =>
            $"Trùng tên với bộ quy tắc \"{other.Name}\" của dự án — sửa tên rồi bấm Lưu.";

        // ------------------------------------------------------------------ nội dung

        public static string Condition(Rule r)
        {
            string V(double? v) => v.HasValue ? v.Value.ToString("0.###", CultureInfo.GetCultureInfo("vi-VN")) : "?";
            switch (r.Op)
            {
                case "between": return $"từ {V(r.Value)} đến {V(r.Value2)} {r.Unit}";
                case "<=": return $"≤ {V(r.Value)} {r.Unit}";
                case "=": return $"= {V(r.Value)} {r.Unit}";
                default: return $"≥ {V(r.Value)} {r.Unit}";
            }
        }

        private static readonly string[] Head = { "#", "Đối tượng", "Thông số", "Điều kiện", "Layer", "Loại", "Nguồn", "Chữ nguồn" };

        private static List<string[]> Rows(RuleSet set) => set.Rules.Select((r, i) => new[]
        {
            (i + 1).ToString(CultureInfo.InvariantCulture) + (r.Enabled ? "" : " (tắt)"),
            r.Object ?? "", r.Param ?? "", Condition(r), string.Join(", ", r.Layers),
            r.Kind == "note" ? "ghi chú" : "đo được", r.Source ?? "", r.SourceText ?? "",
        }).ToList();

        private static string Meta(RuleSet set, string project, DateTime when) =>
            $"Dự án: {project} · {set.Rules.Count} quy tắc · cập nhật {when.ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture)}";

        public static string ToMarkdown(RuleSet set, string project, DateTime when)
        {
            string Cell(string s) => (s ?? "").Replace("\r", " ").Replace("\n", " ").Replace("|", "/").Trim();
            var sb = new StringBuilder();
            sb.Append("# ").AppendLine(set.Name).AppendLine();
            sb.AppendLine(Meta(set, project, when)).AppendLine();
            sb.Append("| ").Append(string.Join(" | ", Head)).AppendLine(" |");
            sb.Append("|").Append(string.Concat(Head.Select(_ => " --- |"))).AppendLine();
            foreach (var row in Rows(set)) sb.Append("| ").Append(string.Join(" | ", row.Select(Cell))).AppendLine(" |");
            sb.AppendLine().Append("> ").AppendLine(ViewNote);
            return sb.ToString();
        }

        /// <summary>.docx tối giản (WordprocessingML), tự viết bằng zip: tiêu đề, dòng thông tin, bảng có khung, dòng ghi chú.</summary>
        public static byte[] ToDocx(RuleSet set, string project, DateTime when)
        {
            string X(string s) => SecurityElement.Escape((s ?? "").Replace("\r", " ").Replace("\n", " ")) ?? "";
            string Run(string t, bool bold = false, int halfPt = 20) =>
                $"<w:r><w:rPr><w:rFonts w:ascii=\"Arial\" w:hAnsi=\"Arial\" w:cs=\"Arial\"/>{(bold ? "<w:b/>" : "")}<w:sz w:val=\"{halfPt}\"/></w:rPr><w:t xml:space=\"preserve\">{X(t)}</w:t></w:r>";
            string Para(string t, bool bold = false, int halfPt = 20) => $"<w:p>{Run(t, bold, halfPt)}</w:p>";
            string CellXml(string t, bool bold) => $"<w:tc><w:p>{Run(t, bold, 18)}</w:p></w:tc>";
            var body = new StringBuilder();
            body.Append(Para(set.Name, true, 32));
            body.Append(Para(Meta(set, project, when)));
            body.Append("<w:tbl><w:tblPr><w:tblW w:w=\"5000\" w:type=\"pct\"/><w:tblBorders>");
            foreach (var side in new[] { "top", "left", "bottom", "right", "insideH", "insideV" })
                body.Append($"<w:{side} w:val=\"single\" w:sz=\"4\" w:space=\"0\" w:color=\"808080\"/>");
            body.Append("</w:tblBorders></w:tblPr>");
            body.Append("<w:tr>").Append(string.Concat(Head.Select(h => CellXml(h, true)))).Append("</w:tr>");
            foreach (var row in Rows(set)) body.Append("<w:tr>").Append(string.Concat(row.Select(c => CellXml(c, false)))).Append("</w:tr>");
            body.Append("</w:tbl>");
            body.Append(Para(ViewNote, false, 18));
            string doc = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>" + body +
                "<w:sectPr><w:pgSz w:w=\"16838\" w:h=\"11906\" w:orient=\"landscape\"/><w:pgMar w:top=\"720\" w:right=\"720\" w:bottom=\"720\" w:left=\"720\" w:header=\"0\" w:footer=\"0\" w:gutter=\"0\"/></w:sectPr>" +
                "</w:body></w:document>";
            using (var ms = new MemoryStream())
            {
                using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
                {
                    void Add(string name, string text)
                    {
                        var e = zip.CreateEntry(name, CompressionLevel.Optimal);
                        using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write(text);
                    }
                    Add("[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>");
                    Add("_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>");
                    Add("word/document.xml", doc);
                }
                return ms.ToArray();
            }
        }

        /// <summary>Phông TrueType có chữ tiếng Việt: Arial / Segoe UI / Tahoma của Windows; trên Linux (test) DejaVu Sans.</summary>
        public static byte[] FindFont()
        {
            var dirs = new List<string>();
            try { dirs.Add(Environment.GetFolderPath(Environment.SpecialFolder.Fonts)); } catch (Exception) { }
            dirs.Add(@"C:\Windows\Fonts");
            dirs.Add("/usr/share/fonts/truetype/dejavu");
            foreach (var d in dirs.Where(d => !string.IsNullOrEmpty(d)).Distinct())
                foreach (var f in new[] { "arial.ttf", "segoeui.ttf", "tahoma.ttf", "DejaVuSans.ttf" })
                {
                    try
                    {
                        string p = Path.Combine(d, f);
                        if (!File.Exists(p)) continue;
                        var bytes = File.ReadAllBytes(p);
                        using (var probe = new PdfDocumentBuilder())
                            if (probe.CanUseTrueTypeFont(bytes, out _)) return bytes;
                    }
                    catch (Exception) { }
                }
            return null;
        }

        /// <summary>
        /// PDF A4 ngang: tiêu đề, dòng thông tin, mỗi quy tắc một khối (dòng đầu: số · đối tượng · thông số · điều kiện; các dòng
        /// sau: layer, loại, nguồn, chữ nguồn), tự xuống dòng / sang trang. null khi không có phông dùng được.
        /// </summary>
        public static byte[] ToPdf(RuleSet set, string project, DateTime when, byte[] font)
        {
            if (font == null) return null;
            using (var b = new PdfDocumentBuilder())
            {
                var f = b.AddTrueTypeFont(font);
                const double margin = 40, size = 10, line = 14;
                PdfPageBuilder page = null;
                double y = 0, width = 0;
                void NewPage()
                {
                    page = b.AddPage(PageSize.A4, false);
                    width = page.PageSize.Width - 2 * margin;
                    y = page.PageSize.Height - margin;
                }
                void Text(string t, double pt, double indent = 0)
                {
                    foreach (var l in Wrap(page, (t ?? "").Replace("\r", " ").Replace("\n", " "), pt, width - indent, f))
                    {
                        if (y < margin + line) NewPage();
                        page.AddText(l, pt, new PdfPoint(margin + indent, y), f);
                        y -= pt * 1.4;
                    }
                }
                NewPage();
                Text(set.Name, 16);
                y -= 4;
                Text(Meta(set, project, when), size);
                y -= 6;
                foreach (var row in Rows(set))
                {
                    if (y < margin + 4 * line) NewPage();
                    Text($"{row[0]}. {row[1]} · {row[2]} {row[3]}", size + 1);
                    if (row[4].Length > 0) Text("Layer: " + row[4], size, 14);
                    Text("Loại: " + row[5] + (row[6].Length > 0 ? " · Nguồn: " + row[6] : ""), size, 14);
                    if (row[7].Length > 0) Text("Chữ nguồn: " + row[7], size - 1, 14);
                    y -= 4;
                }
                y -= 6;
                Text(ViewNote, size - 1);
                return b.Build();
            }
        }

        private static IEnumerable<string> Wrap(PdfPageBuilder page, string text, double pt, double max, PdfDocumentBuilder.AddedFont f)
        {
            double W(string s)
            {
                if (s.Length == 0) return 0;
                var letters = page.MeasureText(s, pt, new PdfPoint(0, 0), f);
                return letters.Count == 0 ? 0 : letters.Max(l => l.EndBaseLine.X) - letters.Min(l => l.StartBaseLine.X);
            }
            var words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var cur = new StringBuilder();
            foreach (var w0 in words)
            {
                string w = w0;
                string next = cur.Length == 0 ? w : cur + " " + w;
                if (W(next) <= max) { cur.Clear().Append(next); continue; }
                if (cur.Length > 0) { yield return cur.ToString(); cur.Clear(); }
                while (W(w) > max && w.Length > 1)   // một "từ" dài hơn cả dòng: cắt theo ký tự
                {
                    int n = w.Length - 1;
                    while (n > 1 && W(w.Substring(0, n)) > max) n--;
                    yield return w.Substring(0, n);
                    w = w.Substring(n);
                }
                cur.Append(w);
            }
            if (cur.Length > 0) yield return cur.ToString();
        }

        // ------------------------------------------------------------------ ghi / xóa

        public sealed class Result
        {
            public string Folder;
            public string BaseName;
            public readonly List<string> Written = new List<string>();
            public readonly List<string> Removed = new List<string>();
            /// <summary>Một dòng báo khi thiếu một dạng (vd. không có phông cho PDF); null = đủ 3 dạng.</summary>
            public string Note;
        }

        /// <summary>
        /// Ghi 3 file của bộ quy tắc vào <paramref name="folder"/> (tạo thư mục nếu chưa có). Tên cũ khác tên mới thì xóa ĐÚNG 3 file
        /// tên cũ (chỉ khi nằm trong thư mục này). Không đụng file nào khác. Lỗi IO ném ra cho bên gọi báo.
        /// </summary>
        /// <param name="baseName">tên file đã chọn (ProjectRules.SaveToFolder chọn tên không đè file của người khác); null = theo tên bộ.</param>
        public static Result Write(string folder, RuleSet set, string project, DateTime when, byte[] font, string baseName = null)
        {
            if (string.IsNullOrEmpty(folder)) throw new ArgumentException("no folder");
            if (!IsFolderName(Path.GetFileName(folder.TrimEnd('\\', '/')))) throw new ArgumentException("not the rules folder");
            if (baseName != null && !IsSafeBaseName(baseName)) throw new ArgumentException("bad base name");
            var res = new Result { Folder = folder, BaseName = baseName ?? BaseName(set.Name) };
            Directory.CreateDirectory(folder);
            string P(string baseName, string ext) => Path.Combine(folder, baseName + ext);
            SafeFile.WriteAllText(P(res.BaseName, ".md"), ToMarkdown(set, project, when));
            res.Written.Add(P(res.BaseName, ".md"));
            SafeFile.WriteAllBytes(P(res.BaseName, ".docx"), ToDocx(set, project, when));
            res.Written.Add(P(res.BaseName, ".docx"));
            byte[] pdf = null;
            try { pdf = ToPdf(set, project, when, font); }
            catch (Exception ex) { res.Note = "Không tạo được file PDF (" + ErrorText.Reason(ex) + "); có .md và .docx."; }
            if (pdf != null) { SafeFile.WriteAllBytes(P(res.BaseName, ".pdf"), pdf); res.Written.Add(P(res.BaseName, ".pdf")); }
            else if (res.Note == null) res.Note = "Máy không có phông chữ dùng được cho PDF (Arial / Segoe UI / Tahoma); có .md và .docx.";
            if (set.ExportName != null && !string.Equals(set.ExportName, res.BaseName, StringComparison.OrdinalIgnoreCase))
                res.Removed.AddRange(Delete(folder, set.ExportName));
            return res;
        }

        /// <summary>Xóa 3 file &lt;baseName&gt;.md / .docx / .pdf trong thư mục quy tắc (tên phải là tên an toàn); trả các file đã xóa.</summary>
        public static List<string> Delete(string folder, string baseName)
        {
            var gone = new List<string>();
            if (!IsSafeBaseName(baseName) || string.IsNullOrEmpty(folder) || !IsFolderName(Path.GetFileName(folder.TrimEnd('\\', '/')))) return gone;
            foreach (var ext in Extensions)
            {
                string p = Path.Combine(folder, baseName + ext);
                try { if (File.Exists(p)) { File.Delete(p); gone.Add(p); } }
                catch (Exception) { }
            }
            return gone;
        }

        public static string FileOf(string folder, string baseName, string ext)
        {
            if (string.IsNullOrEmpty(folder) || !IsSafeBaseName(baseName) || !Extensions.Contains(ext)) return null;
            string p = Path.Combine(folder, baseName + ext);
            return File.Exists(p) ? p : null;
        }
    }
}
