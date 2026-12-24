using System.Collections.Generic;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Việc 14 (trang in, khung tên) và việc 2 (chuẩn trình bày tờ).</summary>
    public class SheetInfoTests
    {
        private static CadEntity Insert(string block, params string[] tagValue)
        {
            var e = new CadEntity { Type = "INSERT", Block = block, Handle = "A1", Layer = "0" };
            if (tagValue.Length > 0) e.Attributes = new List<KeyValuePair<string, string>>();
            for (int i = 0; i + 1 < tagValue.Length; i += 2) e.Attributes.Add(new KeyValuePair<string, string>(tagValue[i], tagValue[i + 1]));
            return e;
        }

        private static CadDrawing Sample()
        {
            var d = new CadDrawing { File = "Mau.dwg", InsUnits = 4 };
            d.Layers.Add(new CadLayer { Name = "KT-TUONG", Color = 2 });
            d.DimStyleRows.Add(new CadDimStyle { Name = "D100", TextHeight = 2.5, ArrowSize = 1.5, Scale = 100, Arrow = "ArchTick", TextStyle = "KT", Count = 40 });
            d.DimStyleRows.Add(new CadDimStyle { Name = "D-RAW", TextHeight = 250, ArrowSize = 100, Scale = 1, Count = 2 });
            for (int i = 1; i <= 3; i++)
            {
                var s = new CadSheet { Name = "MB" + i, Order = i, PaperW = 594, PaperH = 420, Total = 5 };
                s.Viewports.Add(new CadViewport { Scale = i == 3 ? 50 : 100, Width = 500, Height = 350 });
                s.Entities.Add(Insert("KHUNG_A2", "SO_BV", "KT-0" + i, "TEN_BV", "Mặt bằng tầng " + i, "TY_LE", "1:100", "GHICHU", ""));
                s.Entities.Add(Insert("CAT", "SO", "1", "TO", "KT-05"));
                d.Sheets.Add(s);
            }
            return d;
        }

        [Theory]
        [InlineData("SO_BV", null, "number")]
        [InlineData("SHEET_NO", null, "number")]
        [InlineData("Ký hiệu bản vẽ", null, "number")]
        [InlineData("TENBV", null, "name")]
        [InlineData("SHEET_NAME", null, "name")]
        [InlineData("TYLE", null, "scale")]
        [InlineData("NGAY_VE", null, "date")]
        [InlineData("REV", null, "revision")]
        [InlineData("NGUOI_KIEM", null, "checked")]
        [InlineData("A1", "Số bản vẽ", "number")]
        [InlineData("GHICHU", null, null)]
        [InlineData("CAO_DO", null, null)]
        public void FieldOf(string tag, string prompt, string field) => Assert.Equal(field, SheetInfo.FieldOf(tag, prompt));

        [Fact]
        public void TitleBlock_IsFound_AndOtherBlocksAreNot()
        {
            var t = Assert.Single(SheetInfo.TitleBlocks(Sample().Sheets[0].Entities));
            Assert.Equal(("KHUNG_A2", "KT-01", "Mặt bằng tầng 1"), (t.Block, t.Number, t.Name));
        }

        [Fact]
        public void Profile_ListsSheets_ScalesAndTitle()
        {
            var r = CadProfile.Build(Sample());
            var rows = Assert.IsType<List<object>>(r["sheets"]).Cast<Dictionary<string, object>>().ToList();
            Assert.Equal(new[] { "MB1", "MB2", "MB3" }, rows.Select(x => (string)x["name"]));
            Assert.Equal("1:50", ((Dictionary<string, object>)((List<object>)rows[2]["viewports"])[0])["scale"]);
            Assert.Equal("KT-02", ((Dictionary<string, object>)((List<object>)rows[1]["title_blocks"])[0])["number"]);
        }

        [Fact]
        public void LooseTextTitle_IsReported_NotGuessed()
        {
            var d = new CadDrawing { InsUnits = 4 };
            var s = new CadSheet { Name = "L1", Total = 2 };
            s.Entities.Add(new CadEntity { Type = "TEXT", Text = "KT-01", Height = 5 });
            d.Sheets.Add(s);
            var row = (Dictionary<string, object>)SheetInfo.Profile(d)[0];
            Assert.False(row.ContainsKey("title_blocks"));
            Assert.Contains("Không đoán", (string)row["title_note"]);
            Assert.Contains("KT-01", (List<object>)row["texts"]);
        }

        [Fact]
        public void Query_OnASheet()
        {
            var r = CadProfile.Query(Sample(), null, new[] { "INSERT" }, null, 10, "mb2");
            Assert.Equal(2, r["matched"]);
            Assert.Throws<ToolException>(() => CadProfile.Query(Sample(), null, null, null, 10, "KHONG-CO"));
        }

        [Fact]
        public void Numbering()
        {
            var n = new[] { "KT-01", "KT-02", "KT-05", "kt-02", "KC-101", "KC-201", "BIA" };
            Assert.Equal("KT-##", SheetNumbering.Patterns(n)[0].Key);
            Assert.Equal(new[] { "KT-02" }, SheetNumbering.Duplicates(n));
            Assert.Equal(new[] { "KT-03", "KT-04" }, SheetNumbering.Missing(n));
        }

        private static BaseStandardProposal Propose()
        {
            var s = new SheetProposal { TitleBlock = "khung_a2" };
            s.DimStyles.Add(new KeyValuePair<string, string>("D100", "kích thước chính"));
            s.DimStyles.Add(new KeyValuePair<string, string>("KHONG-CO", "x"));
            s.Symbols.Add(new KeyValuePair<string, string>("CAT", "ký hiệu mặt cắt"));
            s.TitleTags["number"] = "SO_BV";
            s.TitleTags["date"] = "KHONG_CO";
            return ProjectStandard.Propose(Sample(), new[] { new KeyValuePair<string, string>("KT-TUONG", "tường") }, null, 100, null, s);
        }

        [Fact]
        public void Standard_KeepsOnlyWhatTheFileHas()
        {
            var p = Propose();
            Assert.Equal(2.5, Assert.Single(p.DimStyles).TextMm);
            Assert.Equal(3, Assert.Single(p.Symbols).Count);
            Assert.Equal("SO_BV", p.Title.Tags["number"]);
            Assert.Equal("TEN_BV", p.Title.Tags["name"]);
            Assert.Equal(new[] { 100.0, 50.0 }, p.Scales.Select(x => x.Key));
            Assert.Equal("KT-##", Assert.Single(p.Numbering).Key);
            Assert.Equal(2, p.Rejected.Count);
        }

        [Fact]
        public void DimStyle_InModelUnits_IsConvertedToPaper()
        {
            var s = new SheetProposal();
            s.DimStyles.Add(new KeyValuePair<string, string>("D-RAW", ""));
            Assert.Equal(2.5, ProjectStandard.Propose(Sample(), null, null, 100, null, s).DimStyles[0].TextMm);
            Assert.Null(ProjectStandard.Propose(Sample(), null, null, null, null, s).DimStyles[0].TextMm);
        }

        [Fact]
        public void Standard_RoundTripsThroughTheFile()
        {
            var problems = new List<string>();
            var std = DrawingStandard.Parse(Propose().Markdown, "chuẩn dự án", problems);
            Assert.Empty(problems);
            Assert.True(std.Layers.ContainsKey("KT-TUONG"));
            Assert.Equal(2.5, std.DimTextMm);
            Assert.Equal("KHUNG_A2", std.Sheet.TitleBlock);
            Assert.Equal("SO_BV", std.Sheet.TitleTags["number"]);
            Assert.Equal(new[] { 100.0, 50.0 }, std.Sheet.Scales);
            Assert.Equal(new[] { "KT-##" }, std.Sheet.Numbering);
            var prompt = ProjectStandard.ForPrompt(std);
            Assert.Contains("số tờ = ô SO_BV", prompt);
            Assert.Contains("D100", prompt);
            Assert.NotNull(ProjectStandard.Effective(null, std, null, null).Sheet);
        }

        [Fact]
        public void OldStandardFile_AndSkills_HaveNoSheetPart()
        {
            var std = DrawingStandard.Parse("## Khung tên\n\n| a | b |\n| --- | --- |\n| block | X |\n", "skill");
            Assert.Null(std.Sheet);
            Assert.True(std.IsEmpty);
        }
    }
}
