using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    public class UserQuestionsTests
    {
        private static QuestionFlow Parse(string json) => QuestionFlow.Parse(JsonCodec.ParseObject("{\"q\":" + json + "}")["q"]);

        [Fact]
        public void OneAtATime_BackAndMessage()
        {
            var f = Parse("[{\"question\":\"Hành lang rộng?\",\"why\":\"chưa có số\",\"options\":[{\"label\":\"1,4 m\",\"detail\":\"QCVN 06\"},{\"label\":\"1,8 m\"}],\"handles\":[\"2A\"]},{\"question\":\"Tỷ lệ in?\"}]");
            Assert.Equal("Câu 1/2", f.Counter);
            Assert.Equal("QCVN 06", f.Current.Options[0].Detail);
            Assert.False(f.Answer("  "));
            Assert.True(f.Answer("1,4 m"));
            Assert.Equal("Câu 2/2", f.Counter);
            Assert.True(f.Back());
            Assert.True(f.Answer("1,6 m"));
            Assert.True(f.Answer("1:100"));
            Assert.True(f.Done);
            Assert.False(f.Answer("thừa"));
            Assert.Equal("• Hành lang rộng? → 1,6 m\n• Tỷ lệ in? → 1:100", f.Message());
        }

        [Fact]
        public void SingleQuestion_NoCounter_AndBadInput()
        {
            var f = Parse("[{\"question\":\"\"},{\"question\":\"Bên nào?\",\"options\":[{\"label\":\"Trái\"},{\"label\":\"Trái\"},{\"label\":\"\"},5]}]");
            Assert.Equal("", f.Counter);
            Assert.Single(f.Current.Options);
            f.Answer("Trái");
            Assert.Equal("Bên nào? → Trái", f.Message());
            Assert.Null(Parse("[]"));
            Assert.Null(QuestionFlow.Parse(null));
        }
    }
}
