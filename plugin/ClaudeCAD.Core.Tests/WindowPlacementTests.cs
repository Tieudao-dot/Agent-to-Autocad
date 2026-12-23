using System;
using System.IO;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-9: cửa sổ lớn nhớ chỗ cũ, không bao giờ mở ra ngoài màn hình.</summary>
    public class WindowPlacementTests : IDisposable
    {
        private readonly string _old = WindowPlacement.StoreFile;
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "ccad-win-" + Guid.NewGuid().ToString("N"));
        public WindowPlacementTests() { WindowPlacement.StoreFile = Path.Combine(_dir, "windows.json"); }
        public void Dispose() { WindowPlacement.StoreFile = _old; try { Directory.Delete(_dir, true); } catch (IOException) { } }

        [Fact]
        public void RoundTrip_PerKey_AndBrokenFile()
        {
            Assert.Null(WindowPlacement.Load("card"));
            new WindowPlacement { Left = -500, Top = 20, Width = 900, Height = 600, Zoom = 1.3, Maximized = true }.Save("card");
            new WindowPlacement { Width = 700, Height = 500 }.Save("answer");
            var p = WindowPlacement.Load("card");
            Assert.Equal((-500, 20, 900, 600, 1.3, true), (p.Left, p.Top, p.Width, p.Height, p.Zoom, p.Maximized));
            Assert.Equal(700, WindowPlacement.Load("answer").Width);
            File.WriteAllText(WindowPlacement.StoreFile, "{hỏng");
            Assert.Null(WindowPlacement.Load("card"));
            new WindowPlacement { Width = 800, Height = 500 }.Save("card");
            Assert.Equal(800, WindowPlacement.Load("card").Width);
        }

        [Fact]
        public void Fit_BringsBackOntoTheScreen()
        {
            var p = new WindowPlacement { Left = 3000, Top = -400, Width = 2500, Height = 500, Zoom = 9 }.Fit(0, 0, 1920, 1080);
            Assert.Equal((0, 0, 1920, 500, WindowPlacement.MaxZoom), (p.Left, p.Top, p.Width, p.Height, p.Zoom));
            var left = new WindowPlacement { Left = -1500, Top = 100, Width = 800, Height = 500 }.Fit(-1920, 0, 3840, 1080);   // màn hình phụ bên trái
            Assert.Equal(-1500, left.Left);
        }

        [Theory]
        [InlineData(300, true, 1920, 1040, 560, 300, false)]     // ngắn: gọn đúng nội dung
        [InlineData(150, false, 1920, 1040, 560, 260, false)]    // không nhỏ hơn mức tối thiểu
        [InlineData(1500, true, 1920, 1040, 860, 832, true)]     // dài: rộng ra, cao 80 % màn hình
        [InlineData(700, true, 1920, 1040, 860, 467, true)]      // rộng ra là đủ chỗ: không cao thừa
        [InlineData(700, false, 1920, 1040, 560, 700, false)]    // nhiều lựa chọn, không có phần giải thích: chỉ cao thêm
        [InlineData(1500, true, 1366, 728, 860, 583, true)]
        [InlineData(1500, true, 700, 500, 676, 400, true)]       // màn hình bé / phóng chữ Windows lớn: không tràn
        public void SizeFor_FollowsTheContent_NeverLeavesTheScreen(double narrow, bool top, double sw, double sh, double w, double h, bool isLong)
        {
            var r = WindowPlacement.SizeFor(narrow, x => narrow * 560 / x + 11, top, sw, sh);
            Assert.Equal((w, isLong), (r.width, r.isLong));
            Assert.InRange(r.height, h - 1, h + 1);
        }

        [Fact]
        public void AutoSizeAndSplit_AreRemembered()
        {
            new WindowPlacement { Width = 860, Height = 700, Auto = true, Split = 0.3 }.Save("ask-long");
            var p = WindowPlacement.Load("ask-long").Fit(0, 0, 1920, 1080);
            Assert.Equal((true, 0.3), (p.Auto, p.Split));
            new WindowPlacement { Width = 860, Height = 700 }.Save("ask-long");
            Assert.Equal((false, 0.0), (WindowPlacement.Load("ask-long").Auto, WindowPlacement.Load("ask-long").Split));
        }
    }
}
