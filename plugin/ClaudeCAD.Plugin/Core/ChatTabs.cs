using System;
using System.Collections.Generic;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Nhiều đoạn chat (tab) của một bản vẽ (FB-17, docs/spec-tab-luong-chat.md). Mọi tab nằm chung một file: đoạn đang mở ở ngoài cùng đúng
    /// như định dạng cũ, các đoạn kia trong "other_tabs"; nhờ vậy lưu, Save As, dời file luôn mang theo cả bộ.
    /// </summary>
    public sealed partial class ChatTranscript
    {
        public const int MaxTabs = 10, MaxTabName = 40;

        /// <summary>Chỉ dùng trong phiên AutoCAD này (nút trên thanh tab).</summary>
        public readonly string TabId = Guid.NewGuid().ToString("N");
        /// <summary>Tên tab: người dùng đặt, hoặc tự lấy theo câu đầu tiên; null = chưa có.</summary>
        public string TabName;
        /// <summary>Câu hỏi đang chờ trả lời lúc rời tab; null = không có.</summary>
        public string Waiting;
        /// <summary>Tab khác đã sửa bản vẽ từ sau lượt cuối ở đây: tin kế tiếp báo CAD đọc lại.</summary>
        public bool Stale;

        private List<ChatTranscript> _tabs;
        /// <summary>Cả bộ tab theo thứ tự hiển thị, gồm chính đoạn này; các tab dùng chung một danh sách.</summary>
        public List<ChatTranscript> Tabs => _tabs ?? (_tabs = new List<ChatTranscript> { this });

        public string FirstRequest => Entries.FirstOrDefault(e => e.Role == "user" && !string.IsNullOrWhiteSpace(e.Text))?.Text;

        public string Title
        {
            get
            {
                if (string.IsNullOrEmpty(TabName)) TabName = CleanName(FirstRequest);   // chốt lại: tin đầu có thể bị cắt khi lịch sử quá dài
                return TabName ?? "Chat mới";
            }
        }

        public static string CleanName(string text)
        {
            string s = string.Join(" ", (text ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            if (s.Length == 0) return null;
            if (s.Length <= MaxTabName) return s;
            int cut = char.IsHighSurrogate(s[MaxTabName - 2]) ? MaxTabName - 2 : MaxTabName - 1;
            return s.Substring(0, cut).TrimEnd() + "…";
        }

        /// <summary>Tab trống ở cuối bộ: dùng tiếp skill, dự án, bộ quy tắc của tab này; giá trị đã chốt và phạm vi đọc thì không.</summary>
        public ChatTranscript NewTab()
        {
            var t = new ChatTranscript
            {
                Skills = Skills?.ToList(),
                ProjectId = ProjectId,
                RulesOff = RulesOff.ToList(),
                RuleChoices = new Dictionary<string, string>(RuleChoices),
            };
            t.TakeDrawingState(this);
            var all = Tabs;
            all.Add(t);
            t._tabs = all;
            return t;
        }

        /// <summary>Tab hiện ra khi đóng tab này: bên phải, không có thì bên trái; null = tab duy nhất.</summary>
        public ChatTranscript Neighbour()
        {
            int i = Tabs.IndexOf(this);
            return i + 1 < Tabs.Count ? Tabs[i + 1] : i > 0 ? Tabs[i - 1] : null;
        }

        /// <summary>Những gì thuộc về bản vẽ chứ không thuộc đoạn chat; đổi tab thì mang theo.</summary>
        public void TakeDrawingState(ChatTranscript from)
        {
            DrawingKey = from.DrawingKey;
            DrawingName = from.DrawingName;
            DrawingPath = from.DrawingPath;
            HistoryAsked = from.HistoryAsked;
            ReadOnly = from.ReadOnly;
            Notes = from.Notes;
            KeptViolations = from.KeptViolations;
            AbsentObjects = from.AbsentObjects;
        }

        /// <summary>Bỏ dự án khỏi đoạn chat; lịch sử, skill, thông số đã chốt giữ nguyên.</summary>
        public void DetachProject()
        {
            ProjectId = null;
            WorkFolder = null;
            WorkScope = null;
            RulesOff.Clear();
            RuleChoices.Clear();
            AutoMaps.Clear();
        }

        private static readonly string[] DrawingFields = { "version", "drawing_key", "drawing_name", "drawing_path", "history_asked", "read_only", "notes", "kept_violations", "absent_objects" };

        private void AddTabs(Dictionary<string, object> d)
        {
            d["tab_name"] = string.IsNullOrEmpty(TabName) ? null : TabName;
            d["tab_waiting"] = string.IsNullOrEmpty(Waiting) ? null : Waiting;
            d["tab_stale"] = Stale ? (object)true : null;
        }

        private void ReadTab(Dictionary<string, object> d)
        {
            TabName = CleanName(d.TryGetValue("tab_name", out var n) ? n as string : null);
            Waiting = d.TryGetValue("tab_waiting", out var w) ? w as string : null;
            Stale = d.TryGetValue("tab_stale", out var s) && s is bool b && b;
        }

        private void AddOthers(Dictionary<string, object> d)
        {
            if (Tabs.Count < 2) return;
            d["tab_at"] = (double)Tabs.IndexOf(this);
            d["other_tabs"] = Tabs.Where(x => x != this).Select(x =>
            {
                var o = x.ToDict();
                foreach (var k in DrawingFields) o.Remove(k);
                return (object)o;
            }).ToList();
        }

        private void ReadOthers(Dictionary<string, object> d)
        {
            if (!d.TryGetValue("other_tabs", out var v) || !(v is List<object> list)) return;
            var all = Tabs;
            foreach (var o in list.OfType<Dictionary<string, object>>())
            {
                var t = FromDict(o);
                t.TakeDrawingState(this);
                t._tabs = all;
                all.Add(t);
            }
            int at = d.TryGetValue("tab_at", out var a) && a is double x && x > 0 && x < all.Count ? (int)x : 0;
            all.Remove(this);
            all.Insert(at, this);
        }
    }
}
