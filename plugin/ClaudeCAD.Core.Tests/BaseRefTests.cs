using System.Collections.Generic;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>"Bản vẽ gốc" G3: tham chiếu vào nền, đổi đơn vị, tên xref, kiểm OUT_OF_BASE.</summary>
    public class BaseRefTests
    {
        [Theory]
        [InlineData("HaTang|2F1A", "HaTang", "2F1A")]
        [InlineData("Ha Tang 2026|ab", "Ha Tang 2026", "AB")]
        [InlineData(" Nền-Khu A|0 ", "Nền-Khu A", "0")]
        public void TrySplit_Accepts(string s, string xref, string handle)
        {
            Assert.True(BaseRef.TrySplit(s, out var x, out var h));
            Assert.Equal(xref, x);
            Assert.Equal(handle, h);
        }

        [Theory]
        [InlineData("2F1A")]
        [InlineData("|2F1A")]
        [InlineData("HaTang|")]
        [InlineData("HaTang|XYZ")]
        [InlineData("a|b|2F")]
        [InlineData("C:\\x|2F")]
        [InlineData(null)]
        public void TrySplit_Rejects(string s) => Assert.False(BaseRef.TrySplit(s, out _, out _));

        [Fact]
        public void SnapReferencesAcceptBaseObjects()
        {
            Assert.True(SnapRules.IsObjectRef("HaTang|2F1A"));
            Assert.True(SnapRules.IsObjectRef("2F1A"));
            Assert.True(SnapRules.IsObjectRef("@3"));
            var r = SnapRules.Parse(new Dictionary<string, object> { ["snap"] = "end", ["of"] = "HaTang|2F1A" }, "draw_line.start");
            Assert.Equal("HaTang|2F1A", r.Of.Single());
            var ex = Assert.Throws<ToolException>(() => SnapRules.Parse(new Dictionary<string, object> { ["snap"] = "end", ["of"] = "Ha|Tang" }, "draw_line.start"));
            Assert.Contains("BASE|2F1A", ex.Message);
        }

        [Fact]
        public void UnitScale_MetersIntoMillimeters()
        {
            Assert.Equal(1000, BaseRef.UnitScale(6, 4, out var note));
            Assert.Contains("m", note);
            Assert.Equal(1, BaseRef.UnitScale(4, 4, out var same));
            Assert.Null(same);
            Assert.Equal(0.001, BaseRef.UnitScale(4, 6, out _), 12);
            Assert.Equal(1, BaseRef.UnitScale(0, 4, out var unknown));
            Assert.Contains("Không đổi đơn vị", unknown);
        }

        [Fact]
        public void XrefName_CleanAndUnique()
        {
            Assert.Equal("HaTang", BaseRef.XrefName("BanVe/HaTang.dwg", null));
            Assert.Equal("KT.v2", BaseRef.XrefName(@"D:\Du an\KT.v2.dwg", null));
            Assert.Equal("Ha_Tang_v2", BaseRef.XrefName("Ha|Tang;v2.dwg", null));
            var taken = new HashSet<string> { "HaTang", "HaTang-2" };
            Assert.Equal("HaTang-3", BaseRef.XrefName("HaTang.dwg", taken.Contains));
        }

        [Fact]
        public void OutsideAll_WithMargin()
        {
            var bases = new List<double[]> { new[] { 0.0, 0.0, 100.0, 50.0 } };
            Assert.False(BaseRef.OutsideAll(new[] { 10.0, 10.0 }, new[] { 20.0, 20.0 }, bases));      // bên trong
            Assert.False(BaseRef.OutsideAll(new[] { 99.0, 10.0 }, new[] { 120.0, 20.0 }, bases));     // chạm mép
            Assert.False(BaseRef.OutsideAll(new[] { 103.0, 10.0 }, new[] { 104.0, 20.0 }, bases));    // trong vùng nới 5 %
            Assert.True(BaseRef.OutsideAll(new[] { 200.0, 10.0 }, new[] { 210.0, 20.0 }, bases));
            Assert.False(BaseRef.OutsideAll(new[] { 200.0, 10.0 }, new[] { 210.0, 20.0 }, new List<double[]>()));
        }

        private static VShape Line(string h, double x1, double y1, double x2, double y2) => new VShape
        {
            Handle = h, Type = "LINE", Layer = "M-PIPE", OfTurn = true, IsNew = true, Pts = { new[] { x1, y1 }, new[] { x2, y2 } },
            Min = new[] { System.Math.Min(x1, x2), System.Math.Min(y1, y2) }, Max = new[] { System.Math.Max(x1, x2), System.Math.Max(y1, y2) },
        };

        [Fact]
        public void Verify_OutOfBase_OnlyWithBaseAndOnlyOutside()
        {
            var shapes = new List<VShape> { Line("A1", 10, 10, 90, 10), Line("A2", 500, 500, 600, 500) };
            var none = VerifyRules.Check(shapes, new VOptions());
            Assert.DoesNotContain(none.Issues, i => i.Code == "OUT_OF_BASE");
            var rep = VerifyRules.Check(shapes, new VOptions { BaseExtents = new List<double[]> { new[] { 0.0, 0.0, 100.0, 50.0 } } });
            var issue = Assert.Single(rep.Issues, i => i.Code == "OUT_OF_BASE");
            Assert.Equal("A2", issue.Handles.Single());
            Assert.Contains("ngoài phạm vi bản vẽ nền", issue.Message);
            Assert.Equal("ngoài phạm vi bản vẽ nền", VerifyRules.Label("OUT_OF_BASE"));
        }
    }
}
