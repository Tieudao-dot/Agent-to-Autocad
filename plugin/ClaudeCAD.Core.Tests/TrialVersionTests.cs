using System;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>
    /// Bộ cài thử 0.9.16.1 (nhánh claude/tim-kiem-bo-quy-tac): so bản chỉ theo 3 số đầu, nên 0.9.16 chính thức không kéo máy thử
    /// về, còn 0.9.17 vẫn được báo; máy chủ kích hoạt nhận "0.9.16" (ToString(3)).
    /// </summary>
    public class TrialVersionTests
    {
        [Fact]
        public void FourPartTrialVersionComparesAsItsFirstThree()
        {
            var trial = new Version(0, 9, 16, 1);
            Assert.False(UpdateLogic.IsNewer(trial, new Version(0, 9, 16)));   // bản chính thức cùng số: không báo cập nhật
            Assert.False(UpdateLogic.IsNewer(trial, new Version(0, 9, 15)));
            Assert.True(UpdateLogic.IsNewer(trial, new Version(0, 9, 17)));    // bản sau vẫn được báo
            Assert.False(UpdateLogic.IsNewer(new Version(0, 9, 16), trial));   // máy 0.9.16 không bị gợi ý lên bản thử
            Assert.Equal("0.9.16", trial.ToString(3));                         // số gửi máy chủ kích hoạt
            Assert.Equal("0.9.16.1", UpdateLogic.Normalize("0.9.16.1"));
        }
    }
}
