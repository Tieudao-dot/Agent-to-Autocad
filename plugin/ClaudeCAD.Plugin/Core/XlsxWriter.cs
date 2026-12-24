using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Ghi .xlsx đơn giản (mỗi bảng một sheet: tiêu đề, hàng đầu cột, dữ liệu), không cần Excel trên máy và không thêm thư viện.</summary>
    public static class XlsxWriter
    {
        public static byte[] Write(IList<TableData> tables)
        {
            var names = SheetNames(tables);
            using (var ms = new MemoryStream())
            {
                using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
                {
                    void Add(string path, string xml)
                    {
                        using (var s = new StreamWriter(zip.CreateEntry(path, CompressionLevel.Optimal).Open(), new UTF8Encoding(false)))
                            s.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n" + xml);
                    }
                    const string rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships", main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                    Add("[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                        "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
                        string.Concat(tables.Select((_, i) => $"<Override PartName=\"/xl/worksheets/sheet{i + 1}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>")) + "</Types>");
                    Add("_rels/.rels", $"<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"{rel}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
                    Add("xl/workbook.xml", $"<workbook xmlns=\"{main}\" xmlns:r=\"{rel}\"><sheets>" + string.Concat(names.Select((n, i) => $"<sheet name=\"{Esc(n)}\" sheetId=\"{i + 1}\" r:id=\"rId{i + 1}\"/>")) + "</sheets></workbook>");
                    Add("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                        string.Concat(tables.Select((_, i) => $"<Relationship Id=\"rId{i + 1}\" Type=\"{rel}/worksheet\" Target=\"worksheets/sheet{i + 1}.xml\"/>")) + $"<Relationship Id=\"rId{tables.Count + 1}\" Type=\"{rel}/styles\" Target=\"styles.xml\"/></Relationships>");
                    Add("xl/styles.xml", $"<styleSheet xmlns=\"{main}\"><fonts count=\"3\"><font><sz val=\"11\"/><name val=\"Arial\"/></font><font><b/><sz val=\"14\"/><name val=\"Arial\"/></font><font><b/><sz val=\"11\"/><name val=\"Arial\"/></font></fonts>" +
                        "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFD9E1F2\"/></patternFill></fill></fills>" +
                        "<borders count=\"2\"><border/><border><left style=\"thin\"/><right style=\"thin\"/><top style=\"thin\"/><bottom style=\"thin\"/></border></borders><cellStyleXfs count=\"1\"><xf/></cellStyleXfs>" +
                        "<cellXfs count=\"4\"><xf xfId=\"0\"/><xf fontId=\"1\" applyFont=\"1\" xfId=\"0\"/><xf fontId=\"2\" fillId=\"2\" borderId=\"1\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" xfId=\"0\"/>" +
                        "<xf borderId=\"1\" applyBorder=\"1\" applyAlignment=\"1\" xfId=\"0\"><alignment vertical=\"top\" wrapText=\"1\"/></xf></cellXfs></styleSheet>");
                    for (int i = 0; i < tables.Count; i++) Add($"xl/worksheets/sheet{i + 1}.xml", Sheet(tables[i], main));
                }
                return ms.ToArray();
            }
        }

        private static string Sheet(TableData t, string main)
        {
            var sb = new StringBuilder($"<worksheet xmlns=\"{main}\">");
            int head = t.Title.Length > 0 ? 3 : 1;
            sb.Append($"<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"{head}\" topLeftCell=\"A{head + 1}\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews><cols>");
            var w = t.ColumnWidths(1);
            for (int c = 0; c < t.Headers.Count; c++) sb.Append($"<col min=\"{c + 1}\" max=\"{c + 1}\" width=\"{(w[c] / 0.85 + 2).ToString("0.#", CultureInfo.InvariantCulture)}\" customWidth=\"1\"/>");
            sb.Append("</cols><sheetData>");
            if (t.Title.Length > 0) Row(sb, 1, new List<object> { t.Title }, 1);
            Row(sb, head, t.Headers.Cast<object>().ToList(), 2);
            for (int r = 0; r < t.Rows.Count; r++) Row(sb, head + 1 + r, t.Rows[r], 3);
            return sb.Append("</sheetData></worksheet>").ToString();
        }

        private static void Row(StringBuilder sb, int n, IList<object> cells, int style)
        {
            sb.Append($"<row r=\"{n}\">");
            for (int c = 0; c < cells.Count; c++)
            {
                string at = Column(c) + n;
                if (cells[c] is double d && !double.IsNaN(d) && !double.IsInfinity(d)) sb.Append($"<c r=\"{at}\" s=\"{style}\"><v>{d.ToString("R", CultureInfo.InvariantCulture)}</v></c>");
                // chữ luôn là chữ (inlineStr), không bao giờ thành công thức
                else sb.Append($"<c r=\"{at}\" s=\"{style}\" t=\"inlineStr\"><is><t xml:space=\"preserve\">{Esc(TableData.CellText(cells[c]))}</t></is></c>");
            }
            sb.Append("</row>");
        }

        internal static string Column(int c)
        {
            string s = "";
            for (c++; c > 0; c = (c - 1) / 26) s = (char)('A' + (c - 1) % 26) + s;
            return s;
        }

        private static List<string> SheetNames(IList<TableData> tables)
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return tables.Select((t, i) =>
            {
                string n = new string((t.Title.Length > 0 ? t.Title : "Bảng " + (i + 1)).Where(ch => "[]:*?/\\".IndexOf(ch) < 0 && ch >= ' ').ToArray()).Trim('\'', ' ');
                if (n.Length > 28) n = n.Substring(0, 28).Trim();
                if (n.Length == 0) n = "Bảng " + (i + 1);
                string u = n;
                for (int k = 2; !used.Add(u); k++) u = n + " " + k;
                return u;
            }).ToList();
        }

        private static string Esc(string s) => new string((s ?? "").Where(c => c >= ' ' || c == '\n' || c == '\t').ToArray()).Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
    }
}
