using System;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-3: thư mục "Quy tắc ClaudeCAD" — xuất .md / .docx / .pdf, tên file an toàn, báo trùng tên, chỉ xóa file của mình.</summary>
    public class RuleExportTests
    {
        private static readonly DateTime When = new DateTime(2026, 12, 21, 14, 30, 0);

        private static RuleSet Sample(string name = "PCCC tầng hầm")
        {
            var s = new RuleSet { Id = "rs1", Name = name };
            var r1 = new Rule { Object = "cửa thoát nạn", Param = "chiều rộng", Op = ">=", Value = 0.8, Unit = "m", Source = "QCVN06.pdf · Điều 3.2.9", SourceText = "Chiều rộng thông thủy của cửa ra thoát nạn không nhỏ hơn 0,8 m" };
            r1.Layers.Add("A-DOOR");
            s.Rules.Add(r1);
            s.Rules.Add(new Rule { Object = "hành lang", Param = "chiều rộng", Op = "between", Value = 1.4, Value2 = 2.4, Unit = "m", Kind = "note", Enabled = false });
            return s;
        }

        private static string TempRoot()
        {
            string d = Path.Combine(AppContext.BaseDirectory, "rule-export-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(d);
            return d;
        }

        [Theory]
        [InlineData("PCCC tầng hầm", "PCCC tầng hầm")]
        [InlineData("A/B: C*?", "A B C")]
        [InlineData("  tên. ", "tên")]
        [InlineData("CON", "_CON")]
        [InlineData("com1.quy", "_com1.quy")]
        [InlineData("", "Bo quy tac")]
        public void BaseNameIsSafeOnWindows(string name, string expected)
        {
            Assert.Equal(expected, RuleExport.BaseName(name));
            Assert.True(RuleExport.IsSafeBaseName(RuleExport.BaseName(name)));
        }

        [Fact]
        public void UnsafeStoredNamesAreRefused()
        {
            Assert.False(RuleExport.IsSafeBaseName("..\\..\\Windows\\x"));
            Assert.False(RuleExport.IsSafeBaseName("a/b"));
            Assert.False(RuleExport.IsSafeBaseName(""));
            Assert.Null(RuleSet.FromJson(JsonCodec.ParseObject("{\"id\":\"rs1\",\"name\":\"x\",\"export_name\":\"..\\\\x\"}")).ExportName);
            Assert.Equal("PCCC", RuleSet.FromJson(JsonCodec.ParseObject("{\"id\":\"rs1\",\"name\":\"x\",\"export_name\":\"PCCC\"}")).ExportName);
        }

        [Fact]
        public void DuplicateNamesIgnoreCaseAccentsAndForbiddenCharacters()
        {
            var sets = new[] { new RuleSet { Id = "a", Name = "PCCC tầng hầm" }, new RuleSet { Id = "b", Name = "Kết cấu: móng" } };
            Assert.Equal("a", RuleExport.DuplicateOf(sets, "new", "pccc TANG HAM")?.Id);
            Assert.Equal("b", RuleExport.DuplicateOf(sets, "new", "Kết cấu móng")?.Id);          // cùng tên file
            Assert.Null(RuleExport.DuplicateOf(sets, "a", "PCCC tầng hầm"));                      // chính nó
            Assert.Null(RuleExport.DuplicateOf(sets, "new", "PCCC tầng 1"));
            Assert.Contains("\"PCCC tầng hầm\"", RuleExport.DuplicateMessage(sets[0]));
        }

        [Fact]
        public void MarkdownHasEveryRuleAndTheViewNote()
        {
            string md = RuleExport.ToMarkdown(Sample(), "Chung cư A", When);
            Assert.StartsWith("# PCCC tầng hầm", md);
            Assert.Contains("Dự án: Chung cư A · 2 quy tắc · cập nhật 14:30 21/12/2026", md);
            Assert.Contains("| 1 | cửa thoát nạn | chiều rộng | ≥ 0,8 m | A-DOOR | đo được | QCVN06.pdf · Điều 3.2.9 |", md);
            Assert.Contains("| 2 (tắt) | hành lang | chiều rộng | từ 1,4 đến 2,4 m |  | ghi chú |", md);
            Assert.Contains(RuleExport.ViewNote, md);
        }

        [Fact]
        public void DocxReadsBackWithTheFolderReader()
        {
            string root = TempRoot();
            try
            {
                string f = Path.Combine(root, "x.docx");
                File.WriteAllBytes(f, RuleExport.ToDocx(Sample(), "Chung cư A & <B>", When));
                string text = FolderReader.ReadFile(f).Text;
                Assert.Contains("PCCC tầng hầm", text);
                Assert.Contains("cửa thoát nạn", text);
                Assert.Contains("≥ 0,8 m", text);
                Assert.Contains("Chung cư A & <B>", text);
                Assert.Contains("Chiều rộng thông thủy của cửa ra thoát nạn", text);
            }
            finally { Directory.Delete(root, true); }
        }

        [Fact]
        public void PdfKeepsVietnameseText()
        {
            var font = RuleExport.FindFont();
            Assert.NotNull(font);   // CI Windows: Arial; Linux: DejaVu Sans
            var pdf = RuleExport.ToPdf(Sample(), "Chung cư A", When, font);
            using (var doc = UglyToad.PdfPig.PdfDocument.Open(pdf))
            {
                string text = string.Join(" ", doc.GetPages().Select(p => string.Join(" ", p.GetWords().Select(w => w.Text))));
                Assert.Contains("PCCC", text);
                Assert.Contains("tầng", text);
                Assert.Contains("thoát", text);
                Assert.Contains("A-DOOR", text);
            }
            Assert.Null(RuleExport.ToPdf(Sample(), "x", When, null));
        }

        [Fact]
        public void PdfWrapsLongLinesAndAddsPages()
        {
            var s = new RuleSet { Id = "rs1", Name = "Dài" };
            for (int i = 0; i < 60; i++)
                s.Rules.Add(new Rule { Object = "đối tượng " + i, Param = "chiều rộng", Value = 1, SourceText = string.Join(" ", Enumerable.Repeat("chữ nguồn rất dài", 40)) });
            var pdf = RuleExport.ToPdf(s, "Dự án", When, RuleExport.FindFont());
            using (var doc = UglyToad.PdfPig.PdfDocument.Open(pdf))
            {
                Assert.True(doc.NumberOfPages > 3);
                foreach (var p in doc.GetPages())
                    Assert.All(p.Letters, l => Assert.True(l.GlyphRectangle.Right <= p.Width + 1, "chữ tràn mép phải"));
            }
        }

        [Fact]
        public void WriteCreatesThreeFilesAndARenameRemovesOnlyTheOldOnes()
        {
            string root = TempRoot();
            try
            {
                string folder = Path.Combine(root, RuleExport.FolderName);
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "ghi-chu-cua-cau.docx"), "không được đụng");
                File.WriteAllText(Path.Combine(folder, "PCCC tầng hầm.txt"), "không được đụng");
                var set = Sample();
                var r1 = RuleExport.Write(folder, set, "Chung cư A", When, RuleExport.FindFont());
                Assert.Null(r1.Note);
                Assert.Equal(3, r1.Written.Count);
                foreach (var ext in RuleExport.Extensions) Assert.True(File.Exists(Path.Combine(folder, "PCCC tầng hầm" + ext)));

                set.ExportName = r1.BaseName;
                set.Name = "PCCC tầng hầm (sửa)";
                var r2 = RuleExport.Write(folder, set, "Chung cư A", When, RuleExport.FindFont());
                Assert.Equal(3, r2.Removed.Count);
                foreach (var ext in RuleExport.Extensions) Assert.False(File.Exists(Path.Combine(folder, "PCCC tầng hầm" + ext)));
                Assert.True(File.Exists(Path.Combine(folder, "PCCC tầng hầm (sửa).pdf")));
                Assert.True(File.Exists(Path.Combine(folder, "ghi-chu-cua-cau.docx")));
                Assert.True(File.Exists(Path.Combine(folder, "PCCC tầng hầm.txt")));
                Assert.Equal(Path.Combine(folder, "PCCC tầng hầm (sửa).docx"), RuleExport.FileOf(folder, "PCCC tầng hầm (sửa)", ".docx"));
                Assert.Null(RuleExport.FileOf(folder, "PCCC tầng hầm (sửa)", ".exe"));
            }
            finally { Directory.Delete(root, true); }
        }

        [Fact]
        public void WriteWithoutFontStillWritesMarkdownAndDocx()
        {
            string root = TempRoot();
            try
            {
                string folder = Path.Combine(root, RuleExport.FolderName);
                var r = RuleExport.Write(folder, Sample(), "A", When, null);
                Assert.Equal(2, r.Written.Count);
                Assert.Contains("PDF", r.Note);
            }
            finally { Directory.Delete(root, true); }
        }

        [Fact]
        public void WriteAndDeleteRefuseAnyOtherFolder()
        {
            string root = TempRoot();
            try
            {
                Assert.Throws<ArgumentException>(() => RuleExport.Write(root, Sample(), "A", When, null));
                File.WriteAllText(Path.Combine(root, "PCCC.md"), "x");
                Assert.Empty(RuleExport.Delete(root, "PCCC"));
                Assert.True(File.Exists(Path.Combine(root, "PCCC.md")));
            }
            finally { Directory.Delete(root, true); }
        }

        [Fact]
        public void TheRulesFolderIsNeverListedOrRead()
        {
            Assert.True(FolderReader.IsSkippedName("Quy tắc ClaudeCAD"));
            Assert.True(FolderReader.IsSkippedName("quy tac claudecad"));
            Assert.False(FolderReader.IsSkippedName("Quy tắc PCCC"));
            Assert.Equal(Path.Combine(@"D:\Du an", RuleExport.FolderName), RuleExport.FolderOf(new WorkProject { Id = "p", Name = "A", Folders = { @"D:\Du an", @"E:\Khac" } }));
            Assert.Null(RuleExport.FolderOf(new WorkProject { Id = "p", Name = "A" }));
        }

        [Fact]
        public void ProjectRemembersTheFolderAnswer()
        {
            var p = new WorkProject { Id = "p1", Name = "A", RulesFolderOk = true };
            Assert.True(WorkProject.FromJson(JsonCodec.ParseObject(JsonCodec.Serialize(p.ToJson()))).RulesFolderOk);
            p.RulesFolderOk = null;
            Assert.Null(WorkProject.FromJson(JsonCodec.ParseObject(JsonCodec.Serialize(p.ToJson()))).RulesFolderOk);
        }
    }
}
