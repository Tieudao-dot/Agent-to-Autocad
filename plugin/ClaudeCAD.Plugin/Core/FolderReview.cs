using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    public enum ReviewState { Pending, Done, Failed, Excluded }

    /// <summary>Một file trong sổ rà soát.</summary>
    public sealed class ReviewEntry
    {
        public string Path;
        public string Kind;
        public long Bytes, Ticks;
        public ReviewState State = ReviewState.Pending;
        /// <summary>Vì sao không xem được / không xem (Failed, Excluded).</summary>
        public string Reason;
        /// <summary>Đã đọc nhưng có phần không xem được (ảnh trong Word, trang PDF không có chữ…).</summary>
        public readonly List<string> Gaps = new List<string>();
        /// <summary>Số phần đã đưa cho CAD / tổng số phần (0 = chưa mở).</summary>
        public int Unit, Units;
        /// <summary>Lỗi tạm (file đang mở ở chương trình khác): lượt sau thử lại.</summary>
        public bool Retry;
    }

    /// <summary>
    /// Sổ rà soát thư mục (FB-8, docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md mục 18). PLUGIN quyết thứ tự và phát nội dung từng file,
    /// CAD chỉ gọi tiếp cho tới hết: không có chỗ nào để tự chọn bỏ qua một file. Mọi file trong thư mục đều có một dòng trong
    /// sổ: đã đọc trọn, đọc thiếu phần nào, không xem được vì sao, hay chưa tới lượt.
    /// </summary>
    public sealed class FolderReview
    {
        /// <summary>Mức đọc mỗi lượt: hết mức thì dừng, báo file nào còn lại, "đọc tiếp" đọc nốt.</summary>
        public const int MaxCharsPerTurn = 400_000;
        public const int MaxImagesPerTurn = 15;
        private const int StepMs = 10_000;
        private const string Gone = "bị xóa hoặc dời chỗ trước khi đọc xong";

        private sealed class Unit { public string Label; public string Text; public Dictionary<string, object> Profile; public int Size; }

        private readonly object _lock = new object();
        // NewTurn chạy trên luồng AutoCAD, còn Step có thể đang giữ khóa và chờ chính luồng đó đọc bản vẽ: không được khóa ở NewTurn
        private volatile bool _newTurn;
        private readonly List<ReviewEntry> _entries = new List<ReviewEntry>();
        private readonly List<FolderSkip> _skipped = new List<FolderSkip>();
        private string _sub;
        private int _outsideSub;
        private int _chars, _images;
        private bool _listed;            // đã liệt kê lại thư mục trong lượt này
        private bool _budget;            // dừng vì hết mức của lượt
        private string _docKey;
        private List<Unit> _doc;
        private List<string> _docGaps;

        public IReadOnlyList<ReviewEntry> Entries => _entries;
        public bool Started { get; private set; }

        /// <summary>Lượt mới: tính lại mức đọc, liệt kê lại thư mục, thử lại file bị khóa.</summary>
        public void NewTurn() => _newTurn = true;

        /// <summary>Bước kế tiếp. Trả nội dung (đã xếp sẵn) + trạng thái: more | paused | done.</summary>
        public Dictionary<string, object> Step(FolderSet set, IReadOnlyList<string> scope, string sub, bool restart, bool reportOnly,
            Func<string, CadDrawing> cad, Func<string, FolderImage> image)
        {
            lock (_lock)
            {
                if (_newTurn) { _newTurn = false; _chars = 0; _images = 0; _listed = false; _budget = false; }
                sub = string.IsNullOrWhiteSpace(sub) || sub.Trim() == "." ? null : sub.Trim().Replace('\\', '/').Trim('/');
                if (restart) { _entries.Clear(); _doc = null; _listed = false; }
                if (!Started || !_listed || !string.Equals(sub, _sub, StringComparison.OrdinalIgnoreCase))
                {
                    if (!(reportOnly && Started)) { _sub = sub; }
                    List(set, scope);
                }
                Started = true;
                var items = new List<object>();
                if (!reportOnly)
                {
                    int chars = 0;
                    var sw = Stopwatch.StartNew();
                    while (true)
                    {
                        var e = _entries.Where(x => x.State == ReviewState.Pending).OrderBy(x => Rank(x.Kind)).ThenBy(x => x.Path, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
                        if (e == null)
                        {
                            // trước khi kết luận "đã hết": liệt kê lại một lần, file thêm / sửa trong lúc rà soát cũng phải đọc
                            List(set, scope);
                            if (_entries.Any(x => x.State == ReviewState.Pending)) continue;
                            break;
                        }
                        if (e.Kind == "image")
                        {
                            if (items.Count > 0) break;
                            if (image == null) { Fail(e, "máy này chưa xem được ảnh trong thư mục"); continue; }
                            if (_images >= MaxImagesPerTurn) { _budget = true; break; }
                            FolderImage img = null;
                            try { img = image(set.FullPath(e.Path)); }
                            catch (Exception ex) { Fail(e, ex is FolderException || ex is ToolException ? Tidy(ex.Message) : "không mở được ảnh (file hỏng hoặc dạng ảnh chưa hỗ trợ)", ex is IOException); continue; }
                            if (img == null || string.IsNullOrEmpty(img.Base64)) { Fail(e, "không mở được ảnh (file hỏng hoặc dạng ảnh chưa hỗ trợ)"); continue; }
                            _images++;
                            e.State = ReviewState.Done;
                            var r = Result(items);
                            r["file"] = e.Path; r["width"] = img.Width; r["height"] = img.Height;
                            r["image_media_type"] = img.MediaType; r["image_base64"] = img.Base64;
                            return r;
                        }
                        if (_chars >= MaxCharsPerTurn) { _budget = true; break; }
                        string key = e.Path + "|" + e.Bytes + "|" + e.Ticks;
                        if (_doc == null || _docKey != key)
                        {
                            try { _doc = Load(set, e, cad, out _docGaps); _docKey = key; }
                            catch (Exception ex) { _doc = null; Fail(e, Why(ex), ex is IOException || ex is UnauthorizedAccessException); continue; }
                            e.Units = _doc.Count;
                        }
                        if (e.Unit < _doc.Count)
                        {
                            var u = _doc[e.Unit];
                            if (chars > 0 && chars + u.Size > FolderReader.ChunkChars) break;
                            var item = new Dictionary<string, object> { ["path"] = e.Path };
                            if (_doc.Count > 1) item["part"] = (e.Unit + 1) + "/" + _doc.Count;
                            if (u.Label != null) item["what"] = u.Label;
                            if (u.Profile != null) item["profile"] = u.Profile; else item["text"] = u.Text;
                            items.Add(item);
                            chars += u.Size; _chars += u.Size;
                            e.Unit++;
                        }
                        if (e.Unit >= _doc.Count)
                        {
                            e.State = ReviewState.Done;
                            e.Gaps.AddRange(_docGaps);
                            _doc = null;
                        }
                        if (sw.ElapsedMilliseconds > StepMs) break;
                    }
                }
                return Result(items);
            }
        }

        // ------------------------------------------------------------------ sổ

        private void List(FolderSet set, IReadOnlyList<string> scope)
        {
            var all = set.List(null);
            var l = _sub == null ? all : set.List(_sub);
            _outsideSub = _sub == null ? 0 : Math.Max(0, all.Files.Count - l.Files.Count);
            var old = new Dictionary<string, ReviewEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in _entries) old[e.Path] = e;
            var now = new List<ReviewEntry>();
            foreach (var f in l.Files)
            {
                old.TryGetValue(f.Path, out var e);
                if (e != null) old.Remove(f.Path);
                bool same = e != null && e.Bytes == f.Bytes && e.Ticks == f.Ticks && e.Kind == f.Kind;
                bool inScope = FolderScope.Allows(scope, f.Path);
                if (same && inScope && e.State != ReviewState.Excluded && !(e.State == ReviewState.Failed && e.Retry && !_listed)) { now.Add(e); continue; }
                e = new ReviewEntry { Path = f.Path, Kind = f.Kind, Bytes = f.Bytes, Ticks = f.Ticks };
                if (!inScope) Exclude(e, "ngoài phạm vi cậu đã chọn cho đoạn chat (chip 📁)");
                else if (f.Kind == "other")
                {
                    string ext = System.IO.Path.GetExtension(f.Path), adv = DocFormats.Advice(f.Path);
                    Exclude(e, (ext.Length > 0 ? "chưa đọc được loại " + ext : "file không có đuôi, không rõ loại") + (adv != null ? ". " + adv : ""));
                }
                else if (f.Bytes == 0) { e.State = ReviewState.Done; e.Gaps.Add("file trống (0 byte)"); }
                else if (f.Bytes > (f.Kind == "cad" ? CadProfile.MaxFileBytes : FolderReader.MaxFileBytes))
                    Exclude(e, $"nặng hơn giới hạn {(f.Kind == "cad" ? CadProfile.MaxFileBytes : FolderReader.MaxFileBytes) / 1024 / 1024} MB");
                now.Add(e);
            }
            // file có trong sổ mà không còn trong thư mục: đã đọc xong thì giữ, chưa đọc thì báo
            foreach (var e in old.Values.Where(x => _sub == null || x.Path.StartsWith(_sub + "/", StringComparison.OrdinalIgnoreCase)))
            {
                if (e.State == ReviewState.Pending || e.State == ReviewState.Failed) Fail(e, Gone);
                if (e.State == ReviewState.Done || e.Reason == Gone) now.Add(e);
            }
            _entries.Clear();
            _entries.AddRange(now.OrderBy(x => x.Path, StringComparer.OrdinalIgnoreCase));
            _skipped.Clear();
            _skipped.AddRange(l.SkippedItems);
            _listed = true;
        }

        private static void Exclude(ReviewEntry e, string why) { e.State = ReviewState.Excluded; e.Reason = why; }
        private static void Fail(ReviewEntry e, string why, bool retry = false) { e.State = ReviewState.Failed; e.Reason = why; e.Retry = retry; }

        /// <summary>Tài liệu trước, rồi số liệu, bản vẽ, ảnh (ảnh có mức riêng, để cuối không chặn file khác).</summary>
        private static int Rank(string kind) => kind == "image" ? 3 : kind == "cad" ? 2 : kind == "data" ? 1 : 0;

        private static string Why(Exception ex)
        {
            if (ex is FolderException || ex is ToolException) return Tidy(ex.Message);
            if (ex is UnauthorizedAccessException) return "Windows không cho đọc";
            if (ex is IOException) return "không mở được (đang mở ở chương trình khác, hoặc ổ mạng mất kết nối)";
            return "lỗi khi đọc (" + ex.GetType().Name + ")";
        }

        private static string Tidy(string m)
        {
            m = (m ?? "").Trim().TrimEnd('.');
            return m.Length > 1 && char.IsUpper(m[0]) && char.IsLower(m[1]) ? char.ToLowerInvariant(m[0]) + m.Substring(1) : m;
        }

        // ------------------------------------------------------------------ đọc trọn một file

        private static List<Unit> Load(FolderSet set, ReviewEntry e, Func<string, CadDrawing> cad, out List<string> gaps)
        {
            gaps = new List<string>();
            string full = set.FullPath(e.Path);
            if (e.Kind == "docx" || e.Kind == "xlsx" || e.Kind == "pptx") DocFormats.RefuseOle(full);
            switch (e.Kind)
            {
                case "text": return Texts(FolderReader.ReadText(full), gaps);
                case "docx":
                    var d = DocxToMarkdown.Convert(full);
                    if (string.IsNullOrEmpty(d.Markdown) && d.Error != null) throw new FolderException(d.Error);
                    if (d.Dropped.Count > 0) gaps.Add("chưa xem " + string.Join(", ", d.Dropped) + " trong file");
                    return Texts(d.Markdown, gaps);
                case "xlsx":
                    var sb = new StringBuilder();
                    string sheet = null;
                    foreach (var r in FolderReader.ReadXlsxRows(full, int.MaxValue, gaps))
                    {
                        if (r.Item1 != sheet) sb.Append("## Sheet: ").Append(sheet = r.Item1).Append('\n');
                        sb.Append(r.Item3).Append('\n');
                    }
                    return Texts(sb.ToString(), gaps);
                case "pdf":
                    var p = PdfText.Read(full, 1, int.MaxValue);
                    if (p.Error != null) throw new FolderException(p.Error);
                    if (p.PageCount == 0) throw new FolderException("file PDF không có trang nào");
                    if (p.Scanned) throw new FolderException($"PDF scan {p.PageCount} trang (ảnh chụp, không có chữ). Cần bản PDF có chữ hoặc file Word / Excel");
                    var pb = new StringBuilder();
                    var blank = new List<int>();
                    for (int i = 0; i < p.Pages.Count; i++)
                    {
                        pb.Append("--- Trang ").Append(i + 1).Append(" ---\n").Append(p.Pages[i].Length == 0 ? "(trang không có chữ, có thể là ảnh)" : p.Pages[i]).Append('\n');
                        if (p.Pages[i].Length == 0) blank.Add(i + 1);
                    }
                    if (blank.Count > 0) gaps.Add("trang " + string.Join(", ", blank) + " không có chữ (có thể là ảnh), chưa xem được");
                    return Texts(pb.ToString(), gaps);
                case "cad": return Drawing(full, e.Path, cad, gaps);
                default:
                    var notes = new List<string>();
                    string t = FolderReader.PlainOf(e.Kind, full, notes);
                    gaps.AddRange(notes.Where(n => n.StartsWith("Bỏ qua: ", StringComparison.Ordinal)).Select(n => "chưa xem " + n.Substring(8).TrimEnd('.')));
                    return Texts(t, gaps);
            }
        }

        private static List<Unit> Texts(string text, List<string> gaps, string label = null)
        {
            if (string.IsNullOrWhiteSpace(text)) { gaps.Add("file không có chữ nào"); return new List<Unit>(); }
            return FolderReader.Split(text).Select(x => new Unit { Text = x, Size = x.Length, Label = label }).ToList();
        }

        private static List<Unit> Drawing(string full, string path, Func<string, CadDrawing> cad, List<string> gaps)
        {
            if (cad == null) throw new FolderException("máy này chưa đọc được bản vẽ CAD");
            CadDrawing d;
            try { d = cad(full); }
            catch (Exception ex) when (!(ex is ToolException) && !(ex is FolderException))
            {
                throw new FolderException("không mở được bản vẽ (file hỏng, có mật khẩu, hoặc bản AutoCAD mới hơn)");
            }
            if (d == null) throw new FolderException("không mở được bản vẽ");
            d.File = path;
            var profile = CadProfile.Build(d);
            var units = new List<Unit> { new Unit { Label = "hồ sơ bản vẽ", Profile = profile, Size = JsonCodec.Serialize(profile).Length } };
            // mọi chữ trong bản vẽ (hồ sơ chỉ có chữ tiêu biểu); chữ giống nhau trên cùng layer gộp lại kèm số lần
            var sb = new StringBuilder();
            foreach (var layer in d.Entities.Where(x => !string.IsNullOrWhiteSpace(x.Text)).GroupBy(x => x.Layer ?? "").OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
            {
                sb.Append("## Layer ").Append(layer.Key).Append('\n');
                foreach (var t in layer.GroupBy(x => x.Text.Trim())) sb.Append(t.Key).Append(t.Count() > 1 ? " (×" + t.Count() + ")" : "").Append('\n');
            }
            if (sb.Length > 0) units.AddRange(Texts(sb.ToString(), gaps, "mọi chữ trong bản vẽ"));
            if (d.Truncated != null) gaps.Add("bản vẽ quá lớn, mới đọc một phần đối tượng (" + d.Truncated + ")");
            gaps.Add("đã đọc layer, block, mọi chữ và số liệu tổng hợp; hình vẽ từng đối tượng chưa xem");
            return units;
        }

        // ------------------------------------------------------------------ kết quả + báo cáo

        private int Count(ReviewState s) => _entries.Count(e => e.State == s);

        private Dictionary<string, object> Result(List<object> items)
        {
            int pending = Count(ReviewState.Pending), total = _entries.Count + _skipped.Count, done = Count(ReviewState.Done);
            int bad = total - pending - done;
            // ảnh cuối của mức đã phát: bước sau mới biết là hết mức
            string state = pending == 0 ? "done" : _budget ? "paused" : "more";
            var r = new Dictionary<string, object>
            {
                ["state"] = state,
                ["progress"] = new Dictionary<string, object> { ["files"] = total, ["read"] = done, ["not_viewable"] = bad, ["remaining"] = pending },
                ["summary"] = $"rà soát: đã đọc {done}/{total} file" + (bad > 0 ? $", {bad} không xem được" : ""),
                ["data_notice"] = FolderTools.DataNotice,
            };
            if (items.Count > 0) r["items"] = items;
            if (state == "more")
                r["next"] = $"Còn {pending} file. Ghi lại ý cần dùng của phần này rồi gọi folder_review tiếp ngay; chưa được trả lời khách, chưa được kết luận.";
            else
            {
                r["report"] = Report();
                r["next"] = (state == "done" ? "Đã tới hết sổ." : "Hết mức đọc của lượt này, chưa hết thư mục: nói rõ kết quả mới là một phần, mời khách nhắn \"đọc tiếp\".") +
                    " Plugin đã tự hiện bảng báo cáo này cho khách. Trong câu trả lời: nêu số file đã đọc, file không xem được / đọc thiếu và lý do đúng như bảng; ý nào cũng ghi file nguồn; không nói gì về nội dung file chưa đọc.";
            }
            return r;
        }

        /// <summary>Bảng báo cáo cho khách: do plugin lập từ sổ, có tên MỌI file.</summary>
        public string Report()
        {
            lock (_lock)
            {
                var sb = new StringBuilder();
                var done = _entries.Where(e => e.State == ReviewState.Done && e.Gaps.Count == 0).ToList();
                var part = _entries.Where(e => e.State == ReviewState.Done && e.Gaps.Count > 0).ToList();
                var bad = _entries.Where(e => e.State == ReviewState.Failed || e.State == ReviewState.Excluded).Select(e => new FolderSkip { Path = e.Path, Reason = e.Reason }).Concat(_skipped).ToList();
                var left = _entries.Where(e => e.State == ReviewState.Pending).ToList();
                sb.Append($"📋 Rà soát {(_sub == null ? "thư mục dự án" : "thư mục con \"" + _sub + "\"")}: {_entries.Count + _skipped.Count} file. ")
                  .Append($"Đọc trọn {done.Count} · đọc thiếu một phần {part.Count} · không xem được {bad.Count} · chưa đọc tới {left.Count}.");
                if (_outsideSub > 0) sb.Append($"\n⚠ Ngoài thư mục con này còn {_outsideSub} file chưa xem.");
                if (left.Count > 0)
                {
                    sb.Append("\n\nCHƯA ĐỌC TỚI (").Append(_budget ? $"hết mức đọc một lượt: {MaxCharsPerTurn / 1000}.000 ký tự, {MaxImagesPerTurn} ảnh; nhắn \"đọc tiếp\" để đọc nốt" : "lượt dừng trước khi đọc hết; nhắn \"đọc tiếp\"").Append("):");
                    foreach (var e in left) sb.Append("\n• ").Append(e.Path).Append(e.Unit > 0 ? $" (mới đọc {e.Unit}/{e.Units} phần)" : "");
                }
                if (bad.Count > 0) sb.Append("\n\nKHÔNG XEM ĐƯỢC:").Append(Group(bad));
                if (part.Count > 0) sb.Append("\n\nĐỌC THIẾU MỘT PHẦN:").Append(Group(part.Select(e => new FolderSkip { Path = e.Path, Reason = string.Join("; ", e.Gaps) })));
                if (done.Count > 0) sb.Append("\n\nĐÃ ĐỌC TRỌN:\n").Append(string.Join(", ", done.Select(e => e.Path)));
                return sb.ToString();
            }
        }

        /// <summary>Gộp theo lý do, giữ đủ tên file: "• lý do: a, b, c".</summary>
        public static string Group(IEnumerable<FolderSkip> items) =>
            string.Concat(items.GroupBy(x => x.Reason ?? "không rõ lý do").Select(g => "\n• " + g.Key + ": " + string.Join(", ", g.Select(x => x.Path))));
    }
}
