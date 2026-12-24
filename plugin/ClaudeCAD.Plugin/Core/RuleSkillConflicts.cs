using System;
using System.Collections.Generic;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// FB-3 Q1 (docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md mục 11): bộ quy tắc dự án (lấy từ tài liệu đã duyệt) thắng chuẩn
    /// của skill ở cùng thông số. Thứ tự: bộ quy tắc &gt; skill &gt; chuẩn từ bản vẽ gốc. Phần máy đọc được của skill chỉ có cỡ
    /// chữ trên giấy (bảng "Chữ và kích thước theo tỷ lệ in") và chữ kích thước, nên chỉ so quy tắc "chiều cao chữ":
    /// cỡ của skill trái quy tắc thì thay bằng số của quy tắc (để Tự kiểm không bắt CAD sửa ngược về skill) và ghi một dòng lệch.
    /// </summary>
    public static class RuleSkillConflicts
    {
        public const int MaxConflicts = 10;

        private static bool IsDimText(string obj)
        {
            string f = TextMatch.Fold(obj ?? "");
            return f.Contains("kich thuoc") || f.Contains("dim");
        }

        /// <summary>"Chữ ghi chú" ↔ "Ghi chú", "Chữ tên phòng" ↔ "Tên phòng" (bỏ chữ "chữ", so chứa nhau).</summary>
        internal static bool SameKind(string label, string obj)
        {
            string N(string s) => string.Join(" ", TextMatch.Fold(s ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Where(w => w != "chu"));
            string a = N(label), b = N(obj);
            if (a.Length < 3 || b.Length < 3) return false;
            return a == b || a.Contains(b) || b.Contains(a);
        }

        internal static bool Satisfies(Rule r, double mm) => Ok(r, mm);

        private static bool Ok(Rule r, double mm)
        {
            double v = RuleLogic.ToBase(r.Value.Value, r.Unit), tol = Math.Max(0.01, v * 0.005);
            switch (r.Op)
            {
                case "<=": return mm <= v + tol;
                case "=": return Math.Abs(mm - v) <= tol;
                case "between": return r.Value2.HasValue && mm >= v - tol && mm <= RuleLogic.ToBase(r.Value2.Value, r.Unit) + tol;
                default: return mm >= v - tol;
            }
        }

        /// <summary>Số của quy tắc thay cho cỡ của skill: "=" và "≥" lấy giá trị, "≤" lấy giá trị, "trong khoảng" lấy cận dưới.</summary>
        private static double Target(Rule r) => RuleLogic.ToBase(r.Value.Value, r.Unit);

        private static IEnumerable<Rule> TextRules(IEnumerable<Rule> rules) =>
            (rules ?? Enumerable.Empty<Rule>()).Where(r => r.Enabled && r.Value.HasValue && RuleLogic.ParamKey(r.Param) == "text_height");

        /// <summary>
        /// Chuẩn của lượt sau khi áp bộ quy tắc: bản sao của <paramref name="std"/> với cỡ chữ trái quy tắc được thay bằng số
        /// của quy tắc. <paramref name="conflicts"/> nhận các dòng lệch (tiếng Việt). Không có lệch thì trả nguyên <paramref name="std"/>.
        /// </summary>
        public static DrawingStandard Apply(DrawingStandard std, IEnumerable<Rule> rules, List<string> conflicts = null)
        {
            conflicts = conflicts ?? new List<string>();
            var textRules = TextRules(rules).ToList();
            if (std == null || std.IsEmpty || textRules.Count == 0) return std;
            DrawingStandard copy = null;
            DrawingStandard Copy()
            {
                if (copy != null) return copy;
                copy = new DrawingStandard { DimTextMm = std.DimTextMm, GapMm = std.GapMm, Sheet = std.Sheet };
                foreach (var kv in std.Layers) copy.Layers[kv.Key] = kv.Value;
                copy.Texts.AddRange(std.Texts.Select(t => new TextStandard { Label = t.Label, PaperMm = t.PaperMm }));
                copy.Sources.AddRange(std.Sources);
                return copy;
            }
            string src = std.Sources.Count > 0 ? string.Join(", ", std.Sources) : "skill";
            foreach (var r in textRules)
            {
                string rule = $"\"{r.Object} · {r.Param} {RuleLogic.Condition(r)}\"" + (string.IsNullOrEmpty(r.Source) ? "" : $" ({r.Source})");
                if (IsDimText(r.Object) && std.DimTextMm is double dt)
                {
                    if (!Ok(r, dt))
                    {
                        Copy().DimTextMm = Target(r);
                        if (conflicts.Count < MaxConflicts) conflicts.Add($"Quy tắc {rule} khác {src}: chữ kích thước {RuleLogic.Fmt(dt)} mm trên giấy → theo quy tắc {RuleLogic.Fmt(Target(r))} mm.");
                    }
                    continue;
                }
                for (int i = 0; i < std.Texts.Count; i++)
                {
                    var t = std.Texts[i];
                    if (!SameKind(t.Label, r.Object) || Ok(r, t.PaperMm)) continue;
                    Copy().Texts[i].PaperMm = Target(r);
                    if (conflicts.Count < MaxConflicts) conflicts.Add($"Quy tắc {rule} khác {src}: \"{t.Label}\" {RuleLogic.Fmt(t.PaperMm)} mm trên giấy → theo quy tắc {RuleLogic.Fmt(Target(r))} mm.");
                }
            }
            return copy ?? std;
        }
    }
}
