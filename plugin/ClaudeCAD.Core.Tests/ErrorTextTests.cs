using System;
using System.ComponentModel;
using System.IO;
using System.Net.Http;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-11: lỗi hiện cho người dùng luôn là tiếng Việt.</summary>
    public class ErrorTextTests
    {
        private sealed class Locked : IOException { public Locked() : base("The process cannot access the file because it is being used by another process.") { HResult = unchecked((int)0x80070020); } }

        [Fact]
        public void KnownWindowsErrors()
        {
            Assert.Contains("chương trình khác", ErrorText.Reason(new Locked()));
            Assert.Contains("không tìm thấy file", ErrorText.Reason(new FileNotFoundException("Could not find file")));
            Assert.Contains("không cho phép", ErrorText.Reason(new UnauthorizedAccessException("Access to the path is denied.")));
            Assert.Contains("chưa có chương trình", ErrorText.Reason(new Win32Exception(1155)));
            Assert.Contains("mạng", ErrorText.Reason(new AggregateException(new HttpRequestException("No such host is known."))));
            Assert.Equal("AutoCAD báo lỗi eLockViolation", ErrorText.Reason(new Exception("eLockViolation")));
        }

        [Fact]
        public void NeverEnglish_AndOwnSentencesKept()
        {
            foreach (var e in new Exception[] { new Exception("Object reference not set"), new InvalidOperationException("x"), new Win32Exception(87), new IOException("weird"), new FormatException("bad"), null })
                Assert.True(ErrorText.IsVietnamese(ErrorText.Reason(e)), e?.GetType().Name);
            Assert.Equal("Chưa chọn thư mục", ErrorText.Reason(new FolderException("Chưa chọn thư mục.")));
            Assert.Contains("không tìm thấy", ErrorText.Reason(new Exception("wrapped", new FileNotFoundException("no"))));
        }

        [Theory]
        [InlineData("LOCKED: Layer 'A' đang khóa nên không vẽ lên được.", "Layer 'A' đang khóa nên không vẽ lên được.")]
        [InlineData("INVALID_PARAMS: edit_geometry break: điểm nằm ở đầu mút", "Điểm nằm ở đầu mút")]
        [InlineData("INVALID_PARAMS: something went wrong", "Thông số lệnh chưa đúng")]
        [InlineData("TIMEOUT: draw_line did not answer within 30 s.", "AutoCAD chưa trả lời kịp (đang có lệnh chạy dở hoặc hộp thoại mở)")]
        [InlineData("INVALID_PARAMS: draw_line: LAYER_NOT_IN_STANDARD — layer 'X' is not in the table.", "Layer này không có trong chuẩn đang dùng; CAD phải chọn layer khác")]
        [InlineData("boom", "Lệnh không chạy được")]
        [InlineData(null, "Lệnh không chạy được")]
        public void StepErrors(string raw, string shown) => Assert.Equal(shown, ErrorText.ForStep(raw));
    }
}
