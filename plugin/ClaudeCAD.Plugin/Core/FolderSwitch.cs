using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>A verified CCF1 line: the owner's Bật / Tắt of "Thư mục làm việc" for this machine.</summary>
    public sealed class FolderSwitchCheck
    {
        public bool Ok;
        public string Reason = "";
        public string Machine = "";
        public string Issued = ""; // yyyyMMddHHmmss UTC, set by the service
        public bool On;
    }

    /// <summary>
    /// Switch of the "Thư mục làm việc" feature per machine (v0.9.16). The activation service answers
    /// ?action=status&amp;fd=1 with a signed line
    ///   CCF1|machine|yyyyMMddHHmmss|1 (on) or 0 (off)|base64url(RSA-SHA256 of the text before the last |)
    /// Same key pair as CCL1 / CCS1 / CCP1 / CCN1 / CCT1; the prefix is inside the signed text. The default is OFF: a
    /// missing, unsigned, foreign, replayed, unreadable or too old line all mean off. Kept in folder.txt so the owner's
    /// "Bật" also holds without network, for at most MaxAgeDays days after the service issued it.
    /// </summary>
    public static class FolderSwitchLogic
    {
        public const string Prefix = "CCF1";
        /// <summary>A kept "on" line stops counting this many days after it was issued (like the CCS1 status).</summary>
        public const int MaxAgeDays = 7;
        private static readonly Regex IssuedRx = new Regex("^[0-9]{14}$");

        public static FolderSwitchCheck Verify(string line, string machine, string lastIssued) =>
            Verify(line, machine, lastIssued, LicenseLogic.PublicModulus, LicenseLogic.PublicExponent);

        /// <summary>lastIssued: Issued of the line this machine keeps ("" = none); an older line is a replay.</summary>
        public static FolderSwitchCheck Verify(string line, string machine, string lastIssued, string modulusB64, string exponentB64)
        {
            var r = new FolderSwitchCheck();
            line = (line ?? "").Trim();
            if (line.Length == 0) { r.Reason = "không có dòng Thư mục làm việc"; return r; }
            var parts = line.Split('|');
            if (parts.Length != 5 || parts[0] != Prefix) { r.Reason = "dòng Thư mục làm việc không đúng định dạng"; return r; }
            r.Machine = parts[1];
            r.Issued = parts[2];
            if (!string.Equals(parts[1], machine, StringComparison.OrdinalIgnoreCase)) { r.Reason = $"dòng Thư mục làm việc của máy khác ({parts[1]})"; return r; }
            if (!IssuedRx.IsMatch(parts[2])) { r.Reason = "thời điểm trong dòng Thư mục làm việc hỏng"; return r; }
            if (parts[3] != "0" && parts[3] != "1") { r.Reason = "giá trị Bật / Tắt hỏng"; return r; }
            byte[] sig;
            try { sig = LicenseLogic.FromBase64Url(parts[4]); }
            catch { r.Reason = "chữ ký Thư mục làm việc hỏng"; return r; }
            var signed = Encoding.UTF8.GetBytes(line.Substring(0, line.LastIndexOf('|')));
            if (!LicenseLogic.VerifyRsa(signed, sig, modulusB64, exponentB64)) { r.Reason = "chữ ký Thư mục làm việc không hợp lệ"; return r; }
            if (!string.IsNullOrEmpty(lastIssued) && string.CompareOrdinal(parts[2], lastIssued) < 0)
            { r.Reason = "dòng Thư mục làm việc cũ hơn dòng đã nhận (bị gửi lại?)"; return r; }
            r.On = parts[3] == "1";
            r.Ok = true;
            return r;
        }

        /// <summary>
        /// Whether the feature is on: a verified "on" line that is not older than MaxAgeDays and not dated in the future
        /// (a machine clock moved back cannot stretch it; the line is dated by the service).
        /// </summary>
        public static bool IsOn(FolderSwitchCheck c, DateTime utcNow)
        {
            if (c == null || !c.Ok || !c.On) return false;
            if (!DateTime.TryParseExact(c.Issued, "yyyyMMddHHmmss", CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var issued)) return false;
            var age = utcNow - issued;
            return age >= TimeSpan.FromDays(-1) && age <= TimeSpan.FromDays(MaxAgeDays);
        }

        /// <summary>The "folder" field (a CCF1 line) of an ?action=status answer, or null.</summary>
        public static string FromResponse(string json)
        {
            try { return JsonCodec.ParseObject(json ?? "").TryGetValue("folder", out var v) ? v as string : null; }
            catch { return null; }
        }
    }
}
