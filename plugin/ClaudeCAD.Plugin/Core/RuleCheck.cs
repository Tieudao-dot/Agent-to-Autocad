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
    }

    public sealed class RuleCheckReport
    {
        public int Checked;          // số phép đo đã làm
        public int Passed;
        public int Omitted;          // vi phạm quá giới hạn mỗi quy tắc, không liệt kê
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
        public const int MaxSegments = 4000;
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
            var all = (shapes ?? Enumerable.Empty<VShape>()).ToList();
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
                var on = filter == null ? new List<VShape>() : all.Where(filter).ToList();
                if (key == "count") { Count(r, on, where, rep); continue; }   // thiếu hẳn vẫn là vi phạm "phải có ít nhất"
                if (on.Count == 0) { rep.Unchecked.Add(Pair(r, none ? "cậu xác nhận không có trong bản vẽ này" : "không có đối tượng nào trên " + where)); continue; }
                double req = RuleLogic.ToBase(r.Value.Value, r.Unit);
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

        private static void Add(RuleCheckReport rep, Rule r, double measured, string what, IEnumerable<string> handles, double[] at, double step = 1, bool gap = false)
        {
            rep.Checked++;
            double req = RuleLogic.ToBase(r.Value.Value, r.Unit);
            double? req2 = r.Value2.HasValue ? RuleLogic.ToBase(r.Value2.Value, r.Unit) : (double?)null;
            if (Ok(r.Op, measured, req, req2, step)) { rep.Passed++; return; }
            measured = Rounded(measured, req, req2, step);
            if (rep.Violations.Count(v => v.Rule == r) >= MaxFindingsPerRule) { rep.Omitted++; return; }
            var f = new RuleFinding { Rule = r, Measured = measured, At = at, Gap = gap };
            f.Handles.AddRange(handles.Where(h => !string.IsNullOrEmpty(h)));
            f.Message = $"{what} {Show(measured, r.Unit)}, yêu cầu {RuleLogic.Condition(r)}" + ", " + Delta(r, measured, req, req2);
            rep.Violations.Add(f);
        }

        // ------------------------------------------------------------------ (3) đếm

        private static void Count(Rule r, List<VShape> on, string where, RuleCheckReport rep)
        {
            double n = on.Count;
            rep.Checked++;
            double req = r.Value.Value;
            if (Ok(r.Op, n, req, r.Value2)) { rep.Passed++; return; }
            var f = new RuleFinding { Rule = r, Measured = n, At = on.Count > 0 ? Center(on[0]) : null };
            f.Handles.AddRange(on.Take(20).Select(s => s.Handle));
            f.Layers.AddRange(on.Select(s => s.Layer).Concat(r.Layers).Distinct(StringComparer.OrdinalIgnoreCase));
            f.Message = $"Có {n} {r.Object} trên {where}, yêu cầu {RuleLogic.Condition(r)}";
            rep.Violations.Add(f);
        }

        // ------------------------------------------------------------------ (2) chiều cao chữ

        private static void TextHeights(Rule r, List<VShape> on, double req, double mmPerUnit, double? scale, string where, RuleCheckReport rep)
        {
            var texts = on.Where(s => s.Type == "TEXT" && s.TextHeight > 0).ToList();
            if (texts.Count == 0) { rep.Unchecked.Add(Pair(r, "không có chữ trên " + where)); return; }
            if (scale == null) rep.Notes.Add("Chiều cao chữ so theo cỡ trong model (chưa biết tỷ lệ in; đặt ô Tỷ lệ để so theo cỡ in).");
            foreach (var t in texts)
            {
                double h = t.TextHeight * mmPerUnit / (scale ?? 1);
                Add(rep, r, h, "Chữ \"" + Short(t.Text) + "\" cao", new[] { t.Handle }, Center(t), 0.01);   // cỡ chữ in 2,5 mm: làm tròn 1 mm sẽ sai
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
                Add(rep, r, m, Cap(r.Object) + " " + Label(key), new[] { s.Handle }, Center(s));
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
                case "area": return s.Type == "POLY" && s.Closed && s.Pts.Count >= 3 ? Math.Abs(Shoelace(s.Pts)) : s.Type == "CIRCLE" ? Math.PI * s.Radius * s.Radius : (double?)null;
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

        private struct Seg
        {
            public double Ax, Ay, Bx, By;
            public string Handle;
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
                if (s.Type == "LINE") segs.Add(new Seg { Ax = s.Pts[0][0], Ay = s.Pts[0][1], Bx = s.Pts[1][0], By = s.Pts[1][1], Handle = s.Handle });
                else if (s.Type == "POLY")
                {
                    int n = s.Pts.Count;
                    for (int i = 0; i < n - 1 + (s.Closed ? 1 : 0); i++)
                    {
                        if (s.Bulges != null && i < s.Bulges.Count && Math.Abs(s.Bulges[i]) > 1e-9) continue;   // đoạn cong bỏ qua
                        var a = s.Pts[i]; var b = s.Pts[(i + 1) % n];
                        segs.Add(new Seg { Ax = a[0], Ay = a[1], Bx = b[0], By = b[1], Handle = s.Handle });
                    }
                }
            }
            for (int i = 0; i < segs.Count; i++) { var x = segs[i]; x.Ax *= mmPerUnit; x.Ay *= mmPerUnit; x.Bx *= mmPerUnit; x.By *= mmPerUnit; segs[i] = x; }
            segs.RemoveAll(x => Math.Sqrt((x.Bx - x.Ax) * (x.Bx - x.Ax) + (x.By - x.Ay) * (x.By - x.Ay)) < 100);   // đoạn < 10 cm: đầu tường, mép cửa
            if (segs.Count < 2) { rep.Unchecked.Add(Pair(r, "không đủ đường thẳng trên " + where + " để đo khoảng thông thủy")); return; }
            if (segs.Count > MaxSegments) { rep.Unchecked.Add(Pair(r, $"bản vẽ có {segs.Count} đoạn thẳng trên layer (quá {MaxSegments}): chọn vùng hành lang rồi kiểm lại")); return; }

            double minGap = Math.Max(0.35 * req, 300);
            double maxPass = req * 3;
            double minOverlap = Math.Min(1000, 0.5 * req);
            double cosTol = Math.Cos(ParallelDegrees * Math.PI / 180);
            // mỗi đoạn: đối diện gần nhất về mỗi phía (≥ minGap) → một cặp
            var pairs = new Dictionary<(int, int), double>();
            for (int i = 0; i < segs.Count; i++)
            {
                var a = segs[i];
                double ux = a.Bx - a.Ax, uy = a.By - a.Ay, la = Math.Sqrt(ux * ux + uy * uy);
                ux /= la; uy /= la;
                int bestL = -1, bestR = -1; double dL = double.MaxValue, dR = double.MaxValue;
                for (int j = 0; j < segs.Count; j++)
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
                    if (d > 0 && ad < dL) { dL = ad; bestL = j; }
                    if (d < 0 && ad < dR) { dR = ad; bestR = j; }
                }
                foreach (var (j, d) in new[] { (bestL, dL), (bestR, dR) })
                {
                    if (j < 0) continue;
                    var k = i < j ? (i, j) : (j, i);
                    if (!pairs.ContainsKey(k)) pairs[k] = d;
                }
            }
            if (pairs.Count == 0) { rep.Unchecked.Add(Pair(r, "không tìm thấy cặp đường song song đối diện nào (khoảng " + Show(minGap, r.Unit) + " – " + Show(maxPass, r.Unit) + ")")); return; }
            foreach (var kv in pairs.OrderBy(p => p.Value))
            {
                var a = segs[kv.Key.Item1]; var b = segs[kv.Key.Item2];
                var at = new[] { (a.Ax + a.Bx + b.Ax + b.Bx) / 4 / mmPerUnit, (a.Ay + a.By + b.Ay + b.By) / 4 / mmPerUnit };
                Add(rep, r, kv.Value, Cap(r.Object) + " thông thủy", new[] { a.Handle, b.Handle }.Distinct(), at, gap: true);
            }
            rep.Notes.Add("Khoảng thông thủy đo giữa các cặp đường song song đối diện trên " + where +
                          "; phòng / hốc hẹp cùng layer cũng bị đo. Chọn vùng hành lang trước khi kiểm để bớt báo nhầm.");
        }

        // ------------------------------------------------------------------ chữ kết quả

        /// <summary>Tin nhắn kết quả (spec: số đạt / vi phạm / không kiểm được, rồi vi phạm theo quy tắc).</summary>
        public static string Summary(RuleCheckReport rep, string setName, string where)
        {
            var sb = new StringBuilder();
            sb.Append($"📏 Kiểm tra {where} theo \"{setName}\": {rep.Passed} chỗ đạt, {rep.Violations.Count} vi phạm, {rep.Unchecked.Count} quy tắc không kiểm được.");
            if (rep.Omitted > 0) sb.Append($" Còn {rep.Omitted} vi phạm nữa không liệt kê (tối đa {MaxFindingsPerRule} mỗi quy tắc).");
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
