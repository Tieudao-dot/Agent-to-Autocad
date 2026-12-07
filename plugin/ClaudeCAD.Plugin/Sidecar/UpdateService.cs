using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.Sidecar
{
    /// <summary>
    /// Phase 3 auto-update.
    ///
    /// 1. Once a day (when the palette opens) fetch the update manifest (latest.json)
    ///    from CLAUDECAD_UPDATE_URL or Contents\update-config.json {"manifest_url": ...}.
    /// 2. If its version is newer, tell the user in the palette.
    /// 3. CLAUDECHATUPDATE downloads the zip, verifies SHA-256, extracts it to a staging
    ///    folder and starts a small script that copies it over the installed bundle
    ///    after AutoCAD exits (the loaded dll is locked while AutoCAD runs).
    /// Private hosting: set CLAUDECAD_UPDATE_TOKEN; it is sent as a Bearer token.
    /// </summary>
    public static class UpdateService
    {
        private static UpdateManifest _available;

        public static Version CurrentVersion => typeof(UpdateService).Assembly.GetName().Version;

        private static string StateDir
        {
            get
            {
                var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudeCAD", "updates");
                Directory.CreateDirectory(d);
                return d;
            }
        }

        /// <summary>Folder that holds PackageContents.xml, or null when running from a dev build (NETLOAD).</summary>
        public static string InstalledBundle
        {
            get
            {
                var dir = new DirectoryInfo(PluginPaths.DllDirectory);
                for (int i = 0; dir != null && i < 4; i++, dir = dir.Parent)
                    if (File.Exists(Path.Combine(dir.FullName, "PackageContents.xml"))) return dir.FullName;
                return null;
            }
        }

        public static string ManifestUrl
        {
            get
            {
                var env = Environment.GetEnvironmentVariable("CLAUDECAD_UPDATE_URL");
                if (!string.IsNullOrWhiteSpace(env)) return env.Trim();
                var bundle = InstalledBundle;
                if (bundle == null) return null;
                var cfg = Path.Combine(bundle, "Contents", "update-config.json");
                if (!File.Exists(cfg)) return null;
                try
                {
                    var d = JsonCodec.ParseObject(File.ReadAllText(cfg, Encoding.UTF8));
                    return d.TryGetValue("manifest_url", out var u) ? u as string : null;
                }
                catch (Exception ex)
                {
                    Logger.Warn("update-config.json unreadable: " + ex.Message);
                    return null;
                }
            }
        }

        private static HttpClient NewClient()
        {
#if ACAD_R24
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
#endif
            var c = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            c.DefaultRequestHeaders.UserAgent.ParseAdd("ClaudeCAD-Updater/" + CurrentVersion);
            var token = Environment.GetEnvironmentVariable("CLAUDECAD_UPDATE_TOKEN");
            if (!string.IsNullOrWhiteSpace(token)) c.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token.Trim());
            return c;
        }

        private static string KnownLatestFile => Path.Combine(StateDir, "latest-version.txt");

        /// <summary>
        /// The newest release the last daily check found, when it is newer than this plugin (null otherwise). Kept in
        /// updates\latest-version.txt so the update card can come back at every AutoCAD start (v0.9.9), not only on
        /// the day of the check.
        /// </summary>
        public static Version KnownLatest
        {
            get
            {
                var v = _available?.Version;
                if (v == null)
                {
                    try
                    {
                        if (File.Exists(KnownLatestFile) && Version.TryParse(UpdateLogic.Normalize(File.ReadAllText(KnownLatestFile).Trim()), out var t)) v = t;
                    }
                    catch { }
                }
                return UpdateLogic.IsNewer(CurrentVersion, v) ? v : null;
            }
        }

        /// <summary>
        /// Background daily check; calls found(manifest) on any thread when a newer release exists. What the chat
        /// shows for it depends on the owner's "Kiểu thông báo" for this machine (NoticeLogic.Decide, v0.9.9).
        /// </summary>
        public static void CheckInBackground(Action<UpdateManifest> found)
        {
            var url = ManifestUrl;
            if (string.IsNullOrEmpty(url)) return;
            var stamp = Path.Combine(StateDir, "last-check.txt");
            DateTime? last = null;
            try
            {
                if (File.Exists(stamp) && DateTime.TryParse(File.ReadAllText(stamp), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t)) last = t;
            }
            catch { }
            if (!UpdateLogic.ShouldCheck(last, DateTime.UtcNow)) return;

            Task.Run(() => ReadManifestAsync(url, stamp, found));
        }

        /// <summary>
        /// v0.9.14 (check_updates / ⟳ Kiểm tra cập nhật): reads latest.json now, whatever the daily stamp. Returns null
        /// when it was read, else why not (for the answer: "không kết nối được…").
        /// </summary>
        public static Task<string> CheckNowAsync(Action<UpdateManifest> found)
        {
            var url = ManifestUrl;
            if (string.IsNullOrEmpty(url)) return Task.FromResult("plugin này không có địa chỉ kiểm tra bản mới");
            return ReadManifestAsync(url, Path.Combine(StateDir, "last-check.txt"), found);
        }

        private static async Task<string> ReadManifestAsync(string url, string stamp, Action<UpdateManifest> found)
        {
            try
            {
                using (var c = NewClient())
                {
                    var json = await c.GetStringAsync(url).ConfigureAwait(false);
                    var m = UpdateLogic.ParseManifest(json);
                    File.WriteAllText(stamp, DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
                    if (UpdateLogic.IsNewer(CurrentVersion, m.Version))
                    {
                        _available = m;
                        try { File.WriteAllText(KnownLatestFile, $"{m.Version.Major}.{Math.Max(0, m.Version.Minor)}.{Math.Max(0, m.Version.Build)}"); } catch { }
                        Logger.Info($"update available: {m.Version}");
                        found?.Invoke(m);
                    }
                    else
                    {
                        _available = null;
                        try { if (File.Exists(KnownLatestFile)) File.Delete(KnownLatestFile); } catch { }
                    }
                    return null;
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("update check failed: " + ex.Message);
                return "không đọc được danh sách bản mới trên GitHub";
            }
        }

        /// <summary>
        /// Does the installer at this GitHub release address exist? true = 200 / redirect to the file, false = 404 (no
        /// such release), null = could not tell (offline, proxy, GitHub down). Redirects are not followed: GitHub
        /// answers a release download with 302 to a signed storage address.
        /// </summary>
        public static async Task<bool?> InstallerExistsAsync(string url)
        {
            if (string.IsNullOrEmpty(url)) return false;
            try
            {
#if ACAD_R24
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
#endif
                using (var h = new HttpClientHandler { AllowAutoRedirect = false })
                using (var c = new HttpClient(h) { Timeout = TimeSpan.FromSeconds(15) })
                using (var req = new HttpRequestMessage(HttpMethod.Head, url))
                {
                    c.DefaultRequestHeaders.UserAgent.ParseAdd("ClaudeCAD-Updater/" + CurrentVersion);
                    using (var resp = await c.SendAsync(req).ConfigureAwait(false))
                    {
                        var code = (int)resp.StatusCode;
                        Logger.Info($"installer check {url}: HTTP {code}");
                        if (code == 200 || (code >= 301 && code <= 308)) return true;
                        if (code == 404) return false;
                        return null;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("installer check failed: " + ex.Message);
                return null;
            }
        }

        /// <summary>CLAUDECHATUPDATE: download, verify, stage and schedule the update.</summary>
        public static async Task<string> DownloadAndStageAsync()
        {
            var bundle = InstalledBundle;
            if (bundle == null) return "Plugin đang chạy từ bản build dev (NETLOAD), không có bundle để cập nhật. Dùng git pull + build lại.";
            var url = ManifestUrl;
            if (string.IsNullOrEmpty(url)) return "Chưa cấu hình nguồn cập nhật (CLAUDECAD_UPDATE_URL hoặc Contents\\update-config.json).";

            using (var c = NewClient())
            {
                // always the manifest of now: the one kept from the daily check may describe files that were since
                // replaced on the release (its checksum would no longer match the download)
                var m = UpdateLogic.ParseManifest(await c.GetStringAsync(url).ConfigureAwait(false));
                if (UpdateLogic.IsNewer(CurrentVersion, m.Version)) _available = m;
                if (!UpdateLogic.IsNewer(CurrentVersion, m.Version)) return $"ClaudeCAD {CurrentVersion} là bản mới nhất.";

                var zip = Path.Combine(StateDir, $"ClaudeCAD-{m.Version}.zip");
                using (var resp = await c.GetAsync(m.Url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                {
                    resp.EnsureSuccessStatusCode();
                    using (var fs = File.Create(zip)) await resp.Content.CopyToAsync(fs).ConfigureAwait(false);
                }
                string hash;
                using (var fs = File.OpenRead(zip)) hash = UpdateLogic.Sha256Hex(fs);
                if (!hash.Equals(m.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(zip);
                    return $"Tải bản cập nhật bị sai checksum (SHA-256 {hash} ≠ {m.Sha256}); đã hủy.";
                }

                var stageRoot = Path.Combine(StateDir, "stage");
                if (Directory.Exists(stageRoot)) Directory.Delete(stageRoot, true);
                ZipFile.ExtractToDirectory(zip, stageRoot);
                var staged = Directory.GetFiles(stageRoot, "PackageContents.xml", SearchOption.AllDirectories)
                    .Select(Path.GetDirectoryName).OrderBy(p => p.Length).FirstOrDefault();
                if (staged == null) return "Gói cập nhật không chứa PackageContents.xml; đã hủy.";

                var script = Path.Combine(StateDir, "apply-update.cmd");
                File.WriteAllText(script, UpdateLogic.ApplyScript(Process.GetCurrentProcess().Id, staged, bundle, Path.Combine(StateDir, "apply-update.log")), Encoding.ASCII);
                Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + script + "\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                });
                Logger.Info($"update {m.Version} staged at {staged}; applier waiting for AutoCAD to exit");
                return $"Đã tải ClaudeCAD {m.Version}. Đóng AutoCAD để cài; lần mở sau sẽ dùng bản mới (skill cậu đã sửa được giữ nguyên).";
            }
        }
    }
}
