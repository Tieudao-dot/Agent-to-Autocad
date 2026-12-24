using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    // folder_edit: sửa khung tên nhiều file đang đóng (việc 4b). plan chỉ đọc; run chỉ chạy đúng kế hoạch người dùng vừa thấy trên thẻ.
    public sealed partial class FolderTools
    {
        /// <summary>(nguồn, đích, việc) → AutoCAD ghi file đích; null = máy này không sửa được.</summary>
        public Action<string, string, FileEdit> SheetEditor { get; set; }
        /// <summary>"Chỉ xem" đang bật…: vì sao không được ghi; null = được.</summary>
        public Func<string> EditRefusal { get; set; }

        private sealed class EditPlan { public List<FileEdit> Items = new List<FileEdit>(); public string Stamp; public bool Shown, Started; }
        private EditPlan _plan;

        /// <summary>Phần plugin ghi thêm vào thẻ hỏi: đúng các file sẽ đụng tới. Chỉ kế hoạch đã hiện ở đây mới chạy được.</summary>
        public string ShowEditPlan()
        {
            var plan = _plan;
            if (plan == null || plan.Items.Count == 0) return "\n(Chưa có kế hoạch sửa file nào.)";
            plan.Shown = true;
            var lines = plan.Items.Select(i => "• " + i.File + ": " + i.Text).ToList();
            return $"\n\n{plan.Items.Count} file sẽ được ghi (nút Hoàn tác / U không gỡ được; bản cũ giữ trong \"{ShopStore.FolderName}\\{SheetBatch.BackupFolder}\"):\n" + string.Join("\n", lines.Take(40)) + (lines.Count > 40 ? $"\n… và {lines.Count - 40} file nữa" : "");
        }

        private Dictionary<string, object> EditSheets(FolderSet set, Params p, IReadOnlyList<string> scope)
        {
            var store = Shop?.Invoke() ?? throw ToolException.Invalid("Đoạn chat này chưa gắn dự án. Nhờ khách bấm 📁.");
            if (store.Folder == null) throw ToolException.Invalid("Dự án chưa có thư mục nên không có chỗ giữ bản sao.");
            string action = p.Str("action", "plan");
            if (action == "run") return RunEdits(store);
            if (action != "plan") throw ToolException.Invalid("folder_edit: action phải là plan hoặc run.");
            _plan = null;
            var plan = new EditPlan { Stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss") };
            string first = plan.Stamp;
            for (int i = 2; Directory.Exists(Path.Combine(store.Folder, SheetBatch.BackupFolder, plan.Stamp)); i++) plan.Stamp = first + "-" + i;   // hai lần trong cùng một giây
            var skipped = new List<string>();
            if (p.Has("restore")) PlanRestore(set, store, p.Str("restore"), plan, scope);
            else if (p.Has("fix_safe"))
            {
                if (!PlanSafe(set, store, p, plan, scope, skipped, out int left))
                    return new Dictionary<string, object> { ["state"] = "more", ["left"] = left, ["next"] = "Call folder_edit plan again with the same arguments.", ["summary"] = $"đang soát, còn {left} file" };
            }
            else
            {
                PlanChanges(set, store, p, plan, scope, skipped);
                PlanNew(set, p, plan, scope);
            }
            if (plan.Items.Count == 0) return new Dictionary<string, object> { ["files"] = 0, ["skipped"] = skipped.Cast<object>().ToList(), ["summary"] = "không có file nào phải sửa", ["note"] = "Không có gì để ghi." };
            _plan = plan;
            return new Dictionary<string, object>
            {
                ["files"] = plan.Items.Count,
                ["plan"] = plan.Items.Take(60).Select(i => (object)(i.File + ": " + i.Text)).ToList(),
                ["skipped"] = skipped.Cast<object>().ToList(),
                ["next"] = "Nothing is written yet. Call request_confirmation with tool = \"folder_edit\" and a short text (the card lists the files by itself), end your turn; after the user agrees call folder_edit action run.",
                ["summary"] = $"{plan.Items.Count} file sẽ sửa",
            };
        }

        private void PlanChanges(FolderSet set, ShopStore store, Params p, EditPlan plan, IReadOnlyList<string> scope, List<string> skipped)
        {
            var data = store.Load();
            var std = ProjectSheet?.Invoke();
            var open = OpenFiles?.Invoke() ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var wanted = new List<(ShopSheet sheet, Dictionary<string, object> set, string tab)>();
            var all = p.ObjOpt("set_all")?.Raw;
            if (all != null) foreach (var s in data.Sheets.Where(s => !s.Planned && s.Block.Length > 0)) wanted.Add((s, all, null));
            foreach (var c in Rows(p.Get("changes")))
            {
                string S(string k) => c.TryGetValue(k, out var v) && v is string x ? x.Trim() : "";
                var hits = data.Sheets.Where(s => !s.Planned && (S("number").Length == 0 || SheetNumbering.Key(s.Number) == SheetNumbering.Key(S("number")))
                    && (S("file").Length == 0 || s.File.Equals(S("file").Replace('\\', '/'), StringComparison.OrdinalIgnoreCase)) && (S("layout").Length == 0 || s.Layout.Equals(S("layout"), StringComparison.OrdinalIgnoreCase))).ToList();
                if (S("number").Length + S("file").Length == 0) throw ToolException.Invalid("folder_edit: mỗi mục changes cần number hoặc file.");
                if (hits.Count != 1) throw ToolException.Invalid($"folder_edit: \"{S("number")}{S("file")}\" khớp {hits.Count} tờ trong danh sách" + (hits.Count > 1 ? ": " + string.Join("; ", hits.Take(10).Select(h => h.File + " · " + h.Layout)) + ". Thêm file / layout." : ". Gọi folder_sheets scan trước."));
                wanted.Add((hits[0], c.TryGetValue("set", out var sv) ? sv as Dictionary<string, object> ?? new Dictionary<string, object>() : new Dictionary<string, object>(), S("rename_tab").Length > 0 ? S("rename_tab") : null));
            }
            var edits = new Dictionary<string, FileEdit>(StringComparer.OrdinalIgnoreCase);
            var newNumber = new Dictionary<string, string>();
            foreach (var g in wanted.GroupBy(w => w.sheet.File, StringComparer.OrdinalIgnoreCase))
            {
                var e = Begin(set, g.Key, scope, open, skipped);
                if (e == null) continue;
                var d = (SheetReader ?? CadReader)(e.Full);
                var titles = d.Sheets.SelectMany(s => SheetInfo.TitleBlocks(s.Entities, std?.TitleBlock, std?.TitleTags)).Concat(SheetInfo.TitleBlocks(d.Entities, std?.TitleBlock, std?.TitleTags)).ToList();
                var said = new List<string>();
                foreach (var (sheet, values, tab) in g)
                {
                    var t = titles.FirstOrDefault(x => x.Handle.Equals(sheet.Handle, StringComparison.OrdinalIgnoreCase)) ?? throw ToolException.Invalid($"folder_edit: không thấy khung tên của tờ {sheet.Number} trong {sheet.File}. Quét lại bằng folder_sheets.");
                    foreach (var kv in values)
                    {
                        var (tag, old) = TagOf(t, kv.Key, sheet.File);
                        string v = Convert.ToString(kv.Value, System.Globalization.CultureInfo.InvariantCulture) ?? "";
                        if (v == old) continue;
                        e.Set(t.Handle, tag, v);
                        said.Add($"{(sheet.Number.Length > 0 ? sheet.Number + " " : "")}{tag}: \"{old}\" → \"{v}\"");
                        if (t.Tags.TryGetValue("number", out var nt) && nt.Equals(tag, StringComparison.OrdinalIgnoreCase)) newNumber[sheet.Place] = v;
                    }
                    if (tab != null && !tab.Equals(sheet.Layout, StringComparison.Ordinal))
                    {
                        if (sheet.Layout == "Model") throw ToolException.Invalid($"folder_edit: tờ {sheet.Number} nằm trong Model, không có tab.");
                        if (d.Sheets.Any(s => s.Name.Equals(tab, StringComparison.OrdinalIgnoreCase) && !s.Name.Equals(sheet.Layout, StringComparison.OrdinalIgnoreCase))) throw ToolException.Invalid($"folder_edit: {sheet.File} đã có trang \"{tab}\".");
                        e.Tabs[sheet.Layout] = tab;
                        said.Add($"tab \"{sheet.Layout}\" → \"{tab}\"");
                    }
                }
                e.Text = string.Join("; ", said);
                edits[e.File] = e;
            }
            // ký hiệu cắt / chi tiết trỏ tới tờ đổi số (hoặc đang lệch sẵn khi fix_refs)
            bool fix = p.Bool("fix_refs", false);
            foreach (var r in data.Pointers)
            {
                var t = r.Find(data.Sheets);
                if (t == null) continue;
                bool moved = newNumber.TryGetValue(t.Place, out var number);
                if (!moved) number = t.Number;
                if ((!moved && !fix) || number.Length == 0 || number == r.Value) continue;
                if (!edits.TryGetValue(r.File, out var e))
                {
                    e = Begin(set, r.File, scope, open, skipped);
                    if (e == null) continue;
                    edits[r.File] = e;
                }
                e.Set(r.Handle, r.Tag, number);
                e.Text += (e.Text.Length > 0 ? "; " : "") + $"ký hiệu {r.Value} → {number}";
            }
            plan.Items.AddRange(edits.Values.Where(e => e.Blocks.Count + e.Tabs.Count > 0).OrderBy(e => e.File, StringComparer.OrdinalIgnoreCase));
        }

        private static (string tag, string old) TagOf(TitleBlock t, string key, string file)
        {
            string tag = t.Tags.TryGetValue(key, out var x) ? x : t.Attributes.Select(a => a.Key).FirstOrDefault(a => a.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (tag == null) throw ToolException.Invalid($"folder_edit: khung tên trong {file} không có ô \"{key}\". Các ô: {string.Join(", ", t.Attributes.Select(a => a.Key))}.");
            return (tag, t.Attributes.First(a => a.Key.Equals(tag, StringComparison.OrdinalIgnoreCase)).Value);
        }

        private FileEdit Begin(FolderSet set, string file, IReadOnlyList<string> scope, HashSet<string> open, List<string> skipped)
        {
            string full;
            try { full = CheckCad(set, file, scope); }
            catch (Exception ex) when (ex is FolderException || ex is ToolException) { skipped.Add(file + ": " + ErrorText.Reason(ex)); return null; }
            if (!EndsWith(full, ".dwg")) { skipped.Add(file + ": chỉ sửa được file .dwg"); return null; }
            if (open.Contains(full)) { skipped.Add(file + ": đang mở trong AutoCAD này. Bản vẽ đang làm thì dùng update_sheet / sheet_ref; bản khác thì nhờ người dùng đóng lại"); return null; }
            string busy = SheetBatch.Busy(full);
            if (busy != null) { skipped.Add(file + ": " + busy); return null; }
            return new FileEdit { File = file, Full = full, Ticks = File.GetLastWriteTimeUtc(full).Ticks };
        }

        private void PlanNew(FolderSet set, Params p, EditPlan plan, IReadOnlyList<string> scope)
        {
            var std = ProjectSheet?.Invoke();
            foreach (var n in Rows(p.Get("new_files")))
            {
                string S(string k) => n.TryGetValue(k, out var v) && v is string x ? x.Trim().Replace('\\', '/') : "";
                string file = S("file"), template = S("template");
                if (file.Length == 0 || template.Length == 0) throw ToolException.Invalid("folder_edit: new_files cần file (đường dẫn trong dự án) và template (file khung tên).");
                if (!EndsWith(file, ".dwg")) file += ".dwg";
                if (!FolderScope.Allows(scope, file)) throw new ToolException("OUT_OF_SCOPE", string.Format(OutOfScope, string.Join(", ", scope.Take(6))));
                var (fr, rel) = set.Split(file);
                string full = FolderReader.Resolve(fr.Full, rel);
                if (File.Exists(full) || plan.Items.Any(i => i.Full.Equals(full, StringComparison.OrdinalIgnoreCase))) throw ToolException.Invalid($"folder_edit: đã có {file}, không ghi đè. Chọn tên khác.");
                var e = new FileEdit { File = file, Full = full, Template = template, TemplateFull = CheckCad(set, template, scope), Text = "file mới từ " + template };
                if (EndsWith(e.TemplateFull, ".dxf")) throw ToolException.Invalid("folder_edit: file khung tên phải là .dwg hoặc .dwt.");
                if (n.TryGetValue("set", out var sv) && sv is Dictionary<string, object> values && values.Count > 0)
                {
                    var d = (SheetReader ?? CadReader)(e.TemplateFull);
                    var titles = d.Sheets.OrderBy(s => s.Order).SelectMany(s => SheetInfo.TitleBlocks(s.Entities, std?.TitleBlock, std?.TitleTags)).Concat(SheetInfo.TitleBlocks(d.Entities, std?.TitleBlock, std?.TitleTags)).ToList();
                    if (titles.Count == 0) throw ToolException.Invalid($"folder_edit: {template} không có khung tên nhận ra được.");
                    foreach (var kv in values) e.Set(titles[0].Handle, TagOf(titles[0], kv.Key, template).tag, Convert.ToString(kv.Value, System.Globalization.CultureInfo.InvariantCulture) ?? "");
                    e.Text += " (" + string.Join(", ", values.Select(v => v.Key + " = " + v.Value)) + ")";
                    if (S("tab").Length > 0 && d.Sheets.Count > 0) e.Tabs[d.Sheets.OrderBy(s => s.Order).First().Name] = S("tab");
                }
                if (S("base").Length > 0)
                {
                    e.Base = S("base"); e.BaseFull = CheckCad(set, e.Base, scope);
                    if (!EndsWith(e.BaseFull, ".dwg")) throw ToolException.Invalid("folder_edit: bản vẽ nền phải là .dwg.");
                    e.Text += ", nền " + e.Base;
                }
                plan.Items.Add(e);
            }
        }

        private static void PlanRestore(FolderSet set, ShopStore store, string stamp, EditPlan plan, IReadOnlyList<string> scope)
        {
            string root = Path.Combine(store.Folder, SheetBatch.BackupFolder);
            var have = Directory.Exists(root) ? Directory.GetDirectories(root).Select(Path.GetFileName).OrderByDescending(x => x, StringComparer.Ordinal).ToList() : new List<string>();
            if (!have.Contains(stamp)) throw ToolException.Invalid("folder_edit: không có bản sao \"" + stamp + "\". Đang có: " + (have.Count == 0 ? "chưa có bản nào" : string.Join(", ", have.Take(15))) + ".");
            string dir = Path.Combine(root, stamp);
            foreach (var f in Directory.GetFiles(dir, "*.dwg", SearchOption.AllDirectories))
            {
                string v = f.Substring(dir.Length + 1).Replace('\\', '/');
                string full = CheckCad(set, v, scope);
                plan.Items.Add(new FileEdit { File = v, Full = full, RestoreFull = f, Ticks = File.GetLastWriteTimeUtc(full).Ticks, Text = "lấy lại bản lúc " + stamp });
            }
        }

        private Dictionary<string, object> RunEdits(ShopStore store)
        {
            var plan = _plan;
            if (plan == null) throw ToolException.Invalid("folder_edit: chưa có kế hoạch. Gọi action plan trước.");
            if (!plan.Shown) throw ToolException.Invalid("folder_edit: người dùng chưa thấy kế hoạch này. Gọi request_confirmation với tool = \"folder_edit\" rồi kết thúc lượt.");
            string no = EditRefusal?.Invoke();
            if (no != null) throw new ToolException(ErrorCodes.ReadOnly, "folder_edit: " + no);
            if (SheetEditor == null) throw ToolException.Invalid("Máy này chưa sửa được file đang đóng.");
            plan.Started = true;
            var batch = new SheetBatch { Edit = SheetEditor, Read = SheetReader ?? CadReader };
            string backup = Path.Combine(store.EnsureFolder(), SheetBatch.BackupFolder, plan.Stamp);
            var sw = Stopwatch.StartNew();
            var results = new List<object>();
            int ok = 0;
            foreach (var e in plan.Items.Where(i => !i.Done).ToList())
            {
                if (sw.Elapsed.TotalSeconds > ScanSeconds) break;
                var r = batch.Run(e, backup);
                e.Done = true;
                if (r.State == "done") ok++;
                results.Add(r.File + ": " + (r.State == "done" ? "xong" + (r.Message.Length > 0 ? ", " + r.Message : "") : r.State + ", " + r.Message));
            }
            int left = plan.Items.Count(i => !i.Done);
            if (left == 0) _plan = null;
            Logger.Info($"folder_edit: {ok}/{results.Count} file, còn {left}");
            return new Dictionary<string, object>
            {
                ["state"] = left > 0 ? "more" : "done", ["written"] = ok, ["results"] = results, ["left"] = left, ["backup"] = plan.Stamp,
                ["note"] = (left > 0 ? "Gọi lại action run để làm tiếp. " : "Gọi folder_sheets action scan để cập nhật danh sách tờ. ") + "Báo người dùng từng file chưa sửa được và vì sao; lấy lại bản cũ: folder_edit plan với restore = \"" + plan.Stamp + "\".",
                ["summary"] = $"đã ghi {ok} file" + (left > 0 ? $", còn {left}" : ""),
            };
        }
    }
}
