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

        private static volatile bool _forcedOn;

        /// <summary>Bộ cài thử dựng với -p:FolderTrialOn=true: luôn bật, công tắc Sheet không tắt được (Set(false) bị bỏ qua).</summary>
        public static void ForceOn()
        {
            _forcedOn = true;
            Set(true);
        }

        public static bool ForcedOn => _forcedOn;

        public static void Set(bool enabled)
        {
            if (!enabled && _forcedOn) return;
            if (_enabled == enabled) return;
            _enabled = enabled;
            var h = Changed;
            if (h == null) return;
            // một nơi nghe bị lỗi không được làm hỏng việc đổi cổng (bên gọi có thể coi lỗi là "tắt")
            foreach (Action a in h.GetInvocationList())
            {
                try { a(); }
                catch (Exception) { }
            }
        }
    }
}
