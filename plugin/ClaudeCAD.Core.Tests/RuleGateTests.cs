using System.Collections.Generic;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-15 đợt 1: kiểm cả bản vẽ trước khi báo xong.</summary>
    public class RuleGateTests
    {
        private static Rule R(string id, string obj, string param, string op, double v, string unit, string layer, string source = "QCVN 06")
        {
            var r = new Rule { Id = id, Object = obj, Param = param, Op = op, Value = v, Unit = unit, Source = source };
            r.Layers.Add(layer);
            return r;
        }
        private static VShape Line(string h, double y, double len = 10000) => new VShape { Handle = h, Layer = "A-WALL", Type = "LINE", Pts = { new[] { 0.0, y }, new[] { len, y } }, Min = new[] { 0.0, y }, Max = new[] { len, y } };
        private static VShape Door(string h, double w) => new VShape { Handle = h, Layer = "A-DOOR", Type = "OTHER", Insert = new[] { 0.0, 0 }, Min = new[] { 0.0, 0 }, Max = new[] { w, w } };
        private static readonly Rule Corridor = R("1", "hành lang", "chiều rộng", ">=", 1400, "mm", "A-WALL"), DoorWidth = R("2", "cửa", "chiều rộng", ">=", 900, "mm", "A-DOOR"), DoorCount = R("3", "cửa thoát", "số lượng", ">=", 2, "cái", "A-DOOR");

        [Theory]
        [InlineData(1399, 1)]
        [InlineData(1400, 0)]
        [InlineData(1401, 0)]
        public void Corridor_NoTolerance(double width, int violations)
        {
            var rep = RuleCheck.Run(new[] { Line("A", 0), Line("B", width) }, new[] { Corridor });
            Assert.Equal(violations, rep.Violations.Count);
            if (violations > 0) Assert.Equal("Hành lang thông thủy 1399 mm, yêu cầu ≥ 1400 mm, thiếu 1 mm", rep.Violations[0].Message);
        }

        [Fact]
        public void DrawnInMetres_SameLimit()
        {
            var a = Line("A", 0, 10); var b = Line("B", 1.399, 10);
            Assert.Single(RuleCheck.Run(new[] { a, b }, new[] { Corridor }, 1000).Violations);
            Assert.Empty(RuleCheck.Run(new[] { a, Line("B", 1.4, 10) }, new[] { Corridor }, 1000).Violations);
        }

        [Fact]
        public void AreaJustUnder_ShowsTheDifference()
        {
            var room = new VShape { Handle = "P", Layer = "A-ROOM", Type = "POLY", Closed = true, Pts = { new[] { 0.0, 0 }, new[] { 4000.0, 0 }, new[] { 4000.0, 2499.999 }, new[] { 0.0, 2499.999 } }, Min = new[] { 0.0, 0 }, Max = new[] { 4000.0, 2500 } };
            var v = Assert.Single(RuleCheck.Run(new[] { room }, new[] { R("9", "phòng", "diện tích", ">=", 10, "m2", "A-ROOM") }).Violations);
            Assert.Contains("thiếu", v.Message);
            Assert.DoesNotContain("thiếu 0", v.Message);
        }

        [Fact]
        public void TurnOrOlder_CountFollowsTheLayer_EvenAfterErasing()
        {
            var rep = RuleCheck.Run(new[] { Line("A", 0), Line("B", 1200), Door("D", 800) }, new[] { Corridor, DoorWidth, DoorCount });
            Assert.Equal(3, rep.Violations.Count);
            var byId = rep.Violations.ToDictionary(v => v.Rule.Id);
            Assert.True(RuleGate.FromTurn(byId["1"], new HashSet<string> { "b" }, new List<string>()));
            Assert.False(RuleGate.FromTurn(byId["2"], new HashSet<string> { "B" }, new List<string> { "A-WALL" }));
            Assert.True(RuleGate.FromTurn(byId["3"], new HashSet<string>(), new List<string> { "a-door" }));   // vừa xóa một cửa
        }

        [Fact]
        public void KeptViolation_AskedAgainOnlyWhenItChanges()
        {
            RuleFinding One(double w) => RuleCheck.Run(new[] { Line("A", 0), Line("B", w) }, new[] { Corridor }).Violations.Single();
            Assert.Equal(RuleGate.Key(One(1200)), RuleGate.Key(One(1200)));
            Assert.NotEqual(RuleGate.Key(One(1200)), RuleGate.Key(One(1100)));
            var t = new ChatTranscript { DrawingKey = "a" };
            t.KeptViolations.Add(RuleGate.Key(One(1200)));
            Assert.Equal(t.KeptViolations, ChatTranscript.FromJson(t.ToJson()).KeptViolations);
        }

        [Fact]
        public void ForClaude_AsksToFixOnlyWhatTheUserApproved()
        {
            var rep = RuleCheck.Run(new[] { Line("A", 0), Line("B", 1200), Door("D", 800) }, new[] { Corridor, DoorWidth });
            var kept = new List<string> { RuleGate.Key(rep.Violations.Single(v => v.Rule.Id == "2")) };
            var d = RuleGate.ForClaude(rep, "PCCC", kept, null, new[] { "B" }, false);
            Assert.Equal((1, 0), ((int)d["violations_left"], (int)d["must_fix"]));
            Assert.Contains("Do NOT fix", (string)d["note"]);
            // đã đồng ý sửa hành lang; tường B được vẽ lại thành C mà vẫn hẹp
            var again = RuleCheck.Run(new[] { Line("A", 0), Line("C", 1300), Door("D", 800) }, new[] { Corridor, DoorWidth });
            var targets = rep.Violations.Where(v => v.Rule.Id == "1").ToList();
            d = RuleGate.ForClaude(again, "PCCC", null, targets, new[] { "C" }, true);
            Assert.Equal((2, 1), ((int)d["violations_left"], (int)d["must_fix"]));
            Assert.Single((List<object>)d["violations"]);
            Assert.False(RuleGate.ForClaude(RuleCheck.Run(new[] { Door("D", 900) }, new[] { DoorWidth }), "x", null, targets, new string[0], true).ContainsKey("note"));
        }

        [Fact]
        public void Marks_SurroundTheNarrowSpot_CloudBulgesOutward()
        {
            var shapes = new[] { Line("A", 0), Line("B", 1200), Door("D", 800) };
            var rep = RuleCheck.Run(shapes, new[] { Corridor, DoorWidth, R("4", "bình", "số lượng", ">=", 1, "cái", "KHONG-CO") });
            var marks = RuleGate.Marks(rep.Violations, shapes, 1, 100);
            Assert.Equal(2, marks.Count);                                   // đếm = 0: không có chỗ khoanh
            var gap = marks[0];
            Assert.InRange(gap.Cloud.Max(p => p[0]) - gap.Cloud.Min(p => p[0]), 1200, 3000);   // không khoanh cả tường 10 m
            double area = 0;
            for (int i = 0; i < gap.Cloud.Count; i++) { var u = gap.Cloud[i]; var v = gap.Cloud[(i + 1) % gap.Cloud.Count]; area += u[0] * v[1] - v[0] * u[1]; }
            Assert.True(area > 0 && gap.Bulge > 0);
            Assert.Equal(250, gap.TextHeight);
            Assert.EndsWith("· QCVN 06", gap.Text);
        }

        [Fact]
        public void UndoLedger_CountsMarksAsAnExtraStep()
        {
            var u = new UndoLedger();
            Assert.Equal(1, u.StepsFor(1));
            u.AddMark();                                                    // không có lượt nào: bỏ qua
            u.AddTurn(); u.AddMark(); u.AddTurn();
            Assert.Equal((2, 1, 3), (u.Turns, u.StepsFor(1), u.StepsFor(2)));
            u.Undone(); u.Undone();
            Assert.Equal((1, 1), (u.Turns, u.StepsFor(1)));                 // cậu tự gõ U: mới bỏ đánh dấu
            u.Undone(); u.Undone();
            Assert.Equal(0, u.Turns);
        }
    }
}
