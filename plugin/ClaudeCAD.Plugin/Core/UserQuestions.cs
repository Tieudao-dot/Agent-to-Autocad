using System;
using System.Collections.Generic;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    public sealed class QuestionOption { public string Label = ""; public string Detail = ""; }

    /// <summary>Một câu CAD cần người dùng trả lời mới làm tiếp được.</summary>
    public sealed class UserQuestion
    {
        public string Text = "";
        /// <summary>Vì sao phải dừng để hỏi.</summary>
        public string Why = "";
        /// <summary>Lựa chọn; cái đầu là đề xuất.</summary>
        public readonly List<QuestionOption> Options = new List<QuestionOption>();
        public List<string> Handles = new List<string>();
        public string Answer;
    }

    /// <summary>Các câu của một lần hỏi (FB-10): hiện lần lượt từng câu, trả lời xong câu cuối mới gửi đi một tin.</summary>
    public sealed class QuestionFlow
    {
        public const int MaxQuestions = 8, MaxOptions = 4;

        public readonly List<UserQuestion> Items = new List<UserQuestion>();
        /// <summary>Giải thích chung cho các câu (Markdown: bảng so sánh, danh sách); hiện ở phần trên popup.</summary>
        public string Context = "";
        public int Index { get; private set; }
        public bool Done => Items.Count == 0 || Index >= Items.Count;
        public UserQuestion Current => Done ? null : Items[Index];
        /// <summary>"Câu 2/4"; một câu thì để trống.</summary>
        public string Counter => Items.Count > 1 && !Done ? $"Câu {Index + 1}/{Items.Count}" : "";

        /// <summary>Trả lời câu đang hiện. false = câu trả lời trống, chưa nhận.</summary>
        public bool Answer(string text)
        {
            text = (text ?? "").Trim();
            if (Done || text.Length == 0) return false;
            Items[Index++].Answer = text;
            return true;
        }

        public bool Back()
        {
            if (Index == 0) return false;
            Index--;
            return true;
        }

        /// <summary>Tin gửi cho CAD: mỗi câu một dòng "câu hỏi → trả lời".</summary>
        public string Message() => string.Join("\n", Items.Where(q => q.Answer != null).Select(q => (Items.Count > 1 ? "• " : "") + q.Text + " → " + q.Answer));

        /// <summary>Phần "questions" của ask_request; câu trống bị bỏ. null = không có câu nào dùng được.</summary>
        public static QuestionFlow Parse(object questions, object context = null)
        {
            string c = ((context as string) ?? "").Trim();
            var f = new QuestionFlow { Context = c.Length > 6000 ? c.Substring(0, 6000) + "…" : c };
            foreach (var d in (questions as List<object> ?? new List<object>()).OfType<Dictionary<string, object>>().Take(MaxQuestions))
            {
                string S(Dictionary<string, object> x, string k, int max) { var t = x.TryGetValue(k, out var v) && v is string s ? s.Trim() : ""; return t.Length > max ? t.Substring(0, max) + "…" : t; }
                var q = new UserQuestion { Text = S(d, "question", 500), Why = S(d, "why", 500) };
                if (q.Text.Length == 0) continue;
                if (d.TryGetValue("options", out var o) && o is List<object> ol)
                    foreach (var x in ol.OfType<Dictionary<string, object>>().Take(MaxOptions))
                    {
                        string label = S(x, "label", 120);
                        if (label.Length > 0 && q.Options.All(y => y.Label != label)) q.Options.Add(new QuestionOption { Label = label, Detail = S(x, "detail", 300) });
                    }
                if (d.TryGetValue("handles", out var h) && h is List<object> hl) q.Handles = hl.OfType<string>().ToList();
                f.Items.Add(q);
            }
            return f.Items.Count > 0 ? f : null;
        }
    }
}
