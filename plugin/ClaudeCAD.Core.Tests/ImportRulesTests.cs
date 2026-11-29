using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    public class ImportRulesTests
    {
        [Fact]
        public void CsvWithHeaderAndDecimalCommas()
        {
            var rows = ImportRules.ReadDelimited("Tên;X;Y;Z\r\nM1;1234567,5;567890,25;12,5\r\n\r\nM2;1234570;567895;13\r\n");
            var pts = ImportRules.Points(rows, null, null, null, null, false, 1, null);
            Assert.Equal(2, pts.Count);
            Assert.Equal("M1", pts[0].Name);
            Assert.Equal(1234567.5, pts[0].X, 6);
            Assert.Equal(567890.25, pts[0].Y, 6);
            Assert.Equal(12.5, pts[0].Z, 6);
        }

        [Fact]
        public void Vn2000SwapScaleAndOrigin()
        {
            var rows = ImportRules.ReadDelimited("x,y\n1000.5,2000.25\n");
            // X = North, Y = East → x_cad = (Y − y0) × 1000, y_cad = (X − x0) × 1000
            var p = Assert.Single(ImportRules.Points(rows, null, null, null, null, true, 1000, new[] { 2000.0, 1000 }));
            Assert.Equal(250, p.X, 6);
            Assert.Equal(500, p.Y, 6);
        }

        [Fact]
        public void NoHeaderUsesTheFirstNumericColumnsAndAQuotedName()
        {
            var rows = ImportRules.ReadDelimited("\"Mốc, 1\",10,20\n\"Mốc 2\",30,40\n");
            var pts = ImportRules.Points(rows, null, null, null, null, false, 1, null);
            Assert.Equal("Mốc, 1", pts[0].Name);
            Assert.Equal(30, pts[1].X);
            Assert.Throws<ToolException>(() => ImportRules.Points(ImportRules.ReadDelimited("a,b\nx,y\n"), null, null, null, null, false, 1, null));
        }

        [Fact]
        public void ThousandsCommaWithADecimalPoint()
        {
            Assert.True(ImportRules.TryNumber("1,234.5", out var v));
            Assert.Equal(1234.5, v);
            Assert.True(ImportRules.TryNumber("12,5", out v));
            Assert.Equal(12.5, v);
            Assert.False(ImportRules.TryNumber("abc", out _));
        }

        [Fact]
        public void XlsxFirstSheetWithSharedStrings()
        {
            var path = Path.Combine(Path.GetTempPath(), "cc-test-" + Guid.NewGuid().ToString("N") + ".xlsx");
            try
            {
                using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
                {
                    void Put(string name, string xml)
                    {
                        using (var w = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false))) w.Write(xml);
                    }
                    const string ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                    Put("xl/sharedStrings.xml", $"<sst xmlns=\"{ns}\"><si><t>Tên</t></si><si><t>X</t></si><si><t>Y</t></si><si><t>M1</t></si></sst>");
                    Put("xl/worksheets/sheet1.xml", $"<worksheet xmlns=\"{ns}\"><sheetData>" +
                        "<row r=\"1\"><c r=\"A1\" t=\"s\"><v>0</v></c><c r=\"B1\" t=\"s\"><v>1</v></c><c r=\"C1\" t=\"s\"><v>2</v></c></row>" +
                        "<row r=\"2\"><c r=\"A2\" t=\"s\"><v>3</v></c><c r=\"B2\"><v>100.5</v></c><c r=\"C2\"><v>200</v></c></row>" +
                        "<row r=\"3\"><c r=\"B3\"><v>300</v></c><c r=\"C3\"><v>400</v></c></row>" +
                        "</sheetData></worksheet>");
                }
                var rows = ImportRules.ReadTable(path);
                Assert.Equal(new[] { "Tên", "X", "Y" }, rows[0]);
                Assert.Equal("", rows[2][0]); // the missing A3 cell keeps the columns in place
                var pts = ImportRules.Points(rows, null, null, null, null, false, 1, null);
                Assert.Equal(2, pts.Count);
                Assert.Equal("M1", pts[0].Name);
                Assert.Equal(100.5, pts[0].X);
                Assert.Equal(400, pts[1].Y);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void UnsupportedTableTypeIsRefused()
        {
            Assert.Throws<ToolException>(() => ImportRules.ReadTable("C:\\x\\toa-do.xls"));
        }

        [Fact]
        public void DivideAndMeasureStations()
        {
            Assert.Equal(new[] { 1000.0, 2000, 3000 }, ImportRules.Stations(4000, "divide", 4, false));
            Assert.Equal(new[] { 0.0, 1000, 2000, 3000 }, ImportRules.Stations(4000, "divide", 4, true));
            Assert.Equal(new[] { 1500.0, 3000 }, ImportRules.Stations(4000, "measure", 1500, false));
            Assert.Equal(new[] { 1000.0, 2000, 3000 }, ImportRules.Stations(4000, "measure", 1000, false)); // no mark at the very end
            Assert.Throws<ToolException>(() => ImportRules.Stations(4000, "divide", 1, false));
            Assert.Throws<ToolException>(() => ImportRules.Stations(4000, "spread", 3, false));
        }

        [Fact]
        public void NumberingOrderAndLabels()
        {
            var pts = new List<double[]> { new[] { 4000.0, 0 }, new[] { 0.0, 0 }, new[] { 0.0, 5000 }, new[] { 4000.0, 5000 } };
            Assert.Equal(new[] { 0, 1, 2, 3 }, ImportRules.Order(pts, "as_given", 100));
            Assert.Equal(new[] { 1, 2, 0, 3 }, ImportRules.Order(pts, "left_to_right", 100));
            Assert.Equal(new[] { 2, 3, 1, 0 }, ImportRules.Order(pts, "top_to_bottom", 100));
            Assert.Equal(new[] { "P.01", "P.03", "P.05" }, ImportRules.Numbers(3, "P.", 1, 2, 2));
            Assert.Equal(new[] { "C1", "C2" }, ImportRules.Numbers(2, "C", 1, 1, 1));
        }

        [Fact]
        public void CentroidOfARoom()
        {
            var c = ImportRules.Centroid(new List<double[]> { new[] { 0.0, 0 }, new[] { 4000.0, 0 }, new[] { 4000.0, 6000 }, new[] { 0.0, 6000 } });
            Assert.Equal(2000, c[0], 6);
            Assert.Equal(3000, c[1], 6);
        }
    }
}
