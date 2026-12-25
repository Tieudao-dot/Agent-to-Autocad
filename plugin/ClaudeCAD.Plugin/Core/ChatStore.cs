using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>One tool call in a turn's activity log (feature 12).</summary>
    public sealed class ToolLogEntry
    {
        public string Tool;
        public string State;     // running | done | error
        public long Ms;
        public string Summary;
        public string Error;
    }

    /// <summary>One message in the palette history.</summary>
    public sealed class ChatEntry
    {
        public string Role;      // user | assistant | note | error
        public string Text;
        public DateTime Time = DateTime.Now;
        public List<ToolLogEntry> Tools = new List<ToolLogEntry>();
        /// <summary>Handles touched by the turn (assistant entries).</summary>
        public List<string> Handles = new List<string>();
        public int ImageCount;
        /// <summary>Tên các file Word / Excel / PDF đính kèm (user entries); chỉ tên, không lưu nội dung.</summary>
        public List<string> FileNames = new List<string>();
        public int SelectionCount;
        /// <summary>Net drawing changes of the turn (assistant entries; null = none).</summary>
        public ChangeSummary Changes;
        /// <summary>Last self-check (verify_drawing) of the turn (assistant entries; null = none).</summary>
        public SelfCheckSummary SelfCheck;
        /// <summary>Layers the user chose for this request (user entries).</summary>
        public List<string> Layers = new List<string>();
    }

    /// <summary>
    /// Chat history of one drawing, persisted in %LocalAppData%\ClaudeCAD\chats (feature 17),
    /// together with the Agent SDK session id so the conversation can be resumed.
    /// </summary>
    public sealed partial class ChatTranscript
    {
        public const int MaxEntries = 400;

        public string DrawingKey = "";
        public string DrawingName = "";
        public string SessionId;
        /// <summary>Đường dẫn bản vẽ (đủ chữ hoa / thường) để nói cho người dùng; null = chưa lưu.</summary>
        public string DrawingPath;
        /// <summary>Mã nhận dạng ghi trong DWG (FINGERPRINTGUID), giữ nguyên khi đổi tên / chép file; null = chưa biết (đoạn chat cũ).</summary>
        public string DrawingGuid;
        /// <summary>Bản chép của Save As: tin kế tiếp phải tách phiên AI, không ghi tiếp vào phiên của bản cũ.</summary>
        public bool Fork;
        /// <summary>Đã hỏi "dùng lại đoạn chat cũ" và người dùng bỏ qua.</summary>
        public bool HistoryAsked;
        /// <summary>Vi phạm quy tắc người dùng đã chọn giữ nguyên (RuleGate.Key): không hỏi lại.</summary>
        public List<string> KeptViolations = new List<string>();
        /// <summary>Đối tượng người dùng xác nhận không có trong bản vẽ này: "mã bộ|đối tượng đã bỏ dấu".</summary>
        public List<string> AbsentObjects = new List<string>();
        /// <summary>Có gì đáng giữ khi bản vẽ đổi tên (skill mặc định của đoạn chat mới không tính).</summary>
        public bool HasContent => Tabs.Count > 1 || Entries.Count > 0 || !string.IsNullOrEmpty(SessionId) || !string.IsNullOrEmpty(Notes) || !string.IsNullOrEmpty(ProjectId) || !string.IsNullOrEmpty(WorkFolder) || ReadOnly;
        /// <summary>Không có gì để nhớ: chưa nhắn, chưa chọn skill / quy tắc / chế độ nào (FB-16).</summary>
        public bool IsBlank => !HasContent && Skills == null && !AutoDecide && RulesOff.Count == 0 && RuleChoices.Count == 0 && KeptViolations.Count == 0
            && AbsentObjects.Count == 0 && !HistoryAsked && (Confirmed == null || Confirmed.IsEmpty);
        /// <summary>"Chỉ xem": Claude may read but not change this drawing.</summary>
        public bool ReadOnly;
        /// <summary>Notes of this drawing sent with every message (project-folder notes live next to the DWG).</summary>
        public string Notes = "";
        /// <summary>Skills used in this chat ("−" removes one, "+" adds one from the library). null = not chosen yet.</summary>
        public List<string> Skills;
        /// <summary>"Thư mục làm việc" gắn với đoạn chat này (đường dẫn đầy đủ); null = chưa gắn. Đoạn chat mới thì bỏ.</summary>
        public string WorkFolder;
        /// <summary>Phạm vi đọc khách tick trong thư mục làm việc (thư mục con / file, "/"); null = cả thư mục.</summary>
        public List<string> WorkScope;
        /// <summary>Danh sách thư mục của dự án lúc tick phạm vi (ChatController.ScopeKey); khác hiện tại = phạm vi cũ không dùng.</summary>
        public string WorkScopeKey;
        /// <summary>Dự án (các thư mục tài liệu + bộ quy tắc) của đoạn chat; thay cho WorkFolder từ nhánh tìm kiếm & bộ quy tắc.</summary>
        public string ProjectId;
        /// <summary>
        /// Bộ quy tắc người dùng bỏ tích cho đoạn chat này. Mọi bộ khác của dự án đều bật, kể cả bộ tạo sau (FB-19); lưu danh sách tắt chứ
        /// không lưu danh sách bật vì vậy.
        /// </summary>
        public List<string> RulesOff = new List<string>();
        /// <summary>Hai bộ trái nhau: chỗ trái (RuleGroup.Clash.Key) → mã bộ người dùng chọn theo.</summary>
        public Dictionary<string, string> RuleChoices = new Dictionary<string, string>();
        /// <summary>"Tự động làm" (FB-24): sau khi duyệt kế hoạch thì không hỏi gì nữa. Nhớ theo đoạn chat; đoạn chat mới luôn tắt.</summary>
        public bool AutoDecide;
        /// <summary>Đã nhắc một lần ở đoạn chat này khi tick.</summary>
        public bool AutoWarned;
        /// <summary>Trợ lý đang nghĩ ô tick bật: tắt thì tin kế tiếp phải nói lại.</summary>
        public bool AutoTold;
        /// <summary>Đối tượng CAD tự khớp với layer / block khi đang tự động: chỉ trong phiên, không ghi vào bộ quy tắc vì chưa ai xác nhận.</summary>
        public readonly List<ObjectMap> AutoMaps = new List<ObjectMap>();
        /// <summary>Phần AutoMaps CAD không chắc: chỉ dùng khi đang Tự động làm, tắt thì hỏi.</summary>
        public readonly HashSet<string> UnsureMaps = new HashSet<string>();
        /// <summary>Values the user confirmed in this chat over the skill's tables (set_chat_standard); null = none.</summary>
        public StandardOverrides Confirmed;
        /// <summary>Conversation size after the last turn (tokens, from the sidecar); drives the "Nén ngay" offer.</summary>
        public long ContextTokens;
        /// <summary>Số ảnh đã vào đoạn chat này (ảnh đính kèm, capture_view, folder_read); về 0 sau "Nén ngay" / đoạn chat mới.</summary>
        public int ImageTotal;
        /// <summary>
        /// File đính kèm của đoạn chat này mà Claude còn đọc được (tên → đường dẫn đầy đủ). Chỉ nằm trong bộ nhớ: không lưu
        /// ra đĩa, mất khi đóng AutoCAD (Claude báo "đính kèm lại"); đoạn chat mới thì bỏ.
        /// </summary>
        public readonly Dictionary<string, string> AttachedFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public List<ChatEntry> Entries = new List<ChatEntry>();

        public static string KeyFor(string drawingPath)
        {
            return ChatKeys.For(drawingPath);
        }

        public static string FileNameFor(string key)
        {
            using (var sha = SHA1.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(key ?? ""));
                var sb = new StringBuilder("chat-");
                for (int i = 0; i < 10; i++) sb.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.Append(".json").ToString();
            }
        }

        public void Trim()
        {
            if (Entries.Count > MaxEntries) Entries.RemoveRange(0, Entries.Count - MaxEntries);
        }

        // ------------------------------------------------------------------ JSON

        public string ToJson()
        {
            var d = ToDict();
            AddOthers(d);
            return JsonCodec.Serialize(d);
        }

        private Dictionary<string, object> ToDict()
        {
            var d = new Dictionary<string, object>
            {
                ["version"] = 1,
                ["drawing_key"] = DrawingKey,
                ["drawing_name"] = DrawingName,
                ["drawing_guid"] = DrawingGuid,
                ["session_id"] = SessionId,
                ["drawing_path"] = string.IsNullOrEmpty(DrawingPath) ? null : DrawingPath,
                ["fork_session"] = Fork ? (object)true : null,
                ["history_asked"] = HistoryAsked ? (object)true : null,
                ["kept_violations"] = KeptViolations.Count > 0 ? KeptViolations.Cast<object>().ToList() : null,
                ["absent_objects"] = AbsentObjects.Count > 0 ? AbsentObjects.Cast<object>().ToList() : null,
                ["read_only"] = ReadOnly,
                ["notes"] = Notes ?? "",
                ["skills"] = Skills?.Cast<object>().ToList(),
                ["work_folder"] = string.IsNullOrEmpty(WorkFolder) ? null : WorkFolder,
                ["project_id"] = string.IsNullOrEmpty(ProjectId) ? null : ProjectId,
                ["rules_off"] = RulesOff.Count > 0 ? RulesOff.Cast<object>().ToList() : null,
                ["rule_choices"] = RuleChoices.Count > 0 ? RuleChoices.ToDictionary(kv => kv.Key, kv => (object)kv.Value) : null,
                ["auto_decide"] = AutoDecide ? (object)true : null,
                ["auto_warned"] = AutoWarned ? (object)true : null,
                ["auto_told"] = AutoTold ? (object)true : null,
                ["work_scope"] = WorkScope == null || WorkScope.Count == 0 ? null : WorkScope.Cast<object>().ToList(),
                ["work_scope_key"] = WorkScope == null || WorkScope.Count == 0 ? null : WorkScopeKey,
                ["confirmed_standard"] = Confirmed == null || Confirmed.IsEmpty ? null : Confirmed.ToDict(),
                ["context_tokens"] = ContextTokens > 0 ? (object)(double)ContextTokens : null,
                ["images_total"] = ImageTotal > 0 ? (object)(double)ImageTotal : null,
                ["entries"] = Entries.Select(e => (object)new Dictionary<string, object>
                {
                    ["role"] = e.Role,
                    ["text"] = e.Text,
                    ["time"] = e.Time.ToString("o", CultureInfo.InvariantCulture),
                    ["images"] = e.ImageCount,
                    ["files"] = e.FileNames.Count > 0 ? e.FileNames.Cast<object>().ToList() : null,
                    ["selection"] = e.SelectionCount,
                    ["handles"] = e.Handles.Cast<object>().ToList(),
                    ["changes"] = e.Changes?.ToDict(),
                    ["self_check"] = e.SelfCheck?.ToDict(),
                    ["layers"] = e.Layers.Count > 0 ? e.Layers.Cast<object>().ToList() : null,
                    ["tools"] = e.Tools.Select(t => (object)new Dictionary<string, object>
                    {
                        ["tool"] = t.Tool, ["state"] = t.State, ["ms"] = t.Ms, ["summary"] = t.Summary, ["error"] = t.Error,
                    }).ToList(),
                }).ToList(),
            };
            AddTabs(d);
            return d;
        }

        public static ChatTranscript FromJson(string json)
        {
            var d = JsonCodec.ParseObject(json);
            var t = FromDict(d);
            t.ReadOthers(d);
            return t;
        }

        private static ChatTranscript FromDict(Dictionary<string, object> d)
        {
            string S(Dictionary<string, object> o, string k) => o.TryGetValue(k, out var v) ? v as string : null;
            double N(Dictionary<string, object> o, string k) => o.TryGetValue(k, out var v) && v is double x ? x : 0;
            var t = new ChatTranscript
            {
                DrawingKey = S(d, "drawing_key") ?? "",
                DrawingName = S(d, "drawing_name") ?? "",
                SessionId = S(d, "session_id"),
                DrawingPath = S(d, "drawing_path"),
                DrawingGuid = ChatKeys.CleanGuid(S(d, "drawing_guid")),
                Fork = d.TryGetValue("fork_session", out var fk) && fk is bool fkb && fkb,
                HistoryAsked = d.TryGetValue("history_asked", out var ha) && ha is bool hab && hab,
                KeptViolations = d.TryGetValue("kept_violations", out var kv) && kv is List<object> kvl ? kvl.OfType<string>().ToList() : new List<string>(),
                AbsentObjects = d.TryGetValue("absent_objects", out var ao) && ao is List<object> aol ? aol.OfType<string>().ToList() : new List<string>(),
                AutoDecide = d.TryGetValue("auto_decide", out var ad) && ad is bool adb && adb,
                AutoWarned = d.TryGetValue("auto_warned", out var aw) && aw is bool awb && awb,
                AutoTold = d.TryGetValue("auto_told", out var at) && at is bool atb && atb,
                ReadOnly = d.TryGetValue("read_only", out var ro) && ro is bool rb && rb,
                Notes = S(d, "notes") ?? "",
                WorkFolder = S(d, "work_folder"),
                WorkScopeKey = S(d, "work_scope_key"),
                ProjectId = S(d, "project_id"),
                // bản trước FB-19: một bộ, bật / tắt. Bộ từng tắt thì vẫn tắt, còn lại bật hết
                RulesOff = d.TryGetValue("rules_off", out var rof) && rof is List<object> rofl ? rofl.OfType<string>().ToList()
                    : S(d, "rule_set_id") is string one && one.Length > 0 && !(d.TryGetValue("rules_on", out var was) && was is bool wasOn && wasOn) ? new List<string> { one } : new List<string>(),
                RuleChoices = d.TryGetValue("rule_choices", out var rch) && rch is Dictionary<string, object> rcd ? rcd.Where(kv => kv.Value is string).ToDictionary(kv => kv.Key, kv => (string)kv.Value) : new Dictionary<string, string>(),
            };
            if (d.TryGetValue("work_scope", out var ws) && ws is List<object> wsl)
            {
                var scope = FolderScope.Clean(wsl.OfType<string>());
                t.WorkScope = scope.Count > 0 ? scope : null;
            }
            if (d.TryGetValue("skills", out var sk) && sk is List<object> skl) t.Skills = SkillSelection.Clean(skl.OfType<string>());
            if (d.TryGetValue("confirmed_standard", out var cs) && cs is Dictionary<string, object> csd) t.Confirmed = StandardOverrides.FromDict(csd);
            if (d.TryGetValue("context_tokens", out var ct) && ct is double ctd && ctd > 0 && ctd < 1e10) t.ContextTokens = (long)ctd;
            if (d.TryGetValue("images_total", out var it) && it is double itd && itd > 0 && itd < 1e6) t.ImageTotal = (int)itd;
            if (d.TryGetValue("entries", out var ev) && ev is List<object> list)
            {
                foreach (var o in list.OfType<Dictionary<string, object>>())
                {
                    var e = new ChatEntry
                    {
                        Role = S(o, "role") ?? "note",
                        Text = S(o, "text") ?? "",
                        ImageCount = (int)N(o, "images"),
                        SelectionCount = (int)N(o, "selection"),
                    };
                    if (DateTime.TryParse(S(o, "time"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var tm)) e.Time = tm;
                    if (o.TryGetValue("handles", out var hv) && hv is List<object> hl) e.Handles = hl.OfType<string>().ToList();
                    if (o.TryGetValue("changes", out var cv) && cv is Dictionary<string, object> cd) e.Changes = ChangeSummary.FromDict(cd);
                    if (o.TryGetValue("self_check", out var scv) && scv is Dictionary<string, object> scd) e.SelfCheck = SelfCheckSummary.FromDict(scd);
                    if (o.TryGetValue("layers", out var lv) && lv is List<object> ll) e.Layers = ll.OfType<string>().ToList();
                    if (o.TryGetValue("files", out var fv) && fv is List<object> fl) e.FileNames = fl.OfType<string>().ToList();
                    if (o.TryGetValue("tools", out var tv) && tv is List<object> tl)
                        foreach (var to in tl.OfType<Dictionary<string, object>>())
                            e.Tools.Add(new ToolLogEntry { Tool = S(to, "tool"), State = S(to, "state"), Ms = (long)N(to, "ms"), Summary = S(to, "summary"), Error = S(to, "error") });
                    t.Entries.Add(e);
                }
            }
            t.ReadTab(d);
            return t;
        }

        // ------------------------------------------------------------------ export (feature 18)

        public string ToMarkdown()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# ClaudeCAD — " + (string.IsNullOrEmpty(DrawingName) ? "chat" : DrawingName));
            sb.AppendLine();
            foreach (var e in Entries)
            {
                string who = e.Role == "user" ? "Người dùng" : e.Role == "assistant" ? "CAD" : e.Role == "error" ? "Lỗi" : "Ghi chú";
                sb.Append("## ").Append(who).Append(" · ").AppendLine(e.Time.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
                sb.AppendLine();
                if (e.SelectionCount > 0) sb.AppendLine($"_Kèm {e.SelectionCount} đối tượng đang chọn_").AppendLine();
                if (e.ImageCount > 0) sb.AppendLine($"_Kèm {e.ImageCount} ảnh_").AppendLine();
                if (e.FileNames.Count > 0) sb.AppendLine($"_Kèm {e.FileNames.Count} file: {string.Join(", ", e.FileNames)}_").AppendLine();
                if (e.Layers.Count > 0) sb.AppendLine($"_Layer đã chọn: {string.Join(", ", e.Layers)}_").AppendLine();
                sb.AppendLine(e.Text);
                sb.AppendLine();
                if (e.Changes != null && !e.Changes.IsEmpty)
                {
                    sb.AppendLine("_" + e.Changes.Headline + "_ — " + string.Join(", ", e.Changes.Rows.Select(r => $"{ChangeSummary.KindLabel(r.Kind)} {r.Count} trên {r.Layer}")));
                    sb.AppendLine();
                }
                if (e.SelfCheck != null)
                {
                    sb.AppendLine("_" + e.SelfCheck.Headline + "_" + (e.SelfCheck.Items.Count > 0 ? " — " + string.Join("; ", e.SelfCheck.Items.Select(i => i.Message)) : ""));
                    sb.AppendLine();
                }
                if (e.Tools.Count > 0)
                {
                    sb.AppendLine("<details><summary>Thao tác (" + e.Tools.Count + ")</summary>");
                    sb.AppendLine();
                    foreach (var t in e.Tools)
                        sb.AppendLine($"- `{t.Tool}` {(t.State == "error" ? "lỗi: " + t.Error : t.Summary ?? "")} ({t.Ms} ms)");
                    sb.AppendLine();
                    sb.AppendLine("</details>");
                    sb.AppendLine();
                }
            }
            return sb.ToString();
        }
    }

    /// <summary>Reads / writes transcripts; failures never throw (history is a convenience).</summary>
    public sealed partial class ChatStore
    {
        private readonly string _dir;
        private readonly object _io = new object();
        public const string BeforeTabs = ".truoc-khi-co-tab";

        public ChatStore(string dir)
        {
            _dir = dir;
        }

        public static string DefaultDirectory =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudeCAD", "chats");

        public ChatTranscript Load(string key, string name)
        {
            try
            {
                var file = Path.Combine(_dir, ChatTranscript.FileNameFor(key));
                if (File.Exists(file))
                {
                    var t = ChatTranscript.FromJson(File.ReadAllText(file, Encoding.UTF8));
                    if (t.DrawingKey == key) { t.DrawingName = name; return t; }
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("chat history unreadable: " + ex.Message);
            }
            return new ChatTranscript { DrawingKey = key, DrawingName = name };
        }

        /// <summary>false = không ghi được (đã báo qua <see cref="SaveState"/>).</summary>
        public bool Save(ChatTranscript t)
        {
            try
            {
                lock (_io)
                {
                    Directory.CreateDirectory(_dir);
                    var file = Path.Combine(_dir, ChatTranscript.FileNameFor(t.DrawingKey));
                    if (!File.Exists(file)) lock (t) if (t.IsBlank) { Report(null); return true; }   // chỉ mở bản vẽ: không để lại file rỗng
                    // lần đầu bản vẽ có nhiều tab: giữ một bản sao của file một đoạn chat
                    if (t.Tabs.Count > 1 && File.Exists(file) && !File.Exists(file + BeforeTabs)) File.Copy(file, file + BeforeTabs);
                    var tmp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    string json;
                    lock (t) { t.Trim(); json = t.ToJson(); } // trimmed and serialized as one step
                    File.WriteAllText(tmp, json, new UTF8Encoding(false));
                    if (File.Exists(file)) File.Replace(tmp, file, null, true);
                    else File.Move(tmp, file);
                }
                Report(null);
                return true;
            }
            catch (Exception ex)
            {
                Logger.Warn("chat history not saved: " + ex.Message);
                Report(ex);
                return false;
            }
        }

        /// <summary>
        /// FB-16: xóa file chat rỗng các bản trước để lại (chỉ mở bản vẽ là đã ghi). Chỉ xóa khi đọc được trọn file và trong đó không có gì
        /// đáng giữ; file mới hơn một ngày để yên (có thể thuộc cửa sổ AutoCAD khác đang mở).
        /// </summary>
        public int CleanBlank(DateTime now)
        {
            int n = 0;
            try
            {
                if (!Directory.Exists(_dir)) return 0;
                foreach (var file in Directory.GetFiles(_dir, "chat-*.json"))
                    try
                    {
                        if (!file.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || (now - File.GetLastWriteTime(file)).TotalDays < 1) continue;
                        lock (_io)
                        {
                            var t = ChatTranscript.FromJson(File.ReadAllText(file, Encoding.UTF8));
                            if (!t.IsBlank || string.IsNullOrEmpty(t.DrawingKey) || Path.GetFileName(file) != ChatTranscript.FileNameFor(t.DrawingKey)) continue;
                            File.Delete(file);
                            n++;
                        }
                    }
                    catch (Exception) { }   // không đọc được / đang mở: giữ nguyên
            }
            catch (Exception ex) { Logger.Warn("empty chats not cleaned: " + ex.Message); }
            return n;
        }

        /// <summary>Đoạn chat của bản vẽ chưa lưu giữ bấy nhiêu ngày kể từ tin cuối (chủ dự án chọn 25/12).</summary>
        public const int UnsavedDays = 14;

        /// <summary>
        /// Xóa đoạn chat của bản vẽ chưa lưu đã cũ hơn <see cref="UnsavedDays"/> ngày. Chỉ đụng khóa "unsaved:…"; cả tin cuối lẫn file đều phải
        /// cũ. running: giờ khởi động (ticks) của các AutoCAD đang chạy, bản vẽ trong đó có thể còn mở nên giữ lại.
        /// </summary>
        public int CleanUnsaved(DateTime now, ICollection<string> running)
        {
            int n = 0;
            try
            {
                if (!Directory.Exists(_dir)) return 0;
                foreach (var file in Directory.GetFiles(_dir, "chat-*.json"))
                    try
                    {
                        if (!file.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || (now - File.GetLastWriteTime(file)).TotalDays <= UnsavedDays) continue;
                        lock (_io)
                        {
                            var t = ChatTranscript.FromJson(File.ReadAllText(file, Encoding.UTF8));
                            if (!ChatKeys.IsUnsaved(t.DrawingKey) || Path.GetFileName(file) != ChatTranscript.FileNameFor(t.DrawingKey)) continue;
                            if (running != null && running.Contains(t.DrawingKey.Split(':')[1])) continue;
                            if (t.Tabs.SelectMany(x => x.Entries).Any(e => (now - e.Time).TotalDays <= UnsavedDays)) continue;
                            File.Delete(file);
                            n++;
                        }
                    }
                    catch (Exception) { }   // không đọc được / đang mở: giữ nguyên
            }
            catch (Exception ex) { Logger.Warn("unsaved chats not cleaned: " + ex.Message); }
            return n;
        }

        public void Delete(string key)
        {
            try
            {
                var file = Path.Combine(_dir, ChatTranscript.FileNameFor(key));
                if (File.Exists(file)) File.Delete(file);
            }
            catch { }
        }
    }
}
