using System;
using System.Collections.Generic;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// FB-19: mọi bộ quy tắc của dự án cùng bật. Gộp các bộ đang bật thành một bộ ảo cho phần vẽ / kiểm dùng; hai bộ trái nhau cho cùng
    /// một thứ thì theo bộ người dùng đã chọn, chưa chọn thì đánh dấu để hỏi.
    /// </summary>
    public static class RuleGroup
    {
        /// <summary>Mã của bộ gộp (dùng cho những gì lưu theo đoạn chat).</summary>
        public const string MergedId = "tat-ca";

        /// <summary>".doc" = lấy từ tài liệu, ".dwg" = lấy từ bản vẽ; bộ có cả hai nguồn mang cả hai nhãn; quy tắc gõ tay thì không nhãn.</summary>
        public static List<string> Tags(RuleSet s)
        {
            bool dwg = s.Origin == "dwg", doc = s.Origin == "doc";
            foreach (var r in s.Rules)
            {
                string from = r.SourcePath ?? r.Source ?? "";
                if (from.Length == 0) continue;
                if (IsDrawing(from)) dwg = true; else doc = true;
            }
            var l = new List<string>();
            if (doc) l.Add(".doc");
            if (dwg) l.Add(".dwg");
            return l;
        }

        private static bool IsDrawing(string source) => new[] { ".dwg", ".dxf", ".dwt" }.Any(x => source.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0);

        /// <summary>"PCCC .doc"</summary>
        public static string Label(RuleSet s) => string.Join(" ", new[] { s.Name }.Concat(Tags(s)));

        /// <summary>Hai bộ quy định trái nhau cho cùng đối tượng + thông số + phạm vi.</summary>
        public sealed class Clash
        {
            public string Key, Object, Param, Scope;
            public readonly List<(RuleSet set, List<Rule> rules)> Sides = new List<(RuleSet, List<Rule>)>();
        }

        /// <summary>
        /// Chỉ tính là trái khi không có giá trị nào thỏa cả hai (= 200 và = 220; ≥ 1,4 m và ≤ 1,2 m). ≥ 1,2 m với ≥ 1,4 m thì giữ cả hai, làm
        /// theo số chặt hơn là đủ.
        /// </summary>
        public static List<Clash> Clashes(IEnumerable<RuleSet> sets)
        {
            var res = new List<Clash>();
            var all = sets.SelectMany(s => s.Rules.Where(r => r.Enabled && r.Kind == "measure" && r.Value.HasValue).Select(r => (s, r)));
            foreach (var g in all.GroupBy(x => KeyOf(x.r)))
            {
                var sides = g.GroupBy(x => x.s.Id).Select(x => (set: x.First().s, rules: x.Select(y => y.r).ToList())).ToList();
                bool clash = false;
                for (int i = 0; i < sides.Count && !clash; i++)
                    for (int j = i + 1; j < sides.Count && !clash; j++)
                        clash = sides[i].rules.Any(a => sides[j].rules.Any(b => !Compatible(a, b)));
                if (!clash) continue;
                var first = g.First().r;
                var c = new Clash { Key = g.Key, Object = first.Object, Param = first.Param, Scope = first.Scope };
                c.Sides.AddRange(sides);
                res.Add(c);
            }
            return res;
        }

        public static string KeyOf(Rule r) => TextMatch.Fold(r.Object) + "|" + RuleLogic.ParamGroup(r) + "|" + TextMatch.Fold(r.Scope);

        private static bool Compatible(Rule a, Rule b)
        {
            var x = Range(a); var y = Range(b);
            return Math.Max(x.lo, y.lo) <= Math.Min(x.hi, y.hi) + 1e-6;
        }

        private static (double lo, double hi) Range(Rule r)
        {
            double v = RuleLogic.ToBase(r.Value.Value, r.Unit);
            switch (r.Op)
            {
                case ">=": return (v, double.MaxValue);
                case "<=": return (double.MinValue, v);
                case "between": return (v, RuleLogic.ToBase(r.Value2 ?? r.Value.Value, r.Unit));
                default: return (v, v);
            }
        }

        /// <param name="choices">chỗ trái nhau (Clash.Key) → mã bộ người dùng chọn theo.</param>
        /// <returns>null khi không có bộ nào.</returns>
        public static RuleSet Merge(IList<RuleSet> sets, IDictionary<string, string> choices)
        {
            if (sets.Count == 0) return null;
            var drop = new HashSet<Rule>();
            var open = new HashSet<Rule>();
            foreach (var c in Clashes(sets))
            {
                string pick = null;
                bool chosen = choices != null && choices.TryGetValue(c.Key, out pick) && c.Sides.Any(s => s.set.Id == pick);
                foreach (var s in c.Sides)
                    foreach (var r in s.rules)
                        if (!chosen) open.Add(r); else if (s.set.Id != pick) drop.Add(r);
            }
            var m = new RuleSet { Id = MergedId, Name = string.Join(" + ", sets.Select(Label)) };
            foreach (var s in sets)
            {
                foreach (var r in s.Rules.Where(x => !drop.Contains(x)))
                {
                    var copy = r.Clone();
                    copy.Undecided = open.Contains(r);
                    // nhiều bộ: mọi chỗ hiện nguồn đều nói rõ của bộ nào
                    if (sets.Count > 1) copy.Source = (r.Source.Length > 0 ? r.Source + " · " : "") + "bộ " + Label(s);
                    m.Rules.Add(copy);
                }
                foreach (var o in s.Objects)
                {
                    var have = ObjectMatch.MapOf(o.Object, m.Objects);
                    if (have == null) m.Objects.Add(new ObjectMap { Object = o.Object, Layers = o.Layers.ToList(), Blocks = o.Blocks.ToList(), Shape = o.Shape });
                    else
                    {
                        have.Layers = have.Layers.Concat(o.Layers).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                        have.Blocks = have.Blocks.Concat(o.Blocks).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                        if (have.Shape != o.Shape) have.Shape = "";
                    }
                }
                foreach (var n in s.SeenNames) if (!m.SeenNames.Contains(n)) m.SeenNames.Add(n);
            }
            return m;
        }

        /// <summary>Câu hỏi cho các chỗ trái nhau mà tin này đụng tới; null = không có.</summary>
        public static List<Clash> ToAsk(IList<RuleSet> sets, RuleSet merged, string message)
        {
            if (merged == null || !merged.Rules.Any(r => r.Undecided) || RequestConflicts.Intent(message) <= 0) return new List<Clash>();
            var keys = new HashSet<string>(RuleLogic.ForMessage(merged, message, out _).Where(r => r.Undecided).Select(KeyOf));
            return Clashes(sets).Where(c => keys.Contains(c.Key)).Take(QuestionFlow.MaxQuestions).ToList();
        }

        /// <summary>
        /// "Tự động làm" (FB-24): tự chọn một bên, luôn cùng một kết quả. Bộ lấy từ tài liệu trước bộ chỉ lấy từ bản vẽ; rồi bộ lưu sau cùng;
        /// rồi bộ đứng trước trong danh sách của dự án.
        /// </summary>
        public static (RuleSet set, string why) AutoPick(Clash c)
        {
            bool Doc(RuleSet s) => Tags(s).Contains(".doc");
            var sets = c.Sides.Select(s => s.set).ToList();
            var from = sets.Any(Doc) && !sets.All(Doc) ? sets.Where(Doc).ToList() : sets;
            if (from.Count == 1) return (from[0], "bộ lấy từ tài liệu đứng trên bộ lấy từ bản vẽ");
            var last = from.OrderByDescending(s => s.Updated ?? DateTime.MinValue).First();   // sắp xếp ổn định: bằng nhau thì theo thứ tự danh sách
            return (last, from.All(s => s.Updated == last.Updated) ? "bộ đứng trước trong danh sách" : "bộ lưu sau cùng");
        }

        /// <summary>Lựa chọn của người dùng + phần tự chọn cho các chỗ còn lại; bản mới, không sửa vào lựa chọn đã lưu.</summary>
        public static Dictionary<string, string> WithAuto(IList<RuleSet> sets, IDictionary<string, string> choices)
        {
            var all = choices == null ? new Dictionary<string, string>() : new Dictionary<string, string>(choices);
            foreach (var c in Clashes(sets))
                if (!all.TryGetValue(c.Key, out var id) || c.Sides.All(s => s.set.Id != id)) all[c.Key] = AutoPick(c).set.Id;
            return all;
        }

        public static AutoDecision Decision(Clash c)
        {
            var (set, why) = AutoPick(c);
            string Side(RuleSet s) => Label(s) + " " + string.Join("; ", c.Sides.First(x => x.set == s).rules.Select(RuleLogic.Condition));
            return new AutoDecision
            {
                Key = "clash:" + c.Key, Basis = "rule", Source = Label(set) + ", vì " + why,
                Problem = $"Hai bộ quy tắc trái nhau, {c.Object} · {c.Param}: " + string.Join(" / ", c.Sides.Select(s => Side(s.set))), Choice = "Theo " + Side(set),
            };
        }

        /// <summary>Popup hỏi lần lượt; trả lời là nhãn của bộ (Answer → mã bộ bằng Picked).</summary>
        public static QuestionFlow Questions(List<Clash> clashes)
        {
            var f = new QuestionFlow();
            foreach (var c in clashes)
            {
                var q = new UserQuestion { Text = $"{c.Object} · {c.Param}{(c.Scope.Length > 0 ? " (" + c.Scope + ")" : "")}: theo bộ quy tắc nào?", Why = "hai bộ quy tắc của dự án quy định trái nhau, chưa vẽ gì" };
                foreach (var s in c.Sides.Take(QuestionFlow.MaxOptions))
                    q.Options.Add(new QuestionOption { Label = OptionOf(s.set, c), Detail = string.Join("; ", s.rules.Select(r => RuleLogic.Condition(r) + (r.Source.Length > 0 ? " [" + r.Source + "]" : ""))) });
                f.Items.Add(q);
            }
            return f;
        }

        // hai bộ trùng tên (hai máy tạo): thêm số thứ tự để phân biệt
        private static string OptionOf(RuleSet set, Clash c)
        {
            string label = Label(set);
            int same = c.Sides.TakeWhile(s => s.set != set).Count(s => Label(s.set) == label);
            return "Theo " + label + (same > 0 ? $" ({same + 1})" : "");
        }

        public static string Picked(Clash c, string answer)
        {
            var side = c.Sides.FirstOrDefault(s => OptionOf(s.set, c) == answer);
            return side.set?.Id;
        }
    }
}
