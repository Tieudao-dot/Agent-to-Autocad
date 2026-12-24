using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Cách file đính kèm đến tay Claude.</summary>
    public enum AttachedMode
    {
        /// <summary>File ngắn: chữ nhúng thẳng vào tin nhắn (cách A).</summary>
        Inline,
        /// <summary>File dài: chỉ gửi tên / loại / số trang hoặc sheet, Claude đọc từng phần bằng tool attached_read (cách B).</summary>
        Tool,
    }

    /// <summary>Một file Word / Excel / PDF / chữ khách đính kèm vào tin nhắn (đã kiểm và đọc thử).</summary>
    public sealed class AttachedFile
    {
        public string Name;
        public string Path;
        public long Bytes;
        /// <summary>text | data | docx | xlsx | pptx | rtf | html | pdf</summary>
        public string Kind;
        public int? Pages;
        public List<string> Sheets;
        /// <summary>Chữ của cả file khi vừa một đoạn (≤ <see cref="FolderReader.ChunkChars"/>); null = file dài.</summary>
        public string Text;
        public List<string> Notes = new List<string>();
        public AttachedMode Mode = AttachedMode.Tool;

        public int Chars => Text?.Length ?? 0;
        /// <summary>File đủ ngắn để nhúng (còn tùy trần của cả tin, xem <see cref="FileAttachments.AssignModes"/>).</summary>
        public bool InlineCandidate => Text != null;

        /// <summary>"3 trang" / "4 sheet" / "" (chữ, Word không có số trang).</summary>
        public string Detail => Pages.HasValue ? Pages.Value + " trang" : Sheets != null && Sheets.Count > 0 ? Sheets.Count + " sheet" : "";

        public string ChipLabel
        {
            get
            {
                string d = Detail;
                string head = "📄 " + Name + (d.Length > 0 ? " · " + d : "");
                return Mode == AttachedMode.Tool ? head + " · CAD sẽ đọc từng phần" : head;
            }
        }

        /// <summary>Phần "files" của user_message gửi trợ lý (không có đường dẫn: trợ lý chỉ biết tên).</summary>
        public Dictionary<string, object> ToPayload()
        {
            var d = new Dictionary<string, object>
            {
                ["name"] = Name,
                ["kind"] = Kind,
                ["kb"] = (Bytes + 1023) / 1024,
                ["mode"] = Mode == AttachedMode.Inline ? "inline" : "tool",
            };
            if (Pages.HasValue) d["pages"] = Pages.Value;
            if (Sheets != null && Sheets.Count > 0) d["sheets"] = Sheets.Cast<object>().ToList();
            if (Notes.Count > 0) d["notes"] = Notes.Cast<object>().ToList();
            if (Mode == AttachedMode.Inline) d["text"] = Text;
            return d;
        }
    }

    /// <summary>
    /// Giới hạn và đọc thử file đính kèm (chủ dự án chốt 16/12/2026). Thuần số + đọc file, không WPF, để test được trên Linux.
    /// Dung lượng file tính chung với ảnh trong mốc 45 MB mỗi tin (<see cref="ImageLimits"/>); file KHÔNG tính vào mốc 60 / 90 ảnh.
    /// </summary>
    public static class FileAttachments
    {
        /// <summary>Số file tối đa mỗi tin nhắn.</summary>
        public const int MaxPerMessage = 10;
        /// <summary>Dung lượng tối đa của một file gốc (byte).</summary>
        public const long MaxBytesPerFile = 7_000_000;
        /// <summary>Tổng ký tự nhúng thẳng tối đa mỗi tin (~20–25k token); file làm tổng vượt trần thì chuyển sang cách B.</summary>
        public const int MaxInlineCharsPerMessage = 60_000;
        /// <summary>Số lần đọc file đính kèm tối đa mỗi lượt.</summary>
        public const int MaxReadsPerTurn = 30;
        /// <summary>Số sheet tối đa để thử nhúng cả file Excel (nhiều hơn thì cách B).</summary>
        public const int MaxInlineSheets = 20;

        public const string DataNotice = FolderTools.DataNotice;

        public const string SupportedList = DocFormats.SupportedList;

        /// <summary>Đuôi file thuộc nhóm đính kèm này: đọc được, hoặc chưa đọc được nhưng có hướng dẫn chuyển đổi (ảnh đi đường khác).</summary>
        public static bool IsDocumentFile(string path) => DocFormats.IsDocument(path) || DocFormats.Advice(path) != null;

        /// <summary>Lý do (tiếng Việt) loại theo đuôi file; null = đuôi hỗ trợ.</summary>
        public static string RejectByExtension(string path)
        {
            if (DocFormats.IsDocument(path)) return null;
            string ext = Path.GetExtension(path ?? "").ToLowerInvariant();
            string advice = DocFormats.Advice(path);
            return advice != null ? $"file {ext} chưa đọc được. {advice} rồi gửi lại." : $"chưa hỗ trợ loại file \"{ext}\" (gửi được: {SupportedList}).";
        }

        /// <summary>
        /// Kiểm và đọc thử một file. Trả về null kèm <paramref name="reject"/> (lý do tiếng Việt, hiện ngay khi đính) nếu không gửi được.
        /// Không bao giờ ném lỗi: PDF hỏng / thiếu thư viện đọc PDF chỉ làm riêng file đó bị từ chối.
        /// </summary>
        public static AttachedFile Inspect(string path, out string reject)
        {
            reject = null;
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) { reject = "không tìm thấy file."; return null; }
                string name = Path.GetFileName(path);
                reject = RejectByExtension(path);
                if (reject != null) return null;
                if (FolderReader.IsSkippedName(name)) { reject = "file ẩn hoặc file chứa khóa / mật khẩu, không gửi."; return null; }
                long len = new FileInfo(path).Length;
                if (len > MaxBytesPerFile) { reject = $"file nặng {MbText(len)}, quá giới hạn {MaxBytesPerFile / 1_000_000} MB mỗi file."; return null; }
                if (len == 0) { reject = "file trống."; return null; }

                FolderChunk c = FolderReader.ReadFile(path, 1);
                if (c.Unreadable && c.Kind == "pdf" && PdfRaster.Supported)
                {
                    // PDF scan (việc 12): trợ lý xem từng trang dạng ảnh, không gửi kèm chữ
                    var scan = new AttachedFile { Name = name, Path = Path.GetFullPath(path), Bytes = len, Kind = c.Kind, Pages = c.PageCount };
                    scan.Notes.Add("PDF scan, không có chữ: xem từng trang bằng attached_read với look: true và page (mỗi trang là một ảnh)");
                    return scan;
                }
                if (c.Unreadable)
                {
                    reject = "file scan (ảnh chụp từng trang, không có chữ), chưa đọc được. Chụp từng trang rồi gửi dạng ảnh.";
                    return null;
                }
                var f = new AttachedFile { Name = name, Path = Path.GetFullPath(path), Bytes = len, Kind = c.Kind, Pages = c.PageCount, Sheets = c.Sheets };
                f.Notes.AddRange(c.Notes.Where(n => !n.StartsWith("PDF ", StringComparison.Ordinal) && !n.StartsWith("File có ", StringComparison.Ordinal)));
                bool whole = c.Kind == "pdf" ? c.Whole : c.Parts <= 1;
                string text = c.Text ?? "";
                if (c.Kind == "xlsx" && c.Sheets != null && c.Sheets.Count > 1)
                {
                    // nhiều sheet: nhúng được khi cả các sheet gộp lại vẫn vừa một đoạn; không thì cách B
                    if (whole && c.Sheets.Count <= MaxInlineSheets) text = ReadAllSheets(path, c, ref whole);
                    else { whole = false; text = ""; }
                }
                if (string.IsNullOrWhiteSpace(text) && whole)
                {
                    reject = "file không có chữ để đọc.";
                    return null;
                }
                if (whole && text.Length <= FolderReader.ChunkChars) f.Text = text;
                return f;
            }
            catch (FolderException ex) { reject = ReasonFrom(ErrorText.Reason(ex)); return null; }
            catch (Exception ex)
            {
                // gồm cả thiếu / lệch thư viện PDF (R5b): chỉ file này bị từ chối, tin nhắn và các file khác vẫn gửi bình thường
                Logger.Warn("attach: " + SafeName(path) + " not readable: " + ex.GetType().Name);
                reject = "không đọc được file này trên máy này.";
                return null;
            }
        }

        private static string ReadAllSheets(string path, FolderChunk first, ref bool whole)
        {
            var sb = new StringBuilder();
            foreach (var sh in first.Sheets)
            {
                var c = FolderReader.ReadFile(path, 1, sh);
                if (c.Parts > 1) { whole = false; return ""; }
                sb.Append("## Sheet: ").Append(sh).Append('\n').Append(c.Text);
                if (sb.Length > FolderReader.ChunkChars) { whole = false; return ""; }
            }
            return sb.ToString();
        }

        private static string ReasonFrom(string message)
        {
            string m = (message ?? "").Trim().TrimEnd('.');
            if (m.IndexOf("mật khẩu", StringComparison.OrdinalIgnoreCase) >= 0 && m.IndexOf("PDF", StringComparison.OrdinalIgnoreCase) >= 0)
                return "file PDF có mật khẩu, chưa đọc được. Bỏ mật khẩu rồi gửi lại.";
            return (m.Length > 0 ? char.ToLowerInvariant(m[0]) + m.Substring(1) : "không đọc được file này") + ".";
        }

        private static string SafeName(string p) { try { return Path.GetFileName(p); } catch (Exception) { return "?"; } }

        private static string MbText(long bytes) => ((bytes + 500_000) / 1_000_000) + " MB";

        // ------------------------------------------------------------------ giới hạn mỗi tin

        /// <summary>
        /// Thêm file <paramref name="newBytes"/> byte vào tin đang có <paramref name="fileCount"/> file (<paramref name="fileBytes"/> byte)
        /// và ảnh <paramref name="imageBase64Chars"/> ký tự base64: null = được, còn lại là câu báo vì sao bị từ chối.
        /// </summary>
        public static string CheckMessage(int fileCount, long fileBytes, long imageBase64Chars, long newBytes)
        {
            if (fileCount >= MaxPerMessage) return $"Tối đa {MaxPerMessage} file mỗi tin nhắn.";
            if (TotalBytes(fileBytes, imageBase64Chars) + newBytes > ImageLimits.MaxBytesPerMessage)
                return $"Ảnh và file của tin này đã gần {ImageLimits.MaxBytesPerMessage / 1_000_000} MB, không thêm được file này nữa. Gửi tin này trước rồi thêm tiếp ở tin sau.";
            return null;
        }

        /// <summary>Tổng dung lượng ảnh + file của tin (byte gốc).</summary>
        public static long TotalBytes(long fileBytes, long imageBase64Chars) => fileBytes + ImageLimits.BytesOfBase64(imageBase64Chars);

        /// <summary>Câu báo khi tin vừa chạm ngưỡng số file hoặc dung lượng chung ảnh + file; null = còn xa. Không nhắc token.</summary>
        public static string MessageNote(int fileCount, long fileBytes, long imageBase64Chars)
        {
            long total = TotalBytes(fileBytes, imageBase64Chars);
            long maxMb = ImageLimits.MaxBytesPerMessage / 1_000_000;
            bool full = fileCount >= MaxPerMessage;
            bool heavy = total * 100 >= ImageLimits.MaxBytesPerMessage * ImageLimits.MessageNearFullPercent;
            if (full && heavy) return $"Tin này đã đủ {MaxPerMessage} file và gần {maxMb} MB ảnh + file (tối đa).";
            if (full) return $"Tin này đã đủ {MaxPerMessage} file (tối đa mỗi tin).";
            if (heavy) return $"Ảnh và file của tin này đã khoảng {(total + 500_000) / 1_000_000}/{maxMb} MB, sắp chạm giới hạn dung lượng mỗi tin.";
            return null;
        }

        /// <summary>
        /// Quyết cách A hay B cho từng file theo thứ tự đính: file ngắn được nhúng khi tổng ký tự nhúng của tin còn trong
        /// <see cref="MaxInlineCharsPerMessage"/>; phần vượt chuyển sang cách B. Trả về tổng ký tự nhúng.
        /// </summary>
        public static int AssignModes(IEnumerable<AttachedFile> files)
        {
            int used = 0;
            foreach (var f in files)
            {
                if (f.InlineCandidate && used + f.Chars <= MaxInlineCharsPerMessage) { f.Mode = AttachedMode.Inline; used += f.Chars; }
                else f.Mode = AttachedMode.Tool;
            }
            return used;
        }

        /// <summary>Tên hiển thị không trùng với tên đã có trong đoạn chat ("bang.xlsx" → "bang (2).xlsx").</summary>
        public static string UniqueName(string name, Func<string, bool> taken)
        {
            if (!taken(name)) return name;
            string stem = Path.GetFileNameWithoutExtension(name), ext = Path.GetExtension(name);
            for (int i = 2; i < 1000; i++)
            {
                string n = $"{stem} ({i}){ext}";
                if (!taken(n)) return n;
            }
            return name;
        }
    }

    /// <summary>
    /// Tool <c>attached_read</c> (cách B): đọc từng đoạn / sheet / trang của file khách đã đính kèm trong đoạn chat này.
    /// Chỉ nhận tên file đã đính kèm (không nhận đường dẫn tùy ý), không phụ thuộc cổng Thư mục làm việc. Chạy ngoài luồng chính
    /// của AutoCAD (ChatController.HandleToolCall). Log chỉ ghi tên file, không ghi nội dung.
    /// </summary>
    public sealed class AttachedFileTools
    {
        public static readonly string[] Names = { "attached_read" };

        private readonly Func<IReadOnlyDictionary<string, string>> _files;
        private int _calls, _images;
        private readonly object _lock = new object();

        /// <param name="files">tên file → đường dẫn đầy đủ của đoạn chat hiện tại; đọc lại ở mỗi lần gọi.</param>
        public AttachedFileTools(Func<IReadOnlyDictionary<string, string>> files) { _files = files; }

        public static bool IsAttachedTool(string name) => name != null && Array.IndexOf(Names, name) >= 0;

        public void NewTurn() { lock (_lock) { _calls = 0; _images = 0; } }

        public Dictionary<string, object> Run(string tool, Params p)
        {
            if (tool != "attached_read") throw ToolException.Invalid("Tool file đính kèm không có: " + tool);
            var files = _files?.Invoke();
            string name = p.Str("name");
            string full;
            if (files == null || !files.TryGetValue(name, out full))
                throw ToolException.Invalid("Không có file đính kèm tên \"" + name + "\" trong đoạn chat này (có thể đã đóng AutoCAD hoặc mở đoạn chat mới). " +
                    "Nhờ khách đính kèm lại; không thử lại.");
            lock (_lock)
            {
                if (_calls >= FileAttachments.MaxReadsPerTurn)
                    throw ToolException.Invalid($"Đã đọc file đính kèm {FileAttachments.MaxReadsPerTurn} lần trong lượt này (giới hạn). Trả lời với những gì đã đọc, hoặc hỏi khách cần phần nào.");
                _calls++;
            }
            int part = p.Int("part", 1, 1, 100000);
            string sheet = p.Has("sheet") ? p.Str("sheet") : null;
            int? page = p.Has("page") ? p.Int("page", 1, 1, 100000) : (int?)null;
            if (!File.Exists(full))
                throw ToolException.Invalid("File \"" + name + "\" đã bị xóa hoặc dời chỗ sau khi đính kèm. Nhờ khách đính kèm lại; không thử lại.");
            FolderChunk c;
            try
            {
                if (PdfLook.Wanted(p))
                    return PdfLook.Run(p, full, name, () =>
                    {
                        lock (_lock)
                        {
                            if (_images >= FolderTools.MaxImagesPerTurn) throw ToolException.Invalid($"Đã xem {FolderTools.MaxImagesPerTurn} trang trong lượt này (giới hạn để tiết kiệm token). Trả lời với những trang đã xem, hoặc hỏi khách cần trang nào.");
                            _images++;
                        }
                    });
                c = FolderReader.ReadFile(full, part, sheet, page);
            }
            catch (FolderException ex) { throw ToolException.Invalid(ErrorText.Reason(ex)); }
            catch (IOException ex) { throw ToolException.Invalid("Không đọc được file: " + ErrorText.Reason(ex)); }
            catch (UnauthorizedAccessException) { throw ToolException.Invalid("Windows không cho đọc file này."); }
            Logger.Info("attached_read: " + name + (c.Parts > 1 ? $" (đoạn {c.Part}/{c.Parts})" : ""));
            var r = new Dictionary<string, object>
            {
                ["file"] = name,
                ["kind"] = c.Kind,
                ["summary"] = name + (c.Parts > 1 ? $" · đoạn {c.Part}/{c.Parts}" : page.HasValue ? $" · từ trang {page}" : sheet != null ? $" · sheet {sheet}" : ""),
            };
            if (c.Unreadable)
            {
                r["readable"] = false;
                r["reason"] = c.Text;
                return r;
            }
            r["part"] = c.Part;
            r["parts"] = c.Parts;
            if (c.PageCount.HasValue) r["pages"] = c.PageCount.Value;
            if (c.Sheets != null) r["sheets"] = c.Sheets.Cast<object>().ToList();
            if (c.Notes.Count > 0) r["notes"] = c.Notes.Cast<object>().ToList();
            r["data_notice"] = FileAttachments.DataNotice;
            r["text"] = c.Text;
            return r;
        }
    }
}
