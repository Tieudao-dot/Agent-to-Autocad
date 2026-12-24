using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    public class SharedNotesTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "ccad-notes-" + Guid.NewGuid().ToString("N"));
        private string Folder => Path.Combine(_root, "du-an", RuleExport.FolderName);
        private SharedNotes On(string machine) => new SharedNotes(Folder, Path.Combine(_root, machine));
        private static readonly DateTime T = new DateTime(2026, 12, 24, 3, 0, 0, DateTimeKind.Utc);
        public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

        [Fact]
        public void Approved_NoteIsReadByTheNextTurnOfAnyFile()
        {
            Assert.Null(SharedNotes.ForPrompt(On("A").All()));
            On("A").Add(new[] { "Lưới trục 6×4" }, "KetCau.dwg · luồng 1", "A", T);
            string sent = SharedNotes.ForPrompt(On("A").All());   // file khác, cùng máy
            Assert.StartsWith("- Lưới trục 6×4 (KetCau.dwg · luồng 1, ", sent);
        }

        [Fact]
        public void AnotherMachine_ReviewsBeforeUse_AndAgainWhenChanged()
        {
            On("A").Add(new[] { "Cao độ sàn +3.600" }, "a.dwg", "A", T);
            var b = On("B");
            Assert.True(b.All().Single().Review);
            Assert.Null(SharedNotes.ForPrompt(b.All()));
            b.Approve(b.All());
            Assert.Contains("+3.600", SharedNotes.ForPrompt(b.All()));
            var n = On("A").All().Single();
            Assert.True(On("A").Edit(n.Id, n.Text, "Cao độ sàn +3.900", "a.dwg", "A", T));
            Assert.True(b.All().Single().Review);
            Assert.False(On("A").All().Single().Review);
        }

        [Fact]
        public void AWriteOnOneMachine_DoesNotApproveOrLoseTheOthers()
        {
            On("A").Add(new[] { "Tỉ lệ 1/100" }, "a.dwg", "A", T);
            On("B").Add(new[] { "Layer tường A-WALL" }, "b.dwg", "B", T);
            Assert.Equal(new[] { ("Tỉ lệ 1/100", true), ("Layer tường A-WALL", false) }, On("B").All().Select(n => (n.Text, n.Review)));
            Assert.Equal(new[] { ("Tỉ lệ 1/100", false), ("Layer tường A-WALL", true) }, On("A").All().Select(n => (n.Text, n.Review)));
        }

        [Fact]
        public void EditOrRemove_OfARowChangedElsewhere_IsRefused()
        {
            var a = On("A");
            a.Add(new[] { "Bước cột 4000" }, "", "A", T);
            var opened = a.All().Single();
            Assert.True(a.Edit(opened.Id, opened.Text, "Bước cột 4500", "", "A", T));
            Assert.False(a.Edit(opened.Id, opened.Text, "Bước cột 5000", "", "A", T));
            Assert.False(a.Remove(opened.Id, opened.Text));
            Assert.Equal("Bước cột 4500", a.All().Single().Text);
            Assert.True(a.Remove(opened.Id, "Bước cột 4500"));
            Assert.Empty(a.All());
        }

        [Fact]
        public void SameNoteTwice_IsKeptOnce_AndTextIsCleaned()
        {
            var a = On("A");
            Assert.Single(a.Add(new[] { "  Lưới   trục\n6×4 ", "LƯỚI TRỤC 6×4", " " }, "", "A", T));
            Assert.Equal("Lưới trục 6×4", a.All().Single().Text);
            a.Add(new[] { new string('x', 1000) }, "", "A", T);
            Assert.Equal(SharedNotes.MaxText, a.All()[1].Text.Length);
        }

        [Fact]
        public void ManyWritersAtOnce_LoseNothing()
        {
            Parallel.For(0, 12, i => On("A").Add(new[] { "dòng số " + i }, "", "A", T));
            Assert.Equal(12, On("A").All().Count);
            Assert.False(File.Exists(On("A").FilePath + ".lock"));
        }

        [Fact]
        public void ABrokenFile_IsNotOverwritten()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(On("A").FilePath, "{ hỏng");
            Assert.ThrowsAny<Exception>(() => On("A").Add(new[] { "x1" }, "", "A", T));
            Assert.Equal("{ hỏng", File.ReadAllText(On("A").FilePath));
        }

        [Fact]
        public void TooLongForOneMessage_KeepsTheNewest()
        {
            var many = Enumerable.Range(0, 60).Select(i => new SharedNote { Text = i + " " + new string('x', 200), At = T }).ToList();
            string s = SharedNotes.ForPrompt(many);
            Assert.True(s.Length <= SharedNotes.MaxPrompt + 60);
            Assert.Contains("- 59 ", s);
            Assert.DoesNotContain("- 0 ", s);
        }

        [Fact]
        public void ProjectWithoutAFolder_KeepsNotesOnThisMachine()
        {
            var n = new SharedNotes(null, Path.Combine(_root, "A"));
            n.Add(new[] { "abc" }, "", "A", T);
            Assert.Equal("abc", n.All().Single().Text);
        }
    }
}
