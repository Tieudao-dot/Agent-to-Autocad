using System;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    public class TabWorkTests
    {
        [Fact]
        public void SaysWhatTheTabIsDoing_MostUrgentMarkFirst()
        {
            Assert.Equal((null, "", false), new TabWork().Describe());
            Assert.Equal(("⏳", "đang chạy", false), new TabWork { Running = true, Ran = TimeSpan.FromSeconds(50) }.Describe());
            Assert.Equal(("⏳", "đang chạy 3 phút · 1 tin đang chờ", false), new TabWork { Running = true, Ran = TimeSpan.FromSeconds(200), Waiting = 1 }.Describe());
            Assert.Equal(("🔔", "cần cậu mở file ra để làm tiếp", true), new TabWork { Running = true, NeedsFront = true }.Describe());
            Assert.Equal(("⏸", "chờ cậu trả lời · 2 tin đang chờ, sau luồng 1", true), new TabWork { Asks = true, Waiting = 2, After = "sau luồng 1" }.Describe());
        }
    }
}
