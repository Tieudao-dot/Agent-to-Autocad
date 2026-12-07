using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>v0.9.9 owner notices per machine (CCN1, docs/ke-hoach-quan-ly-thiet-bi-v2.md §3.1).</summary>
    public class NoticeTests
    {
        private const string Machine = "CC-1A2B-3C4D-5E6F";
        private static readonly RSA Key = RSA.Create(2048); // throw-away, made for this test run
        private static string Mod => Convert.ToBase64String(Key.ExportParameters(false).Modulus);
        private static string Exp => Convert.ToBase64String(Key.ExportParameters(false).Exponent);
        private static readonly string Id = new string('a', 43);

        private static string B64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static string Sign(string payload) =>
            payload + "|" + B64Url(Key.SignData(Encoding.UTF8.GetBytes(payload), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));

        private static string Line(string issued = "20261129080000", string mode = "", string pin = null, string update = null, string min = null,
            string text = null, string machine = Machine, object v = null)
        {
            var body = new Dictionary<string, object>
            {
                ["v"] = v ?? 1,
                ["mode"] = mode,
                ["pin"] = pin,
                ["update"] = update == null ? null : new Dictionary<string, object> { ["version"] = update, ["min"] = min },
                ["message"] = text == null ? null : new Dictionary<string, object> { ["id"] = Id, ["text"] = text },
            };
            return Sign("CCN1|" + machine + "|" + issued + "|" + B64Url(Encoding.UTF8.GetBytes(JsonCodec.Serialize(body))));
        }

        private static NoticeCheck Verify(string line, string last = "") => NoticeLogic.Verify(line, Machine, last, Mod, Exp);

        private static UpdatePrompt Decide(string current, NoticeCheck n, string latest = null) =>
            NoticeLogic.Decide(Version.Parse(current), n, latest == null ? null : Version.Parse(latest));

        [Fact]
        public void AcceptsASignedNoticeForThisMachine()
        {
            var r = Verify(Line(mode: "download", pin: "0.9.9", update: "0.9.9", text: "Chiều nay bảo trì.\nLưu bản vẽ trước."));
            Assert.True(r.Ok, r.Reason);
            Assert.Equal("20261129080000", r.Issued);
            Assert.Equal("download", r.Mode);
            Assert.Equal("0.9.9", r.Pin);
            Assert.Equal("0.9.9", r.Update);
            Assert.Null(r.Min);
            Assert.Equal(Id, r.MessageId);
            Assert.Equal("Chiều nay bảo trì.\nLưu bản vẽ trước.", r.MessageText);
            Assert.True(NoticeLogic.Verify(Line(), "cc-1a2b-3c4d-5e6f", "", Mod, Exp).Ok); // lower-case machine code
        }

        [Fact]
        public void RefusesForgedOtherMachineOldAndOtherKinds()
        {
            var good = Line();
            Assert.Contains("chữ ký", Verify(good.Replace("|20261129080000|", "|20261129090000|")).Reason);
            Assert.Contains("máy khác", Verify(Line(machine: "CC-0000-0000-0001")).Reason);
            Assert.Contains("cũ hơn", Verify(good, "20261129090000").Reason);
            Assert.True(Verify(good, "20261129080000").Ok, "the same time is the caller's call (same line twice)");
            // a signed status / skill line is not a notice, even with a valid signature
            Assert.Contains("định dạng", Verify(Sign("CCS1|" + Machine + "|active|2026-11-29")).Reason);
            Assert.Contains("định dạng", Verify(Sign("CCP1|" + Machine + "|20261129080000|e30")).Reason);
            Assert.Contains("không hỗ trợ", Verify(Line(v: 2)).Reason);
            Assert.Contains("hỏng", Verify(Line(update: "0.9.9; calc.exe")).Reason);
            Assert.False(Verify("").Ok);
            Assert.False(Verify(null).Ok);
            Assert.False(NoticeLogic.Verify(good, Machine, "").Ok, "test key is not the owner's key");
        }

        [Fact]
        public void UnknownModeIsAnEmptyCellAndTheMessageIsPlainText()
        {
            Assert.Equal("", Verify(Line(mode: "popup")).Mode);
            Assert.Equal("none", Verify(Line(mode: "none")).Mode);
            Assert.Equal("notify", Verify(Line(mode: "notify")).Mode);
            var r = Verify(Line(text: "a\u0007b‮c\r\nd\te" + new string('x', 600)));
            Assert.True(r.Ok, r.Reason);
            Assert.StartsWith("abc\nd e", r.MessageText);
            Assert.Equal(NoticeLogic.MaxMessageChars, r.MessageText.Length);
            Assert.Null(Verify(Line(text: "   ")).MessageId); // blank: nothing to show
        }

        [Fact]
        public void DownloadUrlIsBuiltFromAVersionNumberOnly()
        {
            Assert.Equal("https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.9/ClaudeCAD-Setup.exe", NoticeLogic.DownloadUrl("0.9.9"));
            Assert.Equal(NoticeLogic.DownloadUrl("0.9.9"), NoticeLogic.DownloadUrl("v0.9.9"));
            foreach (var bad in new[] { null, "", "0.9", "0.9.9.1", "0.9.9/../../evil", "https://evil.example/x.exe", "1.2.x", "0.9.9\n" + "x" })
                Assert.Null(NoticeLogic.DownloadUrl(bad));
            Assert.NotNull(NoticeLogic.DownloadUrl("0.9.9 ")); // surrounding spaces are trimmed
        }

        [Fact]
        public void EmptyModeChosenVersionCardHasTheButtonLatestKeepsTheOldNote()
        {
            var p = Decide("0.9.8", Verify(Line(pin: "0.9.9", update: "0.9.9")));
            Assert.Equal(UpdatePromptKind.Card, p.Kind);
            Assert.True(p.Download);
            Assert.True(p.Chosen);
            Assert.Equal("Có phiên bản 0.9.9 cho máy này", p.Title);
            // no notice (older service) or an empty one: latest.json as before
            foreach (var n in new[] { null, Verify(Line()) })
            {
                p = Decide("0.9.8", n, "0.9.10");
                Assert.Equal(UpdatePromptKind.LegacyNote, p.Kind);
                Assert.Contains("CLAUDECHATUPDATE", p.Title);
                Assert.Contains("0.9.10", p.Title);
            }
            Assert.Equal(UpdatePromptKind.None, Decide("0.9.10", null, "0.9.10").Kind);
            Assert.Equal(UpdatePromptKind.None, Decide("0.9.10", null, "0.9.9").Kind);
        }

        [Fact]
        public void ModeAppliesToTheChosenVersionAndToLatest()
        {
            // Không báo: nothing at all
            Assert.Equal(UpdatePromptKind.None, Decide("0.9.8", Verify(Line(mode: "none", pin: "0.9.9", update: "0.9.9"))).Kind);
            Assert.Equal(UpdatePromptKind.None, Decide("0.9.8", Verify(Line(mode: "none")), "0.9.9").Kind);
            // Chỉ báo: a card without the button or the command hint
            foreach (var p in new[] { Decide("0.9.8", Verify(Line(mode: "notify", pin: "0.9.9", update: "0.9.9"))), Decide("0.9.8", Verify(Line(mode: "notify")), "0.9.9") })
            {
                Assert.Equal(UpdatePromptKind.Card, p.Kind);
                Assert.False(p.Download);
                Assert.DoesNotContain("CLAUDECHATUPDATE", p.Title + p.Detail);
                Assert.DoesNotContain("Tải về", p.Detail);
            }
            // Báo + nút Tải về: a card with the button, for latest too
            var q = Decide("0.9.8", Verify(Line(mode: "download")), "0.9.9");
            Assert.Equal(UpdatePromptKind.Card, q.Kind);
            Assert.True(q.Download);
            Assert.False(q.Chosen);
            Assert.Equal("0.9.9", q.Version);
        }

        [Fact]
        public void TheOwnersChoiceForTheMachineWinsOverLatest()
        {
            // chosen 0.9.8 and the machine runs it: no update, and the newest release is not offered on top
            Assert.Equal(UpdatePromptKind.None, Decide("0.9.8", Verify(Line(mode: "download", pin: "0.9.8")), "0.9.10").Kind);
            // chosen version older than the running one (going back): a card for it, still one card only
            var p = Decide("0.9.10", Verify(Line(pin: "0.9.8", update: "0.9.8")), "0.9.10");
            Assert.Equal("0.9.8", p.Version);
            // the same version twice (chosen = latest): one card, and the key does not change between the two sources
            var a = Decide("0.9.8", Verify(Line(pin: "0.9.9", update: "0.9.9")), "0.9.9");
            var b = Decide("0.9.8", Verify(Line("20261129090000", pin: "0.9.9", update: "0.9.9")), "0.9.9");
            Assert.Equal(a.Key, b.Key);
            Assert.NotEqual("", a.Key);
            Assert.Equal("", Decide("0.9.9", Verify(Line(pin: "0.9.9")), "0.9.9").Key);
            // a stale update equal to the running version shows nothing
            Assert.Equal(UpdatePromptKind.None, Decide("0.9.9", Verify(Line(update: "0.9.9"))).Kind);
        }

        [Fact]
        public void BelowTheMinimumIsAlwaysRemindedEvenWithKhongBao()
        {
            var p = Decide("0.9.6", Verify(Line(update: "0.9.9", min: "0.9.8")));
            Assert.Equal(UpdatePromptKind.Card, p.Kind);
            Assert.True(p.BelowMin);
            Assert.True(p.Download);
            Assert.Equal("Máy này cần cập nhật lên bản 0.9.9", p.Title);
            Assert.Contains("0.9.8 trở lên", p.Detail);
            // Q8: "Không báo" still reminds below the minimum, like "Chỉ báo"
            var q = Decide("0.9.6", Verify(Line(mode: "none", update: "0.9.9", min: "0.9.8")));
            Assert.Equal(UpdatePromptKind.Card, q.Kind);
            Assert.False(q.Download);
            Assert.True(q.BelowMin);
            // numbers, not text: 0.9.10 is above 0.9.8
            Assert.False(Decide("0.9.10", Verify(Line(mode: "none", update: "0.9.11", min: "0.9.8"))).BelowMin);
        }

        [Fact]
        public void ANeverReleasedVersionLosesTheDownloadButtonOfflineKeepsIt()
        {
            var p = Decide("0.9.8", Verify(Line(pin: "0.9.4", update: "0.9.4")));
            Assert.True(p.Download);
            var missing = NoticeLogic.ApplyInstallerCheck(p, false); // GitHub 404: no release 0.9.4
            Assert.False(missing.Download);
            Assert.Equal(UpdatePromptKind.Card, missing.Kind);
            Assert.Equal(p.Title, missing.Title);
            Assert.Contains("chưa có trên trang phát hành", missing.Detail);
            Assert.Contains("Liên hệ chủ plugin", missing.Detail);
            Assert.Same(p, NoticeLogic.ApplyInstallerCheck(p, true));
            Assert.Same(p, NoticeLogic.ApplyInstallerCheck(p, null)); // offline: the button stays
            var notify = Decide("0.9.8", Verify(Line(mode: "notify", pin: "0.9.9", update: "0.9.9")));
            Assert.Same(notify, NoticeLogic.ApplyInstallerCheck(notify, false)); // no button anyway
            Assert.Null(NoticeLogic.ApplyInstallerCheck(null, false));
        }

        [Fact]
        public void StateKeepsTheLineAndTheShownMessages()
        {
            var line = Line();
            var ids = Enumerable.Range(0, 60).Select(i => (i.ToString("D2") + new string('b', 41))).ToList();
            var text = NoticeLogic.FormatState(line, ids.Concat(new[] { "bad id!", ids[0] }));
            var (l, shown) = NoticeLogic.ParseState(text);
            Assert.Equal(line, l);
            Assert.Equal(NoticeLogic.MaxShownIds, shown.Count);
            Assert.Equal(ids.Last(), shown.Last()); // the newest kept
            Assert.DoesNotContain(ids[0], shown);
            var empty = NoticeLogic.ParseState(null);
            Assert.Equal("", empty.line);
            Assert.Empty(empty.shown);
            Assert.Equal(line, NoticeLogic.FromResponse(JsonCodec.Serialize(new Dictionary<string, object> { ["ok"] = true, ["notice"] = line })));
            Assert.Null(NoticeLogic.FromResponse("{\"ok\":true}"));
            Assert.Null(NoticeLogic.FromResponse("<html>"));
        }
    
        // ===================================================== v0.9.14: check_updates / ⟳ Kiểm tra cập nhật

        private static Dictionary<string, object> Say(string current, NoticeCheck n, string latest = null, bool latestRead = true, string error = null,
            bool? installer = null)
        {
            var p = NoticeLogic.ApplyInstallerCheck(Decide(current, n, latest), installer);
            return NoticeLogic.Describe(p, Version.Parse(current), latestRead, n != null && n.Ok && n.Pin != null, "08:00 07/12", error);
        }

        [Fact]
        public void DescribeMatchesTheCardOfEachMode()
        {
            var d = Say("0.9.13", Verify(Line(mode: "download")), "0.9.14");
            Assert.Equal("0.9.14", d["update"]);
            Assert.Equal(true, d["download_button"]);
            Assert.Equal("Có phiên bản 0.9.14 (đang dùng bản 0.9.13). Bấm \"Tải về\" ở thẻ cập nhật trong khung chat; bộ cài sẽ hỏi đóng AutoCAD.", d["say"]);
            Assert.Equal("0.9.13", d["current"]);
            Assert.Equal("08:00 07/12", d["checked_at"]);

            d = Say("0.9.13", Verify(Line(mode: "notify")), "0.9.14"); // Chỉ báo: the number, no button, no link
            Assert.Equal("0.9.14", d["update"]);
            Assert.Equal(false, d["download_button"]);
            Assert.EndsWith("Liên hệ chủ plugin để được cập nhật.", (string)d["say"]);

            d = Say("0.9.13", Verify(Line(pin: "0.9.14", update: "0.9.14")), "0.9.15"); // chosen for this machine
            Assert.StartsWith("Có phiên bản 0.9.14 cho máy này", (string)d["say"]);

            d = Say("0.9.13", Verify(Line()), "0.9.14"); // empty cell + newest release: the old note
            Assert.Equal("0.9.14", d["update"]);
            Assert.Contains("CLAUDECHATUPDATE", (string)d["say"]);

            foreach (var mode in new[] { "", "none", "notify", "download" }) // never a link
                Assert.DoesNotContain("http", string.Concat(Say("0.9.13", Verify(Line(mode: mode, update: "0.9.14")), "0.9.15").Values));
        }

        [Fact]
        public void DescribeNeverShowsTheVersionWhenTheOwnerChoseKhongBao()
        {
            var d = Say("0.9.13", Verify(Line(mode: "none")), "0.9.14");
            Assert.Null(d["update"]);
            Assert.Equal("Máy này chưa có thông báo cập nhật (đang dùng bản 0.9.13).", d["say"]);
            Assert.DoesNotContain("0.9.14", (string)d["say"]);
            d = Say("0.9.13", Verify(Line(mode: "none", update: "0.9.14")));
            Assert.Null(d["update"]);
            // below the minimum the card shows even with Không báo (without the button): Claude says the same
            d = Say("0.9.12", Verify(Line(mode: "none", update: "0.9.14", min: "0.9.13")));
            Assert.Equal("0.9.14", d["update"]);
            Assert.Equal(false, d["download_button"]);
            Assert.StartsWith("Máy này cần cập nhật lên bản 0.9.14 theo yêu cầu của chủ plugin (đang dùng bản 0.9.12).", (string)d["say"]);
        }

        [Fact]
        public void DescribeUpToDatePinnedNoInstallerAndOffline()
        {
            Assert.Equal("Máy đang dùng bản mới nhất (0.9.14).", Say("0.9.14", Verify(Line()), null)["say"]);
            // the owner keeps this machine on its version: not "the newest", just no notice
            Assert.Equal("Máy này chưa có thông báo cập nhật (đang dùng bản 0.9.13).", Say("0.9.13", Verify(Line(pin: "0.9.13")), "0.9.14")["say"]);
            // latest.json not read now: no claim to be the newest
            Assert.StartsWith("Chưa kiểm tra được ngay (không có mạng). Theo lần kiểm tra trước: Máy này chưa có thông báo",
                (string)Say("0.9.14", Verify(Line()), null, latestRead: false, error: "không có mạng")["say"]);
            var d = Say("0.9.13", Verify(Line(mode: "download", pin: "0.9.4", update: "0.9.4")), installer: false);
            Assert.Equal(false, d["download_button"]);
            Assert.EndsWith("Bộ cài bản này chưa có trên trang phát hành, liên hệ chủ plugin.", (string)d["say"]);
            Assert.Equal("Máy này chưa có thông báo cập nhật (đang dùng bản 0.9.13).", NoticeLogic.Describe(null, Version.Parse("0.9.13.0"), false, false, "", null)["say"]);
        }

        [Fact]
        public void CheckNowAtMostOncePerMinute()
        {
            var t0 = new DateTime(2026, 12, 7, 8, 0, 0, DateTimeKind.Utc);
            Assert.Null(NoticeLogic.CheckNowWait(null, t0));
            Assert.Equal(TimeSpan.FromSeconds(50), NoticeLogic.CheckNowWait(t0, t0.AddSeconds(10)));
            Assert.Null(NoticeLogic.CheckNowWait(t0, t0.AddSeconds(60)));
            Assert.Null(NoticeLogic.CheckNowWait(t0, t0.AddMinutes(5)));
            Assert.Null(NoticeLogic.CheckNowWait(t0.AddMinutes(5), t0)); // clock moved back: not stuck for long
        }
}
}
