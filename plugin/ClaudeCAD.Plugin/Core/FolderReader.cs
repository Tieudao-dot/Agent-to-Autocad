using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Lỗi người dùng đọc được (hiện cho Claude / khách), không phải lỗi chương trình.</summary>
    public sealed class FolderException : Exception
    {
        public FolderException(string message) : base(message) { }
    }

    public sealed class FolderFile
    {
        public string Path;   // tương đối so với thư mục gắn, dùng "/"
        public long Bytes;
        public long Ticks;    // giờ sửa (UTC)
        public string Kind;   // xem DocFormats.KindOf
    }

    /// <summary>File / thư mục có thật mà không được đọc, kèm lý do nói được với khách.</summary>
    public sealed class FolderSkip
    {
        public string Path;
        public string Reason;
        /// <summary>Plugin cố ý không đọc (thư mục quy tắc của plugin, file / thư mục ẩn, file chứa khóa, file tạm), không phải tài liệu đọc lỗi.</summary>
        public bool ByRule;
    }

    public sealed class FolderListing
    {
        public readonly List<FolderFile> Files = new List<FolderFile>();
        public bool Truncated;   // còn file chưa liệt kê (quá MaxFiles hoặc quá sâu)
        public int Skipped;      // file / thư mục bị bỏ qua (ẩn, file khóa, liên kết)
        public readonly List<FolderSkip> SkippedItems = new List<FolderSkip>();   // từng thứ bị bỏ qua / chưa liệt kê, kèm lý do

        internal void Skip(string path, string reason, bool byRule = false) { Skipped++; SkippedItems.Add(new FolderSkip { Path = path, Reason = reason, ByRule = byRule }); }
    }

    public sealed class FolderChunk
    {
        public string Text = "";
        public int Part = 1;
        public int Parts = 1;
        public string Kind;
        /// <summary>Lưu ý cho Claude: bảng / ảnh bị bỏ, trang trống, các sheet…</summary>
        public readonly List<string> Notes = new List<string>();
        public List<string> Sheets;   // xlsx
        public int? PageCount;        // pdf
        public bool Whole;            // đoạn này đã là cả file (pdf: từ trang 1 tới hết); các loại khác: Parts == 1
        public bool Unreadable;       // file có thật nhưng chưa đọc được (scan…): Text là lý do, KHÔNG phải nội dung
        public string ImagePath;      // file ảnh: đường dẫn đầy đủ đã kiểm (FolderTools thu nhỏ / nén rồi gửi Claude xem)
    }

    public sealed class FolderHit
    {
        public string Path;
        public int Part;
        public string Snippet;
    }

    /// <summary>
    /// Đọc file trong thư mục khách gắn vào đoạn chat ("Thư mục làm việc"). CHỈ ĐỌC: không có hàm nào ghi, sửa, xóa.
    /// Mọi đường dẫn từ Claude đi qua <see cref="Resolve"/>: chặn "..", đường dẫn tuyệt đối, symlink / junction ra ngoài.
    /// </summary>
    public static class FolderReader
    {
        public const int MaxFiles = 2000;
        public const int MaxDepth = 12;
        public const long MaxFileBytes = 20L * 1024 * 1024;
        public const int ChunkChars = 25000;
        public const int MaxSearchHits = 40;
        public const int MaxSearchFiles = 60;

        /// <summary>Thư mục chặn thêm (thư mục plugin…) — đặt lúc khởi động; test thêm vào được.</summary>
        public static readonly List<string> ExtraBlocked = new List<string>();

        private static readonly string[] SecretExt = { ".pem", ".key", ".pfx", ".p12", ".ppk", ".kdbx" };

        // ------------------------------------------------------------------ kiểm thư mục được chọn

        /// <summary>null = chọn được; còn lại là lý do (tiếng Việt) không cho chọn.</summary>
        public static string CheckRoot(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "chưa chọn thư mục";
            string full;
            try { full = Normalize(path); }
            catch (Exception) { return "đường dẫn không hợp lệ"; }
            if (!Directory.Exists(full)) return "thư mục không tồn tại";
            string rootOfDrive = System.IO.Path.GetPathRoot(full) ?? "";
            if (rootOfDrive.Length == 0 || SamePath(full, rootOfDrive)) return "không chọn cả ổ đĩa — hãy chọn một thư mục dự án cụ thể";
            if (IsReparse(full)) return "thư mục là liên kết (shortcut / junction), hãy chọn thư mục thật";
            var exact = new List<string>();   // chặn đúng thư mục này
            var inside = new List<string>();  // chặn thư mục này và mọi thư mục con
            Add(exact, Environment.SpecialFolder.UserProfile);
            Add(exact, Environment.SpecialFolder.MyDocuments);
            Add(exact, Environment.SpecialFolder.Desktop);
            Add(inside, Environment.SpecialFolder.Windows);
            Add(inside, Environment.SpecialFolder.System);
            Add(inside, Environment.SpecialFolder.ProgramFiles);
            Add(inside, Environment.SpecialFolder.ProgramFilesX86);
            Add(inside, Environment.SpecialFolder.CommonApplicationData);
            Add(inside, Environment.SpecialFolder.ApplicationData);
            Add(inside, Environment.SpecialFolder.LocalApplicationData);
            foreach (var x in ExtraBlocked) if (!string.IsNullOrWhiteSpace(x)) inside.Add(Normalize(x));
            foreach (var b in exact) if (SamePath(full, b)) return "thư mục này quá rộng (gốc thư mục người dùng / Documents / Desktop) — hãy chọn thư mục dự án bên trong";
            foreach (var b in inside) if (IsSameOrInside(full, b)) return "thư mục hệ thống / chương trình / dữ liệu ứng dụng, không dùng làm thư mục làm việc";
            // thư mục CHỨA thư mục người dùng / hệ thống / dữ liệu ứng dụng / plugin (vd. C:\Users): Claude sẽ với tới chúng qua thư mục con
            foreach (var b in exact.Concat(inside)) if (IsSameOrInside(b, full)) return "thư mục này chứa thư mục người dùng / hệ thống / dữ liệu ứng dụng — hãy chọn thư mục dự án cụ thể";
            return null;
        }

        private static void Add(List<string> l, Environment.SpecialFolder f)
        {
            string p;
            try { p = Environment.GetFolderPath(f); } catch (Exception) { return; }
            if (string.IsNullOrWhiteSpace(p)) return;
            try { l.Add(Normalize(p)); } catch (Exception) { }
        }

        // ------------------------------------------------------------------ đường dẫn

        /// <summary>Đường dẫn tương đối của Claude → đường dẫn đầy đủ trong thư mục gắn. Ném FolderException nếu ra ngoài.</summary>
        public static string Resolve(string root, string rel)
        {
            string r = CheckRoot(root);
            if (r != null) throw new FolderException("Thư mục làm việc không dùng được: " + r + ".");
            if (string.IsNullOrWhiteSpace(rel)) throw new FolderException("Thiếu đường dẫn file.");
            rel = rel.Trim();
            if (rel.IndexOf('\0') >= 0) throw new FolderException("Đường dẫn không hợp lệ.");
            if (System.IO.Path.IsPathRooted(rel) || rel.StartsWith("/") || rel.StartsWith("\\") || (rel.Length > 1 && rel[1] == ':'))
                throw new FolderException("Chỉ nhận đường dẫn tương đối trong thư mục làm việc (lấy từ folder_list).");
            var parts = rel.Split('/', '\\');
            if (parts.Any(s => s == ".."))
                throw new FolderException("Không được dùng \"..\": chỉ đọc file trong thư mục làm việc.");
            string rootFull = Normalize(root);
            string full = Normalize(System.IO.Path.Combine(rootFull, string.Join(System.IO.Path.DirectorySeparatorChar.ToString(), parts.Where(s => s.Length > 0 && s != "."))));
            if (!IsSameOrInside(full, rootFull)) throw new FolderException("Đường dẫn nằm ngoài thư mục làm việc.");
            // không đi qua symlink / junction nào trên đường từ thư mục gắn tới file
            string cur = rootFull;
            foreach (var seg in full.Substring(rootFull.Length).Split(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar).Where(s => s.Length > 0))
            {
                cur = System.IO.Path.Combine(cur, seg);
                // thư mục / file ẩn hoặc kiểu bí mật ở BẤT KỲ cấp nào (.git, .ssh, .vscode, thư mục Hidden…): folder_list không
                // liệt kê thì đọc theo đường dẫn gõ tay cũng không được
                if (IsSkippedName(seg)) throw new FolderException("Đường dẫn đi qua thư mục / file ẩn hoặc chứa khóa, không đọc.");
                if (File.Exists(cur) || Directory.Exists(cur))
                {
                    if (IsReparse(cur)) throw new FolderException("Đường dẫn đi qua liên kết (symlink / junction), không đọc.");
                    if (IsHidden(cur)) throw new FolderException("Đường dẫn đi qua thư mục / file ẩn, không đọc.");
                    if (IsSkippedName(LongName(cur))) throw new FolderException("File chứa khóa / mật khẩu, không đọc.");
                }
            }
            return full;
        }

        private static bool IsReparse(string path)
        {
            try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
            catch (Exception) { return false; }
        }

        private static string Normalize(string p)
        {
            string f = System.IO.Path.GetFullPath(p);
            // gốc ổ đĩa giữ nguyên ("D:\"): cắt "\" thì "D:" là thư mục hiện hành của ổ D, không phải gốc ổ
            string root = System.IO.Path.GetPathRoot(f);
            if (!string.IsNullOrEmpty(root) && f.Length <= root.Length) return f;
            string t = f.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
            return t.Length == 0 ? f : t;
        }

        private static StringComparison Cmp => System.IO.Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        private static bool SamePath(string a, string b) => string.Equals(a.TrimEnd('\\', '/'), b.TrimEnd('\\', '/'), Cmp);

        private static bool IsSameOrInside(string path, string dir)
        {
            string d = dir.TrimEnd('\\', '/');
            if (string.Equals(path.TrimEnd('\\', '/'), d, Cmp)) return true;
            return path.StartsWith(d + System.IO.Path.DirectorySeparatorChar, Cmp) || path.StartsWith(d + System.IO.Path.AltDirectorySeparatorChar, Cmp);
        }

        // ------------------------------------------------------------------ file nào được thấy

        /// <summary>File / thư mục không bao giờ liệt kê hay đọc: ẩn, .env, khóa riêng, chứng chỉ.</summary>
        public static bool IsSkippedName(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            string n = name.ToLowerInvariant();
            if (n.StartsWith(".")) return true;                       // .env, .git, .ssh, file ẩn kiểu Unix
            if (n.StartsWith("~$")) return true;                      // file khóa tạm của Office
            if (n == "thumbs.db" || n == "desktop.ini") return true;
            if (RuleExport.IsFolderName(name)) return true;          // file quy tắc plugin tự xuất (FB-3): không đọc lại chính nó
            if (n.StartsWith("id_rsa") || n.StartsWith("id_ed25519") || n.StartsWith("id_ecdsa") || n.StartsWith("id_dsa")) return true;
            if (n.Contains(".env.") || n.EndsWith(".env")) return true;
            string ext = System.IO.Path.GetExtension(n);
            return SecretExt.Contains(ext);
        }

        /// <summary>Tên dài của file / thư mục (tên ngắn kiểu 8.3 "XENV~1.TXT" → "x.env.txt"); không đổi nếu không lấy được.</summary>
        internal static string LongName(string path)
        {
            string name = System.IO.Path.GetFileName(path);
            if (name.IndexOf('~') < 0) return name;
            try
            {
                var dir = new DirectoryInfo(System.IO.Path.GetDirectoryName(path) ?? ".");
                var hit = dir.GetFileSystemInfos(name).FirstOrDefault();
                return hit?.Name ?? name;
            }
            catch (Exception) { return name; }
        }

        /// <summary>
        /// Ném FolderException khi file không được đọc hoặc không có (FB-32). Tên thuộc loại bị chặn (.env, khóa…) luôn nhận cùng một câu dù file có
        /// hay không, để không lộ file bí mật có tồn tại; chỉ khi chắc chắn không có file mới nói là không có.
        /// </summary>
        internal static void CheckReadable(string full)
        {
            const string blocked = "File này không được đọc (file ẩn hoặc file chứa khóa / mật khẩu).";
            const string missing = "Không có file này (sai tên, hoặc đã bị xóa / dời chỗ): lấy đúng tên từ folder_list.";
            if (IsSkippedName(System.IO.Path.GetFileName(full)) || IsSkippedName(LongName(full))) throw new FolderException(blocked);
            try { File.GetAttributes(full); }
            catch (FileNotFoundException) { throw new FolderException(missing); }
            catch (DirectoryNotFoundException) { throw new FolderException(missing); }
            catch (Exception) { throw new FolderException(blocked); }   // không đủ quyền, mất ổ mạng…: không đọc được
            if (IsHidden(full)) throw new FolderException(blocked);
            if (!File.Exists(full)) throw new FolderException(missing);   // là thư mục
        }

        internal static bool IsHidden(string path)
        {
            try { return (File.GetAttributes(path) & (FileAttributes.Hidden | FileAttributes.System)) != 0; }
            catch (Exception) { return true; }
        }

        public static string KindOf(string name) => DocFormats.KindOf(name);

        // ------------------------------------------------------------------ liệt kê

        /// <summary>Liệt kê file đọc được (tối đa MaxFiles, sâu MaxDepth cấp), theo thứ tự tên. sub = thư mục con (tùy chọn).</summary>
        public static FolderListing List(string root, string sub = null)
        {
            string start = string.IsNullOrWhiteSpace(sub) ? Resolve(root, ".") : Resolve(root, sub);
            if (!Directory.Exists(start)) throw new FolderException("Không có thư mục con này trong thư mục làm việc.");
            string rootFull = Normalize(root);
            var res = new FolderListing();
            Walk(start, rootFull, 1, res);
            return res;
        }

        private static void Walk(string dir, string rootFull, int depth, FolderListing res)
        {
            string[] subdirs, files;
            try
            {
                files = Directory.GetFiles(dir);
                subdirs = Directory.GetDirectories(dir);
            }
            catch (Exception) { res.Skip(Relative(rootFull, dir) + "/", "Windows không cho mở thư mục này, hoặc ổ mạng mất kết nối"); return; }
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            Array.Sort(subdirs, StringComparer.OrdinalIgnoreCase);
            foreach (var f in files)
            {
                string name = System.IO.Path.GetFileName(f);
                string why = SkipReason(name, f);
                if (why != null) { res.Skip(Relative(rootFull, f), why, why != LinkReason); continue; }
                if (res.Files.Count >= MaxFiles)
                {
                    if (!res.Truncated) res.SkippedItems.Add(new FolderSkip { Path = "từ " + Relative(rootFull, f) + " trở đi", Reason = $"thư mục có hơn {MaxFiles} file, phần sau chưa được liệt kê; tách thành thư mục nhỏ hơn" });
                    res.Truncated = true;
                    return;
                }
                long len, ticks;
                try { var fi = new FileInfo(f); len = fi.Length; ticks = fi.LastWriteTimeUtc.Ticks; }
                catch (Exception) { res.Skip(Relative(rootFull, f), "Windows không cho đọc"); continue; }
                res.Files.Add(new FolderFile { Path = Relative(rootFull, f), Bytes = len, Ticks = ticks, Kind = KindOf(name) });
            }
            foreach (var d in subdirs)
            {
                string name = System.IO.Path.GetFileName(d);
                string why = SkipReason(name, d);
                if (why != null) { res.Skip(Relative(rootFull, d) + "/", why, why != LinkReason); continue; }
                if (depth >= MaxDepth)
                {
                    res.SkippedItems.Add(new FolderSkip { Path = Relative(rootFull, d) + "/", Reason = $"thư mục sâu hơn {MaxDepth} cấp, chưa được liệt kê" });
                    res.Truncated = true;
                    continue;
                }
                Walk(d, rootFull, depth + 1, res);
                if (res.Files.Count >= MaxFiles && res.Truncated) return;
            }
        }

        private const string LinkReason = "là liên kết (shortcut / junction), không đi theo";   // có thể là tài liệu của khách: vẫn tính là chưa xem

        /// <summary>Vì sao một file / thư mục không được đọc; null = đọc được.</summary>
        private static string SkipReason(string name, string full)
        {
            if (IsSkippedName(name))
            {
                if (RuleExport.IsFolderName(name)) return "thư mục quy tắc do plugin tự tạo";
                string n = name.ToLowerInvariant();
                if (n.StartsWith("~$") || n == "thumbs.db" || n == "desktop.ini") return "file tạm của Office / Windows";
                return SecretExt.Contains(System.IO.Path.GetExtension(n)) || n.Contains(".env") || n.StartsWith("id_") ? "file chứa khóa / mật khẩu, không đọc" : "file / thư mục ẩn, không đọc";
            }
            if (IsReparse(full)) return LinkReason;
            return IsHidden(full) ? "file / thư mục ẩn, không đọc" : null;
        }

        private static string Relative(string rootFull, string full) =>
            full.Substring(rootFull.Length).TrimStart('\\', '/').Replace('\\', '/');

        // ------------------------------------------------------------------ đọc

        /// <summary>
        /// Đọc một file. part = đoạn (1…) của chữ dài; sheet = tên hoặc số thứ tự (xlsx); page = trang (pdf; mỗi lần tối đa
        /// vài trang vừa một đoạn). Ném FolderException cho mọi lỗi người dùng đọc được.
        /// </summary>
        public static FolderChunk Read(string root, string rel, int part = 1, string sheet = null, int? page = null)
        {
            return ReadFile(Resolve(root, rel), part, sheet, page);
        }

        /// <summary>
        /// Đọc một file đã biết đường dẫn đầy đủ (đã được kiểm: file trong thư mục làm việc qua <see cref="Resolve"/>, hoặc file
        /// khách tự đính kèm vào tin nhắn). Cùng quy tắc tên file / dung lượng / loại file như <see cref="Read"/>.
        /// </summary>
        public static FolderChunk ReadFile(string full, int part = 1, string sheet = null, int? page = null)
        {
            string name = System.IO.Path.GetFileName(full);
            CheckReadable(full);
            long len = new FileInfo(full).Length;
            if (len > MaxFileBytes) throw new FolderException($"File nặng {len / 1024 / 1024} MB, quá giới hạn {MaxFileBytes / 1024 / 1024} MB nên không đọc.");
            string kind = KindOf(name);
            if (kind == "docx" || kind == "xlsx" || kind == "pptx") DocFormats.RefuseOle(full);
            FolderChunk c;
            switch (kind)
            {
                case "text": c = Chunk(ReadText(full), part); break;
                case "docx": c = ReadDocx(full, part); break;
                case "data": case "pptx": case "rtf": case "html":
                    var notes = new List<string>();
                    c = Chunk(PlainOf(kind, full, notes), part);
                    c.Notes.AddRange(notes);
                    break;
                case "xlsx": c = ReadXlsxChunk(full, part, sheet); break;
                case "pdf": c = ReadPdf(full, part, page); break;
                case "image":
                    c = new FolderChunk { ImagePath = full };
                    break;
                case "cad":
                    throw new FolderException("Đây là bản vẽ CAD: đọc bằng folder_cad_profile (hồ sơ) / folder_cad_entities (đối tượng), không dùng folder_read.");
                default:
                    string advice = DocFormats.Advice(name);
                    throw new FolderException($"Chưa đọc được loại file \"{System.IO.Path.GetExtension(name)}\"" +
                        (advice != null ? ". Cách chuyển: " + advice + "." : " (đọc được: " + DocFormats.SupportedList + ")."));
            }
            c.Kind = kind;
            return c;
        }

        /// <summary>Chữ của file data / pptx / rtf / html (dùng chung cho đọc và chỉ mục tìm kiếm).</summary>
        internal static string PlainOf(string kind, string full, List<string> notes)
        {
            switch (kind)
            {
                case "pptx": return PptxText.Read(full, notes);
                case "rtf": return RtfText.Read(full, notes);
                case "html": return HtmlText.Read(full);
                default:
                    string n = DocFormats.DataNote(full);
                    if (n != null) notes?.Add(n);
                    return DocFormats.ReadData(full);
            }
        }

        /// <summary>Chia chữ dài thành các đoạn ~ChunkChars, cắt ở cuối dòng.</summary>
        public static List<string> Split(string text)
        {
            var parts = new List<string>();
            if (string.IsNullOrEmpty(text)) { parts.Add(""); return parts; }
            int i = 0;
            while (i < text.Length)
            {
                int end = Math.Min(text.Length, i + ChunkChars);
                if (end < text.Length)
                {
                    int nl = text.LastIndexOf('\n', end - 1, Math.Min(end - i, 2000));
                    if (nl > i) end = nl + 1;
                }
                parts.Add(text.Substring(i, end - i));
                i = end;
            }
            return parts;
        }

        private static FolderChunk Chunk(string text, int part)
        {
            var parts = Split(text);
            if (part < 1 || part > parts.Count) throw new FolderException($"Không có đoạn {part}: file này có {parts.Count} đoạn.");
            return new FolderChunk { Text = parts[part - 1], Part = part, Parts = parts.Count };
        }

        // ------------------------------------------------------------------ text

        public static string ReadText(string path)
        {
            byte[] b = File.ReadAllBytes(path);
            return DecodeText(b);
        }

        /// <summary>BOM → UTF-8 chặt → Windows-1258 (tiếng Việt cũ) → Latin-1.</summary>
        public static string DecodeText(byte[] b)
        {
            if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) return Encoding.UTF8.GetString(b, 3, b.Length - 3);
            if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
            if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2);
            try { return new UTF8Encoding(false, true).GetString(b); }
            catch (DecoderFallbackException) { }
            catch (ArgumentException) { }
            try
            {
#if !NETFRAMEWORK
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
#endif
                return Encoding.GetEncoding(1258).GetString(b);
            }
            catch (Exception) { return Encoding.GetEncoding(28591).GetString(b); }
        }

        // ------------------------------------------------------------------ docx

        private static FolderChunk ReadDocx(string path, int part)
        {
            var r = DocxToMarkdown.Convert(path);
            // "nội dung dài hơn giới hạn skill" không áp dụng cho đọc tài liệu: vẫn dùng chữ đã chuyển
            bool tooLongForSkill = r.Error != null && r.Error.StartsWith("nội dung dài", StringComparison.Ordinal) && !string.IsNullOrEmpty(r.Markdown);
            if (r.Error != null && !tooLongForSkill) throw new FolderException("Không đọc được file Word: " + r.Error + ".");
            var c = Chunk(r.Markdown, part);
            foreach (var d in r.Dropped) c.Notes.Add("Bỏ qua: " + d);
            return c;
        }

        // ------------------------------------------------------------------ xlsx

        private static readonly XNamespace Sml = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly XNamespace RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace PkgRel = "http://schemas.openxmlformats.org/package/2006/relationships";
        private const long MaxEntryBytes = 120L * 1024 * 1024;

        public sealed class SheetInfo { public string Name; public string Entry; }

        public static List<SheetInfo> XlsxSheets(ZipArchive zip)
        {
            var list = new List<SheetInfo>();
            var wb = zip.GetEntry("xl/workbook.xml");
            if (wb == null) throw new FolderException("Không phải file Excel .xlsx (thiếu xl/workbook.xml).");
            var rels = new Dictionary<string, string>();
            var re = zip.GetEntry("xl/_rels/workbook.xml.rels");
            if (re != null)
                using (var s = re.Open())
                    foreach (var rel in XDocument.Load(s).Root.Elements(PkgRel + "Relationship"))
                    {
                        string target = (string)rel.Attribute("Target") ?? "";
                        target = target.TrimStart('/');
                        rels[(string)rel.Attribute("Id") ?? ""] = target.StartsWith("xl/", StringComparison.Ordinal) ? target : "xl/" + target;
                    }
            using (var s = wb.Open())
                foreach (var sh in XDocument.Load(s).Root.Descendants(Sml + "sheet"))
                {
                    string id = (string)sh.Attribute(RelNs + "id") ?? "";
                    string entry;
                    if (!rels.TryGetValue(id, out entry)) entry = "xl/worksheets/sheet" + (list.Count + 1) + ".xml";
                    list.Add(new SheetInfo { Name = (string)sh.Attribute("name") ?? ("Sheet" + (list.Count + 1)), Entry = entry });
                }
            return list;
        }

        private static FolderChunk ReadXlsxChunk(string path, int part, string sheet)
        {
            try
            {
                using (var zip = ZipFile.OpenRead(path))
                {
                    var sheets = XlsxSheets(zip);
                    if (sheets.Count == 0) throw new FolderException("File Excel không có sheet nào.");
                    SheetInfo pick = null;
                    if (string.IsNullOrWhiteSpace(sheet)) pick = sheets[0];
                    else
                    {
                        pick = sheets.FirstOrDefault(x => string.Equals(x.Name, sheet.Trim(), StringComparison.OrdinalIgnoreCase));
                        int n;
                        if (pick == null && int.TryParse(sheet.Trim(), out n) && n >= 1 && n <= sheets.Count) pick = sheets[n - 1];
                        if (pick == null) throw new FolderException("Không có sheet \"" + sheet + "\". Các sheet: " + string.Join(", ", sheets.Select(x => x.Name)) + ".");
                    }
                    var entry = zip.GetEntry(pick.Entry);
                    if (entry == null) throw new FolderException("Sheet \"" + pick.Name + "\" bị hỏng (thiếu dữ liệu).");
                    if (entry.Length > MaxEntryBytes) throw new FolderException("Sheet quá lớn để đọc.");
                    var shared = SharedStrings(zip);
                    var dateStyles = XlsxDateStyles(zip);
                    var sb = new StringBuilder();
                    int rows = 0, merged;
                    foreach (var r in SheetRows(entry, shared, dateStyles, out merged)) { sb.Append(r.Value).Append('\n'); rows++; }
                    var chunk = Chunk(sb.ToString(), part);
                    chunk.Sheets = sheets.Select(x => x.Name).ToList();
                    chunk.Notes.Add("Sheet \"" + pick.Name + "\", " + rows + " dòng, các ô cách nhau bằng \" | \"; công thức hiện giá trị đã lưu.");
                    if (sheets.Count > 1) chunk.Notes.Add("File có " + sheets.Count + " sheet; đọc sheet khác bằng tham số sheet.");
                    if (merged > 0) chunk.Notes.Add("Sheet có " + merged + " vùng ô gộp: giá trị nằm ở ô đầu của vùng, các ô còn lại trong vùng để trống.");
                    return chunk;
                }
            }
            catch (InvalidDataException) { throw new FolderException("Không đọc được file Excel (file hỏng hoặc không phải .xlsx)."); }
            catch (System.Xml.XmlException) { throw new FolderException("Nội dung file Excel bị hỏng."); }
        }

        // ngày / giờ của Excel: ô lưu số serial, kiểu hiển thị nằm trong styles.xml (cellXfs → numFmtId)
        private static readonly int[] BuiltinDateFmt = { 14, 15, 16, 17, 18, 19, 20, 21, 22, 45, 46, 47 };

        /// <summary>Chỉ số kiểu ô (thuộc tính s) có định dạng ngày / giờ.</summary>
        private static HashSet<int> XlsxDateStyles(ZipArchive zip)
        {
            var set = new HashSet<int>();
            try
            {
                var st = zip.GetEntry("xl/styles.xml");
                if (st == null || st.Length > MaxEntryBytes) return set;
                XElement root;
                using (var s = st.Open()) root = XDocument.Load(s).Root;
                var custom = new Dictionary<int, string>();
                foreach (var nf in root.Elements(Sml + "numFmts").Elements(Sml + "numFmt"))
                {
                    int id;
                    if (int.TryParse((string)nf.Attribute("numFmtId"), out id)) custom[id] = (string)nf.Attribute("formatCode") ?? "";
                }
                int i = 0;
                foreach (var xf in root.Elements(Sml + "cellXfs").Elements(Sml + "xf"))
                {
                    int fid;
                    if (int.TryParse((string)xf.Attribute("numFmtId"), out fid))
                    {
                        string code;
                        if (BuiltinDateFmt.Contains(fid) || (custom.TryGetValue(fid, out code) && IsDateFormat(code))) set.Add(i);
                    }
                    i++;
                }
            }
            catch (Exception) { set.Clear(); }   // không đọc được kiểu ô: giữ số như cũ
            return set;
        }

        /// <summary>Mã định dạng tùy chỉnh có ký tự ngày / giờ (d m y h s) ngoài dấu nháy và ngoặc vuông.</summary>
        public static bool IsDateFormat(string code)
        {
            if (string.IsNullOrEmpty(code)) return false;
            bool quote = false, bracket = false;
            foreach (char ch in code)
            {
                if (ch == '"') { quote = !quote; continue; }
                if (quote) continue;
                if (ch == '[') { bracket = true; continue; }
                if (ch == ']') { bracket = false; continue; }
                if (bracket) continue;
                char l = char.ToLowerInvariant(ch);
                if (l == 'd' || l == 'm' || l == 'y' || l == 'h' || l == 's') return true;
            }
            return false;
        }

        /// <summary>Số serial Excel → "dd/MM/yyyy" (kèm giờ nếu có phần lẻ); không đổi được thì giữ nguyên chữ.</summary>
        public static string SerialToDate(string v)
        {
            double d;
            if (!double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) return v;
            if (d < 0 || d >= 2958466) return v;   // ngoài khoảng ngày hợp lệ của Excel
            try
            {
                var dt = DateTime.FromOADate(d);
                bool hasTime = d - Math.Floor(d) > 1e-9;
                if (d < 1) return dt.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
                return dt.ToString(hasTime ? "dd/MM/yyyy HH:mm" : "dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
            }
            catch (Exception) { return v; }
        }

        private static List<string> SharedStrings(ZipArchive zip)
        {
            var shared = new List<string>();
            var ss = zip.GetEntry("xl/sharedStrings.xml");
            if (ss == null) return shared;
            if (ss.Length > MaxEntryBytes) throw new FolderException("File Excel quá lớn để đọc.");
            using (var s = ss.Open())
                shared = XDocument.Load(s).Root.Elements(Sml + "si").Select(si => string.Concat(si.Descendants(Sml + "t").Select(t => t.Value))).ToList();
            return shared;
        }

        /// <summary>Các dòng có chữ của một sheet: (số dòng Excel, các ô nối bằng " | ").</summary>
        /// <remarks>Ô ngày / giờ hiện ngày thật (dateStyles từ XlsxDateStyles); merged = số vùng ô gộp của sheet.</remarks>
        private static IEnumerable<KeyValuePair<int, string>> SheetRows(ZipArchiveEntry entry, List<string> shared, HashSet<int> dateStyles, out int merged)
        {
            var list = new List<KeyValuePair<int, string>>();
            using (var s = entry.Open())
            {
                var sheetRoot = XDocument.Load(s).Root;
                merged = sheetRoot.Elements(Sml + "mergeCells").Elements(Sml + "mergeCell").Count();
                foreach (var row in sheetRoot.Descendants(Sml + "row"))
                {
                    var cells = new List<string>();
                    foreach (var c in row.Elements(Sml + "c"))
                    {
                        int col = ColumnIndex((string)c.Attribute("r"), cells.Count);
                        while (cells.Count < col) cells.Add("");
                        string v = (string)c.Element(Sml + "v") ?? string.Concat(c.Descendants(Sml + "t").Select(t => t.Value));
                        int si;
                        if ((string)c.Attribute("t") == "s" && int.TryParse(v, out si) && si >= 0 && si < shared.Count) v = shared[si];
                        else if (string.IsNullOrEmpty((string)c.Attribute("t")) || (string)c.Attribute("t") == "n")
                        {
                            // ô số có định dạng ngày / giờ: hiện ngày thật thay vì số serial (45000 → 15/03/2023); dùng chung cho đọc, gửi file, chỉ mục
                            int sid;
                            if (dateStyles.Count > 0 && int.TryParse((string)c.Attribute("s"), out sid) && dateStyles.Contains(sid)) v = SerialToDate(v);
                        }
                        cells.Add((v ?? "").Replace('\n', ' ').Replace('\r', ' ').Trim());
                    }
                    if (cells.All(x => x.Length == 0)) continue;
                    int rn;
                    if (!int.TryParse((string)row.Attribute("r"), out rn)) rn = list.Count + 1;
                    list.Add(new KeyValuePair<int, string>(rn, string.Join(" | ", cells)));
                }
            }
            return list;
        }

        /// <summary>Mọi dòng có chữ của mọi sheet (chỉ mục tìm kiếm): (sheet, số dòng, chữ). Tối đa maxRows dòng.</summary>
        public static List<Tuple<string, int, string>> ReadXlsxRows(string fullPath, int maxRows, List<string> gaps = null)
        {
            var res = new List<Tuple<string, int, string>>();
            try
            {
                using (var zip = ZipFile.OpenRead(fullPath))
                {
                    var shared = SharedStrings(zip);
                    var dateStyles = XlsxDateStyles(zip);
                    int media = zip.Entries.Count(x => x.FullName.StartsWith("xl/media/", StringComparison.OrdinalIgnoreCase));
                    int charts = zip.Entries.Count(x => x.FullName.StartsWith("xl/charts/chart", StringComparison.OrdinalIgnoreCase));
                    if (media + charts > 0) gaps?.Add("chưa xem " + (media > 0 ? media + " ảnh" : "") + (media > 0 && charts > 0 ? ", " : "") + (charts > 0 ? charts + " biểu đồ" : "") + " trong file");
                    foreach (var sh in XlsxSheets(zip))
                    {
                        var entry = zip.GetEntry(sh.Entry);
                        if (entry == null || entry.Length > MaxEntryBytes)
                        {
                            gaps?.Add("sheet \"" + sh.Name + "\" " + (entry == null ? "bị hỏng" : "quá lớn") + ", chưa đọc được");
                            continue;
                        }
                        int mergedCells;
                        foreach (var r in SheetRows(entry, shared, dateStyles, out mergedCells))
                        {
                            if (res.Count >= maxRows) return res;
                            res.Add(Tuple.Create(sh.Name, r.Key, r.Value));
                        }
                    }
                }
            }
            catch (InvalidDataException) { throw new FolderException("Không đọc được file Excel (file hỏng hoặc không phải .xlsx)."); }
            catch (System.Xml.XmlException) { throw new FolderException("Nội dung file Excel bị hỏng."); }
            return res;
        }

        private static int ColumnIndex(string r, int fallback)
        {
            if (string.IsNullOrEmpty(r)) return fallback;
            int n = 0;
            foreach (char ch in r)
            {
                if (!char.IsLetter(ch)) break;
                n = n * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
            }
            return Math.Max(0, n - 1);
        }

        // ------------------------------------------------------------------ pdf

        /// <summary>PDF có chữ: mỗi đoạn là một cụm trang liên tiếp vừa ~ChunkChars; page = trang bắt đầu (bỏ qua part).</summary>
        private static FolderChunk ReadPdf(string path, int part, int? page)
        {
            var probe = PdfText.Read(path, 1, 1);
            if (probe.Error != null) throw new FolderException(probe.Error + ".");
            int total = probe.PageCount;
            if (total == 0) throw new FolderException("File PDF không có trang nào.");
            // xét 3 trang đầu: cả 3 trống thì coi là bản scan
            var head = PdfText.Read(path, 1, Math.Min(3, total));
            // ba trang đầu là ảnh (bìa, chữ ký…) chưa phải bản scan: xét hết các trang rồi mới kết luận
            if (head.Scanned && (total <= 3 || PdfText.Read(path, 4, total).Scanned))
                return new FolderChunk { Unreadable = true, Kind = "pdf", PageCount = total, Text = "File scan (ảnh chụp từng trang, không có chữ): chưa đọc được. Không suy đoán nội dung; báo khách cần bản PDF có chữ hoặc file Word / Excel." };
            int startPage = page ?? 1;
            if (startPage < 1 || startPage > total) throw new FolderException($"File PDF có {total} trang; trang {startPage} không có.");
            if (page == null && part > 1) startPage = StartPageOfPart(path, total, part);
            var c = new FolderChunk { PageCount = total, Part = part };
            var sb = new StringBuilder();
            int p = startPage;
            for (; p <= total; p++)
            {
                var pg = PdfText.Read(path, p, p);
                string t = pg.Pages.Count > 0 ? pg.Pages[0] : "";
                if (sb.Length > 0 && sb.Length + t.Length > ChunkChars) break;
                sb.Append("--- Trang ").Append(p).Append(" ---\n");
                if (t.Length == 0) sb.Append("(trang không có chữ — có thể là ảnh)\n");
                else sb.Append(t.Length > ChunkChars ? t.Substring(0, ChunkChars) + "\n[trang dài, đã cắt]" : t).Append('\n');
            }
            c.Text = sb.ToString();
            c.Whole = startPage == 1 && p > total;
            c.Notes.Add($"PDF {total} trang; đoạn này từ trang {startPage} đến {p - 1}." + (p <= total ? $" Đọc tiếp bằng page={p}." : " Hết file."));
            return c;
        }

        private static int StartPageOfPart(string path, int total, int part)
        {
            int p = 1, cur = 1;
            while (cur < part && p <= total)
            {
                int used = 0;
                for (; p <= total; p++)
                {
                    int l = (PdfText.Read(path, p, p).Pages.FirstOrDefault() ?? "").Length + 20;
                    if (used > 0 && used + l > ChunkChars) break;
                    used += l;
                }
                cur++;
            }
            if (p > total) throw new FolderException($"File PDF {total} trang không có đoạn {part}.");
            return p;
        }

        // ------------------------------------------------------------------ tìm chữ

        /// <summary>Tìm chữ (không phân biệt hoa thường) trong các file chữ / docx / xlsx / pdf có chữ; bỏ qua file không đọc được.</summary>
        /// <summary>
        /// Tìm không phân biệt hoa thường VÀ dấu tiếng Việt ("phong chay" khớp "phòng cháy", "d" khớp "đ"). Vị trí trả về là vị trí
        /// trong chữ gốc (đ → d giữ nguyên độ dài) để cắt đoạn trích đúng chỗ. Dùng khi chỉ mục chưa lập xong (folder_search).
        /// </summary>
        public static int IndexOfLoose(string text, string query, int start)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query) || start >= text.Length) return -1;
            string D(string s) => s.Replace('đ', 'd').Replace('Đ', 'D');
            return System.Globalization.CultureInfo.InvariantCulture.CompareInfo.IndexOf(D(text), D(query), start,
                System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace);
        }

        public static List<FolderHit> Search(string root, string query, out int filesSearched, Func<string, bool> allow = null)
        {
            filesSearched = 0;
            if (string.IsNullOrWhiteSpace(query) || query.Trim().Length < 2) throw new FolderException("Từ cần tìm quá ngắn.");
            query = query.Trim();
            var hits = new List<FolderHit>();
            foreach (var f in List(root).Files)
            {
                if (allow != null && !allow(f.Path)) continue;
                if (hits.Count >= MaxSearchHits || filesSearched >= MaxSearchFiles) break;
                if (f.Kind == "other" || f.Kind == "image" || f.Kind == "cad" || f.Bytes > MaxFileBytes) continue;
                filesSearched++;
                try
                {
                    int part = 1, parts = 1;
                    do
                    {
                        var c = Read(root, f.Path, part);
                        if (c.Unreadable || c.ImagePath != null) break;
                        parts = c.Parts;
                        int idx = 0;
                        while (hits.Count < MaxSearchHits && (idx = IndexOfLoose(c.Text, query, idx)) >= 0)
                        {
                            int a = Math.Max(0, idx - 60), z = Math.Min(c.Text.Length, idx + query.Length + 60);
                            hits.Add(new FolderHit { Path = f.Path, Part = part, Snippet = c.Text.Substring(a, z - a).Replace('\n', ' ').Replace('\r', ' ') });
                            idx += query.Length;
                            if (hits.Count(h => h.Path == f.Path && h.Part == part) >= 3) break;
                        }
                        part++;
                    } while (part <= parts && part <= 8 && f.Kind != "pdf" && hits.Count < MaxSearchHits);
                }
                catch (FolderException) { }
                catch (IOException) { }
            }
            return hits;
        }
    }
}
