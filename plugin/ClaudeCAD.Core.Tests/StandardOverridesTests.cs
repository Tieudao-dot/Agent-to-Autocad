using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Values the user confirmed in the chat win over the skill's tables (set_chat_standard, docs/ke-hoach-tu-kiem.md §11).</summary>
    public class StandardOverridesTests
    {
        private static DrawingStandard Skill(string name = "ve-kien-truc")
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, "skills", name, "SKILL.md"))) d = d.Parent;
            Assert.NotNull(d);
            return DrawingStandard.Parse(File.ReadAllText(Path.Combine(d.FullName, "skills", name, "SKILL.md")), name);
        }

        private static StandardOverrides From(string json) =>
            StandardOverrides.FromParams(new Params("set_chat_standard", JsonCodec.ParseObject(json)));

        private static VShape Txt(string h, double height) => new VShape { Handle = h, Type = "TEXT", Layer = "A-TEXT", OfTurn = true, TextHeight = height };

        private static VShape Line(string h, string layer) => new VShape
        {
            Handle = h, Type = "LINE", Layer = layer, OfTurn = true, IsNew = true,
            Pts = { new[] { 0.0, Convert.ToInt32(h, 16) * 1000.0 }, new[] { 500.0, Convert.ToInt32(h, 16) * 1000.0 } },
        };

        private static List<VIssue> Check(DrawingStandard std, params VShape[] shapes) =>
            VerifyRules.Check(shapes.ToList(), new VOptions { Standard = std, Scale = 100 }).Issues;

        [Fact]
        public void RoomNamesAt5mmConfirmedInTheChatAreNoLongerReported()
        {
            var skill = Skill();
            var roomName = Txt("1", 500); // 5 mm × 1:100, the skill says 3.5 mm
            Assert.Equal("TEXT_HEIGHT", Assert.Single(Check(skill, roomName)).Code);

            var std = StandardOverrides.Apply(skill, From("{\"texts\":[{\"label\":\"Tên phòng\",\"paper_mm\":5}]}"));
            Assert.Empty(Check(std, roomName));
            // the other rows of the table still hold: 2.5 mm notes pass, 3 mm is still wrong
            Assert.Empty(Check(std, Txt("2", 250)));
            Assert.Equal("TEXT_HEIGHT", Assert.Single(Check(std, Txt("3", 300))).Code);
            // the skill's own standard is not changed
            Assert.False(skill.TextHeightOk(500, 100));
            Assert.Contains(StandardOverrides.ChatSource, std.Sources);
        }

        [Fact]
        public void ALabelCanNameOneKindOfARowAndNotesChangeTheDefaultHeight()
        {
            var std = StandardOverrides.Apply(Skill(), From("{\"texts\":[{\"label\":\"ghi chú\",\"paper_mm\":3}]}"));
            // "ghi chú" stands for the row "Diện tích, ghi chú": the default height of a text without one follows it
            Assert.Equal(300, std.DefaultTextHeight(100));
            Assert.Equal(3, std.Texts.Count(t => t.PaperMm == 3.5 || t.PaperMm == 3)); // 2 × 3.5 kept, 2.5 → 3
            // an unknown label adds a row
            var more = StandardOverrides.Apply(Skill(), From("{\"texts\":[{\"label\":\"Tên bản vẽ\",\"paper_mm\":7}]}"));
            Assert.True(more.TextHeightOk(700, 100));
        }

        [Fact]
        public void DimensionTextConfirmedInTheChatIsTheNewStandard()
        {
            var dim = new VShape { Handle = "1", Type = "DIM", Layer = "A-DIM", OfTurn = true, DimScale = 100, DimTextHeight = 3 };
            Assert.Equal("DIM_STYLE", Assert.Single(Check(Skill(), dim)).Code);
            var std = StandardOverrides.Apply(Skill(), From("{\"dim_text_mm\":3}"));
            Assert.Empty(Check(std, dim));
            var old = new VShape { Handle = "2", Type = "DIM", Layer = "A-DIM", OfTurn = true, DimScale = 100, DimTextHeight = 2.5 };
            Assert.Equal("DIM_STYLE", Assert.Single(Check(std, old)).Code);
        }

        [Fact]
        public void ALayerNamedInTheChatJoinsTheTableAndAColorChangeKeepsTheOtherFields()
        {
            var std = StandardOverrides.Apply(Skill(), From("{\"layers\":[{\"name\":\"TUONG\",\"color\":1,\"lineweight\":0.5},{\"name\":\"a-wall\",\"color\":3}]}"));
            Assert.Empty(Check(std, Line("1", "TUONG"), Line("2", "A-WALL")));
            Assert.Null(std.LayerRefusal("TUONG", null, "draw_line"));
            Assert.Equal(1, std.Layers["TUONG"].Color);
            var wall = std.Layers["A-WALL"];
            Assert.Equal(3, wall.Color);
            Assert.Equal("CONTINUOUS", wall.Linetype);
            Assert.Equal(0.5, wall.Lineweight);
            Assert.Equal(7, Skill().Layers["A-WALL"].Color);
            // other layers outside the table are still reported
            Assert.Equal("LAYER_UNKNOWN", Assert.Single(Check(std, Line("3", "RAC"))).Code);
        }

        [Fact]
        public void NothingIsAddedWhereTheSkillHasNoTable()
        {
            // a skill with a layer table but no text table (the three sample skills all have one since 03/12)
            var noTexts = DrawingStandard.Parse("## 2. Bảng layer chuẩn\n\n| Layer | Nội dung | Màu | Linetype | Lineweight |\n| --- | --- | --- | --- | --- |\n" +
                                                "| `E-LIGHT` | đèn | 2 | CONTINUOUS | 0.25 |\n", "khong-bang-chu");
            Assert.False(noTexts.HasTexts);
            var ignored = new List<string>();
            var std = StandardOverrides.Apply(noTexts, From("{\"texts\":[{\"label\":\"Ghi chú ống\",\"paper_mm\":2.5}],\"dim_text_mm\":2}"), ignored);
            Assert.False(std.HasTexts);
            Assert.Null(std.DimTextMm);
            Assert.Equal(2, ignored.Count);
            Assert.DoesNotContain(Check(std, Txt("1", 400)), i => i.Code == "TEXT_HEIGHT");

            // no skill at all: layers / texts are ignored, only the gap remains
            var none = StandardOverrides.Apply(null, From("{\"layers\":[{\"name\":\"TUONG\"}],\"gap_mm\":5}"), ignored);
            Assert.False(none.HasLayers);
            Assert.Equal(5, none.GapMm);
            Assert.Null(none.LayerRefusal("BAT-KY", null, "draw_line"));
            Assert.Null(StandardOverrides.Apply(null, From("{\"layers\":[{\"name\":\"TUONG\"}]}")));
            Assert.Same(noTexts, StandardOverrides.Apply(noTexts, null));
        }

        [Fact]
        public void LaterValuesReplaceEarlierOnesAndSurviveSavingTheChat()
        {
            var first = new StandardOverrides().With(From("{\"texts\":[{\"label\":\"Tên phòng\",\"paper_mm\":5}],\"layers\":[{\"name\":\"TUONG\",\"color\":1}],\"scale\":\"1/50\"}"));
            var both = first.With(From("{\"texts\":[{\"label\":\"tên  phòng\",\"paper_mm\":4}],\"layers\":[{\"name\":\"tuong\",\"lineweight\":0.35}],\"gap_mm\":5}"));
            Assert.Single(both.Texts);
            Assert.Equal(4, both.Texts[0].PaperMm);
            var layer = Assert.Single(both.Layers);
            Assert.Equal(1, layer.Color);
            Assert.Equal(0.35, layer.Lineweight);
            Assert.Equal("1:50", both.Scale);
            Assert.Equal(5, both.GapMm);
            Assert.Equal(5, first.Texts[0].PaperMm); // With() returns a copy

            var t = new ChatTranscript { DrawingKey = "k", Confirmed = both };
            var back = ChatTranscript.FromJson(t.ToJson()).Confirmed;
            Assert.NotNull(back);
            Assert.Equal(both.Summary(), back.Summary());
            Assert.Contains("chữ tên  phòng 4 mm", back.Summary());
            Assert.Contains("layer TUONG màu 1 0.35 mm", back.Summary());
            // an old chat file has none; a broken value is dropped, the chat still opens
            Assert.Null(ChatTranscript.FromJson("{\"drawing_key\":\"k\",\"entries\":[]}").Confirmed);
            Assert.Null(ChatTranscript.FromJson("{\"drawing_key\":\"k\",\"confirmed_standard\":{\"dim_text_mm\":-1},\"entries\":[]}").Confirmed);
            Assert.DoesNotContain("confirmed_standard\":{", new ChatTranscript { DrawingKey = "k" }.ToJson());
        }

        [Theory]
        [InlineData("{\"texts\":[{\"label\":\"Tên phòng\",\"paper_mm\":0}]}")]
        [InlineData("{\"texts\":[{\"paper_mm\":3}]}")]
        [InlineData("{\"texts\":[\"3.5\"]}")]
        [InlineData("{\"dim_text_mm\":80}")]
        [InlineData("{\"gap_mm\":0}")]
        [InlineData("{\"scale\":\"NTS\"}")]
        [InlineData("{\"layers\":[{\"name\":\"A|B\"}]}")]
        [InlineData("{\"layers\":[{\"name\":\"A\",\"color\":256}]}")]
        [InlineData("{\"layers\":[{\"name\":\"A\",\"linetype\":\"nét đứt\"}]}")]
        [InlineData("{\"layers\":[{\"name\":\"A\",\"lineweight\":3}]}")]
        public void BadValuesAreRefused(string json)
        {
            var ex = Assert.Throws<ToolException>(() => From(json));
            Assert.Equal(ErrorCodes.InvalidParams, ex.Code);
        }
    }
}
