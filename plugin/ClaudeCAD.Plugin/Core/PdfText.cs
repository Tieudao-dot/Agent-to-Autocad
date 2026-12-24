using System;
using System.Collections.Generic;
using System.Text;
using UglyToad.PdfPig;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Chữ của một file PDF theo trang (PdfPig, Apache-2.0). Chỉ lấy chữ có sẵn trong file, không OCR.</summary>
    public sealed class PdfPages
    {
        public int PageCount;
        /// <summary>Chữ các trang đã đọc (trang trống = "").</summary>
        public readonly List<string> Pages = new List<string>();
        /// <summary>Số trang đã đọc không có chữ nào (ảnh quét).</summary>
        public int BlankPages;
        /// <summary>File là bản scan: mọi trang đã xét đều không có chữ.</summary>
        public bool Scanned;
        public string Error;
    }

    public static class PdfText
    {
        /// <summary>Đọc chữ các trang first..last (1-based, gồm cả hai đầu). Không bao giờ ném lỗi.</summary>
        public static PdfPages Read(string path, int first, int last)
        {
            var r = new PdfPages();
            try
            {
                using (var doc = PdfDocument.Open(path))
                {
                    r.PageCount = doc.NumberOfPages;
                    if (first < 1) first = 1;
                    if (last > r.PageCount) last = r.PageCount;
                    Dictionary<int, string> readings = null;
                    for (int n = first; n <= last; n++)
                    {
                        string t = (doc.GetPage(n).Text ?? "").Trim();
                        // trang scan mà trợ lý đã đọc từ ảnh trước đó (việc 12)
                        if (t.Length == 0 && (readings = readings ?? ScanReadings.Load(path)).TryGetValue(n, out var seen)) t = ScanReadings.Mark + "\n" + seen;
                        if (t.Length == 0) r.BlankPages++;
                        r.Pages.Add(t);
                    }
                    r.Scanned = r.PageCount > 0 && r.Pages.Count > 0 && r.BlankPages == r.Pages.Count;
                }
            }
            catch (Exception ex)
            {
                r.Error = ex.GetType().Name.Contains("Encrypt") ? "file PDF có mật khẩu, chưa đọc được" : "không đọc được file PDF (file hỏng hoặc dạng chưa hỗ trợ)";
            }
            return r;
        }

    }
}
