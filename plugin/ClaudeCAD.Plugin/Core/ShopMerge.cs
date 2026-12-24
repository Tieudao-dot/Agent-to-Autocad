using System;
using System.Collections.Generic;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Gộp hai bản danh sách tờ mà hai máy cùng sửa, so với bản chung trước đó. Khác tờ, khác lần sửa thì lấy cả hai; cùng một chỗ mà ghi khác nhau thì
    /// giữ bản trong thư mục dự án và ghi lại bản kia để hỏi người dùng (mục "conflicts"), không tự bỏ bên nào.
    /// </summary>
    public sealed class ShopMerge
    {
        public const string ConflictKey = "conflicts", SeenKey = "seen";
        private static readonly HashSet<string> Records = new HashSet<string> { "revisions", "submittals", "comments" };
        // đọc lại từ bản vẽ hoặc tính lại được: lệch thì lần quét sau tự đúng, không phải hỏi
        private static readonly HashSet<string> Scanned = new HashSet<string> { "number", "name", "file", "layout", "block", "handle", "scale_text", "paper", "scales", "revision", "date" };
        private static readonly HashSet<string> Quiet = new HashSet<string> { "updated", "version", "project_quantities", "no" };

        private readonly List<(List<string> path, object kept, object other)> _found = new List<(List<string>, object, object)>();

        /// <param name="before">bản chung mà máy này đọc trước khi sửa.</param>
        /// <returns>bản gộp; notes: việc đã làm cần báo.</returns>
        public static ShopProject Merge(ShopProject before, ShopProject mine, ShopProject shared, List<string> notes)
        {
            var m = new ShopMerge();
            var root = (Dictionary<string, object>)m.Join(Plain(before), Plain(mine), Plain(shared), new List<string>());
            var all = List(root, ConflictKey);
            int no = all.Count == 0 ? 0 : all.Max(Number);
            foreach (var (path, kept, other) in m._found)
            {
                all.RemoveAll(c => ElementKey(ConflictKey, c) == string.Join("/", path));
                all.Add(new Dictionary<string, object> { ["no"] = (double)++no, ["path"] = path.Cast<object>().ToList(), ["what"] = What(root, path), ["kept"] = kept, ["other"] = other });
            }
            Renumber(all, null);
            if (all.Count > 0) root[ConflictKey] = all.Cast<object>().ToList();
            var comments = List(root, "comments");
            Renumber(comments, notes);
            if (m._found.Count > 0) notes.Add($"{m._found.Count} chỗ hai máy ghi khác nhau, cần người dùng chọn (mục conflicts)");
            return ShopProject.FromJson(root);
        }

        internal static Dictionary<string, object> Plain(ShopProject p) => JsonCodec.ParseObject(JsonCodec.Serialize((p ?? new ShopProject()).ToJson()));

        private object Join(object b, object m, object t, List<string> path)
        {
            if (Eq(m, t) || Eq(m, b)) return t;
            if (Eq(t, b)) return m;
            if (m == null) return t;   // một bên xóa, bên kia sửa: giữ phần sửa
            if (t == null) return m;
            string name = path.Count == 0 ? "" : path[path.Count - 1], list = path.Count < 2 ? "" : path[path.Count - 2];
            if (m is Dictionary<string, object> dm && t is Dictionary<string, object> dt && !Quiet.Contains(name))
            {
                var db = b as Dictionary<string, object> ?? new Dictionary<string, object>();
                int mark = _found.Count;
                var r = new Dictionary<string, object>();
                foreach (var k in dt.Keys.Concat(dm.Keys).Distinct().ToList())
                {
                    object x = Get(dm, k), y = Get(dt, k);
                    object v = name == SeenKey ? (x is double p && y is double q ? Math.Max(p, q) : y ?? x) : Join(Get(db, k), x, y, Add(path, k));
                    if (v != null) r[k] = v;
                }
                if (!Records.Contains(list) || _found.Count == mark) return r;
                // một lần sửa / lần trình / góp ý là một dòng: khác nhau thì hỏi cả dòng, không trộn ngày bên này với nội dung bên kia
                _found.RemoveRange(mark, _found.Count - mark);
                _found.Add((path, t, m));
                return t;
            }
            if (m is List<object> lm && t is List<object> lt && Index(name, lm) is List<KeyValuePair<string, object>> im && Index(name, lt) is List<KeyValuePair<string, object>> it)
            {
                var ib = (Index(name, b as List<object> ?? new List<object>()) ?? new List<KeyValuePair<string, object>>()).ToDictionary(k => k.Key, k => k.Value);
                Dictionary<string, object> mm = im.ToDictionary(k => k.Key, k => k.Value), tt = it.ToDictionary(k => k.Key, k => k.Value);
                return it.Concat(im.Where(k => !tt.ContainsKey(k.Key))).Select(k => Join(Get(ib, k.Key), Get(mm, k.Key), Get(tt, k.Key), Add(path, k.Key))).Where(v => v != null).ToList();
            }
            bool drawn = path.Count == 3 && (list.Length > 0 && path[0] == "sheets" && !path[1].StartsWith("plan:", StringComparison.Ordinal)) && Scanned.Contains(name);
            bool comment = path.Count == 3 && path[0] == "comments" && (name == "sheet" || name == "place");
            if (!drawn && !comment && !Quiet.Contains(name) && path[0] != "pointers" && path[0] != ConflictKey) _found.Add((path, t, m));
            return t;
        }

        private static List<string> Add(List<string> path, string k) => new List<string>(path) { k };
        private static object Get(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) ? v : null;
        private static string S(Dictionary<string, object> d, string k) => Get(d, k) as string ?? "";
        private static int Number(Dictionary<string, object> d) => Get(d, "no") is double n ? (int)n : 0;
        private static List<Dictionary<string, object>> List(Dictionary<string, object> d, string k) => (Get(d, k) as List<object> ?? new List<object>()).OfType<Dictionary<string, object>>().ToList();

        /// <summary>Hai máy cùng đánh số mới: dòng của bản chung giữ số, dòng kia nhận số kế tiếp.</summary>
        private static void Renumber(List<Dictionary<string, object>> rows, List<string> notes)
        {
            var used = new HashSet<int>();
            int max = rows.Count == 0 ? 0 : rows.Max(Number);
            foreach (var r in rows)
            {
                int old = Number(r);
                if (used.Add(old)) continue;
                r["no"] = (double)++max;
                used.Add(max);
                notes?.Add($"Góp ý số {old} trùng số với góp ý máy khác vừa ghi, đổi thành số {max}: {S(r, "text")}");
            }
        }

        private static bool Eq(object a, object b)
        {
            if (a is Dictionary<string, object> x && b is Dictionary<string, object> y) return x.Count == y.Count && x.All(k => y.TryGetValue(k.Key, out var v) && Eq(k.Value, v));
            if (a is List<object> l && b is List<object> n) return l.Count == n.Count && l.Zip(n, Eq).All(e => e);
            return Equals(a, b);
        }

        /// <summary>Cách nhận ra cùng một dòng ở hai bản; null = danh sách này không tách dòng được.</summary>
        private static string ElementKey(string list, Dictionary<string, object> d)
        {
            switch (list)
            {
                case "sheets": case "removed_sheets": var s = ShopSheet.FromJson(d); return s.Planned ? "plan:" + SheetNumbering.Key(s.Number) : s.Place;
                case "pointers": return (S(d, "file") + "|" + S(d, "handle") + "|" + S(d, "tag")).ToLowerInvariant();
                case "comments": return S(d, "pdf").ToLowerInvariant() + "|" + S(d, "key");
                case "revisions": return S(d, "no").Trim().ToLowerInvariant();
                case "submittals": return Number(d).ToString();
                case ConflictKey: return string.Join("/", (Get(d, "path") as List<object> ?? new List<object>()).OfType<string>());
                default: return null;
            }
        }

        private static List<KeyValuePair<string, object>> Index(string list, List<object> rows)
        {
            var res = new List<KeyValuePair<string, object>>();
            var seen = new Dictionary<string, int>();
            foreach (var o in rows)
            {
                string k = o is Dictionary<string, object> d ? ElementKey(list, d) : null;
                if (k == null) return null;
                int n = seen[k] = (seen.TryGetValue(k, out var c) ? c : 0) + 1;
                res.Add(new KeyValuePair<string, object>(n > 1 ? k + "#" + n : k, o));
            }
            return res;
        }

        private static string What(Dictionary<string, object> root, List<string> path)
        {
            if (path[0] == "mode") return "cách giữ bộ bản vẽ";
            string last = path[path.Count - 1], list = path.Count < 2 ? "" : path[path.Count - 2];
            if (path[0] == "comments") return "cách xử lý góp ý " + (Row(root, path, 2, out var c) ? "\"" + S(c, "text") + "\"" : "");
            string sheet = path.Count > 1 && Row(root, path, 2, out var s) ? "tờ " + S(s, "number") : path[0];
            return list == "revisions" ? sheet + ", lần sửa " + last : list == "submittals" ? sheet + ", lần trình " + last : sheet + ", " + (last == "name" || last == "planned_name" ? "tên dự kiến" : last);
        }

        private static bool Row(Dictionary<string, object> root, List<string> path, int count, out Dictionary<string, object> row)
        {
            object at = root;
            for (int i = 0; i < count && at != null; i++)
                at = at is Dictionary<string, object> d ? Get(d, path[i]) : at is List<object> l ? Index(path[i - 1], l)?.Where(k => k.Key == path[i]).Select(k => k.Value).FirstOrDefault() : null;
            row = at as Dictionary<string, object>;
            return row != null;
        }

        // ------------------------------------------------------------------ người dùng chọn

        private static string Say(object v)
        {
            if (!(v is Dictionary<string, object> d)) return v as string ?? JsonCodec.Serialize(v);
            string status = S(d, "status");
            var bits = new[] { S(d, "date"), S(d, "sent"), S(d, "to"), status == "done" ? "đã sửa" : status == "rejected" ? "không sửa" : status == "open" ? "chưa xử lý" : ShopRecords.Statuses.TryGetValue(status, out var n) ? n : status, S(d, "returned"), S(d, "how"), S(d, "note"), d.ContainsKey("pdf") ? "" : S(d, "text") };
            return string.Join(", ", bits.Where(x => x.Length > 0));
        }

        public static List<object> Show(ShopProject d) => List(d.Extra, ConflictKey).Select(c => (object)new Dictionary<string, object> { ["no"] = Number(c), ["what"] = S(c, "what"), ["kept"] = Say(Get(c, "kept")), ["other"] = Say(Get(c, "other")) }).ToList();

        /// <param name="use">kept = giữ bản đang ghi; other = lấy bản kia; both = giữ cả hai (lần sửa, lần trình), bản kia nhận số kế tiếp.</param>
        public static string Settle(ShopProject p, int no, string use)
        {
            if (use != "kept" && use != "other" && use != "both") throw ToolException.Invalid("folder_sheets settle: use phải là kept, other hoặc both.");
            var root = Plain(p);
            var all = List(root, ConflictKey);
            var c = all.FirstOrDefault(x => Number(x) == no) ?? throw ToolException.Invalid($"folder_sheets settle: không có chỗ khác nhau số {no}.");
            var path = ((List<object>)c["path"]).Cast<string>().ToList();
            string list = path.Count < 2 ? "" : path[path.Count - 2], last = path[path.Count - 1];
            if (use != "kept")
            {
                object other = c["other"];
                if (use == "both")
                {
                    if (list != "revisions" && list != "submittals") throw ToolException.Invalid("folder_sheets settle: both chỉ dùng cho lần sửa, lần trình.");
                    if (!Row(root, path, path.Count - 2, out var sheet)) throw Gone(c);
                    var rows = List(sheet, list);
                    var add = new Dictionary<string, object>((Dictionary<string, object>)other);
                    if (list == "submittals") add["no"] = (double)(rows.Max(Number) + 1);
                    else
                    {
                        string next = S(rows[rows.Count - 1], "no");
                        do next = ShopRecords.Next(next) ?? throw ToolException.Invalid("Không suy được số lần sửa kế tiếp."); while (rows.Any(r => S(r, "no").Equals(next, StringComparison.OrdinalIgnoreCase)));
                        add["no"] = next;
                    }
                    rows.Add(add);
                    sheet[list] = rows.Cast<object>().ToList();
                }
                else if (Records.Contains(list))
                {
                    if (!Row(root, path, path.Count, out var row)) throw Gone(c);
                    object keep = Get(row, "no");
                    row.Clear();
                    foreach (var kv in (Dictionary<string, object>)other) row[kv.Key] = kv.Value;
                    row["no"] = keep;
                }
                else if (path.Count == 1) root[last] = other;
                else if (Row(root, path, path.Count - 1, out var holder)) holder[last] = other;
                else throw Gone(c);
            }
            all.Remove(c);
            if (all.Count == 0) root.Remove(ConflictKey); else root[ConflictKey] = all.Cast<object>().ToList();
            p.Become(ShopProject.FromJson(root));
            return S(c, "what") + ": " + (use == "kept" ? "giữ " + Say(c["kept"]) : use == "other" ? "lấy " + Say(c["other"]) : "giữ cả hai");
        }

        private static ToolException Gone(Dictionary<string, object> c) => ToolException.Invalid($"Tờ hoặc dòng này không còn trong danh sách ({S(c, "what")}). Chọn kept để bỏ qua, rồi ghi lại bằng tay nếu cần: {Say(Get(c, "other"))}.");
    }
}
