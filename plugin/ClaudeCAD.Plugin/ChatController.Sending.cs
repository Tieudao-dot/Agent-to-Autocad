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
    // ChatController, part: per-drawing history and sending a message (payload, context, start of a turn, end of a turn).
    public sealed partial class ChatController
    {
        // ================================================================= per-drawing history (17)

        private static string KeyFor(Document doc)
        {
            if (doc == null) return "(none)";
            try
            {
                // unsaved drawings ("Drawing1.dwg") must not share history across AutoCAD sessions
                return doc.IsNamedDrawing
                    ? ChatTranscript.KeyFor(doc.Name)
                    : "unsaved:" + Process.GetCurrentProcess().StartTime.Ticks.ToString(CultureInfo.InvariantCulture) + ":" + doc.Name.ToLowerInvariant();
            }
            catch
            {
                return "(none)";
            }
        }

        private void LoadTranscriptFor(Document doc)
        {
            FollowDrawing(_transcriptDoc, false);
            SaveTranscript();
            if (doc != null && doc != _transcriptDoc) FollowDrawing(doc, false);
            // the request waiting for the usage limit belongs to the drawing we leave: never resend it into another one
            if (doc != _transcriptDoc)
            {
                if (CancelAutoRetry()) Ui.ShowToast("Đã hủy tự gửi lại vì cậu chuyển sang bản vẽ khác.", ChatControl.ToastKind.Info, 6);
                _lastPayload = null;
                _lastUserEntry = null;
            }
            _activationCardShown = false; // the card (if any) went away with the old conversation
            _chatGen++;
            _pendingConfirm = null;
            _pendingPlan = null;
            _transcriptDoc = doc;
            _transcript = LoadChat(doc);
            _undoAvailable = false;
            _undos.Reset();
            _selection = null;
            Ui.SetSelectionChip(null, false);
            Ui.LoadTranscript(_transcript, false);
            Ui.SetChatImageCount(_transcript.ImageTotal);
            OnChatShown(); // "Nén ngay" again if this chat is still long
            Ui.SetReadOnly(_transcript.ReadOnly);
            Ui.ClearSuggestions();
            Ui.CloseDrawingPanels(); // notes / layer picker belong to the previous drawing
            UpdateNotesIndicator();
            RefreshVersions();
            if (_skillStore != null) RefreshSkills(); // this drawing's chat has its own skills
            MigrateLegacyFolder(); // an old chat's single work folder becomes a one-folder project (here, on the UI thread)
            ShowWorkFolder(); // the work folder belongs to this chat
            SendSwitchSession();
            OfferOldChats(doc);
        }

        private void SaveTranscript()
        {
            var t = _transcript;
            if (t != null) _store.Save(t);
        }

        private void SendSwitchSession()
        {
            var m = new Dictionary<string, object> { ["type"] = "switch_session" };
            if (!string.IsNullOrEmpty(_transcript?.SessionId)) m["session_id"] = _transcript.SessionId;
            if (_transcript?.Fork == true) m["fork"] = true;   // bản chép của Save As: tách phiên AI
            _ipc.Send(m);
        }

        // ================================================================= sending

        /// <summary>Why the status bar icon should ask for attention when the running turn ends (null = no reason).</summary>
        private string _trayAttention;

        /// <summary>
        /// End of a turn on the status bar: the state dot, and a bubble when the chat is not in view
        /// (palette closed or rolled up) — with the palette open the news is already on screen.
        /// </summary>
        private void ReportTurnOnTray(ChatEntry assistant, string errorNote, bool limitHit)
        {
            string attention = _trayAttention;
            _trayAttention = null;
            if (!string.IsNullOrEmpty(errorNote) || limitHit) attention = limitHit ? "đã hết hạn mức sử dụng" : "lượt vừa rồi bị lỗi";
            StatusTray.Set(attention != null ? StatusTray.State.Attention
                : _ipc.IsConnected ? StatusTray.State.Ready : StatusTray.State.Offline, attention);
            if (!_settings.Notify || _palette.InView) return;
            string text = attention != null
                ? "CAD " + attention + "."
                : "CAD đã xong: " + (MarkdownLite.ToPlainText(assistant?.Text ?? "").Split('\n').FirstOrDefault(l => l.Trim().Length > 0)?.Trim() ?? "xem kết quả trong khung chat.");
            if (text.Length > 140) text = text.Substring(0, 140).TrimEnd() + "…";
            StatusTray.Bubble("ClaudeCAD", text);
        }

        /// <summary>Typed while a turn was running: sent as the next message when that turn ends cleanly.</summary>
        private ComposedMessage _queued;
        /// <summary>The running turn showed a confirmation / plan card: a queued message must not answer it.</summary>
        private bool _turnAsked;

        private void QueueWhileBusy(ComposedMessage m)
        {
            if (_macroRunning)
            {
                Ui.SetInputText(m.Text);
                Ui.SetToolStatus("Đợi macro chạy xong rồi gửi.");
                return;
            }
            if (_queued == null) _queued = m;
            else
            {
                // more ideas while waiting: one message, in the order they were typed
                _queued.Text = _queued.Text + "\n" + m.Text;
                // the queued message obeys the per-message limits too (10 images, 45 MB); extra pictures stay out
                int kept = 0;
                long chars = _queued.Images.Sum(i => (long)i.Base64.Length);
                foreach (var img in m.Images)
                {
                    if (ImageLimits.CheckMessage(_queued.Images.Count, chars, img.Base64.Length) != null) break;
                    _queued.Images.Add(img);
                    chars += img.Base64.Length;
                    kept++;
                }
                if (kept < m.Images.Count)
                    Ui.AddNote($"Tin chờ đã đủ ảnh: {m.Images.Count - kept} ảnh không được kèm. Gửi tin này trước rồi thêm ảnh ở tin sau.", true);
                // files of the later message join the queued one too, within the same per-message limits
                int keptFiles = 0;
                long fileBytes = _queued.Files.Sum(f => f.Bytes);
                foreach (var f in m.Files)
                {
                    if (_queued.Files.Any(x => string.Equals(x.Path, f.Path, StringComparison.OrdinalIgnoreCase))) { keptFiles++; continue; }
                    if (FileAttachments.CheckMessage(_queued.Files.Count, fileBytes, chars, f.Bytes) != null) break;
                    _queued.Files.Add(f);
                    fileBytes += f.Bytes;
                    keptFiles++;
                }
                if (keptFiles < m.Files.Count)
                    Ui.AddNote($"Tin chờ đã đủ file: {m.Files.Count - keptFiles} file không được kèm. Gửi tin này trước rồi đính kèm ở tin sau.", true);
            }
            Ui.SetQueued(_queued.Text);
        }

        /// <summary>Gives the queued message back to the input box (stop, error, a question to answer first).</summary>
        private void ReturnQueuedToInput()
        {
            var q = _queued;
            _queued = null;
            Ui.SetQueued(null);
            if (q != null && !string.IsNullOrWhiteSpace(q.Text)) Ui.SetInputText(q.Text);
            if (q != null && q.Files.Count > 0) Ui.AttachFiles(q.Files.Select(f => f.Path).ToList()); // files go back to the chips too
        }

        private void SendComposed(ComposedMessage m)
        {
            if (_busy || _compacting) { QueueWhileBusy(m); return; }   // đang nén: gửi ngay khi nén xong (FB-20)
            if (!RequireActivation()) { Ui.SetInputText(m.Text); return; }
            if (DateTime.UtcNow < _restartingUntil)
            {
                // the old assistant is being stopped: a message now would start a turn that dies with it
                Ui.SetInputText(m.Text);
                Ui.SetToolStatus("Trợ lý đang khởi động lại — đợi vài giây rồi gửi lại.");
                return;
            }
            if (IsVersionDoc(AcApp.DocumentManager.MdiActiveDocument))
            {
                Ui.SetInputText(m.Text);
                Ui.SetToolStatus("Đang xem phiên bản cũ (chỉ xem) — bấm \"Đóng — về bản hiện tại\" rồi chat.");
                return;
            }
            if (!_ipc.IsConnected)
            {
                Ui.AddErrorCard("Chưa kết nối được với trợ lý. Đợi vài giây rồi bấm Thử lại, hoặc gõ lệnh CLAUDECHATRESTART.", false);
                Ui.SetInputText(m.Text);
                _sidecar.EnsureStarted();
                return;
            }
            if (_editing)
            {
                _editing = false;
                if (_undoAvailable)
                {
                    // feature 20: undo the previous turn first, send once AutoCAD finished the U
                    int steps = _undos.StepsFor(1);
                    var refused = Interaction.UndoOnce(steps);
                    if (refused == null) _undosRunning = steps;
                    if (refused != null)
                    {
                        _editing = true;
                        Ui.SetInputText(m.Text);
                        Ui.SetToolStatus("Chưa hoàn tác được lượt trước: " + refused);
                        return;
                    }
                    _afterUndo = m;
                    _undoAvailable = false;
                    Ui.SetUndoAvailable(false);
                    Ui.AddNote("Đang hoàn tác lượt trước để làm lại theo yêu cầu đã sửa...");
                    Task.Delay(8000).ContinueWith(_ => MainThread.Post(() =>
                    {
                        // U never ran (AutoCAD busy / focus elsewhere): do not send as if it had
                        var p = System.Threading.Interlocked.Exchange(ref _afterUndo, null);
                        if (p == null) return;
                        _editing = true;
                        Ui.SetInputText(p.Text);
                        Ui.AddErrorCard("AutoCAD chưa chạy lệnh U để hoàn tác lượt trước. Bấm vào bản vẽ rồi gửi lại, hoặc tự gõ U trước.", false);
                    }));
                    return;
                }
            }
            Send(m, false);
        }

        /// <summary>Builds and sends the user_message (main thread).</summary>
        private void Send(ComposedMessage m, bool edited, string confirm = null, string plan = null, DeviationChoice choice = null)
        {
            if (_busy) return;
            if (_compacting)
            {
                // trả lời popup / sửa tin đúng lúc đang nén: giữ lại, nén xong gửi
                var fix = _fixNext;
                _sendAfterCompact = () => SendWithFix(fix, () => Send(m, edited, confirm, plan, choice));
                Ui.SetToolStatus("Đang nén hội thoại, nén xong sẽ gửi ngay.");
                return;
            }
            if (!RequireActivation()) return; // retry / edit / plan answers come here without SendComposed
            MaybeRecheckDevice();
            CancelAutoRetry(); // a new request replaces the one waiting for the limit
            Document doc = AcApp.DocumentManager.MdiActiveDocument;
            if (RefuseOnVersionTab(doc, m.Text)) return;
            if (doc != _transcriptDoc) LoadTranscriptFor(doc);
            // FB-6: câu chat trái bộ quy tắc / bản vẽ gốc → hỏi trước, chưa gửi, chưa vẽ
            if (choice == null && confirm == null && plan == null && !m.Auto && HoldForRuleChoice(m, edited, doc)) return;   // FB-19
            if (choice == null && confirm == null && plan == null && HoldForDeviation(m, edited, doc)) return;
            _sentDeviation = choice;
            if (_transcript?.Fork == true) SendSwitchSession();   // Save As trong lúc đang chat: từ tin này là phiên riêng

            var payload = new Dictionary<string, object> { ["type"] = "user_message", ["text"] = m.Text };
            if (doc != null) payload["drawing"] = SafeDocName(doc);
            // the skills of this chat: the assistant loads exactly these (and tells Claude about "−" / "+")
            payload["skills"] = ChatSkills().Cast<object>().ToList();
            RememberChatSkills(ChatSkillChoice()); // this chat is now the most recent one
            AddFolderToPayload(payload); // "Thư mục làm việc": only while the feature is on and the chat has a folder
            var attachments = new Dictionary<string, object>();
            int selCount = 0;
            if (m.IncludeSelection && _selection != null && _selection.Count > 0)
            {
                // layers unticked under the selection chip are left out
                var kept = LayerSelection.Filter(_selection.Handles, _selection.HandleLayers, m.ExcludedLayers);
                var keptSet = new HashSet<string>(kept, StringComparer.OrdinalIgnoreCase);
                var keptLayers = _selection.HandleLayers.Count == _selection.Handles.Count
                    ? LayerSelection.CountByLayer(_selection.Handles.Select((h, i) => keptSet.Contains(h) ? _selection.HandleLayers[i] : null).Where(l => l != null))
                    : new Dictionary<string, int>();
                selCount = kept.Count;
                var selDict = new Dictionary<string, object>
                {
                    ["handles"] = kept.Cast<object>().ToList(),
                    ["count"] = kept.Count,
                    ["summary"] = kept.Count == _selection.Count ? _selection.Summary : $"{kept.Count} đối tượng",
                };
                if (keptLayers.Count > 0) selDict["layers"] = keptLayers.ToDictionary(kv => kv.Key, kv => (object)kv.Value);
                if (kept.Count > 0) attachments["selection"] = selDict;
            }
            if (m.Layers.Count > 0)
            {
                attachments["layers"] = new Dictionary<string, object>
                {
                    ["names"] = m.Layers.Cast<object>().ToList(),
                    ["counts"] = m.Layers.ToDictionary(l => l, l => (object)(m.LayerCounts.TryGetValue(l, out var n) ? n : 0)),
                    ["total"] = m.Layers.Sum(l => m.LayerCounts.TryGetValue(l, out var n) ? n : 0),
                };
            }
            if (m.Images.Count > 0)
                attachments["images"] = m.Images.Select(i => (object)new Dictionary<string, object> { ["media_type"] = i.MediaType, ["data"] = i.Base64 }).ToList();
            if (m.Files.Count > 0) AddFilesToPayload(attachments, m);
            if (attachments.Count > 0) payload["attachments"] = attachments;
            var ctx = new Dictionary<string, object>();
            if (!string.IsNullOrEmpty(_settings.Scale)) ctx["scale"] = _settings.Scale;
            if (_transcript?.ReadOnly == true) ctx["read_only"] = true;
            var notes = NotesFor(doc);
            if (notes != null) ctx["notes"] = notes;
            if (!_settings.VisualCheck) ctx["visual_check"] = false;
            if (!_settings.PlanFirst) ctx["plan_first"] = false;
            if (!_settings.Suggestions) ctx["suggestions"] = false;
            Dictionary<string, object> manual = null;
            string manualShort = null;
            try
            {
                bool hasConversation = _transcript != null && _transcript.Entries.Any(x => x.Role == "assistant");
                manual = History.TakeManualChanges(doc, KeyFor(doc), DrawingPathOf(doc), hasConversation, out manualShort);
            }
            catch (Exception ex) { Logger.Warn("manual changes not collected: " + ex.Message); }
            if (manual != null) ctx["manual_changes"] = manual;
            AddRulesToContext(ctx, m.Text); // bộ quy tắc dự án: chỉ các quy tắc liên quan (ChatController.Rules.cs)
            var baseText = ProjectStandard.ForPrompt(LoadProjectStandard());
            if (baseText != null) ctx["base_standard"] = baseText;
            AddDeviationToContext(ctx, choice);
            AddRuleFixToContext(ctx);   // FB-15
            if (ctx.Count > 0) payload["context"] = ctx;
            if (edited) payload["edited"] = true;
            if (confirm != null) payload["confirm"] = confirm;
            if (plan != null) payload["plan"] = plan;

            NoteChatImages(m.Images.Count);
            var entry = new ChatEntry { Role = "user", Text = m.Text, SelectionCount = selCount, ImageCount = m.Images.Count, Layers = m.Layers.ToList(), FileNames = m.Files.Select(f => f.Name).ToList() };
            _lastPayload = payload;
            _lastUserEntry = entry;
            if (!m.Auto) { ForgetReview(); _settings.AddHistory(m.Text); _settings.Save(); }
            if (selCount > 0) { _selection = null; Ui.SetSelectionChip(null, false); }
            if (manualShort != null)
            {
                var since = (manual.TryGetValue("since", out var sv) ? sv as string : "") == "previous" ? "từ lần chat trước" : "từ lượt chat trước";
                var note = $"✎ Bản vẽ đã được sửa ngoài khung chat {since}: {manualShort} — CAD sẽ đọc lại các đối tượng này trước khi làm.";
                Ui.AddNote(note);
                _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = note });
            }
            StartTurn(doc, payload, entry);
        }

        /// <summary>An old version (read-only copy) is the active drawing: chatting there would lose the conversation.</summary>
        private bool RefuseOnVersionTab(Document doc, string text)
        {
            if (!IsVersionDoc(doc)) return false;
            if (!string.IsNullOrEmpty(text)) Ui.SetInputText(text);
            Ui.SetToolStatus("Đang xem phiên bản cũ (chỉ xem) — bấm \"Đóng — về bản hiện tại\" rồi làm tiếp.");
            return true;
        }

        private void StartTurn(Document doc, Dictionary<string, object> payload, ChatEntry userEntry, bool toAgent = true)
        {
            if (RefuseOnVersionTab(doc, null)) return;
            // per-turn read limits start again on every turn, also "Thử lại" / auto-resend (they reuse the last payload)
            _folderTools?.NewTurn();
            _attachedTools?.NewTurn();
            lock (_gate)
            {
                // two Retry() posts in one pump cycle (auto-retry timer + "Thử lại") would start the same turn twice
                if (_busy) return;
                _busy = true;
                _turnCancelled = false;
                _turnSeq++;
                if (payload != null) payload["turn_id"] = "t-" + _turnSeq.ToString(CultureInfo.InvariantCulture);
                _turnDoc = doc;
                _turnInvalidReason = null;
                _turnStarted = DateTime.UtcNow;
                _assistant = new ChatEntry { Role = "assistant", Text = "" };
                _assistantText = new StringBuilder();
                _textBreak = false;
                _turnHandles.Clear();
                _lastError = null;
                _foreignChangeDuringTurn = false;
                _turnDb = doc?.Database;
                _turnStartDoc = doc;
                _turnLabel = userEntry?.Text ?? "";
                _turnAgreed = _agreedNext ?? "";
                _agreedNext = null;
                _versionChecked = false;
                _turnSuggestions.Clear();
                _transcript?.Entries.Add(userEntry);
            }
            _recorder.Clear();
            _changes.Clear();
            _selfCheck = null;
            _turnLayers = userEntry?.Layers?.ToList() ?? new List<string>();
            ComputeTurnStandard(); // bộ quy tắc > bản vẽ gốc > chat > skill (ChatController.Deviation.cs)
            // a slow (Wblock) version copy is prepared now, before any tool call can time out waiting for it
            if (_settings.Versions && doc != null)
            {
                try { History.PrepareVersion(doc, KeyFor(doc)); }
                catch (Exception ex) { Logger.Warn("version copy not prepared: " + ex.Message); }
            }
            History.TurnDb = doc?.Database; // changes from now on are Claude's, not manual
            Ui.ClearSuggestions();
            _undoAvailable = false;
            Ui.SetUndoAvailable(false);
            SaveTranscript();
            Ui.AddUserMessage(userEntry);
            Ui.SetBusy(true);
            _turnAsked = _turnPlanned = false;
            _trayAttention = null;
            StatusTray.Set(StatusTray.State.Busy);
            Ui.SetToolStatus(toAgent ? "CAD đang suy nghĩ..." : "Đang chạy macro...");
            Ui.BeginAssistant();
            if (!toAgent) return;
            _ipc.SendAsync(payload).ContinueWith(t =>
            {
                if (t.IsFaulted) Logger.Error("send user_message failed", t.Exception?.GetBaseException());
                if (t.IsFaulted || !t.Result) EndTurn("Gửi tin nhắn thất bại: mất kết nối với trợ lý.", true);
            });
        }

        private void Retry()
        {
            if (_busy || _lastPayload == null) return;
            if (!RequireActivation()) return; // no assistant (re)start on a machine without the owner's permission
            if (AcApp.DocumentManager.MdiActiveDocument != _transcriptDoc)
            {
                // the last request was made in another drawing (or that drawing was closed)
                Ui.SetToolStatus("Yêu cầu trước thuộc bản vẽ khác — gõ lại yêu cầu cho bản vẽ này.");
                return;
            }
            var copy = new ChatEntry { Role = "user", Text = _lastUserEntry?.Text ?? "", SelectionCount = _lastUserEntry?.SelectionCount ?? 0, ImageCount = _lastUserEntry?.ImageCount ?? 0, FileNames = _lastUserEntry?.FileNames?.ToList() ?? new List<string>(), Layers = _lastUserEntry?.Layers?.ToList() ?? new List<string>() };
            if (!_ipc.IsConnected)
            {
                Ui.AddErrorCard("Vẫn chưa kết nối được với trợ lý.", true);
                _sidecar.EnsureStarted();
                return;
            }
            MainThread.Post(() => StartTurn(AcApp.DocumentManager.MdiActiveDocument, _lastPayload, copy));
        }

        private void EditLast()
        {
            if (_busy) return;
            var last = _transcript?.Entries.LastOrDefault(e => e.Role == "user");
            if (last == null) return;
            _editing = true;
            Ui.SetInputText(last.Text);
            Ui.SetToolStatus(_undoAvailable
                ? "Đang sửa yêu cầu trước: khi gửi, lượt trước sẽ được hoàn tác rồi làm lại."
                : "Đang sửa yêu cầu trước (lượt trước không thay đổi bản vẽ hoặc không còn hoàn tác được).");
        }

        private void AnswerConfirm(string id, bool yes)
        {
            if (_busy) { _pendingConfirm = (id, yes); return; } // the card arrived before the turn ended
            MainThread.Post(() => { if (yes) Agreed(id); Send(new ComposedMessage { Text = yes ? "Đồng ý" : "Không, hủy thao tác đó." }, false, yes ? "yes" : "no"); });
        }

        private void Cancel()
        {
            if (!_busy) return;
            if (_macroRunning) { _macroCancel = true; Ui.SetToolStatus("Đang dừng macro..."); return; }
            int seq = _turnSeq;
            ReturnQueuedToInput(); // stopping means rethinking: do not fire the queued message on its own
            Ui.SetToolStatus("Đang dừng...");
            _ipc.Send(new Dictionary<string, object> { ["type"] = "cancel" });
            Task.Delay(CancelGrace).ContinueWith(_ =>
            {
                if (_busy && seq == _turnSeq) EndTurn("Đã dừng lượt (trợ lý không phản hồi lệnh dừng).", false);
            });
        }

        private void NewChat()
        {
            if (_busy)
            {
                _ipc.Send(new Dictionary<string, object> { ["type"] = "cancel" });
                EndTurn(null, false);
            }
            _chatGen++;
            _pendingConfirm = null;
            _pendingPlan = null;
            ReturnQueuedToInput();
            if (_macroRunning) { _macroCancel = true; _macroRunning = false; }
            CancelAutoRetry();
            _lastPayload = null; // "Thử lại" must not resend the old request into the new chat
            _lastUserEntry = null;
            _activationCardShown = false;
            try { History.Reset(_transcriptDoc, KeyFor(_transcriptDoc), DrawingPathOf(_transcriptDoc)); }
            catch (Exception ex) { Logger.Warn("snapshot reset failed: " + ex.Message); }
            if (_transcript != null)
            {
                _transcript.Entries.Clear();
                _transcript.SessionId = null;
                _transcript.Fork = false;
                _transcript.Skills = null; // a new chat starts with the skills of the most recent chat (LastSkills)
                _transcript.Confirmed = null; // values confirmed in the old chat are asked again
                MigrateLegacyFolder(); // an old chat's single folder becomes its project first (even with the feature off), or it would be lost
                _transcript.WorkFolder = null; // legacy single folder; the project (ProjectId) stays for the new chat, the ticked scope does not
                _transcript.ImageTotal = 0;
                _transcript.AttachedFiles.Clear(); // files of the old chat are no longer readable by Claude
                Ui.SetChatImageCount(0);
                _transcript.WorkScope = null;
                _transcript.ContextTokens = 0;
                SaveTranscript();
                Ui.LoadTranscript(_transcript, false);
                OnChatShown();
                ShowWorkFolder();
            }
            _undoAvailable = false;
            if (_sidecar.State == SidecarState.Failed) { if (Activation.IsAllowed) _sidecar.Restart(); }
            else _ipc.Send(new Dictionary<string, object> { ["type"] = "new_session" });
        }

        /// <summary>Ends the current turn: closes the undo group, saves the transcript, unlocks the UI. Thread-safe.</summary>
        private void EndTurn(string errorNote, bool canRetry, Dictionary<string, object> usage = null)
        {
            ChatEntry assistant;
            HashSet<string> handles;
            DateTime started;
            int gen;
            Autodesk.AutoCAD.DatabaseServices.Database turnDb;
            Document turnStartDoc;
            List<string> suggestions;
            SelfCheckSummary selfCheck;
            lock (_gate)
            {
                if (!_busy) return;
                _busy = false;
                selfCheck = _selfCheck;
                _selfCheck = null;
                turnDb = _turnDb;
                _turnDb = null;
                turnStartDoc = _turnStartDoc;
                _turnStartDoc = null;
                suggestions = _turnSuggestions.ToList();
                _turnSuggestions.Clear();
                assistant = _assistant;
                _assistant = null;
                handles = new HashSet<string>(_turnHandles, StringComparer.OrdinalIgnoreCase);
                started = _turnStarted;
                gen = _chatGen;
                if (assistant != null)
                {
                    assistant.Text = _assistantText.ToString().Trim();
                    assistant.Handles = handles.ToList();
                }
            }
            // same Dispatcher queue as the streamed text/tool rows → runs after them
            Ui.Enqueue(() => MainThread.RunInAppContext(() =>
            {
                bool hadGroup = Undo.IsOpen;
                bool wrote = hadGroup && !_foreignChangeDuringTurn;
                if (hadGroup) { if (wrote) _undos.AddTurn(); else _undos.Reset(); }
                Undo.End();
                var macroCalls = _recorder.Take();
                var changes = BuildChangeSummary(turnDb);
                History.TurnDb = null;
                History.DiscardPendingVersion(); // prepared for a turn that did not change the drawing
                try
                {
                    // the "biên bản": what the drawing looks like after this turn
                    if (turnStartDoc != null && !turnStartDoc.IsDisposed && gen == _chatGen)
                        History.AfterTurn(turnStartDoc, KeyFor(turnStartDoc), DrawingPathOf(turnStartDoc));
                }
                catch (Exception ex) { Logger.Warn("snapshot after turn failed: " + ex.Message); }
                if (gen != _chatGen)
                {
                    // New chat / drawing switch happened meanwhile: the old reply belongs nowhere
                    lock (_gate) { _turnDoc = null; _turnInvalidReason = null; }
                    Ui.DiscardAssistant();
                    Ui.SetBusy(false);
                    ReturnQueuedToInput(); // it was written for the other chat
                    _turnAsked = false;
                    _trayAttention = null;
                    StatusTray.Set(_ipc.IsConnected ? StatusTray.State.Ready : StatusTray.State.Offline);
                    return;
                }
                lock (_gate)
                {
                    _turnDoc = null;
                    _turnInvalidReason = null;
                }
                _undoAvailable = wrote;
                bool empty = assistant == null || (assistant.Text.Length == 0 && assistant.Tools.Count == 0);
                if (!empty)
                {
                    assistant.Changes = changes;
                    assistant.SelfCheck = selfCheck;
                    bool canMacro = macroCalls != null;
                    if (canMacro) { _turnMacros.Remove(assistant); _turnMacros.Add(assistant, macroCalls); }
                    _transcript?.Entries.Add(assistant);
                    Ui.EndProgress(string.IsNullOrEmpty(errorNote) && !_turnCancelled);
                    Ui.EndAssistant(assistant, wrote, canMacro);
                }
                else Ui.DiscardAssistant();
                // an agent error without any reply (login, rate limit, crash) becomes a retry card
                if (string.IsNullOrEmpty(errorNote) && empty && !string.IsNullOrEmpty(_lastError)) errorNote = _lastError;
                // the usage limit already has its own card for this turn: no second, generic "Lượt bị lỗi" card
                bool limitHit = _limitHitTurn == _turnSeq;
                if (limitHit) errorNote = null;
                else _rearmAutoRetry = false; // the resent request went through
                if (!string.IsNullOrEmpty(errorNote))
                {
                    _transcript?.Entries.Add(new ChatEntry { Role = "error", Text = errorNote });
                    Ui.AddErrorCard(errorNote, canRetry && _lastPayload != null);
                }
                SaveTranscript();
                if (_turnCancelled) Ui.EndAsk(); // bấm Dừng: không hiện popup của lượt đã bỏ
                // rà soát thư mục (FB-18): chưa hết sổ thì tự chạy lượt kế, lượt vừa rồi chưa phải là kết quả
                bool goOn = ReviewGoesOn(_turnCancelled ? "cậu bấm Dừng" : limitHit ? "hết hạn mức tài khoản" : !string.IsNullOrEmpty(errorNote) || empty ? "lượt bị lỗi" : _turnAsked ? "CAD đang chờ cậu trả lời" : _queued != null ? "cậu vừa nhắn tin khác" : null, out var reviewed);
                Ui.SetBusy(false);
                if (goOn)
                {
                    StatusTray.Set(StatusTray.State.Busy);
                    if (usage != null) ShowUsage(usage);
                    Ui.Enqueue(() => MainThread.Post(() => Guard("review", ContinueReview)));
                    return;
                }
                if (_settings.Suggestions && suggestions.Count > 0 && string.IsNullOrEmpty(errorNote) && !limitHit) Ui.AddSuggestions(suggestions);
                if (usage != null) ShowUsage(usage);
                if (!limitHit) MaybeNotify(assistant, errorNote, started); // a turn stopped by the limit is not "xong"
                ReportTurnOnTray(assistant, errorNote, limitHit);
                if (!empty && string.IsNullOrEmpty(errorNote) && !limitHit && !_turnCancelled && !_turnAsked) FinishTurn(assistant, hadGroup, wrote, handles, changes, turnStartDoc); // FB-14, FB-15
                if (reviewed != null) Ui.ShowDone(new DoneItem { Turn = true, Title = "Đã rà soát hết thư mục", Summary = $"{reviewed.Total} file: đọc được {reviewed.Read}, không đọc được {reviewed.Bad} (lý do ở bảng 📋 trong khung chat).", Markdown = assistant?.Text ?? "" });
                KeepProposedFix(_turnPlanned);
                if (_pendingSwitch)
                {
                    _pendingSwitch = false;
                    var active = AcApp.DocumentManager.MdiActiveDocument;
                    if (!IsVersionDoc(active) && active != _transcriptDoc) LoadTranscriptFor(active);
                }
                bool answering = _pendingConfirm.HasValue || _pendingPlan.HasValue;
                if (_pendingConfirm.HasValue) { var c = _pendingConfirm.Value; _pendingConfirm = null; AnswerConfirm(c.id, c.yes); }
                if (_pendingPlan.HasValue) { var pp = _pendingPlan.Value; _pendingPlan = null; AnswerPlan(pp.id, pp.kind); }
                if (_queued != null && !answering)
                {
                    // Send it only after a clean turn that asked nothing: after an error, a usage limit or a
                    // "đồng ý?" card the text goes back to the input box and the user decides.
                    bool clean = string.IsNullOrEmpty(errorNote) && !limitHit && !_turnAsked;
                    if (clean)
                    {
                        var q = _queued;
                        _queued = null;
                        Ui.SetQueued(null);
                        MainThread.Post(() => SendComposed(q));
                    }
                    else ReturnQueuedToInput();
                }
                _turnAsked = _turnPlanned = false;
            }));
        }

        private void MaybeNotify(ChatEntry assistant, string error, DateTime started)
        {
            if (_turnAsked) return; // đang chờ trả lời: đã báo riêng (OnAskShown), không phải "đã xong"
            if (!_settings.Notify || DateTime.UtcNow - started < NotifyAfter || !Notifier.AutoCadInBackground()) return;
            string text = error ?? MarkdownLite.ToPlainText(assistant?.Text ?? "").Split('\n').FirstOrDefault() ?? "Đã xong.";
            Notifier.Show(error != null ? "ClaudeCAD: lượt bị lỗi" : "ClaudeCAD đã xong", string.IsNullOrWhiteSpace(text) ? "Đã xong." : text);
        }

        private void ShowUsage(Dictionary<string, object> u)
        {
            double inT = u.TryGetValue("input_tokens", out var a) && a is double x ? x : 0;
            double outT = u.TryGetValue("output_tokens", out var b) && b is double y ? y : 0;
            string cost = u.TryGetValue("session_cost_usd", out var c) && c is double z ? $" · phiên ≈ ${z.ToString("0.00", CultureInfo.InvariantCulture)}" : "";
            _usageText = $"Lượt vừa rồi: ↑{Kilo(inT)} ↓{Kilo(outT)} token{cost}";
            Ui.SetUsage(_usageText);
        }

        private static string Kilo(double n) => n >= 1000 ? (n / 1000).ToString("0.0", CultureInfo.InvariantCulture) + "k" : n.ToString("0", CultureInfo.InvariantCulture);
    }
}
