using System;
using System.Globalization;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Số liệu của sổ rà soát tại một thời điểm.</summary>
    public sealed class ReviewStatus
    {
        public int Total, Read, Bad, Pending, PendingImages;
        public long PendingBytes, ReadBytes, Chars;
        /// <summary>Lượt này có đọc thêm / kết luận thêm được gì không.</summary>
        public bool Progressed;
    }

    /// <summary>
    /// FB-18: một đợt rà soát thư mục chạy nhiều lượt nối tiếp. Hết mức đọc của một lượt thì plugin tự gửi lượt kế, tới khi sổ hết file;
    /// dừng khi người dùng bấm Dừng, lượt lỗi, lượt không đọc thêm được gì, hoặc đủ MaxTurns.
    /// </summary>
    public sealed class ReviewRun
    {
        public const int MaxTurns = 20;
        /// <summary>Quá số lượt này thì thẻ hiện ước tính.</summary>
        public const int EstimateFrom = 3;
        /// <summary>Hội thoại dài hơn mức này thì nén trước khi đọc lượt kế (một lượt thêm khoảng 200k token).</summary>
        public const long CompactAt = 500_000;
        /// <summary>Ảnh trong hội thoại: lượt kế thêm tối đa 15 ảnh, giới hạn hỏi khách là 60.</summary>
        public const int CompactAtImages = 45;

        public enum Next { Finish, Continue, Stop }

        public int Turn { get; private set; } = 1;
        public bool StopAsked;
        public string StopReason { get; private set; }

        /// <param name="problem">vì sao lượt vừa rồi không trọn (dừng, lỗi, hết hạn mức…); null = lượt trọn.</param>
        public Next AfterTurn(ReviewStatus s, string problem)
        {
            if (s.Pending == 0) return Next.Finish;
            StopReason = StopAsked ? "cậu bấm Dừng" : problem
                ?? (!s.Progressed ? "lượt vừa rồi không đọc thêm được file nào" : Turn >= MaxTurns ? $"đã tự chạy đủ {MaxTurns} lượt" : null);
            if (StopReason != null) return Next.Stop;
            Turn++;
            return Next.Continue;
        }

        public string Message(ReviewStatus s) => $"[Plugin tự gửi] Đọc tiếp: lượt {Turn}, còn {s.Pending}/{s.Total} file.";

        public string ProgressText(ReviewStatus s) => $"Đang đọc {s.Total - s.Pending}/{s.Total} file · lượt {Turn}";

        /// <summary>Ước tính phần còn lại; null khi cả đợt không quá EstimateFrom lượt.</summary>
        public string Estimate(ReviewStatus s)
        {
            if (s.Pending == 0) return null;
            double perByte = s.ReadBytes > 0 ? Math.Min(3, (double)s.Chars / s.ReadBytes) : 0.5;   // Word / PDF nén: ít byte nhiều chữ; bản vẽ: ngược lại
            double chars = s.PendingBytes * perByte;
            int turns = (int)Math.Max(1, Math.Max(Math.Ceiling(chars / FolderReview.MaxCharsPerTurn), Math.Ceiling(s.PendingImages / (double)FolderReview.MaxImagesPerTurn)));
            if (Turn - 1 + turns <= EstimateFrom) return null;
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            string text = chars >= 1e6 ? (chars / 1e6).ToString("0.#", vi) + " triệu" : Math.Max(1, Math.Round(chars / 1000)).ToString("0", vi) + " nghìn";
            return $"Ước tính còn {s.Pending} file, khoảng {text} ký tự" + (s.PendingImages > 0 ? $" và {s.PendingImages} ảnh" : "")
                + $", chừng {Math.Min(turns, MaxTurns)}{(turns > MaxTurns ? " lượt trở lên" : " lượt")} nữa. Tốn hạn mức tài khoản; bấm Dừng bất cứ lúc nào.";
        }
    }
}
