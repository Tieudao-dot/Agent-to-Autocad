using System;
using System.IO;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    public class SaveCheckTests : IDisposable
    {
        private readonly string _dir = Directory.CreateTempSubdirectory("cc-save").FullName;
        private string F(string n) { var p = Path.Combine(_dir, n); File.WriteAllText(p, "x"); return p; }

        public void Dispose()
        {
            foreach (var f in Directory.GetFiles(_dir)) File.SetAttributes(f, FileAttributes.Normal);
            Directory.Delete(_dir, true);
        }

        [Fact]
        public void Nothing_in_the_way()
        {
            Assert.Null(SaveCheck.Problem(F("a.dwg"), true));
            Assert.Null(SaveCheck.Problem(F("b.dwg"), false));
            Assert.Null(SaveCheck.Problem(Path.Combine(_dir, "new.dwg"), false));
        }

        [Fact]
        public void A_read_only_file_is_named_before_autocad_is_asked()
        {
            var f = F("ro.dwg");
            File.SetAttributes(f, FileAttributes.ReadOnly);
            Assert.Contains("Chỉ đọc", SaveCheck.Problem(f, true));
            Assert.Contains("Chỉ đọc", SaveCheck.Problem(f, false));
            Assert.Contains("chỉ đọc", SaveCheck.Problem(F("c.dwg"), true, openedReadOnly: true));
        }

        [Fact]
        public void A_file_held_by_another_program_a_missing_folder_and_a_short_path()
        {
            var f = F("held.dwg");
            using (new FileStream(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Assert.Contains("đang được mở", SaveCheck.Problem(f, false));
            Assert.Contains("không có thư mục", SaveCheck.Problem(Path.Combine(_dir, "khong", "a.dwg"), false));
            Assert.Contains("chưa đầy đủ", SaveCheck.Problem("a.dwg", false));
        }
    }
}
