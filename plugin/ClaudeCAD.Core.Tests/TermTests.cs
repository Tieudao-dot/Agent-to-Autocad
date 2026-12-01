using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>v0.9.12 usage term per machine (CCT1, docs/ke-hoach-thoi-han-thiet-bi.md).</summary>
    public class TermTests
    {
        private const string Machine = "CC-1A2B-3C4D-5E6F";
        private static readonly RSA Key = RSA.Create(2048); // throw-away, made for this test run
        private static string Mod => Convert.ToBase64String(Key.ExportParameters(false).Modulus);
        private static string Exp => Convert.ToBase64String(Key.ExportParameters(false).Exponent);
        private static readonly DateTime Now = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

        private static string B64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static string Sign(string payload) =>
            payload + "|" + B64Url(Key.SignData(Encoding.UTF8.GetBytes(payload), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));

        private static string Line(int days, string end, string issued = "20261201080000", string machine = Machine) =>
            Sign($"CCT1|{machine}|{days}|{end}|{issued}");

        private static string EndIn(double days) => Now.AddDays(days).ToString("yyyy-MM-dd'T'HH:mm'Z'");

        private static TermCheck Verify(string line, string last = "") => TermLogic.Verify(line, Machine, last, Mod, Exp);

        [Fact]
        public void AcceptsASignedTermForThisMachine()
        {
            var r = Verify(Line(7, "2026-12-08T08:00Z"));
            Assert.True(r.Ok, r.Reason);
            Assert.Equal(7, r.Days);
            Assert.True(r.Limited);
            Assert.Equal(new DateTime(2026, 12, 8, 8, 0, 0, DateTimeKind.Utc), r.ExpiresUtc);
            Assert.Equal(DateTimeKind.Utc, r.ExpiresUtc.Value.Kind);
            var forever = Verify(Line(0, "-"));
            Assert.True(forever.Ok, forever.Reason);
            Assert.False(forever.Limited);
            Assert.False(TermLogic.IsExpired(forever, Now.AddYears(5)));
            Assert.True(TermLogic.Verify(Line(3, "2026-12-04T08:00Z"), "cc-1a2b-3c4d-5e6f", "", Mod, Exp).Ok);
        }

        [Fact]
        public void RefusesForgedOtherMachineOldMalformedAndOtherKinds()
        {
            var good = Line(30, "2026-12-31T08:00Z");
            Assert.Contains("chữ ký", Verify(good.Replace("|30|", "|3000|")).Reason);   // a longer term is not signed
            Assert.Contains("chữ ký", Verify(good.Replace("2026-12-31", "2027-12-31")).Reason);
            Assert.Contains("máy khác", Verify(Line(30, "2026-12-31T08:00Z", machine: "CC-0000-0000-0001")).Reason);
            Assert.Contains("cũ hơn", Verify(good, "20261202000000").Reason);
            Assert.True(Verify(good, "20261201080000").Ok);
            Assert.Contains("định dạng", Verify(Sign($"CCS1|{Machine}|active|2026-12-01")).Reason);
            Assert.Contains("định dạng", Verify(Sign($"CCN1|{Machine}|20261201080000|e30")).Reason);
            Assert.Contains("số ngày", Verify(Line(-1, "2026-12-31T08:00Z")).Reason);
            Assert.Contains("số ngày", Verify(Sign($"CCT1|{Machine}|x|-|20261201080000")).Reason);
            Assert.Contains("hết hạn", Verify(Line(7, "08/12/2026")).Reason);
            Assert.Contains("thiếu", Verify(Line(7, "-")).Reason);
            Assert.False(Verify("").Ok);
            Assert.False(TermLogic.Verify(good, Machine, "").Ok, "test key is not the owner's key");
        }

        [Fact]
        public void ExpiresOnTimeAndCountsWholeDaysLeft()
        {
            var t = Verify(Line(7, EndIn(2.5)));
            Assert.False(TermLogic.IsExpired(t, Now));
            Assert.Equal(3, TermLogic.DaysLeft(t, Now));
            Assert.Equal(1, TermLogic.DaysLeft(t, Now.AddDays(2)));             // 12 hours left
            Assert.False(TermLogic.IsExpired(t, Now.AddDays(2.5).AddMinutes(-1)));
            Assert.True(TermLogic.IsExpired(t, Now.AddDays(2.5)));
            Assert.Equal(0, TermLogic.DaysLeft(t, Now.AddDays(3)));
            Assert.Equal(int.MaxValue, TermLogic.DaysLeft(Verify(Line(0, "-")), Now));
            Assert.False(TermLogic.IsExpired(null, Now));
        }

        [Fact]
        public void WarningStepsFollowTheTermLength()
        {
            Assert.Equal(new[] { 15, 7, 3, 1 }, TermLogic.Steps(30));
            Assert.Equal(new[] { 7, 3, 1 }, TermLogic.Steps(15));
            Assert.Equal(new[] { 3, 1 }, TermLogic.Steps(7));
            Assert.Equal(new[] { 1 }, TermLogic.Steps(3));
        }

        [Fact]
        public void EachStepIsShownOnceAndAMachineOffForDaysGetsOneWarning()
        {
            var t = Verify(Line(30, EndIn(30)));
            var shown = new List<string>();
            int? Step(double daysLater) => TermLogic.DueStep(t, Now.AddDays(daysLater), shown);
            void Show(int step) => shown.AddRange(TermLogic.ShownKeys(t, step));

            Assert.Null(Step(0));               // 30 days left
            Assert.Null(Step(14.5));            // 16 left
            Assert.Equal(15, Step(15));         // 15 left
            Show(15);
            Assert.Null(Step(16));              // 14 left: shown already
            // switched off from day 16 to day 28: 2 days left — one warning (step 3), not 7 and 3
            Assert.Equal(3, Step(28));
            Show(3);
            Assert.Null(Step(23));              // 7 days left would have been due, but it is passed (marked with 3)
            Assert.Equal(1, Step(29.2));        // 0.8 day left
            Show(1);
            Assert.Null(Step(29.5));
            Assert.Null(Step(30));              // expired: the 🔒 card, not a warning

            // renewed (a new end date): the steps start over
            var renewed = Verify(Line(3, EndIn(31), "20261231080000"));
            Assert.Equal(1, TermLogic.DueStep(renewed, Now.AddDays(30.5), shown));
        }

        [Fact]
        public void TextsAndState()
        {
            var t = Verify(Line(7, EndIn(2.5)));
            Assert.StartsWith("Còn 3 ngày sử dụng ClaudeCAD trên máy này (hết hạn ", TermLogic.WarningText(t, Now, "Liên hệ Zalo owner"));
            Assert.EndsWith("Liên hệ Zalo owner để gia hạn.", TermLogic.WarningText(t, Now, "Liên hệ Zalo owner"));
            Assert.StartsWith("Còn chưa tới 1 ngày", TermLogic.WarningText(t, Now.AddDays(2), "x"));
            Assert.Equal("Hết thời hạn sử dụng ClaudeCAD trên máy này. Liên hệ Zalo owner để gia hạn.", TermLogic.ExpiredText("Liên hệ Zalo owner"));

            var line = Line(7, EndIn(2.5));
            var keys = TermLogic.ShownKeys(t, 3).ToList();
            Assert.Equal(new[] { "202612032000:3" }, keys);
            var (l, shown) = TermLogic.ParseState(TermLogic.FormatState(line, keys.Concat(new[] { "rác", keys[0] })));
            Assert.Equal(line, l);
            Assert.Equal(keys, shown);
            Assert.Equal(line, TermLogic.FromResponse(JsonCodec.Serialize(new Dictionary<string, object> { ["ok"] = true, ["term"] = line })));
            Assert.Null(TermLogic.FromResponse("{\"ok\":true}"));
            Assert.Null(TermLogic.FromResponse("<html>"));
        }
    }
}
