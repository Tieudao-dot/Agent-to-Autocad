using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    public class TabTitleTests
    {
        [Theory]
        [InlineData("Mong.dwg", "⏳", "⏳ Mong.dwg")]
        [InlineData("⏳ Mong.dwg", "🔔", "🔔 Mong.dwg")]
        [InlineData("🔔 ⏳ Mong.dwg*", null, "Mong.dwg*")]
        [InlineData("Mong.dwg", null, "Mong.dwg")]
        [InlineData("⏳Mong.dwg", null, "⏳Mong.dwg")]   // tên do người dùng đặt, không phải dấu của plugin
        [InlineData(null, null, "")]
        public void Replaces_only_our_own_mark(string title, string mark, string want) => Assert.Equal(want, TabTitle.With(title, mark));
    }
}
