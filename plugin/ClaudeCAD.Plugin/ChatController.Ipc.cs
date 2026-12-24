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
    // ChatController, part: IPC events: messages from the sidecar.
    public sealed partial class ChatController
    {
        // ================================================================= IPC events

        private void OnConnected()
        {
            _restartExpected = false;
            _restartingUntil = DateTime.MinValue;
            if (_wasDisconnected) Ui.ShowToast("Đã kết nối lại với trợ lý.", ChatControl.ToastKind.Success);
            _wasDisconnected = false;
            Ui.SetConnection("Đã kết nối, đang khởi tạo phiên...", true);
            if (!_busy) StatusTray.Set(StatusTray.State.Ready);
            // a (re)started sidecar knows nothing: restore this drawing's conversation and the chosen model
            SendSwitchSession();
            SendOptions();
        }

        private void OnMessage(Dictionary<string, object> msg)
        {
            string type = msg.TryGetValue("type", out var t) ? t as string : null;
            switch (type)
            {
                case "tool_call":
                    HandleToolCall(msg);
                    break;
                case "agent_text":
                    if (_busy)
                    {
                        var d = msg.TryGetValue("delta", out var dv) ? dv as string : "";
                        if (string.IsNullOrEmpty(d)) break;
                        string toUi;
                        lock (_gate)
                        {
                            if (!_busy) break;
                            // a new text block after a tool call starts a new paragraph
                            toUi = _textBreak && _assistantText.Length > 0 ? "\n\n" + d : d;
                            _textBreak = false;
                            _assistantText.Append(toUi);
                        }
                        Ui.AppendAssistant(toUi);
                    }
                    break;
                case "agent_text_end":
                    _textBreak = true;
                    break;
                case "tool_status":
                    HandleToolStatus(msg);
                    break;
                case "turn_end":
                    {
                        string tid = msg.TryGetValue("turn_id", out var tv0) ? tv0 as string : null;
                        if (_macroRunning) { Logger.Info("turn_end ignored: a macro is running"); break; }
                        if (tid != null && tid != "t-" + _turnSeq.ToString(CultureInfo.InvariantCulture)) { Logger.Info($"late turn_end {tid} ignored"); break; }
                        string err = msg.TryGetValue("error", out var e) ? e as string : null;
                        var usage = msg.TryGetValue("usage", out var u) ? u as Dictionary<string, object> : null;
                        bool cancelled = msg.TryGetValue("cancelled", out var c) && c is bool cb && cb;
                        _turnCancelled = cancelled;
                        if (cancelled && string.IsNullOrEmpty(err)) Ui.AddNote("Đã dừng lượt.");
                        EndTurn(string.IsNullOrEmpty(err) ? null : "Lượt bị lỗi: " + err, true, usage);
                        if (msg.TryGetValue("context_tokens", out var ctxTokens)) NoteContextSize(ctxTokens);
                        break;
                    }
                case "compact_end":
                    HandleCompactEnd(msg);
                    break;
                case "ask_result":
                    HandleAskResult(msg); // câu hỏi một lần ngoài đoạn chat (ChatController.Rules.cs)
                    break;
                case "agent_error":
                    {
                        var m = msg.TryGetValue("message", out var mv) ? mv as string : "?";
                        var code = msg.TryGetValue("code", out var cv0) ? cv0 as string : null;
                        if (code == "rate_limit" || code == "billing_error")
                        {
                            _limitHitTurn = _turnSeq;
                            int turn = _turnSeq;
                            // the SDK's rate_limit event (with the reset time) often comes right after this error:
                            // wait a moment so the one card shows the time and offers "Tự gửi lại"
                            int gen = _chatGen;
                            if (code == "rate_limit") Task.Delay(700).ContinueWith(_ => Ui.Enqueue(() => { if (gen == _chatGen) ShowLimitCard(code, turn); }));
                            else Ui.Enqueue(() => { if (gen == _chatGen) ShowLimitCard(code, turn); });
                            if (_busy) _lastError = null; // the limit card replaces the generic error card
                            break;
                        }
                        if (code == "authentication_failed" || code == "oauth_org_not_allowed")
                        {
                            Ui.AddLoginCard(m); // one button instead of terminal instructions
                            _trayAttention = "chưa đăng nhập Claude";
                            if (_busy) _lastError = null;
                            break;
                        }
                        if (_busy)
                        {
                            _lastError = m; // becomes a "Thử lại" card if the turn ends without a reply
                            Ui.AddNote(m, true);
                        }
                        else Ui.AddErrorCard(m, _lastPayload != null);
                        break;
                    }
                case "confirm_request":
                    {
                        string id = msg.TryGetValue("id", out var iv) ? iv as string : "";
                        string text = msg.TryGetValue("text", out var tv) ? tv as string : "";
                        int? count = msg.TryGetValue("count", out var cv) && cv is double cd ? (int)cd : (int?)null;
                        var hs = msg.TryGetValue("handles", out var hv) && hv is List<object> hl ? hl.OfType<string>().ToList() : null;
                        _turnAsked = true;
                        string forTool = msg.TryGetValue("tool", out var ct) ? ct as string : null;
                        if (forTool != null) text = OutputGate.CardText(text, forTool);
                        if (forTool == "folder_edit") text += _folderTools?.ShowEditPlan();   // thẻ luôn ghi đúng các file sẽ sửa, không theo lời AI
                        else if (forTool == "folder_plot") text += _folderTools?.ShowPlotPlan();
                        else if (forTool == "sheet_rules") text += _folderTools?.ShowSheetRules();
                        else if (forTool == "folder_submit") text += _folderTools?.ShowSubmitPlan();
                        else if (forTool == "finish_comments") text += Drawing.DrawingService.ShowFinishPlan();
                        lock (_gate) { _cardTexts[id] = text; if (forTool != null) _cardTools[id] = forTool; }
                        Ui.AddConfirmCard(id, text, count, hs);
                        if (hs != null && hs.Count > 0) MainThread.Post(() => Guard("confirm details", () => Ui.SetConfirmDetails(id, DescribeObjects(hs))));
                        _trayAttention = "cần cậu xác nhận";
                        Ui.Enqueue(() => _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = "Xác nhận: " + text }));
                        break;
                    }
                case "session_info":
                    {
                        var sid = msg.TryGetValue("session_id", out var sv) ? sv as string : null;
                        Ui.Enqueue(() =>
                        {
                            if (_transcript != null && !string.IsNullOrEmpty(sid) && sid != _transcript.SessionId)
                            {
                                _transcript.SessionId = sid;
                                _transcript.Fork = false;   // phiên tách của bản Save As đã có
                                SaveTranscript();
                            }
                        });
                        break;
                    }
                case "rate_limit":
                    {
                        string status = msg.TryGetValue("status", out var st) ? st as string : "";
                        double util = msg.TryGetValue("utilization", out var uv) && uv is double ud ? ud : -1;
                        string kind = msg.TryGetValue("limit_type", out var kv) ? kv as string : "";
                        string reset = msg.TryGetValue("resets_at", out var rv) && rv is double rd
                            ? DateTimeOffset.FromUnixTimeSeconds((long)rd).LocalDateTime.ToString("HH:mm dd/MM", CultureInfo.InvariantCulture) : "";
                        string label = LimitLabel(kind);
                        // the allowance has its own row now (the meter): the token line stays short
                        // The bar only appears once there is something worth watching (half the allowance used).
                        Ui.SetUsageMeter(label, status == "allowed" && util < 0.5 ? -1 : util, reset);
                        _rateStatus = status ?? "";
                        _rateUtil = util;
                        _rateKind = kind ?? "";
                        _rateResetsAt = msg.TryGetValue("resets_at", out var rv2) && rv2 is double rd2 ? DateTimeOffset.FromUnixTimeSeconds((long)rd2).LocalDateTime : (DateTime?)null;
                        if (status == "rejected")
                        {
                            if (_busy) _limitHitTurn = _turnSeq;
                            int turn = _turnSeq;
                            int gen = _chatGen;
                            Ui.Enqueue(() => { if (gen == _chatGen) ShowLimitCard(null, turn); });
                        }
                        else if (status == "allowed_warning" || util >= 0.8)
                        {
                            // once per limit window: "sắp hết hạn mức"
                            var key = (kind ?? "") + "|" + reset;
                            if (key != _rateWarnedKey)
                            {
                                _rateWarnedKey = key;
                                Ui.ShowToast($"Sắp hết {label}: đã dùng {(util >= 0 ? $"{util * 100:0}%" : "phần lớn")}{(reset.Length > 0 ? $", làm mới lúc {reset}" : "")}. Ưu tiên việc quan trọng, hoặc chọn model nhẹ hơn trong ⚙.", ChatControl.ToastKind.Warning, 9);
                            }
                        }
                        break;
                    }
                case "options":
                    {
                        var model = msg.TryGetValue("model", out var mv) ? mv as string : null;
                        if (!string.IsNullOrEmpty(model)) Ui.SetConnection("Đã kết nối · " + PaletteSettings.ModelLabel(model), true);
                        break;
                    }
                case "ready":
                    {
                        string info = msg.TryGetValue("info", out var i) ? i as string : null;
                        if (!string.IsNullOrEmpty(info)) _readyInfo = info;
                        Ui.SetConnection("Đã kết nối" + (string.IsNullOrEmpty(info) ? "" : " · " + info), true);
                        break;
                    }
                case "skills_reloaded":
                    {
                        var names = msg.TryGetValue("skills", out var sk) && sk is List<object> sl ? sl.OfType<string>().ToList() : new List<string>();
                        Logger.Info("sidecar skills: " + string.Join(", ", names));
                        Ui.SetToolStatus($"CAD sẽ dùng {names.Count} skill: {string.Join(", ", names)}");
                        break;
                    }
                case "session_reset":
                    Ui.SetConnection("Đã kết nối · phiên mới", true);
                    break;
                case "suggestions":
                    {
                        var items = msg.TryGetValue("items", out var iv) && iv is List<object> il ? il.OfType<string>().ToList() : new List<string>();
                        string source = msg.TryGetValue("source", out var sv) ? sv as string : "tool";
                        if (!_settings.Suggestions || items.Count == 0) break;
                        lock (_gate)
                        {
                            if (_busy)
                            {
                                // shown when the turn ends; a late SDK prediction of an older turn is dropped
                                if (source != "sdk") _turnSuggestions.AddRange(items);
                                break;
                            }
                        }
                        Ui.AddSuggestions(items);
                        break;
                    }
                case "auto_decision":
                    OnAutoDecision(msg); // FB-24
                    break;
                case "ask_request":
                    OnAskRequest(msg); // popup hỏi (ChatController.Deviation.cs)
                    break;
                case "plan_request":
                    {
                        string id = msg.TryGetValue("id", out var iv) ? iv as string : "";
                        string summary = msg.TryGetValue("summary", out var sv) ? sv as string : "";
                        var steps = msg.TryGetValue("steps", out var stv) && stv is List<object> sl ? sl.OfType<string>().ToList() : new List<string>();
                        _turnAsked = _turnPlanned = true;
                        lock (_gate) { _planSteps[id] = steps; _cardTexts[id] = summary + "\n" + string.Join("\n", steps); }
                        Ui.AddPlanCard(id, summary, steps);
                        _trayAttention = "có kế hoạch chờ cậu duyệt";
                        Ui.Enqueue(() => _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = "Kế hoạch: " + summary + (steps.Count > 0 ? "\n" + string.Join("\n", steps.Select((x, i) => $"{i + 1}. {x}")) : "") }));
                        break;
                    }
                case "progress":
                    {
                        // report_progress: the step Claude starts now; the steps are those of the approved plan unless sent
                        int step = msg.TryGetValue("step", out var stv) ? Convert.ToInt32(stv, CultureInfo.InvariantCulture) : 0;
                        var sent = msg.TryGetValue("steps", out var slv) && slv is List<object> sl2 ? sl2.OfType<string>().ToList() : null;
                        string note = msg.TryGetValue("note", out var nv2) ? nv2 as string : null;
                        List<string> steps;
                        lock (_gate)
                        {
                            if (!_busy) break;
                            if (sent != null && sent.Count > 0) _progressSteps = sent;
                            steps = _progressSteps;
                        }
                        if (steps != null && step > 0) Ui.SetProgress(steps, step, note);
                        break;
                    }
                case "skill_draft":
                    {
                        string name = msg.TryGetValue("name", out var nv) ? nv as string : "";
                        string description = msg.TryGetValue("description", out var dv) ? dv as string : "";
                        string content = msg.TryGetValue("content", out var cv) ? cv as string : "";
                        Ui.Enqueue(() => Guard("skill draft", () => ShowSkillDraft(name, description, content)));
                        break;
                    }
                default:
                    Logger.Warn("IPC unknown message type: " + (type ?? "(none)"));
                    break;
            }
        }

        private async void HandleToolCall(Dictionary<string, object> msg)
        {
            try
            {
                // check_updates waits for the network: off the AutoCAD main thread, outside the dispatcher (v0.9.14)
                string toolName = msg.TryGetValue("tool", out var tn) ? tn as string : null;
                bool applies = OutputGate.Applies(toolName, msg.TryGetValue("params", out var gp) ? gp as Dictionary<string, object> : null);
                var response = applies && (NotRequested(toolName, msg) ?? (OutputGate.CardOnly.Contains(toolName) ? null : await HoldOutput(toolName).ConfigureAwait(false))) is string held
                    ? ToolDispatcher.Error(msg.TryGetValue("id", out var hid) ? hid as string : null, ErrorCodes.InvalidParams, held)   // FB-15 đợt 3: còn vi phạm, hỏi trước khi in / lưu
                    : toolName == "check_updates"
                    ? ToolDispatcher.Ok(msg.TryGetValue("id", out var idv) ? idv as string : null, await CheckUpdatesNowAsync().ConfigureAwait(false))
                    // work folder tools read files: off the main thread too, and refused while the feature is off
                    : FolderTools.IsFolderTool(toolName) ? await HandleFolderToolAsync(msg).ConfigureAwait(false)
                    // files the user attached to a message: only those, independent of the work-folder gate
                    : AttachedFileTools.IsAttachedTool(toolName) ? await HandleAttachedToolAsync(msg).ConfigureAwait(false)
                    : await _dispatcher.HandleAsync(msg).ConfigureAwait(false);
                if (applies) { NoteOutput(response); if (OutputGate.Tools.Contains(toolName) && response.TryGetValue("ok", out var okv) && okv is bool okb && okb) _wroteFiles = true; }
                if (toolName == DrawingService.VerifyTool) response = await AddRulesToVerify(msg, response).ConfigureAwait(false); // FB-15
                await _ipc.SendAsync(response).ConfigureAwait(false);
                // capture_view / folder_read pictures stay in the conversation: they count towards the chat's images
                if (ImageLimits.ResultHasImage(response)) NoteChatImages(1);
            }
            catch (Exception ex)
            {
                Logger.Error("HandleToolCall crashed", ex); // HandleAsync never throws; belt and braces
            }
        }

        private void HandleToolStatus(Dictionary<string, object> msg)
        {
            if (!_busy) return; // late status after Stop / New chat
            string tool = msg.TryGetValue("tool", out var t) ? t as string : "";
            string state = msg.TryGetValue("state", out var s) ? s as string : "";
            var entry = new ToolLogEntry
            {
                Tool = tool,
                State = state,
                Ms = msg.TryGetValue("ms", out var ms) && ms is double d ? (long)d : 0,
                Summary = msg.TryGetValue("summary", out var sm) ? sm as string : null,
                Error = msg.TryGetValue("error", out var er) ? er as string : null,
            };
            if (msg.TryGetValue("handles", out var hv) && hv is List<object> hl && state == "done")
                lock (_gate) foreach (var h in hl.OfType<string>()) _turnHandles.Add(h);
            lock (_gate)
            {
                var a = _assistant;
                if (a != null)
                {
                    int idx = state == "running" ? -1 : a.Tools.FindIndex(x => x.State == "running" && x.Tool == tool);
                    if (idx >= 0) a.Tools[idx] = entry; else a.Tools.Add(entry);
                }
            }
            Ui.UpdateTool(entry);
            string label = ToolLabels.Describe(tool);
            switch (state)
            {
                case "running": Ui.SetToolStatus("⏳ " + label + "..."); break;
                case "done": Ui.SetToolStatus("✓ " + label); break;
                case "error": Ui.SetToolStatus("⚠ " + label + " lỗi"); break;
            }
        }

        private volatile bool _restartExpected;

        /// <summary>Restart asked by the user (sign-in, API key, CLAUDECHATRESTART): no "Mất kết nối" warning for it.</summary>
        private DateTime _restartingUntil = DateTime.MinValue;

        private void RestartSidecarQuietly()
        {
            ForgetAccountStatus(); // every restart follows a sign-in / sign-out / API key change
            // no assistant on a machine without a licence, or one the owner has not allowed (it starts on activation / unlock)
            if (!Activation.IsAllowed) return;
            _restartExpected = true;
            _restartingUntil = DateTime.UtcNow.AddSeconds(20); // until the new assistant connects (OnConnected)
            // stopping the old processes waits up to a few seconds: not on AutoCAD's / the palette's thread
            Task.Run(() =>
            {
                try { _sidecar.Restart(); }
                catch (Exception ex) { Logger.Error("sidecar restart failed", ex); }
            });
        }

        private void OnDisconnected(string reason)
        {
            bool expected = _restartExpected;
            _restartExpected = false;
            if (!_wasDisconnected && !expected) Ui.ShowToast("Mất kết nối với trợ lý — đang thử kết nối lại...", ChatControl.ToastKind.Warning, 6);
            _wasDisconnected = true;
            if (_busy && !_macroRunning) EndTurn("Mất kết nối với trợ lý giữa lượt; lượt này đã dừng. Lịch sử chat vẫn giữ nguyên.", true);
            Ui.Enqueue(() => { if (_compacting) FinishCompact(false, null, null, "mất kết nối với trợ lý."); });
            Ui.SetConnection("Mất kết nối với trợ lý...", false);
            StatusTray.Set(StatusTray.State.Offline, "mất kết nối với trợ lý");
        }

        private void OnSidecarState(SidecarState state, string message)
        {
            bool ok = state == SidecarState.Running || state == SidecarState.Starting;
            if (!_ipc.IsConnected || !ok) Ui.SetConnection(message, ok);
            if (state == SidecarState.Restarting || state == SidecarState.Failed) Ui.AddNote(message, state == SidecarState.Failed);
        }
    }
}
