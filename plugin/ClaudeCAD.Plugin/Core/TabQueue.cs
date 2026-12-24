using System;
using System.Collections.Generic;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Hàng chờ giữa các tab của một bản vẽ (docs/spec-lam-viec-song-song.md, đợt 1): mỗi lúc chỉ một lượt chạy, việc của các tab khác
    /// chạy theo đúng thứ tự gửi. Chỉ dùng trên luồng giao diện.
    /// </summary>
    public sealed class TabQueue<T> where T : class
    {
        private readonly List<(long at, string tab, T item)> _items = new List<(long, string, T)>();
        private long _last;

        /// <summary>Số thứ tự gửi, tăng dần.</summary>
        public long Stamp() => ++_last;

        public bool Any => _items.Count > 0;
        public bool Has(string tab) => _items.Any(x => x.tab == tab);
        public List<T> Of(string tab) => _items.Where(x => x.tab == tab).Select(x => x.item).ToList();

        /// <param name="at">thứ tự gửi đã lấy từ trước (<see cref="Stamp"/>); 0 = vừa gửi.</param>
        public void Add(string tab, T item, long at = 0)
        {
            if (at <= 0) at = Stamp();
            int i = _items.FindIndex(x => x.at > at);
            _items.Insert(i < 0 ? _items.Count : i, (at, tab, item));
        }

        public bool TryNext(out string tab, out T item)
        {
            tab = null;
            item = null;
            if (_items.Count == 0) return false;
            tab = _items[0].tab;
            item = _items[0].item;
            _items.RemoveAt(0);
            return true;
        }

        public List<T> Remove(string tab)
        {
            var gone = Of(tab);
            _items.RemoveAll(x => x.tab == tab);
            return gone;
        }

        public List<(string tab, T item)> Clear()
        {
            var all = _items.Select(x => (x.tab, x.item)).ToList();
            _items.Clear();
            return all;
        }

        /// <summary>Các tab khác có việc chạy trước việc đầu tiên của tab này.</summary>
        public List<string> Ahead(string tab) => _items.TakeWhile(x => x.tab != tab).Select(x => x.tab).Distinct().ToList();
    }

    public static class TabQueueText
    {
        /// <summary>"Đang chờ · sau luồng 1, 3".</summary>
        public static string After(IEnumerable<int> numbers)
        {
            var n = numbers.Distinct().ToList();
            return n.Count == 0 ? "Đang chờ" : "Đang chờ · sau luồng " + string.Join(", ", n);
        }
    }
}
