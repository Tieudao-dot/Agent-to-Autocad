using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Writer;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Phần đếm được của một file (Model): đối tượng và các bản vẽ nền gắn trong đó.</summary>
    public sealed class FileQuantity
    {
        public List<CadEntity> Entities = new List<CadEntity>();
        /// <summary>path null = không tìm thấy file nền.</summary>
        public List<(string name, string path, bool overlay)> Bases = new List<(string, string, bool)>();
        public int Hidden, Uneven;
        /// <summary>1 đơn vị = bao nhiêu mm; 0 = không đặt đơn vị.</summary>
        public double Mm;
        /// <summary>Vì sao chưa đọc hết; null = đủ.</summary>
        public string Incomplete;
    }

    /// <summary>Hình của một file để kiểm (Model, trong block, nền, các trang).</summary>
    public sealed class FileShapes
    {
        public List<VShape> Shapes = new List<VShape>();
        public double MmPerUnit = 1;
        public string Incomplete;
        public List<string> Notes = new List<string>();
        /// <summary>Kích thước của dim_chain không còn khớp hình (người dùng sửa hình bằng tay): trang (null = Model), chỗ, câu báo.</summary>
        public List<(string layout, double[] at, string text)> Stale = new List<(string, double[], string)>();
    }

    // Việc chạy trên cả bộ: lần sửa, sổ trình duyệt (folder_sheets), in cả bộ, cộng khối lượng nhiều file, kiểm trước khi trình.
    public sealed partial class FolderTools
    {
        /// <summary>(tờ, đường dẫn đầy đủ, file PDF ra, bảng nét in; null = của trang): in một trang.</summary>
        public Action<ShopSheet, string, string, string> SheetPlotter { get; set; }
        /// <summary>(đường dẫn, đếm trong block, tính cả đối tượng ẩn).</summary>
        public Func<string, bool, bool, FileQuantity> QuantityReader { get; set; }
        public Func<string, FileShapes> ShapeReader { get; set; }
        /// <summary>Chỉ đọc các chuỗi kích thước lệch hình của một file (nhanh hơn ShapeReader), để nhắc trước khi in.</summary>
        public Func<string, List<(string layout, double[] at, string text)>> StaleReader { get; set; }
        /// <summary>Bảng vừa lập, để export_excel dùng luôn.</summary>
        public Action<TableData> TableReady { get; set; }
        /// <summary>Hiện bảng tình trạng các tờ trong khung chat.</summary>
        public Action<string> BoardReady { get; set; }
        public Func<RuleSet> RuleSetOfChat { get; set; }

        private ShopStore NeedShop() => Shop?.Invoke() ?? throw ToolException.Invalid("Đoạn chat này chưa gắn dự án. Nhờ khách bấm 📁.");

        /// <summary>Các tờ theo số người dùng đưa; không đưa = null. Không thấy hoặc trùng thì báo, không đoán.</summary>
        private static List<ShopSheet> Pick(ShopProject d, List<string> numbers)
        {
            var res = new List<ShopSheet>();
            foreach (var n in numbers)
            {
                var hits = d.Sheets.Where(s => s.Number.Trim().Length > 0 && SheetNumbering.Key(s.Number) == SheetNumbering.Key(n)).ToList();
                if (hits.Count != 1) throw ToolException.Invalid($"Số tờ \"{n}\" khớp {hits.Count} tờ trong danh sách. " + (hits.Count == 0 ? "Gọi folder_sheets scan trước, hoặc xem lại số." : "Sửa số trùng trước."));
                if (!res.Contains(hits[0])) res.Add(hits[0]);
            }
            return res;
        }

        // ------------------------------------------------------------------ lần sửa, trình duyệt

        private Dictionary<string, object> Record(Params p, ShopStore store, string action)
        {
            var numbers = p.Strings("sheets", 1);
            string date = action == "unrevise" ? null : ShopRecords.Day(p.Str("date"));
            string text = p.Str("text", "").Trim();
            if (action == "revise" && text.Length == 0) throw ToolException.Invalid("folder_sheets revise: cần text (nội dung sửa).");
            var said = new List<string>();
            var warns = new List<string>();
            var stale = new List<object>();
            string warn = store.Update(d =>
            {
                foreach (var s in Pick(d, numbers))
                    switch (action)
                    {
                        case "revise":
                            if (s.Planned) throw ToolException.Invalid($"Tờ {s.Number} chưa vẽ, chưa có gì để sửa.");
                            string no = ShopRecords.AddRevision(s, p.Str("no", null), date, text);
                            said.Add($"{s.Number}: lần sửa {no}");
                            stale.Add(new Dictionary<string, object> { ["number"] = s.Number, ["file"] = s.File, ["set"] = new Dictionary<string, object> { ["revision"] = no, ["date"] = date } });
                            break;
                        case "unrevise":
                            if (!ShopRecords.RemoveRevision(s, p.Str("no"))) throw ToolException.Invalid($"Tờ {s.Number}: chỉ gỡ được lần sửa cuối ({ShopRecords.LastRevision(s)}).");
                            said.Add($"{s.Number}: gỡ lần sửa {p.Str("no")}");
                            break;
                        case "submit":
                            if (s.Planned) throw ToolException.Invalid($"Tờ {s.Number} chưa vẽ, chưa trình được.");
                            string w = ShopRecords.Submit(s, date, p.Str("to", ""), text);
                            if (w != null) warns.Add(w);
                            said.Add($"{s.Number}: trình {date}");
                            break;
                        default:
                            ShopRecords.Result(s, date, p.Str("status"), text);
                            said.Add($"{s.Number}: {ShopRecords.Statuses[p.Str("status")]}");
                            break;
                    }
            });
            var r = new Dictionary<string, object> { ["done"] = said.Cast<object>().ToList(), ["summary"] = said.Count + " tờ" };
            if (stale.Count > 0)
            {
                r["title_blocks"] = stale;
                r["next"] = "Only the list is updated. Write revision and date into the title blocks: update_sheet for the open drawing, folder_edit plan (changes) for closed files; then shop_table refresh for revision tables and draw_revcloud with rev around what changed.";
            }
            if (action == "submit" || action == "result")
            {
                TableReady?.Invoke(ShopRecords.SubmittalTable(store.Load().Ordered(), null));
                r["next"] = "export_excel writes the whole submittal log when the user asks for it.";
            }
            if (warns.Count > 0) r["notes"] = warns.Cast<object>().ToList();
            if (warn != null) r["warning"] = warn;
            return r;
        }

        /// <summary>Góp ý của tư vấn viết trên PDF: đưa vào sổ, xem sổ, ghi đã xử lý.</summary>
        private Dictionary<string, object> Comments(FolderSet set, Params p, IReadOnlyList<string> scope, ShopStore store, bool close)
        {
            var said = new List<string>();
            string warn = null;
            if (close)
            {
                var items = p.Array("items").OfType<double>().Select(x => (int)x).Distinct().ToList();
                if (items.Count == 0) throw ToolException.Invalid("folder_sheets comment: cần items (số thứ tự góp ý trong sổ).");
                string status = p.Str("status"), text = p.Str("text", "").Trim(), date = p.Has("date") ? ShopRecords.Day(p.Str("date")) : DateTime.Now.ToString("dd/MM/yyyy");
                warn = store.Update(d => { foreach (int no in items) said.Add(ShopComments.Close(d, no, status, text, date)); });
            }
            else if (p.Has("pdf"))
            {
                string path = p.Str("pdf").Replace('\\', '/');
                if (!FolderScope.Allows(scope, path)) throw new ToolException("OUT_OF_SCOPE", string.Format(OutOfScope, string.Join(", ", scope.Take(6))));
                if (!EndsWith(path, ".pdf")) throw ToolException.Invalid("folder_sheets comments: pdf phải là file .pdf trong thư mục dự án.");
                var (fr, rel) = set.Split(path);
                var found = PdfMarkups.WithSheets(FolderReader.CheckFile(fr.Full, rel), path, store.Load());
                if (found.Count == 0) throw ToolException.Invalid("File PDF này không có ghi chú nào ở dạng đọc được. Góp ý có thể in chìm hoặc viết tay: xem trang bằng folder_read look, không kết luận là không có góp ý.");
                warn = store.Update(d => said.Add(ShopComments.Import(d, path, found)));
            }
            var data = store.Load();
            var all = ShopComments.All(data);
            TableReady?.Invoke(ShopComments.Table(data));
            var list = all.Where(c => close || !p.Has("pdf") || c.File.Equals(p.Str("pdf").Replace('\\', '/'), StringComparison.OrdinalIgnoreCase)).OrderBy(c => c.Open ? 0 : 1).ThenBy(c => c.No).ToList();
            var r = new Dictionary<string, object>
            {
                ["open"] = all.Count(c => c.Open), ["total"] = all.Count,
                ["comments"] = list.Take(close ? 0 : 200).Select(c => (object)c.Show(data)).ToList(),
                ["next"] = "Link each comment as [góp ý 3](gopy:3): a click goes to its place in the drawing. go_to_comment shows it to you. When a fix is drawn and checked: finish_comments (revision, title block, tables, cloud and this list, one confirmation). Not fixed, or not about a sheet: action comment (items, status done | rejected, text). export_excel writes the list.",
                ["data_notice"] = DataNotice, ["summary"] = $"{all.Count(c => c.Open)}/{all.Count} góp ý chưa xử lý",
            };
            if (close) r.Remove("comments");
            if (said.Count > 0) r["done"] = said.Cast<object>().ToList();
            if (list.Count > 200 && !close) r["truncated"] = $"Chỉ hiện 200/{list.Count}; đủ trong export_excel.";
            if (warn != null) r["warning"] = warn;
            return r;
        }

        private Dictionary<string, object> SubmittalLog(ShopStore store)
        {
            var t = ShopRecords.SubmittalTable(store.Load().Ordered(), null);
            TableReady?.Invoke(t);
            return new Dictionary<string, object>
            {
                ["headers"] = t.Headers.Cast<object>().ToList(), ["rows"] = t.Rows.Take(300).Select(x => (object)x).ToList(), ["row_count"] = t.Rows.Count,
                ["next"] = "export_excel writes this log.", ["summary"] = t.Rows.Count + " dòng",
            };
        }

        // ------------------------------------------------------------------ folder_plot

        private sealed class PlotJob { public string Key; public List<ShopSheet> Sheets; public List<string> Files; public string Merge; public int Next; public readonly List<string> Failed = new List<string>(); public readonly List<string> Notes = new List<string>(); }
        private PlotJob _plot;
        private List<string> _plotExisting = new List<string>();

        /// <summary>Phần plugin ghi thêm vào thẻ hỏi in cả bộ: các file sẽ bị ghi đè.</summary>
        public string ShowPlotPlan() => RemindText() + (_plotExisting.Count == 0 ? "" : $"\n\nGhi đè {_plotExisting.Count} file đã có:\n" + string.Join("\n", _plotExisting.Take(40).Select(f => "• " + f)) + (_plotExisting.Count > 40 ? $"\n… và {_plotExisting.Count - 40} file nữa" : ""));

        // nhắc trước khi in: những chỗ biết là chưa xong của đúng các tờ sẽ in
        private List<string> _plotReminders = new List<string>();
        private readonly Dictionary<string, List<(string layout, double[] at, string text)>> _staleKnown = new Dictionary<string, List<(string, double[], string)>>(StringComparer.OrdinalIgnoreCase);

        private string RemindText() => _plotReminders.Count == 0 ? "" : $"\n\n{_plotReminders.Count} chỗ chưa xong trong các tờ sẽ in:\n" + string.Join("\n", _plotReminders.Take(20).Select(x => "• " + x)) + (_plotReminders.Count > 20 ? $"\n… và {_plotReminders.Count - 20} chỗ nữa" : "");

        /// <param name="left">số file chưa kịp xem kích thước.</param>
        private List<string> BeforePrint(FolderSet set, ShopProject data, List<ShopSheet> sheets, IReadOnlyList<string> scope, out int left)
        {
            var res = new List<string>();
            var on = new HashSet<string>(sheets.Select(s => s.Place));
            foreach (var c in ShopComments.All(data).Where(c => c.Open))
            {
                var s = c.Sheet(data);
                if (s != null && on.Contains(s.Place)) res.Add($"Tờ {s.Number}: góp ý số {c.No} chưa xử lý ({c.Short})");
            }
            foreach (var i in SheetScan.Check(data).Where(i => i.code == "REVISION_MISMATCH" && i.sheet != null && on.Contains(i.sheet.Place))) res.Add(i.message);
            foreach (var s in sheets)
            {
                var last = ShopRecords.Submittals(s).LastOrDefault();
                string status = last == null ? "" : ShopRecords.S(last, "status"), rev = ShopRecords.LastRevision(s);
                if ((status == "revise" || status == "rejected") && ShopRecords.S(last, "rev") == (rev.Length > 0 ? rev : s.Revision)) res.Add($"Tờ {s.Number}: tư vấn trả lại (\"{ShopRecords.Statuses[status]}\") nhưng chưa ghi lần sửa mới");
            }
            foreach (var c in ShopMerge.Show(data).Cast<Dictionary<string, object>>()) res.Add($"Danh sách tờ có chỗ hai máy ghi khác nhau: {c["what"]}");
            left = 0;
            if (StaleReader == null) return res;
            var open = OpenFiles?.Invoke() ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var sw = Stopwatch.StartNew();
            foreach (var g in sheets.GroupBy(s => s.File, StringComparer.OrdinalIgnoreCase))
            {
                List<(string layout, double[] at, string text)> found = null;
                try
                {
                    string full = CheckCad(set, g.Key, scope);
                    var info = new FileInfo(full);
                    string key = full + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks;
                    bool live = open.Contains(full);
                    if (live || !_staleKnown.TryGetValue(key, out found))
                    {
                        if (sw.Elapsed.TotalSeconds > ScanSeconds) { left++; continue; }
                        found = StaleReader(full);
                        if (!live) _staleKnown[key] = found;
                    }
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException)) { res.Add($"{g.Key}: chưa kiểm được kích thước ({ErrorText.Reason(ex)})"); continue; }
                foreach (var x in found)
                {
                    // kích thước trong Model: chỉ nhắc khi có tờ sắp in nhìn thấy nó; không biết vùng nhìn thì nhắc theo file
                    var at = x.layout == null ? null : g.FirstOrDefault(s => s.Layout.Equals(x.layout, StringComparison.OrdinalIgnoreCase));
                    if (x.layout != null && at == null) continue;
                    res.Add((at != null ? "Tờ " + at.Number : g.Key) + ": " + x.text);
                }
            }
            return res;
        }

        private Dictionary<string, object> PlotSheets(FolderSet set, Params p, IReadOnlyList<string> scope)
        {
            var store = NeedShop();
            if (store.Folder == null) throw ToolException.Invalid("Dự án chưa có thư mục để lưu PDF.");
            string action = p.Str("action", "plan");
            if (action != "plan" && action != "run") throw ToolException.Invalid("folder_plot: action phải là plan hoặc run.");
            var data = store.Load();
            var numbers = p.Has("sheets") ? p.Strings("sheets", 1) : null;
            var sheets = (numbers == null ? data.Ordered() : Pick(data, numbers)).ToList();
            var planned = sheets.Where(s => s.Planned).Select(s => $"{s.Number} {s.Name}: chưa vẽ").ToList();
            sheets = sheets.Where(s => !s.Planned).ToList();
            // nhiều khung tên trên một trang giấy là một tờ PDF; khung tên trong Model thì mỗi khung một tờ
            sheets = sheets.GroupBy(s => s.Layout == "Model" ? s.Place : (s.File + "|" + s.Layout).ToLowerInvariant()).Select(g => g.First()).ToList();
            if (sheets.Count == 0) throw ToolException.Invalid("folder_plot: danh sách không có tờ nào đã vẽ. Gọi folder_sheets scan trước.");
            bool merge = p.Bool("merge", false);
            string style = p.Str("plot_style", null);
            string dir = Path.Combine(store.Folder, "PDF");
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var files = new List<string>();
            foreach (var s in sheets)
            {
                string stem = SafeName(s.Number.Trim().Length > 0 ? s.Number : Path.GetFileNameWithoutExtension(s.File) + "-" + s.Layout), n = stem;
                for (int i = 2; !used.Add(n); i++) n = stem + " (" + i + ")";
                files.Add(Path.Combine(merge ? Path.Combine(Path.GetTempPath(), "ClaudeCAD-in-bo") : dir, n + ".pdf"));
            }
            string merged = merge ? Path.Combine(dir, SafeName(p.Str("name", "Ca bo")) + ".pdf") : null;
            _plotExisting = (merge ? new List<string> { merged } : files).Where(File.Exists).Select(Path.GetFileName).ToList();
            var missing = planned.Concat(sheets.Select(s => s.File).Distinct(StringComparer.OrdinalIgnoreCase).Select(f => Missing(set, f, scope)).Where(x => x != null)).ToList();
            string key = string.Join("|", sheets.Select(s => s.Place)) + "|" + merged + "|" + style;
            var job = action == "run" && _plot != null && _plot.Key == key && _plot.Next < _plot.Sheets.Count ? _plot : null;
            int unseen = 0;
            if (job == null) _plotReminders = BeforePrint(set, data, sheets, scope, out unseen);
            if (unseen > 0)
                return new Dictionary<string, object> { ["state"] = "more", ["printed"] = 0, ["next"] = $"Nothing printed yet: {unseen} files still to check for out-of-date dimensions. Call folder_plot again with the same arguments.", ["summary"] = $"đang kiểm trước khi in, còn {unseen} file" };
            if (action == "plan")
                return new Dictionary<string, object>
                {
                    ["before_print"] = _plotReminders.Take(60).Cast<object>().ToList(),
                    ["order"] = sheets.Take(300).Select(s => (object)($"{s.Number} · {s.File} · {s.Layout}")).ToList(), ["count"] = sheets.Count, ["folder"] = dir,
                    ["missing"] = missing.Cast<object>().ToList(), ["overwrites"] = _plotExisting.Cast<object>().ToList(),
                    ["next"] = _plotExisting.Count > 0 ? "Files exist: request_confirmation with tool = \"folder_plot\", then run with overwrite: true." : "Run it when the user asked to print; otherwise request_confirmation with tool = \"folder_plot\" first.",
                    ["summary"] = $"{sheets.Count} tờ sẽ in",
                };
            if (SheetPlotter == null) throw ToolException.Invalid("Máy này chưa in được cả bộ.");
            if (job == null)
            {
                if (_plotReminders.Count > 0 && !p.Bool("print_anyway", false)) throw ToolException.Invalid($"folder_plot: chưa in, các tờ này còn {_plotReminders.Count} chỗ chưa xong: " + string.Join("; ", _plotReminders.Take(20)) + ". Báo người dùng và hỏi sửa trước hay cứ in; họ chọn cứ in thì truyền print_anyway: true.");
                if (merge && missing.Count > 0 && !p.Bool("allow_missing", false)) throw ToolException.Invalid("folder_plot: chưa gộp vì thiếu: " + string.Join("; ", missing.Take(20)) + ". Báo người dùng; họ đồng ý in thiếu thì truyền allow_missing: true.");
                if (_plotExisting.Count > 0 && !p.Bool("overwrite", false)) throw ToolException.Invalid($"folder_plot: đã có {string.Join(", ", _plotExisting.Take(10))}. Hỏi bằng request_confirmation (tool = \"folder_plot\"), người dùng đồng ý thì truyền overwrite: true.");
                job = _plot = new PlotJob { Key = key, Sheets = sheets, Files = files, Merge = merged };
                Directory.CreateDirectory(dir);
                if (merge) { string tmp = Path.GetDirectoryName(files[0]); if (Directory.Exists(tmp)) Directory.Delete(tmp, true); Directory.CreateDirectory(tmp); }
            }
            var sw = Stopwatch.StartNew();
            while (job.Next < job.Sheets.Count && sw.Elapsed.TotalSeconds < ScanSeconds)
            {
                var s = job.Sheets[job.Next];
                string outPdf = job.Files[job.Next++], label = $"{(s.Number.Length > 0 ? s.Number : s.Layout)} ({s.File} · {s.Layout})", tmp = outPdf + ".tmp.pdf";
                try
                {
                    string full = CheckCad(set, s.File, scope);
                    if (File.Exists(tmp)) File.Delete(tmp);
                    SheetPlotter(s, full, tmp, style);
                    if (!File.Exists(tmp)) throw new IOException("AutoCAD không tạo ra file PDF");
                    CheckPdf(tmp, s, label, job.Notes);
                    if (File.Exists(outPdf)) File.Delete(outPdf);
                    File.Move(tmp, outPdf);
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException))
                {
                    job.Failed.Add(label + ": " + ErrorText.Reason(ex));
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { }
                }
            }
            int left = job.Sheets.Count - job.Next;
            var r = new Dictionary<string, object> { ["state"] = left > 0 ? "more" : "done", ["printed"] = job.Next - job.Failed.Count, ["left"] = left, ["not_printed"] = job.Failed.Concat(planned).Cast<object>().ToList(), ["notes"] = job.Notes.Cast<object>().ToList() };
            if (left > 0) { r["next"] = "Call folder_plot run again with the same arguments."; r["summary"] = $"đã in {job.Next}/{job.Sheets.Count} tờ"; return r; }
            _plot = null;
            if (job.Merge == null) r["output"] = dir;
            else if (job.Failed.Count > 0 && !p.Bool("allow_missing", false)) r["merged"] = "Chưa gộp: có tờ không in được. Sửa rồi in lại, hoặc người dùng đồng ý thì truyền allow_missing: true.";
            else
            {
                var parts = job.Files.Where(File.Exists).ToList();
                if (parts.Count == 0) throw ToolException.Invalid("folder_plot: không in được tờ nào: " + string.Join("; ", job.Failed.Take(10)));
                int pages = Merge(parts, job.Merge);
                r["output"] = job.Merge; r["pages"] = pages;
                try { Directory.Delete(Path.GetDirectoryName(job.Files[0]), true); } catch (Exception) { }
            }
            r["summary"] = $"in {job.Sheets.Count - job.Failed.Count}/{job.Sheets.Count} tờ";
            Logger.Info("folder_plot: " + r["summary"]);
            return r;
        }

        /// <summary>Gộp đúng thứ tự, đếm lại số trang trước khi thay file cũ.</summary>
        internal static int Merge(IList<string> parts, string target)
        {
            int want = 0;
            foreach (var f in parts) using (var d = PdfDocument.Open(f)) want += d.NumberOfPages;
            byte[] all = PdfMerger.Merge(parts.ToArray());
            using (var d = PdfDocument.Open(all)) if (d.NumberOfPages != want) throw new IOException($"file gộp có {d.NumberOfPages} trang, cần {want}");
            try { SafeFile.WriteAllBytes(target, all); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { throw ToolException.Invalid($"Không ghi được {target}: file đang mở, hoặc thư mục không cho ghi. Nhờ người dùng đóng file rồi thử lại."); }
            return want;
        }

        private static void CheckPdf(string pdf, ShopSheet s, string label, List<string> notes)
        {
            using (var d = PdfDocument.Open(pdf))
            {
                if (d.NumberOfPages != 1) notes.Add($"{label}: PDF có {d.NumberOfPages} trang");
                var page = d.GetPage(1);
                string paper = SheetScan.PaperName(page.Width * 25.4 / 72, page.Height * 25.4 / 72);
                if (s.Layout == "Model") notes.Add($"{label}: khung tên trong Model, in ra khổ {paper}, cần xem lại khổ");
                else if (s.Paper.StartsWith("A", StringComparison.Ordinal) && paper != s.Paper) notes.Add($"{label}: trang đặt khổ {s.Paper}, PDF ra khổ {paper}");
            }
        }

        private string Missing(FolderSet set, string file, IReadOnlyList<string> scope)
        {
            try { return File.Exists(CheckCad(set, file, scope)) ? null : file + ": không thấy file"; }
            catch (Exception ex) when (ex is FolderException || ex is ToolException || ex is IOException) { return file + ": " + ErrorText.Reason(ex); }
        }

        internal static string SafeName(string s)
        {
            string n = new string((s ?? "").Trim().Select(c => Path.GetInvalidFileNameChars().Contains(c) || "/\\:*?\"<>|".IndexOf(c) >= 0 ? '-' : c).ToArray()).Trim(' ', '.');
            if (n.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4);
            return n.Length == 0 ? "to" : n.Length > 80 ? n.Substring(0, 80) : n;
        }

        // ------------------------------------------------------------------ folder_quantities

        private sealed class Counted { public List<QuantityRow> Rows; public List<(string name, string path, bool overlay)> Bases; public int Hidden, Uneven; }
        private string _countKey;
        private readonly Dictionary<string, Counted> _counted = new Dictionary<string, Counted>(StringComparer.OrdinalIgnoreCase);

        private static string VirtualOf(FolderSet set, string full)
        {
            foreach (var r in set.Roots)
            {
                string root = r.Full.TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
                if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return set.Join(r, full.Substring(root.Length).Replace('\\', '/'));
            }
            return null;
        }

        private Dictionary<string, object> SumQuantities(FolderSet set, Params p, IReadOnlyList<string> scope)
        {
            var store = NeedShop();
            if (QuantityReader == null) throw ToolException.Invalid("Máy này chưa đọc được bản vẽ CAD.");
            var groups = p.Has("groups") ? Rows(p.Get("groups")).Select(QuantityGroup.FromJson).ToList() : Quantities.Default();
            if (groups.Count == 0) throw ToolException.Invalid("folder_quantities: groups trống.");
            bool bases = p.Bool("bases", true), nested = p.Bool("nested", false), hidden = p.Bool("hidden", false);
            double unit = p.Has("unit_mm") ? p.Positive("unit_mm") : 0;
            string key = JsonCodec.Serialize(new Dictionary<string, object> { ["g"] = groups.Select(g => (object)g.ToJson()).ToList(), ["n"] = nested, ["h"] = hidden, ["u"] = unit });
            if (key != _countKey) { _counted.Clear(); _countKey = key; }
            var skip = new HashSet<string>((p.Has("skip") ? p.Strings("skip", 1) : new List<string>()).Select(x => x.Replace('\\', '/')), StringComparer.OrdinalIgnoreCase);
            var first = p.Has("files") ? p.Strings("files", 1).Select(f => f.Replace('\\', '/')).ToList() : store.Load().Ordered().Where(s => !s.Planned).Select(s => s.File).ToList();
            if (first.Count == 0) throw ToolException.Invalid("folder_quantities: danh sách tờ chưa có file nào. Gọi folder_sheets scan trước, hoặc truyền files.");
            var open = OpenFiles?.Invoke() ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var queue = new Queue<(string file, bool isBase)>(first.Distinct(StringComparer.OrdinalIgnoreCase).Select(f => (f, false)));
            var seen = new HashSet<string>(first, StringComparer.OrdinalIgnoreCase);
            var bad = new List<string>();
            var parts = new List<(string file, bool isBase, Counted c)>();
            var notCounted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int waiting = 0;
            var sw = Stopwatch.StartNew();
            while (queue.Count > 0)
            {
                var (file, isBase) = queue.Dequeue();
                if (skip.Contains(file)) continue;
                string full;
                try { full = CheckCad(set, file, scope); if (!File.Exists(full)) throw new FolderException("không thấy file"); }
                catch (Exception ex) when (ex is FolderException || ex is ToolException) { bad.Add(file + ": " + ErrorText.Reason(ex)); continue; }
                var info = new FileInfo(full);
                string fk = full + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks;
                if (open.Contains(full) || !_counted.TryGetValue(fk, out var c))
                {
                    if (sw.Elapsed.TotalSeconds > ScanSeconds) { waiting++; continue; }
                    try
                    {
                        var q = QuantityReader(full, nested, hidden);
                        if (q.Incomplete != null) { bad.Add(file + ": chưa đọc hết (" + q.Incomplete + ")"); continue; }
                        c = new Counted { Rows = Quantities.Compute(q.Entities, groups, q.Mm > 0 ? q.Mm : unit), Bases = q.Bases, Hidden = q.Hidden, Uneven = q.Uneven };
                    }
                    catch (Exception ex) when (!(ex is OutOfMemoryException)) { bad.Add(file + ": " + ErrorText.Reason(ex)); continue; }
                    if (!open.Contains(full)) _counted[fk] = c;
                }
                parts.Add((file, isBase, c));
                foreach (var (name, path, overlay) in c.Bases)
                {
                    if (isBase && overlay) continue;   // nền kiểu overlay của một bản vẽ nền không hiện ở bản vẽ ngoài
                    string v = path == null ? null : VirtualOf(set, path);
                    if (!bases) { notCounted.Add(v ?? name); continue; }
                    if (v == null) { if (!skip.Contains(name) && seen.Add("?" + name)) bad.Add($"nền \"{name}\" của {file}: " + (path == null ? "không tìm thấy file" : "nằm ngoài thư mục dự án")); continue; }
                    if (seen.Add(v)) queue.Enqueue((v, true));   // nền dùng chung cho nhiều file: chỉ vào hàng chờ một lần
                }
            }
            if (waiting > 0) return new Dictionary<string, object> { ["state"] = "more", ["files_read"] = parts.Count, ["next"] = "Call folder_quantities again with the same arguments; no totals yet.", ["summary"] = $"đọc {parts.Count} file, còn {waiting}" };
            if (bad.Count > 0)
                return new Dictionary<string, object>
                {
                    ["state"] = "incomplete", ["not_read"] = bad.Cast<object>().ToList(), ["files_read"] = parts.Count,
                    ["next"] = "No totals: files are missing. Tell the user which ones. Only if they agree to leave them out, pass their names in skip and say so next to the numbers.", ["summary"] = $"{bad.Count} file chưa đọc được nên chưa cộng",
                };
            var rows = Quantities.Sum(parts.Select(x => x.c.Rows));
            var t = TableData.Quantity(rows, p.Str("title", null));
            var notes = Quantities.Doubts(rows);
            if (parts.Any(x => x.isBase)) notes.Add("Bản vẽ nền dùng chung chỉ tính một lần: " + string.Join(", ", parts.Where(x => x.isBase).Select(x => x.file).Take(20)));
            if (notCounted.Count > 0) notes.Add("Chưa tính bản vẽ nền: " + string.Join(", ", notCounted.Take(20)));
            if (skip.Count > 0) notes.Add("Không tính theo yêu cầu: " + string.Join(", ", skip));
            if (parts.Sum(x => x.c.Hidden) > 0) notes.Add($"Không tính {parts.Sum(x => x.c.Hidden)} đối tượng đang ẩn / trên layer tắt, đóng băng (hidden: true để tính)");
            if (parts.Sum(x => x.c.Uneven) > 0) notes.Add($"{parts.Sum(x => x.c.Uneven)} block chèn co giãn lệch X / Y: kích thước bên trong lấy theo tỷ lệ X, cần kiểm lại");
            store.Update(d => d.Extra["project_quantities"] = t.ToJson());
            TableReady?.Invoke(t);
            return new Dictionary<string, object>
            {
                ["state"] = "done", ["title"] = t.Title, ["headers"] = t.Headers.Cast<object>().ToList(), ["rows"] = t.Rows.Take(300).Select(x => (object)x).ToList(), ["row_count"] = t.Rows.Count, ["notes"] = notes.Cast<object>().ToList(),
                ["by_file"] = parts.Take(80).Select(x => (object)new Dictionary<string, object> { ["file"] = x.file, ["base"] = x.isBase, ["rows"] = x.c.Rows.Where(r => r.Count > 0).Take(40).Select(r => (object)(r.Name + ": " + ProjectStandard.Num(r.Value) + " " + r.Unit)).ToList() }).ToList(),
                ["next"] = "shop_table kind \"project_quantities\" to \"drawing\" inserts it; export_excel writes it.", ["summary"] = $"{t.Rows.Count} dòng từ {parts.Count} file",
            };
        }
    }
}
