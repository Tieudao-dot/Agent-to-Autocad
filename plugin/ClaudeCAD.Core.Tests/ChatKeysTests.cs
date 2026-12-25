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

        private const string G1 = "{1b2c3d4e-0000-4000-8000-00000000000a}", G2 = "1B2C3D4E-0000-4000-8000-00000000000B";
        private static ChatTranscript WithGuid(string key, string name, string guid, string said) { var t = Chat(key, name, said); t.DrawingPath = key; t.DrawingGuid = ChatKeys.CleanGuid(guid); return t; }

        [Fact]
        public void Guid_IsKeptWithTheDrawing_OldFilesWithoutItStillOpen()
        {
            Assert.Equal("1B2C3D4E-0000-4000-8000-00000000000A", ChatKeys.CleanGuid(G1));
            Assert.Null(ChatKeys.CleanGuid(""));
            Assert.Null(ChatKeys.CleanGuid(null));
            Assert.Null(ChatKeys.CleanGuid("{00000000-0000-0000-0000-000000000000}"));
            var a = WithGuid(A, "A.dwg", G1, "một");
            var b = a.NewTab(); b.Entries.Add(new ChatEntry { Role = "user", Text = "hai" });
            _s.Save(b);
            var back = _s.Load(A, "A.dwg");
            Assert.All(back.Tabs, t => Assert.Equal(ChatKeys.CleanGuid(G1), t.DrawingGuid));
            _s.Rekey(back, A, B, "B.dwg", B, false, out _);                          // Save As: bản mới mang cùng mã
            Assert.Equal(ChatKeys.CleanGuid(G1), _s.Peek(B).DrawingGuid);
            // file lưu từ bản trước: không có trường này
            string file = Path.Combine(_dir, ChatTranscript.FileNameFor(A));
            var d = JsonCodec.ParseObject(File.ReadAllText(file));
            d.Remove("drawing_guid");
            File.WriteAllText(file, JsonCodec.Serialize(d));
            Assert.Null(_s.Peek(A).DrawingGuid);
            Assert.Null(Assert.Single(_s.Find((k, n) => k == A, 5)).Guid);
            Assert.DoesNotContain(_s.Find((k, n, g) => g == ChatKeys.CleanGuid(G1), 5), x => x.Key == A);
        }

        [Fact]
        public void RenamedFile_IsAlwaysOffered_CopiesOnlyWhenFew()
        {
            ChatFound F(string key) => new ChatFound { Key = key, Path = key };
            var gone = F("gone"); var c1 = F("c1");
            Assert.Equal(new[] { "gone", "c1" }, ChatKeys.SameDrawing(new[] { c1, gone }.ToList(), p => p != "gone").Select(x => x.Key));
            Assert.Contains("đổi tên", gone.Why);
            Assert.Contains("vẫn còn", c1.Why);
            // nhiều file tạo từ một file mẫu, trùng mã: không hỏi về chúng, file đổi tên thì vẫn hỏi
            var many = Enumerable.Range(0, ChatKeys.MaxCopies + 1).Select(i => F("t" + i)).Concat(new[] { F("gone") }).ToList();
            Assert.Equal("gone", Assert.Single(ChatKeys.SameDrawing(many, p => p != "gone")).Key);
        }

        [Fact]
        public void History_ListsEveryRecentChat_LikelyOnesFirst()
        {
            _s.Save(WithGuid(@"d:\khac\x.dwg", "X.dwg", G2, "của bản vẽ khác"));
            _s.Save(WithGuid(@"d:\cu\ten-cu.dwg", "Ten-cu.dwg", G1, "trước khi đổi tên"));
            _s.Save(Chat(@"c:\zalo\a.dwg", "A.dwg", "cùng tên"));
            _s.Save(Chat(Temp, "Drawing1.dwg", "chưa lưu"));
            _s.Save(WithGuid(A, "A.dwg", G1, "đang mở"));
            var l = _s.History(A, "a.DWG", ChatKeys.CleanGuid(G1), 20, 20);
            Assert.Equal(4, l.Count);                                                 // không có chính nó
            Assert.Equal(("trước khi đổi tên", "cùng bản vẽ gốc"), (l[0].FirstRequest, l[0].Why));
            Assert.Equal(("của bản vẽ khác", ""), (l[3].FirstRequest, l[3].Why));
            Assert.Equal("cùng tên file", l.Single(x => x.FirstRequest == "cùng tên").Why);
            Assert.Equal(4, _s.History(A, "A.dwg", null, 20, 20).Count);              // bản vẽ không đọc được mã: vẫn liệt kê đủ
        }

        [Theory]
        [InlineData(true, @"D:\Du an\Drawing2.dwg", true)]
        [InlineData(true, @"\\server\duan\a.dwg", true)]
        [InlineData(true, "Drawing2.dwg", false)]          // AutoCAD báo "đã có tên" cho bản vẽ chưa lưu (mở bằng lệnh tự động)
        [InlineData(false, @"D:\Mau\acad.dwt", false)]
        [InlineData(true, null, false)]
        public void UnsavedDrawing_IsNeverKeyedAsAFile(bool named, string name, bool file) => Assert.Equal(file, ChatKeys.HasFile(named, name));

        [Fact]
        public void ChatsWronglyKeyedByABareName_CountAsUnsaved()
        {
            Assert.False(ChatKeys.IsFile("drawing2.dwg"));
            Assert.True(ChatKeys.IsFile(A) && ChatKeys.IsFile(@"\\server\duan\a.dwg"));
            Assert.False(ChatKeys.IsFile(Temp) || ChatKeys.IsFile("(none)") || ChatKeys.IsFile("old:1:" + A) || ChatKeys.IsFile(null));
            _s.Save(Chat("drawing2.dwg", "Drawing2.dwg", "cũ"));
            var f = Assert.Single(_s.History(A, "A.dwg", null, 20, 20));                 // vẫn tìm lại được
            Assert.True(f.Unsaved);
            Assert.Equal("bản vẽ chưa lưu", f.Where);
        }

        [Fact]
        public void UnsavedChats_GoAwayAfter14Days_NothingElseDoes()
        {
            var now = new DateTime(2026, 12, 25, 12, 0, 0);
            string Put(string key, double fileDays, double chatDays)
            {
                var t = Chat(key, "Drawing1.dwg", "vẽ phòng");
                foreach (var e in t.Entries) e.Time = now.AddDays(-chatDays);
                Assert.True(_s.Save(t));
                var f = Path.Combine(_dir, ChatTranscript.FileNameFor(key));
                File.SetLastWriteTime(f, now.AddDays(-fileDays));
                return f;
            }
            string old = Put("unsaved:1:drawing1.dwg", 15, 15);
            var keep = new[]
            {
                Put("unsaved:2:drawing1.dwg", 13, 13),
                Put("unsaved:3:drawing1.dwg", 15, 13),          // tin cuối còn mới
                Put("unsaved:4:drawing1.dwg", 1, 60),           // file vừa được ghi
                Put("unsaved:777:drawing1.dwg", 60, 60),        // AutoCAD đó còn đang chạy
                Put(A, 400, 400),                               // bản vẽ đã lưu: không bao giờ tự xóa
                Put("old:1:" + A, 400, 400),
                Put("drawing2.dwg", 400, 400),
            };
            string broken = Path.Combine(_dir, "chat-hong.json");
            File.WriteAllText(broken, "{\"drawing_key\":\"unsaved:1:x\""); File.SetLastWriteTime(broken, now.AddDays(-90));

            Assert.Equal(1, _s.CleanUnsaved(now, new[] { "777" }));
            Assert.False(File.Exists(old));
            foreach (var f in keep.Append(broken)) Assert.True(File.Exists(f), f);
            Assert.Equal(0, new ChatStore(Path.Combine(_dir, "khong-co")).CleanUnsaved(now, null));
        }

        [Fact]
        public void UnsavedChats_AreStillInTheHistoryList()
        {
            _s.Save(WithGuid(Temp, "Drawing1.dwg", G2, "không liên quan"));
            _s.Save(Chat("unsaved:2:drawing1.dwg", "Drawing1.dwg", "chưa có mã"));
            Assert.Equal(2, _s.History(A, "A.dwg", ChatKeys.CleanGuid(G1), 20, 20).Count(f => f.Unsaved));   // CLAUDECHATHISTORY vẫn tìm lại được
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
