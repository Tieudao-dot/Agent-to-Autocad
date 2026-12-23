using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Một quy tắc của bộ quy tắc dự án (docs/ke-hoach-tim-kiem-bo-quy-tac.md, đợt 2): đối tượng, thông số, điều kiện + giá
    /// trị, phạm vi, nguồn (file + điều khoản), loại (đo được = máy tự kiểm; ghi chú = chỉ nhắc Claude). Một bộ quy tắc dùng
    /// chung cho vẽ và kiểm tra bản vẽ.
    /// </summary>
    public sealed class Rule
    {
        public string Id;
        public bool Enabled = true;
        public string Object = "";
        public string Param = "";
        public string Op = ">=";       // >= | <= | = | between
        public double? Value, Value2;
        public string Unit = "m";      // m | cm | mm | m2 | cái
        public string Scope = "";
        public string Source = "";     // "QCVN06.pdf · Điều 3 khoản 1"
        public string SourcePath;      // đường dẫn ảo của file nguồn (bấm để mở lại)
        public string SourceText = ""; // câu gốc (rút gọn)
        public string Kind = "measure"; // measure | note
        public readonly List<string> Layers = new List<string>();
        /// <summary>Tính lại mỗi lần (không lưu): hai điều khoản cho số khác nhau.</summary>
        public string Conflict;
        /// <summary>Không lưu: bộ khác đang bật quy định trái, người dùng chưa chọn theo bộ nào (RuleGroup).</summary>
        public bool Undecided;

        public bool Measurable => Kind == "measure" && Value.HasValue && RuleLogic.ParamKey(Param) != null;

        public Rule Clone()
        {
            var copy = new Rule
            {
                Id = Id, Enabled = Enabled, Object = Object, Param = Param, Op = Op, Value = Value, Value2 = Value2, Unit = Unit,
                Scope = Scope, Source = Source, SourcePath = SourcePath, SourceText = SourceText, Kind = Kind, Conflict = Conflict,
            };
            copy.Layers.AddRange(Layers);
            return copy;
        }

        public Dictionary<string, object> ToJson() => new Dictionary<string, object>
        {
            ["id"] = Id, ["on"] = Enabled, ["object"] = Object, ["param"] = Param, ["op"] = Op,
            ["value"] = Value.HasValue ? (object)Value.Value : null, ["value2"] = Value2.HasValue ? (object)Value2.Value : null,
            ["unit"] = Unit, ["scope"] = Scope, ["source"] = Source, ["source_path"] = SourcePath, ["text"] = SourceText, ["kind"] = Kind,
            ["layers"] = Layers.Cast<object>().ToList(),
        };

        public static Rule FromJson(Dictionary<string, object> d)
        {
            if (d == null) return null;
            string S(string k) => d.TryGetValue(k, out var v) ? (v as string ?? "") : "";
            double? N(string k) => d.TryGetValue(k, out var v) && v is double x && !double.IsNaN(x) && !double.IsInfinity(x) ? x : (double?)null;
            var r = new Rule
            {
                Id = S("id"), Enabled = !(d.TryGetValue("on", out var on) && on is bool b && !b),
                Object = S("object"), Param = S("param"), Op = RuleLogic.NormOp(S("op")) ?? ">=", Value = N("value"), Value2 = N("value2"),
                Unit = RuleLogic.NormUnit(S("unit")) ?? "m", Scope = S("scope"), Source = S("source"), SourcePath = S("source_path"),
                SourceText = S("text"), Kind = S("kind") == "note" ? "note" : "measure",
            };
            if (string.IsNullOrEmpty(r.SourcePath)) r.SourcePath = null;
            if (string.IsNullOrEmpty(r.Id)) r.Id = RuleLogic.NewId();
            if (d.TryGetValue("layers", out var l) && l is List<object> ll) r.Layers.AddRange(ll.OfType<string>().Where(x => x.Trim().Length > 0).Take(20));
            return r;
        }
    }

    public sealed class RuleSet
    {
        public string Id;
        public string Name;
        /// <summary>Tên file (không đuôi) plugin đã xuất vào thư mục "Quy tắc ClaudeCAD" lần trước (FB-3); null = chưa xuất.</summary>
        public string ExportName;
        /// <summary>Lần lưu cuối (UTC) và máy đã lưu (FB-4: hai người sửa cùng bộ trong thư mục dùng chung thì hỏi trước khi đè).</summary>
        public DateTime? Updated;
        public string UpdatedBy;
        /// <summary>Tạo từ đâu: "doc" (tài liệu, file quy tắc), "dwg" (bản vẽ); null = suy từ nguồn của các quy tắc.</summary>
        public string Origin;
        /// <summary>
        /// Không lưu: bộ trong thư mục dự án khác bản máy này đã duyệt / lưu lần cuối (máy khác sửa, hoặc chưa duyệt trên máy
        /// này). Khác null thì KHÔNG gửi kèm tin và KHÔNG dùng để kiểm cho tới khi người dùng xem lại (ProjectRules.All).
        /// </summary>
        public string ReviewReason;

        /// <summary>Băm nội dung (tên + quy tắc), không tính giờ sửa / máy / tên file: so bản trong thư mục với bản máy này đã duyệt.</summary>
        public static string ContentHash(RuleSet s)
        {
            if (s == null) return null;
            var d = new Dictionary<string, object> { ["name"] = s.Name ?? "", ["rules"] = s.Rules.Select(r => (object)r.ToJson()).ToList() };
            if (s.Objects.Count > 0) d["objects"] = s.Objects.Select(o => (object)o.ToJson()).ToList();   // bộ chưa có bảng khớp giữ nguyên mã băm cũ
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(JsonCodec.Serialize(d)))).Replace("-", "");
        }
        public readonly List<Rule> Rules = new List<Rule>();
        /// <summary>Bảng khớp đối tượng với layer / block, người dùng đã xác nhận (FB-15 đợt 2).</summary>
        public readonly List<ObjectMap> Objects = new List<ObjectMap>();
        /// <summary>Tên layer / block đã từng hỏi: chỉ tên mới mới làm hỏi thêm.</summary>
        public readonly List<string> SeenNames = new List<string>();

        public Dictionary<string, object> ToJson() => new Dictionary<string, object>
        {
            ["id"] = Id, ["name"] = Name, ["export_name"] = ExportName,
            ["updated"] = Updated.HasValue ? Updated.Value.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture) : null,
            ["updated_by"] = UpdatedBy, ["origin"] = Origin,
            ["rules"] = Rules.Select(r => (object)r.ToJson()).ToList(),
            ["objects"] = Objects.Count > 0 ? Objects.Select(o => (object)o.ToJson()).ToList() : null,
            ["seen_names"] = SeenNames.Count > 0 ? SeenNames.Cast<object>().ToList() : null,
        };

        public static RuleSet FromJson(Dictionary<string, object> d)
        {
            if (d == null) return null;
            var s = new RuleSet { Id = d.TryGetValue("id", out var id) ? id as string : null, Name = d.TryGetValue("name", out var n) ? n as string : null };
            if (!ProjectStore.IsSafeId(s.Id)) return null;
            if (string.IsNullOrWhiteSpace(s.Name)) s.Name = "Bộ quy tắc";
            s.ExportName = d.TryGetValue("export_name", out var en) && en is string ens && RuleExport.IsSafeBaseName(ens) ? ens : null;
            if (d.TryGetValue("updated", out var up) && up is string ups
                && DateTime.TryParse(ups, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var ut))
                s.Updated = DateTime.SpecifyKind(ut, DateTimeKind.Utc);
            s.UpdatedBy = d.TryGetValue("updated_by", out var ub) && ub is string ubs && ubs.Length <= 64 ? ubs : null;
            s.Origin = d.TryGetValue("origin", out var og) && (og as string == "doc" || og as string == "dwg") ? (string)og : null;
            if (d.TryGetValue("rules", out var rl) && rl is List<object> rows)
                foreach (var r in rows.OfType<Dictionary<string, object>>().Take(RuleLogic.MaxRules)) { var x = Rule.FromJson(r); if (x != null) s.Rules.Add(x); }
            if (d.TryGetValue("objects", out var ol) && ol is List<object> maps)
                foreach (var o in maps.OfType<Dictionary<string, object>>().Take(RuleLogic.MaxRules)) { var x = ObjectMap.FromJson(o); if (x != null && !x.IsEmpty && ObjectMatch.MapOf(x.Object, s.Objects) == null) s.Objects.Add(x); }
            if (d.TryGetValue("seen_names", out var sl) && sl is List<object> seen) s.SeenNames.AddRange(seen.OfType<string>().Take(ObjectMatch.MaxSeen));
            RuleLogic.MarkConflicts(s.Rules);
            return s;
        }
    }

    /// <summary>
    /// Bản dự phòng bộ quy tắc trên máy: %AppData%\ClaudeCAD\projects\&lt;id&gt;\rules\&lt;id&gt;.json. Từ FB-4 chỗ lưu chính là thư mục
    /// dự án (<see cref="ProjectRules"/>); dùng thẳng lớp này chỉ khi không có thư mục dự án.
    /// </summary>
    public sealed class RuleStore
    {
        private readonly string _dir;
        public RuleStore(string projectDir) { _dir = Path.Combine(projectDir, "rules"); }

        public List<RuleSet> All()
        {
            var list = new List<RuleSet>();
            try
            {
                if (!Directory.Exists(_dir)) return list;
                foreach (var f in Directory.GetFiles(_dir, "*.json"))
                {
                    try { var s = RuleSet.FromJson(JsonCodec.ParseObject(File.ReadAllText(f, Encoding.UTF8))); if (s != null) list.Add(s); }
                    catch (Exception) { }
                }
            }
            catch (Exception) { }
            return list.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public RuleSet Get(string id) => ProjectStore.IsSafeId(id) ? All().FirstOrDefault(s => s.Id == id) : null;

        public void Save(RuleSet s)
        {
            if (!ProjectStore.IsSafeId(s.Id)) throw new ArgumentException("bad rule set id");
            Directory.CreateDirectory(_dir);
            SafeFile.WriteAllText(Path.Combine(_dir, s.Id + ".json"), JsonCodec.Serialize(s.ToJson()));
        }

        public void Delete(string id)
        {
            if (!ProjectStore.IsSafeId(id)) return;
            string f = Path.Combine(_dir, id + ".json");
            if (File.Exists(f)) File.Delete(f);
        }
    }

    public static class RuleLogic
    {
        public const int MaxRules = 300;
        public const int MaxRulesPerTurn = 15;

        public static string NewId() => DateTime.UtcNow.ToString("yyMMddHHmmssfff") + "-" + Guid.NewGuid().ToString("N").Substring(0, 4);

        public static string NormOp(string op)
        {
            switch ((op ?? "").Trim())
            {
                case ">=": case "≥": case ">": return ">=";
                case "<=": case "≤": case "<": return "<=";
                case "=": case "==": return "=";
                case "between": case "trong khoảng": return "between";
                default: return null;
            }
        }

        public static string NormUnit(string u)
        {
            string f = TextMatch.Fold(u ?? "");
            switch (f)
            {
                case "m": case "met": return "m";
                case "cm": return "cm";
                case "mm": return "mm";
                case "m2": case "m 2": case "met vuong": return "m2";
                case "cai": case "chiec": case "": return f.Length == 0 ? null : "cái";
                default: return null;
            }
        }

        // "diện tích bảo vệ của một bình", "diện tích mỗi cái trong phòng"; không phải "diện tích mỗi phòng"
        private static readonly System.Text.RegularExpressions.Regex PerItem = new System.Text.RegularExpressions.Regex(@"\bdien tich\b.*(\bbao ve\b|\b(moi|mot|1) (cai|chiec|binh|dau|thiet bi|bo)\b)");

        /// <summary>
        /// Đối tượng thứ hai của quy tắc: "khoảng cách tới cửa thoát" → "cửa thoát"; mật độ "… trong phòng ngủ" → "phòng ngủ" (không ghi thì
        /// "phòng"). null = quy tắc chỉ nói về một loại đối tượng.
        /// </summary>
        public static string Target(Rule r)
        {
            string key = ParamKey(r.Param);
            if (key != "gap" && key != "density") return null;
            var words = Clean(r.Param).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            var low = words.Select(w => w.ToLowerInvariant().Normalize(NormalizationForm.FormC)).ToList();
            string rest = null;
            for (int i = 0; i + 1 < words.Count && rest == null; i++)
            {
                string next = TextMatch.Fold(low[i + 1]);
                bool here = key == "density" ? TextMatch.Fold(low[i]) == "trong"
                    : low[i] == "tới" || low[i] == "đến" || low[i] == "với" || ((low[i] == "toi" || low[i] == "den" || low[i] == "voi") && next != "da" && next != "thieu");   // "toi da" không dấu
                if (here) rest = string.Join(" ", words.Skip(i + 1));
            }
            string f = TextMatch.Fold(rest ?? "");
            foreach (var x in new[] { "moi ", "mot ", "cac ", "1 " }) if (f.StartsWith(x)) { rest = rest.Substring(rest.IndexOf(' ') + 1); f = TextMatch.Fold(rest); }
            if (f.EndsWith(" gan nhat")) { var w = rest.Split(' '); rest = string.Join(" ", w.Take(w.Length - 2)); f = TextMatch.Fold(rest); }
            if (key == "density") return f.Length == 0 ? "phòng" : rest;
            return f.Length == 0 || f == TextMatch.Fold(r.Object) || f == "nhau" ? null : rest;
        }

        /// <summary>Mọi đối tượng phải biết nằm ở layer / block nào để đo được quy tắc.</summary>
        public static IEnumerable<string> ObjectsOf(Rule r)
        {
            yield return r.Object;
            var t = Target(r);
            if (t != null) yield return t;
        }

        /// <summary>Hai quy tắc nói về cùng một thứ (khoảng cách tới cửa và tới tường là hai thứ khác nhau).</summary>
        public static string ParamGroup(Rule r) => (ParamKey(r.Param) ?? TextMatch.Fold(r.Param)) + (Target(r) is string t ? ">" + TextMatch.Fold(t) : "");

        /// <summary>Thông số → loại phép đo của bộ kiểm (null = chưa đo được tự động).</summary>
        public static string ParamKey(string param)
        {
            string f = TextMatch.Fold(param ?? "");
            if (f.Contains("chu") && f.Contains("cao")) return "text_height";
            if (f.Contains("mat do") || PerItem.IsMatch(f)) return "density";
            if (f.Contains("khoang cach") && !f.Contains("thong thuy")) return "gap";   // trước "rộng", "dài": "khoảng cách tới cửa rộng"
            if (f.Contains("rong") || f.Contains("thong thuy")) return "width";
            if (f.Contains("dai")) return "length";
            if (f.Contains("so luong")) return "count";
            if (f.Contains("ban kinh")) return "radius";
            if (f.Contains("duong kinh")) return "diameter";
            if (f.Contains("dien tich")) return "area";
            return null;   // chiều cao (mặt cắt), độ dốc… không đo được trên mặt bằng 2D
        }

        /// <summary>Giá trị sang mm (độ dài) / mm² (diện tích) / số (đếm).</summary>
        public static double ToBase(double v, string unit)
        {
            switch (unit)
            {
                case "m": return v * 1000;
                case "cm": return v * 10;
                case "m2": return v * 1e6;
                default: return v;
            }
        }

        public static string Fmt(double v) => v.ToString("0.###", CultureInfo.GetCultureInfo("vi-VN"));

        public static string Condition(Rule r)
        {
            if (!r.Value.HasValue) return "";
            string u = r.Unit == "cái" ? "" : " " + r.Unit;
            switch (r.Op)
            {
                case ">=": return "≥ " + Fmt(r.Value.Value) + u;
                case "<=": return "≤ " + Fmt(r.Value.Value) + u;
                case "=": return "= " + Fmt(r.Value.Value) + u;
                default: return Fmt(r.Value.Value) + "–" + Fmt(r.Value2 ?? r.Value.Value) + u;
            }
        }

        /// <summary>Một dòng cho prompt: bỏ xuống dòng / tab, đổi [ ] thành ( ) (chữ lấy từ tài liệu không thể đóng khối "[...]").</summary>
        public static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (c == '\r' || c == '\n' || c == '\t' || char.IsControl(c)) sb.Append(' ');
                else if (c == '[') sb.Append('(');
                else if (c == ']') sb.Append(')');
                else sb.Append(c);
            }
            string t = sb.ToString();
            while (t.Contains("  ")) t = t.Replace("  ", " ");
            return t.Trim();
        }

        public static string Describe(Rule r) =>
            (r.Object + ": " + r.Param + " " + Condition(r)).Trim() +
            (r.Scope.Length > 0 ? " (" + r.Scope + ")" : "") +
            (r.Layers.Count > 0 ? " · layer " + string.Join(", ", r.Layers) : "");

        /// <summary>
        /// Bảng Claude đề xuất (ask_result.rules) → quy tắc đã kiểm: bỏ dòng thiếu đối tượng / thông số; "measure" cần số hợp lệ,
        /// không thì thành "note". Nguồn khớp với các đoạn đã tích (sources = nhãn → đường dẫn ảo).
        /// </summary>
        public static List<Rule> FromProposal(IEnumerable<object> rows, IDictionary<string, string> sources)
        {
            var list = new List<Rule>();
            foreach (var d in (rows ?? Enumerable.Empty<object>()).OfType<Dictionary<string, object>>())
            {
                string S(string k) => d.TryGetValue(k, out var v) && v is string s ? s.Trim() : "";
                double? N(string k)
                {
                    if (!d.TryGetValue(k, out var v)) return null;
                    if (v is double x) return double.IsNaN(x) || double.IsInfinity(x) ? (double?)null : x;
                    if (v is string s && double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var y)) return y;
                    return null;
                }
                var r = new Rule
                {
                    Id = NewId(),
                    Object = Cap(Clean(S("object")), 60), Param = Cap(Clean(S("param")), 40), Op = NormOp(S("op")) ?? ">=", Value = N("value"), Value2 = N("value2"),
                    Unit = NormUnit(S("unit")) ?? "m", Scope = Cap(Clean(S("scope")), 80), Source = Cap(Clean(S("source")), 160), SourceText = Cap(Clean(S("text")), 400),
                    Kind = S("kind") == "note" ? "note" : "measure",
                };
                if (r.Object.Length == 0 || (r.Param.Length == 0 && r.Kind == "measure")) continue;
                if (r.Kind == "measure" && (!r.Value.HasValue || r.Value <= 0 || (r.Op == "between" && !(r.Value2 > r.Value)))) r.Kind = "note";
                if (sources != null && r.Source.Length > 0)
                {
                    var hit = sources.FirstOrDefault(kv => string.Equals(kv.Key, r.Source, StringComparison.OrdinalIgnoreCase));
                    if (hit.Key == null)
                        hit = sources.FirstOrDefault(kv => kv.Key.IndexOf(r.Source, StringComparison.OrdinalIgnoreCase) >= 0 || r.Source.IndexOf(kv.Key, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (hit.Key != null) { r.Source = hit.Key; r.SourcePath = hit.Value; }
                }
                list.Add(r);
                if (list.Count >= MaxRules) break;
            }
            MarkConflicts(list);
            return list;
        }

        private static string Cap(string s, int n) => s.Length > n ? s.Substring(0, n) : s;

        /// <summary>Hai quy tắc cùng đối tượng + thông số + chiều điều kiện nhưng khác số: đánh dấu cả hai để người dùng chọn.</summary>
        public static void MarkConflicts(List<Rule> rules)
        {
            foreach (var r in rules) r.Conflict = null;
            var groups = rules.Where(r => r.Kind == "measure" && r.Value.HasValue)
                .GroupBy(r => TextMatch.Fold(r.Object) + "|" + ParamGroup(r) + "|" + r.Op + "|" + TextMatch.Fold(r.Scope));
            foreach (var g in groups)
            {
                var vals = g.Select(r => ToBase(r.Value.Value, r.Unit)).Distinct().ToList();
                if (vals.Count < 2) continue;
                foreach (var r in g)
                    r.Conflict = "Khác số với: " + string.Join("; ", g.Where(o => o != r).Select(o => Condition(o) + (o.Source.Length > 0 ? " [" + o.Source + "]" : "")));
            }
        }

        /// <summary>
        /// FB-6 P6: quy tắc gửi kèm một tin. Có quy tắc khớp chữ thì gửi các quy tắc đó; câu nhờ vẽ / sửa chung chung ("vẽ mặt bằng
        /// tầng 1") không khớp quy tắc nào thì gửi các quy tắc đo được, others = đối tượng của những quy tắc không gửi.
        /// </summary>
        public static List<Rule> ForMessage(RuleSet set, string message, out List<string> others, int max = MaxRulesPerTurn)
        {
            others = new List<string>();
            var rel = Relevant(set, message, null, max);
            if (rel.Count > 0 || set == null || RequestConflicts.Intent(message) <= 0) return rel;
            var on = set.Rules.Where(r => r.Enabled).ToList();
            rel = on.Where(r => r.Measurable).Take(max).ToList();
            others = on.Except(rel).Select(r => Clean(r.Object)).Where(o => o.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Take(20).ToList();
            return rel;
        }

        /// <summary>
        /// Quy tắc liên quan tới tin nhắn (chỉ gửi những quy tắc này cho Claude): từ của đối tượng / thông số / layer xuất hiện
        /// trong tin hoặc trong các layer đang chọn. Không quy tắc nào liên quan → danh sách rỗng.
        /// </summary>
        public static List<Rule> Relevant(RuleSet set, string message, IEnumerable<string> layers = null, int max = MaxRulesPerTurn)
        {
            if (set == null) return new List<Rule>();
            string msg = " " + TextMatch.Fold(message ?? "") + " ";
            var lay = new HashSet<string>((layers ?? Enumerable.Empty<string>()).Select(TextMatch.Fold), StringComparer.Ordinal);
            var scored = new List<(Rule r, int s)>();
            foreach (var r in set.Rules.Where(x => x.Enabled))
            {
                int s = 0;
                string obj = TextMatch.Fold(r.Object);
                if (obj.Length > 0 && msg.Contains(" " + obj + " ")) s += 5;
                else foreach (var w in obj.Split(' ').Where(w => w.Length >= 3 && !FoldedStopWords.Contains(w))) if (msg.Contains(" " + w + " ")) s += 1;
                foreach (var l in r.Layers) { var fl = TextMatch.Fold(l); if (lay.Contains(fl) || msg.Contains(" " + fl + " ")) s += 4; }
                if (s > 0) scored.Add((r, s));
            }
            return scored.OrderByDescending(x => x.s).Take(max).Select(x => x.r).ToList();
        }

        // so trên chữ CÒN DẤU: "của" là từ thừa nhưng "cửa" là đối tượng (bỏ dấu thì cả hai thành "cua")
        private static readonly HashSet<string> StopWords = new HashSet<string> { "của", "các", "cho", "trong", "với", "phải", "không", "tối", "thiểu", "nhất" };
        // dạng bỏ dấu cho chỗ chỉ có chữ bỏ dấu; không có "cua" (trùng "cửa")
        private static readonly HashSet<string> FoldedStopWords = new HashSet<string>(StopWords.Select(TextMatch.Fold).Where(w => w != "cua"));

        /// <summary>Chữ gửi kèm tin cho Claude (mỗi quy tắc một dòng, kèm nguồn).</summary>
        public static string FormatForClaude(IEnumerable<Rule> rules)
        {
            var sb = new StringBuilder();
            foreach (var r in rules)
            {
                sb.Append("- ").Append(Clean(Describe(r)));
                if (r.Undecided) sb.Append(" [hai bộ quy tắc trái nhau, người dùng chưa chọn: hỏi bằng ask_user trước khi vẽ thứ này]");
                if (r.Kind == "note") sb.Append(" [ghi chú, cần phán đoán]");
                if (r.Source.Length > 0) sb.Append(" [nguồn: ").Append(Clean(r.Source)).Append(']');
                string st = Clean(r.SourceText);
                if (r.Kind == "note" && st.Length > 0) sb.Append(" — ").Append(st.Length > 200 ? st.Substring(0, 200) + "…" : st);
                sb.Append('\n');
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>
        /// Gợi ý layer cho đối tượng của quy tắc (khớp layer): điểm theo từ chung sau khi bỏ dấu, viết tắt (từ điển) và bảng
        /// layer chuẩn (tên layer → ý nghĩa). Trả về tối đa 3 layer, tốt nhất trước; rỗng = không đoán được.
        /// FB-3 Q2: layer của bảng chuẩn (skill + bản vẽ gốc) cũng được gợi ý dù bản vẽ chưa có (CAD tạo theo chuẩn khi vẽ);
        /// layer vừa có trong chuẩn vừa có trong bản vẽ được cộng điểm.
        /// </summary>
        public static List<string> SuggestLayers(string obj, IEnumerable<string> drawingLayers, IDictionary<string, string> layerMeanings = null, Abbreviations ab = null)
        {
            var words = new HashSet<string>((obj ?? "").ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormC)
                .Split(new[] { ' ', ',', ';', '/', '(', ')' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(w => !StopWords.Contains(w)).Select(w => TextMatch.Fold(w)).Where(w => w.Length >= 2));
            if (ab != null) foreach (var v in ab.Expand(obj)) foreach (var w in v.Folded.Split(' ')) if (w.Length >= 2) words.Add(w);
            foreach (var kv in Synonyms) if (words.Contains(kv.Key)) foreach (var w in kv.Value) words.Add(w);
            var res = new List<(string l, double s)>();
            var inDrawing = new HashSet<string>(drawingLayers ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            var candidates = inDrawing.Concat((layerMeanings?.Keys ?? Enumerable.Empty<string>()).Where(k => !inDrawing.Contains(k))).ToList();
            foreach (var l in candidates)
            {
                string fl = TextMatch.Fold(l.Replace('_', ' ').Replace('-', ' '));
                var lw = fl.Split(' ').Where(w => w.Length > 0).ToList();
                double s = 0;
                foreach (var w in lw) if (words.Contains(w)) s += w.Length >= 4 ? 2 : 1;
                // tên dính liền ("HANHLANG", "TUONG") hoặc chứa từ dài
                string joined = fl.Replace(" ", "");
                foreach (var w in words.Where(w => w.Length >= 4)) if (joined.Contains(w) && !lw.Contains(w)) s += 1.5;
                if (layerMeanings != null && layerMeanings.TryGetValue(l, out var meaning))
                    foreach (var w in TextMatch.Fold(meaning ?? "").Split(' ')) if (words.Contains(w) && w.Length >= 3) s += 1;
                if (s > 0 && layerMeanings != null && layerMeanings.ContainsKey(l) && inDrawing.Contains(l)) s += 0.5;
                if (s > 0) res.Add((l, s));
            }
            return res.OrderByDescending(x => x.s).ThenBy(x => x.l.Length).Take(3).Select(x => x.l).ToList();
        }

        /// <summary>Từ hay gặp trong tên layer (tiếng Anh / viết tắt kiểu AIA) cho đối tượng tiếng Việt.</summary>
        private static readonly Dictionary<string, string[]> Synonyms = new Dictionary<string, string[]>
        {
            ["tuong"] = new[] { "wall", "walls", "tuong" },
            ["hanh"] = new[] { "corridor", "hl", "wall", "tuong" },
            ["cua"] = new[] { "door", "doors", "cua" },
            ["thang"] = new[] { "stair", "stairs", "thang" },
            ["cau"] = new[] { "stair", "stairs" },
            ["chu"] = new[] { "text", "anno", "txt" },
            ["kich"] = new[] { "dim", "dims" },
            ["cot"] = new[] { "column", "col", "cot" },
            ["dam"] = new[] { "beam", "dam" },
            ["phong"] = new[] { "room", "area", "phong" },
        };
    }
}
