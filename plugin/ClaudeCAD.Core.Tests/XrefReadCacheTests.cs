using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    public class XrefReadCacheTests
    {
        private static XrefReadCache<int> Cache(int read, int unread)
        {
            var c = new XrefReadCache<int>();
            c.Validate("a");
            c.Store(1, new CachedContent<int> { Signature = 7, Read = read, Unread = unread });
            return c;
        }

        [Fact]
        public void Same_xref_is_not_read_again()
        {
            var c = Cache(1000, 0);
            c.Validate("a");
            Assert.NotNull(c.Find(1, 7, 60000));
            Assert.NotNull(c.Find(1, 7, 10));   // hết mức cũng lấy lại được: không tốn thời gian
        }

        [Fact]
        public void Reloaded_or_edited_xref_is_read_again()
        {
            var c = Cache(1000, 0);
            Assert.Null(c.Find(1, 8, 60000));   // danh sách đối tượng đổi
            Assert.Null(c.Find(2, 7, 60000));   // block khác
            c.Validate("b");                    // file nền đổi
            Assert.Null(c.Find(1, 7, 60000));
            Assert.Equal(0, c.Count);
        }

        [Fact]
        public void Truncated_read_is_reused_only_while_no_more_could_be_read()
        {
            var c = Cache(40000, 100000);
            Assert.NotNull(c.Find(1, 7, 39000));                          // vẽ thêm: mức còn lại ít đi
            Assert.NotNull(c.Find(1, 7, 40000 + XrefReadCache<int>.Slack)); // xóa vài đối tượng
            Assert.Null(c.Find(1, 7, 50000));                             // còn mức nhiều hơn hẳn: đọc thêm
        }

        [Fact]
        public void A_block_skipped_entirely_is_not_remembered() => Assert.Equal(0, Cache(0, 500).Count);
    }
}
