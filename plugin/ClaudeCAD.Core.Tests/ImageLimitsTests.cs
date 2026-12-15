using System;
using System.Collections.Generic;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Giới hạn ảnh (15/12/2026): 10 ảnh / tin, ≤ 7 MB / ảnh, ≤ 45 MB / tin, cả đoạn chat cảnh báo 60 chặn 90.</summary>
    public class ImageLimitsTests
    {
        private const long SevenMbChars = 9_333_336; // base64 của 7 000 000 byte

        [Fact]
        public void TenImagesAreAcceptedAndTheEleventhIsRefusedWithTheNewMessage()
        {
            long chars = 0;
            for (int i = 0; i < 10; i++)
            {
                Assert.Null(ImageLimits.CheckMessage(i, chars, 1_000_000));
                chars += 1_000_000;
            }
            Assert.Equal("Tối đa 10 ảnh mỗi tin nhắn.", ImageLimits.CheckMessage(10, chars, 1_000_000));
        }

        [Fact]
        public void MessageTotalIs45MbOfDataWhichIs60MillionBase64Chars()
        {
            Assert.Equal(60_000_000, ImageLimits.MaxBase64CharsPerMessage);
            Assert.Equal(SevenMbChars, ImageLimits.Base64Chars(ImageLimits.MaxBytesPerImage));
            // six 7 MB images = 42 MB fit, the seventh would be 49 MB: refused (count is still under 10)
            long chars = 0;
            for (int i = 0; i < 6; i++) { Assert.Null(ImageLimits.CheckMessage(i, chars, SevenMbChars)); chars += SevenMbChars; }
            Assert.NotNull(ImageLimits.CheckMessage(6, chars, SevenMbChars));
            // exactly at the limit still goes, one char more does not
            Assert.Null(ImageLimits.CheckMessage(1, 60_000_000 - 100, 100));
            Assert.NotNull(ImageLimits.CheckMessage(1, 60_000_000 - 100, 101));
        }

        [Fact]
        public void FullMessageStaysBelowTheIpcLineLimitOf64MiBChars()
        {
            // protocol.ts LineDecoder: 64 * 1024 * 1024 characters per line; the image data are 60M of them
            const long ipcLine = 64L * 1024 * 1024;
            Assert.True(ImageLimits.MaxBase64CharsPerMessage + 1_000_000 < ipcLine); // 1 MB headroom for the JSON around it
            Assert.Equal(4L * ((45_000_000 + 2) / 3), ImageLimits.MaxBase64CharsPerMessage);
        }

        [Fact]
        public void Base64CharsMatchTheRealEncoding()
        {
            foreach (int n in new[] { 0, 1, 2, 3, 4, 1000, 1001, 1002 })
                Assert.Equal(Convert.ToBase64String(new byte[n]).Length, ImageLimits.Base64Chars(n));
            Assert.Equal(6_999_999, ImageLimits.BytesOfBase64(ImageLimits.Base64Chars(6_999_999))); // multiple of 3: exact round trip
        }

        [Fact]
        public void ChatLevelsWarnAt60AndBlockAt90()
        {
            Assert.Equal(ChatImageLevel.Ok, ImageLimits.ChatLevel(59));
            Assert.Equal(ChatImageLevel.Warn, ImageLimits.ChatLevel(60));
            Assert.Equal(ChatImageLevel.Warn, ImageLimits.ChatLevel(89));
            Assert.Equal(ChatImageLevel.Block, ImageLimits.ChatLevel(90));
            Assert.Null(ImageLimits.ChatWarning(59));
            Assert.Contains("60 ảnh", ImageLimits.ChatWarning(60));
            Assert.Contains("Nén ngay", ImageLimits.ChatWarning(75));
            Assert.Contains("đủ 90 ảnh", ImageLimits.ChatWarning(90));
            Assert.DoesNotContain("token", ImageLimits.ChatWarning(60));
        }

        [Fact]
        public void ChatBlockRefusesTheImageThatWouldPass90AndSuggestsCompacting()
        {
            Assert.Null(ImageLimits.CheckChat(89, 1));   // the 90th is still accepted
            var msg = ImageLimits.CheckChat(90, 1);       // the 91st is refused
            Assert.NotNull(msg);
            Assert.Contains("Nén ngay", msg);
            Assert.Contains("90", msg);
            Assert.NotNull(ImageLimits.CheckChat(85, 6)); // 6 more at once would be 91
        }

        [Fact]
        public void CaptureViewAndFolderReadImagesCountButErrorsAndTextOnlyResultsDoNot()
        {
            Dictionary<string, object> R(bool ok, Dictionary<string, object> result) => new Dictionary<string, object> { ["ok"] = ok, ["result"] = result };
            Assert.True(ImageLimits.ResultHasImage(R(true, new Dictionary<string, object> { ["image_png_base64"] = "AAAA" }))); // capture_view
            Assert.True(ImageLimits.ResultHasImage(R(true, new Dictionary<string, object> { ["image_base64"] = "AAAA", ["image_media_type"] = "image/png" }))); // folder_read
            Assert.False(ImageLimits.ResultHasImage(R(true, new Dictionary<string, object> { ["text"] = "hello" })));  // folder_read of a text file
            Assert.False(ImageLimits.ResultHasImage(R(true, new Dictionary<string, object> { ["image_base64"] = "" })));
            Assert.False(ImageLimits.ResultHasImage(R(false, new Dictionary<string, object> { ["image_base64"] = "AAAA" })));
            Assert.False(ImageLimits.ResultHasImage(null));
        }

        [Fact]
        public void SmallPngIsKeptAsPng()
        {
            var png = new byte[ImageLimits.MaxBytesPerImage];
            int calls = 0;
            var data = ImageLimits.Fit(png, q => { calls++; return new byte[1]; }, out var mt);
            Assert.Same(png, data);
            Assert.Equal("image/png", mt);
            Assert.Equal(0, calls);
        }

        [Fact]
        public void BigPngTriesJpeg85FirstThenLowerQualitiesUntilItFits()
        {
            var png = new byte[ImageLimits.MaxBytesPerImage + 1];
            var asked = new List<int>();
            // JPEG is too big at 85 and 70, fits at 55
            var data = ImageLimits.Fit(png, q => { asked.Add(q); return new byte[q >= 70 ? ImageLimits.MaxBytesPerImage + 5 : 6_999_999]; }, out var mt);
            Assert.Equal("image/jpeg", mt);
            Assert.Equal(new[] { 85, 70, 55 }, asked.ToArray());
            Assert.Equal(6_999_999, data.Length);
        }

        [Fact]
        public void ThreeAndAHalfMegabyteImagesNoLongerNeedJpeg()
        {
            // before: PNG > 3.5 MB went to JPEG; now up to 7 MB stays PNG
            var png = new byte[5_000_000];
            ImageLimits.Fit(png, q => throw new InvalidOperationException("no JPEG expected"), out var mt);
            Assert.Equal("image/png", mt);
        }

        [Fact]
        public void ErrorOnlyWhenEvenTheLowestJpegQualityIsTooBig()
        {
            var png = new byte[ImageLimits.MaxBytesPerImage + 1];
            var asked = new List<int>();
            Assert.Throws<InvalidOperationException>(() => ImageLimits.Fit(png, q => { asked.Add(q); return new byte[ImageLimits.MaxBytesPerImage + 1]; }, out _));
            Assert.Equal(ImageLimits.JpegQualities, asked.ToArray());
            Assert.Equal(85, ImageLimits.JpegQualities[0]);
        }

        [Fact]
        public void LongSideStaysAt1568()
        {
            Assert.Equal(1568, ImageLimits.MaxSide);
        }

        [Fact]
        public void MessageNoteOnlyWhenTheCountOrTheDataLimitIsReached()
        {
            Assert.Null(ImageLimits.MessageNote(9, 10_000_000));
            Assert.Equal("Tin này đã đủ 10 ảnh (tối đa mỗi tin).", ImageLimits.MessageNote(10, 10_000_000));
            Assert.Null(ImageLimits.MessageNote(5, 53_999_999));                       // < 90% of 60M chars
            Assert.Equal("Ảnh của tin này đã khoảng 41/45 MB, sắp chạm giới hạn dung lượng mỗi tin.", ImageLimits.MessageNote(5, 54_000_000));
            Assert.Equal("Tin này đã đủ 10 ảnh và gần 45 MB dữ liệu ảnh (tối đa).", ImageLimits.MessageNote(10, 59_000_000));
            Assert.DoesNotContain("token", ImageLimits.MessageNote(10, 59_000_000));
        }

        [Fact]
        public void ChatImageTotalIsSavedWithTheChat()
        {
            var t = new ChatTranscript { DrawingKey = "k", ImageTotal = 42 };
            Assert.Equal(42, ChatTranscript.FromJson(t.ToJson()).ImageTotal);
            Assert.Equal(0, ChatTranscript.FromJson("{\"drawing_key\":\"k\"}").ImageTotal);
        }
    }
}
