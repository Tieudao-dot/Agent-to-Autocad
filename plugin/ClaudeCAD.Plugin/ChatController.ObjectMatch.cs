using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Autodesk.AutoCAD.ApplicationServices;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: bảng khớp đối tượng của bộ quy tắc với layer / block (FB-15 đợt 2).
    public sealed partial class ChatController
    {
        /// <summary>
        /// Đối tượng đã thử trong phiên này mà chưa có kết quả (cậu bấm Để sau, hoặc không đoán được) → tên layer / block lúc đó. Không
        /// hỏi lại ở mỗi lượt; chỉ thử lại khi bản vẽ có thêm tên gần với đối tượng.
        /// </summary>
        private readonly Dictionary<string, HashSet<string>> _matchTried = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        private bool Tried(RuleSet set, string obj, List<DrawingName> names) =>
            _matchTried.TryGetValue(set.Id + "|" + TextMatch.Fold(obj), out var then) && RuleLogic.SuggestLayers(obj, names.Select(n => n.Name).Where(n => !then.Contains(n))).Count == 0;

        private void MarkTried(RuleSet set, string obj, List<DrawingName> names) =>
            _matchTried[set.Id + "|" + TextMatch.Fold(obj)] = new HashSet<string>(names.Select(n => n.Name), StringComparer.OrdinalIgnoreCase);
        /// <summary>Đề xuất AI đã có trong phiên (theo bộ + đối tượng + danh sách tên): không hỏi AI hai lần cho cùng một bản vẽ.</summary>
        private readonly Dictionary<string, Dictionary<string, (ObjectMap map, string why)>> _matchProposals = new Dictionary<string, Dictionary<string, (ObjectMap map, string why)>>(StringComparer.Ordinal);

        private List<string> AbsentIn(RuleSet set)
        {
            string prefix = set.Id + "|";
            return _transcript?.AbsentObjects.Where(x => x.StartsWith(prefix, StringComparison.Ordinal)).Select(x => x.Substring(prefix.Length)).ToList() ?? new List<string>();
        }

        /// <summary>
        /// Trước khi đo: còn đối tượng chưa biết nằm ở đâu thì hỏi. next chạy với bộ quy tắc mới nhất, kể cả khi cậu bấm Để sau.
        /// Người dùng gõ tin khác thay vì trả lời thì next không chạy (lượt sau hỏi và kiểm lại).
        /// </summary>
        private void MatchObjects(RuleSet set, DrawingRead read, bool all, Func<bool> current, Action<RuleSet> next, bool afterTurn = false)
        {
            var project = CurrentProject();
            var names = ObjectMatch.Inventory(read.Shapes);
            var need = all
                ? set.Rules.Where(r => r.Enabled && r.Measurable).SelectMany(RuleLogic.ObjectsOf).GroupBy(TextMatch.Fold).Select(g => g.First()).ToList()
                : ObjectMatch.Needed(set, read.Shapes, names, AbsentIn(set)).Where(o => !Tried(set, o, names)).ToList();
            if (project == null || need.Count == 0 || names.Count == 0) { next(set); return; }
            Ui.SetToolStatus($"CAD đang tìm {need.Count} đối tượng của bộ quy tắc trong bản vẽ…");
            string cacheKey = set.Id + "|" + string.Join("|", need) + "|" + string.Join("|", names.Select(n => n.Label));
            Task.Run(async () =>
            {
                Dictionary<string, (ObjectMap map, string why)> ai;
                lock (_matchProposals) _matchProposals.TryGetValue(cacheKey, out ai);
                if (ai == null)
                {
                    try
                    {
                        var r = await AskAsync("objects", ObjectMatch.ForAi(set, need, names), null, CancellationToken.None).ConfigureAwait(false);
                        ai = ObjectMatch.FromAi(r.TryGetValue("rules", out var rows) ? rows as List<object> : null, need, names);
                        lock (_matchProposals) _matchProposals[cacheKey] = ai;
                    }
                    catch (Exception ex) { Logger.Warn("object match: " + ex.Message); ai = new Dictionary<string, (ObjectMap, string)>(); }   // vẫn hỏi, đề xuất đoán theo tên
                }
                Logger.Info($"object match: {need.Count} object(s), {ai.Count} proposed");
                MainThread.Post(() => Guard("object match", () =>
                {
                    if (!current()) return;
                    Ui.SetToolStatus("");
                    var q = new ObjectMatchAsk { Names = names };
                    RememberPlaces(read, names.SelectMany(n => n.Handles));
                    foreach (var o in need)
                    {
                        string key = TextMatch.Fold(o);
                        bool proposed = ai.TryGetValue(key, out var a);
                        var have = all ? ObjectMatch.MapOf(o, set.Objects) : null;   // sửa bảng khớp: hiện cái đang dùng
                        var guess = proposed ? a.map : ObjectMatch.Guess(o, names);
                        // không đoán được: để ở nhóm "Không kiểm được", không bắt cậu chọn từng cái; muốn chọn thì vào menu 📏
                        if (!all && guess == null) { MarkTried(set, o, names); continue; }
                        var rules = set.Rules.Where(r => r.Enabled && r.Measurable && RuleLogic.ObjectsOf(r).Any(x => TextMatch.Fold(x) == key)).ToList();
                        var main = rules.Where(r => TextMatch.Fold(r.Object) == key && r.Layers.Count > 0).ToList();   // layer ghi trong quy tắc là của đối tượng chính
                        if (all && have == null && main.Count > 0) have = new ObjectMap { Object = o, Layers = main.SelectMany(r => r.Layers).Distinct(StringComparer.OrdinalIgnoreCase).ToList() };
                        q.Items.Add(new ObjectMatchAsk.Item
                        {
                            Sure = proposed && ObjectMatch.Sure(a.map, o, names),
                            Object = o, Proposal = have ?? guess, Why = have != null ? "Đang dùng cho bộ quy tắc này." : proposed ? a.why : "Đoán theo tên, chưa hỏi được CAD.",
                            Rules = rules.Take(8).Select(r => (TextMatch.Fold(r.Object) == key ? "" : r.Object + ": ") + r.Param + " " + RuleLogic.Condition(r) + (r.Source.Length > 0 ? " [" + r.Source + "]" : "")).ToList(),
                        });
                    }
                    if (q.Items.Count == 0) { next(set); return; }
                    if (!all && _turnAuto && AutoOn) { next(AcceptGuesses(set, q.Items)); return; }   // FB-24
                    if (!all && afterTurn && !_settings.AskCareful && q.Items.Any(i => i.Sure))   // FB-26: chỗ khá chắc không hỏi, ghi vào báo cáo
                    {
                        set = AcceptGuesses(set, q.Items.Where(i => i.Sure));
                        q.Items.RemoveAll(i => i.Sure);
                        if (q.Items.Count == 0) { next(set); return; }
                    }
                    _trayAttention = "cần cậu xác nhận đối tượng của bộ quy tắc";
                    q.Done = (maps, absent, finished) => Guard("object match", () =>
                    {
                        if (!finished) foreach (var i in q.Items.Skip(maps.Count + absent.Count)) MarkTried(set, i.Object, names);
                        var saved = SaveObjectMatch(project, set, maps, absent, names, add: !all) ?? set;
                        if (current()) next(saved);
                        else if (afterTurn && Parallel && !_busy) CheckDrawing();   // luồng khác đã chạy xen vào: kiểm lại bản vẽ hiện tại
                    });
                    Ui.AddObjectMatch(q);
                    EndFinish();   // chờ cậu trả lời: luồng khác chạy được
                }));
            });
        }

        private RuleSet SaveObjectMatch(WorkProject project, RuleSet set, List<ObjectMap> maps, List<string> absent, List<DrawingName> names, bool add)
        {
            if (maps.Count + absent.Count == 0) return null;
            var mine = _transcript;
            if (mine != null)
            {
                foreach (var m in maps) mine.AbsentObjects.Remove(set.Id + "|" + m.Key);
                var answered = new HashSet<string>(maps.Select(m => m.Key).Concat(absent.Select(TextMatch.Fold)));
                mine.AutoMaps.RemoveAll(m => answered.Contains(m.Key));   // cậu đã trả lời: bỏ phần CAD tự đoán
                foreach (var o in absent) { string k = set.Id + "|" + TextMatch.Fold(o); if (!mine.AbsentObjects.Contains(k)) mine.AbsentObjects.Add(k); }
                string note = "Đối tượng của bộ quy tắc \"" + set.Name + "\":\n" + string.Join("\n", maps.Select(m => $"• {m.Object} → {m.Describe()}").Concat(absent.Select(o => $"• {o} → không có trong bản vẽ này")));
                Ui.AddNote(note);
                mine.Entries.Add(new ChatEntry { Role = "note", Text = note });
                SaveTranscript();
            }
            // lưu vào từng bộ có đối tượng đó (nhiều bộ cùng bật, FB-19)
            var store = Rules(project);
            var sets = ActiveSets();
            var keys = new HashSet<string>(maps.Select(m => m.Key).Concat(absent.Select(TextMatch.Fold)));
            var copies = new List<RuleSet>();
            foreach (var target in sets)
            {
                var own = new HashSet<string>(target.Rules.SelectMany(RuleLogic.ObjectsOf).Select(TextMatch.Fold));
                if (!own.Overlaps(keys)) continue;
                // mỗi bộ một bản riêng: Apply gộp thẳng vào danh sách của map
                ObjectMatch.Apply(target, maps.Where(m => own.Contains(m.Key)).Select(m => ObjectMap.FromJson(m.ToJson())), names, add);
                try { store.SaveBackup(target, Environment.MachineName, DateTime.UtcNow); copies.Add(RuleSet.FromJson(target.ToJson())); }
                catch (Exception ex) { Ui.AddNote($"⚠ Không lưu được phần khớp đối tượng của bộ \"{target.Name}\": " + ErrorText.Reason(ex) + ". Chỉ dùng cho lần kiểm này.", true); }
            }
            if (copies.Count > 0) TellProject(project.Id, "Phần khớp đối tượng với layer / block");
            if (store.WriteFolder != null && copies.Count > 0)
                Task.Run(() =>
                {
                    try { foreach (var c in copies) store.SaveToFolder(c, RuleExport.FindFont()); }
                    catch (Exception ex)
                    {
                        Logger.Warn("object match files: " + ex.Message);
                        _rulesMigrated.Remove(project.Id);
                        Ui.Enqueue(() => Ui.ShowToast("Chưa ghi được phần khớp đối tượng vào thư mục dự án (" + ErrorText.Reason(ex) + "). Đã lưu trên máy này; lần mở dự án sau sẽ ghi lại.", ChatControl.ToastKind.Warning, 8));
                    }
                });
            return RuleGroup.Merge(sets, RuleChoicesFor(sets));
        }

        /// <summary>Menu 📏 ▸ Khớp đối tượng với layer / block…: xem lại và sửa bảng khớp của bộ đang dùng.</summary>
        private void EditObjectMatch()
        {
            var set = ActiveRuleSet();
            if (set == null) { Ui.ShowToast("Chưa bật bộ quy tắc nào.", ChatControl.ToastKind.Info); return; }
            if (_busy) { Ui.ShowToast("CAD đang làm, chờ xong lượt rồi mở.", ChatControl.ToastKind.Info); return; }
            if (!set.Rules.Any(r => r.Enabled && r.Measurable)) { Ui.ShowToast("Bộ này không có quy tắc nào đo được.", ChatControl.ToastKind.Info); return; }
            MainThread.Post(() => Guard("object match", () =>
            {
                var read = ReadShapes(ActiveDoc, null);
                if (read.Error != null || read.Shapes.Count == 0) { Ui.ShowToast(read.Error != null ? "Không đọc được bản vẽ: " + read.Error : "Bản vẽ chưa có đối tượng nào.", ChatControl.ToastKind.Info); return; }
                int seq = _turnSeq, gen = _chatGen;
                MatchObjects(set, read, true, () => !_busy && seq == _turnSeq && gen == _chatGen, s => Ui.ShowToast("Đã lưu phần khớp đối tượng của bộ \"" + s.Name + "\".", ChatControl.ToastKind.Success));
            }));
        }
    }
}
