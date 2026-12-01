using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>A verified CCT1 line: the usage term the owner set for this machine ("Thời hạn" in the Google Sheet).</summary>
    public sealed class TermCheck
    {
        public bool Ok;
        public string Reason = "";
        public string Machine = "";
        public string Issued = "";   // yyyyMMddHHmmss UTC, set by the service
        public int Days;             // 3 / 7 / 15 / 30 …; 0 = no limit
        public DateTime? ExpiresUtc; // null = no limit

        public bool Limited => Days > 0 && ExpiresUtc.HasValue;
    }

    /// <summary>
    /// Usage term per machine (v0.9.11, docs/ke-hoach-thoi-han-thiet-bi.md). The activation service answers
    /// ?action=status&amp;tm=1 with a signed line
    ///   CCT1|machine|days|yyyy-MM-ddTHH:mmZ or -|yyyyMMddHHmmss|base64url(RSA-SHA256 of the text before the last |)
    /// Same key pair as CCL1 / CCS1 / CCP1 / CCN1. Kept in term.txt, so the machine locks on time even without network;
    /// online, the service also answers "expired" in the CCS1 status itself (older plugins lock too).
    /// </summary>
    public static class TermLogic
    {
        public const string Prefix = "CCT1";
        public const int MaxDays = 3650;
        /// <summary>The chat warns when this many days are left (only the ones below the term's own length).</summary>
        public static readonly int[] WarnDays = { 15, 7, 3, 1 };
        private static readonly Regex IssuedRx = new Regex("^[0-9]{14}$");

        public static TermCheck Verify(string line, string machine, string lastIssued) =>
            Verify(line, machine, lastIssued, LicenseLogic.PublicModulus, LicenseLogic.PublicExponent);

        /// <summary>lastIssued: Issued of the line this machine keeps ("" = none); an older line is a replay.</summary>
        public static TermCheck Verify(string line, string machine, string lastIssued, string modulusB64, string exponentB64)
        {
            var r = new TermCheck();
            line = (line ?? "").Trim();
            if (line.Length == 0) { r.Reason = "không có thời hạn"; return r; }
            var parts = line.Split('|');
            if (parts.Length != 6 || parts[0] != Prefix) { r.Reason = "thời hạn không đúng định dạng"; return r; }
            r.Machine = parts[1];
            r.Issued = parts[4];
            if (!string.Equals(parts[1], machine, StringComparison.OrdinalIgnoreCase)) { r.Reason = $"thời hạn của máy khác ({parts[1]})"; return r; }
            if (!IssuedRx.IsMatch(parts[4])) { r.Reason = "thời điểm trong dòng thời hạn hỏng"; return r; }
            byte[] sig;
            try { sig = LicenseLogic.FromBase64Url(parts[5]); }
            catch { r.Reason = "chữ ký thời hạn hỏng"; return r; }
            var signed = Encoding.UTF8.GetBytes(line.Substring(0, line.LastIndexOf('|')));
            if (!LicenseLogic.VerifyRsa(signed, sig, modulusB64, exponentB64)) { r.Reason = "chữ ký thời hạn không hợp lệ"; return r; }
            if (!string.IsNullOrEmpty(lastIssued) && string.CompareOrdinal(parts[4], lastIssued) < 0)
            { r.Reason = "dòng thời hạn cũ hơn dòng đã nhận (bị gửi lại?)"; return r; }
            if (!int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var days) || days < 0 || days > MaxDays)
            { r.Reason = "số ngày trong dòng thời hạn hỏng"; return r; }
            r.Days = days;
            if (parts[3] != "-")
            {
                if (!DateTime.TryParseExact(parts[3], "yyyy-MM-dd'T'HH:mm'Z'", CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var end))
                { r.Reason = "ngày hết hạn trong dòng thời hạn hỏng"; return r; }
                r.ExpiresUtc = DateTime.SpecifyKind(end, DateTimeKind.Utc);
            }
            if (r.Days == 0) r.ExpiresUtc = null; // no limit, whatever the date says
            else if (!r.ExpiresUtc.HasValue) { r.Reason = "dòng thời hạn thiếu ngày hết hạn"; return r; }
            r.Ok = true;
            return r;
        }

        public static bool IsExpired(TermCheck t, DateTime utcNow) => t != null && t.Ok && t.Limited && utcNow >= t.ExpiresUtc.Value;

        /// <summary>Whole days left, rounded up (20 hours left = 1); 0 once expired.</summary>
        public static int DaysLeft(TermCheck t, DateTime utcNow)
        {
            if (t == null || !t.Ok || !t.Limited) return int.MaxValue;
            var left = (t.ExpiresUtc.Value - utcNow).TotalDays;
            return left <= 0 ? 0 : (int)Math.Ceiling(left - 1e-9);
        }

        /// <summary>The warning steps of a term: 30 → 15, 7, 3, 1; 15 → 7, 3, 1; 7 → 3, 1; 3 → 1.</summary>
        public static int[] Steps(int days) => WarnDays.Where(d => d < days).ToArray();

        /// <summary>
        /// The step to warn about now, or null: the most urgent step already reached that was not shown for this end
        /// date. A machine switched off for days shows one warning ("còn 2 ngày"), not every step it missed.
        /// </summary>
        public static int? DueStep(TermCheck t, DateTime utcNow, ICollection<string> shown)
        {
            if (t == null || !t.Ok || !t.Limited || IsExpired(t, utcNow)) return null;
            var left = DaysLeft(t, utcNow);
            var reached = Steps(t.Days).Where(d => left <= d).ToList();
            if (reached.Count == 0) return null;
            var step = reached.Min();
            return shown != null && shown.Contains(ShownKey(t, step)) ? (int?)null : step;
        }

        /// <summary>The keys to remember once step was shown: it and every larger step (already passed).</summary>
        public static IEnumerable<string> ShownKeys(TermCheck t, int step) =>
            Steps(t.Days).Where(d => d >= step).Select(d => ShownKey(t, d));

        public static string ShownKey(TermCheck t, int step) =>
            t.ExpiresUtc.Value.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture) + ":" + step.ToString(CultureInfo.InvariantCulture);

        /// <summary>dd/MM/yyyy HH:mm in this machine's time zone.</summary>
        public static string LocalText(DateTime utc) => utc.ToLocalTime().ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        public static string WarningText(TermCheck t, DateTime utcNow, string contact)
        {
            var left = DaysLeft(t, utcNow);
            var when = left <= 1 ? "Còn chưa tới 1 ngày" : $"Còn {left} ngày";
            return $"{when} sử dụng ClaudeCAD trên máy này (hết hạn {LocalText(t.ExpiresUtc.Value)}). {contact} để gia hạn.";
        }

        public static string ExpiredText(string contact) => "Hết thời hạn sử dụng ClaudeCAD trên máy này. " + contact + " để gia hạn.";

        /// <summary>The "term" field (a CCT1 line) of an ?action=status answer, or null.</summary>
        public static string FromResponse(string json)
        {
            try { return JsonCodec.ParseObject(json ?? "").TryGetValue("term", out var v) ? v as string : null; }
            catch { return null; }
        }

        /// <summary>term.txt: the kept CCT1 line, then the warnings already shown ("yyyyMMddHHmm:step").</summary>
        public static (string line, List<string> shown) ParseState(string text)
        {
            var lines = (text ?? "").Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
            var line = lines.FirstOrDefault(l => l.StartsWith(Prefix + "|", StringComparison.Ordinal)) ?? "";
            var shown = lines.Where(l => Regex.IsMatch(l, "^[0-9]{12}:[0-9]{1,4}$")).Distinct().ToList();
            return (line, shown);
        }

        public static string FormatState(string line, IEnumerable<string> shown)
        {
            var sb = new StringBuilder((line ?? "").Trim()).Append('\n');
            foreach (var s in (shown ?? Enumerable.Empty<string>()).Distinct().Reverse().Take(40).Reverse()) sb.Append(s).Append('\n');
            return sb.ToString();
        }
    }
}
