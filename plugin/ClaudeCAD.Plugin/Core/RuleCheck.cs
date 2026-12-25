using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Một vi phạm (hoặc một chỗ đạt) của một quy tắc.</summary>
    public sealed class RuleFinding
    {
        public Rule Rule;
        public readonly List<string> Handles = new List<string>();
        public readonly List<string> Layers = new List<string>();   // quy tắc đếm: layer có đối tượng này
        public double Measured;     // mm / mm² / số
        public string Message;      // "Hành lang rộng 1,2 m < 1,4 m"
        public double[] At;         // để phóng tới
        public bool Gap;            // khoảng thông thủy: At là giữa chỗ hẹp
        public bool ReadOnly;       // mọi đối tượng nằm trong bản vẽ nền: chỉ báo, không sửa
        public string Layout;       // vi phạm trên trang in (null = Model)
        public string Place = "";   // "trong block X"…; đã có trong Message
    }

    public sealed class RuleCheckReport
    {
        public int Checked;          // số phép đo đã làm
        public int Passed;
        public int Omitted;          // vi phạm quá giới hạn mỗi quy tắc, không liệt kê
        public int OmittedInXref;    // phần của Omitted nằm trong bản vẽ nền
        /// <summary>Số vi phạm của chính bản vẽ này / trong bản vẽ nền (không sửa được ở đây), gồm cả phần không liệt kê.</summary>
        public int Own => Violations.Count(v => !v.ReadOnly) + Omitted - OmittedInXref;
        public int InXref => Violations.Count(v => v.ReadOnly) + OmittedInXref;
        public readonly List<RuleFinding> Violations = new List<RuleFinding>();
        public readonly List<KeyValuePair<Rule, string>> Unchecked = new List<KeyValuePair<Rule, string>>();
        public readonly List<string> Notes = new List<string>();
        public bool HasRules;
    }

    /// <summary>
    /// Kiểm bản vẽ theo bộ quy tắc (đợt 4, docs/ke-hoach-tim-kiem-bo-quy-tac.md). Thuần hình học, không phụ thuộc AutoCAD.
    /// Bốn loại phép đo: (1) kích thước một đối tượng (rộng / dài / bán kính / diện tích), (2) chiều cao chữ, (3) đếm đối tượng
    /// trên layer, (4) khoảng thông thủy giữa hai đường song song trên layer (hành lang, vế thang). Quy tắc ghi chú, thiếu
    /// layer hay phép đo khác → "không kiểm được". Kết quả vẫn cần người dùng kiểm lại.
    /// </summary>
    public static class RuleCheck
    {
        /// <summary>FB-23: 8.000 trước đây (so từng cặp); nay chỉ so các đường gần nhau.</summary>
        public const int MaxSegments = 40000;
        public const int MaxFindingsPerRule = 50;
        public const double ParallelDegrees = 2.0;

        private static readonly string[] Passages = { "hanh lang", "loi di", "loi thoat", "duong thoat", "ve thang", "cau thang", "loi ra", "ram doc", "duong di" };

        /// <summary>Đối tượng dạng "lối đi" (đo khoảng giữa hai đường song song), không phải một đối tượng đơn.</summary>
        public static bool IsPassage(Rule r)
        {
            string f = TextMatch.Fold(r.Object);
            return Passages.Any(p => f.Contains(p));
        }

        /// <param name="mmPerUnit">số mm của một đơn vị bản vẽ (INSUNITS: mm = 1, cm = 10, m = 1000).</param>
        /// <param name="maps">bảng khớp đối tượng với layer / block (FB-15 đợt 2).</param>
        /// <param name="absent">đối tượng (đã bỏ dấu) người dùng xác nhận không có trong bản vẽ này.</param>
        /// <param name="scale">mẫu số tỷ lệ in (100 cho 1:100) cho chiều cao chữ; null = coi chữ trong model là cỡ thật.</param>
        public static RuleCheckReport Run(IEnumerable<VShape> shapes, IEnumerable<Rule> rules, double mmPerUnit = 1, double? scale = null, IReadOnlyList<ObjectMap> maps = null, ICollection<string> absent = null)
        {
            var rep = new RuleCheckReport();
            var all = (shapes ?? Enumerable.Empty<VShape>()).Where(s => !s.XrefInsert).ToList();
            var model = all.Where(s => s.Layout == null).ToList();
            foreach (var r in (rules ?? Enumerable.Empty<Rule>()).Where(x => x.Enabled))
            {
                rep.HasRules = true;
                if (r.Kind == "note" || !r.Value.HasValue) { rep.Unchecked.Add(Pair(r, "quy tắc ghi chú, cần người kiểm")); continue; }
                if (r.Undecided) { rep.Unchecked.Add(Pair(r, "bộ quy tắc khác quy định trái, cậu chưa chọn theo bộ nào")); continue; }
                string key = RuleLogic.ParamKey(r.Param);
                if (key == null) { rep.Unchecked.Add(Pair(r, "thông số \"" + r.Param + "\" không đo được trên bản vẽ 2D")); continue; }
                bool none = absent != null && absent.Contains(TextMatch.Fold(r.Object));
                var filter = ObjectMatch.Filter(r, maps);
                if (filter == null && !none) { rep.Unchecked.Add(Pair(r, "chưa xác định đối tượng (chưa biết nằm ở layer / block nào)")); continue; }
                string where = filter == null ? "bản vẽ" : ObjectMatch.Where(r, maps);
                var on = filter == null ? new List<VShape>() : Pick(all, model, filter, key);
                if (key == "count") { Count(r, on, where, rep); continue; }   // thiếu hẳn vẫn là vi phạm "phải có ít nhất"
                if (on.Count == 0) { rep.Unchecked.Add(Pair(r, none ? "cậu xác nhận không có trong bản vẽ này" : "không có đối tượng nào trên " + where)); continue; }
                double req = RuleLogic.ToBase(r.Value.Value, r.Unit);
                string target = RuleLogic.Target(r);
                if (key == "density" || target != null || (key == "gap" && !OnlyLines(on)))
                {
                    List<VShape> to = null;
                    if (target != null)
                    {
                        var tf = ObjectMatch.Filter(r, target, maps);
                        bool no = absent != null && absent.Contains(TextMatch.Fold(target));
                        if (tf == null && !no) { rep.Unchecked.Add(Pair(r, $"chưa xác định \"{target}\" (chưa biết nằm ở layer / block nào)")); continue; }
                        to = tf == null ? new List<VShape>() : Pick(all, model, tf, key == "density" ? "area" : key);
                    }
                    if (key == "density") Density(r, Items(on), to, target, model, req, mmPerUnit, rep);
                    else Distances(r, Items(on), to, target, req, mmPerUnit, rep);
                    continue;
                }
                if ((key == "width" && IsPassage(r)) || key == "gap")
                {
                    if (r.Op != ">=") { rep.Unchecked.Add(Pair(r, "khoảng cách tối đa giữa hai đường: chưa kiểm tự động")); continue; }
                    Gaps(r, on, req, mmPerUnit, where, rep);
                    continue;
                }
                if (key == "text_height") { TextHeights(r, on, req, mmPerUnit, scale, where, rep); continue; }
                Sizes(r, key, on, req, mmPerUnit, where, rep);
            }
            return rep;
        }

        /// <summary>
        /// Đối tượng của quy tắc. Chữ: cả Model lẫn trang in. Đếm: Model, không có thì mới đếm trên trang in (ký hiệu ở bảng chú thích không phải
        /// thiết bị). Còn lại chỉ Model. Block đã là một đối tượng thì các nét bên trong nó không tính thêm lần nữa.
        /// </summary>
        private static List<VShape> Pick(List<VShape> all, List<VShape> model, Func<VShape, bool> filter, string key)
        {
            var on = (key == "text_height" ? all : model).Where(filter).ToList();
            if (key == "count" && on.Count == 0) on = all.Where(s => s.Layout != null).Where(filter).ToList();
            if (key != "width" && key != "length" && key != "count" && key != "gap" && key != "density") return on;
            if (on.All(s => s.Parent == null)) return on;
            var set = new HashSet<VShape>(on);
            bool Inside(VShape s) { for (var p = s.Parent; p != null; p = p.Parent) if (set.Contains(p)) return true; return false; }
            return on.Where(s => !Inside(s)).ToList();
        }

        private static KeyValuePair<Rule, string> Pair(Rule r, string why) => new KeyValuePair<Rule, string>(r, why);

        /// <summary>
        /// So chặt, không dung sai: số đo chỉ làm tròn tới step (1 mm, 1 mm²) để bỏ sai số tính toán. 1 399 với ≥ 1 400 là vi phạm.
        /// Yêu cầu có phần lẻ dưới step (12,5 mm) thì làm tròn 0,01.
        /// </summary>
        public static bool Ok(string op, double measured, double req, double? req2, double step = 1)
        {
            measured = Rounded(measured, req, req2, step);
            double tol = 1e-6 * Math.Max(1, Math.Abs(req) * 1e-6);
            switch (op)
            {
                case ">=": return measured >= req - tol;
                case "<=": return measured <= req + tol;
                case "=": return Math.Abs(measured - req) <= tol;
                case "between": return measured >= req - tol && measured <= (req2 ?? req) + tol;
                default: return true;
            }
        }

        private static double Rounded(double measured, double req, double? req2, double step)
        {
            bool Whole(double x) => Math.Abs(x / step - Math.Round(x / step)) < 1e-6;
            double s = Whole(req) && (req2 == null || Whole(req2.Value)) ? step : 0.01;
            return Math.Round(measured / s, MidpointRounding.AwayFromZero) * s;
        }

        /// <summary>"thiếu 200 mm" / "thừa 0,1 m".</summary>
        private static string Delta(Rule r, double measured, double req, double? req2)
        {
            double d = r.Op == "between" && req2.HasValue && measured > req2 ? measured - req2.Value : measured - req;
            return (d < 0 ? "thiếu " : "thừa ") + Show(Math.Abs(d), r.Unit);
        }

        private static string Show(double baseValue, string unit)
        {
            switch (unit)
            {
                case "m": return RuleLogic.Fmt(Math.Round(baseValue / 1000, 3)) + " m";
                case "cm": return RuleLogic.Fmt(Math.Round(baseValue / 10, 1)) + " cm";
                case "m2": return Math.Abs(baseValue) < 1000 ? RuleLogic.Fmt(baseValue) + " mm2" : RuleLogic.Fmt(baseValue / 1e6) + " m2";
                case "cái": return RuleLogic.Fmt(baseValue);
                default: return RuleLogic.Fmt(Math.Round(baseValue, 1)) + " mm";
            }
        }

        private static void Add(RuleCheckReport rep, Rule r, double measured, string what, IEnumerable<VShape> shapes, double[] at, double step = 1, bool gap = false)
        {
            rep.Checked++;
            double req = RuleLogic.ToBase(r.Value.Value, r.Unit);
            double? req2 = r.Value2.HasValue ? RuleLogic.ToBase(r.Value2.Value, r.Unit) : (double?)null;
            if (Ok(r.Op, measured, req, req2, step)) { rep.Passed++; return; }
            measured = Rounded(measured, req, req2, step);
            // hai mức riêng: nền nhiều lỗi không được đẩy lỗi của bản vẽ ra khỏi danh sách
            var on = shapes.ToList();
            bool xref = on.Count > 0 && on.All(s => s.ReadOnly);
            if (rep.Violations.Count(v => v.Rule == r && v.ReadOnly == xref) >= MaxFindingsPerRule) { rep.Omitted++; if (xref) rep.OmittedInXref++; return; }
            var f = new RuleFinding { Rule = r, Measured = measured, At = at, Gap = gap };
            f.Message = $"{what} {Show(measured, r.Unit)}, yêu cầu {RuleLogic.Condition(r)}" + ", " + Delta(r, measured, req, req2);
            Locate(f, on);
            rep.Violations.Add(f);
        }

        /// <summary>Handle, nơi chốn ("trong block X", "trong nền KT.dwg", "trên layout A1"), chỉ báo hay sửa được.</summary>
        private static void Locate(RuleFinding f, List<VShape> on)
        {
            f.Handles.AddRange(on.Select(s => s.Handle).Where(h => !string.IsNullOrEmpty(h)).Distinct());
            f.ReadOnly = on.Count > 0 && on.All(s => s.ReadOnly);
            f.Layout = on.FirstOrDefault()?.Layout;
            var places = on.Select(s => string.Join(", ", new[] { s.Place, s.Layout == null ? null : "trên layout " + s.Layout }.Where(x => !string.IsNullOrEmpty(x)))).Where(x => x.Length > 0).Distinct().ToList();
            f.Place = string.Join("; ", places.Take(2));
            if (f.Place.Length > 0) f.Message += " (" + f.Place + ")";
        }

        // ------------------------------------------------------------------ (3) đếm

        private static void Count(Rule r, List<VShape> on, string where, RuleCheckReport rep)
        {
            double n = on.Count;
            rep.Checked++;
            double req = r.Value.Value;
            if (Ok(r.Op, n, req, r.Value2)) { rep.Passed++; return; }
            var f = new RuleFinding { Rule = r, Measured = n, At = on.Count > 0 ? Center(on[0]) : null };
            f.Layers.AddRange(on.Select(s => s.Layer).Concat(r.Layers).Distinct(StringComparer.OrdinalIgnoreCase));
            f.Message = $"Có {n} {r.Object} trên {where}, yêu cầu {RuleLogic.Condition(r)}";
            f.Handles.AddRange(on.Take(20).Select(s => s.Handle));
            f.Layout = on.FirstOrDefault()?.Layout;
            rep.Violations.Add(f);
        }

        // ------------------------------------------------------------------ (2) chiều cao chữ

        private static void TextHeights(Rule r, List<VShape> on, double req, double mmPerUnit, double? scale, string where, RuleCheckReport rep)
        {
            var texts = on.Where(s => s.Type == "TEXT" && s.TextHeight > 0).ToList();
            if (texts.Count == 0) { rep.Unchecked.Add(Pair(r, "không có chữ trên " + where)); return; }
            if (scale == null && texts.Any(t => t.Layout == null)) rep.Notes.Add("Chiều cao chữ so theo cỡ trong model (chưa biết tỷ lệ in; đặt ô Tỷ lệ để so theo cỡ in).");
            foreach (var t in texts)
            {
                double h = t.PaperMm.HasValue ? t.TextHeight * t.PaperMm.Value : t.TextHeight * mmPerUnit / (scale ?? 1);   // chữ trên trang in đã là cỡ in
                Add(rep, r, h, "Chữ \"" + Short(t.Text) + "\" cao", new[] { t }, Center(t), 0.01);   // cỡ chữ in 2,5 mm: làm tròn 1 mm sẽ sai
            }
        }

        private static string Short(string s)
        {
            s = (s ?? "").Replace('\n', ' ').Trim();
            return s.Length > 20 ? s.Substring(0, 20) + "…" : s;
        }

        // ------------------------------------------------------------------ (1) kích thước một đối tượng

        private static void Sizes(Rule r, string key, List<VShape> on, double req, double mmPerUnit, string where, RuleCheckReport rep)
        {
            int measured = 0;
            foreach (var s in on)
            {
                double? v = Measure(s, key);
                if (v == null) continue;
                measured++;
                double m = key == "area" ? v.Value * mmPerUnit * mmPerUnit : v.Value * mmPerUnit;
                Add(rep, r, m, Cap(r.Object) + " " + Label(key), new[] { s }, Center(s));
            }
            if (measured == 0) rep.Unchecked.Add(Pair(r, "đối tượng trên " + where + " không có dạng đo được " + Label(key)));
        }

        private static string Cap(string s) => string.IsNullOrEmpty(s) ? "Đối tượng" : char.ToUpper(s[0]) + s.Substring(1);

        private static string Label(string key)
        {
            switch (key)
            {
                case "width": return "rộng";
                case "length": return "dài";
                case "radius": return "bán kính";
                case "diameter": return "đường kính";
                case "area": return "diện tích";
                default: return key;
            }
        }

        /// <summary>Số đo một đối tượng theo đơn vị bản vẽ (diện tích: đơn vị²); null = không đo được loại này.</summary>
        public static double? Measure(VShape s, string key)
        {
            double dx = s.Min != null && s.Max != null ? s.Max[0] - s.Min[0] : 0, dy = s.Min != null && s.Max != null ? s.Max[1] - s.Min[1] : 0;
            switch (key)
            {
                case "width":
                    // một nét LINE không có "chiều rộng" (dùng "chiều dài"); polyline kín: bề rộng nhỏ nhất của bao lồi (xoay vẫn đúng)
                    if (s.Type == "POLY" && s.Closed && s.Pts.Count >= 3) return MinWidth(s.Pts);
                    if (s.Type == "CIRCLE") return 2 * s.Radius;
                    if (s.Type == "OTHER" && s.Insert != null && s.Min != null) return Math.Max(dx, dy);   // block (cửa: cánh + cung mở)
                    return null;
                case "length":
                    if (s.Type == "LINE") return Len(s.Pts[0], s.Pts[1]);
                    if (s.Type == "POLY") return PolyLength(s);
                    if (s.Type == "OTHER" && s.Min != null) return Math.Max(dx, dy);
                    return null;
                case "radius": return s.Type == "CIRCLE" || s.Type == "ARC" ? s.Radius : (double?)null;
                case "diameter": return s.Type == "CIRCLE" || s.Type == "ARC" ? 2 * s.Radius : (double?)null;
                case "area": return IsRing(s) ? Area(s) : s.Type == "CIRCLE" ? Math.PI * s.Radius * s.Radius : (double?)null;
                default: return null;
            }
        }

        /// <summary>
        /// Bề rộng nhỏ nhất của bao lồi (khoảng cách nhỏ nhất giữa hai đường song song kẹp hình): chữ nhật xoay vẫn ra cạnh ngắn.
        /// Hình chữ L ra bề rộng của bao lồi (gần đúng).
        /// </summary>
        public static double MinWidth(List<double[]> pts)
        {
            var hull = Hull(pts);
            if (hull.Count < 3) return 0;
            double best = double.MaxValue;
            for (int i = 0; i < hull.Count; i++)
            {
                var a = hull[i]; var b = hull[(i + 1) % hull.Count];
                double ux = b[0] - a[0], uy = b[1] - a[1], l = Math.Sqrt(ux * ux + uy * uy);
                if (l < 1e-12) continue;
                double far = 0;
                foreach (var p in hull) far = Math.Max(far, Math.Abs(ux * (p[1] - a[1]) - uy * (p[0] - a[0])) / l);
                best = Math.Min(best, far);
            }
            return best == double.MaxValue ? 0 : best;
        }

        private static List<double[]> Hull(List<double[]> pts)
        {
            var p = pts.Distinct(new PtEq()).OrderBy(x => x[0]).ThenBy(x => x[1]).ToList();
            if (p.Count < 3) return p;
            double Cross(double[] o, double[] a, double[] b) => (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0]);
            var h = new List<double[]>();
            foreach (var x in p) { while (h.Count >= 2 && Cross(h[h.Count - 2], h[h.Count - 1], x) <= 0) h.RemoveAt(h.Count - 1); h.Add(x); }
            int lower = h.Count + 1;
            for (int i = p.Count - 2; i >= 0; i--) { var x = p[i]; while (h.Count >= lower && Cross(h[h.Count - 2], h[h.Count - 1], x) <= 0) h.RemoveAt(h.Count - 1); h.Add(x); }
            h.RemoveAt(h.Count - 1);
            return h;
        }

        private sealed class PtEq : IEqualityComparer<double[]>
        {
            public bool Equals(double[] a, double[] b) => Math.Abs(a[0] - b[0]) < 1e-9 && Math.Abs(a[1] - b[1]) < 1e-9;
            public int GetHashCode(double[] a) => Math.Round(a[0], 6).GetHashCode() ^ Math.Round(a[1], 6).GetHashCode();
        }

        private static double Len(double[] a, double[] b) => Math.Sqrt((b[0] - a[0]) * (b[0] - a[0]) + (b[1] - a[1]) * (b[1] - a[1]));

        private static double PolyLength(VShape s)
        {
            double L = 0;
            for (int i = 0; i + 1 < s.Pts.Count; i++) L += Len(s.Pts[i], s.Pts[i + 1]);
            if (s.Closed && s.Pts.Count > 2) L += Len(s.Pts[s.Pts.Count - 1], s.Pts[0]);
            return L;
        }

        private static double Shoelace(List<double[]> p)
        {
            double a = 0;
            for (int i = 0; i < p.Count; i++) { var u = p[i]; var v = p[(i + 1) % p.Count]; a += u[0] * v[1] - v[0] * u[1]; }
            return a / 2;
        }

        private static double[] Center(VShape s)
        {
            if (s.Min != null && s.Max != null) return new[] { (s.Min[0] + s.Max[0]) / 2, (s.Min[1] + s.Max[1]) / 2 };
            if (s.Insert != null) return s.Insert;
            if (s.Center != null) return s.Center;
            return s.Pts.Count > 0 ? s.Pts[0] : null;
        }

        // ------------------------------------------------------------------ (4) khoảng thông thủy giữa hai đường song song

        internal struct Seg
        {
            public double Ax, Ay, Bx, By;
            public VShape Of;
        }

        /// <summary>
        /// Lối đi (hành lang, vế thang…): mọi cặp đoạn thẳng song song trên layer, đối diện nhau (không có đoạn song song khác
        /// chen giữa), chồng lên nhau đủ dài. Khoảng cách dưới ngưỡng tường (≥ 35 % yêu cầu, ≥ 300 mm) mới tính, để hai mặt của
        /// cùng một bức tường không bị báo.
        /// </summary>
        private static void Gaps(Rule r, List<VShape> on, double req, double mmPerUnit, string where, RuleCheckReport rep)
        {
            var segs = new List<Seg>();
            foreach (var s in on)
            {
                if (s.Type == "LINE") segs.Add(new Seg { Ax = s.Pts[0][0], Ay = s.Pts[0][1], Bx = s.Pts[1][0], By = s.Pts[1][1], Of = s });
                else if (s.Type == "POLY")
                {
                    int n = s.Pts.Count;
                    for (int i = 0; i < n - 1 + (s.Closed ? 1 : 0); i++)
                    {
                        if (s.Bulges != null && i < s.Bulges.Count && Math.Abs(s.Bulges[i]) > 1e-9) continue;   // đoạn cong bỏ qua
                        var a = s.Pts[i]; var b = s.Pts[(i + 1) % n];
                        segs.Add(new Seg { Ax = a[0], Ay = a[1], Bx = b[0], By = b[1], Of = s });
                    }
                }
            }
            for (int i = 0; i < segs.Count; i++) { var x = segs[i]; x.Ax *= mmPerUnit; x.Ay *= mmPerUnit; x.Bx *= mmPerUnit; x.By *= mmPerUnit; segs[i] = x; }
            segs.RemoveAll(x => Math.Sqrt((x.Bx - x.Ax) * (x.Bx - x.Ax) + (x.By - x.Ay) * (x.By - x.Ay)) < 100);   // đoạn < 10 cm: đầu tường, mép cửa
            if (segs.Count < 2) { rep.Unchecked.Add(Pair(r, "không đủ đường thẳng trên " + where + " để đo khoảng thông thủy")); return; }
            // quá nhiều đoạn: bỏ nền trước, rồi tới phần trong block, để phần vẽ trực tiếp vẫn được kiểm
            if (segs.Count > MaxSegments && segs.RemoveAll(x => x.Of.ReadOnly) > 0) rep.Notes.Add($"Quá nhiều đường trên {where}: chưa đo {r.Object} trong bản vẽ nền.");
            if (segs.Count > MaxSegments && segs.RemoveAll(x => x.Of.Parent != null) > 0) rep.Notes.Add($"Quá nhiều đường trên {where}: chưa đo {r.Object} trong block.");
            if (segs.Count > MaxSegments) { rep.Unchecked.Add(Pair(r, $"bản vẽ có {segs.Count} đoạn thẳng trên layer (quá {MaxSegments}): chọn vùng hành lang rồi kiểm lại")); return; }

            double minGap = Math.Max(0.35 * req, 300);
            double maxPass = req * 3;
            double minOverlap = Math.Min(1000, 0.5 * req);
            var pairs = OppositePairs(segs, minGap, maxPass, minOverlap, new SegGrid(segs, maxPass).Near);
            if (pairs.Count == 0) { rep.Unchecked.Add(Pair(r, "không tìm thấy cặp đường song song đối diện nào (khoảng " + Show(minGap, r.Unit) + " – " + Show(maxPass, r.Unit) + ")")); return; }
            foreach (var kv in pairs.OrderBy(p => p.Value))
            {
                var a = segs[kv.Key.Item1]; var b = segs[kv.Key.Item2];
                var at = new[] { (a.Ax + a.Bx + b.Ax + b.Bx) / 4 / mmPerUnit, (a.Ay + a.By + b.Ay + b.By) / 4 / mmPerUnit };
                Add(rep, r, kv.Value, Cap(r.Object) + " thông thủy", new[] { a.Of, b.Of }.Distinct(), at, gap: true);
            }
            rep.Notes.Add("Khoảng thông thủy đo giữa các cặp đường song song đối diện trên " + where +
                          "; phòng / hốc hẹp cùng layer cũng bị đo. Chọn vùng hành lang trước khi kiểm để bớt báo nhầm.");
        }

        /// <summary>Mỗi đoạn: đoạn song song đối diện gần nhất về mỗi phía (từ minGap tới maxPass, chồng lên nhau ≥ minOverlap) → một cặp.</summary>
        /// <param name="near">các đoạn có thể đối diện với đoạn i (thừa được, thiếu thì sai); null = mọi đoạn.</param>
        internal static Dictionary<(int, int), double> OppositePairs(List<Seg> segs, double minGap, double maxPass, double minOverlap, Func<int, IEnumerable<int>> near)
        {
            double cosTol = Math.Cos(ParallelDegrees * Math.PI / 180);
            var pairs = new Dictionary<(int, int), double>();
            for (int i = 0; i < segs.Count; i++)
            {
                var a = segs[i];
                double ux = a.Bx - a.Ax, uy = a.By - a.Ay, la = Math.Sqrt(ux * ux + uy * uy);
                ux /= la; uy /= la;
                int bestL = -1, bestR = -1; double dL = double.MaxValue, dR = double.MaxValue;
                foreach (int j in near == null ? Enumerable.Range(0, segs.Count) : near(i))
                {
                    if (j == i) continue;
                    var b = segs[j];
                    double vx = b.Bx - b.Ax, vy = b.By - b.Ay, lb = Math.Sqrt(vx * vx + vy * vy);
                    if (Math.Abs((ux * vx + uy * vy) / lb) < cosTol) continue;   // không song song
                    // khoảng cách có dấu từ trung điểm b tới đường a
                    double mx = (b.Ax + b.Bx) / 2 - a.Ax, my = (b.Ay + b.By) / 2 - a.Ay;
                    double d = ux * my - uy * mx;
                    double ad = Math.Abs(d);
                    if (ad < minGap || ad > maxPass) continue;
                    // chồng lên nhau theo hướng a
                    double t1 = (b.Ax - a.Ax) * ux + (b.Ay - a.Ay) * uy, t2 = (b.Bx - a.Ax) * ux + (b.By - a.Ay) * uy;
                    double lo = Math.Max(0, Math.Min(t1, t2)), hi = Math.Min(la, Math.Max(t1, t2));
                    if (hi - lo < minOverlap) continue;
                    // bằng nhau: lấy số thứ tự nhỏ, để thứ tự duyệt không đổi kết quả
                    if (d > 0 && (ad < dL || (ad == dL && j < bestL))) { dL = ad; bestL = j; }
                    if (d < 0 && (ad < dR || (ad == dR && j < bestR))) { dR = ad; bestR = j; }
                }
                foreach (var (j, d) in new[] { (bestL, dL), (bestR, dR) })
                {
                    if (j < 0) continue;
                    var k = i < j ? (i, j) : (j, i);
                    if (!pairs.ContainsKey(k)) pairs[k] = d;
                }
            }
            return pairs;
        }

        /// <summary>
        /// Lưới ô vuông tìm các đoạn ở gần nhau (FB-23). Đoạn đối diện luôn có một điểm cách đoạn a không quá maxPass cộng phần nghiêng cho
        /// phép (<see cref="ParallelDegrees"/>) của nửa chiều dài nó, nên chỉ cần xét các ô quanh a trong khoảng đó.
        /// </summary>
        internal sealed class SegGrid
        {
            private const int LongCells = 400;   // đoạn dài hơn chừng này ô (trục, khung bao): luôn xét, không rải vào ô
            private readonly List<Seg> _segs;
            private readonly double _cell, _reach;
            private readonly Dictionary<(long, long), List<int>> _cells = new Dictionary<(long, long), List<int>>();
            private readonly List<int> _long = new List<int>();
            private readonly int[] _seen;

            public SegGrid(List<Seg> segs, double maxPass)
            {
                _segs = segs;
                _cell = Math.Max(maxPass, 1);
                _seen = new int[segs.Count];
                double longest = 0;
                for (int i = 0; i < segs.Count; i++)
                {
                    if (Length(segs[i]) > LongCells * _cell) { _long.Add(i); continue; }
                    longest = Math.Max(longest, Length(segs[i]));
                    foreach (var c in Along(segs[i]))
                    {
                        if (!_cells.TryGetValue(c, out var l)) _cells[c] = l = new List<int>();
                        if (l.Count == 0 || l[l.Count - 1] != i) l.Add(i);
                    }
                }
                _reach = maxPass + longest / 2 * Math.Sin(ParallelDegrees * Math.PI / 180);
            }

            private static double Length(Seg s) => Math.Sqrt((s.Bx - s.Ax) * (s.Bx - s.Ax) + (s.By - s.Ay) * (s.By - s.Ay));

            /// <summary>Ô của các điểm cách nhau nửa ô dọc đoạn: mọi điểm của đoạn cách một điểm lấy mẫu không quá một phần tư ô.</summary>
            private IEnumerable<(long, long)> Along(Seg s)
            {
                int n = Math.Max(1, (int)Math.Ceiling(Length(s) / _cell * 2));
                for (int k = 0; k <= n; k++)
                    yield return ((long)Math.Floor((s.Ax + (s.Bx - s.Ax) * k / n) / _cell), (long)Math.Floor((s.Ay + (s.By - s.Ay) * k / n) / _cell));
            }

            public IEnumerable<int> Near(int i)
            {
                if (Length(_segs[i]) > LongCells * _cell) { for (int j = 0; j < _segs.Count; j++) yield return j; yield break; }
                foreach (int j in _long) yield return j;
                int stamp = i + 1;
                // hai điểm lấy mẫu gần nhất lệch thêm tối đa nửa ô, hai điểm trong ô lệch thêm dưới một ô
                int r = (int)Math.Ceiling(_reach / _cell + 0.5);
                var done = new HashSet<(long, long)>();
                foreach (var (x, y) in Along(_segs[i]))
                    for (long cx = x - r; cx <= x + r; cx++)
                        for (long cy = y - r; cy <= y + r; cy++)
                        {
                            if (!done.Add((cx, cy)) || !_cells.TryGetValue((cx, cy), out var l)) continue;
                            foreach (int j in l) if (_seen[j] != stamp) { _seen[j] = stamp; yield return j; }
                        }
            }
        }

        // ------------------------------------------------------------------ (5) khoảng cách giữa đối tượng

        private static bool IsLine(VShape s) => s.Type == "LINE" || (s.Type == "POLY" && !s.Closed);

        /// <summary>Chỉ có tường / nét (không có block, hình tròn, hình kín): "khoảng cách" là khoảng thông thủy giữa hai đường.</summary>
        private static bool OnlyLines(List<VShape> on) => on.Any(IsLine) && Items(on).Count == 0;

        /// <summary>Thiết bị trong các đối tượng đã khớp: block; không có block thì hình tròn / hình kín. Nhãn chữ, nét rời cùng layer không tính.</summary>
        private static List<VShape> Items(List<VShape> on)
        {
            var blocks = on.Where(s => s.Block != null || (s.Type == "OTHER" && s.Insert != null)).ToList();
            return blocks.Count > 0 ? blocks : on.Where(s => s.Type == "CIRCLE" || (s.Type == "POLY" && s.Closed)).ToList();
        }

        private static double[] Point(VShape s) => s.Block != null || s.Type == "OTHER" ? s.Insert ?? Center(s) : s.Type == "CIRCLE" ? s.Center : Center(s);

        /// <summary>
        /// Khoảng cách thẳng từ mỗi đối tượng tới đối tượng gần nhất: cùng nhóm (đầu báo ↔ đầu báo) hoặc nhóm khác (bình → cửa thoát, đầu phun →
        /// tường). Chưa tính tường chắn, đường đi.
        /// </summary>
        private static void Distances(Rule r, List<VShape> a, List<VShape> to, string target, double req, double mmPerUnit, RuleCheckReport rep)
        {
            string other = target ?? r.Object;
            var lines = new List<(VShape s, double[] p, double[] q)>();
            if (to != null && Items(to).Count == 0)
                foreach (var s in to.Where(IsLine)) { var p = Flatten(s); for (int i = 0; i + 1 < p.Count; i++) lines.Add((s, p[i], p[i + 1])); }
            var b = to == null ? a : Items(to);
            if (a.Count == 0) { rep.Unchecked.Add(Pair(r, $"{r.Object} không phải block, hình tròn hay hình kín nên không có vị trí để đo")); return; }
            if (to == null && a.Count == 1) { rep.Unchecked.Add(Pair(r, $"chỉ có 1 {r.Object}, không có gì để đo khoảng cách")); return; }
            if (b.Count + lines.Count == 0) { rep.Unchecked.Add(Pair(r, $"không có {other} nào trong bản vẽ để đo tới")); return; }
            if ((double)a.Count * (b.Count + lines.Count) > 5e7) { rep.Unchecked.Add(Pair(r, $"quá nhiều đối tượng ({a.Count} × {b.Count + lines.Count}): chọn từng vùng rồi kiểm lại")); return; }
            var pb = b.Select(Point).ToList();
            var done = new HashSet<(VShape, VShape)>();
            foreach (var s in a)
            {
                var p = Point(s);
                VShape near = null; double best = double.MaxValue; double[] at = null;
                for (int i = 0; i < b.Count; i++)
                {
                    if (b[i] == s || pb[i] == null) continue;
                    double d = Len(p, pb[i]);
                    if (d >= best || (to == null && r.Op != ">=" && d * mmPerUnit < 1)) continue;   // hai cái chèn trùng chỗ: không phải hàng xóm
                    best = d; near = b[i]; at = pb[i];
                }
                foreach (var l in lines)
                {
                    var c = Closest(p, l.p, l.q);
                    double d = Len(p, c);
                    if (d < best) { best = d; near = l.s; at = c; }
                }
                if (near == null) continue;
                if (to == null && done.Contains((near, s))) continue;   // hai cái gần nhau nhất: một cặp, báo một lần
                done.Add((s, near));
                Add(rep, r, best * mmPerUnit, $"{Cap(r.Object)} cách {other} gần nhất", new[] { s, near }, new[] { (p[0] + at[0]) / 2, (p[1] + at[1]) / 2 });
            }
            rep.Notes.Add("Khoảng cách giữa đối tượng đo theo đường thẳng (block: điểm chèn), chưa tính tường chắn và đường đi.");
        }

        private static double[] Closest(double[] p, double[] a, double[] b)
        {
            double ux = b[0] - a[0], uy = b[1] - a[1], l = ux * ux + uy * uy;
            double t = l < 1e-18 ? 0 : Math.Max(0, Math.Min(1, ((p[0] - a[0]) * ux + (p[1] - a[1]) * uy) / l));
            return new[] { a[0] + t * ux, a[1] + t * uy };
        }

        // ------------------------------------------------------------------ (6) mật độ theo diện tích

        /// <summary>Thiết bị đặt sát tường, ngoài nét ranh giới một chút, vẫn thuộc phòng đó.</summary>
        private const double WallMm = 300;

        /// <summary>
        /// "1 bình / 50 m²" = diện tích cho mỗi cái ≤ 50 m²: phòng 120 m² cần 3. "Không quá 1 cái / 12 m²" = ≥ 12 m²: phòng 30 m² tối đa 2.
        /// Mỗi phòng (polyline kín) một phép đo.
        /// </summary>
        private static void Density(Rule r, List<VShape> items, List<VShape> to, string zone, List<VShape> model, double req, double mmPerUnit, RuleCheckReport rep)
        {
            if (r.Unit != "m2" || (r.Op != ">=" && r.Op != "<="))
            {
                rep.Unchecked.Add(Pair(r, $"ghi mật độ dưới dạng diện tích cho mỗi cái, ví dụ thông số \"diện tích mỗi cái trong {zone}\" ≤ 50 m2 (ít nhất 1 cái / 50 m²)"));
                return;
            }
            if (items.Count == 0) { rep.Unchecked.Add(Pair(r, $"{r.Object} không phải block, hình tròn hay hình kín nên không đếm theo phòng được")); return; }
            var zones = to.Where(s => IsRing(s) || s.Type == "CIRCLE").Select(s => (s, ring: Flatten(s))).ToList();
            if (zones.Count == 0) { rep.Unchecked.Add(Pair(r, $"thiếu ranh giới {zone} (polyline kín trên layer đã khớp)")); return; }
            var inside = zones.ToDictionary(z => z.s, z => new List<VShape>());
            int outside = 0;
            foreach (var i in items)
            {
                var p = Point(i);
                var hit = zones.Where(z => InBox(z.s, p, 0) && Inside(p, z.ring)).ToList();
                if (hit.Count == 0)
                {
                    var close = zones.Where(z => InBox(z.s, p, WallMm / mmPerUnit)).Select(z => (z.s, d: Edge(p, z.ring))).Where(x => x.d * mmPerUnit <= WallMm).OrderBy(x => x.d).ToList();
                    if (close.Count > 0) inside[close[0].s].Add(i); else outside++;
                }
                foreach (var z in hit) inside[z.s].Add(i);
            }
            var texts = model.Where(s => s.Type == "TEXT" && s.Insert != null && !string.IsNullOrWhiteSpace(s.Text) && s.Text.Any(char.IsLetter)).ToList();
            // FB-34 (chủ dự án chọn 25/12): ranh giới ở nền mà bản vẽ này chưa có thiết bị nào loại đó thì là chuyện của nền, chỉ báo. Đã có ít nhất
            // một cái thì bản vẽ này đang bố trí loại thiết bị đó: phòng thiếu / thừa tính cho nó
            bool placedHere = items.Any(i => !i.ReadOnly);
            foreach (var (s, ring) in zones)
            {
                bool xref = s.ReadOnly && !placedHere;
                double area = Math.Round((s.Type == "CIRCLE" ? Math.PI * s.Radius * s.Radius : Area(s)) * mmPerUnit * mmPerUnit);
                int n = inside[s].Count;
                bool least = r.Op == "<=";
                int need = least ? (int)Math.Ceiling(area / req - 1e-9) : Math.Max(1, (int)Math.Floor(area / req + 1e-9));
                rep.Checked++;
                if (least ? n >= need : n <= need) { rep.Passed++; continue; }
                if (rep.Violations.Count(v => v.Rule == r && v.ReadOnly == xref) >= MaxFindingsPerRule) { rep.Omitted++; if (xref) rep.OmittedInXref++; continue; }
                var name = texts.Where(t => InBox(s, t.Insert, 0) && Inside(t.Insert, ring)).OrderByDescending(t => t.TextHeight).FirstOrDefault();
                var f = new RuleFinding { Rule = r, Measured = n, At = Center(s) };
                f.Message = $"{Cap(zone)}{(name != null ? " \"" + Short(name.Text) + "\"" : "")} {RuleLogic.Fmt(Math.Round(area / 1e6, 2))} m2 có {n} {r.Object}, " + (least ? $"cần ít nhất {need}" : $"tối đa {need}") + $" (1 cái / {RuleLogic.Fmt(r.Value.Value)} m2)";
                Locate(f, new List<VShape> { s });
                f.ReadOnly = xref;
                f.Handles.AddRange(inside[s].Take(20).Select(i => i.Handle));
                f.Layers.AddRange(items.Select(i => i.Layer).Distinct(StringComparer.OrdinalIgnoreCase));
                rep.Violations.Add(f);
            }
            if (outside > 0) rep.Notes.Add($"{outside} {r.Object} nằm ngoài mọi {zone} đã khoanh nên không được đếm.");
        }

        private static bool InBox(VShape s, double[] p, double pad) =>
            s.Min == null || s.Max == null || (p[0] >= s.Min[0] - pad && p[0] <= s.Max[0] + pad && p[1] >= s.Min[1] - pad && p[1] <= s.Max[1] + pad);

        private static bool Inside(double[] p, List<double[]> ring)
        {
            bool on = false;
            for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
                if (ring[i][1] > p[1] != ring[j][1] > p[1] && p[0] < (ring[j][0] - ring[i][0]) * (p[1] - ring[i][1]) / (ring[j][1] - ring[i][1]) + ring[i][0]) on = !on;
            return on;
        }

        private static double Edge(double[] p, List<double[]> ring)
        {
            double best = double.MaxValue;
            for (int i = 0; i < ring.Count; i++) best = Math.Min(best, Len(p, Closest(p, ring[i], ring[(i + 1) % ring.Count])));
            return best;
        }

        /// <summary>Khoanh được một vùng: polyline kín từ 3 đỉnh, hoặc 2 đỉnh nối bằng cung (hình tròn vẽ bằng polyline).</summary>
        private static bool IsRing(VShape s) => s.Type == "POLY" && s.Closed && (s.Pts.Count >= 3 || (s.Pts.Count == 2 && s.Bulges != null && s.Bulges.Any(b => Math.Abs(b) > 1e-9)));

        /// <summary>Diện tích polyline kín, tính cả đoạn cong.</summary>
        private static double Area(VShape s)
        {
            double a = Shoelace(s.Pts);
            if (s.Bulges != null)
                for (int i = 0; i < s.Pts.Count && i < s.Bulges.Count; i++)
                {
                    double b = s.Bulges[i];
                    if (Math.Abs(b) <= 1e-9) continue;
                    double chord = Len(s.Pts[i], s.Pts[(i + 1) % s.Pts.Count]), t = 4 * Math.Atan(b), rad = chord * (1 + b * b) / (4 * b);
                    a += rad * rad * (t - Math.Sin(t)) / 2;   // t và rad cùng dấu với bulge: cung phồng ra thì cộng, lõm vào thì trừ
                }
            return Math.Abs(a);
        }

        /// <summary>Các đỉnh, đoạn cong chia thành 12 đoạn thẳng; hình tròn thành 48 đỉnh.</summary>
        public static List<double[]> Flatten(VShape s)
        {
            var res = new List<double[]>();
            if (s.Type == "CIRCLE")
            {
                for (int i = 0; i < 48; i++) { double t = i * Math.PI / 24; res.Add(new[] { s.Center[0] + s.Radius * Math.Cos(t), s.Center[1] + s.Radius * Math.Sin(t) }); }
                return res;
            }
            for (int i = 0; i < s.Pts.Count; i++)
            {
                var a = s.Pts[i];
                res.Add(a);
                double b = s.Bulges != null && i < s.Bulges.Count ? s.Bulges[i] : 0;
                if (Math.Abs(b) <= 1e-9 || (i == s.Pts.Count - 1 && !s.Closed)) continue;
                var c = s.Pts[(i + 1) % s.Pts.Count];
                // tâm: từ trung điểm dây cung, lệch sang trái (bulge dương) một đoạn (1 - b²) / (4b) × dây
                double dx = c[0] - a[0], dy = c[1] - a[1], k = (1 - b * b) / (4 * b);
                double cx = (a[0] + c[0]) / 2 - dy * k, cy = (a[1] + c[1]) / 2 + dx * k, sweep = 4 * Math.Atan(b);
                double vx = a[0] - cx, vy = a[1] - cy;
                for (int j = 1; j < 12; j++) { double t = sweep * j / 12, cs = Math.Cos(t), sn = Math.Sin(t); res.Add(new[] { cx + vx * cs - vy * sn, cy + vx * sn + vy * cs }); }
            }
            return res;
        }

        // ------------------------------------------------------------------ chữ kết quả

        /// <summary>Tin nhắn kết quả (spec: số đạt / vi phạm / không kiểm được, rồi vi phạm theo quy tắc).</summary>
        /// <summary>"12 vi phạm của bản vẽ, 222 trong bản vẽ nền"; không có nền thì "12 vi phạm".</summary>
        public static string Tally(int own, int xref) => xref == 0 ? own + " vi phạm" : $"{own} vi phạm của bản vẽ, {xref} trong bản vẽ nền";

        /// <summary>Cho tiêu đề: "12 vi phạm quy tắc (thêm 222 trong bản vẽ nền)".</summary>
        public static string Title(ICollection<RuleFinding> items)
        {
            int xref = items.Count(f => f.ReadOnly), own = items.Count - xref;
            return xref == 0 ? own + " vi phạm quy tắc" : own == 0 ? xref + " vi phạm quy tắc trong bản vẽ nền" : $"{own} vi phạm quy tắc (thêm {xref} trong bản vẽ nền)";
        }

        public static string Summary(RuleCheckReport rep, string setName, string where)
        {
            var sb = new StringBuilder();
            sb.Append($"📏 Kiểm tra {where} theo \"{setName}\": {rep.Passed} chỗ đạt, {Tally(rep.Own, rep.InXref)}, {rep.Unchecked.Count} quy tắc không kiểm được.");
            if (rep.Omitted > 0) sb.Append($" Trong đó {rep.Omitted} vi phạm không liệt kê (tối đa {MaxFindingsPerRule} mỗi quy tắc cho bản vẽ, {MaxFindingsPerRule} cho nền).");
            if (!rep.HasRules) return "📏 Bộ quy tắc \"" + setName + "\" chưa có quy tắc nào đang bật.";
            foreach (var g in rep.Violations.GroupBy(v => v.Rule))
            {
                sb.Append("\n\n• ").Append(RuleLogic.Describe(g.Key));
                if (g.Key.Source.Length > 0) sb.Append(" [").Append(g.Key.Source).Append(']');
                foreach (var v in g.Take(10)) sb.Append("\n   – ").Append(v.Message);
                if (g.Count() > 10) sb.Append($"\n   – … và {g.Count() - 10} chỗ khác");
            }
            if (rep.Unchecked.Count > 0)
            {
                sb.Append("\n\nKhông kiểm được:");
                foreach (var u in rep.Unchecked.Take(15)) sb.Append("\n   – ").Append(RuleLogic.Describe(u.Key)).Append(": ").Append(u.Value);
            }
            foreach (var n in rep.Notes.Distinct()) sb.Append("\n\n").Append(n);
            sb.Append("\n\nKết quả do máy đo, cậu vẫn cần kiểm lại.");
            return sb.ToString();
        }
    }
}
