using System;
using System.Security.Cryptography;
using System.Text;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>v0.9.16 "Thư mục làm việc" switch per machine (CCF1): default OFF, anything doubtful is off.</summary>
    public class FolderSwitchTests
    {
        private const string Machine = "CC-1A2B-3C4D-5E6F";
        private static readonly RSA Key = RSA.Create(2048); // throw-away, made for this test run
        private static string Mod => Convert.ToBase64String(Key.ExportParameters(false).Modulus);
        private static string Exp => Convert.ToBase64String(Key.ExportParameters(false).Exponent);
        private static readonly DateTime Now = new DateTime(2026, 12, 13, 8, 0, 0, DateTimeKind.Utc);

        private static string B64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static string Sign(string payload) =>
            payload + "|" + B64Url(Key.SignData(Encoding.UTF8.GetBytes(payload), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));

        private static string Line(string value, string issued = "20261213080000", string machine = Machine) =>
            Sign($"CCF1|{machine}|{issued}|{value}");

        private static FolderSwitchCheck Verify(string line, string last = "") => FolderSwitchLogic.Verify(line, Machine, last, Mod, Exp);

        [Fact]
        public void AcceptsASignedLineForThisMachine()
        {
            var on = Verify(Line("1"));
            Assert.True(on.Ok, on.Reason);
            Assert.True(on.On);
            Assert.Equal("20261213080000", on.Issued);
            Assert.True(FolderSwitchLogic.IsOn(on, Now));
            var off = Verify(Line("0"));
            Assert.True(off.Ok, off.Reason);
            Assert.False(off.On);
            Assert.False(FolderSwitchLogic.IsOn(off, Now));
            Assert.True(FolderSwitchLogic.Verify(Line("1"), "cc-1a2b-3c4d-5e6f", "", Mod, Exp).Ok); // lower-case machine code
        }

        [Fact]
        public void RefusesForgedOtherMachineReplayedMalformedAndOtherKinds()
        {
            var off = Line("0");
            Assert.Contains("chữ ký", Verify(off.Replace("|0|", "|1|")).Reason);          // the user flips it by hand
            Assert.Contains("chữ ký", Verify(off.Replace("20261213080000", "20261213090000")).Reason);
            Assert.False(Verify(off.Replace("|0|", "|1|")).Ok);
            Assert.Contains("máy khác", Verify(Line("1", machine: "CC-0000-0000-0001")).Reason);
            Assert.Contains("cũ hơn", Verify(Line("1", "20261212080000"), "20261213080000").Reason); // an older "on" after a newer "off"
            Assert.True(Verify(Line("1"), "20261213080000").Ok);
            Assert.Contains("định dạng", Verify(Sign($"CCT1|{Machine}|7|-|20261213080000")).Reason);
            Assert.Contains("định dạng", Verify(Sign($"CCN1|{Machine}|20261213080000|e30")).Reason);
            Assert.Contains("Bật / Tắt", Verify(Line("2")).Reason);
            Assert.Contains("Bật / Tắt", Verify(Line("true")).Reason);
            Assert.Contains("thời điểm", Verify(Line("1", "2026")).Reason);
            Assert.Contains("không có", Verify("").Reason);
            Assert.Contains("không có", Verify(null).Reason);
            Assert.Contains("chữ ký", Verify($"CCF1|{Machine}|20261213080000|1|AAAA").Reason);
            Assert.Contains("định dạng", Verify($"CCF1|{Machine}|20261213080000|1").Reason);
            // a line signed by another key
            using (var other = RSA.Create(2048))
            {
                var p = $"CCF1|{Machine}|20261213080000|1";
                var forged = p + "|" + B64Url(other.SignData(Encoding.UTF8.GetBytes(p), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
                Assert.Contains("chữ ký", Verify(forged).Reason);
            }
        }

        [Fact]
        public void AKeptOnLineStopsAfterAWeekAndIsNotStretchedByAClockMovedBack()
        {
            var on = Verify(Line("1"));
            Assert.True(FolderSwitchLogic.IsOn(on, Now.AddDays(6.9)));
            Assert.False(FolderSwitchLogic.IsOn(on, Now.AddDays(7.1)));        // offline too long: off until the service answers
            Assert.True(FolderSwitchLogic.IsOn(on, Now.AddHours(-12)));        // a few hours of clock difference is fine
            Assert.False(FolderSwitchLogic.IsOn(on, Now.AddDays(-3)));         // dated in the future: not trusted
            Assert.False(FolderSwitchLogic.IsOn(null, Now));
            Assert.False(FolderSwitchLogic.IsOn(Verify("CCF1|x"), Now));
        }

        [Fact]
        public void ReadsTheFolderFieldOfAStatusAnswer()
        {
            var line = Line("1");
            Assert.Equal(line, FolderSwitchLogic.FromResponse("{\"ok\":true,\"status\":\"CCS1|x\",\"folder\":\"" + line + "\"}"));
            Assert.Null(FolderSwitchLogic.FromResponse("{\"ok\":true,\"status\":\"CCS1|x\"}"));
            Assert.Null(FolderSwitchLogic.FromResponse("<html>"));
            Assert.Null(FolderSwitchLogic.FromResponse(null));
        }
    }
}
