using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    // Hồ sơ của một lần trình (docs/ke-hoach-ve-shop.md): in PDF mới, chép bản vẽ kèm nền, lập danh mục và phiếu trình vào một thư mục, ghi sổ trình duyệt.
    // Gom ở thư mục tạm, đủ hết mới đổi thành tên thật: không bao giờ có hồ sơ thiếu mà trông như đủ.
    public sealed partial class FolderTools
    {
        public const string SubmitFolder = "Trình duyệt", ManifestName = "ho-so.json";
        private const string TempPrefix = "~dang-gom-";

        /// <summary>File đi kèm một bản vẽ (nền, ảnh, PDF đặt dưới): (đường dẫn ghi trong bản vẽ, đường dẫn thật; null = không tìm thấy).</summary>
        public Func<string, List<(string saved, string full)>> AttachmentReader { get; set; }
        /// <summary>Bản vẽ đang mở có phần chưa lưu không.</summary>
        public Func<string, bool> Unsaved { get; set; }

        private sealed class SubmitCopy { public string From, To; public long Length, Ticks; }

        private sealed class SubmitJob
        {
            public string Date, To, Text, Style, Temp;
            public bool Shown, Merge;
            public List<ShopSheet> Sheets;
            public List<string> Pdfs = new List<string>(), Notes = new List<string>(), Outside = new List<string>();
            public List<SubmitCopy> Copies = new List<SubmitCopy>();
            public int Next;
            public List<object> Files = new List<object>();
            /// <summary>File bản vẽ → bản sao trong hồ sơ (để sau này so lại).</summary>
            public Dictionary<string, string> Where = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        private SubmitJob _submit;

        /// <summary>Phần plugin ghi vào thẻ hỏi: sẽ gom gì, ở đâu. Chỉ kế hoạch đã hiện ở đây mới chạy được.</summary>
        public string ShowSubmitPlan()
        {
            var j = _submit;
            if (j == null) return "\n(Chưa có kế hoạch gom hồ sơ nào.)";
            j.Shown = true;
            string List(IEnumerable<string> all, int max) { var l = all.ToList(); return string.Join("\n", l.Take(max).Select(x => "• " + x)) + (l.Count > max ? $"\n… và {l.Count - max} nữa" : ""); }
            return $"\n\nHồ sơ trình ngày {j.Date}" + (j.To.Length > 0 ? ", gửi " + j.To : "") + $": {j.Sheets.Count} tờ, {j.Copies.Count} file chép kèm. Ghi vào sổ trình duyệt khi gom xong.\n" + List(j.Sheets.Select(s => $"{s.Number} {s.Name}"), 40)
                + (j.Outside.Count > 0 ? $"\n\n{j.Outside.Count} file nằm ngoài thư mục dự án cũng được chép vào hồ sơ:\n" + List(j.Outside, 20) : "")
                + (j.Notes.Count > 0 ? $"\n\n{j.Notes.Count} chỗ cần biết:\n" + List(j.Notes, 20) : "");
        }

        private Dictionary<string, object> SubmitSet(FolderSet set, Params p, IReadOnlyList<string> scope)
        {
            var store = NeedShop();
            if (store.Folder == null) throw ToolException.Invalid("Dự án chưa có thư mục để đặt hồ sơ.");
            string root = Path.Combine(store.Folder, SubmitFolder);
            switch (p.Str("action", "plan"))
            {
                case "plan": return PlanSubmit(set, store, p, scope);
                case "run": return RunSubmit(set, store, root, scope);
                case "list": return ListSubmits(root);
                case "compare": return CompareSubmits(set, store, root, p, scope);
                default: throw ToolException.Invalid("folder_submit: action phải là plan, run, list hoặc compare.");
            }
        }

        private Dictionary<string, object> PlanSubmit(FolderSet set, ShopStore store, Params p, IReadOnlyList<string> scope)
        {
            DropSubmit();
            var data = store.Load();
            var picked = p.Has("sheets") ? Pick(data, p.Strings("sheets", 1)) : data.Ordered().Where(s => !s.Planned).ToList();
            if (picked.Count == 0) throw ToolException.Invalid("folder_submit: danh sách không có tờ nào đã vẽ. Gọi folder_sheets scan trước.");
            var bad = picked.Where(s => s.Planned).Select(s => s.Number + ": chưa vẽ").Concat(picked.Where(s => !s.Planned && s.Number.Trim().Length == 0).Select(s => $"{s.File} · {s.Layout}: chưa có số tờ")).ToList();
            var j = new SubmitJob { Date = ShopRecords.Day(p.Str("date")), To = p.Str("to", "").Trim(), Text = p.Str("text", "").Trim(), Style = p.Str("plot_style", null), Merge = p.Bool("merge", false), Sheets = picked };
            var reminders = BeforePrint(set, data, picked.Where(s => !s.Planned).ToList(), scope, out int left);
            if (left > 0) return new Dictionary<string, object> { ["state"] = "more", ["next"] = $"{left} files still to check. Call folder_submit plan again with the same arguments.", ["summary"] = $"đang kiểm trước khi gom, còn {left} file" };
            j.Notes.AddRange(reminders);

            // bản vẽ và mọi file nó cần để mở ra đủ hình
            var dest = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);   // nguồn → chỗ trong hồ sơ
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Add(string full, string where, bool outside)
            {
                if (dest.ContainsKey(full)) return;
                string to = where;
                for (int i = 2; !taken.Add(to); i++) to = Path.Combine(Path.GetDirectoryName(where) ?? "", Path.GetFileNameWithoutExtension(where) + $" ({i})" + Path.GetExtension(where));
                if (to != where) j.Notes.Add($"{Path.GetFileName(where)}: có hai file khác nhau cùng tên, bản sau để tên {Path.GetFileName(to)} nên bản vẽ trong hồ sơ có thể không tự nạp được");
                dest[full] = to;
                var i2 = new FileInfo(full);
                j.Copies.Add(new SubmitCopy { From = full, To = to, Length = i2.Length, Ticks = i2.LastWriteTimeUtc.Ticks });
                if (outside) j.Outside.Add(full);
            }
            foreach (var g in picked.Where(s => !s.Planned).GroupBy(s => s.File, StringComparer.OrdinalIgnoreCase))
            {
                string full;
                try { full = CheckCad(set, g.Key, scope); }
                catch (Exception ex) when (ex is FolderException || ex is ToolException) { bad.Add(g.Key + ": " + ErrorText.Reason(ex)); continue; }
                if (Unsaved?.Invoke(full) == true) { bad.Add(g.Key + ": còn phần chưa lưu, bản PDF và bản DWG trong hồ sơ sẽ khác nhau. Nhờ người dùng lưu trước"); continue; }
                if (!p.Bool("dwg", true)) continue;
                Add(full, Path.Combine("DWG", InProject(set, full) ?? Path.GetFileName(full)), false);
                j.Where[g.Key] = dest[full].Replace('\\', '/');
                var todo = new Queue<string>(new[] { full });
                while (todo.Count > 0 && dest.Count < 2000)
                {
                    string host = todo.Dequeue();
                    List<(string saved, string full)> parts;
                    try { parts = AttachmentReader?.Invoke(host) ?? new List<(string, string)>(); }
                    catch (Exception ex) when (!(ex is OutOfMemoryException)) { j.Notes.Add($"{Path.GetFileName(host)}: không đọc được danh sách file đi kèm ({ErrorText.Reason(ex)}), hồ sơ có thể thiếu nền"); continue; }
                    foreach (var (saved, at) in parts)
                    {
                        if (at == null) { j.Notes.Add($"{Path.GetFileName(host)}: không tìm thấy file đi kèm {saved}, hồ sơ sẽ thiếu file này"); continue; }
                        if (dest.ContainsKey(at)) continue;
                        string inside = InProject(set, at);
                        // ngoài dự án: đặt cạnh bản vẽ gọi nó, AutoCAD tìm ở đó khi không thấy đường dẫn cũ
                        Add(at, inside != null ? Path.Combine("DWG", inside) : Path.Combine(Path.GetDirectoryName(dest[host]) ?? "DWG", Path.GetFileName(at)), inside == null);
                        if (EndsWith(at, ".dwg")) todo.Enqueue(at);
                    }
                }
            }
            if (bad.Count > 0) throw ToolException.Invalid("folder_submit: chưa gom được: " + string.Join("; ", bad.Take(20)) + ".");
            foreach (var s in picked)
            {
                var last = ShopRecords.Submittals(s).LastOrDefault();
                if (last != null && ShopRecords.S(last, "status") == "pending") j.Notes.Add($"Tờ {s.Number}: lần trình {ShopRecords.S(last, "sent")} chưa có kết quả");
            }
            _submit = j;
            return new Dictionary<string, object>
            {
                ["sheets"] = picked.Take(300).Select(s => (object)$"{s.Number} · {s.Name}").ToList(), ["count"] = picked.Count, ["files_copied"] = j.Copies.Count, ["megabytes"] = Math.Round(j.Copies.Sum(c => c.Length) / 1048576.0, 1),
                ["notes"] = j.Notes.Take(60).Cast<object>().ToList(), ["outside_project"] = j.Outside.Take(60).Cast<object>().ToList(), ["folder"] = Path.Combine(store.Folder, SubmitFolder),
                ["next"] = "Nothing is written yet. Report the notes, then request_confirmation with tool = \"folder_submit\" (the card lists everything by itself) and end your turn; after the yes call folder_submit action run.",
                ["summary"] = $"{picked.Count} tờ sẽ gom",
            };
        }

        private static string InProject(FolderSet set, string full)
        {
            foreach (var r in set.Roots)
            {
                string root = r.Full.TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
                if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return set.Join(r, full.Substring(root.Length)).Replace('/', Path.DirectorySeparatorChar);
            }
            return null;
        }

        /// <summary>Bỏ kế hoạch đang có, kèm thư mục tạm do chính lần gom đó tạo.</summary>
        private void DropSubmit()
        {
            string t = _submit?.Temp;
            _submit = null;
            try { if (t != null && Directory.Exists(t)) Directory.Delete(t, true); } catch (Exception ex) { Logger.Warn("folder_submit: temp " + ex.Message); }
        }

        private Dictionary<string, object> RunSubmit(FolderSet set, ShopStore store, string root, IReadOnlyList<string> scope)
        {
            var j = _submit;
            if (j == null || !j.Shown) throw ToolException.Invalid("folder_submit: chưa có kế hoạch được duyệt. Gọi action plan, rồi request_confirmation với tool = \"folder_submit\".");
            if (SheetPlotter == null) throw ToolException.Invalid("Máy này chưa in được cả bộ.");
            try
            {
                if (j.Temp == null)
                {
                    Directory.CreateDirectory(root);
                    j.Temp = Path.Combine(root, TempPrefix + Guid.NewGuid().ToString("N").Substring(0, 8));
                    Directory.CreateDirectory(Path.Combine(j.Temp, "PDF"));
                    var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var s in j.Sheets)
                    {
                        string stem = SafeName(s.Number), n = stem;
                        for (int i = 2; !used.Add(n); i++) n = stem + " (" + i + ")";
                        j.Pdfs.Add(Path.Combine("PDF", n + ".pdf"));
                    }
                }
                var sw = Stopwatch.StartNew();
                int total = j.Sheets.Count + j.Copies.Count;
                while (j.Next < total && sw.Elapsed.TotalSeconds < ScanSeconds)
                {
                    if (j.Next < j.Sheets.Count)
                    {
                        var s = j.Sheets[j.Next];
                        string label = $"{s.Number} ({s.File} · {s.Layout})", pdf = Path.Combine(j.Temp, j.Pdfs[j.Next]), full = CheckCad(set, s.File, scope);
                        if (Unsaved?.Invoke(full) == true) throw new IOException($"{s.File} vừa được sửa, chưa lưu");
                        try
                        {
                            SheetPlotter(s, full, pdf, j.Style);
                            if (!File.Exists(pdf)) throw new IOException("AutoCAD không tạo ra file PDF");
                            CheckPdf(pdf, s, label, j.Notes);
                        }
                        catch (Exception ex) when (!(ex is OutOfMemoryException)) { throw new IOException("không in được tờ " + label + ": " + ErrorText.Reason(ex)); }
                    }
                    else Copy(j.Copies[j.Next - j.Sheets.Count], j);
                    j.Next++;
                }
                if (j.Next < total) return new Dictionary<string, object> { ["state"] = "more", ["left"] = total - j.Next, ["next"] = "Call folder_submit run again.", ["summary"] = $"đang gom {j.Next}/{total}" };

                // in xong mới chép: bản vẽ đổi giữa chừng thì PDF và DWG không còn khớp
                foreach (var c in j.Copies) if (Changed(c)) throw new IOException($"{Path.GetFileName(c.From)} bị sửa trong lúc gom");
                if (j.Merge) Merge(j.Pdfs.Select(f => Path.Combine(j.Temp, f)).ToList(), Path.Combine(j.Temp, "PDF", "Ca bo.pdf"));
                return Close(store, root, j);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is FolderException || ex is ToolException)
            {
                DropSubmit();
                throw ToolException.Invalid("folder_submit: chưa có hồ sơ nào được tạo, sổ trình duyệt chưa đổi: " + ErrorText.Reason(ex) + ". Báo người dùng, sửa xong thì gọi lại plan.");
            }
        }

        private static bool Changed(SubmitCopy c) { var i = new FileInfo(c.From); return !i.Exists || i.Length != c.Length || i.LastWriteTimeUtc.Ticks != c.Ticks; }

        private static void Copy(SubmitCopy c, SubmitJob j)
        {
            if (Changed(c)) throw new IOException($"{Path.GetFileName(c.From)} đã đổi từ lúc người dùng duyệt");
            string to = Path.Combine(j.Temp, c.To);
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            using (var a = new FileStream(c.From, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))   // đang mở trong AutoCAD vẫn chép được
            using (var b = new FileStream(to, FileMode.CreateNew, FileAccess.Write)) a.CopyTo(b);
            if (new FileInfo(to).Length != c.Length) throw new IOException($"chép {Path.GetFileName(c.From)} không đủ");
        }

        private static string Hash(string file)
        {
            using (var sha = SHA256.Create())
            using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) return BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "");
        }

        private Dictionary<string, object> Close(ShopStore store, string root, SubmitJob j)
        {
            var day = DateTime.ParseExact(j.Date, "dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
            var data = store.Load();
            // tên theo ngày trình, cùng ngày thì thêm số thứ tự
            string name = day.ToString("yyyy-MM-dd"), final = Path.Combine(root, name);
            for (int i = 2; Directory.Exists(final); i++) { name = day.ToString("yyyy-MM-dd") + " (" + i + ")"; final = Path.Combine(root, name); }

            var now = j.Sheets.Select(s => data.Sheets.FirstOrDefault(x => !x.Planned && x.Place == s.Place) ?? throw new IOException($"tờ {s.Number} không còn trong danh sách")).ToList();
            var slip = new TableData { Kind = "submit", Title = "PHIẾU TRÌNH BẢN VẼ", Headers = new List<string> { "Mục", "Nội dung" } };
            void Line(string k, object v) => slip.Rows.Add(new List<object> { k, v });
            Line("Ngày trình", j.Date); Line("Nơi nhận", j.To); Line("Nội dung", j.Text); Line("Số tờ", (double)now.Count); Line("Hồ sơ", name); Line("Người trình", ""); Line("Người nhận", "");
            var index = new TableData { Kind = "submit_sheets", Title = "DANH MỤC BẢN VẼ TRÌNH", Headers = new List<string> { "STT", "Số bản vẽ", "Tên bản vẽ", "Lần sửa", "Lần trình", "Khổ giấy", "File PDF" } };
            for (int i = 0; i < now.Count; i++) index.Rows.Add(new List<object> { (double)(i + 1), now[i].Number, now[i].Name, Rev(now[i]), (double)(ShopRecords.Submittals(now[i]).Count + 1), now[i].Paper, Path.GetFileName(j.Pdfs[i]) });
            SafeFile.WriteAllBytes(Path.Combine(j.Temp, "Phieu trinh.xlsx"), XlsxWriter.Write(new List<TableData> { slip, index }));

            foreach (var f in Directory.GetFiles(j.Temp, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                j.Files.Add(new Dictionary<string, object> { ["path"] = f.Substring(j.Temp.Length + 1).Replace('\\', '/'), ["sha256"] = Hash(f) });
            var manifest = new Dictionary<string, object> { ["version"] = 1.0, ["date"] = j.Date, ["to"] = j.To, ["text"] = j.Text, ["sheets"] = now.Select(s => (object)new Dictionary<string, object> { ["number"] = s.Number, ["name"] = s.Name, ["rev"] = Rev(s), ["file"] = s.File, ["copy"] = j.Where.TryGetValue(s.File, out var c) ? c : "" }).ToList(), ["files"] = j.Files };
            SafeFile.WriteAllText(Path.Combine(j.Temp, ManifestName), JsonCodec.Serialize(manifest));
            Directory.Move(j.Temp, final);
            j.Temp = null;   // từ đây là hồ sơ thật, không dọn nữa
            _submit = null;
            foreach (var f in Directory.GetFiles(final, "*", SearchOption.AllDirectories)) try { File.SetAttributes(f, File.GetAttributes(f) | FileAttributes.ReadOnly); } catch (Exception) { }

            string warn;
            try
            {
                warn = store.Update(d =>
                {
                    foreach (var s in now)
                    {
                        var x = d.Sheets.FirstOrDefault(y => !y.Planned && y.Place == s.Place) ?? throw ToolException.Invalid($"tờ {s.Number} không còn trong danh sách");
                        ShopRecords.Submit(x, j.Date, j.To, j.Text);
                        ShopRecords.Submittals(x).Last()["package"] = name;
                    }
                });
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException)) { warn = "Hồ sơ đã gom xong nhưng CHƯA ghi được vào sổ trình duyệt (" + ErrorText.Reason(ex) + "): ghi lại bằng folder_sheets action submit"; }
            TableReady?.Invoke(ShopRecords.SubmittalTable(store.Load().Ordered(), null));
            Logger.Info($"folder_submit: {now.Count} tờ, {j.Files.Count} file");
            var r = new Dictionary<string, object> { ["state"] = "done", ["output"] = final, ["package"] = name, ["sheets"] = now.Count, ["files"] = j.Files.Count, ["notes"] = j.Notes.Take(60).Cast<object>().ToList(), ["summary"] = $"hồ sơ {name}: {now.Count} tờ" };
            if (warn != null) r["warning"] = warn;
            return r;
        }

        private static string Rev(ShopSheet s) => ShopRecords.LastRevision(s).Length > 0 ? ShopRecords.LastRevision(s) : s.Revision;

        /// <summary>Các hồ sơ đã gom, kèm file nào bị đổi hoặc mất từ lúc gom.</summary>
        private static Dictionary<string, object> ListSubmits(string root)
        {
            var rows = new List<object>();
            var sw = Stopwatch.StartNew();
            foreach (var dir in PackageDirs(root))
            {
                var o = new Dictionary<string, object> { ["package"] = Path.GetFileName(dir) };
                rows.Add(o);
                try
                {
                    var m = JsonCodec.ParseObject(File.ReadAllText(Path.Combine(dir, ManifestName), Encoding.UTF8));
                    o["date"] = ShopRecords.S(m, "date"); o["to"] = ShopRecords.S(m, "to"); o["text"] = ShopRecords.S(m, "text");
                    o["sheets"] = ((List<object>)m["sheets"]).OfType<Dictionary<string, object>>().Take(100).Select(s => (object)(ShopRecords.S(s, "number") + (ShopRecords.S(s, "rev").Length > 0 ? " lần sửa " + ShopRecords.S(s, "rev") : ""))).ToList();
                    if (sw.Elapsed.TotalSeconds > ScanSeconds) { o["check"] = "chưa kiểm file có bị đổi không (hết giờ)"; continue; }
                    var off = new List<object>();
                    foreach (var f in ((List<object>)m["files"]).OfType<Dictionary<string, object>>())
                    {
                        string path = Path.Combine(dir, ShopRecords.S(f, "path").Replace('/', Path.DirectorySeparatorChar));
                        if (!File.Exists(path)) off.Add(ShopRecords.S(f, "path") + ": không còn"); else if (Hash(path) != ShopRecords.S(f, "sha256")) off.Add(ShopRecords.S(f, "path") + ": đã bị sửa");
                    }
                    if (off.Count > 0) o["changed"] = off; else o["check"] = "còn nguyên như lúc gom";
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException)) { o["check"] = "không đọc được " + ManifestName + " (" + ErrorText.Reason(ex) + ")"; }
            }
            return new Dictionary<string, object> { ["packages"] = rows, ["folder"] = root, ["data_notice"] = DataNotice, ["summary"] = rows.Count + " hồ sơ" };
        }
    }
}
