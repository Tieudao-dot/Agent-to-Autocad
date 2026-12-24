using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    public class TabQueueTests
    {
        [Fact]
        public void RunsInTheOrderSent_AcrossTabs()
        {
            var q = new TabQueue<string>();
            q.Add("2", "a"); q.Add("3", "b"); q.Add("2", "c");
            Assert.True(q.TryNext(out var t1, out var i1)); Assert.Equal(("2", "a"), (t1, i1));
            Assert.True(q.TryNext(out var t2, out var i2)); Assert.Equal(("3", "b"), (t2, i2));
            Assert.True(q.TryNext(out var t3, out var i3)); Assert.Equal(("2", "c"), (t3, i3));
            Assert.False(q.TryNext(out _, out _));
        }

        [Fact]
        public void AnEarlierStampGoesFirst()
        {
            var q = new TabQueue<string>();
            long early = q.Stamp();   // tin gõ thêm ở luồng đang chạy, gửi trước
            q.Add("2", "sau");
            q.Add("1", "trước", early);
            Assert.Equal(new[] { "1" }, q.Ahead("2"));
            q.TryNext(out var tab, out var item);
            Assert.Equal(("1", "trước"), (tab, item));
        }

        [Fact]
        public void RemoveOnlyThatTab_ClearGivesAllBack()
        {
            var q = new TabQueue<string>();
            q.Add("2", "a"); q.Add("3", "b"); q.Add("2", "c");
            Assert.Equal(new[] { "a", "c" }, q.Remove("2"));
            Assert.False(q.Has("2"));
            Assert.True(q.Has("3"));
            Assert.Equal(("3", "b"), q.Clear().Single());
            Assert.False(q.Any);
        }

        [Fact]
        public void Ahead_IsEmptyForTheFirst_AndListsEachTabOnce()
        {
            var q = new TabQueue<string>();
            q.Add("2", "a"); q.Add("2", "b"); q.Add("3", "c"); q.Add("4", "d");
            Assert.Empty(q.Ahead("2"));
            Assert.Equal(new[] { "2", "3" }, q.Ahead("4"));
        }

        [Fact]
        public void HeldItems_AreSkippedButKept_AndTakeOnlyTakesTheChosen()
        {
            var q = new TabQueue<string>();
            q.Add("2", "giữ"); q.Add("3", "chạy"); q.Add("2", "khác");
            Assert.True(q.TryNext(out var tab, out _, (t, i) => i == "giữ"));
            Assert.Equal("3", tab);
            Assert.False(q.AllHeld((t, i) => i == "giữ"));
            Assert.Equal(new[] { "khác" }, q.Take("2", i => i != "giữ"));
            Assert.True(q.AllHeld((t, i) => i == "giữ"));
            Assert.False(q.TryNext(out _, out _, (t, i) => true));
            Assert.True(q.Has("2"));
        }

        [Fact]
        public void Text()
        {
            Assert.Equal("Đang chờ · sau luồng 1, 3", TabQueueText.After(new[] { 1, 3, 1 }));
            Assert.Equal("Đang chờ", TabQueueText.After(new int[0]));
        }
    }
}
