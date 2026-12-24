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
        /// <summary>Tên người dùng tự đặt (không kèm số); null = dùng tên tự động.</summary>
        public string TabName;
        /// <summary>Tên tự động (FB-25): CAD tóm tắt tin đầu, chưa có thì plugin rút tạm từ tin đó.</summary>
        public string AutoName;
        /// <summary>AutoName là của CAD, không cần hỏi nữa.</summary>
        public bool NamedByCad;
        private int _no, _lastNo;   // _lastNo: số lớn nhất từng cấp trong bản vẽ, mọi tab cùng giữ nên đóng tab nào cũng không mất
        /// <summary>Câu hỏi đang chờ trả lời lúc rời tab; null = không có.</summary>
        public string Waiting;
        /// <summary>Tab khác đã sửa bản vẽ từ sau lượt cuối ở đây: tin kế tiếp báo CAD đọc lại.</summary>
        public bool Stale;

        private List<ChatTranscript> _tabs;
        /// <summary>Cả bộ tab theo thứ tự hiển thị, gồm chính đoạn này; các tab dùng chung một danh sách.</summary>
        public List<ChatTranscript> Tabs => _tabs ?? (_tabs = new List<ChatTranscript> { this });

        public string FirstRequest => Entries.FirstOrDefault(e => e.Role == "user" && !string.IsNullOrWhiteSpace(e.Text))?.Text;

        /// <summary>Số của tab trong bản vẽ: cấp lúc tạo, không đổi, không dùng lại số của tab đã đóng.</summary>
        public int Number { get { if (_no == 0) GiveNumbers(); return _no; } }

        private void GiveNumbers()
        {
            int last = Tabs.Max(x => Math.Max(x._no, x._lastNo));
            foreach (var x in Tabs) if (x._no == 0) x._no = ++last;   // file cũ: theo thứ tự đang có
            foreach (var x in Tabs) x._lastNo = last;
        }

        /// <summary>Phần việc trong tên tab, không kèm số.</summary>
        public string Topic
        {
            get
            {
                if (!string.IsNullOrEmpty(TabName)) return TabName;
                if (string.IsNullOrEmpty(AutoName)) AutoName = DraftName(FirstRequest);   // chốt lại: tin đầu có thể bị cắt khi lịch sử quá dài
                return AutoName ?? "Chat mới";
            }
        }

        public string Title => Number + " · " + Topic;

        public const int MaxTopic = 20;

        /// <summary>Chữ mở đầu không nói lên việc gì.</summary>
        private static readonly HashSet<string> Filler = new HashSet<string>
        {
            "cậu", "bạn", "em", "anh", "chị", "ad", "ơi", "à", "ạ", "nhé", "hãy", "giúp", "giùm", "hộ", "cho", "nhờ", "tớ", "mình", "tôi", "làm", "ơn", "vui", "lòng", "muốn", "cần", "với", "vẽ", "cad", "claude", "chào", "xin",
        };

        /// <summary>Tên tạm từ câu đầu tiên: bỏ chữ mở đầu, lấy phần chính của ý đầu.</summary>
        public static string DraftName(string text)
        {
            var words = (text ?? "").Normalize(System.Text.NormalizationForm.FormC).Split((char[])null, StringSplitOptions.RemoveEmptyEntries).ToList();
            if (words.Count == 0) return null;
            char[] stop = { ',', '.', ';', ':', '!', '?' };
            int from = 0;
            while (from < words.Count && Filler.Contains(words[from].Trim(stop).ToLowerInvariant())) from++;
            if (from == words.Count) from = 0;   // cả câu là chữ mở đầu: để nguyên còn hơn trống
            var main = new List<string>();
            foreach (var w in words.Skip(from))
            {
                bool ends = w.IndexOfAny(stop, w.Length - 1) >= 0;   // hết ý đầu; "1,4" không tính
                main.Add(ends ? w.TrimEnd(stop) : w);
                if (ends) break;
            }
            string s = string.Join(" ", main);
            string plain = System.Text.RegularExpressions.Regex.Replace(s, @"\s+(giúp|giùm|hộ|cho)\s+(tớ|mình|tôi|em|anh|chị)(?=\s|$)", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return ShortName(plain);
        }

        /// <summary>Tên CAD đặt: dọn dấu, bỏ chữ mở đầu; null = không dùng được.</summary>
        public static string CadName(string text) => string.IsNullOrWhiteSpace(text) ? null : DraftName(text.Trim().Trim('"', '“', '”', '\'', '.', '*', '`'));

        /// <summary>Vừa bề rộng tab, cắt ở ranh giới từ, viết hoa chữ đầu, không dấu câu cuối.</summary>
        private static string ShortName(string s)
        {
            var words = s.Split(' ');
            string res = "";
            foreach (var w in words)
            {
                if (res.Length > 0 && res.Length + 1 + w.Length > MaxTopic) break;
                res = res.Length > 0 ? res + " " + w : w;
            }
            res = res.TrimEnd(',', '.', ';', ':', '!', '?', '-', ' ');
            if (res.Length > MaxTopic) res = CleanName(res);   // một từ rất dài (đường dẫn…)
            return string.IsNullOrEmpty(res) ? null : char.ToUpperInvariant(res[0]) + res.Substring(1);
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
            int last = Math.Max(Number, _lastNo);   // cấp số cho bộ cũ trước
            all.Add(t);
            t._tabs = all;
            t._no = last + 1;
            foreach (var x in all) x._lastNo = t._no;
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
            DrawingGuid = from.DrawingGuid;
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

        private static readonly string[] DrawingFields = { "version", "drawing_key", "drawing_name", "drawing_path", "drawing_guid", "history_asked", "read_only", "notes", "kept_violations", "absent_objects" };

        private void AddTabs(Dictionary<string, object> d)
        {
            d["tab_name"] = string.IsNullOrEmpty(TabName) ? null : TabName;
            d["tab_no"] = (double)Number;
            d["tab_last_no"] = (double)_lastNo;
            d["tab_auto_name"] = string.IsNullOrEmpty(AutoName) ? null : AutoName;
            d["tab_named"] = NamedByCad ? (object)true : null;
            d["tab_waiting"] = string.IsNullOrEmpty(Waiting) ? null : Waiting;
            d["tab_stale"] = Stale ? (object)true : null;
        }

        private void ReadTab(Dictionary<string, object> d)
        {
            TabName = CleanName(d.TryGetValue("tab_name", out var n) ? n as string : null);
            int N(string k) => d.TryGetValue(k, out var v) && v is double x && x >= 1 && x < 1e6 ? (int)x : 0;
            _no = N("tab_no");
            _lastNo = N("tab_last_no");
            AutoName = d.TryGetValue("tab_auto_name", out var an) ? an as string : null;
            NamedByCad = d.TryGetValue("tab_named", out var nc) && nc is bool ncb && ncb;
            // bản trước FB-25 lưu tên tự lấy theo câu đầu chung chỗ với tên người dùng đặt
            if (_no == 0 && TabName != null && TabName == CleanName(FirstRequest)) TabName = null;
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
