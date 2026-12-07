using System.Globalization;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// "Nén ngay" (docs/ke-hoach-giam-token-dot-4.md §8): a long conversation costs more with every message, and the
    /// SDK never compacts by itself under 967k tokens. Above <see cref="Threshold"/> the palette offers to compact,
    /// once per crossing: not again on the next turns, again only after the size fell below and grew past it once
    /// more (after a compaction), or when the chat is opened again (the earlier card is gone).
    /// </summary>
    public sealed class CompactAdvice
    {
        /// <summary>Conversation size (tokens) above which the palette offers to compact.</summary>
        public const long Threshold = 600_000;

        private bool _offered;

        /// <summary>
        /// The size after a turn (or of a chat being opened): true = show the card now. Never during a turn,
        /// never twice for the same crossing.
        /// </summary>
        public bool OnSize(long contextTokens, bool turnRunning)
        {
            if (contextTokens <= Threshold)
            {
                _offered = false;
                return false;
            }
            if (turnRunning || _offered) return false;
            _offered = true;
            return true;
        }

        /// <summary>Another chat is shown (switch / reopen / new chat): its card, if any, is gone.</summary>
        public void Reset() => _offered = false;

        public static string Kilo(long tokens) =>
            tokens >= 1000 ? (tokens / 1000.0).ToString("0", CultureInfo.InvariantCulture) + "k" : tokens.ToString(CultureInfo.InvariantCulture);

        public static string OfferText(long tokens) =>
            $"Cuộc trò chuyện đã dài (~{Kilo(tokens)} token), mỗi tin sẽ tốn nhiều hơn. Nén lại để tiết kiệm?";

        public static string DoneText(long? pre, long post) =>
            pre.HasValue ? $"Đã nén: {Kilo(pre.Value)} → {Kilo(post)} token" : $"Đã nén: còn {Kilo(post)} token";

        public static string FailText(string error) =>
            "Chưa nén được: " + (string.IsNullOrWhiteSpace(error) ? "lỗi không rõ." : error.Trim()) + " Lịch sử chat giữ nguyên.";
    }
}
