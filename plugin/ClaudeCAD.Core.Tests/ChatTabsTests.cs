using System;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-17: nhiều đoạn chat mỗi bản vẽ.</summary>
    public class ChatTabsTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "ccad-tabs-" + Guid.NewGuid().ToString("N"));
        private readonly ChatStore _s;
        private const string A = @"d:\du an\a.dwg", B = @"d:\du an\b.dwg";

        public ChatTabsTests() { _s = new ChatStore(_dir); }
        public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

        private static ChatTranscript First()
        {
            var t = new ChatTranscript
            {
                DrawingKey = A, DrawingName = "A.dwg", DrawingPath = A, SessionId = "S1", ProjectId = "p1", RulesOff = { "r1" }, RuleChoices = { ["k"] = "r2" },
                Notes = "ghi chú", ReadOnly = true, Skills = new[] { "ve-mep" }.ToList(), WorkScope = new[] { "a" }.ToList(), KeptViolations = { "v" }, ContextTokens = 9,
            };
            Say(t, "vẽ tường");
            return t;
        }

        private static void Say(ChatTranscript t, string text) => t.Entries.Add(new ChatEntry { Role = "user", Text = text });

        [Fact]
        public void NewTab_InheritsSkillsProjectRules_StartsEmpty_OldOneUntouched()
        {
            var a = First();
            var b = a.NewTab();
            Assert.Equal(("p1", "r1", "r2", "ve-mep"), (b.ProjectId, b.RulesOff.Single(), b.RuleChoices["k"], b.Skills.Single()));
            Assert.Equal((A, "ghi chú", true, "v"), (b.DrawingKey, b.Notes, b.ReadOnly, b.KeptViolations.Single()));
            Assert.Empty(b.Entries);
            Assert.Null(b.SessionId);
            Assert.Null(b.WorkScope);
            Assert.Equal(0, b.ContextTokens);
            Assert.Equal(new[] { a, b }, b.Tabs);
            Assert.Same(a.Tabs, b.Tabs);
            b.RulesOff.Clear(); b.Skills.Clear();   // đổi ở tab mới không đụng tab cũ
            Assert.Equal(("r1", "ve-mep"), (a.RulesOff.Single(), a.Skills.Single()));
        }

        [Fact]
        public void AllTabsComeBack_InOrder_WithTheOpenOne()
        {
            var a = First();
            var b = a.NewTab(); Say(b, "vẽ cửa"); b.SessionId = "S2"; b.TabName = "Cửa"; b.Waiting = "Rộng bao nhiêu?"; b.Stale = true;
            var c = b.NewTab(); Say(c, "in ra");
            _s.Save(b);
            var t = new ChatStore(_dir).Load(A, "A.dwg");
            Assert.Equal(("2 · Cửa", "S2", "Rộng bao nhiêu?", true), (t.Title, t.SessionId, t.Waiting, t.Stale));
            Assert.Equal(new[] { "1 · Tường", "2 · Cửa", "3 · In ra" }, t.Tabs.Select(x => x.Title));
            Assert.Same(t, t.Tabs[1]);
            Assert.All(t.Tabs, x => Assert.Same(t.Tabs, x.Tabs));
            Assert.Equal(("S1", "ghi chú", A, true), (t.Tabs[0].SessionId, t.Tabs[0].Notes, t.Tabs[0].DrawingKey, t.Tabs[0].ReadOnly));
            // mở tab đầu rồi lưu: vẫn đủ ba tab, đúng thứ tự
            _s.Save(t.Tabs[0]);
            t = _s.Peek(A);
            Assert.Equal("S1", t.SessionId);
            Assert.Equal(new[] { "1 · Tường", "2 · Cửa", "3 · In ra" }, t.Tabs.Select(x => x.Title));
        }

        [Fact]
        public void OldFile_BecomesTheOnlyTab_AndIsKeptOnceTabsAppear()
        {
            var a = First();
            _s.Save(a);
            string file = Path.Combine(_dir, ChatTranscript.FileNameFor(A)), before = File.ReadAllText(file);
            Assert.DoesNotContain("other_tabs", before);
            var t = _s.Load(A, "A.dwg");
            Assert.Same(t, Assert.Single(t.Tabs));
            Assert.False(File.Exists(file + ChatStore.BeforeTabs));
            var b = t.NewTab(); Say(b, "hai");
            _s.Save(b);
            Say(b, "ba");
            _s.Save(b);
            Assert.Equal(before, File.ReadAllText(file + ChatStore.BeforeTabs));   // bản trước khi có tab, không bị ghi đè lần sau
            Assert.Single(_s.Find((k, n) => true, 9));                             // bản sao không hiện thành đoạn chat thứ hai
        }

        [Fact]
        public void SaveAs_CopiesEveryTab_AndSplitsEverySession()
        {
            var a = First();
            var b = a.NewTab(); Say(b, "hai"); b.SessionId = "S2";
            var blank = b.NewTab();
            _s.Rekey(b, A, B, "B.dwg", B, false, out _);
            var there = _s.Peek(B);
            Assert.Equal(new[] { true, true, false }, there.Tabs.Select(x => x.Fork));
            Assert.Equal(new[] { "S1", "S2", null }, there.Tabs.Select(x => x.SessionId));
            Assert.All(there.Tabs, x => Assert.Equal(B, x.DrawingKey));
            Assert.Equal(new[] { false, false, false }, _s.Peek(A).Tabs.Select(x => x.Fork));
            Assert.Equal(3, blank.Tabs.Count);
        }

        [Fact]
        public void BlankOpenTab_DoesNotHideTheOthers()
        {
            var a = First();
            var b = a.NewTab();
            _s.Save(b);
            Assert.Equal("vẽ tường", Assert.Single(_s.Find((k, n) => true, 9)).FirstRequest);
            var other = new ChatTranscript { DrawingKey = B, DrawingName = "B.dwg" };
            var t = _s.Rekey(b, A, B, "B.dwg", B, true, out _);
            Assert.Equal(2, t.Tabs.Count);
            Assert.True(new ChatTranscript { Tabs = { other } }.HasContent);
        }

        [Fact]
        public void Title_DraftStaysWhenHistoryIsTrimmed_CadNameThenUserNameWin()
        {
            var t = new ChatTranscript();
            Assert.Equal("1 · Chat mới", t.Title);
            Say(t, "  vẽ\n mặt   bằng ");
            Assert.Equal("1 · Mặt bằng", t.Title);
            t.Entries.Clear(); Say(t, "khác");
            Assert.Equal("1 · Mặt bằng", t.Title);
            t.AutoName = "Mặt bằng tầng 1"; t.NamedByCad = true;
            Assert.Equal("1 · Mặt bằng tầng 1", t.Title);
            t.TabName = ChatTranscript.CleanName(" Nhà  A ");
            t.AutoName = "CAD đặt sau";                          // CAD trả lời muộn: không đè tên cậu đặt
            Assert.Equal("1 · Nhà A", t.Title);
            var back = ChatTranscript.FromJson(t.ToJson());
            Assert.Equal(("1 · Nhà A", "CAD đặt sau", true), (back.Title, back.AutoName, back.NamedByCad));
            t.TabName = ChatTranscript.CleanName("   ");         // xóa trống: về tên tự động
            Assert.Equal("1 · CAD đặt sau", t.Title);
            Assert.Equal(ChatTranscript.MaxTabName, ChatTranscript.CleanName(new string('a', 300)).Length);
        }

        [Fact]
        public void Numbers_GrowAndAreNeverReused()
        {
            var a = First(); var b = a.NewTab(); var c = b.NewTab();
            Assert.Equal(new[] { 1, 2, 3 }, a.Tabs.Select(x => x.Number));
            a.Tabs.Remove(b);
            Assert.Equal(3, c.Number);
            var d = a.NewTab();
            Assert.Equal(4, d.Number);
            a.Tabs.Remove(d);                                    // đóng tab số lớn nhất rồi đóng / mở lại bản vẽ: vẫn không dùng lại số 4
            _s.Save(a);
            var back = _s.Load(A, "A.dwg");
            Assert.Equal(new[] { 1, 3 }, back.Tabs.Select(x => x.Number));
            Assert.Equal(5, back.NewTab().Number);
        }

        [Fact]
        public void OldFile_NumbersFollowTheOrder_AutoNameIsNotTakenForAUserName()
        {
            var a = First(); var b = a.NewTab(); Say(b, "vẽ cửa đi 900"); var c = b.NewTab(); Say(c, "x");
            var d = JsonCodec.ParseObject(b.ToJson());
            void Old(System.Collections.Generic.Dictionary<string, object> o, string name) { foreach (var k in new[] { "tab_no", "tab_last_no", "tab_auto_name", "tab_named" }) o.Remove(k); o["tab_name"] = name; }
            Old(d, "vẽ cửa đi 900");                             // bản cũ tự lấy nguyên câu đầu
            var others = ((System.Collections.Generic.List<object>)d["other_tabs"]).Cast<System.Collections.Generic.Dictionary<string, object>>().ToList();
            Old(others[0], "vẽ tường"); Old(others[1], "Tên tớ đặt");
            var t = ChatTranscript.FromJson(JsonCodec.Serialize(d));
            Assert.Equal(new[] { "1 · Tường", "2 · Cửa đi 900", "3 · Tên tớ đặt" }, t.Tabs.Select(x => x.Title));
        }

        [Theory]
        [InlineData("Vẽ cho tớ mặt bằng nhà 5x20, 3 phòng ngủ", "Mặt bằng nhà 5x20")]
        [InlineData("cậu ơi, kiểm giúp tớ bản vẽ theo PCCC", "Kiểm bản vẽ theo")]
        [InlineData("hành lang rộng 1,4 m. Thêm cửa", "Hành lang rộng 1,4 m")]
        [InlineData("giúp tớ", "Giúp tớ")]
        [InlineData("vẽ lưới trục 5x4 bước 4000", "Lưới trục 5x4 bước")]
        [InlineData("  ", null)]
        public void DraftName_SkipsTheOpening(string text, string name) => Assert.Equal(name, ChatTranscript.DraftName(text));

        [Theory]
        [InlineData("\"Kiểm PCCC.\"", "Kiểm PCCC")]
        [InlineData("vẽ cho tớ lưới trục", "Lưới trục")]
        [InlineData("một cái tên dài quá mức cho phép của tab", "Một cái tên dài quá")]
        [InlineData(" ", null)]
        [InlineData(null, null)]
        public void CadName_IsCleaned(string text, string name) => Assert.Equal(name, ChatTranscript.CadName(text));

        [Fact]
        public void Neighbour_RightThenLeft()
        {
            var a = First(); var b = a.NewTab(); var c = b.NewTab();
            Assert.Same(b, a.Neighbour());
            Assert.Same(c, b.Neighbour());
            Assert.Same(b, c.Neighbour());
            Assert.Null(new ChatTranscript().Neighbour());
        }
    }
}
