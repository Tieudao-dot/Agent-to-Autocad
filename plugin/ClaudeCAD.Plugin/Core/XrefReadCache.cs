using System.Collections.Generic;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Một đối tượng đã đọc trong bản vẽ nền; HasChild = đối tượng là một lần chèn block (Child = block đó).</summary>
    public sealed class CachedItem<TKey>
    {
        public VShape Shape;
        public Affine2 Matrix = Affine2.Identity;
        public bool HasChild;
        public TKey Child;
    }

    /// <summary>Nội dung đã đọc của một block trong bản vẽ nền.</summary>
    public sealed class CachedContent<TKey>
    {
        /// <summary>Dấu của danh sách đối tượng lúc đọc (nạp lại nền thì đổi).</summary>
        public long Signature;
        /// <summary>Số đối tượng đã mở.</summary>
        public int Read;
        /// <summary>Số đối tượng chưa đọc vì hết mức.</summary>
        public int Unread;
        public List<CachedItem<TKey>> Items = new List<CachedItem<TKey>>();
    }

    /// <summary>
    /// FB-6: bản vẽ nền không sửa được từ bản đang mở, nên chỉ đọc một lần; các lần kiểm sau lấy lại, chỉ đọc khi nền đổi.
    /// Không phụ thuộc AutoCAD.
    /// </summary>
    public sealed class XrefReadCache<TKey>
    {
        /// <summary>Phần vẽ trực tiếp bớt vài đối tượng thì không đọc lại cả nền chỉ để thêm từng ấy.</summary>
        public const int Slack = 500;

        private readonly Dictionary<TKey, CachedContent<TKey>> _known = new Dictionary<TKey, CachedContent<TKey>>();
        private string _stamp;

        public int Count => _known.Count;

        /// <summary>Dấu chung của các file nền (đường dẫn, giờ sửa, cỡ). Đổi thì bỏ hết.</summary>
        public void Validate(string stamp)
        {
            if (stamp != _stamp) _known.Clear();
            _stamp = stamp;
        }

        /// <param name="left">Số đối tượng lần đọc này còn được mở.</param>
        /// <returns>null = phải đọc lại.</returns>
        public CachedContent<TKey> Find(TKey key, long signature, int left)
        {
            if (!_known.TryGetValue(key, out var c) || c.Signature != signature) return null;
            return c.Unread == 0 || left <= c.Read + Slack ? c : null;   // lần trước đọc dở: còn mức nhiều hơn thì đọc thêm
        }

        public void Store(TKey key, CachedContent<TKey> content)
        {
            if (content.Read > 0 || content.Unread == 0) _known[key] = content;
        }
    }
}
