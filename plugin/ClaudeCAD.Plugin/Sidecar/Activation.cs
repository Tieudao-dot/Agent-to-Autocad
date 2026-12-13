using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using ClaudeCAD.Plugin.Core;
using Microsoft.Win32;

namespace ClaudeCAD.Plugin.Sidecar
{
    /// <summary>
    /// v0.9.4 per-machine activation on Windows: machine code, the saved licence, and the owner's activation
    /// service (Google Apps Script web app + Google Sheet "Thiết bị") that emails the owner a key ("request"),
    /// turns a right key into a signed licence ("activate") and answers which machines the owner allows
    /// ("status": signed CCS1 line, saved in status.txt). The installer does the same; the plugin checks again at
    /// every AutoCAD start so copying the bundle folder or installing from the .zip does not skip the key, and it
    /// re-checks the owner's Active/Disabled decision at start and every hour (v0.9.9; ~6 hours before) — a machine
    /// that cannot reach the service keeps running on its last signed status for at most
    /// LicenseLogic.StatusMaxAgeDays days. v0.9.9: an Active machine also gets the owner's signed notice (CCN1:
    /// version to offer, "Kiểu thông báo", message), kept in notice.txt.
    /// </summary>
    public static class Activation
    {
        private static string _machine;
        private static LicenseCheck _check;
        private static StatusCheck _status;
        private static DateTime _statusDay; // AgeDays/Fresh were computed for this UTC day
        private static (string url, string contact)? _config;

        public static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudeCAD");
        public static string LicenseFile => Path.Combine(Root, "license.txt");
        public static string StatusFile => Path.Combine(Root, "status.txt");
        private static string RequestStamp => Path.Combine(Root, "activation-request.txt");

