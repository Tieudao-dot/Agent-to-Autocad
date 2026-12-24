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
    // ChatController, part: activation, device list, owner notices, recheck when used, usage term.
    public sealed partial class ChatController
    {
        // ================================================================= v0.9.4: activation

        private bool _activationCardShown;
        private bool _activating;
        private static bool _autoRequested; // the automatic request is sent once per AutoCAD session at most

        /// <summary>False (and the matching 🔒 card is shown) while this machine may not use the plugin:
        /// no valid licence, or the owner's device list says Disabled / Chờ duyệt / unreachable too long.</summary>
        private bool RequireActivation()
        {
            if (Activation.IsAllowed) return true;
            if (!Activation.IsActivated)
            {
                ShowActivationCard(force: true); // the palette reuses the live card (brings it into view)
                Ui.SetToolStatus("Cần kích hoạt ClaudeCAD trên máy này trước. " + Activation.Contact + ".");
            }
            else
            {
                if (_uiAllowed != false)
                {
                    // the term ran out between two checks: lock now (the timer / hourly check would do the same)
                    _uiAllowed = false;
                    _sidecar.Stop();
                }
                ShowLockedCard();
                Ui.SetToolStatus(Activation.BlockedMessage);
            }
            return false;
        }

        /// <summary>
        /// The activation card. The first time per day on a machine without a licence the request (machine code +
        /// device name) is emailed to the owner by itself — like the installer does — so a copied or .zip install
        /// still reaches the owner.
        /// </summary>
        private void ShowActivationCard(bool force = false)
        {
            if (_activationCardShown && !force) return;
            _activationCardShown = true;
            bool auto = !_autoRequested && Activation.ShouldAutoRequest && Activation.ServiceUrl != null;
            if (auto) _autoRequested = true;
            Ui.AddActivationCard(Activation.MachineCode, Activation.DeviceName, Activation.Contact,
                auto ? "Đang gửi yêu cầu kích hoạt cho chủ plugin..." : "Bấm \"Gửi yêu cầu kích hoạt\" để chủ plugin nhận mã máy qua email, hoặc nhắn mã máy qua Zalo.",
                canCheck: Activation.ServiceUrl != null);
            if (auto) RequestActivation();
        }

        private void RequestActivation()
        {
            Activation.RequestAsync().ContinueWith(t =>
            {
                var (ok, msg) = t.IsFaulted ? (false, "Không gửi được yêu cầu: " + ErrorText.Reason(t.Exception)) : t.Result;
                Ui.SetActivationStatus(msg, !ok);
                if (ok) Ui.ShowToast("Đã gửi yêu cầu kích hoạt", ChatControl.ToastKind.Info, 5);
            });
        }

        private void SubmitActivation(string input)
        {
            if (_activating) return;
            _activating = true;
            Activation.ActivateAsync(input).ContinueWith(t =>
            {
                _activating = false;
                var (ok, msg) = t.IsFaulted ? (false, "Kích hoạt lỗi: " + ErrorText.Reason(t.Exception)) : t.Result;
                Ui.SetActivationStatus(msg, !ok, ok);
                if (!ok) return;
                Ui.ShowToast("Đã kích hoạt ClaudeCAD", ChatControl.ToastKind.Success, 6);
                Ui.Enqueue(() =>
                {
                    StartDeviceWatch();
                    _uiAllowed = Activation.IsAllowed;
                    _hub.AccessChanged(this);
                    if (Activation.IsAllowed)
                    {
                        _sidecar.EnsureStarted(); // not started while the machine had no licence
                        ShowWelcome(autoLogin: true); // next step: Claude sign-in (opens by itself when needed)
                    }
                    else
                    {
                        ShowLockedCard();
                        CheckDeviceStatus(manual: false); // an old status.txt may hide a fresh approval
                    }
                });
            });
        }

        // ================================================================= v0.9.4: device list (Google Sheet of the owner)

        // dùng chung cho mọi khung chat của phiên AutoCAD này
        private static System.Threading.Timer _deviceTimer;
        private static int _deviceChecking;

        /// <summary>🔒 card for a licensed machine the owner locked / has not approved; one live card.</summary>
        private void ShowLockedCard() => Ui.AddLockedCard(Activation.BlockedMessage);

        /// <summary>
        /// Checks the owner's decision now and then every hour (plus at every AutoCAD start; ~6 hours before v0.9.9),
        /// for activated machines (lock / unlock, the owner's notice) and for machines waiting for approval (Active in
        /// the sheet → licence, no key).
        /// </summary>
        private void StartDeviceWatch()
        {
            if (Activation.ServiceUrl == null || _deviceTimer != null) return;
            _deviceTimer = new System.Threading.Timer(_ => (_hub.FrontOrNull ?? this).CheckDeviceStatus(manual: false), null,
                TimeSpan.FromSeconds(2), DeviceCheckInterval);
        }

        internal static readonly TimeSpan DeviceCheckInterval = TimeSpan.FromHours(1);

        // ================================================================= v0.9.9: owner notices (device management 2)

        private static string _updateCardKey = "";  // the update card of this AutoCAD session: the same one is not shown again
        private static bool _legacyNotePending;     // the daily check just found a newer release (old-style note)
        private static string _legacyNotes = "";

        private void OnUpdateFound(UpdateManifest m)
        {
            _legacyNotes = m.Notes ?? "";
            _legacyNotePending = true;
            Ui.Enqueue(RefreshNotices);
        }

        private void OnNoticeReceived(NoticeCheck n) => Ui.Enqueue(RefreshNotices);

        /// <summary>
        /// One update card (or the old note) and the owner's new message, from the kept notice and the newest release
        /// (NoticeLogic.Decide). Runs on the UI thread after every status check and daily update check.
        /// </summary>
        private void RefreshNotices()
        {
            if (_disposed || !_hub.IsFront(this)) return;
            try
            {
                var notice = Activation.IsAllowed ? Activation.Notice : null; // a locked machine: only the 🔒 card matters
                var p = NoticeLogic.Decide(UpdateService.CurrentVersion, notice, UpdateService.KnownLatest);
                if (p.Kind == UpdatePromptKind.LegacyNote)
                {
                    if (_legacyNotePending)
                    {
                        _legacyNotePending = false;
                        var msg = p.Title + (string.IsNullOrEmpty(_legacyNotes) ? "" : "\n" + _legacyNotes);
                        Ui.AddNote(msg);
                        Ui.ShowToast(msg, ChatControl.ToastKind.Info, 10);
                    }
                }
                else
                {
                    _legacyNotePending = false;
                    if (p.Kind == UpdatePromptKind.None && p.Version.Length > 0) Logger.Info("update " + p.Version + " not shown (owner: Không báo)");
                    if (p.Key != _updateCardKey)
                    {
                        _updateCardKey = p.Key;
                        if (p.Kind == UpdatePromptKind.None) Ui.RemoveUpdateCard();
                        else if (!p.Download) ShowUpdateCard(p);
                        else
                        {
                            // "Tải về" only for an installer that exists: a version never released (typed in the sheet)
                            // would open a GitHub 404 page. Offline / unknown → the button stays.
                            var key = p.Key;
                            UpdateService.InstallerExistsAsync(NoticeLogic.DownloadUrl(p.Version)).ContinueWith(t =>
                            {
                                bool? exists = t.Status == System.Threading.Tasks.TaskStatus.RanToCompletion ? t.Result : null;
                                Ui.Enqueue(() =>
                                {
                                    if (_disposed || _updateCardKey != key) return; // a newer decision replaced this card
                                    if (exists == false) Logger.Warn("no installer on the release page for " + p.Version);
                                    ShowUpdateCard(NoticeLogic.ApplyInstallerCheck(p, exists));
                                });
                            });
                        }
                    }
                }
                if (notice != null && notice.MessageId != null && !Activation.MessageShown(notice.MessageId))
                {
                    Activation.MarkMessageShown(notice.MessageId);
                    Ui.AddOwnerMessageCard(notice.MessageText);
                    Ui.ShowToast("Tin nhắn từ chủ plugin", ChatControl.ToastKind.Info, 8);
                }
            }
            catch (Exception ex) { Logger.Warn("notices not shown: " + ex.Message); }
        }

        private void ShowUpdateCard(UpdatePrompt p)
        {
            Ui.AddUpdateCard(p.Title, p.Detail, p.Download ? NoticeLogic.DownloadUrl(p.Version) : null, p.BelowMin);
            Ui.ShowToast(p.Title, p.BelowMin ? ChatControl.ToastKind.Warning : ChatControl.ToastKind.Info, 8);
        }

        /// <summary>
        /// Asks the activation service for this machine's signed status and locks / unlocks the palette when the
        /// owner's decision changed. manual = the user pressed "Kiểm tra lại" (always report the outcome).
        /// </summary>
        private void CheckDeviceStatus(bool manual) => CheckDeviceStatusAsync(manual);

        private static System.Threading.Tasks.Task<(bool ok, string msg)> _deviceCheckTask;

        /// <summary>CheckDeviceStatus that can be awaited (v0.9.14 check now); a check already running is shared.</summary>
        private System.Threading.Tasks.Task<(bool ok, string msg)> CheckDeviceStatusAsync(bool manual)
        {
            if (Activation.ServiceUrl == null) return System.Threading.Tasks.Task.FromResult((false, "plugin này không có địa chỉ máy chủ kích hoạt"));
            if (System.Threading.Interlocked.Exchange(ref _deviceChecking, 1) == 1)
                return _deviceCheckTask ?? System.Threading.Tasks.Task.FromResult((true, ""));
            _lastDeviceCheck = DateTime.UtcNow;
            // what the palette shows now (not a fresh look at the clock: a term may have run out since the last check,
            // and the palette must then lock even when this check cannot reach the service)
            bool before = _uiAllowed ?? Activation.IsAllowed;
            var task = Activation.CheckStatusAsync().ContinueWith(t =>
            {
                System.Threading.Interlocked.Exchange(ref _deviceChecking, 0);
                var (ok, msg) = t.IsFaulted
                    ? (false, "Không kiểm tra được trạng thái: " + ErrorText.Reason(t.Exception))
                    : t.Result;
                bool after = Activation.IsAllowed;
                _uiAllowed = after;
                Ui.Enqueue(RefreshTermWarning);
                Ui.Enqueue(() => _hub.AccessChanged(this));
                if (after == before)
                {
                    if (manual) ShowGateStatus(msg, !ok);
                    return (ok, msg);
                }
                bool expired = Activation.TermExpired || Activation.DeviceStatus.Status == "expired";
                Ui.Enqueue(() =>
                {
                    if (after)
                    {
                        Ui.RemoveLockedCard();
                        Ui.SetActivationStatus("Chủ plugin đã duyệt máy này — đã kích hoạt.", false, done: true);
                        Ui.ShowToast("ClaudeCAD đã được mở khóa", ChatControl.ToastKind.Success, 6);
                        _sidecar.EnsureStarted();
                        ShowWelcome(autoLogin: true);
                    }
                    else
                    {
                        _sidecar.Stop(); // no assistant for a machine the owner locked
                        ShowLockedCard();
                        Ui.SetToolStatus(Activation.BlockedMessage);
                        Ui.ShowToast(expired ? "ClaudeCAD đã hết thời hạn sử dụng" : "ClaudeCAD đã bị chủ plugin tạm khóa", ChatControl.ToastKind.Warning, 8);
                    }
                });
                return (ok, msg);
            });
            _deviceCheckTask = task;
            return task;
        }

        // ================================================================= v0.9.14: check_updates / ⟳ Kiểm tra cập nhật

        private static DateTime? _lastCheckNow;
        private static Dictionary<string, object> _lastCheckNowResult;
        private static readonly object _checkNowGate = new object();

        /// <summary>
        /// Asks the owner's server (status, notice, term) and GitHub (latest.json) now, shows the update card again
        /// (also one hidden with "Để sau") and returns what Claude / the ⚙ button says (NoticeLogic.Describe): the same
        /// decision as the card. At most once a minute (NoticeLogic.CheckNowGap), then the last answer. Runs off the
        /// AutoCAD main thread: the network may take seconds.
        /// </summary>
        internal async System.Threading.Tasks.Task<Dictionary<string, object>> CheckUpdatesNowAsync()
        {
            var now = DateTime.UtcNow;
            lock (_checkNowGate)
            {
                var wait = NoticeLogic.CheckNowWait(_lastCheckNow, now);
                if (wait != null)
                {
                    var last = _lastCheckNow.Value.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                    var secs = (int)Math.Ceiling(wait.Value.TotalSeconds);
                    var r = _lastCheckNowResult != null ? new Dictionary<string, object>(_lastCheckNowResult)
                        : new Dictionary<string, object> { ["say"] = "Đang kiểm tra." };
                    r["say"] = $"Vừa kiểm tra lúc {last}, thử lại sau {secs} giây. " + r["say"];
                    r["rate_limited"] = true;
                    return r;
                }
                _lastCheckNow = now;
            }
            var device = CheckDeviceStatusAsync(manual: false);
            var latest = UpdateService.CheckNowAsync(m => _legacyNotes = m.Notes ?? "");
            var both = System.Threading.Tasks.Task.WhenAll(device, latest);
            await System.Threading.Tasks.Task.WhenAny(both, System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(20))).ConfigureAwait(false); // the tool call times out at 30 s
            var errors = new List<string>();
            if (!device.IsCompleted || device.IsFaulted || !device.Result.ok) errors.Add("không hỏi được máy chủ của chủ plugin");
            bool latestRead = latest.IsCompleted && !latest.IsFaulted && latest.Result == null;
            if (!latestRead) errors.Add(latest.IsCompleted && !latest.IsFaulted && latest.Result != null ? latest.Result : "không đọc được danh sách bản mới trên GitHub");
            var at = DateTime.Now.ToString("HH:mm dd/MM", CultureInfo.InvariantCulture);

            Dictionary<string, object> result;
            if (!Activation.IsAllowed)
                result = new Dictionary<string, object> { ["current"] = "", ["update"] = null, ["download_button"] = false, ["checked_at"] = at, ["say"] = Activation.BlockedMessage };
            else
            {
                var notice = Activation.Notice;
                var raw = NoticeLogic.Decide(UpdateService.CurrentVersion, notice, UpdateService.KnownLatest);
                var shown = raw;
                if (raw.Download)
                {
                    bool? exists = null;
                    var ie = UpdateService.InstallerExistsAsync(NoticeLogic.DownloadUrl(raw.Version));
                    if (await System.Threading.Tasks.Task.WhenAny(ie, System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(6))).ConfigureAwait(false) == ie
                        && ie.Status == System.Threading.Tasks.TaskStatus.RanToCompletion) exists = ie.Result;
                    shown = NoticeLogic.ApplyInstallerCheck(raw, exists);
                }
                bool pinned = notice != null && notice.Ok && notice.Pin != null;
                result = NoticeLogic.Describe(shown, UpdateService.CurrentVersion, latestRead, pinned, at, errors.Count == 0 ? null : string.Join("; ", errors));
                Ui.Enqueue(() => Guard("update card", () =>
                {
                    if (_disposed) return;
                    if (raw.Kind == UpdatePromptKind.LegacyNote)
                    {
                        _legacyNotePending = true; // the note again, as right after the daily check
                        RefreshNotices();
                        return;
                    }
                    _updateCardKey = raw.Key;
                    if (raw.Kind == UpdatePromptKind.None) Ui.RemoveUpdateCard();
                    else Ui.AddUpdateCard(shown.Title, shown.Detail, shown.Download ? NoticeLogic.DownloadUrl(shown.Version) : null, shown.BelowMin);
                }));
            }
            Logger.Info("check updates now: " + result["say"]);
            lock (_checkNowGate) _lastCheckNowResult = result;
            return result;
        }

        /// <summary>⚙ ⟳ "Kiểm tra cập nhật": the same check, the answer as a note in the chat.</summary>
        private async void CheckUpdatesFromMenu()
        {
            try
            {
                Ui.ShowToast("Đang kiểm tra cập nhật…", ChatControl.ToastKind.Info, 3);
                var r = await CheckUpdatesNowAsync().ConfigureAwait(false);
                Ui.AddNote("⟳ " + r["say"]);
            }
            catch (Exception ex)
            {
                Logger.Warn("check updates (menu) failed: " + ex.Message);
                Ui.AddNote("Không kiểm tra được cập nhật: " + ErrorText.Reason(ex), true);
            }
        }

        // ================================================================= v0.9.13: the owner's decision reaches a machine in use sooner

        private static DateTime _lastDeviceCheck = DateTime.MinValue;

        /// <summary>A machine in use asks again when the last check is older than this (besides the hourly check).</summary>
        internal static readonly TimeSpan RecheckWhenUsed = TimeSpan.FromMinutes(15);

        /// <summary>
        /// Before 0.9.13 a palette left open picked up "Disabled" only at the hourly check (6 hours before 0.9.9), which
        /// looked like "Disabled but still working". Now every request also starts a background check when the last
        /// one is older than RecheckWhenUsed: the request goes ahead, and a Disabled answer locks the palette (and stops
        /// the assistant) a few seconds later. No extra calls while nobody uses the machine.
        /// </summary>
        private void MaybeRecheckDevice()
        {
            if (Activation.ServiceUrl != null && DateTime.UtcNow - _lastDeviceCheck > RecheckWhenUsed) CheckDeviceStatus(manual: false);
        }

        // ================================================================= v0.9.12: usage term per machine

        private bool? _uiAllowed;                     // the palette is unlocked (true) / shows a 🔒 card (false)
        private static System.Threading.Timer _termTimer;    // fires right after the term ends

        private void OnTermReceived(TermCheck t)
        {
            ScheduleTermLock();
            Ui.Enqueue(RefreshTermWarning);
        }

        /// <summary>
        /// A one-shot timer at the end of the term: the palette locks on time even if AutoCAD stays open and the
        /// network is down (the check then finds the kept term expired). Ends further than 40 days away are left to
        /// the hourly check, which reschedules this.
        /// </summary>
        private void ScheduleTermLock()
        {
            try
            {
                _termTimer?.Dispose();
                _termTimer = null;
                var t = Activation.Term;
                if (_disposed || t == null || !t.Limited) return;
                var due = t.ExpiresUtc.Value - DateTime.UtcNow + TimeSpan.FromSeconds(2);
                if (due <= TimeSpan.Zero || due > TimeSpan.FromDays(40)) return;
                _termTimer = new System.Threading.Timer(_ => (_hub.FrontOrNull ?? this).CheckDeviceStatus(manual: false), null, due, System.Threading.Timeout.InfiniteTimeSpan);
            }
            catch (Exception ex) { Logger.Warn("term timer: " + ex.Message); }
        }

        /// <summary>"Còn N ngày…": one ⏳ card per step (15 / 7 / 3 / 1 days left, below the term's length), on the UI thread.</summary>
        private void RefreshTermWarning()
        {
            if (_disposed || !_hub.IsFront(this) || !Activation.IsAllowed) return; // an expired / locked machine shows the 🔒 card instead
            try
            {
                var t = Activation.Term;
                var now = DateTime.UtcNow;
                var step = TermLogic.DueStep(t, now, Activation.TermShown);
                if (step == null) return;
                Activation.MarkTermShown(TermLogic.ShownKeys(t, step.Value));
                var text = TermLogic.WarningText(t, now, Activation.Contact);
                Ui.AddTermCard(text, urgent: step.Value <= 3);
                Ui.ShowToast(text, step.Value <= 3 ? ChatControl.ToastKind.Warning : ChatControl.ToastKind.Info, 10);
            }
            catch (Exception ex) { Logger.Warn("term warning not shown: " + ex.Message); }
        }

        /// <summary>The answer of a manual check, on whichever 🔒 card is live.</summary>
        private void ShowGateStatus(string msg, bool error)
        {
            if (!Activation.IsActivated) Ui.SetActivationStatus(msg, error);
            else Ui.SetLockedStatus(msg, error);
        }
    }
}
