using System;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    public class TabMentionTests
    {
        private static readonly (string, int, string)[] Tabs = { ("b", 2, "Ghi kích thước"), ("c", 3, "Cột móng"), ("e", 5, "Chat mới") };
        private static string Find(string text) => string.Join(",", TabMention.Find(text, Tabs, "KetCau.dwg"));

        [Theory]
        [InlineData("báo luồng 2: lưới trục đã đổi thành 6×4", "b")]
        [InlineData("Báo cho tab 3 biết cột 300x300", "c")]
        [InlineData("bao luong 2 la da xong", "b")]
        [InlineData("nhắn đoạn chat số 3 là xong rồi", "c")]
        [InlineData("báo luồng 2 và 3: đổi tỉ lệ", "b,c")]
        [InlineData("báo luồng 2, 3 biết đổi tỉ lệ", "b,c")]
        [InlineData("gửi cho luồng Cột móng kích thước cột", "c")]
        [InlineData("gửi cho luồng \"ghi kích thước\" cao độ", "b")]
        [InlineData("gửi luồng 2 của file KetCau.dwg cao độ", "b")]
        [InlineData("gửi luồng 2 của file này cao độ", "b")]
        public void NamesTheTab(string text, string expected) => Assert.Equal(expected, Find(text));

        [Theory]
        [InlineData("vẽ lưới trục 6x4 bước 4000")]
        [InlineData("số lượng 2 cửa")]
        [InlineData("so luong 2 cua")]
        [InlineData("khối lượng 3 cột")]
        [InlineData("ghi kích thước cho cột móng")]          // tên việc, không gọi luồng
        [InlineData("vẽ luồng 2.5m qua sân")]
        [InlineData("luồng 3m rộng")]
        [InlineData("báo luồng 9: xong")]                     // không có luồng đó
        [InlineData("báo luồng kia là xong")]
        [InlineData("báo luồng chat mới là xong")]
        [InlineData("gửi luồng 2 của file KienTruc.dwg cao độ")]   // file khác: đợt sau
        [InlineData("")]
        public void DoesNotGuess(string text) => Assert.Equal("", Find(text));

        [Fact]
        public void ANumberAfterACommaIsNotATab() => Assert.Equal("b", Find("báo luồng 2, 3 cột đã xóa"));

        [Fact]
        public void TwoTabsWithTheSameName_NoneIsChosen() =>
            Assert.Empty(TabMention.Find("báo luồng Lưới trục: xong", new[] { ("a", 1, "Lưới trục"), ("b", 2, "Lưới trục") }, null));

        private static readonly (string, int, string, string)[] Files =
        {
            ("a2", 2, "Dim", "KetCau.dwg"), ("k1", 1, "Cột", "Mat bang.dwg"), ("k2", 2, "Dầm", "Mat bang.dwg"), ("m1", 1, "Ống", "Mat bang tang 2.dwg"), ("x1", 1, "Cột", "Trung.dwg"), ("y1", 1, "Cột", "Trung.dwg"),
        };

        [Theory]
        [InlineData("gửi cho luồng 1 của file Mat bang.dwg kích thước cột", "k1")]
        [InlineData("gửi cho luồng 1 của file mat bang tang 2 cao độ", "m1")]        // tên dài hơn thắng, không cần đuôi
        [InlineData("báo luồng Dầm của file Mat bang.dwg: đổi", "k2")]
        [InlineData("báo luồng 2: đổi", "a2")]                                       // không nêu file: chỉ bản vẽ này
        [InlineData("báo luồng 1: đổi", "")]                                         // luồng 1 chỉ có ở file khác
        [InlineData("báo luồng Cột: đổi", "")]
        [InlineData("gửi luồng 1 của file KhongMo.dwg cao độ", "")]
        [InlineData("gửi luồng 1 của file Trung.dwg cao độ", "")]                    // hai file cùng tên
        [InlineData("báo luồng 1 và 2 của file Mat bang.dwg: đổi", "k1,k2")]
        public void OtherFiles_NeedTheirName(string text, string expected) => Assert.Equal(expected, string.Join(",", TabMention.Find(text, Files, "KetCau.dwg")));

        [Fact]
        public void ForwardedMark_IsSavedWithTheChat()
        {
            var t = new ChatTranscript();
            t.Entries.Add(new ChatEntry { Role = "user", Text = "x", From = "luồng 1 · Lưới trục" });
            t.Entries.Add(new ChatEntry { Role = "user", Text = "y" });
            var back = ChatTranscript.FromJson(t.ToJson());
            Assert.Equal(new[] { "luồng 1 · Lưới trục", null }, back.Entries.Select(e => e.From).ToArray());
            Assert.Contains("✉", t.ToMarkdown());
        }
    }
}
