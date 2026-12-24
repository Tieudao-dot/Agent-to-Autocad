using System;
using System.IO;
using ClaudeCAD.Plugin.Core;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Chỉ chạy trên Windows (CI): dùng bộ đọc PDF thật của Windows.</summary>
    public sealed class WindowsFactAttribute : FactAttribute
    {
        public WindowsFactAttribute() { if (!OperatingSystem.IsWindows()) Skip = "cần Windows"; }
    }

    /// <summary>Việc 3 và 12: trang PDF → ảnh.</summary>
    public class PdfRasterTests
    {
        private static string Sample()
        {
            var b = new PdfDocumentBuilder();
            for (int i = 0; i < 2; i++)
            {
                var page = b.AddPage(PageSize.A4, isPortrait: false);
                page.SetTextAndFillColor(200, 0, 0);
                page.DrawRectangle(new PdfPoint(10, 10), 100, 60, 1, true);   // ô đỏ ở góc dưới trái
            }
            var f = Path.Combine(Path.GetTempPath(), "raster test ấ-" + Guid.NewGuid().ToString("N") + ".pdf");
            File.WriteAllBytes(f, b.Build());
            return f;
        }

        private static (int w, int h) Size(byte[] png)
        {
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png[..4]);
            int At(int i) => (png[i] << 24) | (png[i + 1] << 16) | (png[i + 2] << 8) | png[i + 3];
            return (At(16), At(20));
        }

        [WindowsFact]
        public void Renders_WholePage_AndARegion()
        {
            var f = Sample();
            try
            {
                var r = PdfRaster.Render(f, new[] { new PdfShot { Page = 2, LongSide = 1000 }, new PdfShot { X = 0, Y = 0.5, W = 0.5, H = 0.5, LongSide = 800 }, new PdfShot { X = 0.5, Y = 0, W = 0.5, H = 0.5, LongSide = 800 } });
                Assert.Equal(2, r.Pages);
                var (w, h) = Size(r.Images[0]);
                Assert.Equal(1000, w);
                Assert.InRange(h, 700, 715);
                Assert.Equal(800, Size(r.Images[1]).w);
                // vùng có ô đỏ khác vùng trống
                Assert.NotEqual(r.Images[1].Length, r.Images[2].Length);
            }
            finally { File.Delete(f); }
        }

        [WindowsFact]
        public void BadPage_AndBadFile_AreExplained()
        {
            var f = Sample();
            try { Assert.Contains("không có trang", Assert.Throws<InvalidOperationException>(() => PdfRaster.Render(f, new[] { new PdfShot { Page = 9 } })).Message); }
            finally { File.Delete(f); }
            var bad = Path.GetTempFileName();
            File.WriteAllText(bad, "not a pdf");
            try { Assert.Contains("Không dựng được", Assert.Throws<InvalidOperationException>(() => PdfRaster.Render(bad, new[] { new PdfShot() })).Message); }
            finally { File.Delete(bad); }
        }

        [Fact]
        public void FitCentered()
        {
            Assert.Equal(new[] { 0.0, 0, 1, 1 }, PdfRaster.FitCentered(210, 148.5, 420, 297));
            var f = PdfRaster.FitCentered(100, 297, 420, 297);
            Assert.Equal(100 / 420.0, f[2], 6);
            Assert.Equal((1 - 100 / 420.0) / 2, f[0], 6);
        }

        [Fact]
        public void Explain()
        {
            Assert.Contains("mật khẩu", PdfRaster.Explain("ERROR;0x8007052B;x"));
            Assert.Contains("9 of 2", PdfRaster.Explain("ERROR;0x1;page 9 of 2"));
        }
    }
}
