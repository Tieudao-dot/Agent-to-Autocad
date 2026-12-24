using System;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-12: lưu bản vẽ sang tên mới, dời file: trạng thái đoạn chat đi theo, không mất, không đè.</summary>
    public class ChatKeysTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "ccad-keys-" + Guid.NewGuid().ToString("N"));
        private readonly ChatStore _s;
        private const string Temp = "unsaved:1:drawing1.dwg", A = @"d:\du an\a.dwg", B = @"d:\du an\b.dwg";

        public ChatKeysTests() { _s = new ChatStore(_dir); }
        public void Dispose() { ChatKeys.DriveToShare = null; ChatKeys.ResetDrives(); try { Directory.Delete(_dir, true); } catch (IOException) { } }

        private static ChatTranscript Chat(string key, string name, params string[] said)
        {
            var t = new ChatTranscript { DrawingKey = key, DrawingName = name, SessionId = "S", ProjectId = "p1", RulesOff = { "r1" }, RuleChoices = { ["k"] = "r2" }, Notes = "ghi chú", ReadOnly = true, Skills = new[] { "ve-mep" }.ToList() };
            foreach (var x in said) t.Entries.Add(new ChatEntry { Role = "user", Text = x });
            return t;
        }

        [Fact]
        public void FirstSave_MovesTheWholeState()
        {
            var live = Chat(Temp, "Drawing1.dwg", "một", "hai");
            _s.Save(live);
            var t = _s.Rekey(live, Temp, A, "A.dwg", @"D:\Du an\A.dwg", true, out var aside);
            Assert.Same(live, t);          // đoạn chat đang mở vẫn là một đối tượng
            Assert.Null(aside);
            Assert.False(t.Fork);          // cùng một cuộc trò chuyện, AI nhớ tiếp
            Assert.Null(_s.Peek(Temp));
            var back = new ChatStore(_dir).Load(A, "A.dwg");
            Assert.Equal(2, back.Entries.Count);
            Assert.Equal(("S", "p1", "r1", "r2", "ghi chú", true, "ve-mep"), (back.SessionId, back.ProjectId, back.RulesOff.Single(), back.RuleChoices["k"], back.Notes, back.ReadOnly, back.Skills.Single()));
            Assert.Equal(@"D:\Du an\A.dwg", back.DrawingPath);
        }

        [Fact]
        public void SaveAs_CopiesAndSplitsTheSession_OldOneFrozen()
        {
            var live = Chat(A, "A.dwg", "một");
            _s.Rekey(live, A, B, "B.dwg", B, false, out _);
            live.Entries.Add(new ChatEntry { Role = "user", Text = "chỉ ở B" });
            _s.Save(live);
            Assert.True(_s.Peek(B).Fork);
            Assert.Equal(2, _s.Peek(B).Entries.Count);
            var a = _s.Peek(A);
            Assert.False(a.Fork);
            Assert.Equal("một", Assert.Single(a.Entries).Text);
            Assert.Equal("S", a.SessionId);
        }

        [Fact]
        public void TargetWithItsOwnHistory_IsSetAside_NeverOverwritten()
        {
            _s.Save(Chat(B, "B.dwg", "lịch sử cũ của B"));
            _s.Rekey(Chat(A, "A.dwg", "của A"), A, B, "B.dwg", B, false, out var aside);
            Assert.Equal("của A", _s.Peek(B).Entries.Single().Text);
            var found = Assert.Single(_s.Find((k, n) => !ChatKeys.IsFile(k), 10));
            Assert.Equal(aside.DrawingKey, found.Key);
            Assert.True(found.SetAside);
            Assert.Equal("lịch sử cũ của B", found.FirstRequest);
        }

        [Fact]
        public void EmptyChat_TakesTheTargetsHistory_OrJustTheNewKey()
        {
            _s.Save(Chat(B, "B.dwg", "của B"));
            Assert.Equal("của B", _s.Rekey(new ChatTranscript { DrawingKey = Temp }, Temp, B, "B.dwg", B, true, out var aside).Entries.Single().Text);
            Assert.Null(aside);
            var empty = new ChatTranscript { DrawingKey = Temp };
            Assert.Same(empty, _s.Rekey(empty, Temp, A, "A.dwg", A, true, out _));
            Assert.Equal(A, empty.DrawingKey);   // tin gửi sau đó phải lưu theo tên mới
        }

        [Fact]
        public void Find_ByNameElsewhere_AndUnsaved()
        {
            _s.Save(Chat(@"c:\temp\zalo\a.dwg", "A.dwg", "ở chỗ khác \"có nháy\""));
            _s.Save(Chat(B, "B.dwg", "b"));
            _s.Save(Chat(Temp, "Drawing1.dwg", "chưa lưu"));
            _s.Save(new ChatTranscript { DrawingKey = "unsaved:2:drawing2.dwg", DrawingName = "Drawing2.dwg" });   // trống: không liệt kê
            File.WriteAllText(Path.Combine(_dir, "chat-hong.json"), "{hỏng");
            var same = Assert.Single(_s.Find((k, n) => k != A && n == "A.dwg", 5));
            Assert.Equal(1, same.Messages);
            Assert.False(same.Unsaved);
            var lost = Assert.Single(_s.Find((k, n) => k.StartsWith(ChatKeys.UnsavedPrefix), 5));
            Assert.Equal("bản vẽ chưa lưu", lost.Where);
        }

        [Fact]
        public void MappedDriveAndShare_AreOneKey()
        {
            int asked = 0;
            ChatKeys.DriveToShare = d => { asked++; return d == "z:" ? @"\\Server\DuAn" : null; };
            Assert.Equal(ChatTranscript.KeyFor(@"\\server\duan\nha\A.dwg"), ChatTranscript.KeyFor(@"Z:\Nha\A.dwg"));
            Assert.Equal(@"d:\nha\a.dwg", ChatTranscript.KeyFor(@"D:\Nha\A.dwg"));
            ChatTranscript.KeyFor(@"Z:\khac.dwg");
            Assert.Equal(2, asked);   // mỗi ổ hỏi Windows một lần
            Assert.Equal("(none)", ChatTranscript.KeyFor(""));
        }

        [Fact]
        public void SaveFailure_IsReportedOnce_ThenRecovery()
        {
            var seen = new System.Collections.Generic.List<string>();
            _s.SaveState += seen.Add;
            File.WriteAllText(_dir, "một file chiếm chỗ thư mục");
            try
            {
                Assert.False(_s.Save(Chat(A, "A.dwg", "x")));
                Assert.False(_s.Save(Chat(A, "A.dwg", "x")));
                Assert.Single(seen);
                Assert.True(ErrorText.IsVietnamese(seen[0]));
            }
            finally { File.Delete(_dir); }
            Assert.True(_s.Save(Chat(A, "A.dwg", "x")));
            Assert.Equal(2, seen.Count);
            Assert.Null(seen[1]);
        }
    }
}
