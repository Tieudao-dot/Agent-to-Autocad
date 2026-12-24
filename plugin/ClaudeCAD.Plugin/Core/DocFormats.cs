using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Bảng đuôi file đọc được (FB-7, docs/nghien-cuu-duoi-file-xay-dung.md): một nơi duy nhất cho thư mục dự án, file đính kèm,
    /// chỉ mục tìm kiếm và hộp chọn file. Loại không đọc được có câu hướng dẫn xuất sang loại đọc được.
    /// </summary>
    public static class DocFormats
    {
        private static readonly string[] TextExt = { ".txt", ".md", ".csv", ".tsv", ".log", ".json" };
        private static readonly string[] ImageExt = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff" };
        // cùng cấu trúc .docx / .xlsx; macro bên trong không bao giờ được mở hay chạy
        private static readonly string[] WordExt = { ".docx", ".docm", ".dotx", ".dotm" };
        private static readonly string[] ExcelExt = { ".xlsx", ".xlsm", ".xltx", ".xltm" };
        private static readonly string[] SlideExt = { ".pptx", ".pptm", ".ppsx", ".potx" };
        private static readonly string[] CadExt = { ".dwg", ".dxf", ".dwt", ".dws" };

        /// <summary>File chữ do phần mềm kỹ thuật xuất ra: đọc nguyên văn, kèm một dòng cho biết là file gì.</summary>
        private static readonly Dictionary<string, string> Data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".e2k"] = "mô hình ETABS dạng chữ", [".$et"] = "mô hình ETABS dạng chữ (bản sao tự lưu)",
            [".s2k"] = "mô hình SAP2000 dạng chữ", [".$2k"] = "mô hình SAP2000 dạng chữ (bản sao tự lưu)",
            [".f2k"] = "mô hình SAFE dạng chữ", [".std"] = "mô hình STAAD.Pro", [".mgt"] = "mô hình MIDAS dạng chữ",
            [".inp"] = "file số liệu đầu vào (EPANET / SWMM hoặc phần mềm tính toán khác)", [".xer"] = "tiến độ Primavera P6",
            [".xml"] = "dữ liệu XML (LandXML, tiến độ, báo cáo…)", [".geojson"] = "dữ liệu bản đồ GeoJSON", [".kml"] = "dữ liệu Google Earth",
            [".pnt"] = "danh sách điểm khảo sát", [".nez"] = "danh sách điểm khảo sát", [".ies"] = "số liệu phân bố ánh sáng của đèn",
            [".lin"] = "định nghĩa kiểu đường AutoCAD", [".pat"] = "định nghĩa mẫu hatch AutoCAD",
            [".lsp"] = "mã AutoLISP (chỉ đọc, không chạy)", [".scr"] = "script AutoCAD (chỉ đọc, không chạy)",
        };

        /// <summary>text | data | docx | xlsx | pptx | rtf | html | pdf | image | cad | other</summary>
        public static string KindOf(string name)
        {
            string ext = Ext(name);
            if (TextExt.Contains(ext)) return "text";
            if (WordExt.Contains(ext)) return "docx";
            if (ExcelExt.Contains(ext)) return "xlsx";
            if (SlideExt.Contains(ext)) return "pptx";
            if (ext == ".pdf") return "pdf";
            if (ext == ".rtf") return "rtf";
            if (ext == ".html" || ext == ".htm") return "html";
            if (ImageExt.Contains(ext)) return "image";
            if (CadExt.Contains(ext)) return "cad";   // bản vẽ gốc: folder_cad_profile / folder_cad_entities
            return Data.ContainsKey(ext) ? "data" : "other";
        }

        /// <summary>File chữ / tài liệu / số liệu đọc bằng folder_read hoặc đính kèm được (không kể ảnh, bản vẽ).</summary>
        public static bool IsDocument(string name)
        {
            string k = KindOf(name);
            return k != "other" && k != "image" && k != "cad";
        }

        public static string DataNote(string name) =>
            Data.TryGetValue(Ext(name), out var d) ? "File " + Ext(name) + ": " + d + "; đọc nguyên văn, chưa tóm tắt." : null;

        /// <summary>Danh sách ngắn cho câu báo lỗi.</summary>
        public const string SupportedList = "Word .docx, Excel .xlsx / .xlsm, PowerPoint .pptx, PDF có chữ, .rtf, .html, .csv, .txt, .md, " +
                                            "file chữ của phần mềm kỹ thuật (.e2k, .s2k, .std, .xml…)";

        /// <summary>Cách chuyển một loại chưa đọc được sang loại đọc được; null = không có gợi ý riêng.</summary>
        public static string Advice(string name)
        {
            switch (Ext(name))
            {
                case ".doc": case ".dot": return "Mở bằng Word, Lưu thành .docx";
                case ".xls": case ".xlt": case ".xlsb": return "Mở bằng Excel, Lưu thành .xlsx";
                case ".ppt": case ".pps": return "Mở bằng PowerPoint, Lưu thành .pptx";
                case ".odt": return "Mở bằng Word hoặc LibreOffice, Lưu thành .docx";
                case ".ods": return "Mở bằng Excel hoặc LibreOffice, Lưu thành .xlsx";
                case ".rvt": case ".rfa": case ".rte": return "Trong Revit, xuất bản vẽ ra .dwg, bảng thống kê ra .csv / .txt";
                case ".nwd": case ".nwf": case ".nwc": return "Trong Navisworks, xuất báo cáo ra .html hoặc .xml";
                case ".pln": case ".pla": return "Trong ArchiCAD, xuất ra .dwg hoặc PDF";
                case ".db1": return "Trong Tekla, xuất bản vẽ ra .dwg, báo cáo ra .csv / .xlsx";
                case ".ifc": return "Mở bằng phần mềm BIM, xuất bản vẽ ra .dwg, bảng khối lượng ra .xlsx";
                case ".edb": return "Trong ETABS, xuất mô hình ra file chữ .e2k";
                case ".sdb": return "Dùng file .$2k nằm cạnh file .sdb, hoặc trong SAP2000 xuất ra .s2k";
                case ".fdb": return "Trong SAFE, xuất mô hình ra file chữ .f2k";
                case ".mgb": return "Trong MIDAS, xuất ra file chữ .mgt";
                case ".rtd": return "Trong Robot, xuất bảng kết quả ra .xlsx hoặc .csv";
                case ".dgn": return "Trong AutoCAD, dùng lệnh DGNIMPORT rồi lưu thành .dwg";
                case ".skp": case ".3dm": return "Xuất ra .dwg từ phần mềm gốc";
                case ".dwf": case ".dwfx": return "Dùng file .dwg gốc hoặc bản PDF";
                case ".mpp": return "Trong Microsoft Project, lưu thành .xlsx hoặc .xml";
                case ".kmz": return "Trong Google Earth, lưu thành .kml";
                case ".zip": case ".rar": case ".7z": return "Giải nén ra thư mục, chọn các file cần dùng bên trong";
                case ".heic": case ".heif": case ".webp": case ".avif": return "Mở ảnh, lưu (hoặc chụp lại màn hình) thành .jpg / .png";
                case ".msg": case ".eml": return "Mở thư, in ra PDF hoặc lưu file đính kèm trong thư ra ngoài";
                default: return null;
            }
        }

        /// <summary>Bộ lọc của hộp chọn file đính kèm.</summary>
        public static string DialogFilter
        {
            get
            {
                string P(IEnumerable<string> e) => string.Join(";", e.Select(x => "*" + x));
                var office = WordExt.Concat(ExcelExt).Concat(SlideExt).Concat(new[] { ".pdf", ".rtf", ".html", ".htm", ".csv", ".tsv", ".txt", ".md", ".json", ".log" }).ToList();
                return "Tài liệu (Word, Excel, PowerPoint, PDF, chữ)|" + P(office) +
                       "|File chữ của phần mềm kỹ thuật (ETABS, SAP2000, SAFE, STAAD, XML…)|" + P(Data.Keys) +
                       "|Mọi file (*.*)|*.*";
            }
        }

        private static string Ext(string name)
        {
            try { return Path.GetExtension(name ?? "").ToLowerInvariant(); }
            catch (ArgumentException) { return ""; }
        }

        /// <summary>File .docx / .xlsx / .pptx thật là file nén; mở đầu kiểu OLE nghĩa là có mật khẩu hoặc là định dạng cũ đổi đuôi.</summary>
        public static bool IsOle(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                return fs.ReadByte() == 0xD0 && fs.ReadByte() == 0xCF && fs.ReadByte() == 0x11 && fs.ReadByte() == 0xE0;
        }

        public static void RefuseOle(string path)
        {
            if (IsOle(path))
                throw new FolderException("File " + Ext(path) + " này có mật khẩu hoặc là định dạng cũ đổi đuôi, chưa đọc được. Bỏ mật khẩu / lưu lại đúng định dạng mới.");
        }

        /// <summary>Đọc file chữ của phần mềm; file nhị phân mang đuôi trùng thì báo, không đổ ký tự rác cho CAD.</summary>
        public static string ReadData(string path)
        {
            byte[] b = File.ReadAllBytes(path);
            bool utf16 = b.Length >= 2 && ((b[0] == 0xFF && b[1] == 0xFE) || (b[0] == 0xFE && b[1] == 0xFF));
            if (!utf16 && Array.IndexOf(b, (byte)0, 0, Math.Min(b.Length, 8192)) >= 0)
                throw new FolderException("File " + Ext(path) + " này là dạng nhị phân, không phải file chữ, chưa đọc được. Xuất lại từ phần mềm gốc ra dạng chữ, .csv hoặc PDF.");
            return FolderReader.DecodeText(b);
        }

        /// <summary>Bảng mã Windows theo số; không có thì null.</summary>
        internal static Encoding CodePage(int cp)
        {
            try
            {
#if !NETFRAMEWORK
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
#endif
                return Encoding.GetEncoding(cp);
            }
            catch (Exception) { return null; }
        }
    }
}
