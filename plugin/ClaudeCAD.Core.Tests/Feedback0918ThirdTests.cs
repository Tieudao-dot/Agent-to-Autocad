using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-35 đến FB-39 của docs/sua-loi-0.9.18.md.</summary>
    public class Feedback0918ThirdTests : IDisposable
    {
        private readonly string _dir = Directory.CreateDirectory(FolderReaderTests.TestRoot("cc-fb3-")).FullName;   // thư mục Temp của Windows nằm trong vùng plugin cấm đọc
        public void Dispose() => Directory.Delete(_dir, true);

        // ------------------------------------------------------------ FB-35

        private Rule Import(string condition, string unit = null)
        {
            string f = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".md");
            File.WriteAllText(f, "| Đối tượng | Thông số | Điều kiện |" + (unit == null ? "" : " Đơn vị |") + "\n|---|---|---|" + (unit == null ? "" : "---|") + "\n| cửa | chiều rộng | " + condition + " |" + (unit == null ? "" : " " + unit + " |") + "\n");
            return Assert.Single(RuleImport.FromFile(f, "bang.md", "bang.md", out _));
        }

        [Theory]
        [InlineData("từ 0,9 đến 1,2 m", 0.9, 1.2, "m")]
        [InlineData("0.9 - 1.2 m", 0.9, 1.2, "m")]
        [InlineData("0,9–1,2 m", 0.9, 1.2, "m")]
        [InlineData("0,9÷1,2 m", 0.9, 1.2, "m")]
        [InlineData("Từ 0,9 m đến 1,2 m", 0.9, 1.2, "m")]
        [InlineData("trong khoảng 0,95 đến 1,25 m.", 0.95, 1.25, "m")]
        [InlineData("từ 15 đến 18 cm", 15, 18, "cm")]
        [InlineData("từ 1 200 đến 1 500 mm", 1200, 1500, "mm")]
        public void Range_KeepsTheDecimals(string text, double lo, double hi, string unit)
        {
            var r = Import(text);
            Assert.Equal(("between", lo, hi, unit), (r.Op, r.Value.Value, r.Value2.Value, r.Unit));
            Assert.NotEqual("note", r.Kind);
        }

        [Fact]
        public void Range_UnitInItsOwnColumn() => Assert.Equal((0.9, 1.2, "m"), (Import("0,9 - 1,2", "m").Value.Value, Import("0,9 - 1,2", "m").Value2.Value, Import("0,9 - 1,2", "m").Unit));

        [Theory]
        [InlineData("từ 1.200 đến 1.500 mm")]     // 1200 hay 1,2: không đoán
        [InlineData("từ 90 cm đến 1,2 m")]
        [InlineData("từ 1,2 đến 0,9 m")]
        [InlineData("từ 0,9 đến 1,2 kN")]
        public void Range_NotSure_StaysANote(string text)
        {
            var r = Import(text);
            Assert.Equal("note", r.Kind);
            Assert.Null(r.Value);
        }

        [Theory]
        [InlineData(".md")]
        [InlineData(".docx")]
        public void Rules_ComeBackFromTheirOwnPrintout(string ext)
        {
            var set = new RuleSet { Id = "rs1", Name = "Bộ thử" };
            foreach (var (op, v, v2, unit) in new[] { ("between", 0.9, (double?)1.2, "m"), ("between", 15, 18, "cm"), (">=", 1.4, null, "m"), ("<=", 12.5, null, "m2"), ("between", 150, 180.5, "mm") })
                set.Rules.Add(new Rule { Id = RuleLogic.NewId(), Object = "cửa " + set.Rules.Count, Param = unit == "m2" ? "diện tích" : "chiều rộng", Op = op, Value = v, Value2 = v2, Unit = unit, Source = "QC · Điều 1" });
            string folder = Path.Combine(_dir, RuleExport.FolderName);
            var res = RuleExport.Write(folder, set, "Dự án", DateTime.Now, RuleExport.FindFont());
            var back = RuleImport.FromFile(RuleExport.FileOf(folder, res.BaseName, ext), "x", "x", out int skipped);
            Assert.Equal(0, skipped);
            Assert.Equal(set.Rules.Select(r => (r.Object, r.Op, r.Value, r.Value2, r.Unit)), back.Select(r => (r.Object, r.Op, r.Value, r.Value2, r.Unit)));
        }

        // ------------------------------------------------------------ FB-36

        /// <summary>Mỗi trang: các dòng (chữ, x, y).</summary>
        private string Pdf(params (string text, double x, double y)[][] pages)
        {
            var b = new PdfDocumentBuilder();
            var font = b.AddTrueTypeFont(RuleExport.FindFont());
            foreach (var p in pages)
            {
                var page = b.AddPage(PageSize.A4);
                foreach (var (text, x, y) in p) page.AddText(text, 11, new PdfPoint(x, y), font);
            }
            string f = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".pdf");
            File.WriteAllBytes(f, b.Build());
            return f;
        }

        private static readonly (string, double, double)[] First =
        {
            ("Phần mở đầu", 60, 780),
            ("Quy chuẩn này áp dụng cho nhà và công trình có", 60, 760), ("hành lang, lối ra thoát nạn theo quy định tại", 60, 745),
            ("Điều 5 của Quy chuẩn này và tài liệu liên quan.", 60, 730),
            ("Điều 4. Hành lang", 60, 700),
            ("Chiều rộng hành lang không nhỏ hơn 1,4 m trên", 60, 685), ("toàn bộ chiều dài, kể cả chỗ đặt thiết bị.", 60, 670),
            ("Điều 5. Cửa thoát nạn", 60, 640), ("Chiều rộng cửa không nhỏ hơn 0,8 m.", 60, 625),
        };

        [Fact]
        public void Pdf_LinesAreKept_WrappedSentencesJoined_ClausesGetTheirLabels()
        {
            string f = Pdf(First, new (string, double, double)[] { ("Điều 6. Lan can", 60, 780), ("Lan can cao không nhỏ hơn 1,1 m.", 60, 765) });
            var r = PdfText.Read(f, 1, 9);
            Assert.Null(r.Error);
            Assert.DoesNotContain("cóhành", r.Pages[0]);
            Assert.Contains("công trình có hành lang", r.Pages[0]);
            Assert.Contains("1,4 m trên toàn bộ", r.Pages[0]);
            Assert.Contains("theo quy định tại Điều 5 của Quy chuẩn này", r.Pages[0]);
            var e = FolderIndex.IndexAt(_dir, new FolderFile { Path = Path.GetFileName(f), Bytes = new FileInfo(f).Length, Kind = "pdf" }, 1);
            Assert.Equal(new[] { ("Trang 1", 1), ("Điều 4", 1), ("Điều 5", 1), ("Điều 6", 2) }, e.Segments.Select(s => (s.Label, s.Page)));
            Assert.Equal(new[] { "Điều 4", "Điều 5", "Điều 6" }, DocOutline.Build(e).Select(o => o.Label));
            Assert.True(RuleSourceCheck.QuoteFound(string.Join("\n", r.Pages), "Chiều rộng hành lang không nhỏ hơn 1,4 m trên toàn bộ chiều dài"));
            // câu gốc lấy từ chữ dính của bản trước vẫn dò ra
            Assert.True(RuleSourceCheck.QuoteFound(string.Join("\n", r.Pages), "Chiều rộng hành lang không nhỏ hơn 1,4 mtrên toàn bộ chiều dài, kể cả chỗ đặt"));
        }

        [Fact]
        public void Pdf_TwoColumns_ReadOneAfterTheOther()
        {
            var r = PdfText.Read(Pdf(new (string, double, double)[]
            {
                ("Điều 7. Cột trái", 60, 780), ("Nội dung cột trái.", 60, 765),
                ("Điều 8. Cột phải", 320, 780), ("Nội dung cột phải.", 320, 765),
            }), 1, 1);
            Assert.Equal("Điều 7. Cột trái\nNội dung cột trái.\nĐiều 8. Cột phải\nNội dung cột phải.", r.Pages[0]);
        }

        [Fact]
        public void Pdf_TableRowsStayOnOneLine_ScansAreStillScans()
        {
            var t = PdfText.Read(Pdf(new (string, double, double)[] { ("Vế thang", 60, 700), ("1,05 m", 250, 700), ("Lan can", 60, 685), ("1,1 m", 250, 685) }), 1, 1).Pages[0];
            Assert.Equal("Vế thang\t1,05 m\nLan can\t1,1 m", t);
            Assert.True(PdfText.Read(Pdf(new (string, double, double)[0]), 1, 1).Scanned);
        }

        // ------------------------------------------------------------ FB-37

        [Fact]
        public void Outline_OneNumberStandsAboveTwo()
        {
            Assert.Equal(new[] { 1, 2, 3 }, new[] { "3. Quy định trình bày", "3.2", "3.2.1" }.Select(DocOutline.LevelOf));
            Assert.Equal(2, DocOutline.LevelOf("Lời nói đầu"));
        }

        // ------------------------------------------------------------ FB-38

        private static List<string> Search(string query, params string[] texts)
        {
            var segs = texts.Select((t, i) => new IndexSegment { Label = "Đoạn " + i, Title = "", Text = t, Order = i }).ToList();
            var docs = new[] { new KeywordSearch.Doc { VPath = "a.docx", Folder = "a", File = "a.docx", Segments = segs } };
            return KeywordSearch.Build(docs, new Abbreviations().Expand(query)).Asked.SelectMany(k => k.Passages).Select(p => texts[int.Parse(p.Key.Split('#')[1])]).Distinct().ToList();
        }

        [Theory]
        [InlineData("1,4 m")]
        [InlineData("1.4 m")]
        [InlineData("1,4m")]
        [InlineData("1.4m")]
        [InlineData("1400 mm")]
        [InlineData("1400mm")]
        [InlineData("1400")]
        [InlineData("140 cm")]
        [InlineData("rộng 1400 mm")]
        public void Search_ANumberInAnyUnit(string query) =>
            Assert.Equal(new[] { "hành lang rộng 1,4 m" }, Search(query, "hành lang rộng 1,4 m", "cao 11,4 m", "dài 4 m", "cột C14", "năm 1401"));

        [Fact]
        public void Search_ConvertedNumbersAreWholeNumbers()
        {
            Assert.Equal(new[] { "dài 4 m" }, Search("4000 mm", "rộng 1,4 m", "dài 4 m", "mục 1.4 m"));
            Assert.Equal(new[] { "a 1.400 mm", "b 1,40 m", "c 140cm" }, Search("1,4 m", "a 1.400 mm", "b 1,40 m", "c 140cm", "d 400 mm").OrderBy(x => x));
            Assert.Empty(NumberVariants.Of("12"));          // số trần nhỏ: không đoán đơn vị
            Assert.Empty(NumberVariants.Of("Điều 3.2.9"));
            Assert.Empty(NumberVariants.Of("cửa thoát nạn"));
            Assert.All(NumberVariants.Of("1400"), v => Assert.EndsWith("m", v.Folded));   // không bao giờ thêm số trần
        }

        // ------------------------------------------------------------ FB-39

        private static List<RequestConflict> Conflicts(string text, string obj = "cửa thoát nạn") =>
            RequestConflicts.Find(text, "PCCC", new[] { new Rule { Id = "1", Object = obj, Param = "chiều rộng", Op = ">=", Value = 0.8, Unit = "m" } }, null, 100);

        [Theory]
        [InlineData("thêm cửa thoát nạn 700x2100")]
        [InlineData("thêm cửa thoát nạn 700×2100")]
        [InlineData("vẽ cửa thoát nạn 0,7x2,1m")]
        [InlineData("vẽ cửa thoát nạn 0,7m x 2,1m")]
        [InlineData("vẽ cửa thoát nạn 2 cánh kích thước 70x210cm")]
        [InlineData("them cua thoat nan 700x2100")]
        public void DoorSize_WidthComesFirst(string text) => Assert.Equal("cửa thoát nạn", Assert.Single(Conflicts(text)).Object);

        [Theory]
        [InlineData("thêm cửa thoát nạn 900x2100")]
        [InlineData("thêm cửa thoát nạn cạnh cột 700x700")]
        [InlineData("vẽ cột 700x700 và dầm 300x600")]
        [InlineData("vẽ ống gió 600x300 trên cửa thoát nạn")]
        [InlineData("thêm cửa thoát nạn 2100x700")]
        [InlineData("vẽ cửa thoát nạn thép 700x200x10")]
        public void DoorSize_NotACase(string text) => Assert.Empty(Conflicts(text));

        [Fact]
        public void DoorSize_OnlyForDoorsAndWindows()
        {
            Assert.Empty(Conflicts("vẽ cột 700x700", "cột"));
            Assert.Single(Conflicts("vẽ cửa sổ 700x400", "cửa sổ"));   // cửa sổ rộng hơn cao là thường
        }
    }
}
