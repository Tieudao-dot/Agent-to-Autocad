using System;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Cổng bật / tắt tính năng "Thư mục làm việc". Chỉ giữ trạng thái: mặc định TẮT, không đọc file, không gọi mạng.
    /// Phần kiểm chữ ký / lưu trạng thái do thread Bảo mật gọi <see cref="Set"/> sau khi kiểm.
    /// </summary>
    public static class FolderGate
    {
        private static volatile bool _enabled;

        public static bool Enabled { get { return _enabled; } }

        /// <summary>Phát khi giá trị đổi (có thể từ luồng nền).</summary>
        public static event Action Changed;

        public static void Set(bool enabled)
        {
            if (_enabled == enabled) return;
            _enabled = enabled;
            var h = Changed;
            if (h != null) h();
        }
    }
}
