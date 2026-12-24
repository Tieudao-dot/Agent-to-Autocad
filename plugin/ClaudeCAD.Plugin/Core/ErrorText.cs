using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Lỗi → câu tiếng Việt cho người dùng (FB-11). Câu gốc của .NET / Windows / AutoCAD thường là tiếng Anh: chỉ ghi vào log.
    /// Câu do plugin tự viết (đã là tiếng Việt) giữ nguyên.
    /// </summary>
    public static class ErrorText
    {
        private static readonly Regex Vn = new Regex("[àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ]", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex CodeRx = new Regex(@"^([A-Z][A-Z_]{3,}): ", RegexOptions.Compiled);
        private static readonly Regex ToolRx = new Regex(@"^[a-z]+(?:_[a-z0-9]+)+(?: [a-z_]+)?: ", RegexOptions.Compiled);

        private static readonly Regex AcadRx = new Regex(@"^e[A-Z]\w+$", RegexOptions.Compiled);

        public static bool IsVietnamese(string s) => !string.IsNullOrEmpty(s) && Vn.IsMatch(s);

        /// <summary>Lý do ngắn, viết thường, không dấu chấm cuối: ghép được sau "Không mở được: ".</summary>
        public static string Reason(Exception ex)
        {
            while (ex is AggregateException a && a.InnerException != null) ex = a.InnerException;
            if (ex == null) return "không rõ nguyên nhân";
            if (IsVietnamese(ex.Message)) return ex.Message.TrimEnd('.');
            try { Logger.Warn("shown to the user in Vietnamese: " + ex.GetType().Name + ": " + ex.Message); } catch (Exception) { }
            for (var e = ex; e != null; e = e.InnerException)
            {
                string r = Known(e);
                if (r != null) return r;
            }
            return "lỗi ngoài dự tính (" + ex.GetType().Name + "), chi tiết nằm trong log";
        }

        private static string Known(Exception e)
        {
            if (AcadRx.IsMatch(e.Message ?? "")) return "AutoCAD báo lỗi " + e.Message;   // mã của AutoCAD (eLockViolation…): giữ để tra
            string type = e.GetType().Name;   // so theo tên: Core không tham chiếu thư viện mạng / AutoCAD
            switch (e)
            {
                case FileNotFoundException _: return "không tìm thấy file";
                case DirectoryNotFoundException _: return "không tìm thấy thư mục";
                case DriveNotFoundException _: return "không tìm thấy ổ đĩa";
                case PathTooLongException _: return "đường dẫn quá dài";
                case UnauthorizedAccessException _: return "Windows không cho phép (không đủ quyền, hoặc file chỉ đọc)";
                case InvalidDataException _: return "file hỏng hoặc sai định dạng";
                case OperationCanceledException _: return "đã hủy hoặc quá thời gian chờ";
                case TimeoutException _: return "quá thời gian chờ";
                case OutOfMemoryException _: return "máy hết bộ nhớ";
                case System.ComponentModel.Win32Exception w:
                    switch (w.NativeErrorCode)
                    {
                        case 2: case 3: return "không tìm thấy file hoặc chương trình";
                        case 5: return "Windows không cho phép (không đủ quyền)";
                        case 1155: return "máy chưa có chương trình mở loại file này";
                        case 1223: return "đã hủy";
                        default: return "Windows báo lỗi số " + w.NativeErrorCode;
                    }
                case IOException _:
                    switch (e.HResult & 0xFFFF)
                    {
                        case 32: case 33: return "file đang được chương trình khác mở";
                        case 39: case 112: return "ổ đĩa đã đầy";
                        case 80: case 183: return "file đã có sẵn";
                        case 53: case 59: case 64: case 67: return "mất kết nối tới ổ mạng";
                        default: return type == "IOException" ? "không đọc / ghi được (file đang mở ở chương trình khác, hoặc ổ đĩa / ổ mạng có vấn đề)" : null;
                    }
            }
            if (type == "HttpRequestException" || type == "WebException" || type == "SocketException") return "không kết nối được mạng, hoặc máy chủ không trả lời";
            if (type == "AuthenticationException") return "không lập được kết nối an toàn (kiểm tra ngày giờ của máy, tường lửa)";
            if (type == "COMException" || type == "ExternalException") return "Windows hoặc AutoCAD đang bận, thử lại sau vài giây";
            return null;
        }

        /// <summary>
        /// Lỗi của một lệnh hiện ở mục Thao tác: bỏ mã lỗi và tên lệnh nội bộ; câu còn sót tiếng Anh thì thay bằng câu theo mã lỗi.
        /// </summary>
        public static string ForStep(string error)
        {
            string s = (error ?? "").Trim();
            string code = null;
            var m = CodeRx.Match(s);
            if (m.Success) { code = m.Groups[1].Value; s = s.Substring(m.Length); }
            s = ToolRx.Replace(s, "");
            if (IsVietnamese(s)) return char.ToUpperInvariant(s[0]) + s.Substring(1);
            if (s.StartsWith("LAYER_NOT_IN_STANDARD", StringComparison.Ordinal)) return "Layer này không có trong chuẩn đang dùng; CAD phải chọn layer khác";
            if (s.Length > 0) try { Logger.Info("tool error shown by code: " + error); } catch (Exception) { }
            switch (code)
            {
                case ErrorCodes.InvalidParams: return "Thông số lệnh chưa đúng";
                case ErrorCodes.EntityNotFound: return "Không tìm thấy đối tượng (đã xóa hoặc không có)";
                case ErrorCodes.LayerNotFound: return "Không tìm thấy layer";
                case ErrorCodes.BlockNotFound: return "Không tìm thấy block";
                case ErrorCodes.Locked: return "Layer hoặc bản vẽ đang khóa";
                case ErrorCodes.Timeout: return "AutoCAD chưa trả lời kịp (đang có lệnh chạy dở hoặc hộp thoại mở)";
                case ErrorCodes.TooManyEntities: return "Quá nhiều đối tượng cho một lần";
                case ErrorCodes.UnknownTool: return "Không có lệnh này";
                case ErrorCodes.ReadOnly: return "Đang bật Chỉ xem nên không sửa bản vẽ";
                default: return "Lệnh không chạy được";
            }
        }
    }
}
