using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    public class SelfTestNotRunTests
    {
        [Fact]
        public void No_claude_session_before_the_first_message_is_not_an_error()
        {
            var v = SelfTestRules.CheckSession("sidecar sẵn sàng");
            Assert.False(v.Ok);
            Assert.True(SelfTestRules.IsNotRun(v.Detail));
            Assert.True(SelfTestRules.CheckSession("model · tài khoản").Ok);
        }

        [Fact]
        public void Interface_checks_are_not_judged_while_autocad_is_starting()
        {
            var bad = new SelfTestRules.Verdict(false, "icon chưa được gắn");
            Assert.True(SelfTestRules.IsNotRun(SelfTestRules.WhenSettled(bad, 12).Detail));
            Assert.Contains("icon chưa được gắn", SelfTestRules.WhenSettled(bad, 12).Detail);
            Assert.False(SelfTestRules.IsNotRun(SelfTestRules.WhenSettled(bad, 600).Detail));   // đã mở lâu: lỗi thật
            Assert.True(SelfTestRules.WhenSettled(new SelfTestRules.Verdict(true, "ok"), 12).Ok);
        }
    }
}
