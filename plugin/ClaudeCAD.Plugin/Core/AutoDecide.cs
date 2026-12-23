using System;
using System.Collections.Generic;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Một việc CAD tự quyết thay vì hỏi, khi đoạn chat đang tick "Tự động làm" (FB-24).</summary>
    public sealed class AutoDecision
    {
        /// <summary>Cùng khóa thì dòng sau thay dòng trước (số đối tượng cộng dồn trong lượt).</summary>
        public string Key = "";
        public string Problem = "", Choice = "";
        /// <summary>rule | base | request | skill | assumption | auto.</summary>
        public string Basis = "assumption";
        public string Source = "";
        public List<string> Handles = new List<string>();

        /// <summary>Không có căn cứ nào nói tới: người dùng cần xem lại trước tiên.</summary>
        public bool Assumed => Basis == "assumption";

        public string BasisText
        {
            get
            {
                string name = Basis == "rule" ? "bộ quy tắc" : Basis == "base" ? "chuẩn bản vẽ gốc" : Basis == "request" ? "nội dung chat / kế hoạch đã duyệt"
                    : Basis == "skill" ? "skill" : Basis == "auto" ? "bỏ qua bước hỏi vì đang bật Tự động làm" : "giả định";
                return Source.Length > 0 ? name + ": " + Source : name;
            }
        }

        public string Line => $"{Problem} → {Choice} ({BasisText})";
    }

    /// <summary>Các việc đã tự quyết của một lượt. Lượt đưa kế hoạch xong chưa vẽ gì nên danh sách đi tiếp sang lượt làm theo kế hoạch.</summary>
    public sealed class AutoDecisions
    {
        public const int Max = 60;
        private readonly object _lock = new object();
        private readonly List<AutoDecision> _items = new List<AutoDecision>();

        private static readonly HashSet<string> Known = new HashSet<string> { "rule", "base", "request", "skill", "assumption", "auto" };

        /// <summary>Tin auto_decision của trợ lý; null = thiếu nội dung.</summary>
        public static AutoDecision Parse(Dictionary<string, object> msg)
        {
            string S(string k, int max)
            {
                string v = msg.TryGetValue(k, out var x) && x is string s ? string.Join(" ", s.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)) : "";
                return v.Length > max ? v.Substring(0, max) + "…" : v;
            }
            var d = new AutoDecision { Key = S("key", 60), Problem = S("problem", 300), Choice = S("choice", 300), Source = S("source", 200), Basis = S("basis", 20) };
            if (d.Key != "bulk") d.Key = "";   // số thứ tự của trợ lý đếm lại từ đầu mỗi lần khởi động: không dùng để thay dòng
            if (d.Problem.Length == 0 || d.Choice.Length == 0) return null;
            if (!Known.Contains(d.Basis)) d.Basis = "assumption";
            if (msg.TryGetValue("handles", out var hv) && hv is List<object> hl) d.Handles = hl.OfType<string>().Take(5000).ToList();
            return d;
        }

        /// <summary>true = thêm dòng mới; false = thay dòng cùng khóa, đã có đúng dòng đó, hoặc danh sách đã đầy.</summary>
        public bool Add(AutoDecision d)
        {
            lock (_lock)
            {
                int at = d.Key.Length > 0 ? _items.FindIndex(x => x.Key == d.Key) : -1;
                if (at >= 0) { _items[at] = d; return false; }
                if (_items.Any(x => x.Line == d.Line) || _items.Count >= Max) return false;
                _items.Add(d);
                return true;
            }
        }

        public void Clear() { lock (_lock) _items.Clear(); }

        /// <summary>Giả định đứng đầu, còn lại theo thứ tự đã quyết.</summary>
        public List<AutoDecision> Report() { lock (_lock) return _items.OrderBy(d => d.Assumed ? 0 : 1).ToList(); }

        public static string Mark(AutoDecision d) => (d.Assumed ? "⚠ Giả định: " : "• ") + d.Line;

        public static string Title(ICollection<AutoDecision> items)
        {
            int n = items.Count(d => d.Assumed);
            return $"CAD đã tự quyết ({items.Count})" + (n > 0 ? $", {n} giả định cần cậu xem lại" : "");
        }

        /// <summary>Dòng ghi vào khung chat và lịch sử.</summary>
        public static string Note(ICollection<AutoDecision> items) => Title(items) + ":\n" + string.Join("\n", items.Select(Mark));

        /// <summary>Đổi trạng thái kể từ tin trước của đoạn chat: true = đang bật, false = vừa tắt (báo một lần), null = không nói gì.</summary>
        public static bool? ForMessage(bool on, bool told) => on ? true : told ? false : (bool?)null;
    }
}
