using System;
using System.Collections.Generic;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    public class EditRulesTests
    {
        private static double[] P(double x, double y) => new[] { x, y };

        private static void Near(double[] e, double[] a) =>
            Assert.True(Math.Abs(e[0] - a[0]) < 1e-6 && Math.Abs(e[1] - a[1]) < 1e-6, $"expected [{e[0]}, {e[1]}], got [{a[0]}, {a[1]}]");

        private static VShape Line(string h, double x1, double y1, double x2, double y2, string layer = "A-WALL") =>
            new VShape { Handle = h, Type = "LINE", Layer = layer, Pts = { P(x1, y1), P(x2, y2) } };

        [Fact]
        public void AlignWithOnePairOnlyMoves()
        {
            var t = EditRules.Align(P(0, 0), P(100, 50), null, null, false);
            Near(P(110, 60), t.Apply(P(10, 10)));
            Assert.Equal(0, t.Angle);
        }

        [Fact]
        public void AlignWithTwoPairsRotatesAndOptionallyScales()
        {
            var t = EditRules.Align(P(0, 0), P(1000, 0), P(100, 0), P(1000, 100), false);
            Near(P(1000, 100), t.Apply(P(100, 0)));
            Assert.Equal(Math.PI / 2, t.Angle, 9);
            var s = EditRules.Align(P(0, 0), P(0, 0), P(100, 0), P(200, 0), true);
            Assert.Equal(2, s.Scale, 9);
            Near(P(200, 0), s.Apply(P(100, 0)));
            Assert.Throws<ToolException>(() => EditRules.Align(P(0, 0), P(0, 0), P(0, 0), P(1, 1), false));
        }

        [Theory]
        [InlineData("delta", 500.0, 4500.0)]
        [InlineData("delta", -1000.0, 3000.0)]
        [InlineData("total", 2500.0, 2500.0)]
        [InlineData("percent", 50.0, 2000.0)]
        public void NewLengthModes(string mode, double value, double expected) =>
            Assert.Equal(expected, EditRules.NewLength(4000, mode, value), 9);

        [Fact]
        public void LengthCannotBecomeZeroOrNegative()
        {
            Assert.Throws<ToolException>(() => EditRules.NewLength(4000, "delta", -4000));
            Assert.Throws<ToolException>(() => EditRules.NewLength(4000, "sideways", 1));
        }

        [Fact]
        public void EndAtLengthKeepsTheDirection()
        {
            Near(P(0, 3000), EditRules.EndAtLength(P(0, 0), P(0, 2000), 3000));
            Near(P(300, 400), EditRules.EndAtLength(P(0, 0), P(600, 800), 500));
        }

        [Fact]
        public void StretchMovesOnlyPointsInsideTheWindow()
        {
            var pts = new List<double[]> { P(0, 0), P(4000, 0), P(4000, 3000), P(0, 3000) };
            Assert.Equal(new[] { 1, 2 }, EditRules.InsideIndices(pts, P(3500, -100), P(4500, 3500)));
        }

        [Fact]
        public void OverkillErasesDuplicatesAndZeroLength()
        {
            var shapes = new List<VShape> { Line("1", 0, 0, 1000, 0), Line("2", 1000, 0, 0, 0), Line("3", 5, 5, 5, 5), Line("4", 0, 500, 1000, 500) };
            var plan = EditRules.Overkill(shapes);
            Assert.Equal(new[] { "3", "2" }, plan.Erase);
            Assert.Empty(plan.Merges);
        }

        [Fact]
        public void OverkillMergesOverlappingCollinearLines()
        {
            var shapes = new List<VShape> { Line("1", 0, 0, 1000, 0), Line("2", 800, 0, 2500, 0), Line("3", 2400, 0, 3000, 0), Line("4", 4000, 0, 5000, 0) };
            var plan = EditRules.Overkill(shapes);
            var m = Assert.Single(plan.Merges);
            Assert.Equal("1", m.Keep);
            Near(P(0, 0), m.Start);
            Near(P(3000, 0), m.End);
            Assert.Equal(new[] { "2", "3" }, m.Erase.OrderBy(x => x));
            Assert.Equal(2, plan.Count);
        }

        [Fact]
        public void OverkillLeavesEndToEndParallelAndOtherLayerLinesAlone()
        {
            var shapes = new List<VShape>
            {
                Line("1", 0, 0, 1000, 0), Line("2", 1000, 0, 2000, 0), // end to end
                Line("3", 0, 200, 1000, 200),                          // parallel
                Line("4", 500, 0, 1500, 0, "A-DOOR"),                  // other layer
            };
            var plan = EditRules.Overkill(shapes);
            Assert.Equal(0, plan.Count);
        }

        [Fact]
        public void OverkillWorksOnSlantedLines()
        {
            var plan = EditRules.Overkill(new List<VShape> { Line("1", 0, 0, 1000, 1000), Line("2", 500, 500, 2000, 2000) });
            var m = Assert.Single(plan.Merges);
            Near(P(2000, 2000), m.End);
        }
    }
}
