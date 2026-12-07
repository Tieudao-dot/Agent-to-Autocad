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
    // ChatController, part: sign-in and first start, usage limit, account and bug report.
    public sealed partial class ChatController
    {
        // ================================================================= v0.9.1: sign-in and first start

        private bool _loginRunning;

        /// <summary>"Đăng nhập Claude": the bundled Claude Code opens the browser; afterwards the assistant restarts with the new credentials.</summary>
        private void Login()
        {
            if (_loginRunning) { Ui.SetToolStatus("Cửa sổ đăng nhập Claude đang mở — làm theo hướng dẫn trên trình duyệt."); return; }
            bool started;
            try
            {
                started = ClaudeAuth.StartLogin(status => Ui.Enqueue(() =>
                {
                    _loginRunning = false;
                    if (status.LoggedIn == true)
                    {
                        if (ApiKeyStore.HasKey)
                            Ui.AddNote("✓ Đã đăng nhập Claude, nhưng plugin vẫn dùng API key đã lưu (được ưu tiên hơn tài khoản). Muốn dùng tài khoản Claude: ⚙ ▸ Dùng API key ▸ Xóa key đã lưu.", true);
                        else if (ClaudeAuth.ApiKeyInUse)
                            Ui.AddNote("✓ Đã đăng nhập Claude, nhưng máy đang đặt biến môi trường ANTHROPIC_API_KEY (được ưu tiên hơn tài khoản). Muốn dùng tài khoản Claude: xóa biến đó trong Windows rồi mở lại AutoCAD.", true);
                        else
                            Ui.AddNote("✓ Đã đăng nhập Claude. Trợ lý khởi động lại với tài khoản này — cậu gõ yêu cầu được rồi.");
                        Ui.ShowToast("Đã đăng nhập Claude.", ChatControl.ToastKind.Success);
                        RestartSidecarQuietly();
                    }
                    else Ui.AddLoginCard("Chưa đăng nhập xong (" + status.Label + "). Bấm lại để thử lần nữa.");
                }));
            }
            catch (Exception ex)
            {
                Logger.Error("login failed to start", ex);
                started = false;
            }
            if (!started)
            {
                Ui.AddErrorCard("Không tìm thấy Claude Code đi kèm plugin (thư mục agent\\node_modules). Cài lại ClaudeCAD bằng Setup.exe, hoặc đặt biến môi trường ANTHROPIC_API_KEY.", false);
                return;
            }
            _loginRunning = true;
            Ui.AddNote("Đang mở cửa sổ đăng nhập Claude: trình duyệt sẽ mở trang đăng nhập — chọn tài khoản Pro/Max, đồng ý, rồi quay lại AutoCAD. Cửa sổ đen tự đóng khi xong.");
        }

        // ================================================================= v0.9.2: usage limit

        private static string LimitLabel(string kind) =>
            kind == "five_hour" ? "hạn mức 5 giờ" : kind != null && kind.StartsWith("seven_day") ? "hạn mức tuần" : "hạn mức sử dụng";

        /// <summary>Limit reached: one card per turn in the conversation, plus a toast.</summary>
        private int _limitHitTurn = -1;
        private bool _rearmAutoRetry;
        private int _rearmCount;

        private void ShowLimitCard(string code, int turn)
        {
            if (_limitCardTurn == turn) return; // one card per turn (agent_error + rate_limit event)
            _limitCardTurn = turn;
            if (code == "billing_error")
            {
                Ui.AddLimitCard("Tài khoản Claude hết hạn mức thanh toán", "Gói đã hết hạn hoặc thanh toán bị lỗi. Kiểm tra trên claude.ai (Settings ▸ Billing), hoặc dùng API key.", null, false, false);
                Ui.ShowToast("Tài khoản Claude gặp lỗi thanh toán / hết hạn gói.", ChatControl.ToastKind.Error, 8);
                return;
            }
            var label = LimitLabel(_rateKind);
            var when = _rateResetsAt.HasValue ? $" Được dùng lại lúc {_rateResetsAt.Value:HH:mm dd/MM}." : " Đợi một lúc rồi thử lại.";
            var detail = $"Gói Claude đã dùng hết {label}.{when} Yêu cầu vừa rồi chưa được thực hiện" +
                         (_lastPayload != null ? " — bấm \"Tự gửi lại\" để plugin gửi lại khi có hạn mức." : ".") +
                         " Muốn dùng ngay: dùng API key Anthropic (trả theo lượng dùng).";
            if (_rearmAutoRetry)
            {
                _rearmAutoRetry = false;
                // only for a real, future reset time (else it would resend every 5 s), at most 3 times in a row, and
                // only when the resent turn did nothing yet (no objects changed: resending would do the work twice)
                if (_rateResetsAt.HasValue && _rateResetsAt.Value > DateTime.Now.AddMinutes(1) && _lastPayload != null
                    && _turnHandles.Count == 0 && _rearmCount < 3)
                {
                    _rearmCount++;
                    SetAutoRetry(true);
                }
            }
            else _rearmCount = 0;
            Ui.AddLimitCard("Đã chạm giới hạn sử dụng Claude", detail, _rateResetsAt, _lastPayload != null && _rateResetsAt.HasValue, _autoRetryOn);
            Ui.ShowToast($"Hết {label}" + (_rateResetsAt.HasValue ? $" — dùng lại lúc {_rateResetsAt.Value:HH:mm}" : ""), ChatControl.ToastKind.Error, 8);
            _transcript?.Entries.Add(new ChatEntry { Role = "error", Text = $"Hết {label}.{when}" });
        }

        /// <summary>"Tự gửi lại lúc …": resend the last request about a minute after the limit resets.</summary>
        private void SetAutoRetry(bool on)
        {
            _autoRetryTimer?.Dispose();
            _autoRetryTimer = null;
            _autoRetryOn = on && _rateResetsAt.HasValue && _lastPayload != null;
            if (!_autoRetryOn)
            {
                Ui.ShowToast(on ? "Chưa biết giờ làm mới hạn mức (hoặc không còn yêu cầu để gửi lại) — gửi lại tay khi có hạn mức." : "Đã hủy tự gửi lại.", ChatControl.ToastKind.Info, 6);
                return;
            }
            var due = _rateResetsAt.Value.AddSeconds(60) - DateTime.Now;
            if (due < TimeSpan.FromSeconds(5)) due = TimeSpan.FromSeconds(5);
            _autoRetryTimer = new System.Threading.Timer(_ => Ui.Enqueue(() =>
            {
                if (!_autoRetryOn) return;
                _autoRetryOn = false;
                if (_busy || _lastPayload == null) { Ui.ShowToast("Hạn mức đã làm mới — gửi lại yêu cầu khi cậu sẵn sàng.", ChatControl.ToastKind.Info, 8); return; }
                Ui.ShowToast("Hạn mức đã được làm mới — đang gửi lại yêu cầu vừa rồi.", ChatControl.ToastKind.Success, 6);
                _rearmAutoRetry = true; // hits the (next) limit again → wait for that one too
                Retry();
            }), null, due, System.Threading.Timeout.InfiniteTimeSpan);
            Ui.ShowToast($"Sẽ tự gửi lại lúc {_rateResetsAt.Value.AddSeconds(60):HH:mm} (cứ để AutoCAD mở).", ChatControl.ToastKind.Success, 5);
        }

        /// <summary>Turns "Tự gửi lại" off; true when it was on.</summary>
        private bool CancelAutoRetry()
        {
            _autoRetryTimer?.Dispose();
            _autoRetryTimer = null;
            if (!_autoRetryOn) return false;
            _autoRetryOn = false;
            return true;
        }

        // ================================================================= v0.9.2: account, bug report

        // "claude auth status" starts a process (up to 20 s): opening ⚙ again within 30 s reuses the answer.
        // Sign-in, sign-out and API key changes clear it.
        private string _accountText;
        private DateTime _accountAt = DateTime.MinValue;
        private int _accountGen;
        private void ForgetAccountStatus() { _accountAt = DateTime.MinValue; _accountGen++; }

        private void RefreshAccountStatus()
        {
            if (_accountText != null && DateTime.UtcNow - _accountAt < TimeSpan.FromSeconds(30))
            {
                Ui.SetAccountStatus(_accountText);
                return;
            }
            Ui.SetAccountStatus("Đang kiểm tra...");
            int gen = _accountGen;
            ClaudeAuth.StatusAsync().ContinueWith(t =>
            {
                var a = t.IsFaulted ? new AuthStatus { Error = t.Exception?.GetBaseException().Message } : t.Result;
                var extra = a.Method == "api_key_saved" ? " (" + ApiKeyStore.Mask(ApiKeyStore.Load()) + ")" : "";
                var text = "Đang dùng: " + a.Label + extra + (string.IsNullOrEmpty(_readyInfo) ? "" : " · " + _readyInfo);
                if (gen != _accountGen) return; // signed in / out or key changed meanwhile: this answer is stale
                if (a.Error == null) { _accountText = text; _accountAt = DateTime.UtcNow; }
                Ui.SetAccountStatus(text);
            });
        }

        /// <summary>"Đổi tài khoản": sign out, then the normal sign-in (browser) for another account.</summary>
        private void SwitchAccount()
        {
            if (ApiKeyStore.HasKey)
            {
                Ui.AddNote("Đang dùng API key đã lưu — bấm ⚙ ▸ Dùng API key ▸ Xóa key đã lưu nếu cậu muốn dùng tài khoản Claude.", true);
                return;
            }
            Ui.AddNote("Đang đăng xuất tài khoản hiện tại...");
            ClaudeAuth.LogoutAsync().ContinueWith(t => Ui.Enqueue(() =>
            {
                if (!t.Result) Ui.AddNote("Không đăng xuất được bằng Claude Code đi kèm; vẫn mở đăng nhập — chọn tài khoản khác trên trình duyệt.", true);
                Login();
            }));
        }

        private void Logout()
        {
            ClaudeAuth.LogoutAsync().ContinueWith(t => Ui.Enqueue(() =>
            {
                if (t.Result)
                {
                    Ui.AddNote(ApiKeyStore.HasKey
                        ? "Đã đăng xuất tài khoản Claude trên máy này. Trợ lý vẫn chạy bằng API key đã lưu (⚙ ▸ Dùng API key ▸ Xóa key đã lưu để ngừng)."
                        : ClaudeAuth.ApiKeyInUse
                            ? "Đã đăng xuất tài khoản Claude trên máy này. Trợ lý vẫn chạy bằng biến môi trường ANTHROPIC_API_KEY (xóa biến đó trong Windows để ngừng)."
                            : "Đã đăng xuất tài khoản Claude trên máy này. Bấm ⚙ ▸ Đăng nhập Claude để đăng nhập lại.");
                    RestartSidecarQuietly();
                }
                else Ui.AddErrorCard("Không đăng xuất được (không thấy Claude Code đi kèm plugin hoặc lệnh bị lỗi). Xóa tay file %USERPROFILE%\\.claude\\.credentials.json nếu cần.", false);
            }));
        }

        private void SaveApiKey(string key)
        {
            try { ApiKeyStore.Save(key); }
            catch (Exception ex) { Ui.AddErrorCard("Không lưu được API key: " + ex.Message, false); return; }
            Ui.AddNote($"✓ Đã lưu API key {ApiKeyStore.Mask(key)} (mã hóa cho tài khoản Windows này). Trợ lý khởi động lại và dùng key này thay cho tài khoản Claude.");
            Ui.ShowToast("Đã lưu API key — trợ lý đang khởi động lại.", ChatControl.ToastKind.Success);
            RestartSidecarQuietly();
        }

        private void ClearApiKey()
        {
            if (!ApiKeyStore.HasKey) { Ui.SetToolStatus("Chưa có API key nào được lưu."); return; }
            ApiKeyStore.Clear();
            Ui.AddNote("Đã xóa API key đã lưu. Trợ lý khởi động lại và dùng tài khoản Claude đã đăng nhập" +
                       (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY")) ? "." : " — lưu ý: biến môi trường ANTHROPIC_API_KEY vẫn đang được đặt và vẫn được ưu tiên."));
            RestartSidecarQuietly();
        }

        /// <summary>"Gửi báo cáo lỗi": zip on the Desktop, then Explorer shows it.</summary>
        private void ReportBug()
        {
            Ui.SetToolStatus("Đang gom thông tin báo cáo lỗi...");
            ClaudeAuth.StatusAsync().ContinueWith(t =>
            {
                var auth = t.IsFaulted ? new AuthStatus { Error = t.Exception?.GetBaseException().Message } : t.Result;
                MainThread.Post(() =>
                {
                    string info;
                    try { info = DiagnosticsBundle.Info(this, auth); }
                    catch (Exception ex) { info = "Không lấy được thông tin: " + ex.Message; }
                    System.Threading.Tasks.Task.Run(() =>
                    {
                        try
                        {
                            var zip = DiagnosticsBundle.Create(info);
                            Ui.AddNote($"✓ Đã tạo báo cáo lỗi: {zip}\nGửi file này cho người hỗ trợ (Zalo, email...). File gồm thông tin máy, log 3 ngày gần đây, kết quả tự kiểm tra và log cài đặt — không có lịch sử chat, bản vẽ hay API key. Muốn kèm kết quả tự kiểm tra mới nhất: gõ CLAUDECHATSELFTEST trước rồi bấm lại.");
                            Ui.ShowToast("Đã tạo báo cáo lỗi trên Desktop.", ChatControl.ToastKind.Success, 6);
                            try { Process.Start("explorer.exe", "/select,\"" + zip + "\""); } catch { }
                        }
                        catch (Exception ex)
                        {
                            Logger.Error("bug report failed", ex);
                            Ui.AddErrorCard("Không tạo được báo cáo lỗi: " + ex.Message + ". Gõ CLAUDECHATLOG để mở thư mục log và gửi tay.", false);
                        }
                    });
                });
            });
        }

        /// <summary>
        /// The "Bắt đầu" card: node, assistant, Claude sign-in, skills — with Login / Self-test buttons.
        /// autoLogin (first AutoCAD start after installing): when this Windows user is not signed in yet, the
        /// browser sign-in opens by itself, so the user only confirms there.
        /// </summary>
        public void ShowWelcome() => ShowWelcome(false);

        public void ShowWelcome(bool autoLogin)
        {
            ShowPalette();
            if (!Activation.IsActivated) { ShowActivationCard(); return; } // sign-in comes after the key
            if (!Activation.DeviceAllowed) { ShowLockedCard(); return; } // the owner locked / has not approved this machine
            ClaudeAuth.StatusAsync().ContinueWith(t =>
            {
                var auth = t.IsFaulted ? new AuthStatus { Error = t.Exception?.GetBaseException().Message } : t.Result;
                var node = PluginPaths.NodeExecutable;
                var checks = new List<(string, bool?, string)>
                {
                    ("Node.js", node != null, node == null ? "không thấy — cài lại bằng Setup.exe" : (node.IndexOf("ClaudeCAD.bundle", StringComparison.OrdinalIgnoreCase) >= 0 ? "đi kèm plugin" : node)),
                    ("Trợ lý (sidecar)", PluginPaths.AgentEntry != null, PluginPaths.AgentEntry == null ? "không thấy thư mục agent" : "sẵn sàng"),
                    ("Kích hoạt", true, "mã máy " + Activation.MachineCode),
                    ("Tài khoản Claude", auth.LoggedIn, auth.Label),
                    ("Skill", _skillStore != null, _skillStore == null ? "" : $"{_skillStore.Scan().Count} skill trong plugin"),
                };
                Ui.AddWelcomeCard(checks, auth.LoggedIn != true);
                if (autoLogin && auth.LoggedIn == false) Ui.Enqueue(Login); // not when the state is unknown
            });
        }
    }
}
