using System.Collections.Generic;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-3 Q1–Q3: bộ quy tắc thắng skill, gợi ý layer theo bảng chuẩn, thẻ bản vẽ gốc báo lệch bộ quy tắc.</summary>
    public class RulePriorityTests
    {
        private static DrawingStandard Skill()
        {
            var s = new DrawingStandard { DimTextMm = 2.5 };
            s.Texts.Add(new TextStandard { Label = "Ghi chú", PaperMm = 2.5 });
            s.Texts.Add(new TextStandard { Label = "Tên phòng", PaperMm = 3.5 });
            s.Layers["A-DOOR"] = new LayerStandard { Name = "A-DOOR", Content = "cửa đi, cửa sổ" };
            s.Layers["A-WALL"] = new LayerStandard { Name = "A-WALL", Content = "tường" };
            s.Sources.Add("ve-kien-truc");
            return s;
        }

        private static Rule TextRule(string obj, string op, double v, double? v2 = null) =>
            new Rule { Object = obj, Param = "chiều cao chữ", Op = op, Value = v, Value2 = v2, Unit = "mm", Source = "TCVN 5571 · Điều 4" };

        [Fact]
        public void RuleWinsOverTheSkillForTheSameTextKind()
        {
            var conflicts = new List<string>();
            var std = RuleSkillConflicts.Apply(Skill(), new[] { TextRule("Chữ ghi chú", ">=", 3) }, conflicts);
            Assert.Equal(3, std.Texts.Single(t => t.Label == "Ghi chú").PaperMm);
            Assert.Equal(3.5, std.Texts.Single(t => t.Label == "Tên phòng").PaperMm);   // không liên quan: giữ
            Assert.Single(conflicts);
            Assert.Contains("\"Ghi chú\" 2,5 mm trên giấy → theo quy tắc 3 mm", conflicts[0]);
            Assert.Contains("ve-kien-truc", conflicts[0]);
            Assert.Contains("TCVN 5571", conflicts[0]);
            Assert.True(std.TextHeightOk(300, 100));                                   // Tự kiểm nhận 3 mm ở 1:100
            Assert.Equal(2.5, Skill().Texts[0].PaperMm);                               // không sửa chuẩn gốc
        }

        [Fact]
        public void NoConflictKeepsTheSameStandard()
        {
            var skill = Skill();
            var conflicts = new List<string>();
            Assert.Same(skill, RuleSkillConflicts.Apply(skill, new[] { TextRule("Chữ ghi chú", "<=", 3) }, conflicts));
            Assert.Same(skill, RuleSkillConflicts.Apply(skill, new[] { TextRule("Tên phòng", "between", 3, 4) }, conflicts));
            Assert.Same(skill, RuleSkillConflicts.Apply(skill, new[] { new Rule { Object = "cửa", Param = "chiều rộng", Value = 0.8 } }, conflicts));
            var off = TextRule("Chữ ghi chú", ">=", 3); off.Enabled = false;
            Assert.Same(skill, RuleSkillConflicts.Apply(skill, new[] { off }, conflicts));
            Assert.Empty(conflicts);
            Assert.Null(RuleSkillConflicts.Apply(null, new[] { TextRule("Ghi chú", ">=", 3) }));
        }

        [Fact]
        public void DimensionTextRuleChangesTheDimText()
        {
            var conflicts = new List<string>();
            var std = RuleSkillConflicts.Apply(Skill(), new[] { TextRule("Chữ kích thước", "=", 3) }, conflicts);
            Assert.Equal(3, std.DimTextMm);
            Assert.Contains("chữ kích thước 2,5 mm", conflicts.Single());
        }

        [Fact]
        public void LayerSuggestionsUseTheStandardTable()
        {
            var meanings = Skill().Layers.ToDictionary(kv => kv.Key, kv => kv.Value.Content);
            // bản vẽ chưa có layer cửa: vẫn gợi ý A-DOOR của bảng chuẩn
            Assert.Equal("A-DOOR", RuleLogic.SuggestLayers("cửa thoát nạn", new[] { "0", "Layer1" }, meanings).First());
            // layer có cả trong chuẩn và trong bản vẽ đứng trước layer chỉ khớp chữ
            var both = RuleLogic.SuggestLayers("cửa thoát nạn", new[] { "CUA-CU", "A-DOOR" }, meanings);
            Assert.Equal("A-DOOR", both.First());
            // không có bảng chuẩn: như cũ
            Assert.Empty(RuleLogic.SuggestLayers("cửa thoát nạn", new[] { "0", "Layer1" }));
        }

        [Fact]
        public void BaseDrawingCardReportsTextSizesAgainstTheRuleSet()
        {
            var p = new BaseStandardProposal { File = "HaTang.dwg", Scale = 200 };
            p.Texts.Add(new BaseText { Purpose = "Ghi chú", ModelHeight = 0.5, PaperMm = 2.5, Layers = "C-TEXT", Count = 4 });
            p.Texts.Add(new BaseText { Purpose = "Tên đường", ModelHeight = 0.7, PaperMm = 3.5, Layers = "C-ROAD-TXT", Count = 2 });
            var byLayer = TextRule("chữ trên tuyến", ">=", 4); byLayer.Layers.Add("C-ROAD-TXT");
            var diffs = ProjectStandard.RuleDifferences(p, new[] { TextRule("Chữ ghi chú", ">=", 3), byLayer, TextRule("Tiêu đề", ">=", 5) });
            Assert.Equal(2, diffs.Count);
            Assert.Contains(diffs, d => d.StartsWith("Lệch bộ quy tắc: chữ \"Ghi chú\" 2.5 mm") && d.Contains("≥ 3 mm"));
            Assert.Contains(diffs, d => d.Contains("\"Tên đường\" 3.5 mm") && d.Contains("≥ 4 mm"));
            Assert.Empty(ProjectStandard.RuleDifferences(p, null));
            Assert.Empty(ProjectStandard.RuleDifferences(p, new[] { TextRule("Chữ ghi chú", "<=", 3) }));
        }
    }
}
