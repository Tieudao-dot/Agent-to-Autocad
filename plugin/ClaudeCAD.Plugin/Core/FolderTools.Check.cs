using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    // folder_check: kiểm cả bộ trước khi trình (việc 9), chỉ đọc. sheet_rules: quy tắc về tờ của dự án, người dùng duyệt trên thẻ mới lưu.
    public sealed partial class FolderTools
    {
        /// <summary>Chuẩn layer / cỡ chữ để kiểm (dự án + skill); null = không có.</summary>
        public Func<DrawingStandard> CheckStandard { get; set; }
        /// <summary>Quá chừng này đối tượng thì chia ô mà kiểm các mã lỗi hình học chung (so từng cặp, để cả bản vẽ thì quá lâu).</summary>
        public const int MaxCommonCheck = 300;
        /// <summary>Tối đa chừng này giây cho phần lỗi vẽ chung của một file.</summary>
        public const int CommonSeconds = 40;
        private const int MaxPerSheet = 25;

        private sealed class CheckJob
        {
            public string Key;
            public List<string> Files;
            public int Next;
            public ShopProject Fresh;
            public readonly Dictionary<string, List<string>> Issues = new Dictionary<string, List<string>>();
            public readonly List<string> Loose = new List<string>(), Unread = new List<string>(), Notes = new List<string>(), ByEye = new List<string>();
            public int Measured;
        }
        private CheckJob _checkJob;

        private SheetRuleStore RuleFile(ShopStore store) => new SheetRuleStore(store.ProjectDir, store.Root);

        private Dictionary<string, object> CheckSet(FolderSet set, Params p, IReadOnlyList<string> scope)
        {
            var store = NeedShop();
            var data = store.Load();
            var files = data.Ordered().Where(s => !s.Planned).Select(s => s.File).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (files.Count == 0) throw ToolException.Invalid("folder_check: danh sách tờ trống. Gọi folder_sheets scan trước.");
            var std = ProjectSheet?.Invoke();
            var set2 = RuleSetOfChat?.Invoke();
            var sheetRules = RuleFile(store).Read();
            string rulesState = sheetRules == null ? null : RuleFile(store).Approved(sheetRules) ? "" : $"Quy tắc về tờ trong thư mục dự án chưa được duyệt trên máy này (sửa lần cuối bởi máy {sheetRules.UpdatedBy}): chưa dùng để kiểm. Cho người dùng xem bằng sheet_rules propose với from_file.";
            var rules = rulesState == "" ? sheetRules : null;
            string key = string.Join("|", files) + "|" + set2?.Id + "|" + RuleSet.ContentHash(set2) + "|" + rules?.Hash();
            var job = !p.Bool("restart", false) && _checkJob != null && _checkJob.Key == key && _checkJob.Next < _checkJob.Files.Count ? _checkJob : null;
            if (job == null) job = _checkJob = new CheckJob { Key = key, Files = files, Fresh = data };
            var sw = Stopwatch.StartNew();
            while (job.Next < job.Files.Count && sw.Elapsed.TotalSeconds < ScanSeconds)
            {
                string file = job.Files[job.Next++];
                try
                {
                    string full = CheckCad(set, file, scope);
                    if (!File.Exists(full)) throw new FolderException("không thấy file");
                    CheckFile(job, file, full, std, rules, set2);
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException)) { job.Unread.Add(file + ": " + ErrorText.Reason(ex)); }
            }
            int left = job.Files.Count - job.Next;
            if (left > 0) return new Dictionary<string, object> { ["state"] = "more", ["left"] = left, ["next"] = "Call folder_check again; no conclusion yet.", ["summary"] = $"đã kiểm {job.Next}/{job.Files.Count} file" };
            _checkJob = null;
            return CheckResult(job, rules, rulesState, set2);
        }

        private static void Add(CheckJob job, ShopSheet s, string text)
        {
            string k = s.Place;
            if (!job.Issues.TryGetValue(k, out var l)) job.Issues[k] = l = new List<string>();
            if (!l.Contains(text)) l.Add(text);
        }

        /// <summary>Vùng Model mà mỗi tờ nhìn thấy: qua khung nhìn, hoặc trong khung tên vẽ ở Model.</summary>
        private static List<(ShopSheet s, double[] w)> Frames(List<ShopSheet> rows, CadDrawing d, FileShapes sh)
        {
            var frames = new List<(ShopSheet s, double[] w)>();
            foreach (var r in rows)
            {
                if (r.Layout == "Model")
                {
                    var f = sh.Shapes.FirstOrDefault(x => x.Layout == null && x.Handle != null && x.Handle.Equals(r.Handle, StringComparison.OrdinalIgnoreCase) && x.Min != null && x.Max != null);
                    if (f != null) frames.Add((r, new[] { f.Min[0], f.Min[1], f.Max[0], f.Max[1] }));
                }
                else foreach (var v in d.Sheets.Where(x => x.Name.Equals(r.Layout, StringComparison.OrdinalIgnoreCase)).SelectMany(x => x.Viewports).Where(v => v.Window != null)) frames.Add((r, v.Window));
            }
            return frames;
        }

        private static List<ShopSheet> SheetsAt(List<ShopSheet> rows, List<(ShopSheet s, double[] w)> frames, string layout, double[] at) => layout != null ? rows.Where(r => r.Layout.Equals(layout, StringComparison.OrdinalIgnoreCase)).ToList()
            : at == null ? new List<ShopSheet>() : frames.Where(f => at[0] >= f.w[0] && at[0] <= f.w[2] && at[1] >= f.w[1] && at[1] <= f.w[3]).Select(f => f.s).Distinct().ToList();

        private void CheckFile(CheckJob job, string file, string full, SheetStandard std, SheetRules rules, RuleSet set)
        {
            var d = (SheetReader ?? CadReader)(full);
            var listed = job.Fresh.Sheets.Where(s => s.File.Equals(file, StringComparison.OrdinalIgnoreCase)).ToList();
            job.Fresh.ReplaceFile(file, SheetScan.Rows(d, file, std, job.Notes));
            job.Fresh.ReplacePointers(file, SheetScan.Pointers(d, file));
            var rows = job.Fresh.Sheets.Where(s => s.File.Equals(file, StringComparison.OrdinalIgnoreCase)).ToList();
            foreach (var o in listed.Where(o => rows.All(r => r.Place != o.Place))) job.Loose.Add($"{file}: danh sách có tờ {o.Number} ở trang \"{o.Layout}\", trong file không còn");
            foreach (var r in rows)
            {
                var o = listed.FirstOrDefault(x => x.Place == r.Place);
                if (o == null) Add(job, r, "Tờ này chưa có trong danh sách tờ");
                else if (o.Number.Trim() != r.Number.Trim() || o.Name.Trim() != r.Name.Trim()) Add(job, r, $"Khung tên ghi \"{r.Number} {r.Name}\", danh sách tờ ghi \"{o.Number} {o.Name}\"");
            }

            var sh = ShapeReader == null ? new FileShapes { Incomplete = "máy này chưa đọc được hình" } : ShapeReader(full);
            foreach (var n in sh.Notes) job.Notes.Add(file + ": " + n);
            if (sh.Incomplete != null) job.Unread.Add(file + ": chưa đọc hết hình (" + sh.Incomplete + "), phần đã đọc vẫn được kiểm");

            // tờ nào thấy điểm này: qua khung nhìn, hoặc nằm trong khung tên vẽ ở Model
            var frames = Frames(rows, d, sh);
            List<ShopSheet> At(string layout, double[] at) => SheetsAt(rows, frames, layout, at);
            void Report(string layout, double[] at, string text)
            {
                var on = At(layout, at);
                foreach (var s in on) Add(job, s, text);
                if (on.Count == 0) job.Loose.Add($"{file} (không nằm trên tờ nào): {text}");
            }

            foreach (var r in rows)
            {
                bool model = r.Layout == "Model";
                var page = d.Sheets.FirstOrDefault(x => x.Name.Equals(r.Layout, StringComparison.OrdinalIgnoreCase));
                var mine = frames.Where(f => f.s == r).Select(f => f.w).ToList();
                bool known = sh.Incomplete == null && (model ? mine.Count > 0 : page != null && page.Viewports.All(v => v.Window != null));
                bool Seen(VShape s) => s.Min != null && s.Max != null && mine.Any(w => s.Max[0] >= w[0] && s.Min[0] <= w[2] && s.Max[1] >= w[1] && s.Min[1] <= w[3]);
                int? dims = null;
                if (known)
                {
                    var on = sh.Shapes.Where(s => !s.XrefInsert && (s.Layout == null ? Seen(s) : !model && s.Layout.Equals(r.Layout, StringComparison.OrdinalIgnoreCase))).ToList();
                    dims = on.Count(s => s.Type == "DIM");
                    var titles = new HashSet<string>(rows.Where(x => x.Handle.Length > 0).Select(x => x.Handle), StringComparer.OrdinalIgnoreCase);
                    if (on.All(s => s.Handle == null || titles.Contains(NestedShapes.Top(s.Handle)))) Add(job, r, "Tờ trống: ngoài khung tên không có gì");
                }
                else if (page != null && page.Viewports.Count == 0 && page.Total <= 1) Add(job, r, "Tờ trống: ngoài khung tên không có gì");
                if (rules != null)
                {
                    var title = (model ? d.Entities : page?.Entities ?? new List<CadEntity>()).Where(e => e.Handle.Equals(r.Handle, StringComparison.OrdinalIgnoreCase)).Select(e => SheetInfo.Read(e, std?.TitleTags)).FirstOrDefault();
                    foreach (var x in rules.Check(r, title, dims)) Add(job, r, x);
                    if (dims == null && rules.Dimensions.Count > 0) job.Notes.Add($"{file} · {r.Layout}: không đếm được kích thước trên tờ, cần xem bằng mắt");
                }
            }

            var scales = d.Sheets.SelectMany(s => s.Viewports).Where(v => v.Scale > 0).OrderByDescending(v => v.Width * v.Height).Select(v => v.Scale).ToList();
            double? scale = scales.Count > 0 ? scales[0] : (double?)null;
            if (scales.Select(x => Math.Round(x, 2)).Distinct().Count() > 1) job.Notes.Add($"{file}: có nhiều tỷ lệ, cỡ chữ trong Model kiểm theo tỷ lệ của khung nhìn lớn nhất (1:{ProjectStandard.Num(scale.Value)})");
            if (set != null)
            {
                var rep = RuleCheck.Run(sh.Shapes, set.Rules, sh.MmPerUnit, scale, set.Objects);
                job.Measured += rep.Checked;
                foreach (var v in rep.Violations) Report(v.Layout, v.At, v.Message + (string.IsNullOrEmpty(v.Rule?.Source) ? "" : " (nguồn: " + v.Rule.Source + ")"));
                foreach (var u in rep.Unchecked) { string t = (u.Key.Object + " " + u.Key.Param).Trim() + ": " + u.Value; if (!job.ByEye.Contains(t)) job.ByEye.Add(t); }
                if (rep.Omitted > 0) job.Notes.Add($"{file}: còn {rep.Omitted} vi phạm cùng loại không liệt kê hết");
            }

            // mã lỗi hình học chung: chỉ phần vẽ trực tiếp trong file, không xét bản vẽ nền
            var direct = sh.Shapes.Where(s => s.Parent == null && !s.XrefInsert).ToList();
            foreach (var (layout, at, text) in sh.Stale) Report(layout, at, text);
            var clock = Stopwatch.StartNew();
            var standard = CheckStandard?.Invoke();
            foreach (var g in direct.GroupBy(s => s.Layout))
            {
                double mm = g.Key == null && sh.MmPerUnit > 0 ? sh.MmPerUnit : 1;
                var o = new VOptions { Gap = (standard?.GapMm ?? VerifyRules.DefaultGap) / mm, Tol = VerifyRules.DefaultTol / mm, Standard = standard != null && !standard.IsEmpty ? standard : null, Scale = g.Key != null ? 1 : scale / mm, MaxIssues = 200 };
                var rep = CheckTiles(g.ToList(), o, clock, out bool all);
                if (!all) job.Unread.Add($"{file}: quá nhiều đối tượng, phần lỗi vẽ chung (nét trùng, hở, chữ đè) mới kiểm được một phần. Mở file đó ra rồi kiểm từng vùng");
                foreach (var i in rep.Issues) Report(g.Key, i.At ?? Middle(g.FirstOrDefault(s => i.Handles.Contains(s.Handle))), i.Code + ": " + i.Message + (i.Handles.Count > 0 ? " [" + string.Join(", ", i.Handles.Take(3)) + "]" : ""));
                if (rep.Omitted.Count > 0) job.Notes.Add($"{file}: còn {rep.Omitted.Values.Sum()} lỗi vẽ chung không liệt kê hết");
            }
        }

        /// <summary>
        /// VerifyRules cho bản vẽ lớn: chia tư vùng vẽ tới khi mỗi ô đủ nhỏ. Mỗi ô xét mọi đối tượng chạm vào nó nhưng chỉ nhận lỗi nằm trong ô, nên không báo
        /// trùng và không báo nhầm đầu nét hở ở mép ô. all = false: hết giờ, còn ô chưa kiểm.
        /// </summary>
        internal static VReport CheckTiles(List<VShape> shapes, VOptions o, Stopwatch clock, out bool all)
        {
            var res = new VReport();
            bool done = true;
            void Run(List<VShape> part, double[] tile, int depth)
            {
                if (part.Count == 0) return;
                if (clock.Elapsed.TotalSeconds > CommonSeconds) { done = false; return; }
                if (tile != null && part.Count > MaxCommonCheck && depth < 12)
                {
                    double mx = (tile[0] + tile[2]) / 2, my = (tile[1] + tile[3]) / 2;
                    foreach (var t in new[] { new[] { tile[0], tile[1], mx, my }, new[] { mx, tile[1], tile[2], my }, new[] { tile[0], my, mx, tile[3] }, new[] { mx, my, tile[2], tile[3] } })
                    {
                        double m = Math.Max(o.Gap, o.Tol) * 2;
                        Run(part.Where(s => s.Min == null || s.Max == null || s.Max[0] >= t[0] - m && s.Min[0] <= t[2] + m && s.Max[1] >= t[1] - m && s.Min[1] <= t[3] + m).ToList(), t, depth + 1);
                    }
                    return;
                }
                foreach (var s in part) s.OfTurn = true;
                var rep = VerifyRules.Check(part, o);
                foreach (var i in rep.Issues)
                {
                    var at = i.At ?? Middle(part.FirstOrDefault(s => i.Handles.Contains(s.Handle)));
                    if (depth == 0 || at == null || at[0] >= tile[0] && at[0] < tile[2] && at[1] >= tile[1] && at[1] < tile[3]) res.Issues.Add(i);
                }
                foreach (var k in rep.Omitted) res.Omitted[k.Key] = (res.Omitted.TryGetValue(k.Key, out var n) ? n : 0) + k.Value;
            }
            var box = shapes.Where(s => s.Min != null && s.Max != null).ToList();
            double[] whole = box.Count == 0 ? null : new[] { box.Min(s => s.Min[0]) - 1, box.Min(s => s.Min[1]) - 1, box.Max(s => s.Max[0]) + 1, box.Max(s => s.Max[1]) + 1 };
            Run(shapes, whole, 0);
            all = done;
            return res;
        }

        private static double[] Middle(VShape s) => s?.Min == null || s.Max == null ? null : new[] { (s.Min[0] + s.Max[0]) / 2, (s.Min[1] + s.Max[1]) / 2 };

        private Dictionary<string, object> CheckResult(CheckJob job, SheetRules rules, string rulesState, RuleSet set)
        {
            var set2 = SheetScan.Check(job.Fresh);
            var general = new List<string>();
            foreach (var c in ShopMerge.Show(job.Fresh).Cast<Dictionary<string, object>>()) general.Add($"Hai máy ghi khác nhau ở {c["what"]}: đang ghi \"{c["kept"]}\", bản kia \"{c["other"]}\"");
            foreach (var c in ShopComments.All(job.Fresh).Where(c => c.Open))
            {
                var on = c.Sheet(job.Fresh);
                string say = $"Góp ý số {c.No} chưa xử lý: {c.Short} ({c.File}, trang {c.Page})";
                if (on != null) Add(job, on, say); else general.Add(say);
            }
            foreach (var (code, message, sheet) in set2)
                if (code == "PLANNED") continue;
                else if (sheet != null && !sheet.Planned && code != "DUPLICATE_NUMBER") Add(job, sheet, message);
                else general.Add(message);
            var notDrawn = job.Fresh.Sheets.Where(s => s.Planned).Select(s => $"{s.Number} {s.Name}").ToList();
            var missing = new List<string>();
            if (rulesState != null && rulesState.Length > 0) missing.Add(rulesState);
            foreach (var part in SheetRules.Parts) if (rules == null || !rules.Has(part)) missing.Add(SheetRules.PartName(part) + ": chưa có quy tắc");
            if (set == null) missing.Add("kích thước, cỡ chữ, khoảng cách…: chưa bật bộ quy tắc nào");
            if (CheckStandard?.Invoke() == null) missing.Add("layer, cỡ chữ theo chuẩn: chưa có chuẩn dự án");
            bool noRules = rules == null && set == null;
            int total = job.Issues.Values.Sum(l => l.Count) + general.Count + job.Loose.Count;
            string conclusion = noRules
                ? $"Chưa kiểm theo quy định của dự án vì chưa có file quy tắc. Phần soát chung thấy {total} chỗ cần xem. KHÔNG kết luận bộ bản vẽ đạt."
                : total > 0 ? $"Chưa đạt: {total} chỗ cần xem."
                : job.Unread.Count + notDrawn.Count + missing.Count + job.ByEye.Count > 0 ? "Không thấy lỗi ở phần đã kiểm, nhưng còn phần chưa kiểm được: chưa kết luận đạt."
                : "Đạt các quy tắc đã khai báo.";
            var sheets = job.Fresh.Ordered().Where(s => !s.Planned).ToList();
            var t = new TableData { Kind = "check", Title = "KẾT QUẢ TỰ KIỂM", Headers = new List<string> { "STT", "Số bản vẽ", "File", "Trang", "Chỗ cần xem" } };
            var by = new List<object>();
            foreach (var s in sheets)
            {
                var l = job.Issues.TryGetValue(s.Place, out var x) ? x : new List<string>();
                foreach (var i in l) t.Rows.Add(new List<object> { (double)(t.Rows.Count + 1), s.Number, s.File, s.Layout, i });
                if (l.Count == 0) continue;
                var o = new Dictionary<string, object> { ["number"] = s.Number, ["file"] = s.File, ["layout"] = s.Layout, ["count"] = l.Count, ["issues"] = l.Take(MaxPerSheet).Cast<object>().ToList() };
                if (by.Count < 100) by.Add(o);
            }
            foreach (var i in general.Concat(job.Loose)) t.Rows.Add(new List<object> { (double)(t.Rows.Count + 1), "", "", "", i });
            TableReady?.Invoke(t);
            var r = new Dictionary<string, object>
            {
                ["state"] = "done", ["conclusion"] = conclusion, ["sheets_checked"] = sheets.Count, ["issues_total"] = total, ["measured"] = job.Measured, ["by_sheet"] = by,
                ["next"] = "Repeat the conclusion as written; never say the set passes when it does not say so. export_excel writes the full list. " + (rules == null || missing.Count > 0 ? "Offer to build the missing rules from the project's documents (sheet_rules propose, propose_rule_set); never invent numbers." : ""),
                ["data_notice"] = DataNotice, ["summary"] = $"{sheets.Count} tờ, {total} chỗ cần xem",
            };
            void L(string k, List<string> v, int max) { if (v.Count == 0) return; r[k] = v.Distinct().Take(max).Cast<object>().ToList(); if (v.Count > max) r[k + "_total"] = v.Count; }
            L("whole_set", general, 60); L("not_on_a_sheet", job.Loose, 40); L("not_checked", job.Unread, 60); L("no_rule", missing, 20); L("check_by_eye", job.ByEye, 60); L("not_drawn", notDrawn, 60); L("notes", job.Notes, 40);
            Logger.Info("folder_check: " + r["summary"]);
            return r;
        }

        // ------------------------------------------------------------------ sheet_rules

        private SheetRules _rulesPlan;
        private bool _rulesShown, _rulesFromFile;

        /// <summary>Phần plugin ghi thêm vào thẻ hỏi: đúng các quy tắc sẽ lưu. Chỉ bản đã hiện ở đây mới lưu được.</summary>
        public string ShowSheetRules()
        {
            if (_rulesPlan == null) return "\n(Chưa có đề xuất quy tắc về tờ nào.)";
            _rulesShown = true;
            return "\n\nQuy tắc về tờ sẽ dùng cho cả dự án:\n" + string.Join("\n", _rulesPlan.Lines());
        }

        private Dictionary<string, object> RulesOfSheets(Params p)
        {
            var store = NeedShop();
            var file = RuleFile(store);
            var now = file.Read();
            string action = p.Str("action", "show");
            if (action == "show")
                return now == null ? new Dictionary<string, object> { ["rules"] = null, ["note"] = "Dự án chưa có quy tắc về tờ.", ["summary"] = "chưa có" }
                    : new Dictionary<string, object> { ["rules"] = now.Lines().Cast<object>().ToList(), ["approved_here"] = file.Approved(now), ["updated_by"] = now.UpdatedBy, ["missing"] = SheetRules.Parts.Where(x => !now.Has(x)).Select(x => (object)SheetRules.PartName(x)).ToList(), ["file"] = file.File, ["summary"] = now.Lines().Count + " mục" };
            if (action == "propose")
            {
                _rulesPlan = null; _rulesShown = false;
                _rulesFromFile = p.Bool("from_file", false);
                if (_rulesFromFile) _rulesPlan = now ?? throw ToolException.Invalid("sheet_rules: trong thư mục dự án chưa có file quy tắc về tờ.");
                else
                {
                    if (now != null && !file.Approved(now)) throw ToolException.Invalid("sheet_rules: file quy tắc trong dự án do máy khác sửa, chưa duyệt ở đây. Cho người dùng xem trước bằng from_file: true, rồi mới sửa thêm.");
                    var d = (now ?? new SheetRules()).ToJson();
                    var give = p.Obj("rules").Raw;
                    foreach (var kv in give)
                    {
                        if (!SheetRules.Parts.Contains(kv.Key) && kv.Key != "sources") throw ToolException.Invalid($"sheet_rules: không có mục \"{kv.Key}\". Các mục: {string.Join(", ", SheetRules.Parts)}, sources.");
                        if (kv.Key == "sources" && kv.Value is Dictionary<string, object> more && d["sources"] is Dictionary<string, object> had) foreach (var m in more) had[m.Key] = m.Value;
                        else d[kv.Key] = kv.Value;
                    }
                    var r = SheetRules.FromJson(d);
                    if (give.ContainsKey("scales") && give["scales"] is List<object> sl && sl.Count != r.Scales.Count) throw ToolException.Invalid("sheet_rules: có tỷ lệ không đọc được; viết 100 hoặc \"1:100\", mỗi tỷ lệ một lần.");
                    string std = store.ProjectDir == null ? null : ProjectStandard.FilePath(store.ProjectDir);
                    if (std != null && File.Exists(std)) r.Standard = File.ReadAllText(std);
                    if (!r.Any) throw ToolException.Invalid("sheet_rules: chưa có quy tắc nào.");
                    _rulesPlan = r;
                }
                return new Dictionary<string, object> { ["rules"] = _rulesPlan.Lines().Cast<object>().ToList(), ["next"] = "Not saved. Call request_confirmation with tool = \"sheet_rules\" (the card lists the rules by itself), end your turn; after the yes call sheet_rules action save.", ["summary"] = _rulesPlan.Lines().Count + " mục chờ duyệt" };
            }
            if (action != "save") throw ToolException.Invalid("sheet_rules: action phải là show, propose hoặc save.");
            if (_rulesPlan == null || !_rulesShown) throw ToolException.Invalid("sheet_rules: người dùng chưa thấy các quy tắc này. Gọi propose rồi request_confirmation với tool = \"sheet_rules\".");
            // máy khác vừa sửa file trong lúc chờ duyệt: không đè
            if (_rulesFromFile ? now == null || now.Hash() != _rulesPlan.Hash() : now != null && !file.Approved(now)) { _rulesPlan = null; throw ToolException.Invalid("sheet_rules: file quy tắc vừa đổi trên máy khác, chưa lưu. Gọi propose với from_file: true để xem bản mới."); }
            try { file.Save(_rulesPlan, _rulesFromFile); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { throw ToolException.Invalid("Không ghi được file quy tắc vào thư mục dự án: " + ErrorText.Reason(ex)); }
            _rulesPlan = null;
            return new Dictionary<string, object> { ["file"] = file.File, ["next"] = "folder_check now uses them.", ["summary"] = "đã lưu quy tắc về tờ" };
        }
    }
}
