using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    // Lần sửa (việc 8) và các lần trình duyệt (việc 10) của từng tờ. Nằm trong ShopSheet.Extra nên đi theo tờ khi quét lại.
    public static class ShopRecords
    {
        private const string RevKey = "revisions", SubKey = "submittals", PlanName = "planned_name";
        /// <summary>Kết quả tư vấn trả về.</summary>
        public static readonly Dictionary<string, string> Statuses = new Dictionary<string, string>
        {
            ["pending"] = "Chờ trả lời", ["approved"] = "Duyệt", ["approved_as_noted"] = "Duyệt kèm ghi chú", ["revise"] = "Sửa, trình lại", ["rejected"] = "Không duyệt", ["info"] = "Chỉ để biết",
        };

        private static List<Dictionary<string, object>> List(ShopSheet s, string key) => s.Extra.TryGetValue(key, out var v) && v is List<object> l ? l.OfType<Dictionary<string, object>>().ToList() : new List<Dictionary<string, object>>();
        private static void Put(ShopSheet s, string key, List<Dictionary<string, object>> rows) => s.Extra[key] = rows.Cast<object>().ToList();
        public static string S(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) && v is string x ? x : "";

        public static List<Dictionary<string, object>> Revisions(ShopSheet s) => List(s, RevKey);
        public static List<Dictionary<string, object>> Submittals(ShopSheet s) => List(s, SubKey);
        public static string LastRevision(ShopSheet s) => Revisions(s).Select(r => S(r, "no")).LastOrDefault() ?? "";
        /// <summary>Tên đã dự kiến trước khi vẽ (so với khung tên lúc kiểm cả bộ); "" = không có.</summary>
        public static string PlannedName(ShopSheet s) => S(s.Extra, PlanName);
        internal static void KeepPlannedName(ShopSheet s, string name) { if (!string.IsNullOrWhiteSpace(name)) s.Extra[PlanName] = name.Trim(); }

        /// <summary>"" → "1"; "0" → "1"; "R09" → "R10"; "A" → "B"; "Z" → "AA". Không hiểu → null (phải nói rõ số lần sửa).</summary>
        public static string Next(string rev)
        {
            string r = (rev ?? "").Trim();
            if (r.Length == 0 || r == "-") return "1";
            var m = Regex.Match(r, @"^(.*?)(\d{1,6})$");
            if (m.Success) return m.Groups[1].Value + (int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) + 1).ToString(CultureInfo.InvariantCulture).PadLeft(m.Groups[2].Length, '0');
            if (!Regex.IsMatch(r, "^[A-Z]{1,2}$")) return null;
            var c = r.ToCharArray();
            for (int i = c.Length - 1; i >= 0; i--)
            {
                if (c[i] != 'Z') { c[i]++; return new string(c); }
                c[i] = 'A';
            }
            return "A" + new string(c);
        }

        /// <summary>Thêm một lần sửa cho tờ. no trống = số kế tiếp của số đang ghi. Trả số lần sửa mới.</summary>
        public static string AddRevision(ShopSheet s, string no, string date, string text)
        {
            var rows = Revisions(s);
            string last = rows.Count > 0 ? S(rows[rows.Count - 1], "no") : s.Revision.Trim();
            string next = !string.IsNullOrWhiteSpace(no) ? no.Trim() : Next(last) ?? throw ToolException.Invalid($"Tờ {s.Number}: không suy được số sau \"{last}\". Hỏi người dùng rồi truyền no.");
            if (rows.Any(r => S(r, "no").Equals(next, StringComparison.OrdinalIgnoreCase))) throw ToolException.Invalid($"Tờ {s.Number} đã có lần sửa {next}.");
            rows.Add(new Dictionary<string, object> { ["no"] = next, ["date"] = date, ["text"] = text });
            Put(s, RevKey, rows);
            return next;
        }

        /// <summary>Lần sửa chưa trình: ghi thêm nội dung vào chính lần đó.</summary>
        public static void ExtendRevision(ShopSheet s, string no, string date, string text)
        {
            var rows = Revisions(s);
            var row = rows.LastOrDefault(r => S(r, "no").Equals(no, StringComparison.OrdinalIgnoreCase)) ?? throw ToolException.Invalid($"Tờ {s.Number} không có lần sửa {no}.");
            row["date"] = date;
            if (!S(row, "text").Split(new[] { "; " }, StringSplitOptions.None).Contains(text)) row["text"] = S(row, "text").Length > 0 ? S(row, "text") + "; " + text : text;
            Put(s, RevKey, rows);
        }

        public static bool RemoveRevision(ShopSheet s, string no)
        {
            var rows = Revisions(s);
            if (rows.Count == 0 || !S(rows[rows.Count - 1], "no").Equals((no ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) return false;   // chỉ gỡ lần cuối
            rows.RemoveAt(rows.Count - 1);
            Put(s, RevKey, rows);
            return true;
        }

        /// <summary>Ghi một lần trình. Trả câu nhắc khi lần trước chưa có kết quả.</summary>
        public static string Submit(ShopSheet s, string date, string to, string note)
        {
            var rows = Submittals(s);
            string warn = rows.Count > 0 && S(rows[rows.Count - 1], "status") == "pending" ? $"Tờ {s.Number}: lần trình {rows.Count} ({S(rows[rows.Count - 1], "sent")}) chưa có kết quả" : null;
            rows.Add(new Dictionary<string, object> { ["no"] = (double)(rows.Count + 1), ["rev"] = LastRevision(s).Length > 0 ? LastRevision(s) : s.Revision, ["sent"] = date, ["to"] = to ?? "", ["status"] = "pending", ["note"] = note ?? "" });
            Put(s, SubKey, rows);
            return warn;
        }

        /// <summary>Ghi kết quả cho lần trình gần nhất.</summary>
        public static void Result(ShopSheet s, string date, string status, string note)
        {
            if (!Statuses.ContainsKey(status) || status == "pending") throw ToolException.Invalid("status phải là " + string.Join(", ", Statuses.Keys.Where(k => k != "pending")) + ".");
            var rows = Submittals(s);
            if (rows.Count == 0) throw ToolException.Invalid($"Tờ {s.Number} chưa ghi lần trình nào: ghi bằng action submit trước.");
            var last = rows[rows.Count - 1];
            last["status"] = status; last["returned"] = date;
            if (!string.IsNullOrWhiteSpace(note)) last["note"] = note.Trim();
            Put(s, SubKey, rows);
        }

        /// <summary>"24/12/2026", "2026-12-24" → "24/12/2026"; sai → lỗi, không đoán ngày.</summary>
        public static string Day(string s)
        {
            if (DateTime.TryParseExact((s ?? "").Trim(), new[] { "d/M/yyyy", "yyyy-M-d", "d-M-yyyy", "d.M.yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            throw ToolException.Invalid($"Ngày \"{s}\" không đọc được: viết dạng 24/12/2026.");
        }

        public static TableData RevisionTable(ShopSheet s, string title) => new TableData
        {
            Kind = "revisions", Title = title ?? "BẢNG LẦN SỬA", Headers = new List<string> { "Lần sửa", "Ngày", "Nội dung" },
            Rows = Revisions(s).Select(r => new List<object> { S(r, "no"), S(r, "date"), S(r, "text") }).ToList(),
        };

        public static TableData SubmittalTable(IEnumerable<ShopSheet> sheets, string title)
        {
            var t = new TableData { Kind = "submittals", Title = title ?? "SỔ THEO DÕI TRÌNH DUYỆT", Headers = new List<string> { "STT", "Số bản vẽ", "Tên bản vẽ", "Lần trình", "Lần sửa", "Ngày trình", "Nơi nhận", "Ngày trả", "Kết quả", "Ghi chú" } };
            foreach (var s in sheets)
            {
                var rows = Submittals(s);
                if (rows.Count == 0) t.Rows.Add(new List<object> { (double)(t.Rows.Count + 1), s.Number, s.Name, "", s.Revision, "", "", "", s.Planned ? "Chưa vẽ" : "Chưa trình", "" });
                foreach (var r in rows)
                    t.Rows.Add(new List<object> { (double)(t.Rows.Count + 1), s.Number, s.Name, r.TryGetValue("no", out var n) ? n : "", S(r, "rev"), S(r, "sent"), S(r, "to"), S(r, "returned"), Statuses.TryGetValue(S(r, "status"), out var v) ? v : S(r, "status"), S(r, "note") });
            }
            return t;
        }
    }

    // Quy tắc về tờ (việc 9): lưu cạnh các bộ quy tắc nhưng ở FILE RIÊNG. Bản 0.9.18 chỉ biết loại "measure" và "note", gặp loại lạ thì đổi thành
    // "measure" khi lưu lại; đuôi file này nó không đọc nên không đụng tới.
    public sealed class SheetRules
    {
        /// <summary>Mẫu số tờ: # = một chữ số, * = gì cũng được, còn lại đúng từng chữ. Khớp một mẫu là đạt.</summary>
        public List<string> Numbering = new List<string>();
        /// <summary>Ô khung tên không được trống: tên trường (number, name, scale, date…) hoặc tên ô.</summary>
        public List<string> Required = new List<string>();
        public List<double> Scales = new List<double>();
        public List<string> Papers = new List<string>();
        /// <summary>Tờ phải có kích thước: mẫu số tờ hoặc tên tờ ("*" = mọi tờ).</summary>
        public List<string> Dimensions = new List<string>();
        /// <summary>mục (numbering, required…) → nguồn ("Chỉ dẫn kỹ thuật.pdf · trang 12").</summary>
        public Dictionary<string, string> Sources = new Dictionary<string, string>();
        /// <summary>Chuẩn layer, cỡ chữ của dự án (standard.md), để máy khác kiểm theo đúng chuẩn đó.</summary>
        public string Standard = "";
        public string Updated = "", UpdatedBy = "";
        private Dictionary<string, object> _extra = new Dictionary<string, object>();

        public static readonly string[] Parts = { "numbering", "required", "scales", "papers", "dimensions" };
        public static string PartName(string part) => part == "numbering" ? "cách đánh số tờ" : part == "required" ? "ô khung tên bắt buộc" : part == "scales" ? "tỷ lệ cho phép" : part == "papers" ? "khổ giấy" : "tờ phải có kích thước";
        public bool Has(string part) => part == "numbering" ? Numbering.Count > 0 : part == "required" ? Required.Count > 0 : part == "scales" ? Scales.Count > 0 : part == "papers" ? Papers.Count > 0 : Dimensions.Count > 0;
        public bool Any => Parts.Any(Has);
        public string Source(string part) => Sources.TryGetValue(part, out var s) && s.Length > 0 ? s : "quy tắc về tờ của dự án";

        public Dictionary<string, object> ToJson() => new Dictionary<string, object>(_extra)
        {
            ["numbering"] = Numbering.Cast<object>().ToList(), ["required"] = Required.Cast<object>().ToList(), ["scales"] = Scales.Cast<object>().ToList(), ["papers"] = Papers.Cast<object>().ToList(),
            ["dimensions"] = Dimensions.Cast<object>().ToList(), ["sources"] = Sources.ToDictionary(k => k.Key, k => (object)k.Value), ["standard"] = Standard, ["updated"] = Updated, ["updated_by"] = UpdatedBy,
        };

        public static SheetRules FromJson(Dictionary<string, object> d)
        {
            List<string> L(string k) => d.TryGetValue(k, out var v) && v is List<object> l ? l.OfType<string>().Select(x => x.Trim()).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList() : new List<string>();
            var r = new SheetRules { Numbering = L("numbering"), Required = L("required"), Papers = L("papers").Select(p => p.ToUpperInvariant()).ToList(), Dimensions = L("dimensions"), Standard = ShopRecords.S(d, "standard"), Updated = ShopRecords.S(d, "updated"), UpdatedBy = ShopRecords.S(d, "updated_by") };
            if (d.TryGetValue("scales", out var sv) && sv is List<object> sl)
                r.Scales = sl.Select(x => x is double n ? n : x is string t ? SheetScan.ParseScale(t) ?? 0 : 0).Where(x => x > 0).Distinct().ToList();
            if (d.TryGetValue("sources", out var o) && o is Dictionary<string, object> so) foreach (var kv in so) if (kv.Value is string s) r.Sources[kv.Key] = s;
            var known = new HashSet<string>(Parts) { "sources", "standard", "updated", "updated_by" };
            r._extra = d.Where(k => !known.Contains(k.Key)).ToDictionary(k => k.Key, k => k.Value);
            return r;
        }

        /// <summary>Mã nội dung (không tính giờ, máy sửa): khác bản đã duyệt trên máy này thì phải xem lại.</summary>
        public string Hash()
        {
            var d = ToJson();
            d.Remove("updated"); d.Remove("updated_by");
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(JsonCodec.Serialize(new SortedDictionary<string, object>(d, StringComparer.Ordinal).ToDictionary(k => k.Key, k => k.Value))))).Replace("-", "");
        }

        /// <summary>Từng dòng để người dùng duyệt.</summary>
        public List<string> Lines()
        {
            var r = new List<string>();
            void Add(string part, string text) { if (Has(part)) r.Add($"• {PartName(part)}: {text} (nguồn: {Source(part)})"); }
            Add("numbering", string.Join(", ", Numbering)); Add("required", string.Join(", ", Required)); Add("scales", string.Join(", ", Scales.Select(s => "1:" + ProjectStandard.Num(s))));
            Add("papers", string.Join(", ", Papers)); Add("dimensions", string.Join(", ", Dimensions));
            if (Standard.Length > 0) r.Add("• kèm chuẩn layer, cỡ chữ đã duyệt của dự án");
            return r;
        }

        public static bool NumberFits(string pattern, string number) =>
            Regex.IsMatch((number ?? "").Trim(), "^" + Regex.Escape(pattern.Trim()).Replace("\\#", "[0-9]").Replace("#", "[0-9]").Replace("\\*", ".*") + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Kiểm một tờ. dims = số kích thước thấy được trên tờ; null = không đếm được.</summary>
        public List<string> Check(ShopSheet s, TitleBlock title, int? dims)
        {
            var r = new List<string>();
            void Bad(string part, string text) => r.Add($"{text} (quy tắc: {PartName(part)}; nguồn: {Source(part)})");
            if (Numbering.Count > 0 && s.Number.Trim().Length > 0 && !Numbering.Any(p => NumberFits(p, s.Number))) Bad("numbering", $"Số tờ \"{s.Number}\" không theo mẫu {string.Join(" / ", Numbering)}");
            foreach (var f in Required)
            {
                string tag = title == null ? null : title.Tags.TryGetValue(f, out var t) ? t : title.Attributes.Select(a => a.Key).FirstOrDefault(a => a.Equals(f, StringComparison.OrdinalIgnoreCase));
                if (tag == null) { Bad("required", $"Khung tên không có ô \"{f}\""); continue; }
                if (title.Attributes.Where(a => a.Key.Equals(tag, StringComparison.OrdinalIgnoreCase)).All(a => string.IsNullOrWhiteSpace(a.Value))) Bad("required", $"Ô \"{f}\" của khung tên để trống");
            }
            if (Scales.Count > 0)
                foreach (var x in s.Scales.Where(x => !Scales.Any(a => Math.Abs(a - x) <= a * 0.005))) Bad("scales", $"Khung nhìn tỷ lệ 1:{ProjectStandard.Num(x)} không nằm trong các tỷ lệ cho phép");
            if (Papers.Count > 0 && s.Paper.Length > 0 && !Papers.Contains(s.Paper.ToUpperInvariant())) Bad("papers", $"Khổ giấy {s.Paper} không nằm trong {string.Join(", ", Papers)}");
            if (dims == 0 && Dimensions.Any(p => p == "*" || NumberFits(p, s.Number) || Quantities.Like(TextMatch.Fold(s.Name), TextMatch.Fold(p.Trim('*')).Length == 0 ? "*" : (p.StartsWith("*") ? "*" : "") + TextMatch.Fold(p.Trim('*')) + (p.EndsWith("*") ? "*" : "")))) Bad("dimensions", "Tờ này phải có kích thước nhưng không thấy kích thước nào");
            return r;
        }
    }

    /// <summary>Chỗ lưu quy tắc về tờ: "Quy tắc ClaudeCAD\Quy tắc về tờ.quytac-to.json", chỉ dùng khi máy này đã duyệt đúng nội dung đó.</summary>
    public sealed class SheetRuleStore
    {
        public const string FileName = "Quy tắc về tờ.quytac-to.json";
        private readonly string _file, _approved, _projectDir;

        public SheetRuleStore(string projectDir, string root)
        {
            _projectDir = projectDir;
            _file = root == null ? null : System.IO.Path.Combine(root, RuleExport.FolderName, FileName);
            _approved = projectDir == null ? null : System.IO.Path.Combine(projectDir, "sheet-rules.approved");
        }

        public string File => _file;

        /// <summary>Bản trong thư mục dự án; null = chưa có.</summary>
        public SheetRules Read()
        {
            if (_file == null || !System.IO.File.Exists(_file)) return null;
            try { return SheetRules.FromJson(JsonCodec.ParseObject(System.IO.File.ReadAllText(_file, System.Text.Encoding.UTF8))); }
            catch (Exception ex) { throw ToolException.Invalid("File quy tắc về tờ hỏng hoặc không đọc được (" + ErrorText.Reason(ex) + "): " + _file); }
        }

        public bool Approved(SheetRules r)
        {
            try { return r != null && _approved != null && System.IO.File.Exists(_approved) && System.IO.File.ReadAllText(_approved).Trim() == r.Hash(); } catch (Exception) { return false; }
        }

        /// <summary>Người dùng vừa đồng ý: ghi vào thư mục dự án, ghi nhớ đã duyệt; máy chưa có chuẩn dự án thì nhận chuẩn đi kèm.</summary>
        public void Save(SheetRules r, bool takeStandard)
        {
            if (_file == null) throw ToolException.Invalid("Dự án chưa có thư mục để lưu quy tắc.");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_file));
            r.Updated = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            r.UpdatedBy = Environment.MachineName;
            SafeFile.WriteAllText(_file, JsonCodec.Serialize(r.ToJson()));
            System.IO.Directory.CreateDirectory(_projectDir);
            SafeFile.WriteAllText(_approved, r.Hash());
            if (takeStandard && r.Standard.Length > 0) ProjectStandard.Save(_projectDir, r.Standard);
        }

        /// <summary>Chuẩn vừa duyệt trên máy này: chép vào file chung. File chung có bản máy khác sửa mà chưa duyệt thì không đè.</summary>
        public void ShareStandard(string markdown)
        {
            if (_file == null) return;
            var r = Read();
            if (r != null && !Approved(r)) { Logger.Info("sheet rules: shared file not approved here, standard not shared"); return; }
            r = r ?? new SheetRules();
            r.Standard = markdown ?? "";
            Save(r, false);
        }
    }
}
