using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    // Danh sách tờ của một bộ bản vẽ shop (docs/ke-hoach-ve-shop.md, việc 4a; việc 8 và 10 ghi thêm lần sửa, lần trình vào đây).

    /// <summary>Một tờ: nằm ở file nào, trang in nào, khung tên nào.</summary>
    public sealed class ShopSheet
    {
        public string Number = "", Name = "";
        /// <summary>Đường dẫn ảo trong dự án; "" = tờ mới dự kiến, chưa vẽ.</summary>
        public string File = "";
        public string Layout = "", Block = "", Handle = "", ScaleText = "", Paper = "", Revision = "", Date = "";
        /// <summary>Mẫu số tỷ lệ của các khung nhìn, lớn trước.</summary>
        public List<double> Scales = new List<double>();
        public bool Planned => File.Length == 0;
        /// <summary>Phần plugin bản khác ghi thêm (lần sửa, lần trình…): giữ nguyên khi đọc rồi ghi lại.</summary>
        public Dictionary<string, object> Extra = new Dictionary<string, object>();

        /// <summary>Chỗ của tờ (không đổi khi đổi số tờ).</summary>
        public string Place => Planned ? "" : (File + "|" + (Handle.Length > 0 ? Handle : Layout)).ToLowerInvariant();   // đổi tên tab không làm mất tờ

        private static readonly HashSet<string> Known = new HashSet<string> { "number", "name", "file", "layout", "block", "handle", "scale_text", "paper", "scales", "revision", "date" };

        public Dictionary<string, object> ToJson()
        {
            var d = new Dictionary<string, object>(Extra) { ["number"] = Number, ["name"] = Name };
            void S(string k, string v) { if (!string.IsNullOrEmpty(v)) d[k] = v; }
            S("file", File); S("layout", Layout); S("block", Block); S("handle", Handle); S("scale_text", ScaleText); S("paper", Paper); S("revision", Revision); S("date", Date);
            if (Scales.Count > 0) d["scales"] = Scales.Cast<object>().ToList();
            return d;
        }

        public static ShopSheet FromJson(Dictionary<string, object> d)
        {
            string S(string k) => d.TryGetValue(k, out var v) && v is string s ? s : "";
            var r = new ShopSheet { Number = S("number"), Name = S("name"), File = S("file"), Layout = S("layout"), Block = S("block"), Handle = S("handle"), ScaleText = S("scale_text"), Paper = S("paper"), Revision = S("revision"), Date = S("date") };
            if (d.TryGetValue("scales", out var v2) && v2 is List<object> l) r.Scales = l.OfType<double>().ToList();
            foreach (var kv in d) if (!Known.Contains(kv.Key)) r.Extra[kv.Key] = kv.Value;
            return r;
        }
    }

    /// <summary>Một ký hiệu cắt / chi tiết trong bản vẽ đang trỏ tới một tờ.</summary>
    public sealed class SheetPointer
    {
        /// <summary>Ký hiệu nằm ở đâu, ô nào ghi số tờ, đang ghi gì.</summary>
        public string File = "", Handle = "", Tag = "", Value = "";
        /// <summary>Tờ đích: file ("" = cùng file với ký hiệu) + handle khung tên; tờ chưa vẽ thì chỉ có số.</summary>
        public string TargetFile = "", TargetHandle = "", Number = "";

        public Dictionary<string, object> ToJson() => new Dictionary<string, object> { ["file"] = File, ["handle"] = Handle, ["tag"] = Tag, ["value"] = Value, ["target_file"] = TargetFile, ["target_handle"] = TargetHandle, ["number"] = Number };

        public static SheetPointer FromJson(Dictionary<string, object> d)
        {
            string S(string k) => d.TryGetValue(k, out var v) && v is string s ? s : "";
            return new SheetPointer { File = S("file"), Handle = S("handle"), Tag = S("tag"), Value = S("value"), TargetFile = S("target_file"), TargetHandle = S("target_handle"), Number = S("number") };
        }

        /// <summary>Tờ đích trong danh sách; null = không còn / chưa vẽ.</summary>
        public ShopSheet Find(IList<ShopSheet> sheets)
        {
            string f = TargetFile.Length > 0 ? TargetFile : File;
            if (TargetHandle.Length > 0)
            {
                var at = sheets.FirstOrDefault(s => !s.Planned && s.Handle.Equals(TargetHandle, StringComparison.OrdinalIgnoreCase) && s.File.Equals(f, StringComparison.OrdinalIgnoreCase));
                // cả file đích không còn (đổi tên, dời chỗ): tìm theo số tờ; file còn mà mất khung tên thì là mất tờ đích, không đoán
                if (at != null || sheets.Any(s => s.File.Equals(f, StringComparison.OrdinalIgnoreCase))) return at;
            }
            var same = sheets.Where(s => SheetNumbering.Key(s.Number) == SheetNumbering.Key(Number)).ToList();
            return same.Count == 1 ? same[0] : null;
        }
    }

    /// <summary>Dữ liệu shop của một dự án.</summary>
    public sealed class ShopProject
    {
        /// <summary>one_file | many_files | "" (chưa chọn).</summary>
        public string Mode = "";
        public List<ShopSheet> Sheets = new List<ShopSheet>();
        /// <summary>Ký hiệu trỏ tờ của các file đã quét.</summary>
        public List<SheetPointer> Pointers = new List<SheetPointer>();
        public DateTime Updated;
        public Dictionary<string, object> Extra = new Dictionary<string, object>();

        public Dictionary<string, object> ToJson()
        {
            var d = new Dictionary<string, object>(Extra) { ["version"] = 1.0, ["mode"] = Mode, ["updated"] = Updated.ToString("o"), ["sheets"] = Sheets.Select(s => (object)s.ToJson()).ToList(), ["pointers"] = Pointers.Select(s => (object)s.ToJson()).ToList() };
            return d;
        }

        public static ShopProject FromJson(Dictionary<string, object> d)
        {
            var r = new ShopProject { Mode = d.TryGetValue("mode", out var m) && m is string ms ? ms : "" };
            if (d.TryGetValue("updated", out var u) && u is string us && DateTime.TryParse(us, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t)) r.Updated = t.ToUniversalTime();
            if (d.TryGetValue("sheets", out var v) && v is List<object> l) r.Sheets = l.OfType<Dictionary<string, object>>().Select(ShopSheet.FromJson).ToList();
            if (d.TryGetValue("pointers", out var pv) && pv is List<object> pl) r.Pointers = pl.OfType<Dictionary<string, object>>().Select(SheetPointer.FromJson).ToList();
            foreach (var kv in d) if (kv.Key != "pointers" && kv.Key != "version" && kv.Key != "mode" && kv.Key != "updated" && kv.Key != "sheets") r.Extra[kv.Key] = kv.Value;
            return r;
        }

        /// <summary>
        /// Thay các tờ của một file bằng kết quả đọc mới. Phần ghi thêm (lần sửa, lần trình) đi theo tờ: cùng chỗ (file, trang, khung tên), không có thì
        /// cùng số tờ. Tờ dự kiến đã vẽ rồi thì bỏ dòng dự kiến.
        /// </summary>
        public void ReplaceFile(string file, IEnumerable<ShopSheet> rows)
        {
            bool Same(string a) => a.Equals(file, StringComparison.OrdinalIgnoreCase);
            var old = Sheets.Where(s => Same(s.File)).ToList();
            int at = Sheets.FindIndex(s => Same(s.File));
            Sheets.RemoveAll(s => Same(s.File));
            var add = new List<ShopSheet>();
            foreach (var r in rows)
            {
                var before = old.FirstOrDefault(o => o.Place == r.Place) ?? old.FirstOrDefault(o => r.Number.Length > 0 && SheetNumbering.Key(o.Number) == SheetNumbering.Key(r.Number));
                var plan = r.Number.Length == 0 ? null : Sheets.FirstOrDefault(s => s.Planned && SheetNumbering.Key(s.Number) == SheetNumbering.Key(r.Number));
                if (before != null) old.Remove(before);
                if (plan != null) Sheets.Remove(plan);
                foreach (var kv in (before ?? plan)?.Extra ?? new Dictionary<string, object>()) r.Extra[kv.Key] = kv.Value;
                if (plan != null) ShopRecords.KeepPlannedName(r, plan.Name);
                add.Add(r);
            }
            Sheets.InsertRange(at < 0 || at > Sheets.Count ? Sheets.Count : at, add);
            foreach (var o in old) Archive(o);
        }

        private const string ArchiveKey = "removed_sheets";
        /// <summary>Tờ không còn thấy trong bản vẽ nhưng đã có lần sửa / lần trình: giữ lại, tờ hiện ra ở file khác hay tên khác thì trả về.</summary>
        public List<ShopSheet> Removed => Extra.TryGetValue(ArchiveKey, out var v) && v is List<object> l ? l.OfType<Dictionary<string, object>>().Select(ShopSheet.FromJson).ToList() : new List<ShopSheet>();

        private static bool HasHistory(ShopSheet s) => ShopRecords.Revisions(s).Count + ShopRecords.Submittals(s).Count > 0;

        private void Archive(ShopSheet s)
        {
            if (!HasHistory(s)) return;
            var l = Removed;
            l.RemoveAll(x => x.Place == s.Place);
            l.Add(s);
            Extra[ArchiveKey] = l.Select(x => (object)x.ToJson()).ToList();
        }

        /// <summary>Bỏ các tờ của file không còn trong thư mục; lịch sử được giữ.</summary>
        public void DropFiles(Func<string, bool> gone)
        {
            foreach (var s in Sheets.Where(s => !s.Planned && gone(s.File)).ToList()) { Sheets.Remove(s); Archive(s); }
            Pointers.RemoveAll(p => gone(p.File));
        }

        /// <summary>Trả lịch sử đã giữ cho tờ vừa hiện lại: đúng chỗ cũ, không thì đúng một tờ cùng số và chưa có lịch sử. Trả câu báo.</summary>
        public List<string> ReturnHistory()
        {
            var said = new List<string>();
            var keep = new List<ShopSheet>();
            foreach (var r in Removed)
            {
                var hits = Sheets.Where(s => !s.Planned && s.Place == r.Place).ToList();
                if (hits.Count == 0 && r.Number.Trim().Length > 0) hits = Sheets.Where(s => !s.Planned && SheetNumbering.Key(s.Number) == SheetNumbering.Key(r.Number)).ToList();
                if (hits.Count != 1 || HasHistory(hits[0])) { keep.Add(r); continue; }
                foreach (var kv in r.Extra) hits[0].Extra[kv.Key] = kv.Value;
                if (!hits[0].File.Equals(r.File, StringComparison.OrdinalIgnoreCase)) said.Add($"Tờ {r.Number} chuyển từ {r.File} sang {hits[0].File}: giữ nguyên lần sửa, lần trình");
            }
            if (keep.Count == 0) Extra.Remove(ArchiveKey); else Extra[ArchiveKey] = keep.Select(x => (object)x.ToJson()).ToList();
            return said;
        }

        public void ReplacePointers(string file, IEnumerable<SheetPointer> rows)
        {
            Pointers.RemoveAll(p => p.File.Equals(file, StringComparison.OrdinalIgnoreCase));
            Pointers.AddRange(rows);
        }

        /// <summary>Theo số tờ: KT-2 trước KT-10; tờ không số ở cuối.</summary>
        public List<ShopSheet> Ordered() => Sheets.OrderBy(s => s.Number.Trim().Length == 0 ? 1 : 0).ThenBy(s => NaturalKey(s.Number), StringComparer.Ordinal).ThenBy(s => s.File, StringComparer.OrdinalIgnoreCase).ToList();

        public static string NaturalKey(string s) => Regex.Replace(TextMatch.Fold(s ?? ""), @"\d+", m => m.Value.PadLeft(10, '0'));
    }

    /// <summary>
    /// Chỗ lưu: &lt;thư mục đầu của dự án&gt;\Shop ClaudeCAD\danh-sach-to.shop.json để người cùng làm thấy chung, kèm bản dự phòng trong %AppData%.
    /// Đọc bản sửa sau cùng. Không để trong danh sách dự án: bản plugin cũ sẽ làm mất.
    /// </summary>
    public sealed class ShopStore
    {
        public const string FolderName = "Shop ClaudeCAD";
        public const string FileName = "danh-sach-to.shop.json";
        private static readonly object Gate = new object();
        private readonly string _backup, _root;

        public ShopStore(string projectDir, IEnumerable<string> folders)
        {
            _backup = projectDir == null ? null : Path.Combine(projectDir, FileName);
            _root = folders?.FirstOrDefault(f => !string.IsNullOrWhiteSpace(f));
        }

        /// <summary>Thư mục đầu của dự án / thư mục dữ liệu của dự án trên máy này; null = chưa có.</summary>
        public string Root => _root;
        public string ProjectDir => _backup == null ? null : Path.GetDirectoryName(_backup);

        /// <summary>Thư mục Excel / PDF / danh sách tờ của dự án; null = dự án chưa có thư mục.</summary>
        public string Folder => _root == null ? null : Path.Combine(_root, FolderName);

        public string EnsureFolder()
        {
            if (Folder == null) return null;
            Directory.CreateDirectory(Folder);
            return Folder;
        }

        private static ShopProject Read(string file)
        {
            try { return file != null && File.Exists(file) ? ShopProject.FromJson(JsonCodec.ParseObject(File.ReadAllText(file, Encoding.UTF8))) : null; }
            catch (Exception ex) { Logger.Warn("shop data: " + ex.Message); return null; }
        }

        public ShopProject Load()
        {
            lock (Gate)
            {
                var a = Read(Folder == null ? null : Path.Combine(Folder, FileName));
                var b = Read(_backup);
                return a == null ? b ?? new ShopProject() : b == null || a.Updated >= b.Updated ? a : b;
            }
        }

        /// <summary>Đọc bản mới nhất, sửa, ghi lại. Trả câu cảnh báo khi không ghi được vào thư mục dự án (vẫn còn bản trên máy).</summary>
        public string Update(Action<ShopProject> change)
        {
            lock (Gate)
            {
                var d = Load();
                change(d);
                d.Updated = DateTime.UtcNow;
                string json = JsonCodec.Serialize(d.ToJson());
                if (_backup != null) { Directory.CreateDirectory(Path.GetDirectoryName(_backup)); SafeFile.WriteAllText(_backup, json); }
                if (Folder == null) return "Dự án chưa có thư mục: danh sách tờ chỉ lưu trên máy này.";
                try { EnsureFolder(); SafeFile.WriteAllText(Path.Combine(Folder, FileName), json); return null; }
                catch (Exception ex) { return "Không ghi được danh sách tờ vào thư mục dự án (" + ErrorText.Reason(ex) + "); đã lưu trên máy này."; }
            }
        }
    }

    /// <summary>Bản vẽ đã đọc → các tờ; soát trùng, thiếu, lệch.</summary>
    public static class SheetScan
    {
        /// <summary>Các tờ của một bản vẽ. notes: chỗ không chắc, để báo người dùng chứ không đoán.</summary>
        public static List<ShopSheet> Rows(CadDrawing d, string file, SheetStandard std, List<string> notes)
        {
            var res = new List<ShopSheet>();
            string block = std?.TitleBlock;
            var tags = std?.TitleTags;
            foreach (var s in d.Sheets.OrderBy(x => x.Order))
            {
                var scales = s.Viewports.Where(v => v.Scale > 0).OrderByDescending(v => v.Width * v.Height).Select(v => Math.Round(v.Scale, 2)).Distinct().ToList();
                string paper = s.PaperW > 0 && s.PaperH > 0 ? PaperName(s.PaperW, s.PaperH) : "";
                var titles = SheetInfo.TitleBlocks(s.Entities, block, tags);
                foreach (var t in titles) res.Add(Row(t, file, s.Name, paper, scales));
                if (titles.Count == 0 && s.Total > 0)
                {
                    res.Add(new ShopSheet { File = file, Layout = s.Name, Paper = paper, Scales = scales });
                    notes.Add($"{file} · trang \"{s.Name}\": không nhận ra khung tên (chữ rời, nằm trong bản vẽ nền, hoặc tên ô lạ)");
                }
            }
            // khung tên vẽ ngay trong mô hình: mỗi khung một tờ
            foreach (var t in SheetInfo.TitleBlocks(d.Entities, block, tags)) res.Add(Row(t, file, "Model", "", new List<double>()));
            if (d.Truncated != null) notes.Add($"{file}: chưa đọc hết ({d.Truncated}), có thể thiếu tờ");
            return res;
        }

        /// <summary>Ký hiệu trỏ tờ trong một bản vẽ.</summary>
        public static List<SheetPointer> Pointers(CadDrawing d, string file)
        {
            var res = new List<SheetPointer>();
            foreach (var e in d.Entities.Concat(d.Sheets.SelectMany(s => s.Entities)).Where(e => e.SheetRef != null))
            {
                string S(string k) => e.SheetRef.TryGetValue(k, out var v) && v is string s ? s : "";
                var a = e.Attributes?.Where(x => x.Key.Equals(S("tag"), StringComparison.OrdinalIgnoreCase)).Select(x => x.Value).FirstOrDefault();
                if (a == null) continue;
                res.Add(new SheetPointer { File = file, Handle = e.Handle, Tag = S("tag"), Value = a, TargetFile = S("file"), TargetHandle = S("handle"), Number = S("number") });
            }
            return res;
        }

        private static ShopSheet Row(TitleBlock t, string file, string layout, string paper, List<double> scales) => new ShopSheet
        {
            Number = t.Number, Name = Regex.Replace(t.Name, @"\s+", " "), File = file, Layout = layout, Block = t.Block, Handle = t.Handle,
            ScaleText = t.Value("scale"), Revision = t.Value("revision"), Date = t.Value("date"), Paper = paper, Scales = scales,
        };

        private static readonly (string name, double w, double h)[] Papers = { ("A0", 1189, 841), ("A1", 841, 594), ("A2", 594, 420), ("A3", 420, 297), ("A4", 297, 210) };

        public static string PaperName(double w, double h)
        {
            double a = Math.Max(w, h), b = Math.Min(w, h);
            foreach (var p in Papers) if (Math.Abs(p.w - a) < 6 && Math.Abs(p.h - b) < 6) return p.name;
            return ProjectStandard.Num(Math.Round(w)) + "x" + ProjectStandard.Num(Math.Round(h));
        }

        /// <summary>
        /// Khổ giấy (mm, đúng chiều) của tờ có khung tên nằm trong Model. Thử theo tỷ lệ chèn block, rồi tỷ lệ ghi trong khung tên; không ra khổ A nào thì
        /// A3 theo chiều của khung (in thu vừa khổ).
        /// </summary>
        public static (double w, double h) ModelPaper(double dx, double dy, double mm, double blockScale, double? textScale)
        {
            if (mm <= 0) mm = 1;
            foreach (double k in new[] { Math.Abs(blockScale) * mm, textScale ?? 0 })
            {
                if (k <= 0) continue;
                double w = dx * mm / k, h = dy * mm / k;
                foreach (var p in Papers)
                {
                    if (Math.Abs(p.w - Math.Max(w, h)) > p.w * 0.02 || Math.Abs(p.h - Math.Min(w, h)) > p.h * 0.02) continue;
                    return w >= h ? (p.w, p.h) : (p.h, p.w);
                }
            }
            return dx >= dy ? (420, 297) : (297, 420);
        }

        /// <summary>"1:100", "1/100", "TL 1:100" → 100; nhiều tỷ lệ hoặc không đọc được → null.</summary>
        public static double? ParseScale(string s)
        {
            var m = Regex.Matches(s ?? "", @"1\s*[:/]\s*(\d+(?:[.,]\d+)?)");
            return m.Count == 1 ? double.Parse(m[0].Groups[1].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture) : (double?)null;
        }

        /// <summary>Các chỗ sai của bộ tờ: loại, câu tiếng Việt, tờ liên quan.</summary>
        public static List<(string code, string message, ShopSheet sheet)> Check(ShopProject d)
        {
            var r = new List<(string, string, ShopSheet)>();
            string At(ShopSheet s) => s.Planned ? "tờ dự kiến" : s.File + " · " + s.Layout;
            foreach (var g in d.Sheets.Where(s => s.Number.Trim().Length > 0).GroupBy(s => SheetNumbering.Key(s.Number)).Where(g => g.Count() > 1))
                r.Add(("DUPLICATE_NUMBER", $"Số tờ {g.First().Number} trùng ở {g.Count()} chỗ: {string.Join("; ", g.Select(At))}", g.First()));
            foreach (var n in SheetNumbering.Missing(d.Sheets.Select(s => s.Number))) r.Add(("MISSING_NUMBER", $"Thiếu số tờ {n} trong dãy", null));
            foreach (var s in d.Sheets.Where(s => !s.Planned))
            {
                if (s.Block.Length == 0) r.Add(("NO_TITLE_BLOCK", $"{At(s)}: không nhận ra khung tên", s));
                else
                {
                    if (s.Number.Trim().Length == 0) r.Add(("NO_NUMBER", $"{At(s)}: ô số tờ để trống", s));
                    if (s.Name.Trim().Length == 0) r.Add(("NO_NAME", $"{At(s)}: ô tên tờ để trống", s));
                }
                var sc = ParseScale(s.ScaleText);
                if (sc.HasValue && s.Scales.Count > 0 && !s.Scales.Any(x => Math.Abs(x - sc.Value) <= sc.Value * 0.005))
                    r.Add(("SCALE_MISMATCH", $"Tờ {(s.Number.Length > 0 ? s.Number : At(s))}: khung tên ghi {s.ScaleText.Trim()}, khung nhìn là {string.Join(", ", s.Scales.Select(x => "1:" + ProjectStandard.Num(x)))}", s));
            }
            foreach (var s in d.Sheets.Where(s => !s.Planned))
            {
                string last = ShopRecords.LastRevision(s), plan = ShopRecords.PlannedName(s);
                if (last.Length > 0 && s.Block.Length > 0 && !last.Equals(s.Revision.Trim(), StringComparison.OrdinalIgnoreCase)) r.Add(("REVISION_MISMATCH", $"Tờ {s.Number}: danh sách ghi lần sửa {last}, khung tên ghi \"{s.Revision}\"", s));
                if (plan.Length > 0 && s.Name.Trim().Length > 0 && TextMatch.Fold(plan) != TextMatch.Fold(s.Name)) r.Add(("NAME_MISMATCH", $"Tờ {s.Number}: danh sách dự kiến tên \"{plan}\", khung tên ghi \"{s.Name}\"", s));
            }
            foreach (var p in d.Pointers)
            {
                var t = p.Find(d.Sheets);
                if (t == null) r.Add(("REF_LOST", $"{p.File} · ký hiệu {p.Handle} ghi tờ {p.Value}: không tìm thấy tờ đích", null));
                else if (SheetNumbering.Key(t.Number) != SheetNumbering.Key(p.Value)) r.Add(("REF_MISMATCH", $"{p.File} · ký hiệu {p.Handle} ghi tờ {p.Value}, tờ đích nay là {t.Number}", t));
            }
            foreach (var s in d.Sheets.Where(s => s.Planned)) r.Add(("PLANNED", $"Tờ {s.Number} {s.Name}: dự kiến, chưa vẽ", s));
            return r;
        }
    }
}
