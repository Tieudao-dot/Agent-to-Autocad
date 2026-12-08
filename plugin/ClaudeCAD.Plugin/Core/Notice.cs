using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>A verified CCN1 line: what the owner set for this machine in the Google Sheet.</summary>
    public sealed class NoticeCheck
    {
        public const string ModeDefault = "", ModeNone = "none", ModeNotify = "notify", ModeDownload = "download";
        public bool Ok;
        public string Reason = "";
        public string Machine = "";
        public string Issued = "";  // yyyyMMddHHmmss UTC, set by the service
        public string Mode = "";    // "" (as before) | none | notify | download — column "Kiểu thông báo"
        public string Pin;          // version chosen for this machine (column "Cập nhật lên bản"), or null
        public string Update;       // version to offer, or null
        public string Min;          // minimum version of "Tổng quan" when this machine is below it, or null
        public string MessageId;    // owner's message (column "Thông báo"), or null
        public string MessageText;
    }

    public enum UpdatePromptKind
    {
        None,
        /// <summary>As before v0.9.9: a note + toast "Gõ CLAUDECHATUPDATE để tải" (only right after the daily check).</summary>
        LegacyNote,
        /// <summary>A card in the chat, with or without the "Tải về" button.</summary>
        Card,
    }

    /// <summary>What the chat shows about versions, from the owner's notice and the release manifest (latest.json).</summary>
    public sealed class UpdatePrompt
    {
        public UpdatePromptKind Kind;
        public string Version = "";
        public bool Download;   // show "Tải về" (opens NoticeLogic.DownloadUrl(Version))
        public bool BelowMin;   // below the owner's minimum version: warning colours
        public bool Chosen;     // the owner chose this version for this machine
        public bool NoInstaller; // "Tải về" removed: no installer of Version on the release page (ApplyInstallerCheck)
        public string Title = "";
        public string Detail = "";
        /// <summary>Same key = same card: shown once per AutoCAD session ("Để sau" hides it until the next start).</summary>
        public string Key => Kind == UpdatePromptKind.None ? "" : Kind + "|" + Version + "|" + Download + "|" + BelowMin + "|" + Chosen;
    }

    /// <summary>
    /// Owner notices per machine (v0.9.9, docs/ke-hoach-quan-ly-thiet-bi-v2.md). The activation service answers
    /// ?action=status&amp;nt=1 of an Active machine with a signed line:
    ///   CCN1|machine|yyyyMMddHHmmss|base64url(JSON body)|base64url(RSA-SHA256 of the text before the last |)
    ///   body {"v":1, "mode":""|"none"|"notify"|"download", "pin":"0.9.9"|null,
    ///         "update":{"version":"0.9.9","min":"0.9.8"}|null, "message":{"id":"...","text":"..."}|null}
    /// Same key pair as CCL1 / CCS1 / CCP1; the prefix is inside the signed text, so one kind of line cannot be used
    /// as another. The service never sends a link: the plugin builds the download address itself from a version
    /// number, so a notice can only ever open this project's own installer on GitHub.
    /// </summary>
    public static class NoticeLogic
    {
        public const string Prefix = "CCN1";
        public const int MaxMessageChars = 500;
        public const int MaxBodyBytes = 8000;
        public const int MaxShownIds = 50;
        public const string DownloadBase = "https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v";
        public const string SetupFile = "ClaudeCAD-Setup.exe";
        private static readonly Regex IssuedRx = new Regex("^[0-9]{14}$");
        private static readonly Regex VersionRx = new Regex(@"^\d{1,4}\.\d{1,4}\.\d{1,4}$");
        private static readonly Regex IdRx = new Regex("^[A-Za-z0-9_-]{16,64}$");

        public static NoticeCheck Verify(string line, string machine, string lastIssued) =>
            Verify(line, machine, lastIssued, LicenseLogic.PublicModulus, LicenseLogic.PublicExponent);

        /// <summary>
        /// lastIssued: Issued of the notice this machine keeps ("" = none). An older line is a replay and refused;
        /// the caller compares an equal one with the kept line (the same answer twice in one second is fine).
        /// </summary>
        public static NoticeCheck Verify(string line, string machine, string lastIssued, string modulusB64, string exponentB64)
        {
            var r = new NoticeCheck();
            line = (line ?? "").Trim();
            if (line.Length == 0) { r.Reason = "không có thông báo"; return r; }
            var parts = line.Split('|');
            if (parts.Length != 5 || parts[0] != Prefix) { r.Reason = "thông báo không đúng định dạng"; return r; }
            r.Machine = parts[1];
            r.Issued = parts[2];
            if (!string.Equals(parts[1], machine, StringComparison.OrdinalIgnoreCase))
            { r.Reason = $"thông báo của máy khác ({parts[1]})"; return r; }
            if (!IssuedRx.IsMatch(parts[2])) { r.Reason = "thời điểm trong thông báo hỏng"; return r; }
            byte[] sig, body;
            try { sig = LicenseLogic.FromBase64Url(parts[4]); body = LicenseLogic.FromBase64Url(parts[3]); }
            catch { r.Reason = "thông báo hỏng (base64)"; return r; }
            if (body.Length > MaxBodyBytes) { r.Reason = "thông báo quá lớn"; return r; }
            var signed = Encoding.UTF8.GetBytes(line.Substring(0, line.LastIndexOf('|')));
            if (!LicenseLogic.VerifyRsa(signed, sig, modulusB64, exponentB64)) { r.Reason = "chữ ký thông báo không hợp lệ"; return r; }
            if (!string.IsNullOrEmpty(lastIssued) && string.CompareOrdinal(parts[2], lastIssued) < 0)
            { r.Reason = "thông báo cũ hơn thông báo đã nhận (bị gửi lại?)"; return r; }

            Dictionary<string, object> d;
            try { d = JsonCodec.ParseObject(Encoding.UTF8.GetString(body)); }
            catch { r.Reason = "nội dung thông báo không phải JSON"; return r; }
            if (!(d.TryGetValue("v", out var v) && v is double dv && dv == 1)) { r.Reason = "phiên bản thông báo không hỗ trợ"; return r; }
            var mode = Str(d, "mode") ?? "";
            // a mode this build does not know (a later plugin's) behaves like an empty cell
            r.Mode = mode == NoticeCheck.ModeNone || mode == NoticeCheck.ModeNotify || mode == NoticeCheck.ModeDownload ? mode : NoticeCheck.ModeDefault;
            r.Pin = VersionOrNull(Str(d, "pin"));
            if (d.TryGetValue("update", out var uv) && uv is Dictionary<string, object> u)
            {
                r.Update = VersionOrNull(Str(u, "version"));
                if (r.Update == null) { r.Reason = "số phiên bản trong thông báo hỏng"; return r; }
                r.Min = VersionOrNull(Str(u, "min"));
            }
            if (d.TryGetValue("message", out var mv) && mv is Dictionary<string, object> m)
            {
                var id = Str(m, "id") ?? "";
                var text = CleanText(Str(m, "text"));
                if (!IdRx.IsMatch(id)) { r.Reason = "mã tin nhắn trong thông báo hỏng"; return r; }
                if (text.Length > 0) { r.MessageId = id; r.MessageText = text; }
            }
            r.Ok = true;
            return r;
        }

        /// <summary>"0.9.9" (also "v0.9.9") → "0.9.9"; anything else → null.</summary>
        public static string VersionOrNull(string s)
        {
            s = (s ?? "").Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
            return VersionRx.IsMatch(s) ? s : null;
        }

        /// <summary>The installer of this version on the project's GitHub releases, or null for a bad version.</summary>
        public static string DownloadUrl(string version)
        {
            var v = VersionOrNull(version);
            return v == null ? null : DownloadBase + v + "/" + SetupFile;
        }

        /// <summary>Plain text for the chat: no control characters but line breaks, at most MaxMessageChars.</summary>
        public static string CleanText(string s)
        {
            var sb = new StringBuilder();
            foreach (var ch in (s ?? "").Replace("\r\n", "\n").Replace('\r', '\n'))
            {
                if (ch == '\n' || ch == '\t') sb.Append(ch == '\t' ? ' ' : ch);
                else if (!char.IsControl(ch) && !(ch >= '‪' && ch <= '‮') && !(ch >= '⁦' && ch <= '⁩'))
                    sb.Append(ch); // no bidi overrides / isolates: the text reads as it is
            }
            var t = sb.ToString().Trim();
            return t.Length > MaxMessageChars ? t.Substring(0, MaxMessageChars) : t;
        }

        private static int Cmp(string a, string b)
        {
            var x = a.Split('.').Select(int.Parse).ToArray();
            var y = b.Split('.').Select(int.Parse).ToArray();
            for (int i = 0; i < 3; i++) if (x[i] != y[i]) return x[i].CompareTo(y[i]);
            return 0;
        }

        private static string V3(Version v) => v == null ? null : $"{v.Major}.{Math.Max(0, v.Minor)}.{Math.Max(0, v.Build)}";

        /// <summary>
        /// The one thing about versions the chat shows (docs/ke-hoach-quan-ly-thiet-bi-v2.md §3.1):
        /// 1. the version the owner offers this machine (chosen in "Cập nhật lên bản", or the minimum version);
        /// 2. else the newest release from latest.json — not when the owner chose a version for this machine.
        /// "Kiểu thông báo": "" = card with "Tải về" for the owner's version, the old note for latest.json;
        /// none = nothing (except below the minimum: a card without the button, Q8); notify = card without the
        /// button or the CLAUDECHATUPDATE hint; download = card with "Tải về".
        /// </summary>
        public static UpdatePrompt Decide(Version current, NoticeCheck notice, Version latest)
        {
            var cur = V3(current);
            var mode = notice != null && notice.Ok ? notice.Mode : NoticeCheck.ModeDefault;
            var p = new UpdatePrompt();
            if (cur == null) return p;

            if (notice != null && notice.Ok && notice.Update != null && notice.Update != cur)
            {
                bool below = notice.Min != null && Cmp(cur, notice.Min) < 0;
                if (below || mode != NoticeCheck.ModeNone)
                {
                    p.Kind = UpdatePromptKind.Card;
                    p.Version = notice.Update;
                    p.BelowMin = below;
                    p.Chosen = notice.Pin == notice.Update;
                    p.Download = mode == NoticeCheck.ModeDefault || mode == NoticeCheck.ModeDownload;
                    p.Title = below ? $"Máy này cần cập nhật lên bản {p.Version}"
                        : p.Chosen ? $"Có phiên bản {p.Version} cho máy này"
                        : $"Có phiên bản {p.Version}";
                    p.Detail = below
                        ? $"Chủ plugin yêu cầu bản {notice.Min} trở lên; máy đang chạy bản {cur}."
                        : $"Đang dùng bản {cur}.";
                    p.Detail += p.Download ? " Bấm \"Tải về\" để tải bộ cài; bộ cài sẽ hỏi đóng AutoCAD." : "";
                    return p;
                }
                return p;
            }
            if (notice != null && notice.Ok && notice.Pin != null) return p; // the owner chose this machine's version

            var newest = V3(latest);
            if (newest == null || Cmp(newest, cur) <= 0) return p;
            p.Version = newest;
            switch (mode)
            {
                case NoticeCheck.ModeNone: return p;
                case NoticeCheck.ModeNotify:
                case NoticeCheck.ModeDownload:
                    p.Kind = UpdatePromptKind.Card;
                    p.Download = mode == NoticeCheck.ModeDownload;
                    p.Title = $"Có phiên bản {newest}";
                    p.Detail = $"Đang dùng bản {cur}." + (p.Download ? " Bấm \"Tải về\" để tải bộ cài; bộ cài sẽ hỏi đóng AutoCAD." : "");
                    return p;
                default:
                    p.Kind = UpdatePromptKind.LegacyNote;
                    p.Title = $"Có bản cập nhật ClaudeCAD {newest} (đang dùng {cur}). Gõ CLAUDECHATUPDATE để tải; bản mới được cài khi đóng AutoCAD.";
                    return p;
            }
        }

        /// <summary>
        /// The card after asking GitHub whether the installer of p.Version exists: false (404, e.g. a version typed in
        /// the sheet that was never released) → no "Tải về" button and a plain reason; true / null (could not tell,
        /// e.g. offline) → unchanged, the button stays.
        /// </summary>
        public static UpdatePrompt ApplyInstallerCheck(UpdatePrompt p, bool? exists)
        {
            if (p == null || !p.Download || exists != false) return p;
            return new UpdatePrompt
            {
                Kind = p.Kind,
                Version = p.Version,
                Download = false,
                BelowMin = p.BelowMin,
                Chosen = p.Chosen,
                NoInstaller = true,
                Title = p.Title,
                Detail = $"Bộ cài bản {p.Version} chưa có trên trang phát hành ClaudeCAD, nên chưa tải được. Liên hệ chủ plugin.",
            };
        }

        // ============================================================= v0.9.14: check_updates / ⟳ Kiểm tra cập nhật

        /// <summary>At most one check now per minute and machine (tool and ⚙ button together): the owner's Google server.</summary>
        public static readonly TimeSpan CheckNowGap = TimeSpan.FromMinutes(1);

        /// <summary>null = a check now may start; else how long to wait (the last one started at lastUtc).</summary>
        public static TimeSpan? CheckNowWait(DateTime? lastUtc, DateTime nowUtc)
        {
            if (lastUtc == null) return null;
            var left = lastUtc.Value + CheckNowGap - nowUtc;
            return left > TimeSpan.Zero && left <= CheckNowGap ? left : (TimeSpan?)null; // clock set back: not stuck
        }

        /// <summary>
        /// What Claude (tool check_updates) and the ⚙ button say about updates: exactly the card of Decide (after the
        /// installer check), never more. "Không báo" → no version number; never a link (the card's button is the only
        /// way to download). current: this plugin's version; latestRead: latest.json was read just now; pinned: the
        /// owner chose this machine's version; error: why the check now failed (null = it worked).
        /// </summary>
        public static Dictionary<string, object> Describe(UpdatePrompt p, Version current, bool latestRead, bool pinned, string checkedAt, string error)
        {
            p = p ?? new UpdatePrompt();
            var cur = V3(current) ?? "?";
            string say;
            bool card = p.Kind == UpdatePromptKind.Card;
            if (card)
            {
                say = p.BelowMin
                    ? $"Máy này cần cập nhật lên bản {p.Version} theo yêu cầu của chủ plugin (đang dùng bản {cur})."
                    : $"Có phiên bản {p.Version}{(p.Chosen ? " cho máy này" : "")} (đang dùng bản {cur}).";
                say += p.Download ? " Bấm \"Tải về\" ở thẻ cập nhật trong khung chat; bộ cài sẽ hỏi đóng AutoCAD."
                    : p.NoInstaller ? " Bộ cài bản này chưa có trên trang phát hành, liên hệ chủ plugin."
                    : " Liên hệ chủ plugin để được cập nhật.";
            }
            else if (p.Kind == UpdatePromptKind.LegacyNote)
                say = $"Có bản cập nhật ClaudeCAD {p.Version} (đang dùng bản {cur}). Gõ lệnh CLAUDECHATUPDATE trong AutoCAD để tải; bản mới được cài khi đóng AutoCAD.";
            else if (p.Version.Length == 0 && !pinned && latestRead)
                say = $"Máy đang dùng bản mới nhất ({cur}).";
            else
                say = $"Máy này chưa có thông báo cập nhật (đang dùng bản {cur}).";
            if (!string.IsNullOrEmpty(error))
                say = $"Chưa kiểm tra được ngay ({error}). Theo lần kiểm tra trước: " + say;
            bool shown = card || p.Kind == UpdatePromptKind.LegacyNote;
            return new Dictionary<string, object>
            {
                ["current"] = cur,
                ["update"] = shown ? p.Version : null,
                ["download_button"] = card && p.Download,
                ["checked_at"] = checkedAt ?? "",
                ["say"] = say,
            };
        }

        /// <summary>The "notice" field (a CCN1 line) of an ?action=status answer, or null.</summary>
        public static string FromResponse(string json)
        {
            try { return JsonCodec.ParseObject(json ?? "").TryGetValue("notice", out var v) ? v as string : null; }
            catch { return null; }
        }

        /// <summary>notice.txt: the kept CCN1 line, then the ids of messages already shown (newest last).</summary>
        public static (string line, List<string> shown) ParseState(string text)
        {
            var lines = (text ?? "").Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
            var line = lines.FirstOrDefault(l => l.StartsWith(Prefix + "|", StringComparison.Ordinal)) ?? "";
            var shown = lines.Where(l => IdRx.IsMatch(l)).Distinct().ToList();
            return (line, shown);
        }

        public static string FormatState(string line, IEnumerable<string> shown)
        {
            var ids = (shown ?? Enumerable.Empty<string>()).Where(i => IdRx.IsMatch(i ?? "")).Distinct().ToList();
            if (ids.Count > MaxShownIds) ids = ids.Skip(ids.Count - MaxShownIds).ToList();
            var sb = new StringBuilder((line ?? "").Trim()).Append('\n');
            foreach (var i in ids) sb.Append(i).Append('\n');
            return sb.ToString();
        }

        private static string Str(Dictionary<string, object> m, string k) => m.TryGetValue(k, out var v) ? v as string : null;
    }
}
