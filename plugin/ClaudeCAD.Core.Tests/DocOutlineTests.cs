using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-5 A1: mục lục từ các đoạn Segmenter đã cắt; RuleSourceCheck dò câu gốc.</summary>
    public class DocOutlineTests
    {
        private const string Qcvn =
            "QUY CHUẨN KỸ THUẬT QUỐC GIA\n" +
            "Chương I\nQUY ĐỊNH CHUNG\n" +
            "Điều 1. Phạm vi điều chỉnh\nQuy chuẩn này áp dụng cho nhà và công trình.\n" +
            "1. Nhà ở.\n2. Công trình công cộng.\n" +
            "Chương II\nTHOÁT NẠN\n" +
            "Mục 1\nLối ra thoát nạn\n" +
            "Điều 5. Cửa thoát nạn\nChiều rộng thông thủy của cửa ra thoát nạn không nhỏ hơn 0,8 m.\n" +
            "Điều 6. Hành lang\nChiều rộng hành lang không nhỏ hơn 1,4 m.\n";

        [Fact]
        public void LevelsFollowTheDocumentStructure()
        {
            var e = DocOutline.Build(Segmenter.Split(Qcvn));
            Assert.Equal(new[] { "Chương I", "Điều 1", "Chương II", "Mục 1", "Điều 5", "Điều 6" }, e.Select(x => x.Label).ToArray());
            Assert.Equal(new[] { 1, 3, 1, 2, 3, 3 }, e.Select(x => x.Level).ToArray());
            Assert.Contains("Chiều rộng thông thủy", e[4].Text);
            string toc = DocOutline.Format(e);
            Assert.Contains("    Điều 5 — Cửa thoát nạn", toc);
            Assert.StartsWith("Chương I", toc);
        }

        [Fact]
        public void NumberedAndMarkdownHeadingsAndPages()
        {
            var segs = Segmenter.Split("# Thuyết minh\nmở đầu\n## Kiến trúc\n3 Kết cấu\n3.1 Móng\nmóng cọc\n3.1.2 Cọc khoan nhồi\nnội dung\n", null);
            var e = DocOutline.Build(segs);
            Assert.Contains(e, x => x.Label == "3.1" && x.Level < e.Single(y => y.Label == "3.1.2").Level);
            Assert.Contains(e, x => x.Label.StartsWith("Kiến trúc"));
            var pdf = Segmenter.Split("Điều 1. A\nchữ\nĐiều 2. B\nchữ\n", new[] { 0, 14 });
            Assert.Equal(2, DocOutline.Build(pdf).Last().Page);
            Assert.Equal("Điều 2 · trang 2", DocOutline.Build(pdf).Last().Where);
        }

        [Fact]
        public void PlainTextHasNoOutlineAndLongOnesDropDeepLevelsFirst()
        {
            Assert.Empty(DocOutline.Build(Segmenter.Split("chỉ là đoạn văn không có tiêu đề nào cả.\ntiếp tục.\n")));
            var sb = new System.Text.StringBuilder();
            for (int c = 1; c <= 3; c++) { sb.Append("Chương ").Append(c).Append('\n'); for (int d = 1; d <= 150; d++) sb.Append("Điều ").Append(c * 1000 % 997 + d).Append(". X\ny\n"); }
            var e = DocOutline.Build(Segmenter.Split(sb.ToString()), 100);
            Assert.Equal(3, e.Count);                                   // 453 dòng > 100: bỏ cấp Điều, còn Chương
            Assert.All(e, x => Assert.Equal(1, x.Level));
        }

        [Fact]
        public void QuoteCheckAcceptsShortenedSentencesButNotInventedOnes()
        {
            Assert.True(RuleSourceCheck.QuoteFound(Qcvn, "Chiều rộng thông thủy của cửa ra thoát nạn không nhỏ hơn 0,8 m"));
            Assert.True(RuleSourceCheck.QuoteFound(Qcvn, "chieu rong hanh lang khong nho hon 1,4 m"));           // không dấu
            Assert.True(RuleSourceCheck.QuoteFound(Qcvn, "cửa ra thoát nạn ... không nhỏ hơn 0,8 m"));             // rút gọn
            Assert.False(RuleSourceCheck.QuoteFound(Qcvn, "Chiều rộng vế thang bộ thoát nạn không nhỏ hơn 1,2 m"));
            Assert.False(RuleSourceCheck.QuoteFound(Qcvn, ""));
            Assert.False(RuleSourceCheck.QuoteFound("", "x"));
            Assert.True(RuleSourceCheck.QuoteFound(Qcvn, "hành lang"));
        }
    }
}
