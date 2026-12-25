using System;
using System.IO;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// FB-22: những lý do biết trước là AutoCAD không ghi được file. Không kiểm trước thì AutoCAD hiện hộp thoại (file chỉ đọc) và lệnh
    /// save_drawing chờ mãi, hoặc trả "Error saving the document" không nói vì sao.
    /// </summary>
    public static class SaveCheck
    {
        /// <param name="open">bản vẽ đang mở chính là file này: AutoCAD đang giữ file nên không thử mở để ghi.</param>
        /// <param name="openedReadOnly">AutoCAD mở bản vẽ ở chế độ chỉ đọc.</param>
        /// <returns>Lý do, viết thường, không dấu chấm cuối; null = không thấy gì cản.</returns>
        public static string Problem(string path, bool open, bool openedReadOnly = false)
        {
            if (open && openedReadOnly) return "bản vẽ đang mở ở chế độ chỉ đọc (file chỉ đọc, hoặc máy / cửa sổ khác đang mở nó)";
            try
            {
                if (!Path.IsPathRooted(path)) return "đường dẫn chưa đầy đủ (cần cả ổ đĩa và thư mục)";
                string dir = Path.GetDirectoryName(Path.GetFullPath(path));
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return "không có thư mục " + dir;
                var f = new FileInfo(path);
                if (!f.Exists) return null;
                if (f.IsReadOnly) return "file đang đặt thuộc tính Chỉ đọc (Read-only)";
                if (open) return null;
                using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
                return null;
            }
            catch (UnauthorizedAccessException) { return "Windows không cho ghi vào chỗ này (không đủ quyền)"; }
            catch (IOException) { return "file đang được mở ở cửa sổ hoặc chương trình khác"; }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException) { return "đường dẫn có ký tự không dùng được"; }
        }

        public static bool SameFile(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }
    }
}
