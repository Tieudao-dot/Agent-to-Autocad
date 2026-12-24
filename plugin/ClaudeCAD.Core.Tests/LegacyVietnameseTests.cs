using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Việc 13a: đọc chữ font TCVN3 / VNI ra Unicode, không đoán khi không chắc.</summary>
    public class LegacyVietnameseTests
    {
        private const string Full = "àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ";

        [Theory]
        [InlineData(".VnTime", VnEncoding.Tcvn3)]
        [InlineData(".VnTimeH", VnEncoding.Tcvn3Upper)]
        [InlineData(".VnArial NarrowH", VnEncoding.Tcvn3Upper)]
        [InlineData(".vntime.shx", VnEncoding.Tcvn3)]
        [InlineData(@"C:\Fonts\VNI-Times.ttf", VnEncoding.Vni)]
        [InlineData("VNI-Helve", VnEncoding.Vni)]
        [InlineData("vnsimple.shx", VnEncoding.Unsure)]
        [InlineData("Arial", VnEncoding.None)]
        [InlineData("simplex.shx", VnEncoding.None)]
        [InlineData("Verdana", VnEncoding.None)]
        [InlineData("", VnEncoding.None)]
        [InlineData(null, VnEncoding.None)]
        public void Font(string name, VnEncoding enc) => Assert.Equal(enc, LegacyVietnamese.OfFont(name));

        [Theory]
        [InlineData("Céng hßa x· héi chñ nghÜa ViÖt Nam", VnEncoding.Tcvn3, "Cộng hòa xã hội chủ nghĩa Việt Nam")]
        [InlineData("§éc lËp - Tù do - H¹nh phóc", VnEncoding.Tcvn3, "Độc lập - Tự do - Hạnh phúc")]
        [InlineData("mÆt b»ng tÇng 1", VnEncoding.Tcvn3Upper, "MẶT BẰNG TẦNG 1")]
        [InlineData("%%c10 a200", VnEncoding.Tcvn3Upper, "%%c10 A200")]
        [InlineData("Coäng hoøa xaõ hoäi chuû nghóa Vieät Nam", VnEncoding.Vni, "Cộng hòa xã hội chủ nghĩa Việt Nam")]
        [InlineData("Ñoäc laäp - Töï do - Haïnh phuùc", VnEncoding.Vni, "Độc lập - Tự do - Hạnh phúc")]
        [InlineData("MAËT BAÈNG TAÀNG 1", VnEncoding.Vni, "MẶT BẰNG TẦNG 1")]
        [InlineData("ñöôøng nöôùc", VnEncoding.Vni, "đường nước")]
        [InlineData("H\\U+00B9nh", VnEncoding.Tcvn3, "Hạnh")]
        public void Decodes(string raw, VnEncoding enc, string text)
        {
            var t = LegacyVietnamese.Decode(raw, enc);
            Assert.Equal(text, t.Text);
            Assert.True(t.Converted);
            Assert.False(t.Unsure);
        }

        [Fact]
        public void EveryLetter_RoundTrips()
        {
            Assert.Equal(Full, LegacyVietnamese.Decode(LegacyVietnamese.Encode(Full, VnEncoding.Tcvn3), VnEncoding.Tcvn3).Text);
            Assert.Equal(Full, LegacyVietnamese.Decode(LegacyVietnamese.Encode(Full, VnEncoding.Vni), VnEncoding.Vni).Text);
            string up = Full.ToUpperInvariant();
            Assert.Equal(up, LegacyVietnamese.Decode(LegacyVietnamese.Encode(up, VnEncoding.Vni), VnEncoding.Vni).Text);
            Assert.Equal(up, LegacyVietnamese.Decode(LegacyVietnamese.Encode(up, VnEncoding.Tcvn3Upper), VnEncoding.Tcvn3Upper).Text);
        }

        [Fact]
        public void Codepage1258_IsUndone()
        {
            // "Cầu thang" TCVN3 = "CÇu"; "Vị trí" = "VÞ trÝ": byte DE, DD đọc theo 1258 thành U+0303 và Ư
            Assert.Equal("Vị trí", LegacyVietnamese.Decode("V\u0303 tr\u01AF", VnEncoding.Tcvn3).Text);
        }

        [Theory]
        [InlineData("Mặt bằng tầng 1", VnEncoding.Tcvn3)]   // đã là Unicode
        [InlineData("Mặt bằng", VnEncoding.None)]
        [InlineData("Tr\u00F6m", VnEncoding.None)]           // font thường: không đụng
        public void LeavesAlone(string s, VnEncoding enc)
        {
            var t = LegacyVietnamese.Decode(s, enc);
            Assert.Equal(s, t.Text);
            Assert.False(t.Converted);
        }

        [Theory]
        [InlineData("c\u0103", VnEncoding.Tcvn3)]        // ă: Unicode thật hay byte E3 (ó) đọc theo 1258?
        [InlineData("mÆt b»ng", VnEncoding.Unsure)]
        public void Unsure_KeepsTheRawText(string s, VnEncoding enc)
        {
            var t = LegacyVietnamese.Decode(s, enc);
            Assert.Equal(s, t.Text);
            Assert.True(t.Unsure);
            Assert.False(t.Converted);
        }

        [Fact]
        public void UnsureFont_PlainAsciiIsNotReported() => Assert.False(LegacyVietnamese.Decode("A-01 %%c10 ±0.000", VnEncoding.Unsure).Unsure);

        [Fact]
        public void Encode_RefusesWhatTheFontCannotShow()
        {
            Assert.Null(LegacyVietnamese.Encode("MẶT BẰNG", VnEncoding.Tcvn3));   // TCVN3 thường không có chữ hoa mang dấu
            Assert.Equal("mÆt b»ng", LegacyVietnamese.Encode("mặt bằng", VnEncoding.Tcvn3));
        }

        [Fact]
        public void MText_FontInsideTheText_WinsInItsScope()
        {
            const string c = @"{\f.VnTimeH|b0|i0;mÆt b»ng}\PT\U+1EA7ng 1 {\H2x;\fVNI-Times|b0;taàng} \{a\}";
            Assert.True(LegacyVietnamese.MTextIsLegacy(c, VnEncoding.None));
            var t = LegacyVietnamese.MTextPlain(c, VnEncoding.None);
            Assert.Equal("MẶT BẰNG\r\nTầng 1 tầng {a}", t.Text);
            Assert.True(t.Converted);
        }

        [Fact]
        public void MText_WithoutOldFont_IsNotLegacy() => Assert.False(LegacyVietnamese.MTextIsLegacy(@"{\fArial|b1;Tầng}\P1", VnEncoding.None));

        [Fact]
        public void MText_MapKeepsFormatting_AndGoesBack()
        {
            const string c = @"{\H1.5x;\C1;tÇng} \S1^2; hÇm";
            string u = LegacyVietnamese.MTextMap(c, VnEncoding.Tcvn3, true);
            Assert.Equal(@"{\H1.5x;\C1;tầng} \S1^2; hầm", u);
            Assert.Equal(c, LegacyVietnamese.MTextMap(u, VnEncoding.Tcvn3, false));
        }
    }
}
