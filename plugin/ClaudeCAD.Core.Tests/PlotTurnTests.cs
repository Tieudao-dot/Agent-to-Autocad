using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    public class PlotTurnTests
    {
        [Theory]
        // asked landscape on a media that is already landscape: not turned again (FB-1)
        [InlineData(true, 420, 297, 0, 420, 297, 0)]
        [InlineData(true, 297, 420, 0, 297, 420, 90)]
        [InlineData(false, 420, 297, 0, 420, 297, 90)]
        [InlineData(false, 297, 420, 0, 297, 420, 0)]
        // not asked: the page comes out as the sheet lies
        [InlineData(null, 420, 297, 0, 420, 297, 0)]
        [InlineData(null, 297, 420, 90, 420, 297, 0)]
        [InlineData(null, 297, 420, 270, 297, 420, 270)]
        [InlineData(null, 420, 297, 90, 420, 297, 90)]
        [InlineData(null, 420, 297, 180, 420, 297, 180)]
        [InlineData(null, 420, 297, 0, 297, 420, 90)]
        public void Turn_of_the_pdf_page(bool? landscape, double sheetW, double sheetH, int sheetTurn, double mediaW, double mediaH, int expected) =>
            Assert.Equal(expected, SheetRules.PlotTurn(landscape, sheetW, sheetH, sheetTurn, mediaW, mediaH));
    }
}
