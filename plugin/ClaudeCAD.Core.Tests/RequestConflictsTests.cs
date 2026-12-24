using System.Collections.Generic;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-6: bộ quy tắc &gt; bản vẽ gốc &gt; câu chat &gt; skill; dò câu chat trái quy tắc trước khi gửi.</summary>
    public class RequestConflictsTests
    {
        private static Rule R(string obj, string param, string op, double v, string unit = "m", double? v2 = null) =>
            new Rule { Object = obj, Param = param, Op = op, Value = v, Value2 = v2, Unit = unit, Source = "QCVN06.pdf · Điều 3" };

        private static readonly Rule[] Rules =
        {
            R("hành lang thoát nạn", "chiều rộng", ">=", 1.4), R("cửa", "chiều rộng", ">=", 0.8), R("lối thoát nạn", "số lượng", ">=", 2, "cái"),
            R("bậc thang", "chiều rộng", "<=", 0.3), R("Chữ ghi chú", "chiều cao chữ", ">=", 2.5, "mm"),
        };

        private static List<RequestConflict> F(string text, DrawingStandard b = null, double? scale = 100) => RequestConflicts.Find(text, "PCCC", Rules, b, scale);

        [Theory]
        [InlineData("vẽ hành lang rộng 1,2 m", "1,2 m")]
        [InlineData("Vẽ hành lang thoát nạn chiều rộng 1200mm", "1200mm")]
        [InlineData("vẽ hành lang rộng 120 cm dài 10 m", "120 cm")]
        [InlineData("vẽ hành lang tầng 1 rộng khoảng 1.2m, dài 12m", "1.2m")]
        [InlineData("ve hanh lang rong 1.2m", "1.2m")]                       // gõ không dấu
        [InlineData("hành lang 1,2 m", "1,2 m")]                             // không nói thông số
        [InlineData("vẽ hành lang rộng 1200", "1200")]                       // không đơn vị: mm
        [InlineData("vẽ hành lang rộng 1,2 m được không?", "1,2 m")]
        [InlineData("chèn cửa rộng 700 vào tường", "700")]
        [InlineData("vẽ 1 lối thoát nạn", "1")]
        [InlineData("vẽ bậc thang rộng 350", "350")]
        [InlineData("ghi chú cao 2 ở góc phòng", "2")]
        [InlineData("ghi chú cao 200 ở góc phòng", "200")]                   // chiều cao trong bản vẽ 1:100 = 2 mm giấy
        public void ClearContradictionsAreFound(string text, string requested)
        {
            var c = Assert.Single(F(text));
            Assert.Equal(requested, c.Requested);
            Assert.Equal("rule", c.Kind);
            Assert.Contains("PCCC", c.Source);
            Assert.Contains("QCVN06.pdf · Điều 3", c.Source);
        }

        [Theory]
        [InlineData("vẽ hành lang")]                                          // không nói số: vẽ theo quy tắc, không hỏi
        [InlineData("vẽ hành lang rộng 1,4 m")]
        [InlineData("vẽ hành lang rộng 1,8m dài 1m")]                         // số của thông số khác
        [InlineData("vẽ hành lang rộng tối thiểu 1,2 m")]                    // 1,4 m thỏa cả hai
        [InlineData("hành lang rộng 1,2 m có đạt không?")]                   // câu hỏi, không nhờ vẽ
        [InlineData("kiểm tra hành lang đã vẽ rộng 1,2 m")]
        [InlineData("vẽ phòng 4x6m, tường 220")]
        [InlineData("vẽ mặt bằng tỷ lệ 1:50")]
        [InlineData("vẽ chiều rộng của phòng rộng 0,5 m")]                   // "của" không phải "cửa"
        [InlineData("vẽ hành lang, phòng khách rộng 1,2 m")]
        [InlineData("ghi tên phòng 101")]
        [InlineData("vẽ 2 lối thoát nạn")]
        [InlineData("vẽ hành lang cao độ 1,2 m")]
        [InlineData("")]
        public void NoFalseAlarm(string text) => Assert.Empty(F(text));

        [Fact]
        public void DisabledAndNoteRulesNeverAsk()
        {
            var off = R("hành lang", "chiều rộng", ">=", 1.4); off.Enabled = false;
            var note = R("hành lang", "chiều rộng", ">=", 1.4); note.Kind = "note";
            Assert.Empty(RequestConflicts.Find("vẽ hành lang rộng 1,2 m", "x", new[] { off, note }, null, 100));
        }

        private static DrawingStandard Base()
        {
            var s = new DrawingStandard { DimTextMm = 3 };
            s.Texts.Add(new TextStandard { Label = "Ghi chú", PaperMm = 3.5 });
            s.Layers["KT-TUONG"] = new LayerStandard { Name = "KT-TUONG", Content = "tường / vách", Color = 1 };
            s.Sources.Add("chuẩn dự án");
            return s;
        }

        [Fact]
        public void BaseDrawingStandardIsAskedToo()
        {
            var c = Assert.Single(F("ghi chú cao 2,5 mm cạnh cửa", Base()));
            Assert.Equal("base", c.Kind);
            Assert.Equal(2.5, c.PaperMm);
            Assert.Contains("3,5 mm", c.Required);
            Assert.Empty(F("ghi chú cao 3,5", Base()));
            Assert.Empty(F("ghi chú cao 350", Base()));                       // 1:100
            Assert.Empty(F("ghi kích thước 3000 cho tường", Base()));

            var l = Assert.Single(F("vẽ tường 220 trên layer A-WALL", Base()));
            Assert.Equal(("base", "A-WALL", "KT-TUONG"), (l.Kind, l.Layer, l.Required));
            Assert.Empty(F("vẽ tường trên layer kt-tuong", Base()));
            Assert.Empty(F("vẽ cột trên layer A-COL", Base()));               // bản vẽ gốc không nói về cột
            // trái cả quy tắc lẫn bản vẽ gốc: chỉ hỏi theo quy tắc
            Assert.Equal("rule", Assert.Single(F("ghi chú cao 2", Base())).Kind);
        }

        private static DrawingStandard Skill()
        {
            var s = new DrawingStandard { DimTextMm = 2.5, GapMm = 10 };
            s.Texts.Add(new TextStandard { Label = "Ghi chú", PaperMm = 2.5 });
            s.Texts.Add(new TextStandard { Label = "Tiêu đề", PaperMm = 5 });
            s.Layers["KT-TUONG"] = new LayerStandard { Name = "KT-TUONG", Content = "tường", Color = 7, Lineweight = 0.5 };
            s.Layers["A-DOOR"] = new LayerStandard { Name = "A-DOOR", Content = "cửa" };
            return s;
        }

        private static double Text(DrawingStandard s, string label) => s.Texts.Single(t => t.Label == label).PaperMm;

        [Fact]
        public void OrderIsRulesThenBaseThenChatThenSkill()
        {
            var std = ProjectStandard.Effective(Skill(), Base(), null, null);
            Assert.Equal(3.5, Text(std, "Ghi chú"));                          // bản vẽ gốc thắng skill
            Assert.Equal(350, std.DefaultTextHeight(100));
            Assert.False(std.TextHeightOk(250, 100));
            Assert.Equal(5, Text(std, "Tiêu đề"));                            // skill lấp chỗ thiếu
            Assert.Equal((1, 0.5), (std.Layers["KT-TUONG"].Color, std.Layers["KT-TUONG"].Lineweight));
            Assert.True(std.Layers.ContainsKey("A-DOOR"));
            Assert.Equal((3.0, 10.0), (std.DimTextMm, std.GapMm));

            var chat = new StandardOverrides();
            chat.Texts.Add(new TextStandard { Label = "Ghi chú", PaperMm = 2 });
            chat.Texts.Add(new TextStandard { Label = "Tiêu đề", PaperMm = 7 });
            std = ProjectStandard.Effective(Skill(), Base(), chat, null);
            Assert.Equal(3.5, Text(std, "Ghi chú"));                          // câu chat không tự đè bản vẽ gốc
            Assert.Equal(7, Text(std, "Tiêu đề"));                            // nhưng thắng skill

            std = ProjectStandard.Effective(Skill(), Base(), chat, new[] { R("Chữ ghi chú", "chiều cao chữ", ">=", 4, "mm") });
            Assert.Equal(4, Text(std, "Ghi chú"));                            // quy tắc thắng tất cả
            Assert.Null(ProjectStandard.Effective(null, null, null, null));
        }

        [Fact]
        public void ChosenDeviationIsAcceptedBySelfCheckOnlyWhenPassed()
        {
            var dev = F("ghi chú cao 2,5", Base()).Concat(F("vẽ tường trên layer A-WALL", Base())).ToList();
            var std = ProjectStandard.Effective(Skill(), Base(), null, null, dev);
            Assert.True(std.TextHeightOk(250, 100));
            Assert.True(std.TextHeightOk(350, 100));
            Assert.Equal(350, std.DefaultTextHeight(100));                     // chữ không ghi cỡ vẫn theo bản vẽ gốc
            Assert.True(std.Layers.ContainsKey("A-WALL"));
            Assert.False(ProjectStandard.Effective(Skill(), Base(), null, null).TextHeightOk(250, 100));
        }

        [Fact]
        public void GeneralDrawingRequestStillCarriesTheMeasurableRules()
        {
            var set = new RuleSet { Id = "a", Name = "PCCC" };
            set.Rules.AddRange(Rules);
            set.Rules.Add(new Rule { Object = "vật liệu", Param = "", Kind = "note" });
            Assert.Equal(5, RuleLogic.ForMessage(set, "vẽ mặt bằng tầng 1", out var others).Count);
            Assert.Equal(new[] { "vật liệu" }, others.ToArray());
            Assert.Equal("hành lang thoát nạn", RuleLogic.ForMessage(set, "vẽ hành lang", out others).First().Object);
            Assert.Empty(others);
            Assert.Empty(RuleLogic.ForMessage(set, "xin chào", out _));
            Assert.Empty(RuleLogic.ForMessage(set, "đo diện tích mặt bằng", out _));
        }

        [Fact]
        public void PromptTableIsCompactAndClean()
        {
            string p = ProjectStandard.ForPrompt(Base());
            Assert.Contains("- layer KT-TUONG: tường / vách · màu 1", p);
            Assert.Contains("- chữ Ghi chú: 3.5 mm trên giấy", p);
            Assert.Null(ProjectStandard.ForPrompt(null));
            var big = new DrawingStandard();
            for (int i = 0; i < 200; i++) big.Layers["L" + i] = new LayerStandard { Name = "L" + i, Content = "lớp số " + i };
            Assert.True(ProjectStandard.ForPrompt(big, 500).Length < 540);
        }
    }
}
