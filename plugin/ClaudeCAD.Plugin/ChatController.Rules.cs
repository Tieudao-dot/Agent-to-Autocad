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
            ui.RuleSetToggled += on => Guard("rules", () => ToggleRules(on));
            ui.RuleSetMenuRequested += () => Guard("rules", ShowRuleSetMenu);
            ui.RuleSetChosen += id => Guard("rules", () => ChooseRuleSet(id));
            ui.RuleSetEditRequested += () => Guard("rules", EditRuleSet);
            ui.CheckDrawingRequested += () => Guard("rules", CheckDrawing);
            ui.RuleFilesRequested += ext => Guard("rules", () => OpenRuleFiles(ext));
            ui.RuleExportRequested += () => Guard("rules", ExportRuleSetNow);
            InitRuleImport(ui);   // FB-13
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
        /// FB-4 R5: gắn dự án vào đoạn chat chưa chọn bộ nào (bản vẽ mới): KHÔNG bật bộ nào, chỉ ghi chú các bộ dự án đang có.
        /// </summary>
        private void AnnounceProjectRules(WorkProject p)
        {
            if (p == null || _transcript == null || !string.IsNullOrEmpty(_transcript.RuleSetId)) return;
            ScanRules(false);   // FB-13: thẻ có nút "Dùng" cho từng bộ
        }

        /// <summary>Bộ quy tắc đang chọn của đoạn chat (null = không dùng).</summary>
        private RuleSet CurrentRuleSet(WorkProject p = null)
        {
            p = p ?? CurrentProject();
            if (p == null || _transcript == null || string.IsNullOrEmpty(_transcript.RuleSetId)) return null;
            return Rules(p).Get(_transcript.RuleSetId);
        }

        /// <summary>Bộ quy tắc đang chọn VÀ đang bật cho đoạn chat (dùng khi vẽ / kiểm).</summary>
        private RuleSet ActiveRuleSet()
        {
            if (!FolderGate.Enabled || _transcript == null || !_transcript.RulesOn) return null;
            var set = CurrentRuleSet();
            if (set?.ReviewReason != null)
            {
                // máy khác vừa sửa / chưa duyệt trên máy này: không gửi kèm, không kiểm cho tới khi cậu xem lại (rà code 22/12)
                if (_ruleReviewShown.Add(set.Id + "|" + RuleSet.ContentHash(set)))
                    Ui.Enqueue(() => Ui.ShowToast(set.ReviewReason + " Chưa dùng bộ này khi vẽ / kiểm: bấm chip 📏 ▸ Xem lại và dùng.", ChatControl.ToastKind.Warning, 12));
                return null;
            }
            return set;
        }

        private readonly HashSet<string> _ruleReviewShown = new HashSet<string>(StringComparer.Ordinal);

        private void ShowRuleBar(WorkProject p)
        {
            if (p == null) { Ui.SetRuleBar(false, null, false, 0, 0); return; }
            MigrateRules(p);
            var sets = Rules(p).All();
            var cur = sets.FirstOrDefault(s => s.Id == _transcript?.RuleSetId);
            Ui.SetRuleBar(true, cur?.Name, cur != null && _transcript.RulesOn && cur.ReviewReason == null, cur?.Rules.Count(r => r.Enabled) ?? 0, sets.Count, cur?.ReviewReason);
        }

        private void ToggleRules(bool on)
        {
            if (_transcript == null) return;
            _transcript.RulesOn = on;
            SaveTranscript();
            ShowRuleBar(CurrentProject());
        }

        private void ShowRuleSetMenu()
        {
            var p = CurrentProject();
            if (p == null) return;
            Ui.ShowRuleSetMenu(Rules(p).All().Select(s => new KeyValuePair<string, string>(s.Id, s.Name + " (" + s.Rules.Count + ")" + (s.ReviewReason != null ? " ⚠ cần xem lại" : ""))).ToList(), _transcript?.RuleSetId);
        }

        private void ChooseRuleSet(string id)
        {
            var p = CurrentProject();
            if (p == null || _transcript == null) return;
            _transcript.RuleSetId = id;
            _transcript.RulesOn = id != null;
            SaveTranscript();
            p.ActiveRuleSet = id;
            _projects.Save(p);
            ShowRuleBar(p);
            // bộ chưa duyệt trên máy này (máy khác tạo / sửa): mở bảng duyệt ngay; chưa Lưu thì chưa dùng
            var set = id == null ? null : Rules(p).Get(id);
            if (set?.ReviewReason != null)
            {
                Ui.ShowToast(set.ReviewReason + " Xem bảng rồi bấm Lưu để dùng.", ChatControl.ToastKind.Warning, 10);
                OpenRuleWindow(p, set, false);
            }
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
            if (!FolderGate.Enabled) throw new InvalidOperationException("Tính năng Thư mục làm việc đang tắt");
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
            cache[key] = items;
            SaveMeaningsCache(cache);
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
            foreach (var h in hits.Take(20))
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
                    var set = new RuleSet { Id = RuleLogic.NewId(), Name = SuggestSetName(p, hits) };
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

        private void EditRuleSet()
        {
            var p = CurrentProject();
            var set = CurrentRuleSet(p);
            if (p == null || set == null) return;
            OpenRuleWindow(p, set, false);
        }

        /// <summary>Lấy tên layer bản vẽ đang mở (luồng chính AutoCAD) rồi mở bảng duyệt.</summary>
        private void OpenRuleWindow(WorkProject p, RuleSet set, bool isNew)
        {
            MainThread.Post(() =>
            {
                List<string> layers;
                try { layers = Interaction.LayerRows(AcApp.DocumentManager.MdiActiveDocument).Select(l => l.Name).ToList(); }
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
            if (current?.ReviewReason != null && RuleSet.ContentHash(current) == RuleSet.ContentHash(set))
            {
                // xem lại bản máy khác sửa, không đổi gì: duyệt để dùng trên máy này, không ghi lại thư mục dùng chung
                try { store.Approve(current); }
                catch (Exception ex) { return "Không lưu được: " + ErrorText.Reason(ex); }
                if (_transcript != null && _transcript.ProjectId == projectId) { _transcript.RuleSetId = set.Id; _transcript.RulesOn = true; SaveTranscript(); }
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
                _transcript.RuleSetId = set.Id;
                _transcript.RulesOn = true;
                SaveTranscript();
            }
            p.ActiveRuleSet = set.Id;
            _projects.Save(p);
            Logger.Info($"rule set saved: {set.Rules.Count} rule(s)");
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

        private void ExportRuleSetNow()
        {
            var p = CurrentProject();
            var set = CurrentRuleSet(p);
            if (set == null) { Ui.ShowToast("Chưa chọn bộ quy tắc nào.", ChatControl.ToastKind.Info); return; }
            if (set.ReviewReason != null) { Ui.ShowToast(set.ReviewReason + " Xem lại (Sửa bộ quy tắc…) rồi Lưu trước khi xuất.", ChatControl.ToastKind.Warning, 8); return; }
            ExportRuleSet(p, set);
        }

        /// <summary>ext = null: mở thư mục quy tắc; ".docx" / ".pdf" / ".md": mở file của bộ đang chọn bằng chương trình mặc định.</summary>
        private void OpenRuleFiles(string ext)
        {
            var p = CurrentProject();
            string folder = p == null ? null : Rules(p).WriteFolder;
            var set = CurrentRuleSet(p);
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

        /// <summary>Sau lượt có vẽ: kiểm nhanh các đối tượng vừa tạo / sửa theo bộ quy tắc đang bật.</summary>
        /// <remarks>
        /// Chỉ quy tắc đo TỪNG đối tượng (rộng / dài / bán kính / diện tích / chiều cao chữ) trên phần vừa vẽ; quy tắc đếm và khoảng
        /// thông thủy cần cả bản vẽ nên để nút Kiểm tra bản vẽ (RuleCheck.Run perObjectOnly). doc = bản vẽ của lượt, không phải
        /// bản vẽ đang mở lúc kiểm (cậu có thể đã chuyển bản vẽ).
        /// </remarks>
        private void CheckTurnAgainstRules(HashSet<string> handles, Autodesk.AutoCAD.ApplicationServices.Document doc)
        {
            if (handles == null || handles.Count == 0 || doc == null) return;
            var set = ActiveRuleSet();
            if (set == null || !set.Rules.Any(r => r.Enabled && r.Measurable && r.Layers.Count > 0)) return;
            var list = handles.ToList();
            MainThread.Post(() => RunCheck(doc, set, list, "phần vừa vẽ", quiet: true));
        }

        // ------------------------------------------------------------------ kiểm bản vẽ theo quy tắc

        public const int MaxCheckEntities = 60000;

        /// <summary>Nút "Kiểm tra bản vẽ": đối tượng đang chọn, hoặc cả không gian model nếu không chọn gì.</summary>
        private void CheckDrawing()
        {
            var set = ActiveRuleSet();
            if (set == null) { Ui.ShowToast("Chưa bật bộ quy tắc nào.", ChatControl.ToastKind.Info); return; }
            if (_busy) { Ui.ShowToast("CAD đang làm, chờ xong lượt rồi kiểm.", ChatControl.ToastKind.Info); return; }
            MainThread.Post(() =>
            {
                List<string> picked = null;
                string where = "cả bản vẽ";
                var doc = AcApp.DocumentManager.MdiActiveDocument;
                try
                {
                    var sel = doc?.Editor.SelectImplied();
                    if (sel != null && sel.Status == PromptStatus.OK && sel.Value != null && sel.Value.Count > 0)
                    {
                        picked = sel.Value.GetObjectIds().Select(id => id.Handle.ToString()).ToList();
                        where = picked.Count + " đối tượng đang chọn";
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warn("rule check: selection: " + ex.Message);
                    where = "cả bản vẽ (không đọc được phần đang chọn)";
                }
                RunCheck(doc, set, picked, where, quiet: false);
            });
        }

        /// <summary>Luồng chính AutoCAD. handles = null → cả model space.</summary>
        private void RunCheck(Autodesk.AutoCAD.ApplicationServices.Document doc, RuleSet set, List<string> handles, string where, bool quiet)
        {
            if (doc == null || doc.IsDisposed) { if (!quiet) Ui.ShowToast("Không có bản vẽ nào đang mở.", ChatControl.ToastKind.Info); return; }
            var db = doc.Database;
            var shapes = new List<VShape>();
            bool truncated = false;
            try
            {
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    IEnumerable<ObjectId> ids;
                    if (handles != null)
                    {
                        var l = new List<ObjectId>();
                        foreach (var h in handles)
                        {
                            try
                            {
                                if (long.TryParse(h, System.Globalization.NumberStyles.HexNumber, null, out var hv) && db.TryGetObjectId(new Handle(hv), out var id) && !id.IsErased) l.Add(id);
                            }
                            catch (Exception) { }
                        }
                        ids = l;
                    }
                    else
                    {
                        var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                        ids = ms.Cast<ObjectId>();
                    }
                    foreach (var id in ids)
                    {
                        if (shapes.Count >= MaxCheckEntities) { truncated = true; break; }
                        if (!(tr.GetObject(id, OpenMode.ForRead) is Entity e)) continue;
                        try { shapes.Add(DrawingService.ToShape(e)); } catch (Exception) { }
                    }
                    tr.Commit();
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("rule check: " + ex.Message);
                if (!quiet) Ui.ShowToast("Không đọc được bản vẽ để kiểm: " + ErrorText.Reason(ex), ChatControl.ToastKind.Warning);
                return;
            }
            var units = db.Insunits;
            double mmPerUnit = MmPerUnit(units);
            double? scale = DrawingStandard.ScaleDenominator(_settings.Scale);
            // đo (khoảng thông thủy là O(n²)) ở luồng nền: AutoCAD không đứng; chỉ việc đọc đối tượng ở trên chạy luồng chính
            Task.Run(() =>
            {
                var rep = RuleCheck.Run(shapes, set.Rules, mmPerUnit, scale, perObjectOnly: quiet);
                if (truncated) rep.Notes.Add($"Chỉ đọc {MaxCheckEntities} đối tượng đầu: chọn một vùng rồi kiểm lại.");
                if (units == UnitsValue.Undefined)
                    rep.Notes.Add("Bản vẽ chưa đặt đơn vị (INSUNITS = 0): coi 1 đơn vị = 1 mm. Nếu bản vẽ vẽ theo mét / cm, gõ lệnh INSUNITS đặt 6 (m) / 5 (cm) rồi kiểm lại.");
                Logger.Info($"rule check ({(quiet ? "turn" : "button")}): {rep.Checked} measured, {rep.Violations.Count} violation(s), {rep.Unchecked.Count} unchecked");
                if (quiet && rep.Violations.Count == 0) return;   // sau lượt: chỉ báo khi có vi phạm
                if (quiet) rep.Notes.Add("Kiểm nhanh sau lượt chỉ đo từng đối tượng vừa vẽ; quy tắc đếm / khoảng thông thủy: bấm Kiểm tra bản vẽ.");
                string text = RuleCheck.Summary(rep, set.Name, where);
                var zoom = rep.Violations.SelectMany(v => v.Handles).Distinct().Take(200).ToList();
                if (!quiet) Ui.ShowDone(new DoneItem
                {
                    Turn = true, Glyph = rep.Violations.Count == 0 ? "✓" : "⚠", Title = "Kiểm tra bản vẽ xong", Summary = text.Split('\n')[0].Replace("📏 ", ""), Zoom = zoom,
                    Rows = rep.Violations.Select(v => new AskRow("• " + v.Message, handles: v.Handles.ToList())).Concat(rep.Unchecked.Select(u => new AskRow($"Không kiểm được: {RuleLogic.Describe(u.Key)}: {u.Value}", muted: true))).ToList(),
                });
                Ui.AddRuleCheckResult(text, zoom, rep.Violations.Select(v => (v.Message, v.Handles.ToList())).ToList(),
                    rep.Violations.Count > 0 ? (Action)(() => AskClaudeToFix(set, rep)) : null);
            });
        }

        private static double MmPerUnit(UnitsValue u)
        {
            switch (u)
            {
                case UnitsValue.Centimeters: return 10;
                case UnitsValue.Meters: return 1000;
                case UnitsValue.Inches: return 25.4;
                case UnitsValue.Feet: return 304.8;
                case UnitsValue.Decimeters: return 100;
                default: return 1;
            }
        }

        /// <summary>"Nhờ Claude sửa": chỉ khi cậu bấm; chèn yêu cầu vào ô nhập để cậu xem rồi gửi.</summary>
        private void AskClaudeToFix(RuleSet set, RuleCheckReport rep)
        {
            var sb = new StringBuilder("Sửa các vi phạm bộ quy tắc \"" + set.Name + "\" sau (chỉ sửa đúng các đối tượng này, giữ nguyên phần khác):\n");
            foreach (var g in rep.Violations.GroupBy(v => v.Rule).Take(10))
            {
                sb.Append("- ").Append(RuleLogic.Describe(g.Key)).Append(":\n");
                foreach (var v in g.Take(8)) sb.Append("   • ").Append(v.Message).Append(" (handle ").Append(string.Join(", ", v.Handles)).Append(")\n");
            }
            Ui.SetInputText(sb.ToString());
        }
    }
}
