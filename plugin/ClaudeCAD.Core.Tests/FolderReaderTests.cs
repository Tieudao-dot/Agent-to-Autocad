using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    [Collection("FolderGate")]
    public class FolderReaderTests : IDisposable
    {
        private readonly string _root;

        public FolderReaderTests()
        {
            _root = TestRoot("ccad-folder-");
            Directory.CreateDirectory(_root);
        }

        /// <summary>
        /// Thư mục thử cạnh file test, KHÔNG trong %TEMP%: trên Windows %TEMP% nằm trong %LOCALAPPDATA%, vùng bị chặn.
        /// </summary>
        public static string TestRoot(string prefix) =>
            Path.Combine(AppContext.BaseDirectory, "folder-tests", prefix + Guid.NewGuid().ToString("N"));

        [Fact]
        public void CheckRoot_RejectsTempUnderLocalAppData()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local) || !Directory.Exists(local)) return;
            string inside = Path.Combine(local, "ccad-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(inside);
            try { Assert.NotNull(FolderReader.CheckRoot(inside)); }
            finally { Directory.Delete(inside); }
        }

        public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

        private string W(string rel, string text)
        {
            string p = Path.Combine(_root, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, text, new UTF8Encoding(false));
            return p;
        }

        // ------------------------------------------------------------ cổng

        [Fact]
        public void Gate_DefaultsOff_AndRaisesChangedOnlyOnChange()
        {
            Assert.False(FolderGate.Enabled);
            int n = 0;
            Action h = () => n++;
            FolderGate.Changed += h;
            try
            {
                FolderGate.Set(false); Assert.Equal(0, n);
                FolderGate.Set(true); Assert.True(FolderGate.Enabled); Assert.Equal(1, n);
                FolderGate.Set(true); Assert.Equal(1, n);
                FolderGate.Set(false); Assert.False(FolderGate.Enabled); Assert.Equal(2, n);
            }
            finally { FolderGate.Changed -= h; FolderGate.Set(false); }
        }

        // ------------------------------------------------------------ thư mục được chọn

        [Fact]
        public void CheckRoot_AcceptsProjectFolder() => Assert.Null(FolderReader.CheckRoot(_root));

        [Fact]
        public void CheckRoot_RejectsDriveRoot_Missing_AndEmpty()
        {
            Assert.NotNull(FolderReader.CheckRoot(Path.GetPathRoot(_root)));
            Assert.NotNull(FolderReader.CheckRoot(Path.Combine(_root, "khong-co")));
            Assert.NotNull(FolderReader.CheckRoot(""));
            Assert.NotNull(FolderReader.CheckRoot(null));
        }

        [Fact]
        public void CheckRoot_RejectsExtraBlockedAndInsideIt()
        {
            string plug = Path.Combine(_root, "plugin"); Directory.CreateDirectory(Path.Combine(plug, "sub"));
            FolderReader.ExtraBlocked.Add(plug);
            try
            {
                Assert.NotNull(FolderReader.CheckRoot(plug));
                Assert.NotNull(FolderReader.CheckRoot(Path.Combine(plug, "sub")));
                // 19/12: thư mục CHỨA thư mục bị chặn cũng không chọn được (vd. C:\Users chứa thư mục người dùng)
                Assert.Contains("chứa thư mục", FolderReader.CheckRoot(_root));
                string sibling = Path.Combine(_root, "du-an"); Directory.CreateDirectory(sibling);
                Assert.Null(FolderReader.CheckRoot(sibling));
            }
            finally { FolderReader.ExtraBlocked.Remove(plug); }
        }

        // ------------------------------------------------------------ đường dẫn

        [Theory]
        [InlineData("../x.txt")]
        [InlineData("a/../../x.txt")]
        [InlineData("..\\x.txt")]
        [InlineData("/etc/passwd")]
        [InlineData("C:\\Windows\\win.ini")]
        [InlineData("\\\\server\\share\\a.txt")]
        public void Resolve_RejectsEscapes(string rel)
        {
            W("ok.txt", "x");
            Assert.Throws<FolderException>(() => FolderReader.Resolve(_root, rel));
        }

        [Fact]
        public void Resolve_AcceptsRelativeInside()
        {
            W("sub/ok.txt", "x");
            Assert.EndsWith("ok.txt", FolderReader.Resolve(_root, "sub/ok.txt"));
        }

        [Fact]
        public void Resolve_RejectsSymlinkOutside()
        {
            string outside = TestRoot("ccad-out-");
            Directory.CreateDirectory(outside);
            File.WriteAllText(Path.Combine(outside, "secret.txt"), "bí mật");
            try
            {
                Directory.CreateSymbolicLink(Path.Combine(_root, "lnk"), outside);
                File.CreateSymbolicLink(Path.Combine(_root, "f.txt"), Path.Combine(outside, "secret.txt"));
            }
            catch (Exception) { Directory.Delete(outside, true); return; } // máy không cho tạo symlink: bỏ qua
            try
            {
                Assert.Throws<FolderException>(() => FolderReader.Read(_root, "lnk/secret.txt"));
                Assert.Throws<FolderException>(() => FolderReader.Read(_root, "f.txt"));
                Assert.DoesNotContain(FolderReader.List(_root).Files, f => f.Path.StartsWith("lnk") || f.Path == "f.txt");
            }
            finally { Directory.Delete(outside, true); }
        }

        // ------------------------------------------------------------ danh sách

        [Theory]
        [InlineData(".env", true)]
        [InlineData(".env.local", true)]
        [InlineData("prod.env", true)]
        [InlineData("a.pem", true)]
        [InlineData("a.KEY", true)]
        [InlineData("cert.pfx", true)]
        [InlineData("id_rsa", true)]
        [InlineData("id_rsa.pub", true)]
        [InlineData(".hidden.txt", true)]
        [InlineData("~$Bao cao.docx", true)]
        [InlineData("bao-cao.docx", false)]
        [InlineData("environment.txt", false)]
        public void IsSkippedName_Cases(string name, bool skipped) => Assert.Equal(skipped, FolderReader.IsSkippedName(name));

        [Fact]
        public void List_SkipsSecretsHiddenAndSortsWithKinds()
        {
            W("b.txt", "b"); W("a.md", "a"); W(".env", "KEY=1"); W("k.pem", "x"); W("sub/c.csv", "1,2"); W(".git/config", "x"); W("sub/id_rsa", "x");
            var l = FolderReader.List(_root);
            Assert.Equal(new[] { "a.md", "b.txt", "sub/c.csv" }, l.Files.Select(f => f.Path).ToArray());
            Assert.Equal("text", l.Files[0].Kind);
            Assert.True(l.Skipped >= 4);
            Assert.False(l.Truncated);
        }

        [Fact]
        public void List_CapsFilesAndDepth()
        {
            for (int i = 0; i < FolderReader.MaxFiles + 20; i++) W("f" + i.ToString("D4") + ".txt", "x");
            var l = FolderReader.List(_root);
            Assert.Equal(FolderReader.MaxFiles, l.Files.Count);
            Assert.True(l.Truncated);
        }

        [Fact]
        public void List_DepthLimit()
        {
            // gốc = cấp 1, nên thư mục cấp MaxDepth nằm dưới MaxDepth - 1 tên
            string ok = string.Join("/", Enumerable.Range(1, FolderReader.MaxDepth - 1).Select(i => "c" + i));
            W(ok + "/ok.txt", "x");
            W(ok + "/e/deep.txt", "x");
            var l = FolderReader.List(_root);
            Assert.Contains(l.Files, f => f.Path == ok + "/ok.txt");
            Assert.DoesNotContain(l.Files, f => f.Path.EndsWith("deep.txt"));
            Assert.Contains(l.SkippedItems, s => s.Path == ok + "/e/" && s.Reason.Contains("cấp"));
            Assert.True(l.Truncated);
        }

        // ------------------------------------------------------------ đọc chữ

        [Fact]
        public void Read_Utf8Text() => Assert.Equal("Móng băng M1", Assert.IsType<FolderChunk>(Rd(W("a.txt", "Móng băng M1"))).Text);

        private FolderChunk Rd(string fullPath) => FolderReader.Read(_root, Path.GetFileName(fullPath));

        [Fact]
        public void Read_Windows1258AndBomAndUtf16()
        {
            const string vn = "Bê tông cốt thép";
            File.WriteAllBytes(Path.Combine(_root, "w.txt"), Encoding.GetEncoding(28591).GetBytes("caf\u00e9 \u00e0"));   // Latin-1 hợp lệ không phải UTF-8
            Assert.Contains("caf", FolderReader.Read(_root, "w.txt").Text);
            File.WriteAllBytes(Path.Combine(_root, "bom.txt"), new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes(vn)).ToArray());
            Assert.Equal(vn, FolderReader.Read(_root, "bom.txt").Text);
            File.WriteAllBytes(Path.Combine(_root, "u16.txt"), new byte[] { 0xFF, 0xFE }.Concat(Encoding.Unicode.GetBytes(vn)).ToArray());
            Assert.Equal(vn, FolderReader.Read(_root, "u16.txt").Text);
        }

        [Fact]
        public void Read_SplitsLongTextIntoParts()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < 3000; i++) sb.Append("Dòng số ").Append(i).Append(" có chữ để đủ dài\n");
            W("long.txt", sb.ToString());
            var p1 = FolderReader.Read(_root, "long.txt", 1);
            Assert.True(p1.Parts >= 2);
            Assert.True(p1.Text.Length <= FolderReader.ChunkChars);
            var all = string.Concat(Enumerable.Range(1, p1.Parts).Select(i => FolderReader.Read(_root, "long.txt", i).Text));
            Assert.Equal(sb.ToString(), all);
            Assert.Throws<FolderException>(() => FolderReader.Read(_root, "long.txt", p1.Parts + 1));
        }

        [Fact]
        public void Read_RefusesSecretsMissingTooBigAndUnknownTypes()
        {
            W(".env", "KEY=1"); W("a.pem", "x"); W("a.dwg", "x");
            Assert.Throws<FolderException>(() => FolderReader.Read(_root, ".env"));
            Assert.Throws<FolderException>(() => FolderReader.Read(_root, "a.pem"));
            Assert.Throws<FolderException>(() => FolderReader.Read(_root, "khong-co.txt"));
            Assert.Throws<FolderException>(() => FolderReader.Read(_root, "a.dwg"));
            using (var f = File.Create(Path.Combine(_root, "big.txt"))) f.SetLength(FolderReader.MaxFileBytes + 1);
            var ex = Assert.Throws<FolderException>(() => FolderReader.Read(_root, "big.txt"));
            Assert.Contains("20", ex.Message);
        }

        [Fact]
        public void Read_ImageGivesCheckedPathForTheEncoder()
        {
            File.WriteAllBytes(Path.Combine(_root, "p.png"), new byte[] { 1, 2, 3 });
            var c = FolderReader.Read(_root, "p.png");
            Assert.False(c.Unreadable);
            Assert.Equal("image", c.Kind);
            Assert.Equal(Path.Combine(_root, "p.png"), c.ImagePath);
            Assert.Equal("", c.Text);
            using (var f = File.Create(Path.Combine(_root, "big.jpg"))) f.SetLength(FolderReader.MaxFileBytes + 1);
            Assert.Throws<FolderException>(() => FolderReader.Read(_root, "big.jpg"));   // ảnh cũng giới hạn 20 MB
        }

        // ------------------------------------------------------------ docx / xlsx

        private string MakeDocx(string name, params string[] paragraphs)
        {
            string p = Path.Combine(_root, name);
            using (var z = ZipFile.Open(p, ZipArchiveMode.Create))
            {
                var e = z.CreateEntry("word/document.xml");
                using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false)))
                    w.Write("<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>" +
                            string.Concat(paragraphs.Select(t => "<w:p><w:r><w:t>" + t + "</w:t></w:r></w:p>")) + "</w:body></w:document>");
            }
            return p;
        }

        [Fact]
        public void Read_Docx()
        {
            MakeDocx("bc.docx", "Thuyết minh kết cấu", "Bê tông B25");
            var c = FolderReader.Read(_root, "bc.docx");
            Assert.Equal("docx", c.Kind);
            Assert.Contains("Thuyết minh kết cấu", c.Text);
            Assert.Contains("Bê tông B25", c.Text);
        }

        [Fact]
        public void Read_DocxLongerThanSkillLimitStillReads()
        {
            MakeDocx("dai.docx", Enumerable.Range(0, 3000).Select(i => "Đoạn văn số " + i + " khá dài để vượt giới hạn skill").ToArray());
            var c = FolderReader.Read(_root, "dai.docx");
            Assert.True(c.Parts >= 2);
            Assert.Contains("Đoạn văn số 0 ", c.Text);
        }

        [Fact]
        public void Read_BrokenDocxGivesMessage()
        {
            File.WriteAllText(Path.Combine(_root, "x.docx"), "không phải zip");
            Assert.Throws<FolderException>(() => FolderReader.Read(_root, "x.docx"));
        }

        private string MakeXlsx(string name)
        {
            string p = Path.Combine(_root, name);
            using (var z = ZipFile.Open(p, ZipArchiveMode.Create))
            {
                void E(string n, string body) { var e = z.CreateEntry(n); using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write(body); }
                E("xl/workbook.xml", "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>" +
                    "<sheet name=\"Dầm\" sheetId=\"1\" r:id=\"rId1\"/><sheet name=\"Cột\" sheetId=\"2\" r:id=\"rId2\"/></sheets></workbook>");
                E("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Id=\"rId1\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Target=\"worksheets/sheet2.xml\"/></Relationships>");
                E("xl/sharedStrings.xml", "<sst xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><si><t>Tên</t></si><si><t>D1</t></si><si><t>C1</t></si></sst>");
                E("xl/worksheets/sheet1.xml", "<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>" +
                    "<row r=\"1\"><c r=\"A1\" t=\"s\"><v>0</v></c><c r=\"C1\"><v>Dài</v></c></row><row r=\"2\"><c r=\"A2\" t=\"s\"><v>1</v></c><c r=\"B2\"><v>300</v></c></row></sheetData></worksheet>");
                E("xl/worksheets/sheet2.xml", "<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>" +
                    "<row r=\"1\"><c r=\"A1\" t=\"s\"><v>2</v></c><c r=\"B1\"><v>400</v></c></row></sheetData></worksheet>");
            }
            return p;
        }

        [Fact]
        public void Read_XlsxSheetsByNameAndNumber()
        {
            MakeXlsx("b.xlsx");
            var a = FolderReader.Read(_root, "b.xlsx");
            Assert.Equal(new[] { "Dầm", "Cột" }, a.Sheets.ToArray());
            Assert.Contains("Tên |  | Dài", a.Text);   // ô trống B1 giữ chỗ
            Assert.Contains("D1 | 300", a.Text);
            var b = FolderReader.Read(_root, "b.xlsx", 1, "Cột");
            Assert.Contains("C1 | 400", b.Text);
            Assert.Contains("C1 | 400", FolderReader.Read(_root, "b.xlsx", 1, "2").Text);
            var ex = Assert.Throws<FolderException>(() => FolderReader.Read(_root, "b.xlsx", 1, "Không có"));
            Assert.Contains("Dầm", ex.Message);
        }

        [Fact]
        public void Read_CsvKeepsTextAsIs()
        {
            W("t.csv", "x,y\n1,2\n");
            Assert.Equal("x,y\n1,2\n", FolderReader.Read(_root, "t.csv").Text);
        }

        // ------------------------------------------------------------ pdf

        /// <summary>PDF 1 trang mỗi chuỗi; chuỗi rỗng = trang không có chữ (giống bản scan).</summary>
        private string MakePdf(string name, params string[] pages)
        {
            var objs = new System.Collections.Generic.List<string>();
            int n = pages.Length;
            objs.Add("<</Type/Catalog/Pages 2 0 R>>");
            objs.Add("<</Type/Pages/Kids[" + string.Join(" ", Enumerable.Range(0, n).Select(i => (4 + i * 2) + " 0 R")) + "]/Count " + n + ">>");
            objs.Add("<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>");
            for (int i = 0; i < n; i++)
            {
                objs.Add("<</Type/Page/Parent 2 0 R/MediaBox[0 0 300 300]/Contents " + (5 + i * 2) + " 0 R/Resources<</Font<</F1 3 0 R>>>>>>");
                string s = pages[i].Length == 0 ? "0 0 10 10 re f" : "BT /F1 12 Tf 20 100 Td (" + pages[i] + ") Tj ET";
                objs.Add("<</Length " + s.Length + ">>\nstream\n" + s + "\nendstream");
            }
            var sb = new StringBuilder("%PDF-1.4\n");
            var offs = new System.Collections.Generic.List<int>();
            for (int i = 0; i < objs.Count; i++) { offs.Add(sb.Length); sb.Append(i + 1).Append(" 0 obj\n").Append(objs[i]).Append("\nendobj\n"); }
            int x = sb.Length;
            sb.Append("xref\n0 ").Append(objs.Count + 1).Append("\n0000000000 65535 f \n");
            foreach (var o in offs) sb.Append(o.ToString("D10")).Append(" 00000 n \n");
            sb.Append("trailer<</Size ").Append(objs.Count + 1).Append("/Root 1 0 R>>\nstartxref\n").Append(x).Append("\n%%EOF");
            string p = Path.Combine(_root, name);
            File.WriteAllBytes(p, Encoding.ASCII.GetBytes(sb.ToString()));
            return p;
        }

        [Fact]
        public void Read_PdfWithText_ByPage()
        {
            MakePdf("t.pdf", "Trang mot noi dung A", "Trang hai noi dung B");
            var c = FolderReader.Read(_root, "t.pdf");
            Assert.Equal(2, c.PageCount);
            Assert.False(c.Unreadable);
            Assert.Contains("Trang mot noi dung A", c.Text);
            Assert.Contains("Trang hai noi dung B", c.Text);
            var p2 = FolderReader.Read(_root, "t.pdf", 1, null, 2);
            Assert.DoesNotContain("noi dung A", p2.Text);
            Assert.Contains("noi dung B", p2.Text);
            Assert.Throws<FolderException>(() => FolderReader.Read(_root, "t.pdf", 1, null, 9));
        }

        [Fact]
        public void Read_ScannedPdfIsReportedNotInvented()
        {
            MakePdf("scan.pdf", "", "", "");
            var c = FolderReader.Read(_root, "scan.pdf");
            Assert.True(c.Unreadable);
            Assert.Contains("scan", c.Text);
            Assert.DoesNotContain("Trang", c.Text.Replace("từng trang", ""));
        }

        [Fact]
        public void Read_BrokenPdfGivesMessage()
        {
            File.WriteAllText(Path.Combine(_root, "x.pdf"), "không phải pdf");
            Assert.Throws<FolderException>(() => FolderReader.Read(_root, "x.pdf"));
        }

        // ------------------------------------------------------------ tìm chữ

        [Fact]
        public void Search_FindsAcrossFilesCaseInsensitive_AndSkipsSecrets()
        {
            W("a.txt", "Cọc khoan nhồi D800 tại trục A"); W("sub/b.md", "không liên quan"); W(".env", "COC=secret"); MakeDocx("c.docx", "Chi tiết CỌC D800");
            var hits = FolderReader.Search(_root, "cọc", out int searched);
            Assert.Equal(2, hits.Count);
            Assert.Contains(hits, h => h.Path == "a.txt" && h.Snippet.Contains("D800"));
            Assert.DoesNotContain(hits, h => h.Path.Contains(".env"));
            Assert.True(searched >= 3);
            Assert.Throws<FolderException>(() => FolderReader.Search(_root, "a", out _));
        }

        // ------------------------------------------------------------ chỉ đọc

        [Fact]
        public void Reading_DoesNotChangeAnyFile()
        {
            W("a.txt", "A"); MakeDocx("b.docx", "x"); MakeXlsx("c.xlsx"); MakePdf("d.pdf", "chu");
            var before = Snapshot();
            FolderReader.List(_root);
            foreach (var f in FolderReader.List(_root).Files) FolderReader.Read(_root, f.Path);
            FolderReader.Search(_root, "chu", out _);
            Assert.Equal(before, Snapshot());
        }

        private string Snapshot() => string.Join("|", Directory.GetFiles(_root, "*", SearchOption.AllDirectories).OrderBy(x => x)
            .Select(f => f + ":" + new FileInfo(f).Length + ":" + File.GetLastWriteTimeUtc(f).Ticks));
    }
}
