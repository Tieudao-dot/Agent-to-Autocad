using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    // folder_sheets: danh sách tờ của cả bộ (docs/ke-hoach-ve-shop.md, việc 4a). Chỉ đọc bản vẽ; chỉ ghi file danh sách tờ của plugin.
    public sealed partial class FolderTools
    {
        /// <summary>Đọc tối đa chừng này giây mỗi lần gọi; còn file thì trả "more" để gọi tiếp.</summary>
        public static int ScanSeconds = 60;
        public const int MaxSheetsListed = 200;

        /// <summary>Chỗ lưu danh sách tờ của dự án đang gắn; null = chưa có dự án.</summary>
        public Func<ShopStore> Shop { get; set; }
        /// <summary>Phần trình bày tờ của chuẩn dự án (khung tên là block nào, ô nào là số tờ); null = chưa chốt.</summary>
        public Func<SheetStandard> ProjectSheet { get; set; }
        /// <summary>Các file đang mở trong AutoCAD: luôn đọc lại, không dùng kết quả nhớ.</summary>
        public Func<HashSet<string>> OpenFiles { get; set; }

        /// <summary>Đọc nhanh chỉ trang in + khung tên; null = dùng CadReader.</summary>
        public Func<string, CadDrawing> SheetReader { get; set; }

        private sealed class Scanned { public List<ShopSheet> Rows; public List<SheetPointer> Pointers; public List<string> Notes; }
        // đường dẫn | cỡ | giờ sửa | chuẩn khung tên → kết quả đọc
        private readonly Dictionary<string, Scanned> _scanned = new Dictionary<string, Scanned>(StringComparer.OrdinalIgnoreCase);

        private Dictionary<string, object> Sheets(FolderSet set, Params p, IReadOnlyList<string> scope)
        {
            var store = Shop?.Invoke();
            if (store == null) throw ToolException.Invalid("Đoạn chat này chưa gắn dự án nên chưa có chỗ lưu danh sách tờ. Nhờ khách bấm 📁.");
            string action = p.Str("action", "scan");
            switch (action)
            {
                case "scan": return ScanSheets(set, p, scope, store);
                case "show": return SheetResult(store.Load(), null);
                case "plan": return PlanSheets(p, store);
                case "revise": case "unrevise": case "submit": case "result": return Record(p, store, action);
                case "log": return SubmittalLog(store);
                case "settle": return Settle(p, store);
                case "board": return Board(store);
                case "comments": return Comments(set, p, scope, store, false);
                case "comment": return Comments(set, p, scope, store, true);
                default: throw ToolException.Invalid("folder_sheets: action phải là scan, show, plan, revise, unrevise, submit, result, log, comments, comment, settle hoặc board.");
            }
        }

        private Dictionary<string, object> ScanSheets(FolderSet set, Params p, IReadOnlyList<string> scope, ShopStore store)
        {
            if (CadReader == null) throw ToolException.Invalid("Máy này chưa đọc được bản vẽ CAD.");
            string sub = p.Has("sub") ? p.Str("sub") : null;
            var std = ProjectSheet?.Invoke();
            string stdKey = std == null ? "" : std.TitleBlock + "|" + string.Join(",", std.TitleTags.OrderBy(t => t.Key).Select(t => t.Key + "=" + t.Value));
            var listing = set.List(sub);
            var files = listing.Files.Where(f => f.Kind == "cad" && FolderScope.Allows(scope, f.Path) && !InShopFolder(f.Path) && (EndsWith(f.Path, ".dwg") || EndsWith(f.Path, ".dxf"))).ToList();
            var open = OpenFiles?.Invoke() ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var notes = new List<string>();
            var unread = new List<string>();
            var done = new List<(string file, Scanned read)>();
            var noSheet = new List<string>();
            int waiting = 0;
            var sw = Stopwatch.StartNew();
            foreach (var f in files)
            {
                string full;
                try { full = CheckCad(set, f.Path, scope); }
                catch (Exception ex) when (ex is FolderException || ex is ToolException) { unread.Add(f.Path + ": " + ErrorText.Reason(ex)); continue; }
                var info = new FileInfo(full);
                string key = full + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks + "|" + stdKey;
                Scanned s = null;
                if (!open.Contains(full)) lock (_lock) _scanned.TryGetValue(key, out s);
                if (s == null)
                {
                    if (sw.Elapsed.TotalSeconds > ScanSeconds) { waiting++; continue; }
                    try
                    {
                        var d = (SheetReader ?? CadReader)(full);
                        s = new Scanned { Notes = new List<string>() };
                        s.Rows = SheetScan.Rows(d, f.Path, std, s.Notes);
                        s.Pointers = SheetScan.Pointers(d, f.Path);
                        if (!d.Live) lock (_lock) _scanned[key] = s;
                    }
                    catch (Exception ex) { unread.Add(f.Path + ": không mở được (" + ErrorText.Reason(ex) + ")"); continue; }
                }
                notes.AddRange(s.Notes);
                if (s.Rows.Count == 0) noSheet.Add(f.Path);
                done.Add((f.Path, s));
            }
            var gone = new List<string>();
            bool whole = sub == null && scope.Count == 0 && !listing.Truncated;
            string warn = store.Update(d =>
            {
                foreach (var (file, read) in done) { d.ReplaceFile(file, read.Rows.Select(r => ShopSheet.FromJson(r.ToJson()))); d.ReplacePointers(file, read.Pointers); }
                if (!whole) { notes.AddRange(d.ReturnHistory()); return; }
                var have = new HashSet<string>(files.Select(f => f.Path), StringComparer.OrdinalIgnoreCase);
                gone.AddRange(d.Sheets.Where(s => !s.Planned && !have.Contains(s.File)).Select(s => s.File).Distinct(StringComparer.OrdinalIgnoreCase));
                d.DropFiles(f => !have.Contains(f));
                notes.AddRange(d.ReturnHistory());
                var kept = d.Removed.Select(s => s.Number.Length > 0 ? s.Number : s.File).ToList();
                if (kept.Count > 0) notes.Add("Không còn thấy trong bản vẽ nhưng vẫn giữ lần sửa / lần trình: " + string.Join(", ", kept.Take(30)));
            });
            Logger.Info($"folder_sheets: {done.Count} file, chờ {waiting}, lỗi {unread.Count}");
            var res = SheetResult(store.Load(), waiting > 0 ? $"Còn {waiting} file chưa đọc: gọi lại folder_sheets action scan để đọc tiếp trước khi kết luận thiếu tờ." : null);
            res["state"] = waiting > 0 ? "more" : "done";
            res["files_read"] = done.Count;
            void L(string k, List<string> v) { if (v.Count > 0) res[k] = v.Take(60).Cast<object>().ToList(); }
            L("notes", notes); L("not_read", unread); L("files_without_sheets", noSheet); L("files_gone", gone);
            if (listing.Truncated) res["truncated"] = "Thư mục có quá nhiều file: danh sách chưa đủ, quét từng thư mục con bằng sub.";
            if (warn != null) res["warning"] = warn;
            if (std == null || string.IsNullOrEmpty(std.TitleBlock)) res["hint"] = "Dự án chưa chốt khung tên: plugin tự nhận theo tên ô. Nhận sai thì chốt bằng folder_cad_standard (title_block).";
            return res;
        }

        private static bool EndsWith(string s, string ext) => s.EndsWith(ext, StringComparison.OrdinalIgnoreCase);
        internal static bool InShopFolder(string vpath) => vpath.Split('/', '\\').Any(x => x.Equals(ShopStore.FolderName, StringComparison.OrdinalIgnoreCase));

        private static Dictionary<string, object> PlanSheets(Params p, ShopStore store)
        {
            string mode = p.Str("mode", null);
            if (mode != null && mode != "one_file" && mode != "many_files") throw ToolException.Invalid("mode phải là one_file hoặc many_files.");
            var add = Rows(p.Get("sheets")).Select(ShopSheet.FromJson).Where(s => s.Number.Trim().Length > 0).ToList();
            var remove = Strings(p.Get("remove")) ?? new List<string>();
            if (mode == null && add.Count == 0 && remove.Count == 0) throw ToolException.Invalid("folder_sheets plan: cần sheets (number, name), remove (số tờ dự kiến bỏ đi) hoặc mode.");
            var skipped = new List<string>();
            string warn = store.Update(d =>
            {
                if (mode != null) d.Mode = mode;
                foreach (var n in remove)
                    if (d.Sheets.RemoveAll(s => s.Planned && SheetNumbering.Key(s.Number) == SheetNumbering.Key(n)) == 0) skipped.Add(n + ": không có tờ dự kiến nào mang số này");
                foreach (var s in add)
                {
                    var old = d.Sheets.FirstOrDefault(x => SheetNumbering.Key(x.Number) == SheetNumbering.Key(s.Number));
                    if (old != null && !old.Planned) { skipped.Add(s.Number + ": đã có ở " + old.File + " · " + old.Layout); continue; }
                    if (old != null) { old.Name = s.Name.Length > 0 ? s.Name : old.Name; if (s.ScaleText.Length > 0) old.ScaleText = s.ScaleText; continue; }
                    d.Sheets.Add(new ShopSheet { Number = s.Number.Trim(), Name = s.Name.Trim(), ScaleText = s.ScaleText.Trim() });
                }
            });
            var r = SheetResult(store.Load(), null);
            if (skipped.Count > 0) r["skipped"] = skipped.Cast<object>().ToList();
            if (warn != null) r["warning"] = warn;
            return r;
        }

        private const string AskConflicts = "Two computers wrote different things in the same place. Show the user both versions, ask which one is right, then folder_sheets action settle (items, use = kept | other | both). Never choose for them.";

        private Dictionary<string, object> Board(ShopStore store)
        {
            var d = store.Load();
            BoardReady?.Invoke(ShopBoard.Markdown(d));
            return new Dictionary<string, object>
            {
                ["counts"] = d.Sheets.GroupBy(s => ShopBoard.Group(ShopBoard.Status(s))).ToDictionary(g => g.Key, g => (object)g.Count()), ["open_comments"] = ShopComments.All(d).Count(c => c.Open),
                ["returned"] = d.Ordered().Where(s => ShopBoard.Status(s).StartsWith("Bị trả", StringComparison.Ordinal)).Take(60).Select(s => (object)s.Number).ToList(),
                ["next"] = "The table is already on screen: do not repeat it, only say what needs attention first.", ["summary"] = d.Sheets.Count + " tờ",
            };
        }

        private static Dictionary<string, object> Settle(Params p, ShopStore store)
        {
            var items = p.Array("items").OfType<double>().Select(x => (int)x).Distinct().ToList();
            if (items.Count == 0) throw ToolException.Invalid("folder_sheets settle: cần items (số trong mục conflicts).");
            var said = new List<string>();
            string use = p.Str("use"), warn = store.Update(d => { foreach (int no in items) said.Add(ShopMerge.Settle(d, no, use)); });
            var r = SheetResult(store.Load(), null);
            r["done"] = said.Cast<object>().ToList();
            if (warn != null) r["warning"] = warn;
            return r;
        }

        internal static Dictionary<string, object> SheetResult(ShopProject d, string note)
        {
            var rows = d.Ordered();
            var issues = SheetScan.Check(d).Where(i => i.code != "PLANNED").ToList();
            var r = new Dictionary<string, object>
            {
                ["mode"] = d.Mode.Length > 0 ? d.Mode : "chưa chọn",
                ["count"] = rows.Count,
                ["sheets"] = rows.Take(MaxSheetsListed).Select(s =>
                {
                    var o = new Dictionary<string, object> { ["number"] = s.Number, ["name"] = s.Name };
                    if (s.Planned) o["planned"] = true; else { o["file"] = s.File; o["layout"] = s.Layout; }
                    if (s.ScaleText.Length > 0 || s.Scales.Count > 0) o["scale"] = s.ScaleText.Length > 0 ? s.ScaleText : "1:" + ProjectStandard.Num(s.Scales[0]);
                    if (s.Paper.Length > 0) o["paper"] = s.Paper;
                    if (s.Revision.Length > 0) o["revision"] = s.Revision;
                    return (object)o;
                }).ToList(),
                ["issues"] = issues.Take(100).Select(i => (object)(i.code + ": " + i.message)).ToList(),
                ["data_notice"] = DataNotice,
                ["summary"] = $"{rows.Count} tờ, {issues.Count} chỗ cần xem",
            };
            if (rows.Count > MaxSheetsListed) r["truncated"] = $"Chỉ hiện {MaxSheetsListed}/{rows.Count} tờ.";
            if (note != null) r["note"] = note;
            var both = ShopMerge.Show(d);
            if (both.Count > 0) { r["conflicts"] = both; r["conflicts_next"] = AskConflicts; }
            return r;
        }
    }
}
