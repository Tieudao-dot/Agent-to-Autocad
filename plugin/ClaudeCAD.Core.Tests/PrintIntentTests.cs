using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-16: chỉ in / xuất PDF khi người dùng yêu cầu rõ.</summary>
    public class PrintIntentTests
    {
        [Theory]
        [InlineData("Xuất PDF trang A1")]
        [InlineData("xuat file pdf cho to")]
        [InlineData("In trang A1")]
        [InlineData("tạo layout A1 rồi in luôn")]
        [InlineData("cậu in giúp tớ mặt bằng tầng 1")]
        [InlineData("plot ra A3")]
        [InlineData("chuyển bản vẽ sang PDF")]
        [InlineData("Xuất mặt bằng tầng 1 và tầng 2 ra pdf")]
        [InlineData("Lưu ra PDF nhé")]
        [InlineData("Xuất PDF trang A1 không? → Có")]
        [InlineData("Làm gì tiếp? → In luôn")]
        [InlineData("in thường ngày bản vẽ này cho tớ")]
        [InlineData("in hoá đơn")]
        [InlineData("in hoa don")]
        [InlineData("in dầm D1")]
        [InlineData("in trang A3")]
        [InlineData("in giúp tớ trang A3")]
        [InlineData("tạo trang A3, in luôn")]
        [InlineData("chọn trang, in A3")]
        [InlineData("tạo trang in A3 rồi in giúp tớ")]
        [InlineData("in đậm tiêu đề rồi in trang A1")]
        [InlineData("in đậm tiêu đề rồi xuất PDF")]
        public void Asked(string s) => Assert.True(PrintIntent.Asked(s));

        [Theory]
        [InlineData("Tạo layout mới tên A1 cho mặt bằng tầng 1")]
        [InlineData("Chuẩn bị trang để in")]
        [InlineData("vẽ khung in và khung tên")]
        [InlineData("đặt tỷ lệ in 1:100, cỡ chữ in 2,5")]
        [InlineData("tạo trang, chưa in vội")]
        [InlineData("đừng xuất PDF")]
        [InlineData("không cần in")]
        [InlineData("đọc file PDF trong dự án rồi vẽ theo")]
        [InlineData("tạo layout theo mẫu trong file pdf")]
        [InlineData("đưa đối tượng sang layer không in")]
        [InlineData("chọn máy in nào thì hợp")]
        [InlineData("Xuất PDF trang A1 không? → Chưa, để sau")]
        [InlineData("vẽ line inbox")]
        [InlineData("in đậm chữ tiêu đề")]
        [InlineData("tạo trang in A3")]
        [InlineData("tao trang in A3")]
        [InlineData("trang in này lệch lề")]
        [InlineData("In đậm")]
        [InlineData("in dam chu tieu de")]
        [InlineData("in nghiêng ghi chú")]
        [InlineData("in nghieng ghi chu")]
        [InlineData("in hoa tên phòng")]
        [InlineData("In HOA hết tên phòng")]
        [InlineData("tên phòng thì in thường")]
        [InlineData("in thuong thoi")]
        [InlineData("in \u0111a\u0323\u0302m ti\u00eau \u0111\u1ec1")]
        [InlineData("")]
        [InlineData(null)]
        public void NotAsked(string s) => Assert.False(PrintIntent.Asked(s));

        private static readonly string[] Pdf = { "ISO_A1_(841.00_x_594.00_MM)", "ISO_full_bleed_A1_(594.00_x_841.00_MM)", "ISO_full_bleed_A1_(841.00_x_594.00_MM)", "ANSI_A_(8.50_x_11.00_Inches)" };

        [Fact]
        public void PaperOfAnotherPrinter_MatchedBySize()
        {
            Assert.Equal(Pdf[0], PaperMedia.Match(Pdf, "iso_a1_(841.00_x_594.00_MM)"));
            Assert.Equal(Pdf[2], PaperMedia.Match(Pdf, "Khac_A1_(841.00_x_594.00_MM)"));       // cùng chiều, ưu tiên full bleed
            Assert.Equal("ISO_A1_(841.00_x_594.00_MM)", PaperMedia.Match(new[] { Pdf[0] }, 594, 841));
            Assert.Equal(Pdf[3], PaperMedia.Match(Pdf, 215.9, 279.4));
            Assert.Null(PaperMedia.Match(Pdf, "ISO_A3_(420.00_x_297.00_MM)"));
            Assert.Null(PaperMedia.Match(Pdf, "A3"));
        }
    }
}
