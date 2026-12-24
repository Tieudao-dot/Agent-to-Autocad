using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Danh sách tờ, khối lượng, đánh số, Excel (docs/ke-hoach-ve-shop.md, việc 4a và 5).</summary>
    [Collection("FolderGate")]
    public class ShopDataTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "shop-" + Guid.NewGuid().ToString("N"));
        public ShopDataTests() => Directory.CreateDirectory(_dir);
        public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

        private static ShopSheet S(string number, string file = "a.dwg", string layout = "L1", string handle = "1A", string name = "Mặt bằng") =>
            new ShopSheet { Number = number, Name = name, File = file, Layout = layout, Handle = handle, Block = "KT" };

        [Fact]
        public void Rescan_KeepsHistory_EvenWhenNumberChanges_AndReplacesPlannedSheet()
        {
            var d = new ShopProject();
            var a = S("KT-01"); a.Extra["revs"] = "x";
            d.Sheets.Add(a);
            d.Sheets.Add(new ShopSheet { Number = "KT-03", Name = "Mặt cắt" });
            d.ReplaceFile("A.dwg", new[] { S("KT-02"), S("kt-03", handle: "1B") });
            Assert.Equal(2, d.Sheets.Count);
            Assert.Equal("x", d.Sheets.Single(s => s.Number == "KT-02").Extra["revs"]);
            Assert.DoesNotContain(d.Sheets, s => s.Planned);
        }

        [Fact]
        public void Store_RoundTrips_KeepsUnknownKeys_FallsBackToTheCopyOnThisMachine()
        {
            string proj = Path.Combine(_dir, "p"), root = Path.Combine(_dir, "du an");
            Directory.CreateDirectory(root);
            var st = new ShopStore(proj, new[] { root });
            Assert.Null(st.Update(d => { d.Mode = "one_file"; d.Extra["later"] = "giữ"; d.Sheets.Add(S("KT-01")); }));
            var r = st.Load();
            Assert.Equal("one_file", r.Mode);
            Assert.Equal("giữ", r.Extra["later"]);
            Directory.Delete(st.Folder, true);
            Assert.Single(st.Load().Sheets);
        }

        [Fact]
        public void Order_IsNatural_AndChecksFindEveryProblem()
        {
            var d = new ShopProject { Sheets = { S("KT-10", handle: "3"), S("KT-2", handle: "2"), S("KT-2", "b.dwg"), S("KT-4", handle: "4"), S("", handle: "5") } };
            Assert.Equal(new[] { "KT-2", "KT-2", "KT-4", "KT-10", "" }, d.Ordered().Select(s => s.Number));
            d.Sheets[0].ScaleText = "TL 1:100"; d.Sheets[0].Scales.Add(50);
            var codes = SheetScan.Check(d).Select(i => i.code).ToList();
            foreach (var c in new[] { "DUPLICATE_NUMBER", "MISSING_NUMBER", "NO_NUMBER", "SCALE_MISMATCH" }) Assert.Contains(c, codes);
        }

        [Theory]
        [InlineData("1:100", 100.0)]
        [InlineData("TL 1/50", 50.0)]
        [InlineData("1:100, 1:50", null)]
        [InlineData("NTS", null)]
        public void Scale(string s, double? v) => Assert.Equal(v, SheetScan.ParseScale(s));

        [Fact]
        public void Quantities_CountLengthArea_InMetres_WithSplitAndCopies()
        {
            var ents = new List<CadEntity>
            {
                new CadEntity { Handle = "1", Type = "INSERT", Block = "CUA-1", Layer = "CUA", Copies = 6 },
                new CadEntity { Handle = "2", Type = "INSERT", Block = "CUA-2", Layer = "CUA" },
                new CadEntity { Handle = "3", Type = "INSERT", Block = "nen", Layer = "0", Xref = true },
                new CadEntity { Handle = "4", Type = "POLYLINE", Layer = "ONG-1", Length = 12500 },
                new CadEntity { Handle = "5", Type = "HATCH", Layer = "SAN", Area = 24e6 },
                new CadEntity { Handle = "6", Type = "POLYLINE", Layer = "SAN", Area = 24e6 },
            };
            var g = new[]
            {
                new QuantityGroup { Name = "Cửa", Measure = "count", Blocks = new List<string> { "CUA*" }, Split = "block" },
                new QuantityGroup { Name = "Ống", Measure = "length", Layers = new List<string> { "ong-*" } },
                new QuantityGroup { Name = "Sàn", Measure = "area", Layers = new List<string> { "SAN" } },
                new QuantityGroup { Name = "Không có", Measure = "count", Layers = new List<string> { "X" } },
            };
            var r = Quantities.Compute(ents, g, 1);
            Assert.Equal(new[] { "Cửa CUA-1=6 cái", "Cửa CUA-2=1 cái", "Ống=12.5 m", "Sàn=48 m²", "Không có=0 cái" }, r.Select(x => $"{x.Name}={ProjectStandard.Num(x.Value)} {x.Unit}"));
            Assert.Single(Quantities.Doubts(r));
            Assert.Throws<ToolException>(() => Quantities.Compute(ents, g, 0));
            Assert.Equal(2, Quantities.Compute(ents, Quantities.Default(), 0).Count);
        }

        [Fact]
        public void Numbering_ByRowsAndColumns()
        {
            var pts = new List<double[]> { new[] { 10.0, 0 }, new[] { 0, 100.0 }, new[] { 10, 99.0 }, new[] { 0, 1.0 } };
            Assert.Equal(new[] { 1, 2, 3, 0 }, BlockNumbering.Order(pts, false, 5));
            Assert.Equal(new[] { 1, 3, 2, 0 }, BlockNumbering.Order(pts, true, 5));
            Assert.Equal("D07", BlockNumbering.Format("D", 7, 2));
            Assert.Equal(12, BlockNumbering.Max(new[] { "D3", "d12", "W40", null }, "D"));
        }

        [Fact]
        public void Xlsx_IsWellFormed_NumbersStayNumbers_TextIsNeverAFormula()
        {
            var t = TableData.Quantity(new[] { new QuantityRow { Name = "=1+1 <Ống & \"van\">", Unit = "m", Value = 12.5 } }, "Khối lượng: tầng 1/2");
            using (var zip = new ZipArchive(new MemoryStream(XlsxWriter.Write(new[] { t, t }))))
            {
                foreach (var e in zip.Entries) using (var s = e.Open()) XDocument.Load(s);
                using (var s = zip.GetEntry("xl/worksheets/sheet2.xml").Open())
                {
                    var x = XDocument.Load(s);
                    XNamespace n = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                    Assert.Contains(x.Descendants(n + "v"), v => v.Value == "12.5");
                    Assert.Contains(x.Descendants(n + "t"), v => v.Value == "=1+1 <Ống & \"van\">");
                    Assert.Empty(x.Descendants(n + "f"));
                }
            }
            Assert.Equal("AA", XlsxWriter.Column(26));
        }

        [Theory]
        [InlineData("xuất bảng khối lượng ra Excel", true)]
        [InlineData("lập bảng thống kê cửa rồi xuất file .xlsx", true)]
        [InlineData("đọc file excel này", false)]
        [InlineData("chưa cần xuất excel", false)]
        [InlineData("Xuất ra Excel? → Không", false)]
        [InlineData("", false)]
        public void ExcelAsked(string s, bool want) => Assert.Equal(want, ExcelIntent.Asked(s));

        [Fact]
        public void FolderSheets_ScansInParts_ReportsUnreadable_DropsDeletedFiles()
        {
            FolderGate.Set(true);
            string root = Path.Combine(_dir, "du an");
            Directory.CreateDirectory(root);
            foreach (var f in new[] { "a.dwg", "b.dwg", "hong.dwg" }) File.WriteAllText(Path.Combine(root, f), "AC1032");
            var store = new ShopStore(Path.Combine(_dir, "p"), new[] { root });
            int reads = 0;
            CadDrawing Read(string full)
            {
                reads++;
                string n = Path.GetFileNameWithoutExtension(full);
                if (n == "hong") throw new IOException("hỏng");
                var d = new CadDrawing { File = n + ".dwg" };
                d.Entities.Add(new CadEntity { Handle = "1", Type = "INSERT", Block = "KHUNGTEN", Attributes = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("SO_BV", n == "a" ? "KT-01" : "KT-03"), new KeyValuePair<string, string>("TEN_BV", "Tờ " + n), new KeyValuePair<string, string>("TY_LE", "1:100") } });
                return d;
            }
            var std = new SheetStandard { TitleBlock = "KHUNGTEN" };
            std.TitleTags["number"] = "SO_BV"; std.TitleTags["name"] = "TEN_BV";
            var tools = new FolderTools(() => root) { CadReader = Read, Shop = () => store, ProjectSheet = () => std };
            Dictionary<string, object> Run(string action) => tools.Run("folder_sheets", new Params("folder_sheets", new Dictionary<string, object> { ["action"] = action }));

            var r = Run("scan");
            Assert.Equal("done", r["state"]);
            Assert.Equal(2, r["count"]);
            Assert.Contains("hong.dwg", (string)((List<object>)r["not_read"])[0]);
            Assert.Contains((List<object>)r["issues"], i => ((string)i).Contains("KT-02"));
            int before = reads;
            Run("scan");
            Assert.Equal(before + 1, reads);   // file đã đọc thì nhớ, file lỗi thì thử lại
            File.Delete(Path.Combine(root, "b.dwg"));
            Assert.Equal(1, Run("scan")["count"]);
            FolderGate.Set(false);
        }
    }
}
