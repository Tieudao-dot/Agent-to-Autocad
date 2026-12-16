using System;
using System.Collections.Generic;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Mức chạm của một ảnh / một tin / cả đoạn chat sau khi thêm ảnh.</summary>
    public enum ChatImageLevel { Ok, Warn, Block }

    /// <summary>
    /// Giới hạn ảnh đính kèm (chủ dự án chốt 15/12/2026). Thuần số, không WPF, để test được trên Linux.
    /// Dung lượng tính bằng KÝ TỰ base64 (đúng thứ chạy trên đường IPC, giới hạn mỗi dòng 64 Mi ký tự,
    /// <c>LineDecoder.maxLineLength</c> trong agent/src/ipc/protocol.ts): 45 MB dữ liệu = 60 000 000 ký tự.
    /// </summary>
    public static class ImageLimits
    {
        /// <summary>Cạnh dài tối đa gửi cho Claude (giữ 1568: lớn hơn tốn token mà không thêm chi tiết).</summary>
        public const int MaxSide = 1568;
        /// <summary>Số ảnh tối đa mỗi tin nhắn.</summary>
        public const int MaxPerMessage = 10;
        /// <summary>Dữ liệu tối đa của một ảnh sau khi nén (byte, trước base64).</summary>
        public const int MaxBytesPerImage = 7_000_000;
        /// <summary>Tổng dữ liệu ảnh tối đa mỗi tin (byte, trước base64).</summary>
        public const long MaxBytesPerMessage = 45_000_000;
        /// <summary>Đoạn chat: từ số ảnh này bắt đầu cảnh báo.</summary>
        public const int ChatWarnAt = 60;
        /// <summary>Đoạn chat: từ số ảnh này chặn thêm ảnh.</summary>
        public const int ChatBlockAt = 90;
        /// <summary>Báo "gần đầy" khi dữ liệu ảnh của tin đạt từng này phần trăm của 45 MB.</summary>
        public const int MessageNearFullPercent = 90;

        /// <summary>Số ký tự base64 của n byte (có đệm '=').</summary>
        public static long Base64Chars(long bytes) => bytes <= 0 ? 0 : 4 * ((bytes + 2) / 3);

        /// <summary>Số byte gốc của một chuỗi base64 có độ dài <paramref name="chars"/> (xấp xỉ, đệm '=' bỏ qua).</summary>
        public static long BytesOfBase64(long chars) => chars <= 0 ? 0 : chars / 4 * 3;

        /// <summary>Số ký tự base64 tối đa của cả tin ảnh (45 MB → 60 000 000).</summary>
        public static long MaxBase64CharsPerMessage => Base64Chars(MaxBytesPerMessage);

        /// <summary>
        /// Thêm một ảnh <paramref name="newBase64Chars"/> ký tự vào tin đang có <paramref name="count"/> ảnh,
        /// <paramref name="base64Chars"/> ký tự: null = được, còn lại là câu báo (tiếng Việt) vì sao bị từ chối.
        /// </summary>
        public static string CheckMessage(int count, long base64Chars, long newBase64Chars)
        {
            if (count >= MaxPerMessage) return $"Tối đa {MaxPerMessage} ảnh mỗi tin nhắn.";
            if (base64Chars + newBase64Chars > MaxBase64CharsPerMessage)
                return $"Ảnh của tin này đã gần {MaxBytesPerMessage / 1_000_000} MB, không thêm được ảnh này nữa. Gửi tin này trước rồi thêm tiếp ở tin sau.";
            return null;
        }

        /// <summary>Mức của đoạn chat khi đã có <paramref name="chatTotal"/> ảnh.</summary>
        public static ChatImageLevel ChatLevel(int chatTotal) =>
            chatTotal >= ChatBlockAt ? ChatImageLevel.Block : chatTotal >= ChatWarnAt ? ChatImageLevel.Warn : ChatImageLevel.Ok;

        /// <summary>Thêm <paramref name="adding"/> ảnh nữa có vượt trần chặn không (null = được).</summary>
        public static string CheckChat(int chatTotal, int adding)
        {
            if (chatTotal + adding > ChatBlockAt)
                return $"Đoạn chat này đã có {chatTotal} ảnh (tối đa {ChatBlockAt}). Bấm \"Nén ngay\" để dọn ảnh cũ, hoặc bắt đầu đoạn chat mới.";
            return null;
        }

        /// <summary>Câu cảnh báo khi đoạn chat vừa chạm / vượt mức cảnh báo (null = chưa tới).</summary>
        public static string ChatWarning(int chatTotal)
        {
            switch (ChatLevel(chatTotal))
            {
                case ChatImageLevel.Block:
                    return $"Đoạn chat đã đủ {ChatBlockAt} ảnh (tối đa), không thêm ảnh được nữa. Bấm \"Nén ngay\" để dọn ảnh cũ, hoặc bắt đầu đoạn chat mới.";
                case ChatImageLevel.Warn:
                    return $"Đoạn chat đã có {chatTotal} ảnh, đến {ChatBlockAt} ảnh sẽ không thêm được nữa. Nên bấm \"Nén ngay\" để dọn ảnh cũ.";
                default:
                    return null;
            }
        }

        /// <summary>
        /// Câu báo khi tin vừa chạm ngưỡng (đủ 10 ảnh, hoặc dữ liệu ảnh ≥ 90% của 45 MB); null = còn xa.
        /// Chủ dự án chọn (15/12): chỉ báo ngưỡng số lượng / dung lượng, không nhắc token.
        /// </summary>
        public static string MessageNote(int count, long base64Chars)
        {
            long mb = (BytesOfBase64(base64Chars) + 500_000) / 1_000_000;
            long maxMb = MaxBytesPerMessage / 1_000_000;
            bool full = count >= MaxPerMessage;
            bool heavy = base64Chars * 100 >= MaxBase64CharsPerMessage * MessageNearFullPercent;
            if (full && heavy) return $"Tin này đã đủ {MaxPerMessage} ảnh và gần {maxMb} MB dữ liệu ảnh (tối đa).";
            if (full) return $"Tin này đã đủ {MaxPerMessage} ảnh (tối đa mỗi tin).";
            if (heavy) return $"Ảnh của tin này đã khoảng {mb}/{maxMb} MB, sắp chạm giới hạn dung lượng mỗi tin.";
            return null;
        }

        /// <summary>Chất lượng JPEG thử lần lượt khi PNG vượt <see cref="MaxBytesPerImage"/> (85 như trước, rồi giảm dần).</summary>
        public static readonly int[] JpegQualities = { 85, 70, 55, 40, 25, 10 };

        /// <summary>
        /// PNG nếu vừa trong <see cref="MaxBytesPerImage"/>; không thì JPEG ở chất lượng cao nhất còn vừa
        /// (giảm dần, không báo lỗi). Ném lỗi chỉ khi JPEG chất lượng thấp nhất vẫn quá lớn.
        /// </summary>
        public static byte[] Fit(byte[] png, Func<int, byte[]> jpeg, out string mediaType)
        {
            if (png.Length <= MaxBytesPerImage) { mediaType = "image/png"; return png; }
            mediaType = "image/jpeg";
            byte[] data = null;
            foreach (int q in JpegQualities)
            {
                data = jpeg(q);
                if (data.Length <= MaxBytesPerImage) return data;
            }
            throw new InvalidOperationException("Ảnh quá lớn kể cả sau khi nén.");
        }

        /// <summary>
        /// Kết quả tool gửi về trợ lý có kèm một ảnh cho Claude xem không (capture_view: image_png_base64,
        /// folder_read: image_base64) — những ảnh này cũng tính vào số ảnh của đoạn chat.
        /// </summary>
        public static bool ResultHasImage(Dictionary<string, object> response)
        {
            if (response == null) return false;
            if (!response.TryGetValue("ok", out var ok) || !(ok is bool b) || !b) return false;
            if (!response.TryGetValue("result", out var r) || !(r is Dictionary<string, object> d)) return false;
            return HasText(d, "image_png_base64") || HasText(d, "image_base64");
        }

        private static bool HasText(Dictionary<string, object> d, string key) =>
            d.TryGetValue(key, out var v) && v is string s && s.Length > 0;

    }
}
