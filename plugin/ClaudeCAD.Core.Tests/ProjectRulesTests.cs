using System;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-4: bộ quy tắc lưu trong thư mục dự án ("Quy tắc ClaudeCAD"), dự phòng %AppData%, đọc từ mọi thư mục dự án.</summary>
    public class ProjectRulesTests : IDisposable
    {
        private readonly string _root = Path.Combine(AppContext.BaseDirectory, "project-rules-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        private string Dir(string name) { string d = Path.Combine(_root, name); Directory.CreateDirectory(d); return d; }
        public void Dispose() { try { Directory.Delete(_root, true); } catch (Exception) { } }

        private static readonly DateTime T0 = new DateTime(2026, 12, 21, 7, 0, 0, DateTimeKind.Utc);

        private static RuleSet Set(string id, string name, int rules = 1)
        {
            var s = new RuleSet { Id = id, Name = name };
            for (int i = 0; i < rules; i++) s.Rules.Add(new Rule { Id = "r" + i, Object = "cửa thoát nạn", Param = "chiều rộng", Value = 0.8 });
            return s;
        }

        private ProjectRules Store(string backup, params string[] folders) => new ProjectRules(Dir(backup), folders, "Chung cư A");

        [Fact]
        public void SaveWritesDataAndViewsIntoTheProjectFolderAndABackup()
        {
            string f1 = Dir("TieuChuan");
            var store = Store("appdata", f1);
            var s = Set("rs1", "PCCC tầng hầm");
            store.SaveBackup(s, "MAY-A", T0);
            var res = store.SaveToFolder(s, RuleExport.FindFont());
            string rf = Path.Combine(f1, RuleExport.FolderName);
            Assert.Equal(rf, store.WriteFolder);
            foreach (var ext in new[] { ".quytac.json", ".docx", ".pdf", ".md" }) Assert.True(File.Exists(Path.Combine(rf, "PCCC tầng hầm" + ext)), ext);
            Assert.Equal(4, res.Written.Count);
            Assert.True(File.Exists(Path.Combine(_root, "appdata", "rules", "rs1.json")));    // dự phòng trên máy

            // bản vẽ mới / máy khác: dự án mới trỏ cùng thư mục, %AppData% trống → vẫn thấy bộ quy tắc
            var other = Store("appdata-may-B", f1);
            var got = other.All().Single();
            Assert.Equal("PCCC tầng hầm", got.Name);
            Assert.Equal("MAY-A", got.UpdatedBy);
            Assert.Equal(T0, got.Updated);
            Assert.Equal("PCCC tầng hầm", got.ExportName);
        }

        [Fact]
        public void ReadsRuleFoldersOfEveryProjectFolder()
        {
            string a = Dir("A"), b = Dir("B");
            var sa = Set("rsa", "Kết cấu"); var storeA = Store("x", a); storeA.SaveBackup(sa, "M", T0); storeA.SaveToFolder(sa, null);
            var sb = Set("rsb", "PCCC"); var storeB = Store("y", b); storeB.SaveBackup(sb, "M", T0); storeB.SaveToFolder(sb, null);
            var both = Store("z", a, b);   // dự án có cả hai thư mục
            Assert.Equal(new[] { "Kết cấu", "PCCC" }, both.All().Select(s => s.Name).ToArray());
            Assert.Equal(Path.Combine(a, RuleExport.FolderName), both.WriteFolder);   // ghi vào thư mục đầu tiên
        }

        [Fact]
        public void SameIdTakesTheLatestEdit()
        {
            string f = Dir("F");
            var store = Store("bk", f);
            var s = Set("rs1", "Cũ");
            store.SaveBackup(s, "M", T0);
            store.SaveToFolder(s, null);
            var newer = Set("rs1", "Mới", 2);
            newer.ExportName = "Cũ";
            new ProjectRules(Dir("bk2"), new[] { f }, "A").SaveBackup(newer, "M2", T0.AddMinutes(5));
            new ProjectRules(Path.Combine(_root, "bk2"), new[] { f }, "A").SaveToFolder(newer, null);
            var got = store.All().Single();               // thư mục mới hơn bản dự phòng của máy này
            Assert.Equal("Mới", got.Name);
            Assert.Equal(2, got.Rules.Count);
            Assert.False(File.Exists(Path.Combine(f, RuleExport.FolderName, "Cũ.quytac.json")));   // đổi tên: bỏ file dữ liệu cũ
        }

        [Fact]
        public void BrokenOrHugeFilesAreSkipped()
        {
            string f = Dir("G");
            string rf = Path.Combine(f, RuleExport.FolderName);
            Directory.CreateDirectory(rf);
            File.WriteAllText(Path.Combine(rf, "hong.quytac.json"), "{ không phải json");
            File.WriteAllText(Path.Combine(rf, "maxau.quytac.json"), "{\"id\":\"..\\\\..\\\\x\",\"name\":\"x\"}");
            File.WriteAllText(Path.Combine(rf, "to.quytac.json"), new string(' ', (int)ProjectRules.MaxFileBytes + 10));
            var problems = new System.Collections.Generic.List<string>();
            Assert.Empty(Store("h", f).All(problems));
            Assert.Equal(3, problems.Count);
        }

        [Fact]
        public void BackupOnlySetsAreFoundForMigration()
        {
            string f = Dir("M");
            var store = Store("bkm", f);
            var s = Set("rs1", "Trước FB-4");
            store.SaveBackup(s, "M", T0);                 // như bộ tạo trước FB-4: chỉ có trong %AppData%
            Assert.Single(store.NotInFolder());
            Assert.Single(store.All());
            store.SaveToFolder(store.NotInFolder()[0], null);
            Assert.Empty(store.NotInFolder());
            Assert.Empty(Store("bkx").NotInFolder());      // dự án chưa có thư mục
        }

        [Fact]
        public void EditedElsewhereAsksBeforeOverwriting()
        {
            string f = Dir("S");
            var a = Store("ma", f);
            var s = Set("rs1", "PCCC");
            a.SaveBackup(s, "MAY-A", T0);
            a.SaveToFolder(s, null);
            DateTime? opened = a.Get("rs1").Updated;
            Assert.Null(a.ChangedSince("rs1", opened));    // chưa ai sửa
            var b = Store("mb", f);
            var sb = b.Get("rs1");
            b.SaveBackup(sb, "MAY-B", T0.AddMinutes(3));
            b.SaveToFolder(sb, null);
            string q = a.ChangedSince("rs1", opened);
            Assert.Contains("máy MAY-B", q);
            Assert.Contains("Lưu sẽ đè bản đó", q);
            Assert.Null(a.ChangedSince("khac", null));
        }

        [Fact]
        public void AnnouncementListsSetsWithoutApplyingThem()
        {
            Assert.Null(ProjectRules.Announcement("A", new RuleSet[0]));
            string n = ProjectRules.Announcement("Chung cư A", new[] { Set("1", "PCCC tầng hầm", 7), Set("2", "Kết cấu", 3) });
            Assert.Equal("📏 Dự án \"Chung cư A\" có 2 bộ quy tắc: PCCC tầng hầm (7 quy tắc), Kết cấu (3 quy tắc). Chưa áp dụng cho bản vẽ này — bấm chip 📏 ▸ Chọn bộ quy tắc cho bản vẽ này… để chọn.", n);
        }

        [Fact]
        public void UpdatedAndMachineRoundTrip()
        {
            var s = Set("rs1", "x");
            s.Updated = T0; s.UpdatedBy = "MAY-A";
            var back = RuleSet.FromJson(JsonCodec.ParseObject(JsonCodec.Serialize(s.ToJson())));
            Assert.Equal(T0, back.Updated);
            Assert.Equal(DateTimeKind.Utc, back.Updated.Value.Kind);
            Assert.Equal("MAY-A", back.UpdatedBy);
            Assert.Null(RuleSet.FromJson(JsonCodec.ParseObject("{\"id\":\"rs1\",\"name\":\"x\"}")).Updated);
        }
    
        // ------------------------------------------------------------ rà code 22/12: thư mục dùng chung

        [Fact]
        public void ShareEditedElsewhereNeedsReviewBeforeUse()
        {
            string f = Dir("Chung");
            var a = Store("may-a", f);
            var s = Set("rs1", "PCCC");
            a.SaveBackup(s, "MAY-A", T0); a.SaveToFolder(s, null);
            Assert.Null(a.Get("rs1").ReviewReason);                        // chính máy này lưu: không hỏi lại

            var b = Store("may-b", f);
            var seen = b.Get("rs1");
            Assert.Contains("chưa được duyệt trên máy này", seen.ReviewReason);   // máy B chưa từng duyệt
            b.Approve(seen);
            Assert.Null(b.Get("rs1").ReviewReason);

            // máy A sửa nội dung → máy B phải xem lại; chỉ đổi giờ / máy mà nội dung y nguyên thì không
            var edited = a.Get("rs1");
            edited.Rules[0].Value = 0.5;
            a.SaveBackup(edited, "MAY-A", T0.AddHours(1)); a.SaveToFolder(edited, null);
            var again = b.Get("rs1");
            Assert.Contains("vừa được sửa trên máy MAY-A", again.ReviewReason);
            Assert.Equal(0.5, again.Rules[0].Value);
            b.Approve(again);
            var same = a.Get("rs1");
            a.SaveBackup(same, "MAY-A", T0.AddHours(2)); a.SaveToFolder(same, null);
            Assert.Null(b.Get("rs1").ReviewReason);
        }

        [Fact]
        public void BrokenHugeOrDeletedSharedFileFallsBackToTheApprovedCopy()
        {
            string f = Dir("Hong");
            var a = Store("ha", f);
            var s = Set("rs1", "PCCC");
            a.SaveBackup(s, "MAY-A", T0); a.SaveToFolder(s, null);
            string data = ProjectRules.DataFile(Path.Combine(f, RuleExport.FolderName), "PCCC");
            File.WriteAllText(data, "{ hỏng");
            var got = a.Get("rs1");
            Assert.NotNull(got); Assert.Null(got.ReviewReason);            // bản đã duyệt trên máy
            File.WriteAllText(data, new string(' ', (int)ProjectRules.MaxFileBytes + 1));
            Assert.Null(a.Get("rs1").ReviewReason);
            File.Delete(data);
            Assert.Equal(1, a.Get("rs1").Rules.Count);
        }

        [Fact]
        public void NeverOverwritesFilesThatAreNotThisRuleSets()
        {
            string f = Dir("Ten");
            string rf = Path.Combine(f, RuleExport.FolderName);
            Directory.CreateDirectory(rf);
            File.WriteAllText(Path.Combine(rf, "PCCC.docx"), "file của người dùng");
            var store = Store("tn", f);
            var s = Set("rs1", "PCCC");
            store.SaveBackup(s, "M", T0);
            var res = store.SaveToFolder(s, null);
            Assert.Equal("PCCC (2)", res.BaseName);
            Assert.Equal("file của người dùng", File.ReadAllText(Path.Combine(rf, "PCCC.docx")));
            // lần sau: tên đó là của bộ này → ghi đè chính nó, không sinh (3)
            Assert.Equal("PCCC (2)", store.SaveToFolder(s, null).BaseName);
            // bộ khác cùng tên: không đè file của bộ rs1
            var other = Set("rs2", "PCCC");
            store.SaveBackup(other, "M", T0);
            Assert.Equal("PCCC (3)", store.SaveToFolder(other, null).BaseName);
            Assert.Equal("rs1", RuleSet.FromJson(JsonCodec.ParseObject(File.ReadAllText(ProjectRules.DataFile(rf, "PCCC (2)")))).Id);
        }
    }
}
