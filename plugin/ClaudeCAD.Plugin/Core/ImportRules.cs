using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>One point read from a coordinate file.</summary>
    public sealed class ImportedPoint
    {
        public string Name;
        public double X, Y, Z;
    }

    /// <summary>
    /// Round 3 helpers (docs/ke-hoach-nang-cap-tool-2d.md): reading coordinate tables (.csv / .txt / .xlsx),
    /// placing points along a curve (divide / measure) and ordering numbered labels. AutoCAD-independent.
    /// </summary>
    public static class ImportRules
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public const int MaxRows = 20000;

        // ------------------------------------------------------------------ tables

        /// <summary>Rows of cells of a .csv / .txt (separator , ; or tab, detected) or the first sheet of a .xlsx.</summary>
        public static List<List<string>> ReadTable(string path)
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".xlsx") return ReadXlsx(path);
            if (ext == ".csv" || ext == ".txt" || ext == ".tsv") return ReadDelimited(File.ReadAllText(path, Encoding.UTF8));
            throw ToolException.Invalid($"import_file points: chưa đọc được file '{ext}'; dùng .csv, .txt hoặc .xlsx (.xls thì lưu lại thành .xlsx).");
        }

        public static List<List<string>> ReadDelimited(string text)
        {
            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Where(l => l.Trim().Length > 0).Take(MaxRows + 1).ToList();
            if (lines.Count == 0) return new List<List<string>>();
            var first = lines[0];
            char sep = first.Contains('\t') ? '\t' : first.Contains(';') ? ';' : ',';
            return lines.Select(l => Split(l, sep)).ToList();
        }

        private static List<string> Split(string line, char sep)
        {
            var r = new List<string>();
            var cur = new StringBuilder();
            bool q = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '"') { if (q && i + 1 < line.Length && line[i + 1] == '"') { cur.Append('"'); i++; } else q = !q; }
                else if (c == sep && !q) { r.Add(cur.ToString().Trim()); cur.Clear(); }
                else cur.Append(c);
            }
            r.Add(cur.ToString().Trim());
            return r;
        }

        /// <summary>First worksheet of an .xlsx (Office Open XML), shared strings resolved; no formulas evaluated.</summary>
        public static List<List<string>> ReadXlsx(string path)
        {
            using (var zip = ZipFile.OpenRead(path))
            {
                XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                var shared = new List<string>();
                var ss = zip.GetEntry("xl/sharedStrings.xml");
                if (ss != null)
                    using (var s = ss.Open())
                        shared = XDocument.Load(s).Root.Elements(ns + "si").Select(si => string.Concat(si.Descendants(ns + "t").Select(t => t.Value))).ToList();
                var sheet = zip.GetEntry("xl/worksheets/sheet1.xml") ?? zip.Entries.FirstOrDefault(e => e.FullName.StartsWith("xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase));
                if (sheet == null) throw ToolException.Invalid("import_file points: file .xlsx không có sheet nào.");
                var rows = new List<List<string>>();
                using (var s = sheet.Open())
                {
                    foreach (var row in XDocument.Load(s).Root.Descendants(ns + "row").Take(MaxRows + 1))
                    {
                        var cells = new List<string>();
                        foreach (var c in row.Elements(ns + "c"))
                        {
                            int col = ColumnIndex((string)c.Attribute("r"));
                            while (cells.Count < col) cells.Add("");
                            string v = (string)c.Element(ns + "v") ?? string.Concat(c.Descendants(ns + "t").Select(t => t.Value));
                            if ((string)c.Attribute("t") == "s" && int.TryParse(v, out var si) && si >= 0 && si < shared.Count) v = shared[si];
                            cells.Add((v ?? "").Trim());
                        }
                        if (cells.Any(x => x.Length > 0)) rows.Add(cells);
                    }
                }
                return rows;
            }
        }

        /// <summary>"C12" → 2 (0-based column); a cell without reference continues the row.</summary>
        private static int ColumnIndex(string r)
        {
            if (string.IsNullOrEmpty(r)) return 0;
            int n = 0;
            foreach (char ch in r)
            {
                if (!char.IsLetter(ch)) break;
                n = n * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
            }
            return Math.Max(0, n - 1);
        }

        public static bool TryNumber(string s, out double v)
        {
            v = 0;
            if (string.IsNullOrWhiteSpace(s)) return false;
            var t = s.Trim().Replace(" ", "");
            // "123,45" (decimal comma) vs "1,234.5" (thousands comma)
            if (t.Contains(',') && !t.Contains('.')) t = t.Replace(',', '.');
            else t = t.Replace(",", "");
            return double.TryParse(t, NumberStyles.Float, Inv, out v);
        }

        /// <summary>
        /// Points of a table. Columns: names in the header row (x / y / z / name, also "X (m)", "Đông", "Bắc", "tên"...)
        /// or 0-based indexes given by the caller. swap: VN-2000 order (X = North, Y = East) → x_cad = Y, y_cad = X.
        /// Then (value − origin) × scale.
        /// </summary>
        public static List<ImportedPoint> Points(List<List<string>> rows, int? xCol, int? yCol, int? zCol, int? nameCol, bool swap, double scale, double[] origin)
        {
            if (rows.Count == 0) throw ToolException.Invalid("import_file points: file trống.");
            int start = 0;
            var head = rows[0].Select(h => (h ?? "").Trim().ToLowerInvariant()).ToList();
            bool hasHeader = !head.Take(3).Any(h => TryNumber(h, out _));
            if (hasHeader)
            {
                start = 1;
                int Find(params string[] keys) => head.FindIndex(h => keys.Any(k => h == k || h.StartsWith(k + " ") || h.StartsWith(k + "(")));
                xCol = xCol ?? NullIfMinus(Find("x", "đông", "dong", "east", "e"));
                yCol = yCol ?? NullIfMinus(Find("y", "bắc", "bac", "north", "n"));
                zCol = zCol ?? NullIfMinus(Find("z", "cao độ", "cao do", "h", "elevation"));
                nameCol = nameCol ?? NullIfMinus(Find("name", "tên", "ten", "số hiệu", "so hieu", "điểm", "diem", "id", "stt"));
            }
            if (xCol == null || yCol == null)
            {
                // no header: first two numeric columns are x, y (a leading text column is the name)
                var sample = rows[start];
                var numeric = Enumerable.Range(0, sample.Count).Where(i => TryNumber(sample[i], out _)).ToList();
                if (numeric.Count < 2) throw ToolException.Invalid("import_file points: không thấy cột X / Y; chỉ rõ x_column và y_column (đếm từ 0).");
                xCol = xCol ?? numeric[0];
                yCol = yCol ?? numeric[1];
                if (zCol == null && numeric.Count > 2) zCol = numeric[2];
                if (nameCol == null && sample.Count > 0 && !TryNumber(sample[0], out _)) nameCol = 0;
            }
            var r = new List<ImportedPoint>();
            for (int i = start; i < rows.Count && r.Count < MaxRows; i++)
            {
                var row = rows[i];
                string Cell(int? c) => c.HasValue && c.Value < row.Count ? row[c.Value] : "";
                if (!TryNumber(Cell(xCol), out var x) || !TryNumber(Cell(yCol), out var y)) continue; // blank / note rows
                TryNumber(Cell(zCol), out var z);
                if (swap) { var t = x; x = y; y = t; }
                r.Add(new ImportedPoint
                {
                    Name = nameCol.HasValue ? Cell(nameCol) : null,
                    X = (x - (origin?[0] ?? 0)) * scale,
                    Y = (y - (origin?[1] ?? 0)) * scale,
                    Z = z * scale,
                });
            }
            if (r.Count == 0) throw ToolException.Invalid("import_file points: không dòng nào có số ở cột X và Y.");
            return r;
        }

        private static int? NullIfMinus(int i) => i < 0 ? (int?)null : i;

        // ------------------------------------------------------------------ divide / measure

        /// <summary>Distances from the start where divide (count parts) or measure (every length) puts its marks.</summary>
        public static List<double> Stations(double total, string kind, double value, bool closed)
        {
            if (!(total > 0)) throw ToolException.Invalid("divide_curve: đường này dài bằng 0.");
            var r = new List<double>();
            if (kind == "divide")
            {
                int n = (int)Math.Round(value);
                if (n < 2 || n > 32767) throw ToolException.Invalid("divide_curve divide: 'value' là số phần chia, từ 2 đến 32767.");
                for (int i = 1; i < n; i++) r.Add(total * i / n);
                if (closed) r.Insert(0, 0); // a closed curve also gets a mark at its start
            }
            else if (kind == "measure")
            {
                if (!(value > 0)) throw ToolException.Invalid("divide_curve measure: 'value' là khoảng cách giữa các dấu, > 0.");
                if (total / value > 32767) throw ToolException.Invalid("divide_curve measure: quá nhiều dấu; dùng khoảng cách dài hơn.");
                for (double d = value; d < total - 1e-9; d += value) r.Add(d);
            }
            else throw ToolException.Invalid("divide_curve: 'kind' phải là divide hoặc measure.");
            return r;
        }

        // ------------------------------------------------------------------ numbering

        /// <summary>
        /// Order of points to number: as given, "left_to_right" (then bottom to top), "top_to_bottom" (then left to right).
        /// Points in the same row / column within tol share it.
        /// </summary>
        public static List<int> Order(IList<double[]> pts, string order, double tol)
        {
            var idx = Enumerable.Range(0, pts.Count).ToList();
            switch ((order ?? "as_given").ToLowerInvariant())
            {
                case "as_given": return idx;
                case "left_to_right": return idx.OrderBy(i => Math.Round(pts[i][0] / tol)).ThenBy(i => pts[i][1]).ToList();
                case "top_to_bottom": return idx.OrderByDescending(i => Math.Round(pts[i][1] / tol)).ThenBy(i => pts[i][0]).ToList();
                default: throw ToolException.Invalid("numbering: 'order' phải là as_given, left_to_right hoặc top_to_bottom.");
            }
        }

        /// <summary>Labels prefix + start, start + step... (zero-padded to `digits`).</summary>
        public static List<string> Numbers(int count, string prefix, int start, int step, int digits, string suffix = "")
        {
            var r = new List<string>();
            for (int i = 0; i < count; i++) r.Add((prefix ?? "") + (start + i * step).ToString(new string('0', Math.Max(1, digits)), Inv) + (suffix ?? ""));
            return r;
        }

        /// <summary>Centroid of a closed polygon (area-weighted); the vertex mean for degenerate ones.</summary>
        public static double[] Centroid(IList<double[]> poly)
        {
            double a = 0, cx = 0, cy = 0;
            for (int i = 0; i < poly.Count; i++)
            {
                var p = poly[i];
                var q = poly[(i + 1) % poly.Count];
                double cr = p[0] * q[1] - q[0] * p[1];
                a += cr; cx += (p[0] + q[0]) * cr; cy += (p[1] + q[1]) * cr;
            }
            if (Math.Abs(a) < 1e-12) return new[] { poly.Average(p => p[0]), poly.Average(p => p[1]) };
            return new[] { cx / (3 * a), cy / (3 * a) };
        }
    }
}
