using System.Collections.Generic;
using System.IO;
using System;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>T4 of docs/ke-hoach-giam-token-dot-4.md: shorter reading results that still carry what the skills and the self-check use.</summary>
    public class ResultCompactionTests
    {
        [Fact]
        public void EntitySummariesAreRoundedButKeepTheirFields()
        {
            var line = new Dictionary<string, object>
            {
                ["handle"] = "2F4A", ["type"] = "LINE", ["layer"] = "A-WALL",
                ["start"] = new List<object> { 1234.567891, 5678.912345 }, ["end"] = new List<object> { 4834.56, 5678.91 }, ["length"] = 3600.000004,
            };
            ResultCompaction.RoundSummary(line);
            Assert.Equal(new List<object> { 1234.6, 5678.9 }, line["start"]);
            Assert.Equal(3600.0, line["length"]);
            Assert.Equal("2F4A", line["handle"]);
            var pl = new Dictionary<string, object> { ["vertices"] = 4, ["closed"] = true, ["area"] = 15120000.37, ["first"] = new List<object> { 0.04, 0.06 } };
            ResultCompaction.RoundSummary(pl);
            Assert.Equal(4, pl["vertices"]);
            Assert.Equal(true, pl["closed"]);
            Assert.Equal(15120000.0, pl["area"]);
            Assert.Equal(new List<object> { 0.0, 0.1 }, pl["first"]);
            var xl = new Dictionary<string, object> { ["direction"] = new List<object> { 0.70710678, 0.70710678 }, ["scale"] = new List<object> { 1.25, 1.25, 1.0 } };
            ResultCompaction.RoundSummary(xl);
            Assert.Equal(new List<object> { 0.7071, 0.7071 }, xl["direction"]);
        }

        [Fact]
        public void ACutListSaysHowManyAreLeftAndHowToGetThem()
        {
            var n = ResultCompaction.MoreNote(50, 340, 0);
            Assert.Contains("Only 50 of 340 returned (290 more)", n);
            Assert.Contains("offset=50", n);
            Assert.Contains("offset=100", ResultCompaction.MoreNote(50, 340, 50));
        }

        [Fact]
        public void LayersKeepOnlyWhatIsNotDefault()
        {
            var plain = ResultCompaction.Layer(new Dictionary<string, object>
            {
                ["name"] = "A-WALL", ["color"] = 7, ["linetype"] = "Continuous", ["lineweight"] = "default",
                ["on"] = true, ["frozen"] = false, ["locked"] = false, ["plottable"] = true, ["current"] = false,
            });
            Assert.Equal(new[] { "color", "name" }, plain.Keys.OrderBy(k => k).ToArray());
            // what the audit skill looks for stays: off, frozen, locked, not plotted, current, other linetype / lineweight
            var odd = ResultCompaction.Layer(new Dictionary<string, object>
            {
                ["name"] = "Defpoints-1", ["color"] = 8, ["linetype"] = "DASHED", ["lineweight"] = 0.25,
                ["on"] = false, ["frozen"] = true, ["locked"] = true, ["plottable"] = false, ["current"] = true,
            });
            Assert.Equal(9, odd.Count);
            Assert.Contains("not frozen", ResultCompaction.LayerDefaults);
        }

        [Fact]
        public void ByLayerTablesListTheLargestThirtyAndSumTheRest()
        {
            var counts = Enumerable.Range(0, 142).ToDictionary(i => $"L{i:000}", i => 1000 - i);
            counts["EMPTY-ISH"] = 1;
            var top = ResultCompaction.Top(counts, out var more, "Call count_entities with all_layers: true for every layer.");
            Assert.Equal(30, top.Count);
            Assert.Equal(1000, top["L000"]);
            Assert.False(top.ContainsKey("EMPTY-ISH"));
            Assert.Equal(113, more["layers"]);
            Assert.Equal(counts.Values.Sum() - top.Values.Cast<int>().Sum(), more["entities"]);
            Assert.Contains("30 of 143 layers", (string)more["note"]);
            Assert.Contains("all_layers: true", (string)more["note"]);
            ResultCompaction.Top(new Dictionary<string, int> { ["A"] = 3 }, out var none, "");
            Assert.Null(none);
        }

        [Fact]
        public void BlocksKeepWhatTheAuditUsesAndCutLongTagsAndDescriptions()
        {
            var b = ResultCompaction.Block(new Dictionary<string, object>
            {
                ["name"] = "KH-DEN", ["entities"] = 12000, ["references"] = 0,
                ["attribute_tags"] = Enumerable.Range(1, 20).Select(i => (object)$"TAG{i}").ToList(),
                ["dynamic"] = true, ["description"] = new string('x', 300),
            });
            Assert.Equal(12000, b["entities"]);   // heavy blocks (> 10 000 objects)
            Assert.Equal(0, b["references"]);     // unused blocks
            Assert.Equal(20, b["attribute_count"]);
            Assert.Equal(8, ((List<object>)b["attribute_tags"]).Count);
            Assert.Equal(80, ((string)b["description"]).Length);
            Assert.Equal(true, b["dynamic"]);
            var few = ResultCompaction.Block(new Dictionary<string, object> { ["name"] = "A", ["attribute_tags"] = new List<object> { "SO", "TEN" } });
            Assert.False(few.ContainsKey("attribute_count")); // the list is complete: no count needed
            Assert.Equal(2, ((List<object>)few["attribute_tags"]).Count);
        }

        [Fact]
        public void TheAuditSkillAsksForEveryLayerWhereItNeedsThem()
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, "skills", "kiem-tra-cau-truc-ban-ve", "SKILL.md"))) d = d.Parent;
            Assert.NotNull(d);
            var md = File.ReadAllText(Path.Combine(d.FullName, "skills", "kiem-tra-cau-truc-ban-ve", "SKILL.md"));
            Assert.Contains("all_layers", md);
        }
    }
}
