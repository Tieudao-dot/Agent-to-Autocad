using System;
using System.Collections.Generic;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Một luồng đang có việc, để ghi ở bảng "đang chạy" của mọi file (docs/spec-lam-viec-song-song.md, đợt 5).</summary>
    public sealed class TabWork
    {
        /// <summary>Lượt đang dừng chờ bản vẽ ra trước.</summary>
        public bool NeedsFront;
        public bool Running, Compacting;
        public TimeSpan Ran;
        /// <summary>Đang chờ người dùng trả lời.</summary>
        public bool Asks;
        /// <summary>Số tin đang chờ, và chờ gì ("sau luồng 1", "chờ chỗ chạy, thứ 2"); null = không rõ.</summary>
        public int Waiting;
        public string After;

        /// <summary>mark = null: luồng này không có việc gì.</summary>
        public (string mark, string text, bool urgent) Describe()
        {
            var parts = new List<string>();
            string mark = null;
            void Add(string m, string t) { if (mark == null) mark = m; parts.Add(t); }
            if (NeedsFront) Add("🔔", "cần cậu mở file ra để làm tiếp");
            else if (Running) Add("⏳", "đang chạy" + (Ran.TotalMinutes >= 1 ? $" {(int)Ran.TotalMinutes} phút" : ""));
            else if (Compacting) Add("⏳", "đang nén");
            if (Asks) Add("⏸", "chờ cậu trả lời");
            if (Waiting > 0) Add("◷", $"{Waiting} tin đang chờ" + (string.IsNullOrEmpty(After) ? "" : ", " + After));
            return (mark, string.Join(" · ", parts), NeedsFront || Asks);
        }
    }
}
