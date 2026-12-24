using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    // folder_submit compare: hồ sơ đã trình so với bản vẽ bây giờ, hoặc so với một hồ sơ khác. Chỉ đọc.
    public sealed partial class FolderTools
    {
        private const int MaxChangesPerSheet = 20;

        private sealed class Pack
        {
            public string Name, Dir;
            public List<(string number, string name, string rev, string file, string copy)> Sheets = new List<(string, string, string, string, string)>();
            public Dictionary<string, string> Hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public string At(string rel) => Path.Combine(Dir, rel.Replace('/', Path.DirectorySeparatorChar));
        }

        private sealed class SheetDiff { public string Number, Name; public List<ShapeChange> Items = new List<ShapeChange>(); public double Near; }

        private sealed class DiffJob
        {
            public string Key;
            public List<string> Files;
            public int Next;
            public Dictionary<string, SheetDiff> Sheets = new Dictionary<string, SheetDiff>(StringComparer.OrdinalIgnoreCase);
            public List<string> Bases = new List<string>(), Notes = new List<string>(), NotCompared = new List<string>();
            public HashSet<string> Unread = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
        private DiffJob _diffJob;

        /// <summary>Các thư mục hồ sơ, mới nhất trước ("2026-12-24 (10)" sau "2026-12-24 (2)").</summary>
        private static List<string> PackageDirs(string root)
        {
            int Turn(string n) { int i = n.IndexOf('('); return i > 0 && int.TryParse(n.Substring(i + 1).TrimEnd(')'), out var k) ? k : 1; }
            if (!Directory.Exists(root)) return new List<string>();
            return Directory.GetDirectories(root).Where(d => !Path.GetFileName(d).StartsWith(TempPrefix, StringComparison.Ordinal))
                .OrderByDescending(d => Path.GetFileName(d).Split(' ')[0], StringComparer.Ordinal).ThenByDescending(d => Turn(Path.GetFileName(d))).ToList();
        }

        private static Pack OpenPack(string root, string name)
        {
            var dirs = PackageDirs(root);
            if (dirs.Count == 0) throw ToolException.Invalid("folder_submit: chưa có hồ sơ trình nào do CAD gom, nên chưa có gì để so.");
            string dir = name == null ? dirs[0] : dirs.FirstOrDefault(d => Path.GetFileName(d).Equals(name, StringComparison.OrdinalIgnoreCase));
            if (dir == null) throw ToolException.Invalid($"folder_submit: không có hồ sơ \"{name}\". Đang có: {string.Join(", ", dirs.Take(15).Select(Path.GetFileName))}.");
            var k = new Pack { Name = Path.GetFileName(dir), Dir = dir };
            Dictionary<string, object> m;
            try { m = JsonCodec.ParseObject(File.ReadAllText(Path.Combine(dir, ManifestName), Encoding.UTF8)); }
            catch (Exception ex) when (!(ex is OutOfMemoryException)) { throw ToolException.Invalid($"folder_submit: không đọc được {ManifestName} của hồ sơ {k.Name}: {ErrorText.Reason(ex)}"); }
            // chỉ nhận đường dẫn nằm trong chính hồ sơ này
            bool Inside(string rel) => rel.Length > 0 && Path.GetFullPath(k.At(rel)).StartsWith(Path.GetFullPath(dir) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            foreach (var s in (m.TryGetValue("sheets", out var sv) ? sv as List<object> : null ?? new List<object>()).OfType<Dictionary<string, object>>())
                k.Sheets.Add((ShopRecords.S(s, "number"), ShopRecords.S(s, "name"), ShopRecords.S(s, "rev"), ShopRecords.S(s, "file"), Inside(ShopRecords.S(s, "copy")) ? ShopRecords.S(s, "copy") : ""));
            foreach (var f in (m.TryGetValue("files", out var fv) ? fv as List<object> : null ?? new List<object>()).OfType<Dictionary<string, object>>())
                if (Inside(ShopRecords.S(f, "path"))) k.Hashes[ShopRecords.S(f, "path")] = ShopRecords.S(f, "sha256");
            if (k.Sheets.All(s => s.copy.Length == 0)) throw ToolException.Invalid($"folder_submit: hồ sơ {k.Name} chỉ có PDF, không có bản DWG để so.");
            return k;
        }

        private Dictionary<string, object> CompareSubmits(FolderSet set, ShopStore store, string root, Params p, IReadOnlyList<string> scope)
        {
            if (ShapeReader == null) throw ToolException.Invalid("Máy này chưa đọc được hình của file đang đóng.");
            var a = OpenPack(root, p.Str("from", null));
            var b = p.Has("with") ? OpenPack(root, p.Str("with")) : null;
            if (b != null && b.Name == a.Name) throw ToolException.Invalid("folder_submit: hai hồ sơ phải khác nhau.");
            var data = store.Load();
            var wanted = p.Has("sheets") ? new HashSet<string>(p.Strings("sheets", 1).Select(SheetNumbering.Key), StringComparer.OrdinalIgnoreCase) : null;
            var old = a.Sheets.Where(s => wanted == null || wanted.Contains(SheetNumbering.Key(s.number))).ToList();
            if (old.Count == 0) throw ToolException.Invalid($"folder_submit: hồ sơ {a.Name} không có các tờ này. Trong hồ sơ: {string.Join(", ", a.Sheets.Take(60).Select(s => s.number))}.");
            string key = a.Name + "|" + b?.Name + "|" + string.Join(",", old.Select(s => s.number));
            if (_diffJob?.Key != key) _diffJob = new DiffJob { Key = key, Files = old.Where(s => s.copy.Length > 0).Select(s => s.file).Distinct(StringComparer.OrdinalIgnoreCase).ToList() };
            var job = _diffJob;
            var std = ProjectSheet?.Invoke();
            var sw = Stopwatch.StartNew();
            while (job.Next < job.Files.Count && sw.Elapsed.TotalSeconds < ScanSeconds)
            {
                string file = job.Files[job.Next++];
                try { CompareFile(set, job, a, b, file, old, std, scope); }
                catch (Exception ex) when (!(ex is OutOfMemoryException)) { job.Unread.Add(file); job.NotCompared.Add(file + ": " + ErrorText.Reason(ex)); }
            }
            int left = job.Files.Count - job.Next;
            if (left > 0) return new Dictionary<string, object> { ["state"] = "more", ["left"] = left, ["next"] = "Call folder_submit compare again with the same arguments; no conclusion yet.", ["summary"] = $"đã so {job.Next}/{job.Files.Count} file" };
            _diffJob = null;
            return DiffResult(job, a, b, old, data, wanted != null);
        }

        private void CompareFile(FolderSet set, DiffJob job, Pack a, Pack b, string file, List<(string number, string name, string rev, string file, string copy)> old, SheetStandard std, IReadOnlyList<string> scope)
        {
            string was = old.First(s => s.file.Equals(file, StringComparison.OrdinalIgnoreCase)).copy, before = a.At(was), now;
            if (!File.Exists(before)) throw new FolderException($"bản trong hồ sơ {a.Name} không còn");
            if (b == null) now = CheckCad(set, file, scope);
            else
            {
                string copy = b.Sheets.Where(s => s.file.Equals(file, StringComparison.OrdinalIgnoreCase)).Select(s => s.copy).FirstOrDefault(c => c.Length > 0);
                if (copy == null) throw new FolderException($"hồ sơ {b.Name} không có bản DWG của file này");
                now = b.At(copy);
                if (!File.Exists(now)) throw new FolderException($"bản trong hồ sơ {b.Name} không còn");
            }
            string h = Hash(before);
            if (a.Hashes.TryGetValue(was, out var kept) && kept != h) job.Notes.Add($"{file}: bản trong hồ sơ {a.Name} đã bị sửa sau khi trình, kết quả so không còn đúng với bản đã gửi");
            CompareBases(set, job, a, b, file, now);
            bool unsaved = b == null && Unsaved?.Invoke(now) == true;
            if (unsaved) job.Notes.Add(file + ": đang mở, so với cả phần chưa lưu");
            else if (Hash(now) == h) return;   // y nguyên từng byte

            var oldShapes = ShapeReader(before); var newShapes = ShapeReader(now);
            string cut = oldShapes.Incomplete ?? newShapes.Incomplete;
            if (cut != null) throw new FolderException("chưa đọc hết hình (" + cut + ")");
            var read = SheetReader ?? CadReader;
            var oldCad = read(before); var newCad = read(now);
            var oldRows = SheetScan.Rows(oldCad, file, std, new List<string>()); var newRows = SheetScan.Rows(newCad, file, std, new List<string>());
            var oldFrames = Frames(oldRows, oldCad, oldShapes); var newFrames = Frames(newRows, newCad, newShapes);
            var sent = new HashSet<string>(old.Where(s => s.file.Equals(file, StringComparison.OrdinalIgnoreCase)).Select(s => s.number), StringComparer.OrdinalIgnoreCase);
            // tờ đổi số vẫn là một tờ: gọi theo số lúc trình
            string Number(ShopSheet s) => oldRows.FirstOrDefault(o => o.Place == s.Place)?.Number ?? s.Number;
            int loose = 0;
            foreach (var c in ShopDiff.Compare(oldShapes, newShapes))
            {
                var on = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (c.Old != null) foreach (var s in SheetsAt(oldRows, oldFrames, c.Old.Layout, Middle(c.Old) ?? c.Old.Insert)) on.Add(Number(s));
                if (c.New != null) foreach (var s in SheetsAt(newRows, newFrames, c.New.Layout, Middle(c.New) ?? c.New.Insert)) on.Add(Number(s));
                if (on.Count == 0) loose++;
                foreach (var n in on.Where(sent.Contains))
                {
                    if (!job.Sheets.TryGetValue(n, out var d))
                    {
                        var w = newFrames.Concat(oldFrames).Where(f => Number(f.s) == n).Select(f => f.w).FirstOrDefault();
                        job.Sheets[n] = d = new SheetDiff { Number = n, Near = w == null ? 10 : Math.Max(w[2] - w[0], w[3] - w[1]) * 0.03 };
                    }
                    d.Items.Add(c);
                }
            }
            if (loose > 0) job.Notes.Add($"{file}: {loose} chỗ đổi nằm ngoài mọi tờ");
        }

        /// <summary>Nền, ảnh gắn trong bản vẽ: so cả file, vì đổi nền thì hình in ra đổi dù bản vẽ không đổi.</summary>
        private void CompareBases(FolderSet set, DiffJob job, Pack a, Pack b, string file, string now)
        {
            if (AttachmentReader == null) return;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { now };
            var todo = new Queue<string>(new[] { now });
            while (todo.Count > 0 && seen.Count < 500)
                foreach (var (saved, at) in AttachmentReader(todo.Dequeue()))
                {
                    if (at == null) { job.Notes.Add($"{file}: không tìm thấy file đi kèm {saved}"); continue; }
                    if (!seen.Add(at)) continue;
                    if (EndsWith(at, ".dwg")) todo.Enqueue(at);
                    string dir = b == null ? null : Path.GetFullPath(b.Dir) + Path.DirectorySeparatorChar;
                    string rel = dir != null && at.StartsWith(dir, StringComparison.OrdinalIgnoreCase) ? at.Substring(dir.Length) : InProject(set, at) is string v ? Path.Combine("DWG", v) : null;
                    string known = null;
                    if (rel != null) a.Hashes.TryGetValue(rel.Replace('\\', '/'), out known);
                    // ngoài dự án: trong hồ sơ nằm cạnh bản vẽ, chỉ còn nhận ra theo tên
                    else known = a.Hashes.Where(x => x.Key.EndsWith("/" + Path.GetFileName(at), StringComparison.OrdinalIgnoreCase)).Select(x => x.Value).FirstOrDefault();
                    if (known == null) job.Bases.Add($"{file}: gắn thêm {Path.GetFileName(at)}, lúc trình chưa có");
                    else if (Hash(at) != known) job.Bases.Add($"{file}: {Path.GetFileName(at)} đã đổi từ lúc trình");
                }
        }

        private Dictionary<string, object> DiffResult(DiffJob job, Pack a, Pack b, List<(string number, string name, string rev, string file, string copy)> old, ShopProject data, bool some)
        {
            string other = b == null ? "bản vẽ bây giờ" : "hồ sơ " + b.Name;
            var t = new TableData { Kind = "submit_diff", Title = $"SO HỒ SƠ {a.Name} VỚI {other.ToUpper(System.Globalization.CultureInfo.GetCultureInfo("vi-VN"))}", Headers = new List<string> { "STT", "Số bản vẽ", "Thay đổi", "Handle" } };
            var rows = new List<object>(); var same = new List<object>(); var unlogged = new List<object>(); var unknown = new List<object>();
            int total = 0;
            foreach (var s in old)
            {
                if (s.copy.Length == 0 || job.Unread.Contains(s.file)) { unknown.Add(s.number); continue; }
                if (!job.Sheets.TryGetValue(s.number, out var d)) { same.Add(s.number); continue; }
                total += d.Items.Count;
                foreach (var i in d.Items) t.Rows.Add(new List<object> { (double)(t.Rows.Count + 1), s.number, i.Say(), i.Shape.Handle });
                var model = d.Items.Where(i => i.Shape.Layout == null).SelectMany(i => new[] { i.Old, i.New }).Where(x => x?.Min != null && x.Max != null).Select(x => new[] { x.Min[0], x.Min[1], x.Max[0], x.Max[1] }).Take(2000);
                rows.Add(new Dictionary<string, object>
                {
                    ["number"] = s.number, ["name"] = s.name, ["added"] = d.Items.Count(i => i.Kind == "added"), ["changed"] = d.Items.Count(i => i.Kind == "changed"), ["removed"] = d.Items.Count(i => i.Kind == "removed"),
                    // chữ đổi nói được nhiều nhất nên đứng trước
                    ["changes"] = d.Items.OrderBy(i => i.Kind == "changed" && i.Old.Text != i.New.Text ? 0 : i.Shape.Type == "TEXT" || i.Shape.Type == "DIM" ? 1 : 2).Take(MaxChangesPerSheet).Select(i => (object)(i.Say() + " [" + i.Shape.Handle + "]")).ToList(),
                    ["regions"] = ShopDiff.Regions(model, d.Near).Take(12).Select(r => (object)r.Select(v => (object)Math.Round(v, 1)).ToList()).ToList(),
                });
                var cur = b == null ? data.Sheets.FirstOrDefault(x => !x.Planned && SheetNumbering.Key(x.Number) == SheetNumbering.Key(s.number)) : null;
                if (cur != null && Rev(cur).Equals(s.rev, StringComparison.OrdinalIgnoreCase)) unlogged.Add(s.number);
            }
            TableReady?.Invoke(t);
            var r2 = new Dictionary<string, object>
            {
                ["state"] = "done", ["from"] = a.Name, ["with"] = b?.Name ?? "now", ["changed_sheets"] = rows.Take(80).ToList(), ["unchanged"] = same,
                ["next"] = "Report sheet by sheet what changed, in the user's words. Never call a sheet in not_compared unchanged. Colour, linetype, lineweight and table cells are not compared: say so once. export_excel writes the full list.",
                ["data_notice"] = DataNotice, ["summary"] = $"{rows.Count} tờ đổi, {same.Count} tờ giữ nguyên" + (unknown.Count > 0 ? $", {unknown.Count} tờ chưa so được" : ""),
            };
            void L(string k, IEnumerable<object> v) { var l = v.Distinct().ToList(); if (l.Count > 0) r2[k] = l.Take(60).ToList(); }
            L("not_compared", unknown); L("not_compared_why", job.NotCompared); L("changed_without_revision", unlogged); L("bases_changed", job.Bases); L("notes", job.Notes);
            if (!some)
            {
                var was = new HashSet<string>(a.Sheets.Select(s => SheetNumbering.Key(s.number)), StringComparer.OrdinalIgnoreCase);
                var cur = b != null ? b.Sheets.Select(s => s.number).ToList() : data.Ordered().Where(s => !s.Planned).Select(s => s.Number).ToList();
                var has = new HashSet<string>(cur.Select(SheetNumbering.Key), StringComparer.OrdinalIgnoreCase);
                L("only_in_second", cur.Where(n => n.Length > 0 && !was.Contains(SheetNumbering.Key(n))));
                L("only_in_first", a.Sheets.Where(s => !has.Contains(SheetNumbering.Key(s.number))).Select(s => s.number));
            }
            Logger.Info($"folder_submit compare: {rows.Count} tờ, {total} chỗ");
            return r2;
        }
    }
}
