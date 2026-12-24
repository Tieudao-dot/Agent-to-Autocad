using System.Globalization;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// "Nén ngay" (docs/ke-hoach-giam-token-dot-4.md §8): a long conversation costs more with every message, and the
    /// SDK never compacts by itself under 967k tokens. Above <see cref="Threshold"/> the plugin compacts by itself right
    /// after the turn (FB-20). A compaction that failed is tried again only after the next turn. Opening an old long
    /// chat does not compact (nobody asked for anything yet): the card with the button is shown instead.
    /// </summary>
    public sealed class CompactAdvice
    {
        /// <summary>Conversation size (tokens) above which the plugin compacts.</summary>
        public const long Threshold = 600_000;

        /// <summary>Compact now? Asked once after each turn, never during one.</summary>
        public static bool TooLong(long contextTokens, bool turnRunning) => contextTokens > Threshold && !turnRunning;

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
