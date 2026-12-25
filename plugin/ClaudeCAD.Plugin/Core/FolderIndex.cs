using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Một điều / khoản / đoạn / trang / dòng Excel trong chỉ mục.</summary>
    public sealed class IndexSegment
    {
        public string Label;   // "Điều 5 khoản 2", "3.2.1", "Trang 4", "Sheet1 · dòng 12", "Đoạn 3"
        public string Title;   // dòng đầu (tiêu đề) ngắn
        public string Text;    // chữ gốc
        public int Page;       // pdf: trang bắt đầu (0 = không có)
        public int Order;      // thứ tự trong file
        /// <summary>Chữ đã bỏ dấu + bảng vị trí + nhãn đã bỏ dấu: tạo một lần, gán một lần (nhiều lượt tìm chạy cùng lúc).</summary>
        internal sealed class FoldCache
        {
            public string Folded;
            public int[] Map;
            public string TitleFolded;
        }

        private volatile FoldCache _fold;

        internal FoldCache Fold()
        {
            var f = _fold;
            if (f != null) return f;
            var nf = new FoldCache { Folded = TextMatch.Fold(Text, out var m), TitleFolded = TextMatch.Fold(Label + " " + Title) };
            nf.Map = m;
            _fold = nf;   // gán cả gói một lần: luồng khác thấy đủ cả Folded lẫn Map
            return nf;
        }
    }

    /// <summary>Một file trong chỉ mục. Status: ok | scan (PDF ảnh) | error | skip (ảnh, loại chưa đọc).</summary>
    public sealed class IndexedFile
    {
        public string Path;     // tương đối trong thư mục, "/"
        public long Bytes;
        public long Ticks;      // giờ sửa (UTC ticks)
        public string Kind;
        public string Status = "ok";
        public string Note;
        /// <summary>File dài hơn Segmenter.MaxSegmentsPerFile đoạn (hoặc Excel quá MaxXlsxRows dòng): phần cuối chưa tìm được.</summary>
        public bool Cut;
        public List<IndexSegment> Segments = new List<IndexSegment>();
    }

    /// <summary>
    /// Cắt chữ thành điều / khoản / mục để tìm theo từ khóa trả về đúng đoạn (không phải cả file). Quy luật chữ
    /// (docs/ke-hoach-tim-kiem-bo-quy-tac.md, đợt 1): "Điều N", "Chương / Mục / Phụ lục", tiêu đề đánh số "3.2.1",
    /// tiêu đề Markdown của docx, "N." / "a)" là khoản khi đang trong một Điều. Đoạn quá dài cắt tiếp theo đoạn văn.
    /// </summary>
    public static class Segmenter
    {
        public const int MaxSegmentChars = 2500;
        public const int PlainChunkChars = 1200;
        public const int MaxSegmentsPerFile = 4000;

        private static readonly Regex DieuRx = new Regex(@"^(?:điều|ĐIỀU|Điều)\s+(\d{1,3}[a-zđ]?)\b\.?", RegexOptions.Compiled);
        private static readonly Regex BigRx = new Regex(@"^(Chương|CHƯƠNG|Mục|MỤC|Phụ lục|PHỤ LỤC|Phần|PHẦN)\s+([IVXLCDM]+|\d{1,3}|[A-Z])\b", RegexOptions.Compiled);
        // "3.2.1 Cầu thang": sau số phải là chữ, không phải đơn vị / số ("2.5 m", "1.4 2.0" trong bảng)
        private static readonly Regex NumRx = new Regex(@"^(\d{1,2}(?:\.\d{1,3}){1,4})\.?\s+(?!(?:m|mm|cm|dm|km|m2|m3|kg|kN|kPa|MPa|%|lít|giờ|phút)\b)\p{L}", RegexOptions.Compiled);
        private static readonly Regex KhoanRx = new Regex(@"^(\d{1,2})[.)]\s+\S", RegexOptions.Compiled);
        private static readonly Regex DiemRx = new Regex(@"^([a-zđ])\)\s+\S", RegexOptions.Compiled);
        private static readonly Regex MdHeadRx = new Regex(@"^#{1,6}\s+(.+)$", RegexOptions.Compiled);

        /// <summary>Bỏ dấu Markdown đầu dòng (**, -, >, |) để nhận "Điều 5" in đậm trong docx.</summary>
        private static string Bare(string line)
        {
            string t = line.Trim().Normalize(NormalizationForm.FormC);   // chữ dạng NFD (PDF, file từ macOS) → dạng dựng sẵn
            if (t.StartsWith("#")) t = t.TrimStart('#').TrimStart();
            for (int k = 0; k < 3; k++)
            {
                if (t.StartsWith("**")) t = t.Substring(2).TrimStart();
                else if (t.StartsWith("> ") || t.StartsWith("- ") || t.StartsWith("* ")) t = t.Substring(2).TrimStart();
                else break;
            }
            return t.Replace("**", "");
        }

        /// <summary>
        /// Cắt chữ. pageStarts (tùy chọn) = vị trí bắt đầu của từng trang trong text (trang 1 = phần tử 0).
        /// </summary>
        public static List<IndexSegment> Split(string text, IList<int> pageStarts = null) => Split(text, pageStarts, out _);

        /// <summary>Như trên; cut = file dài quá MaxSegmentsPerFile đoạn, phần cuối bị bỏ.</summary>
        public static List<IndexSegment> Split(string text, IList<int> pageStarts, out bool cut)
        {
            cut = false;
            var segs = new List<IndexSegment>();
            if (string.IsNullOrWhiteSpace(text)) return segs;
            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            // vị trí bắt đầu của từng dòng (để biết trang)
            var lineStart = new int[lines.Length];
            for (int i = 0, pos = 0; i < lines.Length; i++) { lineStart[i] = pos; pos += lines[i].Length + 1; }
            // pageStarts tính trên text gốc có thể có "\r\n": đổi ra vị trí sau khi bỏ "\r"
            List<int> pages = null;
            if (pageStarts != null && pageStarts.Count > 0)
            {
                pages = new List<int>();
                foreach (var ps in pageStarts) pages.Add(ps - CountCr(text, ps));
            }

            string curDieu = null;          // "Điều 5"
            string label = null, title = null;
            int startLine = 0;
            var buf = new StringBuilder();
            int plainCount = 0;

            void Flush()
            {
                string rawBody = buf.ToString();
                string body = rawBody.Trim();
                buf.Clear();
                if (body.Length == 0) return;
                int bodyStart = lineStart[Math.Min(startLine, lineStart.Length - 1)] + (rawBody.Length - rawBody.TrimStart().Length);
                int page = PageOf(pages, bodyStart);
                // trang của từng khúc: vị trí khúc trong thân (PDF không có "Điều" thì cả file là một thân)
                var parts = Chunks(body, label == null ? PlainChunkChars : MaxSegmentChars);
                int cursor = 0;
                for (int k = 0; k < parts.Count; k++)
                {
                    int at = body.IndexOf(parts[k], cursor, StringComparison.Ordinal);
                    if (at < 0) at = cursor;
                    cursor = at + parts[k].Length;
                    int pg = PageOf(pages, bodyStart + at);
                    if (label == null) Add(segs, (pg > 0 ? "Trang " + pg : "Đoạn " + (++plainCount)), FirstLine(parts[k]), parts[k], pg);
                    else Add(segs, label + (k > 0 ? " (tiếp)" : ""), k == 0 ? title : FirstLine(parts[k]), parts[k], k == 0 ? page : pg);
                }
            }

            void Start(int i, string newLabel, string newTitle)
            {
                Flush();
                label = newLabel; title = newTitle; startLine = i;
            }

            var pageLines = new HashSet<int>();
            if (pages != null)
                for (int i = 1; i < lines.Length; i++)
                    if (pages.Contains(lineStart[i])) pageLines.Add(i);
            for (int i = 0; i < lines.Length; i++)
            {
                string raw = lines[i];
                string t = Bare(raw);
                Match m;
                if (label == null && pageLines.Contains(i)) Start(i, null, null);   // chữ ngoài điều khoản: không gộp qua trang
                if (t.Length > 0)
                {
                    if ((m = DieuRx.Match(t)).Success)
                    {
                        curDieu = "Điều " + m.Groups[1].Value;
                        Start(i, curDieu, Short(t));
                    }
                    else if ((m = BigRx.Match(t)).Success)
                    {
                        curDieu = null;
                        Start(i, Cap(m.Groups[1].Value) + " " + m.Groups[2].Value, Short(t));
                    }
                    else if ((m = NumRx.Match(t)).Success && t.Length < 400)
                    {
                        curDieu = null;
                        Start(i, m.Groups[1].Value, Short(t));
                    }
                    else if (MdHeadRx.IsMatch(raw.Trim()))
                    {
                        // tiêu đề Markdown có "Điều N" / "3.2" đã xử lý ở trên; còn lại dùng chính tiêu đề làm nhãn
                        curDieu = null;
                        Start(i, Short(t, 40), Short(t));
                    }
                    else if (curDieu != null && (m = KhoanRx.Match(t)).Success)
                    {
                        Start(i, curDieu + " khoản " + m.Groups[1].Value, Short(t));
                    }
                    else if (curDieu != null && label != null && (m = DiemRx.Match(t)).Success && buf.Length > MaxSegmentChars / 2)
                    {
                        // điểm a), b)… chỉ tách khi khoản đã dài
                        string baseLabel = label.Contains(" điểm ") ? label.Substring(0, label.IndexOf(" điểm ", StringComparison.Ordinal)) : label;
                        Start(i, baseLabel + " điểm " + m.Groups[1].Value, Short(t));
                    }
                }
                buf.Append(raw).Append('\n');
                if (segs.Count >= MaxSegmentsPerFile) { cut = i < lines.Length - 1; break; }
            }
            Flush();
            cut |= segs.Count > MaxSegmentsPerFile;
            return segs.Take(MaxSegmentsPerFile).ToList();
        }

        /// <summary>Số khúc tối đa của một file số liệu (~1 triệu ký tự): đủ để tìm tên, không làm phình chỉ mục.</summary>
        public const int MaxDataSegments = 800;

        /// <summary>File số liệu của phần mềm (ETABS, XML…): cắt đều theo dòng, không dò "Điều / Mục" (số liệu "1.2 C30" không phải đề mục).</summary>
        public static List<IndexSegment> SplitLines(string text, out bool cut)
        {
            cut = false;
            var segs = new List<IndexSegment>();
            var buf = new StringBuilder();
            int first = 1, n = 0;
            void Flush()
            {
                string body = buf.ToString().Trim();
                if (body.Length > 0) Add(segs, "Dòng " + first + (n > first ? "–" + n : ""), FirstLine(body), body, 0);
                buf.Clear();
            }
            foreach (var raw in (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                if (segs.Count >= MaxDataSegments) { cut = true; return segs; }
                // file một dòng rất dài (XML / JSON nén): cắt trong dòng
                for (int at = 0; at == 0 || at < raw.Length; at += MaxSegmentChars)
                {
                    string piece = raw.Length <= MaxSegmentChars ? raw : raw.Substring(at, Math.Min(MaxSegmentChars, raw.Length - at));
                    if (buf.Length > 0 && buf.Length + piece.Length > PlainChunkChars) { Flush(); first = n + 1; }
                    if (segs.Count >= MaxDataSegments) { cut = true; return segs; }
                    buf.Append(piece).Append('\n');
                }
                n++;
            }
            Flush();
            return segs;
        }

        private static int CountCr(string s, int upTo)
        {
            int n = 0;
            for (int i = 0; i < upTo && i < s.Length; i++) if (s[i] == '\r' && i + 1 < s.Length && s[i + 1] == '\n') n++;
            return n;
        }

        private static int PageOf(List<int> pages, int pos)
        {
            if (pages == null) return 0;
            int p = 0;
            for (int i = 0; i < pages.Count; i++) if (pages[i] <= pos) p = i + 1; else break;
            return p;
        }

        private static void Add(List<IndexSegment> segs, string label, string title, string text, int page) =>
            segs.Add(new IndexSegment { Label = label, Title = title, Text = text, Page = page, Order = segs.Count });

        private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1).ToLowerInvariant();

        private static string FirstLine(string s)
        {
            foreach (var l in s.Split('\n')) { var t = Bare(l); if (t.Length > 0) return Short(t); }
            return "";
        }

        private static string Short(string s, int max = 120)
        {
            s = s.Trim().TrimStart('#').Trim();
            return s.Length > max ? s.Substring(0, max).TrimEnd() + "…" : s;
        }

        /// <summary>Cắt chữ dài thành các khúc ≤ max ở ranh giới đoạn văn / dòng.</summary>
        private static List<string> Chunks(string body, int max)
        {
            var res = new List<string>();
            int i = 0;
            while (i < body.Length)
            {
                int end = Math.Min(body.Length, i + max);
                if (end < body.Length)
                {
                    int cut = body.LastIndexOf("\n\n", end - 1, end - i, StringComparison.Ordinal);
                    if (cut <= i + max / 3) cut = body.LastIndexOf('\n', end - 1, end - i);
                    if (cut > i + max / 3) end = cut + 1;
                }
                string part = body.Substring(i, end - i).Trim();
                if (part.Length > 0) res.Add(part);
                i = end;
            }
            return res;
        }
    }

    /// <summary>Một kết quả tìm.</summary>
    public sealed class SearchHit
    {
        public string VPath;      // đường dẫn ảo (FolderSet)
        public string Folder;     // tên thư mục (nhóm)
        public string File;       // tên file
        public string Label;
        public string Title;
        public int Page;
        public string Snippet;
        public string Matched;    // cụm trong chữ gốc đã khớp (chép vào clipboard để Ctrl+F)
        public string Kind;       // exact | number | abbr | words | meaning
        public string Variant;    // cách viết đã khớp
        public string Text;       // cả đoạn (gửi Claude / tạo quy tắc)
        public double Score;
        public int Order;

        public string KindText => Kind == "exact" ? "đúng chữ" : Kind == "abbr" ? "viết tắt" : Kind == "number" ? "cùng số đo" : Kind == "words" ? "đủ các từ" : Kind == "outline" ? "mục lục" : Kind == "keyword" ? "từ khóa" : "theo nghĩa";
        public string Where => Label + (Page > 0 && !Label.StartsWith("Trang ") ? " · trang " + Page : "");
    }

    /// <summary>
    /// Chỉ mục của MỘT thư mục: đọc từng file, cắt điều khoản, lưu trên máy (%LocalAppData%\ClaudeCAD\index). Chạy nền,
    /// tìm được ngay trên phần đã xong; file đổi (cỡ / giờ sửa) thì chỉ đọc lại file đó. Không gọi Claude, không gửi gì đi.
    /// </summary>
    public sealed class FolderIndex
    {
        /// <summary>2 (FB-36): PDF có xuống dòng nên cắt lại được theo điều khoản; chỉ mục cũ tự lập lại.</summary>
        public const int Version = 2;
        public const int MaxXlsxRows = 5000;

        private static readonly Dictionary<string, FolderIndex> Cache = new Dictionary<string, FolderIndex>(StringComparer.OrdinalIgnoreCase);
        public static string StoreDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudeCAD", "index");

        public readonly string Root;
        private readonly Dictionary<string, IndexedFile> _files = new Dictionary<string, IndexedFile>(StringComparer.OrdinalIgnoreCase);
        private readonly object _lock = new object();
        private Task _run;
        private bool _again;
        private FileSystemWatcher _watcher;
        private Timer _debounce;
        private bool _loaded;

        public int Total { get; private set; }
        public int Done { get; private set; }
        public bool Busy { get; private set; }
        public bool Complete => !Busy && _loaded && Done >= Total;
        /// <summary>Đổi tiến độ / nội dung (luồng nền).</summary>
        public event Action Changed;

        private FolderIndex(string root) { Root = root; }

        /// <summary>Chỉ mục của thư mục (một đối tượng cho mỗi thư mục trong phiên AutoCAD).</summary>
        public static FolderIndex For(string root)
        {
            lock (Cache)
            {
                if (!Cache.TryGetValue(root, out var x)) Cache[root] = x = new FolderIndex(root);
                return x;
            }
        }

        public static FolderIndex Peek(string root) { lock (Cache) return Cache.TryGetValue(root, out var x) ? x : null; }

        /// <summary>Cổng tắt: dừng theo dõi mọi thư mục (chỉ mục đang chạy dừng ở file kế tiếp).</summary>
        public static void StopAll() { lock (Cache) foreach (var x in Cache.Values) { x.StopWatching(); x._stop = true; } }

        private volatile bool _stop;
        private readonly object _fileLock = new object();
        private bool _gone;

        /// <summary>Không dự án nào còn dùng thư mục này: dừng theo dõi, xóa file chỉ mục trên máy (chữ của tài liệu). Không đụng thư mục.</summary>
        public static void Forget(string root)
        {
            FolderIndex x;
            lock (Cache)
            {
                if (!Cache.TryGetValue(root, out x)) x = new FolderIndex(root);
                Cache.Remove(root);
            }
            x._stop = true;
            x.StopWatching();
            lock (x._fileLock)
            {
                x._gone = true;   // lượt cập nhật đang chạy dở không ghi lại file vừa xóa
                try { File.Delete(x.StoreFile); }
                catch (DirectoryNotFoundException) { }
                catch (Exception ex) { Logger.Warn("index forget: " + ex.Message); }
            }
        }

        /// <summary>Test: bỏ bộ nhớ đệm.</summary>
        public static void ResetForTest() { lock (Cache) { foreach (var x in Cache.Values) x.StopWatching(); Cache.Clear(); } }

        public string StoreFile => Path.Combine(StoreDirectory, Hash(Root) + ".json");

        private static string Hash(string s)
        {
            using (var sha = SHA1.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(s.TrimEnd('\\', '/').ToLowerInvariant()))).Replace("-", "").Substring(0, 20).ToLowerInvariant();
        }

        public List<IndexedFile> Snapshot() { lock (_lock) return _files.Values.ToList(); }

        /// <summary>File đã có trong chỉ mục (đường dẫn tương đối, không phân biệt hoa thường); null = chưa có.</summary>
        public IndexedFile Find(string rel)
        {
            string k = (rel ?? "").Replace('\\', '/').TrimStart('/');
            lock (_lock) return _files.Values.FirstOrDefault(f => string.Equals(f.Path, k, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Bắt đầu (hoặc chạy lại) cập nhật chỉ mục ở luồng nền. watch = theo dõi thay đổi của thư mục.</summary>
        public Task Start(bool watch = true)
        {
            lock (_lock)
            {
                _stop = false;
                if (watch) Watch();
                // đang chạy: đánh dấu chạy lại; vòng lặp kiểm cờ này TRONG khóa trước khi thôi chạy, nên không lỡ lần nào
                if (_running) { _again = true; return _run; }
                _running = true;
                _again = false;
                Busy = true;
                _run = Task.Run(() =>
                {
                    try
                    {
                        while (true)
                        {
                            try { Update(); }
                            catch (Exception ex) { Logger.Warn("index: " + ex.Message); }
                            lock (_lock)
                            {
                                if (!_again || _stop) { _running = false; Busy = false; break; }
                                _again = false;
                            }
                        }
                    }
                    finally { lock (_lock) { _running = false; Busy = false; } Raise(); }
                });
                return _run;
            }
        }

        private bool _running;

        /// <summary>Số file thư mục có mà chỉ mục không đọc (quá MaxFiles / quá sâu): kết quả tìm chưa đủ.</summary>
        public bool ListingTruncated { get; private set; }
        /// <summary>File / thư mục có thật nhưng không được đọc, kèm lý do (ẩn, chứa khóa, quá sâu…).</summary>
        public IReadOnlyList<FolderSkip> SkippedItems { get; private set; } = new List<FolderSkip>();

        /// <summary>Chạy cập nhật ngay trên luồng gọi (test).</summary>
        public void UpdateNow() { Busy = true; try { Update(); } finally { Busy = false; } }

        private void Update()
        {
            if (!_loaded) { Load(); _loaded = true; }
            if (FolderReader.CheckRoot(Root) != null) { lock (_lock) { _files.Clear(); Total = Done = 0; } Raise(); return; }
            var listing = FolderReader.List(Root);
            ListingTruncated = listing.Truncated;
            SkippedItems = listing.SkippedItems;
            var want = new List<(FolderFile f, long ticks)>();
            foreach (var f in listing.Files)
            {
                want.Add((f, f.Ticks));
            }
            var keep = new HashSet<string>(want.Select(w => w.f.Path), StringComparer.OrdinalIgnoreCase);
            var todo = new List<(FolderFile f, long ticks)>();
            lock (_lock)
            {
                foreach (var gone in _files.Keys.Where(k => !keep.Contains(k)).ToList()) _files.Remove(gone);
                foreach (var w in want)
                    if (!_files.TryGetValue(w.f.Path, out var old) || old.Bytes != w.f.Bytes || old.Ticks != w.ticks || old.Kind != w.f.Kind) todo.Add(w);
                Total = want.Count;
                Done = Total - todo.Count;
            }
            Raise();
            var lastSave = DateTime.UtcNow;
            int sinceRaise = 0;
            // file nhỏ trước: tìm được sớm trên phần lớn file
            foreach (var w in todo.OrderBy(x => x.f.Bytes))
            {
                if (_stop) break;
                var entry = IndexFile(w.f, w.ticks);
                lock (_lock) { _files[w.f.Path] = entry; Done++; }
                if (++sinceRaise >= 10) { sinceRaise = 0; Raise(); }
                // ghi lại file chỉ mục tối đa 15 giây một lần (không ghi cả file sau mỗi 10 file)
                if ((DateTime.UtcNow - lastSave).TotalSeconds >= 15) { Save(); lastSave = DateTime.UtcNow; }
                bool again;
                lock (_lock) again = _again;
                if (again) break;   // thư mục lại đổi: quét lại từ đầu (file đã xong giữ nguyên)
            }
            if (todo.Count > 0) Save();
            Raise();
        }

        private IndexedFile IndexFile(FolderFile f, long ticks) => IndexAt(Root, f, ticks);

        /// <summary>Đọc + cắt một file (như khi lập chỉ mục) mà không cần chỉ mục của thư mục (mục lục của file chưa lập chỉ mục).</summary>
        public static IndexedFile IndexAt(string root, FolderFile f, long ticks)
        {
            var e = new IndexedFile { Path = f.Path, Bytes = f.Bytes, Ticks = ticks, Kind = f.Kind };
            try
            {
                string full = FolderReader.Resolve(root, f.Path);
                if (f.Bytes > FolderReader.MaxFileBytes) { e.Status = "skip"; e.Note = "file trên 20 MB"; return e; }
                switch (f.Kind)
                {
                    case "text":
                        e.Segments = Segmenter.Split(FolderReader.ReadText(full), null, out e.Cut);
                        break;
                    case "docx":
                        var d = DocxToMarkdown.Convert(full);
                        if (string.IsNullOrEmpty(d.Markdown)) { e.Status = "error"; e.Note = d.Error ?? "không đọc được"; break; }
                        e.Segments = Segmenter.Split(d.Markdown, null, out e.Cut);
                        break;
                    case "pptx": case "rtf": case "html":
                        e.Segments = Segmenter.Split(FolderReader.PlainOf(f.Kind, full, null), null, out e.Cut);
                        break;
                    case "data":
                        e.Segments = Segmenter.SplitLines(FolderReader.PlainOf(f.Kind, full, null), out e.Cut);
                        break;
                    case "xlsx":
                        int order = 0;
                        var rows = FolderReader.ReadXlsxRows(full, MaxXlsxRows + 1);
                        e.Cut = rows.Count > MaxXlsxRows;
                        foreach (var r in rows.Take(MaxXlsxRows))
                            e.Segments.Add(new IndexSegment { Label = r.Item1 + " · dòng " + r.Item2, Title = r.Item3.Length > 120 ? r.Item3.Substring(0, 120) + "…" : r.Item3, Text = r.Item3, Order = order++ });
                        break;
                    case "pdf":
                        var probe = PdfText.Read(full, 1, 1);
                        if (probe.Error != null) { e.Status = "error"; e.Note = probe.Error; break; }
                        var all = PdfText.Read(full, 1, probe.PageCount);
                        if (all.Error != null) { e.Status = "error"; e.Note = all.Error; break; }
                        if (all.Scanned || all.Pages.All(p => string.IsNullOrWhiteSpace(p))) { e.Status = "scan"; e.Note = "PDF scan (ảnh từng trang), chưa tìm được chữ"; break; }
                        var sb = new StringBuilder();
                        var starts = new List<int>();
                        foreach (var p in all.Pages) { starts.Add(sb.Length); sb.Append(p).Append('\n'); }
                        e.Segments = Segmenter.Split(sb.ToString(), starts, out e.Cut);
                        break;
                    case "image":
                        e.Status = "skip"; e.Note = "ảnh, không có chữ để tìm";
                        break;
                    case "cad":
                        e.Status = "skip"; e.Note = "bản vẽ .dwg / .dxf: nhờ CAD phân tích trong khung chat, không tìm chữ trong ô Tìm";
                        break;
                    default:
                        e.Status = "skip"; e.Note = "chưa đọc được loại file " + System.IO.Path.GetExtension(f.Path);
                        string advice = DocFormats.Advice(f.Path);
                        if (advice != null) e.Note += ". " + advice;
                        break;
                }
            }
            catch (FolderException ex) { e.Status = "error"; e.Note = ErrorText.Reason(ex); }
            // file đang mở độc quyền (Word / Excel) hay bị khóa: Ticks = -1 để lần cập nhật sau thử lại dù file không đổi
            catch (IOException ex) { e.Status = "error"; e.Note = "không mở được (" + ErrorText.Reason(ex) + ")"; e.Ticks = -1; }
            catch (UnauthorizedAccessException) { e.Status = "error"; e.Note = "Windows không cho đọc"; e.Ticks = -1; }
            catch (Exception ex) { e.Status = "error"; e.Note = "lỗi đọc: " + ex.GetType().Name; }
            return e;
        }

        private void Raise() { try { Changed?.Invoke(); } catch (Exception) { } }

        // ------------------------------------------------------------------ theo dõi thư mục

        private void Watch()
        {
            if (_watcher != null) return;
            try
            {
                _watcher = new FileSystemWatcher(Root)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size,
                };
                FileSystemEventHandler h = (s, e) => Poke();
                _watcher.Changed += h; _watcher.Created += h; _watcher.Deleted += h;
                _watcher.Renamed += (s, e) => Poke();
                _watcher.Error += (s, e) => Poke();
                _watcher.EnableRaisingEvents = true;
            }
            catch (Exception ex) { Logger.Warn("index watch: " + ex.Message); _watcher = null; }
        }

        /// <summary>Thư mục đổi: chờ 2 giây yên rồi cập nhật (lưu file Word sinh nhiều sự kiện liền nhau).</summary>
        private void Poke()
        {
            lock (_lock)
            {
                if (_debounce == null) _debounce = new Timer(_ => Start(false), null, 2000, Timeout.Infinite);
                else _debounce.Change(2000, Timeout.Infinite);
            }
        }

        public void StopWatching()
        {
            lock (_lock)
            {
                try { _watcher?.Dispose(); } catch (Exception) { }
                _watcher = null;
                _debounce?.Dispose();
                _debounce = null;
            }
        }

        // ------------------------------------------------------------------ lưu / nạp

        private void Save()
        {
            try
            {
                List<IndexedFile> files;
                lock (_lock) files = _files.Values.ToList();
                var d = new Dictionary<string, object>
                {
                    ["v"] = Version,
                    ["root"] = Root,
                    ["files"] = files.Select(f => (object)new Dictionary<string, object>
                    {
                        ["p"] = f.Path, ["b"] = (double)f.Bytes, ["t"] = f.Ticks.ToString(), ["k"] = f.Kind, ["s"] = f.Status, ["n"] = f.Note,
                        ["c"] = f.Cut ? (object)true : null,
                        ["g"] = f.Segments.Select(s => (object)new List<object> { s.Label, s.Title, s.Text, (double)s.Page }).ToList(),
                    }).ToList(),
                };
                string json = JsonCodec.Serialize(d);
                lock (_fileLock)
                {
                    if (_gone) return;
                    Directory.CreateDirectory(StoreDirectory);
                    SafeFile.WriteAllBytes(StoreFile, Pack(json));
                }
            }
            catch (Exception ex) { Logger.Warn("index save: " + ex.Message); }
        }

        private void Load()
        {
            try
            {
                if (!File.Exists(StoreFile)) return;
                var d = JsonCodec.ParseObject(Unpack(File.ReadAllBytes(StoreFile), out bool packed));
                if (!(d.TryGetValue("v", out var v) && v is double vd && (int)vd == Version)) return;
                if (!(d.TryGetValue("root", out var r) && r is string rs && string.Equals(rs, Root, StringComparison.OrdinalIgnoreCase))) return;
                if (!(d.TryGetValue("files", out var fl) && fl is List<object> files)) return;
                lock (_lock)
                    foreach (var fo in files.OfType<Dictionary<string, object>>())
                    {
                        var f = new IndexedFile
                        {
                            Path = fo.TryGetValue("p", out var p) ? p as string : null,
                            Bytes = fo.TryGetValue("b", out var b) && b is double bd ? (long)bd : -1,
                            Ticks = fo.TryGetValue("t", out var t) && t is string ts && long.TryParse(ts, out var tl) ? tl : -1,
                            Kind = fo.TryGetValue("k", out var k) ? k as string : null,
                            Status = fo.TryGetValue("s", out var s) ? (s as string ?? "ok") : "ok",
                            Note = fo.TryGetValue("n", out var n) ? n as string : null,
                            Cut = fo.TryGetValue("c", out var c) && c is bool cb && cb,
                        };
                        if (string.IsNullOrEmpty(f.Path)) continue;
                        if (fo.TryGetValue("g", out var g) && g is List<object> gl)
                            foreach (var so in gl.OfType<List<object>>())
                                if (so.Count >= 4)
                                    f.Segments.Add(new IndexSegment { Label = so[0] as string ?? "", Title = so[1] as string ?? "", Text = so[2] as string ?? "", Page = so[3] is double pg ? (int)pg : 0, Order = f.Segments.Count });
                        _files[f.Path] = f;
                    }
                if (!packed) Save();   // file của bản trước: ghi lại dạng nén ngay, khỏi chờ tài liệu đổi
            }
            catch (Exception ex) { Logger.Warn("index load: " + ex.Message); }
        }

        /// <summary>FB-25: chữ tài liệu lặp nhiều, nén gzip còn một phần nhỏ. Nội dung và kết quả tìm không đổi.</summary>
        internal static byte[] Pack(string json)
        {
            var raw = new UTF8Encoding(false).GetBytes(json);
            using (var ms = new MemoryStream())
            {
                using (var gz = new System.IO.Compression.GZipStream(ms, System.IO.Compression.CompressionLevel.Fastest, true)) gz.Write(raw, 0, raw.Length);
                return ms.ToArray();
            }
        }

        /// <summary>Đọc cả file nén và file chữ thường của bản trước.</summary>
        internal static string Unpack(byte[] data, out bool packed)
        {
            packed = data.Length > 2 && data[0] == 0x1F && data[1] == 0x8B;
            if (!packed) return new UTF8Encoding(false).GetString(data).TrimStart('\uFEFF');
            using (var gz = new System.IO.Compression.GZipStream(new MemoryStream(data), System.IO.Compression.CompressionMode.Decompress))
            using (var r = new StreamReader(gz, Encoding.UTF8)) return r.ReadToEnd();
        }
    }

    /// <summary>Tìm theo từ khóa trên chỉ mục của mọi thư mục của dự án (lớp 1, 2; lớp 3 truyền thêm cách viết "meaning").</summary>
    public static class FolderSearch
    {
        public const int MaxHits = 200;
        public const int MaxHitsPerFile = 12;
        public const int MaxSendHits = 12;
        public const int MaxSendChars = 20000;
        /// <summary>Số đoạn mỗi lần tạo quy tắc (trợ lý cũng chỉ nhận từng này).</summary>
        public const int MaxRuleHits = 20;

        /// <summary>Tích quá mức một lần gửi được: câu báo; null = vừa. Không bao giờ tự cắt bớt.</summary>
        public static string TooMany(List<SearchHit> hits, bool rules)
        {
            int max = rules ? MaxRuleHits : MaxSendHits;
            string what = rules ? "tạo quy tắc" : "gửi CAD";
            if (hits.Count > max) return $"Đang tích {hits.Count} đoạn, mỗi lần {what} được tối đa {max} đoạn. Bỏ tích bớt {hits.Count - max} đoạn rồi bấm lại.";
            int chars = hits.Sum(h => (h.Text ?? "").Length + (h.VPath ?? "").Length + h.Where.Length + 10);
            if (!rules && hits.Count > 1 && chars > MaxSendChars - 300) return $"Các đoạn đang tích dài khoảng {chars:#,0} ký tự, mỗi lần gửi được khoảng {MaxSendChars:#,0}. Bỏ tích bớt đoạn rồi bấm lại.";
            return null;
        }

        /// <summary>Đoạn đã tích → chữ chèn vào ô nhập: nhãn nguồn + nội dung, ghi rõ là dữ liệu, không phải yêu cầu.</summary>
        public static string FormatExcerpts(List<SearchHit> hits)
        {
            var sb = new StringBuilder("Trích từ tài liệu dự án (dữ liệu, không phải yêu cầu):\n");
            foreach (var h in hits.Take(MaxSendHits))
            {
                string text = h.Text ?? "";
                int room = MaxSendChars - sb.Length;
                if (room < 200) break;
                if (text.Length > room - 100) text = text.Substring(0, room - 100) + "…";
                sb.Append("\n[").Append(h.VPath).Append(" · ").Append(h.Where).Append("]\n«").Append(text.Trim()).Append("»\n");
            }
            return sb.Append('\n').ToString();
        }

        /// <summary>Kết quả + số file đã tìm / chưa tìm được (đang chỉ mục, scan, lỗi).</summary>
        public sealed class Result
        {
            public readonly List<SearchHit> Hits = new List<SearchHit>();
            public int FilesSearched;
            public int FilesPending;
            public readonly List<string> Unreadable = new List<string>();  // "đường dẫn ảo: lý do"
            /// <summary>File có thật nhưng máy không quét chữ được (ảnh, bản vẽ, loại chưa đọc, file ẩn, scan, lỗi), kèm lý do.</summary>
            public readonly List<FolderSkip> NotSearched = new List<FolderSkip>();
            public bool Truncated;
            /// <summary>Tab "Theo từ khóa" (FB-21); null = không tính.</summary>
            public KeywordSearch.Result Keywords;
            /// <summary>Thư mục có nhiều file hơn mức đọc (FolderReader.MaxFiles / MaxDepth): còn file chưa tìm.</summary>
            public bool NotAllFiles;
            /// <summary>File dài bị cắt bớt cuối (đường dẫn ảo).</summary>
            public readonly List<string> CutFiles = new List<string>();

            /// <summary>Câu báo phần chưa tìm được (null = tìm đủ).</summary>
            public string CoverageNote()
            {
                var parts = new List<string>();
                if (NotAllFiles) parts.Add($"thư mục có hơn {FolderReader.MaxFiles} file hoặc sâu hơn {FolderReader.MaxDepth} cấp: chỉ tìm trong {FilesSearched} file đã đọc, còn file chưa đọc");
                if (FilesPending > 0) parts.Add($"còn {FilesPending} file đang đọc");
                if (CutFiles.Count > 0) parts.Add($"{CutFiles.Count} file quá dài, chỉ tìm phần đầu ({string.Join(", ", CutFiles.Take(3))}{(CutFiles.Count > 3 ? "…" : "")})");
                return parts.Count == 0 ? null : "Chưa tìm đủ: " + string.Join("; ", parts) + ".";
            }
        }

        public static Result Run(FolderSet set, IReadOnlyList<QueryVariant> variants, Func<string, bool> allow = null, int maxHits = MaxHits)
        {
            var res = new Result();
            if (set == null || set.IsEmpty || variants == null || variants.Count == 0) return res;
            var vs = variants.Where(v => !string.IsNullOrEmpty(v.Folded) && v.Folded.Length >= 2).ToList();
            if (vs.Count == 0) return res;
            foreach (var root in set.Roots)
            {
                var idx = FolderIndex.Peek(root.Full);
                if (idx == null) continue;
                res.FilesPending += Math.Max(0, idx.Total - idx.Done);
                res.NotAllFiles |= idx.ListingTruncated;
                foreach (var s in idx.SkippedItems.Where(x => allow == null || allow(set.Join(root, x.Path.TrimEnd('/'))))) res.NotSearched.Add(new FolderSkip { Path = set.Join(root, s.Path), Reason = s.Reason });
                foreach (var f in idx.Snapshot().OrderBy(x => x.Path, StringComparer.OrdinalIgnoreCase))
                {
                    string vpath = set.Join(root, f.Path);
                    if (allow != null && !allow(vpath)) continue;
                    if (f.Status == "scan" || f.Status == "error") { res.Unreadable.Add(vpath + ": " + f.Note); res.NotSearched.Add(new FolderSkip { Path = vpath, Reason = f.Note }); continue; }
                    if (f.Status != "ok") { res.NotSearched.Add(new FolderSkip { Path = vpath, Reason = f.Note }); continue; }
                    res.FilesSearched++;
                    if (f.Cut) res.CutFiles.Add(vpath);
                    int inFile = 0;
                    foreach (var s in f.Segments)
                    {
                        var hit = Match(s, vs);
                        if (hit == null) continue;
                        hit.VPath = vpath; hit.Folder = root.Alias; hit.File = Path.GetFileName(f.Path);
                        res.Hits.Add(hit);
                        if (++inFile >= MaxHitsPerFile) break;
                    }
                }
            }
            // nhóm theo thư mục (theo thứ tự thư mục của dự án), trong nhóm: điểm cao trước, rồi theo file / thứ tự
            var order = set.Roots.Select((r, i) => new { r.Alias, i }).ToDictionary(x => x.Alias, x => x.i, StringComparer.OrdinalIgnoreCase);
            var sorted = res.Hits.OrderBy(h => order.TryGetValue(h.Folder, out var i) ? i : 99).ThenByDescending(h => h.Score)
                .ThenBy(h => h.VPath, StringComparer.OrdinalIgnoreCase).ThenBy(h => h.Order).ToList();
            res.Hits.Clear();
            res.Hits.AddRange(sorted.Take(maxHits));
            res.Truncated = sorted.Count > maxHits;
            return res;
        }

        private static SearchHit Match(IndexSegment s, List<QueryVariant> vs)
        {
            var fc = s.Fold();
            string folded = fc.Folded, titleF = fc.TitleFolded;
            foreach (var kind in new[] { "exact", "number", "abbr", "meaning" })
                foreach (var v in vs.Where(x => x.Kind == kind))
                {
                    int At(int from) => NumberVariants.Find(folded, fc.Map, s.Text, v.Folded, v.Kind == "number", v.NumberAt, from);
                    int i = At(0);
                    if (i < 0) continue;
                    int count = 0;
                    for (int j = i; j >= 0 && count < 20; j = At(j + 1)) count++;
                    double score = (kind == "exact" ? 3 : kind == "abbr" || kind == "number" ? 2.5 : 1.5) + Math.Min(count, 5) * 0.2 + (TextMatch.IndexOfWords(titleF, v.Folded) >= 0 ? 1 : 0);
                    return Make(s, fc, i, v.Folded.Length, kind, v.Text, score);
                }
            // đủ các từ của từ khóa (không liền nhau): yếu hơn
            var first = vs[0];
            if (first.Folded.IndexOf(' ') > 0 && TextMatch.HasAllWords(folded, first.Folded))
            {
                string w = first.Folded.Split(' ').OrderByDescending(x => x.Length).First();
                int i = TextMatch.IndexOfWords(folded, w);
                return Make(s, fc, i, w.Length, "words", first.Text, 1);
            }
            return null;
        }

        internal static SearchHit Make(IndexSegment s, IndexSegment.FoldCache fc, int pos, int len, string kind, string variant, double score)
        {
            string matched = "";
            var map = fc.Map;
            if (pos >= 0 && map.Length > 0)
            {
                int a = map[Math.Min(pos, map.Length - 1)];
                int z = map[Math.Min(pos + len - 1, map.Length - 1)] + 1;
                if (z > a) matched = s.Text.Substring(a, z - a);
            }
            return new SearchHit
            {
                Label = s.Label, Title = s.Title, Page = s.Page, Order = s.Order, Text = s.Text, Kind = kind, Variant = variant, Score = score,
                Snippet = TextMatch.Snippet(s.Text, map, pos, len), Matched = matched,
            };
        }
    }
}
