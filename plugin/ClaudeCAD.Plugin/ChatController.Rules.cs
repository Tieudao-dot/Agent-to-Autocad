using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.Sidecar;
using ClaudeCAD.Plugin.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: "Bộ quy tắc" — câu hỏi một lần ngoài đoạn chat (cách nói cùng nghĩa, đề xuất quy tắc), bảng duyệt,
    // thanh bộ quy tắc, quy tắc gửi kèm tin, kiểm bản vẽ theo quy tắc (docs/ke-hoach-tim-kiem-bo-quy-tac.md, đợt 2–4).
    public sealed partial class ChatController
    {
        private readonly ConcurrentDictionary<string, TaskCompletionSource<Dictionary<string, object>>> _asks =
            new ConcurrentDictionary<string, TaskCompletionSource<Dictionary<string, object>>>();
        private RuleReviewWindow _ruleWindow;

        public static string MeaningsCacheFile =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClaudeCAD", "dong-nghia.json");

        private void InitRules(ChatControl ui)
        {
            ui.RuleSetSwitched += (id, on) => Guard("rules", () => SwitchRuleSet(id, on));
            ui.RuleSetEditRequested += id => Guard("rules", () => EditRuleSet(id));
            ui.RuleChoicesResetRequested += () => Guard("rules", ResetRuleChoices);
            ui.CheckDrawingRequested += () => Guard("rules", CheckDrawing);
            ui.RuleFilesRequested += (id, ext) => Guard("rules", () => OpenRuleFiles(id, ext));
            ui.RuleExportRequested += () => Guard("rules", ExportRuleSetNow);
            InitRuleImport(ui);   // FB-13
            InitRuleGate(ui);     // FB-15
            // FB-5 B1: CAD đề xuất bộ quy tắc từ chat → mở bảng duyệt (chưa lưu, chưa áp dụng)
            _folderTools.RuleSetProposed += (name, rules) => Ui.Enqueue(() => Guard("rules", () => OpenProposedRuleSet(name, rules)));
        }

        private readonly HashSet<string> _ruleConflictsShown = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Bộ quy tắc của dự án: thư mục "Quy tắc ClaudeCAD" trong thư mục dự án + dự phòng %AppData% (FB-4).</summary>
        private ProjectRules Rules(WorkProject p) => ProjectRules.Of(_projects, p);

        private readonly HashSet<string> _rulesMigrated = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// FB-4 R4: bộ chỉ có trong %AppData% (tạo trước FB-4, hoặc lúc thư mục không ghi được) → ghi sang thư mục dự án, một lần
        /// mỗi dự án mỗi phiên AutoCAD, ở luồng nền.
        /// </summary>
        private void MigrateRules(WorkProject p)
        {
            if (p == null || p.Folders.Count == 0 || !FolderGate.Enabled || !_rulesMigrated.Add(p.Id)) return;
            var store = Rules(p);
            Task.Run(() =>
            {
                try
                {
                    var todo = store.NotInFolder();
                    if (todo.Count == 0) return;
                    var font = RuleExport.FindFont();
                    int n = 0;
                    foreach (var set in todo) { store.SaveToFolder(set, font); n++; }
                    Logger.Info($"rules migrated to project folder: {n}");
                    Ui.Enqueue(() => Ui.ShowToast($"Đã chép {n} bộ quy tắc vào thư mục \"{RuleExport.FolderName}\" của dự án \"{p.Name}\".", ChatControl.ToastKind.Info, 6));
                }
                catch (Exception ex)
                {
                    Logger.Warn("rules migrate: " + ex.Message);
                    _rulesMigrated.Remove(p.Id);   // lần sau thử lại (thư mục có thể đang mất kết nối)
                }
            });
        }

        /// <summary>
        /// FB-19 (thay FB-4 R5): gắn dự án thì mọi bộ đã duyệt tự bật; thẻ cho biết đã bật bộ nào, bộ nào còn phải xem lại.
        /// </summary>
        private void AnnounceProjectRules(WorkProject p)
        {
            if (p == null || _transcript == null) return;
            ScanRules(false);
        }

        /// <summary>Các bộ đang bật cho đoạn chat: mọi bộ của dự án, trừ bộ cậu bỏ tích và bộ chưa duyệt trên máy này.</summary>
        private List<RuleSet> ActiveSets()
        {
            var p = CurrentProject();
            if (!FolderGate.Enabled || p == null || _transcript == null) return new List<RuleSet>();
            var frozen = _turnSets;
            if (frozen != null) return frozen.Select(s => RuleSet.FromJson(s.ToJson())).ToList();   // trong lượt: bản lúc bắt đầu, file khác sửa thì lượt sau mới áp
            var on = Rules(p).All().Where(s => !_transcript.RulesOff.Contains(s.Id)).ToList();
            foreach (var s in on.Where(s => s.ReviewReason != null))
                // máy khác vừa sửa / chưa duyệt trên máy này: không gửi kèm, không kiểm cho tới khi cậu xem lại (rà code 22/12)
                if (_ruleReviewShown.Add(s.Id + "|" + RuleSet.ContentHash(s)))
                    Ui.Enqueue(() => Ui.ShowToast(s.ReviewReason + " Chưa dùng bộ này khi vẽ / kiểm: bấm chip 📏 ▸ Xem lại và dùng.", ChatControl.ToastKind.Warning, 12));
            return on.Where(s => s.ReviewReason == null).ToList();
        }

        /// <summary>Các bộ đang bật gộp thành một (dùng khi vẽ / kiểm); null = không bộ nào bật.</summary>
        private RuleSet ActiveRuleSet()
        {
            var sets = ActiveSets();
            return RuleGroup.Merge(sets, RuleChoicesFor(sets));
        }

        private readonly HashSet<string> _ruleReviewShown = new HashSet<string>(StringComparer.Ordinal);

        private void ShowRuleBar(WorkProject p)
        {
            if (p == null) { Ui.SetRuleBar(false); return; }
            MigrateRules(p);
            Ui.SetRuleBar(true, ChipsOf(Rules(p).All()), Choices().Count);
        }

        private List<RuleChip> ChipsOf(List<RuleSet> sets) =>
            sets.Select(s => new RuleChip(s.Id, s.Name, s.Rules.Count(r => r.Enabled), _transcript?.RulesOff.Contains(s.Id) != true, RuleGroup.Tags(s), s.ReviewReason)).ToList();

        /// <summary>Tích / bỏ tích một bộ cho đoạn chat này.</summary>
        private void SwitchRuleSet(string id, bool on)
        {
            if (_transcript == null) return;
            _transcript.RulesOff.Remove(id);
            if (!on) _transcript.RulesOff.Add(id);
            SaveTranscript();
            ShowRuleBar(CurrentProject());
        }

        // ------------------------------------------------------------------ hai bộ trái nhau (FB-19)

        /// <summary>Tin nhờ vẽ đụng chỗ hai bộ quy định trái nhau: giữ tin, hỏi theo bộ nào, nhớ cho đoạn chat. true = đã giữ.</summary>
        private bool HoldForRuleChoice(ComposedMessage m, bool edited, Autodesk.AutoCAD.ApplicationServices.Document doc)
        {
            try
            {
                if (_transcript == null || _transcript.ReadOnly) return false;
                var sets = ActiveSets();
                var clashes = RuleGroup.ToAsk(sets, RuleGroup.Merge(sets, Choices()), m.Text);
                if (clashes.Count == 0) return false;
                var chat = _transcript;
                _trayAttention = "hai bộ quy tắc trái nhau, chờ cậu chọn";
                Ui.AddAskCard(RuleGroup.Questions(clashes), flow =>
                {
                    if (!ReferenceEquals(chat, _transcript)) return;
                    var lines = new List<string>();
                    var picks = new Dictionary<string, string>();
                    for (int i = 0; i < clashes.Count; i++)
                    {
                        string pick = RuleGroup.Picked(clashes[i], flow.Items[i].Answer);
                        if (pick == null) continue;
                        chat.RuleChoices[clashes[i].Key] = picks[clashes[i].Key] = pick;
                        lines.Add($"• {clashes[i].Object} · {clashes[i].Param}: {flow.Items[i].Answer}");
                    }
                    var project = CurrentProject();
                    if (project != null && picks.Count > 0)
                    {
                        ProjectChoices.Add(_projects.ProjectDir(project.Id), picks);
                        TellProject(project.Id, "Lựa chọn theo bộ quy tắc nào");
                    }
                    string note = "Chỗ hai bộ quy tắc trái nhau, cậu chọn (nhớ cho cả dự án; đổi ở chip 📏):\n" + string.Join("\n", lines);
                    Ui.AddNote(note);
                    chat.Entries.Add(new ChatEntry { Role = "note", Text = note });
                    SaveTranscript();
                    ShowRuleBar(CurrentProject());
                    MainThread.Post(() => Guard("rule choice", () =>
                    {
                        if (ActiveDoc != doc) { Ui.SetInputText(m.Text); Ui.ShowToast("Cậu đã chuyển bản vẽ. Mở lại đúng bản vẽ rồi gửi lại tin.", ChatControl.ToastKind.Info); return; }
                        Send(m, edited);
                    }));
                });
                return true;
            }
            catch (Exception ex) { Logger.Warn("rule choice: " + ex.Message); return false; }
        }

        private void ResetRuleChoices()
        {
            if (_transcript == null) return;
            _transcript.RuleChoices.Clear();
            var project = CurrentProject();
            if (project != null) { ProjectChoices.Clear(_projects.ProjectDir(project.Id)); TellProject(project.Id, "Lựa chọn theo bộ quy tắc nào"); }
            SaveTranscript();
            ShowRuleBar(CurrentProject());
            Ui.ShowToast("Đã bỏ các lựa chọn cũ. Lần vẽ tới đụng chỗ hai bộ trái nhau, plugin hỏi lại.", ChatControl.ToastKind.Success);
        }

        // ------------------------------------------------------------------ hỏi Claude một lần (ngoài đoạn chat)

        public const int AskTimeoutSeconds = 75;

        /// <summary>Gửi ask tới trợ lý và chờ ask_result. Không vào lịch sử chat, không mở lượt.</summary>
        /// <summary>Loại câu hỏi đang chờ (meanings / rules): mỗi loại chỉ một lời gọi một lúc.</summary>
        private readonly ConcurrentDictionary<string, string> _askInFlight = new ConcurrentDictionary<string, string>();

        public bool AskBusy(string kind) => _askInFlight.ContainsKey(kind);

        /// <summary>
        /// Gửi ask tới trợ lý và chờ ask_result. Không vào lịch sử chat, không mở lượt. Mỗi loại một lời gọi một lúc (lời mới bị
        /// từ chối khi lời cũ chưa xong). Hủy / quá giờ thì gửi ask_cancel để trợ lý dừng lời gọi Claude.
        /// </summary>
        private async Task<Dictionary<string, object>> AskAsync(string kind, string text, List<Dictionary<string, object>> excerpts, CancellationToken token)
        {
            if (kind != "title" && !FolderGate.Enabled) throw new InvalidOperationException("Tính năng Thư mục làm việc đang tắt");
            if (!Activation.IsAllowed) throw new InvalidOperationException("Máy chưa kích hoạt");
            if (!_ipc.IsConnected) throw new InvalidOperationException("Trợ lý chưa sẵn sàng (chưa kết nối)");
            string id = "ask-" + Guid.NewGuid().ToString("N").Substring(0, 12);
            if (!_askInFlight.TryAdd(kind, id)) throw new InvalidOperationException("Đang chờ CAD trả lời lần trước");
            var tcs = new TaskCompletionSource<Dictionary<string, object>>(TaskCreationOptions.RunContinuationsAsynchronously);
            _asks[id] = tcs;
            bool answered = false;
            try
            {
                var m = new Dictionary<string, object> { ["type"] = "ask", ["id"] = id, ["kind"] = kind, ["text"] = text ?? "" };
                if (excerpts != null) m["excerpts"] = excerpts.Cast<object>().ToList();
                _ipc.Send(m);
                using (token.Register(() => tcs.TrySetCanceled()))
                {
                    var done = await Task.WhenAny(tcs.Task, Task.Delay(TimeSpan.FromSeconds(AskTimeoutSeconds))).ConfigureAwait(false);
                    if (done != tcs.Task) throw new TimeoutException("CAD trả lời quá lâu (mạng chậm hoặc mất mạng)");
                    var r = await tcs.Task.ConfigureAwait(false);
                    answered = true;
                    if (!(r.TryGetValue("ok", out var ok) && ok is bool b && b))
                        throw new InvalidOperationException(r.TryGetValue("error", out var e) && e is string es && es.Length > 0 ? es : "CAD không trả lời được");
                    return r;
                }
            }
            finally
            {
                _asks.TryRemove(id, out _);
                _askInFlight.TryRemove(kind, out _);
                if (!answered) { try { _ipc.Send(new Dictionary<string, object> { ["type"] = "ask_cancel", ["id"] = id }); } catch (Exception) { } }
            }
        }

        private void HandleAskResult(Dictionary<string, object> msg)
        {
            string id = msg.TryGetValue("id", out var v) ? v as string : null;
            if (id != null && _asks.TryRemove(id, out var tcs)) tcs.TrySetResult(msg);
        }

        /// <summary>Lớp 3: cách nói cùng nghĩa. Đã hỏi từ khóa này rồi thì lấy lại (không hỏi Claude nữa).</summary>
        private async Task<List<string>> SuggestMeaningsAsync(string keyword, CancellationToken token)
        {
            string key = TextMatch.Fold(keyword);
            var cache = LoadMeaningsCache();
            if (cache.TryGetValue(key, out var hit)) return hit;
            Dictionary<string, object> r;
            try { r = await AskAsync("meanings", keyword, null, token).ConfigureAwait(false); }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { throw new InvalidOperationException("Không hỏi được CAD: " + ErrorText.Reason(ex), ex); }
            var items = (r.TryGetValue("items", out var it) && it is List<object> l ? l.OfType<string>() : Enumerable.Empty<string>()).Take(10).ToList();
            lock (MeaningsLock)
            {
                cache = LoadMeaningsCache();   // file khác vừa thêm từ khóa thì giữ cả hai
                cache[key] = items;
                SaveMeaningsCache(cache);
            }
            Logger.Info($"meanings: {items.Count} phrase(s) cached");
            return items;
        }

        private static readonly object MeaningsLock = new object();

        public static Dictionary<string, List<string>> LoadMeaningsCache()
        {
            var res = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            lock (MeaningsLock)
                try
                {
                    if (!File.Exists(MeaningsCacheFile)) return res;
                    foreach (var kv in JsonCodec.ParseObject(File.ReadAllText(MeaningsCacheFile, Encoding.UTF8)))
                        if (kv.Value is List<object> l) res[kv.Key] = l.OfType<string>().ToList();
                }
                catch (Exception) { }
            return res;
        }

        private static void SaveMeaningsCache(Dictionary<string, List<string>> cache)
        {
            lock (MeaningsLock)
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(MeaningsCacheFile));
                    // giữ 500 từ khóa gần nhất là đủ
                    var d = cache.Skip(Math.Max(0, cache.Count - 500)).ToDictionary(kv => kv.Key, kv => (object)kv.Value.Cast<object>().ToList());
                    File.WriteAllText(MeaningsCacheFile, JsonCodec.Serialize(d), new UTF8Encoding(false));
                }
                catch (Exception ex) { Logger.Warn("meanings cache: " + ex.Message); }
        }

        // ------------------------------------------------------------------ tạo quy tắc + bảng duyệt

        /// <summary>"Tạo quy tắc" trong cửa sổ tìm: Claude đề xuất bảng từ các điều khoản đã tích, cậu duyệt rồi mới lưu.</summary>
        private void ProposeRules(string projectId, List<SearchHit> hits)
        {
            if (!FolderGate.Enabled) return;
            var p = _projects.Get(projectId);
            if (p == null || hits == null || hits.Count == 0) return;
            if (AskBusy("rules")) { Ui.ShowToast("Đang chờ CAD đề xuất quy tắc lần trước, chờ xong rồi bấm lại.", ChatControl.ToastKind.Info); return; }
            if (!RequireActivation()) return;
            var sources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var excerpts = new List<Dictionary<string, object>>();
            foreach (var h in hits.Take(FolderSearch.MaxRuleHits))
            {
                string label = h.VPath + " · " + h.Where;   // có tên thư mục: hai thư mục trùng tên file không ghi đè nhau
                sources[label] = h.VPath;
                excerpts.Add(new Dictionary<string, object> { ["source"] = label, ["text"] = h.Text ?? "" });
            }
            Ui.ShowToast($"Đang nhờ CAD đề xuất quy tắc từ {excerpts.Count} điều khoản…", ChatControl.ToastKind.Info, 6);
            Task.Run(async () =>
            {
                try
                {
                    var r = await AskAsync("rules", "", excerpts, CancellationToken.None).ConfigureAwait(false);
                    var rows = r.TryGetValue("rules", out var rl) && rl is List<object> l ? l : new List<object>();
                    var rules = RuleLogic.FromProposal(rows, sources);
                    Logger.Info($"rules proposed: {rules.Count}");
                    if (rules.Count == 0) { Ui.ShowToast("CAD không rút được quy tắc nào từ các điều khoản này.", ChatControl.ToastKind.Warning, 6); return; }
                    var set = new RuleSet { Id = RuleLogic.NewId(), Name = SuggestSetName(p, hits), Origin = "doc" };
                    set.Rules.AddRange(rules);
                    OpenRuleWindow(p, set, true);
                }
                catch (Exception ex) { Ui.ShowToast("Không tạo được quy tắc: " + ErrorText.Reason(ex), ChatControl.ToastKind.Warning, 8); }
            });
        }

        private void OpenProposedRuleSet(string name, List<Rule> rules)
        {
            var p = CurrentProject();
            if (p == null || rules == null || rules.Count == 0 || !FolderGate.Enabled) return;
            var set = new RuleSet { Id = RuleLogic.NewId(), Name = string.IsNullOrWhiteSpace(name) ? SuggestSetName(p, null) : name.Trim() };
            set.Rules.AddRange(rules);
            int flagged = rules.Count(r => !string.IsNullOrEmpty(r.Conflict));
            Ui.ShowToast($"CAD đề xuất {rules.Count} quy tắc — mở bảng duyệt; kiểm từng dòng rồi Lưu"
                + (flagged > 0 ? $" ({flagged} dòng ⚠ cần xem kỹ)." : "."), ChatControl.ToastKind.Info, 8);
            OpenRuleWindow(p, set, true);
        }

        private string SuggestSetName(WorkProject p, List<SearchHit> hits)
        {
            int n = Rules(p).All().Count + 1;
            return "Quy tắc " + p.Name + (n > 1 ? " (" + n + ")" : "");
        }

        private void EditRuleSet(string id)
        {
            var p = CurrentProject();
            var set = p == null ? null : Rules(p).Get(id);
            if (set == null) return;
            if (set.ReviewReason != null) Ui.ShowToast(set.ReviewReason + " Xem bảng rồi bấm Lưu để dùng.", ChatControl.ToastKind.Warning, 10);
            OpenRuleWindow(p, set, false);
        }

        /// <summary>Lấy tên layer bản vẽ đang mở (luồng chính AutoCAD) rồi mở bảng duyệt.</summary>
        private void OpenRuleWindow(WorkProject p, RuleSet set, bool isNew)
        {
            MainThread.Post(() =>
            {
                List<string> layers;
                try { layers = Interaction.LayerRows(ActiveDoc).Select(l => l.Name).ToList(); }
                catch (Exception) { layers = new List<string>(); }
                Ui.Enqueue(() =>
                {
                    try { _ruleWindow?.Close(); } catch (Exception) { }
                    var ab = Abbreviations.Load(AbbreviationsFile);
                    string pid = p.Id;
                        if (!FolderGate.Enabled) return;
                    // FB-3 Q2: gợi ý layer dùng cả bảng layer chuẩn (skill + chuẩn từ bản vẽ gốc): tên layer → "nội dung"
                    Dictionary<string, string> meanings = null;
                    try
                    {
                        var std = TurnStandardWithProject(LoadStandard(ChatSkills()));
                        if (std != null && std.HasLayers) meanings = std.Layers.ToDictionary(kv => kv.Key, kv => kv.Value.Content ?? "", StringComparer.OrdinalIgnoreCase);
                    }
                    catch (Exception ex) { Logger.Warn("rule layer standard: " + ex.Message); }
                    DateTime? opened = set.Updated;   // giờ sửa của bản đang mở: lưu mà thư mục có bản mới hơn thì hỏi (FB-4 R6)
                    var w = new RuleReviewWindow(set, isNew, s => SaveRuleSet(pid, s, opened), layers, o => RuleLogic.SuggestLayers(o, layers, meanings, ab),
                        r => OpenRuleSource(r, FoldersOf(_projects.Get(pid))), Ui.Resources);
                    w.NameCheck = name =>
                    {
                        var other = RuleExport.DuplicateOf(Rules(_projects.Get(pid) ?? p).All(), set.Id, name);
                        return other == null ? null : RuleExport.DuplicateMessage(other);
                    };
                    _ruleWindow = w;
                    w.Closed += (s, e) => { if (ReferenceEquals(_ruleWindow, w)) _ruleWindow = null; };
                    ShowModeless(w);
                });
            });
        }

        private string SaveRuleSet(string projectId, RuleSet set, DateTime? opened = null)
        {
            var p = _projects.Get(projectId);
            if (p == null) return "Dự án không còn.";
            var store = Rules(p);
            var all = store.All();
            var dup = RuleExport.DuplicateOf(all, set.Id, set.Name);
            if (dup != null) return RuleReviewWindow.NameErrorPrefix + RuleExport.DuplicateMessage(dup);
            var current = all.FirstOrDefault(x => x.Id == set.Id);
            // bảng duyệt chỉ sửa quy tắc: giữ bảng khớp đối tượng của bộ (FB-15 đợt 2)
            if (set.Origin == null) set.Origin = current?.Origin;
            if (current != null && set.Objects.Count == 0) { set.Objects.AddRange(current.Objects); set.SeenNames.AddRange(current.SeenNames); }
            if (current?.ReviewReason != null && RuleSet.ContentHash(current) == RuleSet.ContentHash(set))
            {
                // xem lại bản máy khác sửa, không đổi gì: duyệt để dùng trên máy này, không ghi lại thư mục dùng chung
                try { store.Approve(current); }
                catch (Exception ex) { return "Không lưu được: " + ErrorText.Reason(ex); }
                if (_transcript != null && _transcript.ProjectId == projectId) { _transcript.RulesOff.Remove(set.Id); SaveTranscript(); }
                ShowRuleBar(p);
                Ui.ShowDone(new DoneItem { Title = "Đã duyệt bộ quy tắc", Summary = $"\"{set.Name}\" dùng được trên máy này và đã bật cho đoạn chat." });
                return null;
            }
            string changed = null;
            try { changed = store.ChangedSince(set.Id, opened); } catch (Exception) { }
            if (changed != null && System.Windows.MessageBox.Show(changed, "ClaudeCAD — bộ quy tắc", System.Windows.MessageBoxButton.YesNo,
                    System.Windows.MessageBoxImage.Warning) != System.Windows.MessageBoxResult.Yes)
                return "Chưa lưu: bộ quy tắc vừa được sửa ở nơi khác. Đóng bảng này rồi mở lại để xem bản mới.";
            set.ExportName = all.FirstOrDefault(x => x.Id == set.Id)?.ExportName;   // tên file đang có: đổi tên thì xóa đúng file cũ
            try { store.SaveBackup(set, Environment.MachineName, DateTime.UtcNow); }
            catch (Exception ex) { return "Không lưu được: " + ErrorText.Reason(ex); }
            if (_transcript != null && _transcript.ProjectId == projectId)
            {
                _transcript.RulesOff.Remove(set.Id);
                SaveTranscript();
            }
            Logger.Info($"rule set saved: {set.Rules.Count} rule(s)");
            TellProject(projectId, $"Bộ quy tắc \"{set.Name}\"");
            ShowRuleBar(p);
            ExportRuleSet(p, set);
            return null;
        }

        // ------------------------------------------------------------------ thư mục file quy tắc (FB-3)

        /// <summary>
        /// Ghi bộ quy tắc vào "&lt;thư mục đầu tiên của dự án&gt;\Quy tắc ClaudeCAD": &lt;tên&gt;.quytac.json (máy đọc) + .docx / .pdf / .md
        /// (bản xem). Chạy ở luồng nền (thư mục có thể trên ổ mạng); lỗi chỉ báo một dòng, bản dự phòng %AppData% vẫn còn và
        /// được ghi lại vào thư mục ở lần mở dự án sau (MigrateRules).
        /// </summary>
        private void ExportRuleSet(WorkProject p, RuleSet set)
        {
            if (p == null || set == null || !FolderGate.Enabled) return;
            var store = Rules(p);
            if (store.WriteFolder == null) { Ui.ShowDone(new DoneItem { Title = "Đã lưu bộ quy tắc", Summary = $"\"{set.Name}\" ({set.Rules.Count} quy tắc), chỉ trên máy này vì dự án chưa có thư mục." }); return; }
            var copy = RuleSet.FromJson(set.ToJson());
            copy.ExportName = set.ExportName;
            Task.Run(() =>
            {
                try
                {
                    var res = store.SaveToFolder(copy, RuleExport.FindFont());
                    Logger.Info($"rule files written: {res.Written.Count}, removed {res.Removed.Count}");
                    Ui.Enqueue(() => Ui.ShowDone(new DoneItem
                    {
                        Glyph = res.Note == null ? "✓" : "⚠", Title = "Đã lưu bộ quy tắc", Summary = $"\"{copy.Name}\" · {copy.Rules.Count} quy tắc, trong thư mục \"{RuleExport.FolderName}\" của dự án." + (res.Note != null ? " " + res.Note : ""),
                        Rows = res.Written.Select(f => new AskRow("• " + Path.GetFileName(f))).ToList(),
                    }));
                }
                catch (Exception ex)
                {
                    Logger.Warn("rule files: " + ex.Message);
                    _rulesMigrated.Remove(p.Id);   // mở dự án lần sau thì ghi lại
                    Ui.Enqueue(() => Ui.ShowToast("Không ghi được bộ quy tắc vào thư mục dự án (" + ErrorText.Reason(ex) + "). Đã lưu trên máy này; lần mở dự án sau sẽ ghi lại vào thư mục.", ChatControl.ToastKind.Warning, 8));
                }
            });
        }

        /// <summary>Ghi lại file của mọi bộ đã duyệt vào thư mục dự án.</summary>
        private void ExportRuleSetNow()
        {
            var p = CurrentProject();
            var sets = p == null ? new List<RuleSet>() : Rules(p).All();
            foreach (var s in sets.Where(x => x.ReviewReason != null)) Ui.ShowToast(s.ReviewReason + " Xem lại rồi Lưu trước khi xuất.", ChatControl.ToastKind.Warning, 8);
            var ok = sets.Where(x => x.ReviewReason == null).ToList();
            if (ok.Count == 0 && sets.Count == 0) Ui.ShowToast("Dự án chưa có bộ quy tắc nào.", ChatControl.ToastKind.Info);
            foreach (var s in ok) ExportRuleSet(p, s);
        }

        /// <summary>ext = null: mở thư mục quy tắc; ".docx" / ".pdf" / ".md": mở file của bộ đang chọn bằng chương trình mặc định.</summary>
        private void OpenRuleFiles(string id, string ext)
        {
            var p = CurrentProject();
            string folder = p == null ? null : Rules(p).WriteFolder;
            var set = p == null || id == null ? null : Rules(p).Get(id);
            string target = ext == null
                ? (folder != null && Directory.Exists(folder) ? folder : null)
                : RuleExport.FileOf(folder, set?.ExportName, ext);
            if (target == null)
            {
                Ui.ShowToast("Chưa có file quy tắc trong thư mục dự án: bấm chip 📏 ▸ Xuất file quy tắc vào thư mục dự án.", ChatControl.ToastKind.Info, 6);
                return;
            }
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true }); }
            catch (Exception ex) { Ui.ShowToast("Không mở được: " + ErrorText.Reason(ex), ChatControl.ToastKind.Error); }
        }

        private void OpenRuleSource(Rule r, FolderSet set)
        {
            if (string.IsNullOrEmpty(r.SourcePath)) { Ui.ShowToast("Quy tắc này không có file nguồn.", ChatControl.ToastKind.Info); return; }
            OpenHit(new SearchHit { VPath = r.SourcePath, File = Path.GetFileName(r.SourcePath), Label = r.Source, Matched = r.SourceText.Length > 60 ? r.SourceText.Substring(0, 60) : r.SourceText, Title = r.Source }, set);
        }

        // ------------------------------------------------------------------ vẽ theo quy tắc

        /// <summary>Quy tắc liên quan tới tin (chỉ những quy tắc này được gửi, đỡ tốn lượt).</summary>
        private void AddRulesToContext(Dictionary<string, object> ctx, string text)
        {
            try
            {
                var set = ActiveRuleSet();
                if (set == null) return;
                var rel = RuleLogic.ForMessage(set, text, out var others);
                if (rel.Count == 0) return;
                var rules = new Dictionary<string, object> { ["name"] = set.Name, ["text"] = RuleLogic.FormatForClaude(rel), ["total"] = set.Rules.Count(r => r.Enabled) };
                if (others.Count > 0) rules["others"] = string.Join(", ", others);
                // FB-3 Q1: chỗ bộ quy tắc khác chuẩn của skill (quy tắc thắng); báo cậu một lần mỗi đoạn chat
                var conflicts = new List<string>();
                RuleSkillConflicts.Apply(TurnStandardWithProject(LoadStandard(ChatSkills())), set.Rules, conflicts);
                if (conflicts.Count > 0)
                {
                    rules["conflicts"] = string.Join("\n", conflicts);
                    string key = (_transcript?.SessionId ?? _transcript?.DrawingKey ?? "") + "|" + set.Id + "|" + string.Join("|", conflicts);
                    if (_ruleConflictsShown.Add(key))
                        Ui.ShowToast($"Bộ quy tắc \"{set.Name}\" khác skill / bản vẽ gốc ở {conflicts.Count} chỗ — CAD làm theo bộ quy tắc. "
                            + conflicts[0] + (conflicts.Count > 1 ? $" (và {conflicts.Count - 1} chỗ khác)" : ""), ChatControl.ToastKind.Info, 10);
                }
                ctx["rules"] = rules;
                Logger.Info($"rules sent with message: {rel.Count}/{set.Rules.Count}, conflicts with skill {conflicts.Count}");
            }
            catch (Exception ex) { Logger.Warn("rules context: " + ex.Message); }
        }
    }
}
