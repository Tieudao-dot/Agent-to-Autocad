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
    }
}
