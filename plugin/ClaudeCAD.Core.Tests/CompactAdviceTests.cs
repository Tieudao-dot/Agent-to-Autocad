using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Tự nén khi hội thoại vượt 600k token (FB-20), không bao giờ giữa lượt.</summary>
    public class CompactAdviceTests
    {
        [Fact]
        public void CompactsAfterATurnAboveTheThreshold_NeverDuringOne()
        {
            Assert.Equal(600_000, CompactAdvice.Threshold);
            Assert.False(CompactAdvice.TooLong(600_000, false)); // "vượt quá": strictly above
            Assert.True(CompactAdvice.TooLong(612_000, false));
            Assert.False(CompactAdvice.TooLong(650_000, true));
            Assert.True(CompactAdvice.TooLong(650_000, false));  // failed last time: tried again after the next turn
            Assert.False(CompactAdvice.TooLong(4_200, false));   // compacted
        }

        [Fact]
        public void TextsShowTheSizes()
        {
            Assert.Equal("Cuộc trò chuyện đã dài (~650k token), mỗi tin sẽ tốn nhiều hơn. Nén lại để tiết kiệm?", CompactAdvice.OfferText(650_400));
            Assert.Equal("Đã nén: 650k → 4k token", CompactAdvice.DoneText(650_000, 4_200));
            Assert.Equal("Đã nén: còn 900 token", CompactAdvice.DoneText(null, 900));
            Assert.Contains("Lịch sử chat giữ nguyên", CompactAdvice.FailText("CAD đang làm."));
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
