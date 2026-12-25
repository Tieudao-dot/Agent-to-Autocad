using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Bước kiểm trước khi báo xong (FB-15 đợt 1): vi phạm nào do lượt này, vi phạm nào người dùng đã chọn giữ nguyên, vi phạm nào
    /// đang được sửa mà chưa hết; và hình đánh dấu trên bản vẽ. Thuần dữ liệu, không phụ thuộc AutoCAD.
    /// </summary>
    public static class RuleGate
    {
        public const string MarkLayer = "CLAUDECAD-KIEMTRA";
        public const int MaxMarks = 200, MaxKept = 1000, MaxToClaude = 12, MaxFixItems = 60;

        /// <summary>Nhận ra cùng một vi phạm ở lần kiểm sau: cùng quy tắc, cùng đối tượng, cùng số đo (vẽ lại khác đi thì hỏi lại).</summary>
        public static string Key(RuleFinding f) =>
            f.Rule.Id + "|" + RuleLogic.Condition(f.Rule) + "|" + (IsCount(f.Rule) ? "" : f.ReadOnly && f.At != null
                // handle trong nền đổi mỗi lần nạp lại nền: nhận theo chỗ
                ? f.Place + "@" + f.At[0].ToString("0.###", CultureInfo.InvariantCulture) + "," + f.At[1].ToString("0.###", CultureInfo.InvariantCulture)
                : string.Join(",", f.Handles.OrderBy(h => h, StringComparer.OrdinalIgnoreCase))) + "|" + f.Measured.ToString("0.##", CultureInfo.InvariantCulture);

        private static bool IsCount(Rule r) => RuleLogic.ParamKey(r.Param) == "count";

        /// <param name="handles">đối tượng lượt này tạo / sửa.</param>
        /// <param name="layers">layer có đối tượng thêm / sửa / xóa trong lượt (quy tắc đếm: xóa một cửa cũng làm thiếu).</param>
        public static bool FromTurn(RuleFinding f, ICollection<string> handles, ICollection<string> layers) =>
            IsCount(f.Rule)
                ? layers != null && f.Layers.Any(l => layers.Contains(l, StringComparer.OrdinalIgnoreCase))
                : OfTurn(f, handles) || (layers != null && f.Layers.Any(l => layers.Contains(l, StringComparer.OrdinalIgnoreCase)));   // mật độ: thêm / xóa thiết bị trên layer đó

        /// <summary>Đối tượng trong block tính theo chỗ chèn block.</summary>
        private static bool OfTurn(RuleFinding f, ICollection<string> handles) => handles != null && f.Handles.Any(h => handles.Contains(NestedShapes.Top(h), StringComparer.OrdinalIgnoreCase));

        /// <summary>Vi phạm người dùng đã đồng ý sửa mà vẫn còn: cùng quy tắc, đụng đối tượng cũ hoặc đối tượng lượt sửa vừa vẽ lại.</summary>
        public static List<RuleFinding> StillOpen(IEnumerable<RuleFinding> now, List<RuleFinding> targets, ICollection<string> turnHandles)
        {
            if (targets == null || targets.Count == 0) return new List<RuleFinding>();
            return now.Where(f =>
            {
                var same = targets.Where(t => t.Rule.Id == f.Rule.Id).ToList();
                return same.Count > 0 && (IsCount(f.Rule) || same.Any(t => t.Handles.Intersect(f.Handles, StringComparer.OrdinalIgnoreCase).Any())
                    || OfTurn(f, turnHandles));
            }).ToList();
        }

        /// <summary>Phần "rules" kèm vào kết quả verify_drawing: AI biết còn vi phạm trước khi viết câu trả lời.</summary>
        public static Dictionary<string, object> ForClaude(RuleCheckReport rep, string setName, ICollection<string> kept, List<RuleFinding> targets, ICollection<string> turnHandles, bool fixing, bool auto = false)
        {
            var open = rep.Violations.Where(v => kept == null || !kept.Contains(Key(v))).ToList();
            var must = fixing ? StillOpen(open, targets, turnHandles) : new List<RuleFinding>();
            var d = new Dictionary<string, object> { ["set"] = RuleLogic.Clean(setName), ["measured"] = rep.Checked, ["violations_left"] = open.Count(v => !v.ReadOnly), ["in_attached_drawings"] = open.Count(v => v.ReadOnly), ["must_fix"] = must.Count, ["not_checkable"] = rep.Unchecked.Count };
            if (open.Count == 0) return d;
            d["violations"] = (must.Count > 0 ? must : open.OrderBy(v => v.ReadOnly ? 1 : 0).ToList()).Take(MaxToClaude).Select(v => (object)new Dictionary<string, object>
            {
                ["rule"] = RuleLogic.Clean(RuleLogic.Describe(v.Rule)), ["message"] = RuleLogic.Clean(v.Message), ["handles"] = v.Handles.Select(NestedShapes.Top).Distinct().Take(20).Cast<object>().ToList(),
                ["this_turn"] = OfTurn(v, turnHandles), ["read_only"] = v.ReadOnly ? (object)true : null,
            }).ToList();
            d["note"] = must.Count > 0
                ? "The user agreed to fix these: correct them now, then call verify_drawing again."
                : auto
                ? "\"Tự động làm\" is on: fix the ones with this_turn = true yourself now (at most two rounds), then call verify_drawing again. Leave the others: the palette lists what is left for the user, nobody is asked. In your reply say how many are left and why (violations_left = this drawing's own; give in_attached_drawings separately). read_only ones are inside an attached drawing (xref) and cannot be fixed here."
                : "Do NOT fix these yourself and do NOT say the task is finished: say what you drew and that this many rule violations are left (violations_left = this drawing's own; in_attached_drawings = inside xrefs, give that number separately). After your reply the palette asks the user to fix or keep them. read_only ones are inside an attached drawing (xref): they can only be reported.";
            return d;
        }

        /// <summary>Một dòng cho tin nhờ sửa.</summary>
        public static string FixLine(RuleFinding f) =>
            RuleLogic.Clean($"{RuleLogic.Describe(f.Rule)}: {f.Message} (handle {string.Join(", ", f.Handles.Select(NestedShapes.Top).Distinct().Take(20))}{(f.Handles.Any(h => h.Contains(">")) ? "; the object is INSIDE that block insert: changing the block definition changes every insert of it, say so in the step" : "")})");

        // ------------------------------------------------------------------ đánh dấu

        /// <summary>Mây khoanh vùng (polyline kín, mỗi đoạn một cung phồng ra ngoài) + nhãn, theo đơn vị bản vẽ.</summary>
        public sealed class Mark
        {
            public List<double[]> Cloud = new List<double[]>();
            public double Bulge = 0.5;
            public double[] TextAt;
            public double TextHeight;
            public string Text = "";
        }

        public static List<Mark> Marks(IEnumerable<RuleFinding> findings, IEnumerable<VShape> shapes, double mmPerUnit, double? scale)
        {
            var byHandle = new Dictionary<string, VShape>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in shapes) if (s.Handle != null) byHandle[s.Handle] = s;
            double text = 2.5 * (scale ?? 100) / mmPerUnit;
            var res = new List<Mark>();
            foreach (var f in findings)
            {
                if (res.Count >= MaxMarks) break;
                if (f.Layout != null) continue;   // chỉ đánh dấu ở Model
                if (f.ReadOnly) continue;         // trong nền: chỉ liệt kê, không khoanh chỗ không sửa được ở bản vẽ này (FB-34)
                double x0, y0, x1, y1;
                if (f.Gap && f.At != null)
                {
                    // khoảng thông thủy: khoanh quanh chỗ hẹp, không khoanh cả hai bức tường
                    double r = Math.Max(f.Measured / mmPerUnit * 0.75, text);
                    x0 = f.At[0] - r; x1 = f.At[0] + r; y0 = f.At[1] - r; y1 = f.At[1] + r;
                }
                else
                {
                    var on = f.Handles.Select(h => byHandle.TryGetValue(h, out var s) ? s : null).Where(s => s?.Min != null && s.Max != null).ToList();
                    if (on.Count == 0 && f.At == null) continue;   // đếm = 0: không có chỗ nào để khoanh
                    x0 = on.Count > 0 ? on.Min(s => s.Min[0]) : f.At[0]; x1 = on.Count > 0 ? on.Max(s => s.Max[0]) : f.At[0];
                    y0 = on.Count > 0 ? on.Min(s => s.Min[1]) : f.At[1]; y1 = on.Count > 0 ? on.Max(s => s.Max[1]) : f.At[1];
                    x0 -= text; y0 -= text; x1 += text; y1 += text;
                }
                res.Add(new Mark { Cloud = Cloud(x0, y0, x1, y1), TextAt = new[] { x0, y1 + text * 0.8 }, TextHeight = text, Text = Label(f) });
            }
            return res;
        }

        /// <summary>Ngược chiều kim đồng hồ: bulge dương là cung phồng ra ngoài.</summary>
        private static List<double[]> Cloud(double x0, double y0, double x1, double y1)
        {
            double step = 2 * (x1 - x0 + y1 - y0) / 32;
            var p = new List<double[]>();
            void Side(double ax, double ay, double bx, double by)
            {
                int n = Math.Max(2, (int)Math.Round((Math.Abs(bx - ax) + Math.Abs(by - ay)) / step));
                for (int i = 0; i < n; i++) p.Add(new[] { ax + (bx - ax) * i / n, ay + (by - ay) * i / n });
            }
            Side(x0, y0, x1, y0); Side(x1, y0, x1, y1); Side(x1, y1, x0, y1); Side(x0, y1, x0, y0);
            return p;
        }

        public static string Label(RuleFinding f)
        {
            string source = f.Rule.Source ?? "";
            if (source.Length > 50) source = source.Substring(0, 50) + "…";
            return f.Message + (source.Length > 0 ? " · " + source : "");
        }
    }
}
