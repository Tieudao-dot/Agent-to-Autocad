using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Autodesk.AutoCAD.ApplicationServices;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.Ipc;
using ClaudeCAD.Plugin.Sidecar;
using ClaudeCAD.Plugin.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: macros, templates, skill drafts and plans.
    public sealed partial class ChatController
    {
        // ================================================================= v0.6: macros

        /// <summary>%AppData%\ClaudeCAD\macros: per user, survives plugin updates.</summary>
        private static string MacrosRoot =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClaudeCAD", "macros");

        private void SaveMacro(ChatEntry entry, string name)
        {
            if (_macroStore == null) _macroStore = new MacroStore(MacrosRoot);
            if (entry == null || !_turnMacros.TryGetValue(entry, out var calls))
            {
                Ui.AddNote("Không còn dữ liệu thao tác của lượt này để lưu macro (chỉ lưu được các lượt từ khi mở khung chat).", true);
                return;
            }
            var m = new Macro
            {
                Name = name.Trim(),
                Description = UserTextBefore(entry),
                Drawing = _transcript?.DrawingName ?? "",
                Calls = calls.Select(c => new MacroCall { Tool = c.Tool, Params = (Dictionary<string, object>)MacroLogic.DeepCopy(c.Params), ResultHandles = c.ResultHandles.ToList() }).ToList(),
            };
            m.BasePoint = BasePointOf(AcApp.DocumentManager.MdiActiveDocument, MacroLogic.CreatedHandles(m));
            if (_macroStore.Exists(m.Name))
            {
                var answer = System.Windows.MessageBox.Show($"Đã có macro \"{m.Name}\". Thay bằng lượt này?", "ClaudeCAD — macro", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question);
                if (answer != System.Windows.MessageBoxResult.Yes) { Ui.SetToolStatus("Giữ nguyên macro cũ."); return; }
            }
            try { _macroStore.Save(m); }
            catch (Exception ex) { Ui.AddErrorCard("Không lưu được macro: " + ErrorText.Reason(ex), false); return; }
            var external = MacroLogic.ExternalHandles(m);
            Ui.AddNote($"✓ Đã lưu macro \"{m.Name}\" ({MacroLogic.Describe(m)}). Bấm Macro ▸ ▶ Chạy để vẽ lại mà không cần CAD"
                + (m.BasePoint != null ? ", hoặc 📍 Tại điểm để đặt ở chỗ khác." : ".")
                + (external.Count > 0 ? $" Lưu ý: macro dùng {external.Count} đối tượng có sẵn trong bản vẽ này; ở bản vẽ khác các lệnh đó sẽ báo lỗi." : ""));
            Ui.SetMacros(_macroStore.List());
            Ui.ShowDone(new DoneItem { Title = "Đã lưu macro", Summary = m.Name });
        }

        private string UserTextBefore(ChatEntry entry)
        {
            var list = _transcript?.Entries;
            if (list == null) return "";
            int i = list.IndexOf(entry);
            for (int k = (i < 0 ? list.Count : i) - 1; k >= 0; k--)
                if (list[k].Role == "user") return list[k].Text ?? "";
            return "";
        }

        /// <summary>Lower-left corner of the entities among the handles (null if none is a visible entity).</summary>
        private static double[] BasePointOf(Document doc, IEnumerable<string> handles)
        {
            if (doc == null) return null;
            Autodesk.AutoCAD.DatabaseServices.Extents3d? ext = null;
            using (var tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var h in handles)
                {
                    try
                    {
                        var id = Acad.IdFromHandle(doc.Database, h);
                        if (!(tr.GetObject(id, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead) is Autodesk.AutoCAD.DatabaseServices.Entity e)) continue;
                        var x = EntityInfo.Extents(e);
                        if (!x.HasValue) continue;
                        if (ext.HasValue) { var a = ext.Value; a.AddExtents(x.Value); ext = a; } else ext = x;
                    }
                    catch { }
                }
                tr.Commit();
            }
            return ext.HasValue ? new[] { Math.Round(ext.Value.MinPoint.X, 3), Math.Round(ext.Value.MinPoint.Y, 3) } : null;
        }

        private static List<string> EntityHandlesOnly(Document doc, IEnumerable<string> handles)
        {
            var list = new List<string>();
            using (var tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var h in handles)
                {
                    try
                    {
                        var id = Acad.IdFromHandle(doc.Database, h);
                        if (tr.GetObject(id, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead) is Autodesk.AutoCAD.DatabaseServices.Entity) list.Add(h);
                    }
                    catch { }
                }
                tr.Commit();
            }
            return list;
        }

        private void RunMacro(string name, bool atPoint)
        {
            if (!RequireActivation()) return;
            MaybeRecheckDevice();
            if (_busy) { Ui.SetToolStatus("Đợi lượt hiện tại xong rồi chạy macro."); return; }
            if (_macroStore == null) _macroStore = new MacroStore(MacrosRoot);
            Macro m;
            try { m = _macroStore.Load(name); }
            catch (Exception ex) { Ui.AddErrorCard($"Không đọc được macro \"{name}\": {ErrorText.Reason(ex)}", false); return; }
            if (m == null || m.Calls.Count == 0) { Ui.AddNote($"Macro \"{name}\" không còn hoặc trống.", true); Ui.SetMacros(_macroStore.List()); return; }
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) { Ui.SetToolStatus("Không có bản vẽ nào đang mở."); return; }
            if (doc != _transcriptDoc) LoadTranscriptFor(doc);
            if (_transcript?.ReadOnly == true)
            {
                Ui.AddErrorCard("Bản vẽ này đang bật 🔒 Chỉ xem — tắt Chỉ xem rồi chạy macro.", false);
                return;
            }
            if (atPoint)
            {
                if (m.BasePoint == null) return;
                Interaction.PickOnePoint(pt => MainThread.Post(() => StartMacro(m, pt)));
                return;
            }
            StartMacro(m, null);
        }

        /// <summary>Replays a macro as one turn (one undo group) without Claude: handles created by earlier calls are remapped.</summary>
        private async void StartMacro(Macro m, Autodesk.AutoCAD.Geometry.Point3d? at)
        {
            try
            {
                if (_busy) return;
                var doc = AcApp.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                if (doc != _transcriptDoc) LoadTranscriptFor(doc);
                var entry = new ChatEntry { Role = "user", Text = $"▶ Chạy macro \"{m.Name}\"" + (at.HasValue ? " tại " + Interaction.FormatPoints(new[] { at.Value }) : "") };
                if (RefuseOnVersionTab(doc, null)) return;
                _macroRunning = true;
                _macroCancel = false;
                StartTurn(doc, null, entry, toAgent: false);
                int seq = _turnSeq;
                bool Alive() => _busy && _turnSeq == seq && !_macroCancel;
                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                int ok = 0, failed = 0, n = 0;
                string firstError = null;
                // independent calls run together as one batch_execute (one transaction, one screen update)
                var groups = MacroLogic.PlanBatches(m.Calls, t => _dispatcher.TryGet(t, out var def) && !def.BatchForbidden, ToolDispatcher.MaxBatchCalls);
                var createdByMacro = new HashSet<string>(MacroLogic.CreatedHandles(m), StringComparer.OrdinalIgnoreCase);
                foreach (var group in groups)
                {
                    if (!Alive()) break;
                    // 1: a call that uses an object an earlier (failed) call should have created is skipped,
                    // never sent with the old handle (it could hit the user's own object)
                    var runnable = new List<int>();
                    foreach (var i in group)
                    {
                        var missing = MacroLogic.Unresolved(m.Calls[i].Params, createdByMacro, map);
                        if (missing.Count == 0) { runnable.Add(i); continue; }
                        failed++;
                        if (firstError == null) firstError = $"{m.Calls[i].Tool}: bỏ qua vì đối tượng {string.Join(", ", missing)} của bước trước không vẽ được";
                        AddToolLog(new ToolLogEntry { Tool = m.Calls[i].Tool, State = "error", Error = "bỏ qua: bước tạo đối tượng trước đó bị lỗi" });
                    }
                    var g = runnable;
                    if (g.Count == 0) continue;
                    if (g.Count == 1)
                    {
                        var c = m.Calls[g[0]];
                        var resp = await RunMacroCall(c.Tool, MacroLogic.Remap(c.Params, map) as Dictionary<string, object>, ++n);
                        if (resp.ok) { ok++; MacroLogic.Learn(map, c.ResultHandles, resp.handles); }
                        else { failed++; if (firstError == null) firstError = $"{c.Tool}: {resp.error}"; }
                        continue;
                    }
                    var calls = g.Select(i => (object)new Dictionary<string, object>
                    {
                        ["tool"] = m.Calls[i].Tool,
                        ["params"] = MacroLogic.Remap(m.Calls[i].Params, map),
                    }).ToList();
                    var batch = await RunMacroBatch(calls, ++n);
                    if (batch.error != null)
                    {
                        failed += g.Count;
                        if (firstError == null) firstError = "batch_execute: " + batch.error;
                        continue;
                    }
                    for (int k = 0; k < g.Count && k < batch.results.Count; k++)
                    {
                        var c = m.Calls[g[k]];
                        var r = batch.results[k];
                        if (r.ok) { ok++; MacroLogic.Learn(map, c.ResultHandles, r.handles); }
                        else { failed++; if (firstError == null) firstError = $"{c.Tool}: {r.error}"; }
                    }
                }
                string moved = "";
                if (at.HasValue && m.BasePoint != null && ok > 0 && Alive())
                {
                    var created = MacroLogic.CreatedHandles(m).Select(h => map.TryGetValue(h, out var nh) ? nh : null).Where(h => h != null).ToList();
                    var ents = EntityHandlesOnly(doc, created);
                    if (ents.Count > 0)
                    {
                        var disp = new List<object> { at.Value.X - m.BasePoint[0], at.Value.Y - m.BasePoint[1] };
                        var mv = await RunMacroCall("move_entities", new Dictionary<string, object> { ["handles"] = ents.Cast<object>().ToList(), ["displacement"] = disp }, ++n);
                        moved = mv.ok ? ", đã dời tới " + Interaction.FormatPoints(new[] { at.Value }) : ", không dời được: " + mv.error;
                    }
                }
                var text = $"Đã chạy macro **{m.Name}**: {ok}/{m.Calls.Count} lệnh OK"
                    + (failed > 0 ? $", {failed} lỗi (lỗi đầu: {firstError})" : "")
                    + moved
                    + (_macroCancel ? " — đã dừng giữa chừng" : "")
                    + ". Không dùng CAD, không tốn token. Gõ U một lần nếu cậu muốn hoàn tác cả macro.";
                if (_busy && _turnSeq == seq)
                {
                    lock (_gate) { _assistantText.Append(text); }
                    Ui.AppendAssistant(text);
                    EndTurn(null, false);
                }
            }
            catch (Exception ex)
            {
                Logger.Error("macro replay failed", ex);
                EndTurn("Macro bị lỗi: " + ErrorText.Reason(ex), false);
            }
            finally
            {
                _macroRunning = false;
                _macroCancel = false;
            }
        }

        /// <summary>Runs several macro calls as one batch_execute; per-call results in order (error = the whole batch failed).</summary>
        private async Task<(List<(bool ok, List<string> handles, string error)> results, string error)> RunMacroBatch(List<object> calls, int n)
        {
            AddToolLog(new ToolLogEntry { Tool = "batch_execute", State = "running" });
            var sw = Stopwatch.StartNew();
            var resp = await _dispatcher.HandleAsync(new Dictionary<string, object> { ["id"] = "macro-" + n, ["tool"] = "batch_execute", ["params"] = new Dictionary<string, object> { ["calls"] = calls } });
            var log = new ToolLogEntry { Tool = "batch_execute", Ms = sw.ElapsedMilliseconds };
            var list = new List<(bool, List<string>, string)>();
            if (!(resp.TryGetValue("ok", out var okv) && okv is bool b && b))
            {
                var err = resp.TryGetValue("error", out var ev) ? ev as Dictionary<string, object> : null;
                var msg = err != null && err.TryGetValue("message", out var mv) ? mv as string : "lỗi";
                log.State = "error";
                log.Error = msg?.Length > 300 ? msg.Substring(0, 300) : msg;
                AddToolLog(log);
                return (list, msg ?? "lỗi");
            }
            var result = resp.TryGetValue("result", out var rv) ? rv as Dictionary<string, object> : null;
            var items = result != null && result.TryGetValue("results", out var rl) ? rl as List<object> : null;
            int okCount = 0, all = 0;
            foreach (var o in items ?? new List<object>())
            {
                var d = o as Dictionary<string, object>;
                bool callOk = d != null && d.TryGetValue("ok", out var co) && co is bool cb && cb;
                var hs = callOk ? MacroLogic.ResultHandles(d.TryGetValue("result", out var cr) ? cr : null) : new List<string>();
                string error = null;
                if (!callOk && d != null && d.TryGetValue("error", out var ce) && ce is Dictionary<string, object> ced && ced.TryGetValue("message", out var cm)) error = cm as string;
                if (callOk) { okCount++; lock (_gate) foreach (var h in hs) _turnHandles.Add(h); }
                all++;
                list.Add((callOk, hs, error ?? (callOk ? null : "lỗi")));
            }
            log.State = okCount == all ? "done" : "error";
            log.Summary = $"{okCount}/{all} lệnh OK";
            if (okCount != all) log.Error = $"{all - okCount} lệnh lỗi";
            AddToolLog(log);
            return (list, null);
        }

        private async Task<(bool ok, List<string> handles, string error)> RunMacroCall(string tool, Dictionary<string, object> p, int n)
        {
            var running = new ToolLogEntry { Tool = tool, State = "running" };
            AddToolLog(running);
            var sw = Stopwatch.StartNew();
            var resp = await _dispatcher.HandleAsync(new Dictionary<string, object> { ["id"] = "macro-" + n, ["tool"] = tool, ["params"] = p ?? new Dictionary<string, object>() });
            bool ok = resp.TryGetValue("ok", out var okv) && okv is bool b && b;
            var log = new ToolLogEntry { Tool = tool, State = ok ? "done" : "error", Ms = sw.ElapsedMilliseconds };
            var handles = new List<string>();
            string error = null;
            if (ok)
            {
                handles = MacroLogic.ResultHandles(resp.TryGetValue("result", out var r) ? r : null);
                lock (_gate) foreach (var h in handles) _turnHandles.Add(h);
                if (handles.Count > 0) log.Summary = handles.Count + " đối tượng";
            }
            else
            {
                var err = resp.TryGetValue("error", out var ev) ? ev as Dictionary<string, object> : null;
                error = err != null && err.TryGetValue("message", out var mv) ? mv as string : "lỗi";
                log.Error = error?.Length > 300 ? error.Substring(0, 300) : error;
            }
            AddToolLog(log);
            return (ok, handles, error);
        }

        private void AddToolLog(ToolLogEntry entry)
        {
            lock (_gate)
            {
                var a = _assistant;
                if (a != null)
                {
                    int idx = entry.State == "running" ? -1 : a.Tools.FindIndex(x => x.State == "running" && x.Tool == entry.Tool);
                    if (idx >= 0) a.Tools[idx] = entry; else a.Tools.Add(entry);
                }
            }
            Ui.UpdateTool(entry);
        }

        private void DeleteMacro(string name)
        {
            var answer = System.Windows.MessageBox.Show($"Xóa macro \"{name}\"?", "ClaudeCAD — macro", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning);
            if (answer != System.Windows.MessageBoxResult.Yes) return;
            if (_macroStore == null) _macroStore = new MacroStore(MacrosRoot);
            _macroStore.Delete(name);
            Ui.SetMacros(_macroStore.List());
            Ui.SetToolStatus($"Đã xóa macro \"{name}\".");
        }

        private void OpenMacrosFolder()
        {
            Directory.CreateDirectory(MacrosRoot);
            Process.Start("explorer.exe", "\"" + MacrosRoot + "\"");
        }

        // ================================================================= v0.6: templates, skill drafts, plans

        private void SaveTemplate(string title, string text)
        {
            try
            {
                var shipped = QuickTemplates.LoadAll(PluginPaths.TemplatesFile, null).Select(x => x.Name);
                var t = QuickTemplates.SaveUser(QuickTemplates.UserFile, title, text, false, shipped);
                Ui.SetTemplates(QuickTemplates.LoadAll(PluginPaths.TemplatesFile, QuickTemplates.UserFile));
                Ui.ShowToast($"Đã lưu mẫu lệnh /{t.Name} — gõ / để dùng lại.", ChatControl.ToastKind.Success);
            }
            catch (Exception ex)
            {
                Ui.AddErrorCard("Không lưu được mẫu lệnh: " + ErrorText.Reason(ex), false);
            }
        }

        private static string SkillDraftsRoot =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudeCAD", "skill-drafts");

        private void ShowSkillDraft(string name, string description, string content)
        {
            var slug = SkillStore.Slugify(name);
            if (slug.Length == 0) slug = "skill-moi";
            if (string.IsNullOrWhiteSpace(content)) { Ui.AddNote("CAD gửi bản nháp skill trống.", true); return; }
            var dir = Path.Combine(SkillDraftsRoot, slug);
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, "SKILL.md");
            File.WriteAllText(file, content.Replace("\r\n", "\n"), new UTF8Encoding(false));
            Ui.AddSkillDraftCard(slug, description, file);
            _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = $"Bản nháp skill {slug}: {file}" });
            SaveTranscript();
        }

        private static void OpenFile(string file)
        {
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) return;
            try { Process.Start(new ProcessStartInfo(file) { UseShellExecute = true }); }
            catch { Process.Start("notepad.exe", "\"" + file + "\""); }
        }

        /// <summary>Steps of each plan card (by id), and the steps report_progress refers to (the approved plan).</summary>
        private readonly Dictionary<string, List<string>> _planSteps = new Dictionary<string, List<string>>();
        private List<string> _progressSteps;
        private bool _turnCancelled;

        private void AnswerPlan(string id, string kind)
        {
            if (_busy) { _pendingPlan = (id, kind); return; } // the card arrived before the turn ended
            switch (kind)
            {
                case "go":
                    lock (_gate) _progressSteps = _planSteps.TryGetValue(id, out var approved) ? approved : null;
                    MainThread.Post(() => { Agreed(id); SendPlanGo(); });
                    break;
                case "edit":
                    _fixDiscuss = _fixProposed != null;
                    SwitchView(_transcript);   // gõ phần sửa ở đúng luồng có kế hoạch
                    Ui.SetInputText("Sửa kế hoạch: ");
                    Ui.SetToolStatus("Gõ điều cần đổi trong kế hoạch rồi gửi — CAD lập lại kế hoạch.");
                    break;
                default:
                    _fixProposed = null;
                    ForgetDecisions();
                    Ui.AddNote("Đã bỏ kế hoạch — CAD không làm gì thêm.");
                    _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = "Người dùng bỏ kế hoạch." });
                    SaveTranscript();
                    break;
            }
        }
    }
}
