using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Autodesk.AutoCAD.ApplicationServices;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.Sidecar;
using ClaudeCAD.Plugin.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: bộ điều khiển gắn với một bản vẽ (docs/spec-lam-viec-song-song.md, đợt 2–3). Home = null: đi theo bản vẽ đứng trước như cũ.
    public sealed partial class ChatController
    {
        private readonly ChatHub _hub;
        private readonly ChatControl _ui = new ChatControl();
        public Document Home { get; private set; }
        /// <summary>Số của trợ lý trong phiên AutoCAD này (tên pipe, thư mục skill).</summary>
        public int Slot { get; }
        public ChatControl Control => _ui;

        public bool Started => _started;

        private DateTime _lastActive = DateTime.UtcNow;
        private bool _restartWhenIdle;
        private bool _refreshLater;
        private DateTime? _waitingSince;   // có việc muốn chạy mà hết chỗ, hoặc đang xếp hàng

        /// <summary>Bản vẽ của khung chat này: bản vẽ nhà, hoặc bản vẽ đứng trước khi chỉ có một bộ điều khiển.</summary>
        private Document ActiveDoc => _hub.PerFile ? Home : AcApp.DocumentManager.MdiActiveDocument;

        public bool InFront => !_hub.PerFile || Home == null || AcApp.DocumentManager.MdiActiveDocument == Home;

        private bool Shown => _hub.IsFront(this) && _palette.InView;

        /// <summary>Khung chat mở lúc chưa có bản vẽ nào: nhận bản vẽ đầu tiên, nếu chưa chat gì.</summary>
        internal bool Adopt(Document doc)
        {
            if (Home != null || _busy || _transcript?.Entries.Count > 0) return false;
            Home = doc;
            if (_started) { WatchDoc(doc); LoadTranscriptFor(doc); }
            return true;
        }

        internal bool ShowsVersion(Document doc) => _openingVersion.HasValue || _versionDocs.ContainsKey(doc);

        internal IEnumerable<ChatTranscript> OpenTabs => _transcript?.Tabs.ToList() ?? new List<ChatTranscript>();

        internal bool OwnsKey(string key) => _docKeys.ContainsValue(key);

        /// <summary>Bản vẽ này (hoặc phiên bản cũ của nó) vừa ra trước.</summary>
        internal void OnFront()
        {
            _lastActive = DateTime.UtcNow;
            var active = AcApp.DocumentManager.MdiActiveDocument;
            if (_started) OnDocumentActivatedCore(this, active);
            if (active != Home) return;
            if (_refreshLater && Home != null) RegenWhenIdle();
            BackInFront();
            if (_uiAllowed != Activation.IsAllowed) AdoptAccess();
            else if (Activation.IsAllowed) _sidecar.EnsureStarted();
            RefreshNotices();
            RefreshTermWarning();
        }

        internal void OnClosing(Document doc)
        {
            if (doc == Home && _queued != null && _transcript != null)
            {
                _transcript.Entries.Add(new ChatEntry { Role = "note", Text = "Tin chưa gửi (bản vẽ đóng khi tin còn chờ):\n" + _queued.Text });
                _queued = null;
            }
            if (doc == Home && _busy)
            {
                // phần CAD đã viết được trước khi bản vẽ đóng
                lock (_gate)
                {
                    if (_assistant != null && _assistantText.Length > 0)
                    {
                        _assistant.Text = _assistantText.ToString().Trim();
                        _transcript?.Entries.Add(_assistant);
                    }
                    _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = "Bản vẽ bị đóng giữa lượt nên CAD đã dừng." });
                }
                FailFrontWait("Bản vẽ đã đóng.");
            }
            OnDocumentToBeDestroyedCore(doc);
            if (doc == Home) lock (_gate) { _busy = false; _assistant = null; }   // đã ghi phần dở ở trên: lượt không kết thúc lần nữa
        }

        /// <summary>Vì sao nên hỏi trước khi đóng bản vẽ này; null = cứ đóng.</summary>
        internal string CloseWarning => _busy ? "CAD đang làm dở trên bản vẽ này." : _compacting ? null : _waiting.Any || _queued != null ? "Còn tin đang chờ, chưa gửi cho CAD." : null;

        private bool ViewingVersion => _hub.PerFile && IsVersionDoc(AcApp.DocumentManager.MdiActiveDocument);

        // ------------------------------------------------------------------ chờ bản vẽ ra trước

        private readonly object _frontGate = new object();
        private TaskCompletionSource<bool> _frontWait;
        private readonly HashSet<string> _frontCalls = new HashSet<string>();

        /// <summary>Lệnh cần bản vẽ đứng trước mà người dùng đang ở bản vẽ khác: báo tiếng + icon rồi chờ, không hết giờ.</summary>
        public Task WaitForFront(string callId, string tool)
        {
            Task wait;
            bool first;
            lock (_frontGate)
            {
                if (!_busy) throw new FatalToolException("Lượt này đã kết thúc. Không làm tiếp; chờ tin nhắn sau của người dùng.");
                first = _frontWait == null;
                if (first) _frontWait = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _frontCalls.Add(callId ?? "");
                wait = _frontWait.Task;
            }
            _ipc.Send(new Dictionary<string, object> { ["type"] = "tool_wait", ["id"] = callId, ["waiting"] = true });
            if (first)
                MainThread.Post(() => Quiet("wait for front", () =>
                {
                    if (InFront) { BackInFront(); return; }   // vừa quay lại
                    string name = SafeDocName(Home), what = ToolLabels.Describe(tool);
                    Logger.Info($"tool {tool} waits for its drawing to come to the front");
                    Ui.SetToolStatus($"⏸ Chờ cậu mở {name} để làm tiếp: {what}");
                    System.Media.SystemSounds.Exclamation.Play();
                    _hub.Front.Ui.ShowToast($"🔔 {name} cần cậu mở ra để làm tiếp ({what}). Bấm tên file ở đầu khung chat.", ChatControl.ToastKind.Warning, 10);
                    _hub.Tray(this, StatusTray.State.Attention, "chờ cậu mở bản vẽ");
                    if (!_palette.InView) StatusTray.Bubble("ClaudeCAD", $"{name} cần cậu mở ra để làm tiếp.");
                    if (Notifier.AutoCadInBackground())
                    {
                        Notifier.Flash(AcApp.MainWindow.Handle);
                        if (_settings.Notify) Notifier.Show("ClaudeCAD", $"{name} cần cậu mở ra để làm tiếp.");
                    }
                    _hub.StateChanged();
                }));
            return wait;
        }

        private bool WaitsForFront { get { lock (_frontGate) return _frontWait != null; } }

        private void BackInFront()
        {
            TaskCompletionSource<bool> w;
            List<string> calls;
            lock (_frontGate)
            {
                w = _frontWait;
                _frontWait = null;
                calls = _frontCalls.ToList();
                _frontCalls.Clear();
            }
            if (w == null) return;
            foreach (var id in calls) _ipc.Send(new Dictionary<string, object> { ["type"] = "tool_wait", ["id"] = id, ["waiting"] = false });
            if (_busy) _hub.Tray(this, StatusTray.State.Busy);
            Ui.SetToolStatus("Tiếp tục...");
            w.TrySetResult(true);
            _hub.StateChanged();
        }

        private void FailFrontWait(string why)
        {
            TaskCompletionSource<bool> w;
            lock (_frontGate) { w = _frontWait; _frontWait = null; _frontCalls.Clear(); }
            w?.TrySetException(new FatalToolException(why + " Dừng lại, không làm tiếp."));
        }

        public void RefreshLater() => _refreshLater = true;

        private bool _regenPosted;

        /// <summary>
        /// Các thay đổi vẽ lúc bản vẽ nằm sau có thể không tự hiện khi mở ra. Vẽ lại lúc AutoCAD rảnh (trong sự kiện kích hoạt thì cửa sổ chưa chắc đã sẵn),
        /// mọi khung nhìn, và không chen vào lệnh cậu đang gõ. Chưa vẽ lại được thì lần mở sau làm tiếp.
        /// </summary>
        private void RegenWhenIdle()
        {
            if (_regenPosted) return;
            _regenPosted = true;
            EventHandler onIdle = null;
            onIdle = (s, e) =>
            {
                try
                {
                    var doc = Home;
                    bool here = doc != null && !doc.IsDisposed && AcApp.DocumentManager.MdiActiveDocument == doc;
                    if (here && !string.IsNullOrEmpty(doc.CommandInProgress)) return;   // chờ lệnh đang gõ xong
                    AcApp.Idle -= onIdle;
                    _regenPosted = false;
                    if (!here || !_refreshLater) return;
                    _refreshLater = false;
                    try { ((dynamic)doc.GetAcadDocument()).Regen(1); }   // acAllViewports
                    catch (Exception ex) { Logger.Warn("regen all viewports: " + ex.Message); doc.Editor.Regen(); }
                    doc.Editor.UpdateScreen();
                }
                catch (Exception ex)
                {
                    AcApp.Idle -= onIdle;
                    _regenPosted = false;
                    Logger.Error("regen after background work", ex);
                }
            };
            AcApp.Idle += onIdle;
        }

        // ------------------------------------------------------------------ trạng thái cho dải các file

        internal (string mark, string text, bool urgent) FileState =>
            WaitsForFront ? ("🔔", "cần cậu mở ra để làm tiếp", true)
            : _busy ? ("⏳", "đang chạy" + (_transcript?.Tabs.Count > 1 ? " luồng " + _transcript.Number : ""), false)
            : _ui.AnyAsk ? ("⏸", "chờ cậu trả lời", true)
            : _compacting ? ("⏳", "đang nén", false)
            : _waiting.Any ? ("◷", WaitsForSlot ? $"chờ chỗ chạy, thứ {_hub.Place(this)}" : "có tin đang chờ", false)
            : ((string)null, null, false);

        private bool WaitsForSlot => _hub.PerFile && _waiting.Any && !EngineHeld && !SlotFree;

        internal string UsageText => _usageText;

        /// <summary>Các luồng của file này đang có việc.</summary>
        internal List<(string tab, string text, bool urgent)> Work()
        {
            var rows = new List<(string, string, bool)>();
            foreach (var t in OpenTabs)
            {
                bool engine = t == _transcript;
                var ahead = new List<ChatTranscript>();
                if (EngineHeld && !engine) ahead.Add(_transcript);
                if (_waiting.Has(t.TabId)) ahead.AddRange(_waiting.Ahead(t.TabId).Select(TabOf).Where(x => x != null));
                var (mark, text, urgent) = new TabWork
                {
                    NeedsFront = engine && WaitsForFront, Running = engine && _busy, Compacting = engine && _compacting,
                    Ran = DateTime.UtcNow - _turnStarted,
                    Asks = !(engine && _busy) && (_ui.HasAsk(t.TabId) || !string.IsNullOrEmpty(t.Waiting)),
                    Waiting = _waiting.Of(t.TabId).Count + (engine && _queued != null ? 1 : 0),
                    After = WaitsForSlot ? $"chờ chỗ chạy, thứ {_hub.Place(this)}" : ahead.Count > 0 ? "sau luồng " + string.Join(", ", ahead.Select(x => x.Number).Distinct()) : null,
                }.Describe();
                if (mark != null) rows.Add((t.TabId, $"{mark} Luồng {t.Title}: {text}", urgent));
            }
            return rows;
        }

        internal void OpenTabFromBoard(string tab) => Guard("open tab", () => ChooseTab(tab));

        // ------------------------------------------------------------------ bản vẽ đang nằm sau: việc không cần màn hình làm trước

        private bool _behindTold;

        /// <summary>
        /// Người dùng vừa sang bản vẽ khác: ghi một lần vào kết quả lệnh, để CAD làm hết các bước chạy nền được rồi mới tới bước phải chờ người dùng quay lại.
        /// </summary>
        private async Task NoteBehind(Dictionary<string, object> response)
        {
            if (!_hub.PerFile || !(response.TryGetValue("ok", out var ok) && ok is bool b && b) || !(response.TryGetValue("result", out var r) && r is Dictionary<string, object> result) || ImageLimits.ResultHasImage(response)) return;
            bool tell = await MainThread.InvokeAsync(() =>
            {
                bool behind = !InFront, first = behind && !_behindTold;
                _behindTold = behind;
                return first;
            }).ConfigureAwait(false);
            if (tell) result["drawing_behind"] = "The user is now looking at another drawing; this one keeps working in the background. These tools wait until the user comes back: "
                + string.Join(", ", FrontTools.Front) + ", draw_hatch with inside_points. Do every step that does not need them first and leave them for the end; still call them when they are the only steps left.";
        }

        // ------------------------------------------------------------------ chỗ chạy (tối đa 3 file)

        internal DateTime? WaitingSince => _waiting.Any ? _waitingSince ?? (_waitingSince = DateTime.UtcNow) : (_waitingSince = null);

        /// <summary>Có việc và chạy được ngay nếu còn chỗ (không tính file đang kẹt vì lý do riêng, để không chặn file khác).</summary>
        internal bool WantsTurn => !EngineHeld && !ViewingVersion && WaitingSince.HasValue && _ipc.IsConnected && _limitHitTurn != _turnSeq && Activation.IsAllowed && !_waiting.AllHeld(HeldItem);

        /// <summary>Đang chiếm một chỗ chạy (giữa hai lượt của một đợt rà soát cũng tính).</summary>
        internal bool HoldsSlot => _busy || _review != null || _slotGranted;

        /// <summary>
        /// DrainNow vừa giành được chỗ cho việc đang lấy ra: giữ tới khi lượt mở. Không có nó thì việc đã rời hàng bị tính là "vừa tới", phải nhường
        /// các file đang chờ và tự xếp lại xuống cuối, có thể chờ mãi.
        /// </summary>
        private bool _slotGranted;
        private bool SlotFree => _slotGranted || _hub.CanStart(this);

        internal void WakeQueue() => Drain();

        /// <summary>Hết chỗ chạy: giữ việc này trong hàng của file. true = đã giữ.</summary>
        private bool HoldForSlot(string text, Action send)
        {
            if (_transcript == null || SlotFree) return false;
            var chat = _transcript;
            _waiting.Add(chat.TabId, new WaitingItem { Run = send, Text = text, Drop = () => Ui.SetInputText(text) });
            WaitingChanged();
            Ui.ShowToast($"Đang có {FileSlots.Max} file chạy. Tin này tự chạy khi một file xong lượt.", ChatControl.ToastKind.Info, 6);
            _hub.StateChanged();
            return true;
        }

        // ------------------------------------------------------------------ dùng chung với các file khác

        internal void AdoptSettings()
        {
            Ui.ApplySettings(_settings);
            ApplyTheme();
            SendOptions();
        }

        internal void AdoptAccess()
        {
            if (!_started) return;
            bool now = Activation.IsAllowed;
            if (_uiAllowed == now) return;
            _uiAllowed = now;
            if (now)
            {
                Ui.RemoveLockedCard();
                if (_hub.IsFront(this)) _sidecar.EnsureStarted();
            }
            else
            {
                _sidecar.Stop();
                if (Activation.IsActivated) ShowLockedCard(); else ShowActivationCard(force: true);
            }
        }

        internal void RestartWhenIdle()
        {
            if (!_started || !_sidecar.IsRunning) return;
            if (_busy || _compacting) { _restartWhenIdle = true; return; }
            _restartWhenIdle = false;
            RestartSidecarQuietly(alone: true);
        }

        internal void SleepIfIdle(TimeSpan after)
        {
            if (!_started || EngineHeld || _waiting.Any || !_sidecar.IsRunning || DateTime.UtcNow - _lastActive < after) return;
            Logger.Info("assistant of an idle drawing stopped");
            _restartExpected = true;
            Task.Run(() => _sidecar.Stop());
        }
    }
}