        public static string MachineCode
        {
            get
            {
                if (_machine != null) return _machine;
                string guid = null;
                try
                {
                    using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                    using (var k = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography"))
                        guid = k?.GetValue("MachineGuid") as string;
                }
                catch (Exception ex) { Logger.Warn("MachineGuid unreadable: " + ex.Message); }
                return _machine = LicenseLogic.MachineCode(guid, Environment.MachineName);
            }
        }

        public static LicenseCheck Check
        {
            get
            {
                if (_check != null) return _check;
                string text = null;
                try { if (File.Exists(LicenseFile)) text = File.ReadAllText(LicenseFile, Encoding.UTF8); }
                catch (Exception ex) { Logger.Warn("license unreadable: " + ex.Message); }
                _check = LicenseLogic.Verify(text, MachineCode);
                if (!_check.Ok) Logger.Info("not activated: " + _check.Reason);
                return _check;
            }
        }

        public static bool IsActivated => Check.Ok;

        /// <summary>The last signed status from the owner's device list (status.txt), checked against today.</summary>
        public static StatusCheck DeviceStatus
        {
            get
            {
                if (_status != null && _statusDay == DateTime.UtcNow.Date) return _status; // Fresh depends on the day
                string text = null;
                try { if (File.Exists(StatusFile)) text = File.ReadAllText(StatusFile, Encoding.UTF8); }
                catch (Exception ex) { Logger.Warn("status unreadable: " + ex.Message); }
                var now = DateTime.UtcNow;
                var seen = LatestSeenUtc();
                _statusDay = now.Date;
                _status = LicenseLogic.VerifyStatus(text, MachineCode, now, seen);
                if (LicenseLogic.IsStaleOffline(_status, NewestServerStatusDate()))
                {
                    // an old no-network pass put back into status.txt after the service sent a newer status
                    _status.Fresh = false;
                    _status.Reason = "mã miễn kiểm tra cũ hơn trạng thái chủ plugin đã gửi";
                    Logger.Warn($"stale offline pass ({_status.Date}) refused");
                }
                if (_status.ClockBack) Logger.Warn($"clock set back: now {now:o}, already seen {seen:o}");
                else RememberSeen(now, reset: false);
                return _status;
            }
        }

        // ---- clock set back (stretching the 7-day offline window): the latest time seen, kept in two places

        private const string SeenRegKey = @"Software\ClaudeCAD\Activation";
        private static string SeenFile => Path.Combine(Root, "clock.txt");

        /// <summary>The latest time this machine's clock showed the plugin (file and registry, whichever is later).</summary>
        private static DateTime? LatestSeenUtc()
        {
            DateTime? best = null;
            void Take(string s)
            {
                if (DateTime.TryParse((s ?? "").Trim(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t))
                {
                    t = t.ToUniversalTime();
                    if (!best.HasValue || t > best.Value) best = t;
                }
            }
            try { if (File.Exists(SeenFile)) Take(File.ReadAllText(SeenFile)); } catch { }
            try { using (var k = Registry.CurrentUser.OpenSubKey(SeenRegKey)) Take(k?.GetValue("LastSeenUtc") as string); } catch { }
            return best;
        }

        /// <summary>Moves the mark forward (reset = a fresh answer from the service: trust this clock again).</summary>
        private static void RememberSeen(DateTime utcNow, bool reset)
        {
            var prior = reset ? null : LatestSeenUtc();
            if (prior.HasValue && prior.Value >= utcNow) return;
            var text = utcNow.ToString("o", CultureInfo.InvariantCulture);
            try { Directory.CreateDirectory(Root); File.WriteAllText(SeenFile, text); } catch (Exception ex) { Logger.Warn("clock mark unsaved: " + ex.Message); }
            try { using (var k = Registry.CurrentUser.CreateSubKey(SeenRegKey)) k?.SetValue("LastSeenUtc", text); } catch (Exception ex) { Logger.Warn("clock mark unsaved: " + ex.Message); }
        }

        // ---- v0.9.13: the newest status the service itself sent (an old offline pass cannot come back after Disabled)

        private static string StatusHighFile => Path.Combine(Root, "status-high.txt");

        /// <summary>yyyy-MM-dd of the newest status signed by the service for this machine (file and registry), or "".</summary>
        private static string NewestServerStatusDate()
        {
            string best = "";
            void Take(string s)
            {
                s = (s ?? "").Trim();
                if (System.Text.RegularExpressions.Regex.IsMatch(s, "^[0-9]{4}-[0-9]{2}-[0-9]{2}$") && string.CompareOrdinal(s, best) > 0) best = s;
            }
            try { if (File.Exists(StatusHighFile)) Take(File.ReadAllText(StatusHighFile)); } catch { }
            try { using (var k = Registry.CurrentUser.OpenSubKey(SeenRegKey)) Take(k?.GetValue("StatusHigh") as string); } catch { }
            return best;
        }

        private static void RememberServerStatus(string date)
        {
            if (string.CompareOrdinal(date ?? "", NewestServerStatusDate()) <= 0) return;
            try { Directory.CreateDirectory(Root); File.WriteAllText(StatusHighFile, date); } catch (Exception ex) { Logger.Warn("status mark unsaved: " + ex.Message); }
            try { using (var k = Registry.CurrentUser.CreateSubKey(SeenRegKey)) k?.SetValue("StatusHigh", date); } catch (Exception ex) { Logger.Warn("status mark unsaved: " + ex.Message); }
        }

        // ---- v0.9.13: what the last status checks gave (shown in ⚙, kept in status-check.txt; never a key)

        private static string CheckFile => Path.Combine(Root, "status-check.txt");

        private static (string last, string lastOk) CheckRecords()
        {
            try
            {
                var lines = File.Exists(CheckFile) ? File.ReadAllLines(CheckFile, Encoding.UTF8) : new string[0];
                return (lines.Length > 0 ? lines[0] : "", lines.Length > 1 ? lines[1] : "");
            }
            catch { return ("", ""); }
        }

        private static void RecordCheck(bool ok, string text)
        {
            try
            {
                var line = LicenseLogic.FormatCheckRecord(DateTime.UtcNow, ok, text);
                var lastOk = ok ? line : CheckRecords().lastOk;
                Directory.CreateDirectory(Root);
                File.WriteAllText(CheckFile, line + "\n" + lastOk + "\n", new UTF8Encoding(false));
            }
            catch (Exception ex) { Logger.Warn("status-check.txt unsaved: " + ex.Message); }
            if (ok) Logger.Info("status check ok: " + text); else Logger.Warn("status check failed: " + text);
        }

        /// <summary>" · kiểm tra gần nhất …: thành công / thất bại (lý do)" for ⚙ and the error report.</summary>
        public static string LastCheckText
        {
            get { var (last, ok) = CheckRecords(); return ServiceUrl == null ? "" : LicenseLogic.DescribeChecks(last, ok); }
        }

        /// <summary>
        /// The owner's Active/Disabled decision, as far as this machine can know it. A build without an
        /// activation service has no device list: the licence alone decides, like before.
        /// </summary>
        public static bool DeviceAllowed
        {
            get
            {
                if (ServiceUrl == null) return true;
                var st = DeviceStatus;
                // v0.9.12: past the owner's "Thời hạn" the machine locks on time, also without network (term.txt)
                return st.Ok && st.Fresh && (st.Status == "active" || st.Status == "offline") && !TermExpired;
            }
        }

        /// <summary>The one gate the palette uses: a valid licence AND the owner still allows this machine.</summary>
        public static bool IsAllowed => IsActivated && DeviceAllowed;

        /// <summary>Why the palette is locked although the licence is valid (only meaningful when !DeviceAllowed).</summary>
        public static string BlockedMessage
        {
            get
            {
                var st = DeviceStatus;
                if (st.Ok && st.Status == "disabled") return "Máy này đã bị chủ plugin tạm khóa. " + Contact + ".";
                if ((st.Ok && st.Status == "expired") || TermExpired) return TermLogic.ExpiredText(Contact);
                if (st.Ok && st.Status == "pending") return "Máy này đang chờ chủ plugin duyệt lại. " + Contact + " nếu chờ lâu.";
                if (st.Ok && st.Status == "offline" && !st.Fresh) return "Mã miễn kiểm tra trên máy này cũ hơn trạng thái chủ plugin đã gửi. Kết nối mạng rồi bấm \"Kiểm tra lại\", hoặc xin chủ plugin mã mới.";
                if (st.Ok && st.ClockBack) return "Đồng hồ máy đang chậm hơn lần dùng trước. Chỉnh lại ngày giờ Windows cho đúng, kết nối mạng rồi bấm \"Kiểm tra lại\".";
                if (st.Ok && !st.Fresh) return $"Plugin đã quá {LicenseLogic.StatusMaxAgeDays} ngày không kiểm tra được với chủ plugin ({st.Reason}). Kết nối mạng rồi bấm \"Kiểm tra lại\".";
                return $"Chưa xác nhận được máy này với chủ plugin ({st.Reason}). Kết nối mạng rồi bấm \"Kiểm tra lại\".";
            }
        }

        public static string StatusText
        {
            get
            {
                if (!IsActivated) return $"chưa kích hoạt — {Check.Reason} (mã máy {MachineCode}){LastCheckText}";
                if (!DeviceAllowed) return $"bị tạm khóa (mã máy {MachineCode}) — {BlockedMessage}{LastCheckText}";
                var st = DeviceStatus;
                var device = ServiceUrl == null ? "" : st.Status == "offline" ? " · miễn kiểm tra từ xa" : $" · được phép dùng (kiểm tra {st.Date})";
                var term = Term;
                var limit = term != null && term.Limited
                    ? $" · thời hạn {term.Days} ngày, còn {TermLogic.DaysLeft(term, DateTime.UtcNow)} ngày (hết hạn {TermLogic.LocalText(term.ExpiresUtc.Value)})"
                    : "";
                return $"đã kích hoạt (mã máy {MachineCode}, từ {Check.Issued}){device}{limit}{LastCheckText}";
            }
        }

        /// <summary>
        /// The activation service {"url", "contact"}: built into the dll from activation/activation.json (a release
        /// always has the url there, so editing or deleting Contents\activation.json on a user's machine cannot
        /// switch the owner's device check off). The Contents file is only read by a build without a built-in url;
        /// CLAUDECAD_ACTIVATION_URL replaces the url (tests) but can never remove it.
        /// </summary>
        private static (string url, string contact) Config
        {
            get
            {
                if (_config.HasValue) return _config.Value;
                string url = null, contact = null;
                void Read(string json)
                {
                    var d = JsonCodec.ParseObject(json);
                    var u = d.TryGetValue("url", out var uv) ? uv as string : null;
                    var c = d.TryGetValue("contact", out var cv) ? cv as string : null;
                    if (string.IsNullOrWhiteSpace(url) && !string.IsNullOrWhiteSpace(u)) url = u.Trim();
                    if (string.IsNullOrWhiteSpace(contact) && !string.IsNullOrWhiteSpace(c)) contact = c.Trim();
                }
                try
                {
                    using (var s = typeof(Activation).Assembly.GetManifestResourceStream("ClaudeCAD.activation.json"))
                        if (s != null) using (var r = new StreamReader(s, Encoding.UTF8)) Read(r.ReadToEnd());
                }
                catch (Exception ex) { Logger.Warn("built-in activation config unreadable: " + ex.Message); }
                try
                {
                    var dir = PluginPaths.ContentsDirectory;
                    var file = dir == null ? null : Path.Combine(dir, "activation.json");
                    if (file != null && File.Exists(file)) Read(File.ReadAllText(file, Encoding.UTF8)); // fills only what is still missing
                }
                catch (Exception ex) { Logger.Warn("activation.json unreadable: " + ex.Message); }
                var env = Environment.GetEnvironmentVariable("CLAUDECAD_ACTIVATION_URL");
                if (!string.IsNullOrWhiteSpace(env)) url = env.Trim();
                _config = (string.IsNullOrWhiteSpace(url) ? null : url.Trim(), string.IsNullOrWhiteSpace(contact) ? LicenseLogic.DefaultContact : contact.Trim());
                return _config.Value;
            }
        }

        public static string ServiceUrl => Config.url;
        public static string Contact => Config.contact;
        public static string DeviceName => Environment.MachineName;

        private static HttpClient NewClient()
        {
#if ACAD_R24
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
#endif
            var c = new HttpClient { Timeout = TimeSpan.FromSeconds(25) }; // Apps Script redirects once (script.googleusercontent.com)
            c.DefaultRequestHeaders.UserAgent.ParseAdd("ClaudeCAD/" + UpdateService.CurrentVersion);
            return c;
        }

        /// <summary>True when no request was sent from this machine in the last day (auto-request on opening the palette).</summary>
        public static bool ShouldAutoRequest
        {
            get
            {
                try
                {
                    if (!File.Exists(RequestStamp)) return true;
                    var t = DateTime.Parse(File.ReadAllText(RequestStamp).Trim(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
                    return DateTime.UtcNow - t > TimeSpan.FromDays(1);
                }
                catch { return true; }
            }
        }

        /// <summary>Asks the service to email the owner this machine's key. Returns a sentence for the palette.</summary>
        public static async Task<(bool ok, string message)> RequestAsync()
        {
            if (ServiceUrl == null) return (false, "Bản plugin này chưa có máy chủ kích hoạt. " + Contact + " và gửi mã máy " + MachineCode + ".");
            var url = LicenseLogic.BuildUrl(ServiceUrl, new[]
            {
                new KeyValuePair<string, string>("action", "request"),
                new KeyValuePair<string, string>("machine", MachineCode),
                new KeyValuePair<string, string>("device", DeviceName),
                new KeyValuePair<string, string>("user", Environment.UserName),
                new KeyValuePair<string, string>("from", "plugin " + UpdateService.CurrentVersion),
            });
            try
            {
                using (var c = NewClient())
                {
                    var r = LicenseLogic.ParseResponse(await c.GetStringAsync(url).ConfigureAwait(false));
                    if (!r.ok) return (false, "Không gửi được yêu cầu: " + r.error);
                    try { Directory.CreateDirectory(Root); File.WriteAllText(RequestStamp, DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)); } catch { }
                    Logger.Info("activation requested for " + MachineCode);
                    return (true, "Đã gửi yêu cầu kích hoạt cho chủ plugin. " + Contact + " để nhận key.");
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("activation request failed: " + ex.Message);
                return (false, "Không gửi được yêu cầu (kiểm tra mạng). " + Contact + " và gửi mã máy " + MachineCode + ".");
            }
        }

        // ------------------------------------------------------------------ v0.9.6: skills pushed per machine

        /// <summary>The library the owner's skills go to (set by the palette); null = do not ask for skills.</summary>
        public static SkillStore Skills;

        /// <summary>Raised (on a worker thread) after a pack changed the library; the list may be empty.</summary>
        public static event Action<List<PackChange>> SkillsPushed;

        private static string PackFile => Path.Combine(Root, "skill-pack.txt");
        private static readonly object PackLock = new object();

        /// <summary>Issued + digest of the last pack accepted on this machine (Windows user).</summary>
        public static (string issued, string digest) PackState()
        {
            try { return SkillPackLogic.ParseState(File.Exists(PackFile) ? File.ReadAllText(PackFile, Encoding.UTF8) : ""); }
            catch (Exception ex) { Logger.Warn("skill-pack.txt unreadable: " + ex.Message); return ("", SkillPackLogic.NoPack); }
        }

        /// <summary>
        /// A CCP1 line from the owner: checked (signature, machine, newer than the last one, limits) before a single
        /// file is written. A bad pack is logged and ignored — it never changes whether the machine may be used.
        /// </summary>
        private static void ApplySkillPack(string line)
        {
            var store = Skills;
            if (string.IsNullOrEmpty(line) || store == null) return;
            List<PackChange> changes;
            lock (PackLock)
            {
                var check = SkillPackLogic.Verify(line, MachineCode, PackState().issued);
                if (!check.Ok) { Logger.Warn("skill pack refused: " + check.Reason); return; }
                try
                {
                    changes = store.ApplyPack(check.Skills);
                    Directory.CreateDirectory(Root);
                    File.WriteAllText(PackFile, SkillPackLogic.FormatState(check), new UTF8Encoding(false));
                }
                catch (Exception ex)
                {
                    Logger.Warn("skill pack not applied: " + ex.Message); // tried again at the next check (state not saved)
                    return;
                }
                Logger.Info($"skill pack {check.Issued}: {check.Skills.Count} skill(s), " +
                    string.Join(", ", changes.Select(ch => ch.Kind + " " + ch.Folder + (ch.Note != null ? " (" + ch.Note + ")" : ""))));
            }
            try { SkillsPushed?.Invoke(changes); }
            catch (Exception ex) { Logger.Warn("skills pushed handler: " + ex.Message); }
        }

        // ------------------------------------------------------------------ v0.9.16: "Thư mục làm việc" switch per machine

        // The owner's Bật / Tắt reaches FolderGate (Core/FolderGate.cs, listened to by the folder feature). Default OFF:
        // no kept line, a bad / foreign / replayed line, a locked machine or a kept "on" older than a week all mean off.
        // The user cannot turn it on by editing folder.txt: every start checks the signature again.

        private static string FolderFile => Path.Combine(Root, "folder.txt");
        private static readonly object FolderLock = new object();
        private static bool _folderLoaded;
        private static FolderSwitchCheck _folder;
        private static string _folderLine = "";
        private static System.Threading.Timer _folderTimer;

        static Activation()
        {
            // loads folder.txt at the first use of Activation and then re-evaluates every minute: a machine locked
            // (Disabled, term over, 7 days without answer) or a kept "on" that grew too old turns the feature off
            // also while the user keeps chatting
            _folderTimer = new System.Threading.Timer(_ => RefreshFolderGate(), null, TimeSpan.Zero, TimeSpan.FromMinutes(1));
        }

        /// <summary>The feature is on for this machine now: a verified, fresh "on" line AND the machine is allowed.</summary>
        public static bool FolderEnabled
        {
            get
            {
                if (ServiceUrl == null) return false; // no service, no switch: off
                FolderSwitchCheck f;
                lock (FolderLock) { LoadFolder(); f = _folder; }
                return FolderSwitchLogic.IsOn(f, DateTime.UtcNow) && IsAllowed;
            }
        }

        private static void RefreshFolderGate()
        {
            try { FolderGate.Set(FolderEnabled); }
            catch (Exception ex) { Logger.Warn("folder gate: " + ex.Message); FolderGate.Set(false); }
        }

        private static void LoadFolder()
        {
            if (_folderLoaded) return;
            _folderLoaded = true;
            try
            {
                if (!File.Exists(FolderFile)) return;
                var line = File.ReadAllText(FolderFile, Encoding.UTF8).Trim();
                var c = FolderSwitchLogic.Verify(line, MachineCode, "");
                if (c.Ok) { _folder = c; _folderLine = line; }
                else Logger.Warn("folder.txt refused: " + c.Reason);
            }
            catch (Exception ex) { Logger.Warn("folder.txt unreadable: " + ex.Message); }
        }

        private static void ForgetFolder()
        {
            _folder = null;
            _folderLine = "";
            try { if (File.Exists(FolderFile)) File.Delete(FolderFile); }
            catch (Exception ex) { Logger.Warn("folder.txt not removed: " + ex.Message); }
        }

        /// <summary>
        /// The CCF1 line of a status answer (null = the service sent none: an older service, or it did not ask for one).
        /// Valid and not older than the kept one → kept and applied; an older one (replay) → nothing changes; none or
        /// invalid → off, and the kept line is dropped so the next start is off too.
        /// </summary>
        private static void ApplyFolder(string line)
        {
            lock (FolderLock)
            {
                LoadFolder();
                if (string.IsNullOrWhiteSpace(line)) ForgetFolder();
                else
                {
                    var c = FolderSwitchLogic.Verify(line, MachineCode, _folder?.Issued ?? "");
                    if (c.Ok)
                    {
                        line = line.Trim();
                        if (line != _folderLine)
                        {
                            _folder = c;
                            _folderLine = line;
                            try { Directory.CreateDirectory(Root); File.WriteAllText(FolderFile, line, new UTF8Encoding(false)); }
                            catch (Exception ex) { Logger.Warn("folder.txt unsaved: " + ex.Message); }
                            Logger.Info("folder switch: " + (c.On ? "on" : "off"));
                        }
                    }
                    else if (c.Reason.Contains("cũ hơn")) Logger.Warn("folder switch line refused: " + c.Reason); // replay: keep what we have
                    else { Logger.Warn("folder switch line refused: " + c.Reason); ForgetFolder(); }
                }
            }
            RefreshFolderGate();
        }

        // ------------------------------------------------------------------ v0.9.12: usage term per machine

        /// <summary>Raised (on a worker thread) after a status check that brought a valid term line.</summary>
        public static event Action<TermCheck> TermReceived;

        private static string TermFile => Path.Combine(Root, "term.txt");
        private static readonly object TermLock = new object();
        private static bool _termLoaded;
        private static TermCheck _term;
        private static string _termLine = "";
        private static List<string> _termShown = new List<string>();

        /// <summary>The owner's "Thời hạn" for this machine (term.txt, signature checked again at every start), or null.</summary>
        public static TermCheck Term
        {
            get { lock (TermLock) { LoadTerm(); return _term; } }
        }

        /// <summary>Past the end of the owner's term (by this machine's clock; a clock set back is caught by DeviceStatus).</summary>
        public static bool TermExpired => TermLogic.IsExpired(Term, DateTime.UtcNow);

        private static void LoadTerm()
        {
            if (_termLoaded) return;
            _termLoaded = true;
            try
            {
                var (line, shown) = TermLogic.ParseState(File.Exists(TermFile) ? File.ReadAllText(TermFile, Encoding.UTF8) : "");
                _termShown = shown;
                if (line.Length == 0) return;
                var c = TermLogic.Verify(line, MachineCode, "");
                if (c.Ok) { _term = c; _termLine = line; }
                else Logger.Warn("term.txt refused: " + c.Reason);
            }
            catch (Exception ex) { Logger.Warn("term.txt unreadable: " + ex.Message); }
        }

        private static void SaveTermState()
        {
            try
            {
                Directory.CreateDirectory(Root);
                File.WriteAllText(TermFile, TermLogic.FormatState(_termLine, _termShown), new UTF8Encoding(false));
            }
            catch (Exception ex) { Logger.Warn("term.txt unsaved: " + ex.Message); }
        }

        /// <summary>A CCT1 line from the owner: kept only when signed for this machine and not older than the kept one.</summary>
        private static void ApplyTerm(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            TermCheck c;
            lock (TermLock)
            {
                LoadTerm();
                c = TermLogic.Verify(line, MachineCode, _term?.Issued ?? "");
                if (!c.Ok) { Logger.Warn("term refused: " + c.Reason); return; }
                line = line.Trim();
                if (line != _termLine)
                {
                    _term = c;
                    _termLine = line;
                    SaveTermState();
                    Logger.Info(c.Limited ? $"term: {c.Days} days, ends {c.ExpiresUtc:o}" : "term: no limit");
                }
            }
            try { TermReceived?.Invoke(c); }
            catch (Exception ex) { Logger.Warn("term handler: " + ex.Message); }
        }

        /// <summary>The term warnings already shown on this machine (Windows user), "yyyyMMddHHmm:step".</summary>
        public static List<string> TermShown
        {
            get { lock (TermLock) { LoadTerm(); return new List<string>(_termShown); } }
        }

        public static void MarkTermShown(IEnumerable<string> keys)
        {
            lock (TermLock)
            {
                LoadTerm();
                var added = false;
                foreach (var k in keys) if (!_termShown.Contains(k)) { _termShown.Add(k); added = true; }
                if (added) SaveTermState();
            }
        }

        // ------------------------------------------------------------------ v0.9.9: owner notices per machine

        /// <summary>Raised (on a worker thread) after every status check that brought a valid notice.</summary>
        public static event Action<NoticeCheck> NoticeReceived;

        private static string NoticeFile => Path.Combine(Root, "notice.txt");
        private static readonly object NoticeLock = new object();
        private static bool _noticeLoaded;
        private static NoticeCheck _notice;
        private static string _noticeLine = "";
        private static List<string> _shownMessages = new List<string>();

        /// <summary>
        /// The owner's last notice for this machine (notice.txt, signature checked again at every start, so a machine
        /// without network keeps the "Kiểu thông báo" the owner chose), or null when there is none.
        /// </summary>
        public static NoticeCheck Notice
        {
            get { lock (NoticeLock) { LoadNotice(); return _notice; } }
        }

        private static void LoadNotice()
        {
            if (_noticeLoaded) return;
            _noticeLoaded = true;
            try
            {
                var (line, shown) = NoticeLogic.ParseState(File.Exists(NoticeFile) ? File.ReadAllText(NoticeFile, Encoding.UTF8) : "");
                _shownMessages = shown;
                if (line.Length == 0) return;
                var c = NoticeLogic.Verify(line, MachineCode, "");
                if (c.Ok) { _notice = c; _noticeLine = line; }
                else Logger.Warn("notice.txt refused: " + c.Reason);
            }
            catch (Exception ex) { Logger.Warn("notice.txt unreadable: " + ex.Message); }
        }

        private static void SaveNoticeState()
        {
            try
            {
                Directory.CreateDirectory(Root);
                File.WriteAllText(NoticeFile, NoticeLogic.FormatState(_noticeLine, _shownMessages), new UTF8Encoding(false));
            }
            catch (Exception ex) { Logger.Warn("notice.txt unsaved: " + ex.Message); }
        }

        /// <summary>A CCN1 line from the owner: kept only when signed for this machine and not older than the kept one.</summary>
        private static void ApplyNotice(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            NoticeCheck c;
            lock (NoticeLock)
            {
                LoadNotice();
                c = NoticeLogic.Verify(line, MachineCode, _notice?.Issued ?? "");
                if (!c.Ok) { Logger.Warn("notice refused: " + c.Reason); return; }
                line = line.Trim();
                if (_notice != null && c.Issued == _notice.Issued && line != _noticeLine)
                { Logger.Warn("notice refused: same time as the kept one, other content"); return; }
                if (line != _noticeLine)
                {
                    _notice = c;
                    _noticeLine = line;
                    SaveNoticeState();
                }
            }
            try { NoticeReceived?.Invoke(c); }
            catch (Exception ex) { Logger.Warn("notice handler: " + ex.Message); }
        }

        /// <summary>True once the owner's message with this id was shown on this machine (Windows user).</summary>
        public static bool MessageShown(string id)
        {
            lock (NoticeLock) { LoadNotice(); return _shownMessages.Contains(id); }
        }

        public static void MarkMessageShown(string id)
        {
            lock (NoticeLock)
            {
                LoadNotice();
                if (string.IsNullOrEmpty(id) || _shownMessages.Contains(id)) return;
                _shownMessages.Add(id);
                SaveNoticeState();
            }
        }

        /// <summary>Writes a verified CCS1 line to status.txt and refreshes the cached status.</summary>
        private static void SaveStatus(string line, StatusCheck verified)
        {
            Directory.CreateDirectory(Root);
            File.WriteAllText(StatusFile, line.Trim(), new UTF8Encoding(false));
            _status = verified;
            _statusDay = DateTime.UtcNow.Date;
        }

        /// <summary>
        /// Asks the owner's device list whether this machine is still allowed (signed answer, saved for the
        /// offline window). An Active machine gets its licence with the answer, so approving in the Google Sheet
        /// activates without a key. Returns a sentence for the palette; the caller reads IsAllowed afterwards.
        /// </summary>
        public static async Task<(bool ok, string message)> CheckStatusAsync()
        {
            if (ServiceUrl == null) return (true, "Bản plugin này không dùng máy chủ kích hoạt.");
            var url = LicenseLogic.BuildUrl(ServiceUrl, new[]
            {
                new KeyValuePair<string, string>("action", "status"),
                new KeyValuePair<string, string>("machine", MachineCode),
                new KeyValuePair<string, string>("ver", UpdateService.CurrentVersion?.ToString(3) ?? ""),
                new KeyValuePair<string, string>("nt", "1"), // v0.9.9: the owner's notice (version to offer, message)
                new KeyValuePair<string, string>("tm", "1"), // v0.9.12: the usage term, signed
                new KeyValuePair<string, string>("fd", "1"), // v0.9.16: the "Thư mục làm việc" switch, signed (default off)
            }.Concat(Skills == null ? new KeyValuePair<string, string>[0]
                : new[] { new KeyValuePair<string, string>("sk", PackState().digest) })); // v0.9.6: skills per machine
            try
            {
                using (var c = NewClient())
                {
                    var body = await c.GetStringAsync(url).ConfigureAwait(false);
                    var r = LicenseLogic.ParseResponse(body);
                    if (!r.ok || string.IsNullOrEmpty(r.status))
                    {
                        RecordCheck(false, "máy chủ báo lỗi: " + (r.error ?? "không trả lời đúng"));
                        return (false, "Không kiểm tra được trạng thái máy: " + (r.error ?? "máy chủ không trả lời đúng."));
                    }
                    var st = LicenseLogic.VerifyStatus(r.status, MachineCode, DateTime.UtcNow);
                    if (!st.Ok)
                    {
                        // e.g. a test build made before the key change of 11/11: kept on its last status for 7 days at most
                        RecordCheck(false, "trả lời không hợp lệ: " + st.Reason);
                        return (false, "Trả lời của máy chủ không hợp lệ: " + st.Reason + ".");
                    }
                    RememberServerStatus(st.Date);
                    RecordCheck(true, st.Status);
                    // a fresh answer dated by the service: this clock is right again (a clock that was wrong-ahead recovers)
                    if (st.Fresh) RememberSeen(DateTime.UtcNow, reset: true);
                    SaveStatus(r.status, st);
                    if (!string.IsNullOrEmpty(r.license))
                    {
                        var lic = LicenseLogic.Verify(r.license, MachineCode);
                        if (lic.Ok)
                        {
                            Directory.CreateDirectory(Root);
                            File.WriteAllText(LicenseFile, r.license.Trim(), new UTF8Encoding(false));
                            _check = lic;
                        }
                    }
                    ApplyTerm(TermLogic.FromResponse(body)); // whatever the status: an expired machine needs its end date too
                    ApplyFolder(FolderSwitchLogic.FromResponse(body)); // no line / bad line = off
                    Logger.Info("device status: " + st.Status + " (" + MachineCode + ")");
                    if (st.Status == "active")
                    {
                        ApplyNotice(NoticeLogic.FromResponse(body));
                        ApplySkillPack(SkillPackLogic.FromResponse(body));
                    }
                    if (st.Status == "disabled" || st.Status == "expired") return (true, BlockedMessage);
                    if (st.Status == "active") return (true, IsActivated
                        ? "Máy này đang được chủ plugin cho phép dùng."
                        : "Máy đã được duyệt nhưng chưa lưu được giấy phép — thử lại.");
                    return (true, "Máy này đang chờ chủ plugin duyệt. " + Contact + " để được duyệt nhanh.");
                }
            }
            catch (Exception ex)
            {
                RecordCheck(false, "không kết nối được: " + ex.GetBaseException().Message);
                return (false, "Không kết nối được máy chủ kích hoạt (kiểm tra mạng rồi thử lại).");
            }
        }

        /// <summary>Key (online) or offline activation code → saved licence. Returns a sentence for the palette.</summary>
        public static async Task<(bool ok, string message)> ActivateAsync(string input)
        {
            input = (input ?? "").Trim();
            string license;
            if (LicenseLogic.IsLicenseText(input) || LicenseLogic.IsStatusText(input))
            {
                // offline activation: a CCL1| licence line, optionally with the CCS1|...|offline| no-network pass
                license = null;
                string statusLine = null;
                foreach (var tok in input.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (tok.StartsWith(LicenseLogic.Prefix + "|", StringComparison.Ordinal)) license = tok;
                    else if (tok.StartsWith(LicenseLogic.StatusPrefix + "|", StringComparison.Ordinal)) statusLine = tok;
                }
                if (statusLine != null)
                {
                    var st = LicenseLogic.VerifyStatus(statusLine, MachineCode, DateTime.UtcNow);
                    if (!st.Ok) return (false, "Dòng CCS1 (mã miễn kiểm tra) không dùng được: " + st.Reason + ".");
                    if (LicenseLogic.IsStaleOffline(st, NewestServerStatusDate()))
                        return (false, $"Mã miễn kiểm tra này ({st.Date}) cũ hơn trạng thái chủ plugin đã gửi cho máy này — xin chủ plugin mã mới.");
                    SaveStatus(statusLine, st);
                    if (license == null)
                        return IsActivated && DeviceAllowed
                            ? (true, "Đã lưu mã miễn kiểm tra cho máy này.")
                            : (false, "Đã lưu dòng CCS1, còn thiếu dòng giấy phép CCL1| — dán cả hai dòng trong email của chủ plugin.");
                }
                if (license == null) return (false, "Thiếu dòng giấy phép CCL1| trong mã dán vào.");
            }
            else if (LicenseLogic.IsShortKey(input))
            {
                if (ServiceUrl == null) return (false, "Bản plugin này chưa có máy chủ kích hoạt — xin chủ plugin mã kích hoạt offline (một dòng dài bắt đầu bằng CCL1|).");
                var url = LicenseLogic.BuildUrl(ServiceUrl, new[]
                {
                    new KeyValuePair<string, string>("action", "activate"),
                    new KeyValuePair<string, string>("machine", MachineCode),
                    new KeyValuePair<string, string>("key", LicenseLogic.NormalizeKey(input)),
                });
                try
                {
                    using (var c = NewClient())
                    {
                        var r = LicenseLogic.ParseResponse(await c.GetStringAsync(url).ConfigureAwait(false));
                        if (!r.ok || string.IsNullOrEmpty(r.license)) return (false, r.error ?? "Key không đúng.");
                        license = r.license;
                        if (!string.IsNullOrEmpty(r.status))
                        {
                            // the service marks the machine Active with the key: keep its signed answer
                            var st = LicenseLogic.VerifyStatus(r.status, MachineCode, DateTime.UtcNow);
                            if (st.Ok) { SaveStatus(r.status, st); RememberServerStatus(st.Date); }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warn("activation failed: " + ex.Message);
                    return (false, "Không kết nối được máy chủ kích hoạt (kiểm tra mạng rồi thử lại). Máy không có mạng: xin chủ plugin mã kích hoạt offline.");
                }
            }
            else return (false, "Key gồm 16 ký tự dạng XXXX-XXXX-XXXX-XXXX (hoặc mã offline bắt đầu bằng CCL1|).");

            var check = LicenseLogic.Verify(license, MachineCode);
            if (!check.Ok) return (false, "Mã kích hoạt không dùng được: " + check.Reason + ".");
            Directory.CreateDirectory(Root);
            File.WriteAllText(LicenseFile, license.Trim(), new UTF8Encoding(false));
            _check = check;
            Logger.Info("activated " + MachineCode);
            return (true, "Đã kích hoạt ClaudeCAD cho máy này (vĩnh viễn). Cập nhật bản mới không cần nhập lại key.");
        }
    }
}
