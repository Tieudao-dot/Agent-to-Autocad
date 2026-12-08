using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>"Nén ngay": the offer above 600k tokens, once per crossing, never during a turn.</summary>
    public class CompactAdviceTests
    {
        [Fact]
        public void OfferedOnceWhenTheConversationPassesTheThreshold()
        {
            Assert.Equal(600_000, CompactAdvice.Threshold);
            var a = new CompactAdvice();
            Assert.False(a.OnSize(450_000, false));
            Assert.False(a.OnSize(600_000, false)); // "vượt quá": strictly above
            Assert.True(a.OnSize(612_000, false));
            Assert.False(a.OnSize(640_000, false)); // next turns: no repeat
            Assert.False(a.OnSize(700_000, false));
        }

        [Fact]
        public void NeverDuringATurnButRightAfterIt()
        {
            var a = new CompactAdvice();
            Assert.False(a.OnSize(650_000, true));
            Assert.True(a.OnSize(650_000, false));
        }

        [Fact]
        public void AfterACompactionOrOnReopeningTheChatItIsOfferedAgain()
        {
            var a = new CompactAdvice();
            Assert.True(a.OnSize(650_000, false));
            Assert.False(a.OnSize(4_200, false)); // compacted
            Assert.False(a.OnSize(300_000, false));
            Assert.True(a.OnSize(610_000, false)); // grew past it again
            a.Reset(); // the chat is opened again: its earlier card is gone
            Assert.True(a.OnSize(620_000, false));
        }

        [Fact]
        public void TextsShowTheSizes()
        {
            Assert.Equal("Cuộc trò chuyện đã dài (~650k token), mỗi tin sẽ tốn nhiều hơn. Nén lại để tiết kiệm?", CompactAdvice.OfferText(650_400));
            Assert.Equal("Đã nén: 650k → 4k token", CompactAdvice.DoneText(650_000, 4_200));
            Assert.Equal("Đã nén: còn 900 token", CompactAdvice.DoneText(null, 900));
            Assert.Contains("Lịch sử chat giữ nguyên", CompactAdvice.FailText("Claude đang làm."));
        }

        [Fact]
        public void TheSizeIsSavedWithTheChat()
        {
            var t = new ChatTranscript { DrawingKey = "k", ContextTokens = 612_345 };
            Assert.Equal(612_345, ChatTranscript.FromJson(t.ToJson()).ContextTokens);
            Assert.Equal(0, ChatTranscript.FromJson("{\"drawing_key\":\"k\",\"entries\":[]}").ContextTokens);
        }
    }
}
