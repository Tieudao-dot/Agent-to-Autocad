using System;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>
    /// Bài tự kiểm "Thư mục làm việc" (FolderSelfTest) cũng là một test lõi: chạy trọn trên máy build, mọi mục phải đạt.
    /// Cùng bài đó chạy trong AutoCAD bằng CLAUDECHATSELFTEST.
    /// </summary>
    [Collection("FolderGate")]
    public class FolderSelfTestTests : IDisposable
    {
        private readonly string _dir = FolderReaderTests.TestRoot("ccad-selftest-");
        private readonly string _oldStore = FolderIndex.StoreDirectory;

        public FolderSelfTestTests()
        {
            FolderIndex.ResetForTest();
            FolderIndex.StoreDirectory = _dir + "-idx";
            FolderGate.Set(false);
        }

        public void Dispose()
        {
            FolderGate.Set(false);
            FolderIndex.ResetForTest();
            FolderIndex.StoreDirectory = _oldStore;
            foreach (var d in new[] { _dir, _dir + "-idx" }) try { Directory.Delete(d, true); } catch (IOException) { }
        }

        [Fact]
        public void EveryStepPasses_GateIsRestored_NothingIsLeftBehind()
        {
            var steps = FolderSelfTest.Run(new FolderSelfTest.Options { WorkDir = _dir, MaySwitchGate = true });
            string report = FolderSelfTest.Format(steps);
            Assert.True(steps.All(s => s.Ok || s.Skipped), report);
            // chỉ một mục được phép "không chạy": mục thuộc tính ẩn của Windows, khi máy build không phải Windows
            Assert.DoesNotContain(steps, s => s.Skipped && (OperatingSystem.IsWindows() || !s.Name.Contains("Windows")));
            Assert.True(steps.Count >= 55, report);
            Assert.False(FolderGate.Enabled);
            Assert.False(Directory.Exists(_dir));
        }

        [Fact]
        public void GateOff_AndNotAllowedToSwitchIt_ToolStepsAreSkippedNotFailed()
        {
            var steps = FolderSelfTest.Run(new FolderSelfTest.Options { WorkDir = _dir, MaySwitchGate = false });
            string report = FolderSelfTest.Format(steps);
            Assert.DoesNotContain(steps, s => !s.Ok && !s.Skipped);
            Assert.Contains(steps, s => s.Skipped);
            Assert.Contains(steps, s => s.Ok && s.Name.StartsWith("Tính năng tắt"));   // máy tắt tính năng: chính điều đó được kiểm
            Assert.False(FolderGate.Enabled);
            Assert.Contains("mục không chạy", report);
        }

        [Fact]
        public void AFailingStep_IsReported_AndTheSampleFolderIsKept()
        {
            FolderReader.ExtraBlocked.Add(_dir);   // thư mục mẫu rơi vào vùng bị chặn: các bước đọc phải báo lỗi, không ném ra ngoài
            try
            {
                var steps = FolderSelfTest.Run(new FolderSelfTest.Options { WorkDir = _dir, MaySwitchGate = true });
                Assert.Contains(steps, s => !s.Ok && !s.Skipped);
                Assert.Contains("mục LỖI", FolderSelfTest.Format(steps));
                Assert.True(Directory.Exists(_dir));
                Assert.Contains(steps, s => s.Name.StartsWith("Dọn dẹp") && s.Detail.Contains(_dir));
            }
            finally { FolderReader.ExtraBlocked.Remove(_dir); }
        }
    }
}
