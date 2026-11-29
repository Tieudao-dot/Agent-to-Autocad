using System;
using System.Collections.Generic;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    public class WallGridRulesTests
    {
        private static double[] P(double x, double y) => new[] { x, y };

        private static WallPath Run(double t, bool closed, params double[] xy)
        {
            var r = new WallPath { Thickness = t, Closed = closed };
            for (int i = 0; i < xy.Length; i += 2) r.Points.Add(P(xy[i], xy[i + 1]));
            return r;
        }

        private static bool Has(List<double[]> poly, double x, double y) => poly.Any(p => Math.Abs(p[0] - x) < 1e-6 && Math.Abs(p[1] - y) < 1e-6);

        [Fact]
        public void StraightWallIsARectangleAroundTheCentreLine()
        {
            var o = WallGridRules.Outline(Run(220, false, 0, 0, 4000, 0));
            Assert.Null(o.Inner);
            Assert.Equal(4, o.Outer.Count);
            Assert.True(Has(o.Outer, 0, 110) && Has(o.Outer, 4000, 110) && Has(o.Outer, 4000, -110) && Has(o.Outer, 0, -110));
            Assert.Equal(4000 * 220, Math.Abs(WallGridRules.Area(o.Outer)), 6);
        }

        [Fact]
        public void LCornerIsMitred()
        {
            var o = WallGridRules.Outline(Run(220, false, 0, 0, 4000, 0, 4000, 3000));
            // outer corner at (4110, -110), inner at (3890, 110)
            Assert.True(Has(o.Outer, 4110, -110), "outer corner");
            Assert.True(Has(o.Outer, 3890, 110), "inner corner");
        }

        [Fact]
        public void ClosedRoomHasAnOuterAndAnInnerRing()
        {
            var o = WallGridRules.Outline(Run(220, true, 0, 0, 4000, 0, 4000, 6000, 0, 6000));
            Assert.NotNull(o.Inner);
            Assert.Equal(4220.0 * 6220, Math.Abs(WallGridRules.Area(o.Outer)), 3);
            Assert.Equal(3780.0 * 5780, Math.Abs(WallGridRules.Area(o.Inner)), 3);
        }

        [Fact]
        public void JustifyPutsTheWallOnOneSide()
        {
            var left = WallGridRules.Outline(Run(200, false, 0, 0, 1000, 0), "left");
            Assert.True(Has(left.Outer, 0, 200) && Has(left.Outer, 0, 0));
            var right = WallGridRules.Outline(Run(200, false, 0, 0, 1000, 0), "right");
            Assert.True(Has(right.Outer, 0, -200) && Has(right.Outer, 0, 0));
            Assert.Throws<ToolException>(() => WallGridRules.Outline(Run(200, false, 0, 0, 1000, 0), "middle"));
        }

        [Fact]
        public void RunsMeetingEndToEndAreChainedSoTheirCornerIsMitred()
        {
            var chained = WallGridRules.Chain(new[] { Run(220, false, 0, 0, 4000, 0), Run(220, false, 4000, 3000, 4000, 0) });
            var run = Assert.Single(chained);
            Assert.Equal(3, run.Points.Count);
            Assert.True(Has(WallGridRules.Outline(run).Outer, 4110, -110));
        }

        [Fact]
        public void FourRunsOfARoomBecomeOneClosedRun()
        {
            var chained = WallGridRules.Chain(new[]
            {
                Run(220, false, 0, 0, 4000, 0), Run(220, false, 4000, 0, 4000, 3000),
                Run(220, false, 4000, 3000, 0, 3000), Run(220, false, 0, 3000, 0, 0),
            });
            var run = Assert.Single(chained);
            Assert.True(run.Closed);
            Assert.Equal(4, run.Points.Count);
        }

        [Fact]
        public void TJunctionIsNotChained()
        {
            // a third run starting where two meet: three ends at one point → left to the region union
            var chained = WallGridRules.Chain(new[] { Run(220, false, 0, 0, 2000, 0), Run(220, false, 2000, 0, 4000, 0), Run(220, false, 2000, 0, 2000, 3000) });
            Assert.Equal(3, chained.Count);
            // different thickness is not chained either
            Assert.Equal(2, WallGridRules.Chain(new[] { Run(220, false, 0, 0, 2000, 0), Run(110, false, 2000, 0, 2000, 2000) }).Count);
        }

        [Fact]
        public void LoopsComeBackFromSegments()
        {
            var segs = new List<(double[], double[])>
            {
                (P(0, 0), P(2000, 0)), (P(2000, 0), P(4000, 0)), (P(4000, 3000), P(4000, 0)), (P(4000, 3000), P(0, 3000)), (P(0, 3000), P(0, 0)),
            };
            var loops = WallGridRules.Loops(segs);
            var loop = Assert.Single(loops);
            Assert.Equal(4, loop.Count); // the collinear split at (2000, 0) is merged
            Assert.Null(WallGridRules.Loops(new List<(double[], double[])> { (P(0, 0), P(1, 0)) }));
        }

        [Fact]
        public void GridLabelsSkipIAndO()
        {
            Assert.Equal(new[] { "1", "2", "3" }, WallGridRules.Labels(3, false));
            var l = WallGridRules.Labels(26, true);
            Assert.DoesNotContain("I", l);
            Assert.DoesNotContain("O", l);
            Assert.Equal("H", l[7]);
            Assert.Equal("J", l[8]);
            Assert.Equal("AA", l[24]);
            Assert.Equal(new[] { "C", "D" }, WallGridRules.Labels(2, true, "C"));
            Assert.Throws<ToolException>(() => WallGridRules.Labels(2, true, "I"));
        }

        [Fact]
        public void GridAxesOverhangAndBubblesSitBeyond()
        {
            var axes = WallGridRules.Grid(P(0, 0), new[] { 4000.0, 4000 }, new[] { 6000.0 }, 1500, 800);
            Assert.Equal(5, axes.Count); // 3 vertical + 2 horizontal
            var a2 = axes[1];
            Assert.True(a2.Vertical);
            Assert.Equal("2", a2.Label);
            Assert.Equal(new[] { 4000.0, -1500 }, a2.Start);
            Assert.Equal(new[] { 4000.0, 7500 }, a2.End);
            Assert.Equal(new[] { 4000.0, -1900 }, Assert.Single(a2.Bubbles));
            var b = axes[4];
            Assert.Equal("B", b.Label);
            Assert.Equal(new[] { -1900.0, 6000 }, Assert.Single(b.Bubbles));
            Assert.Equal(2, WallGridRules.Grid(P(0, 0), new[] { 4000.0 }, new[] { 4000.0 }, 1500, 800, "both")[0].Bubbles.Count);
            Assert.Throws<ToolException>(() => WallGridRules.Grid(P(0, 0), new[] { 4000.0 }, new[] { 4000.0 }, 1500, 800, xLabels: new[] { "1" }));
        }
    }
}
