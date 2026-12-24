using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Gửi file vào khung chat: loại / dung lượng / số file, cách A hay B, tool attached_read, ô ngày tháng Excel.</summary>
    public class FileAttachmentsTests : IDisposable
    {
        private readonly string _dir;

        public FileAttachmentsTests()
        {
            _dir = Path.Combine(AppContext.BaseDirectory, "attach-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

        private string W(string name, string text) { string p = Path.Combine(_dir, name); File.WriteAllText(p, text, new UTF8Encoding(false)); return p; }

        private string MakeDocx(string name, params string[] paragraphs)
        {
            string p = Path.Combine(_dir, name);
            using (var z = ZipFile.Open(p, ZipArchiveMode.Create))
            {
                var e = z.CreateEntry("word/document.xml");
                using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false)))
                    w.Write("<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>" +
                            string.Concat(paragraphs.Select(t => "<w:p><w:r><w:t>" + t + "</w:t></w:r></w:p>")) + "</w:body></w:document>");
            }
            return p;
        }

        private const string Ns = "xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"";

        /// <summary>sheets: (tên, XML của &lt;sheetData&gt;…); styles: nội dung &lt;styleSheet&gt; (null = không có).</summary>
        private string MakeXlsx(string name, (string Name, string Rows)[] sheets, string styles = null, string extraSheetXml = "")
        {
            string p = Path.Combine(_dir, name);
            using (var z = ZipFile.Open(p, ZipArchiveMode.Create))
            {
                void E(string n, string body) { var e = z.CreateEntry(n); using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write(body); }
                E("xl/workbook.xml", "<workbook " + Ns + " xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>" +
                    string.Concat(sheets.Select((s, i) => $"<sheet name=\"{s.Name}\" sheetId=\"{i + 1}\" r:id=\"rId{i + 1}\"/>")) + "</sheets></workbook>");
                E("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    string.Concat(sheets.Select((s, i) => $"<Relationship Id=\"rId{i + 1}\" Target=\"worksheets/sheet{i + 1}.xml\"/>")) + "</Relationships>");
                for (int i = 0; i < sheets.Length; i++)
                    E($"xl/worksheets/sheet{i + 1}.xml", "<worksheet " + Ns + "><sheetData>" + sheets[i].Rows + "</sheetData>" + extraSheetXml + "</worksheet>");
                if (styles != null) E("xl/styles.xml", "<styleSheet " + Ns + ">" + styles + "</styleSheet>");
            }
            return p;
        }

        private string MakePdf(string name, params string[] pages)
        {
            var objs = new List<string>();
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
            var offs = new List<int>();
            for (int i = 0; i < objs.Count; i++) { offs.Add(sb.Length); sb.Append(i + 1).Append(" 0 obj\n").Append(objs[i]).Append("\nendobj\n"); }
            int x = sb.Length;
            sb.Append("xref\n0 ").Append(objs.Count + 1).Append("\n0000000000 65535 f \n");
            foreach (var o in offs) sb.Append(o.ToString("D10")).Append(" 00000 n \n");
            sb.Append("trailer<</Size ").Append(objs.Count + 1).Append("/Root 1 0 R>>\nstartxref\n").Append(x).Append("\n%%EOF");
            string p = Path.Combine(_dir, name);
            File.WriteAllBytes(p, Encoding.ASCII.GetBytes(sb.ToString()));
            return p;
        }

        // ------------------------------------------------------------ loại file

        [Theory]
        [InlineData("a.doc", ".docx")]
        [InlineData("a.xls", ".xlsx")]
        [InlineData("a.xlsb", ".xlsx")]
        [InlineData("a.ppt", ".pptx")]
        [InlineData("a.edb", ".e2k")]
        [InlineData("a.rvt", ".dwg")]
        public void OldOfficeFormats_RejectedWithHowToFix(string file, string fix)
        {
            string why = FileAttachments.RejectByExtension(file);
            Assert.NotNull(why);
            Assert.Contains(fix, why);
        }

        [Fact]
        public void UnknownExtension_ListsWhatIsSupported()
        {
            string why = FileAttachments.RejectByExtension("a.dwg");
            Assert.Contains(".dwg", why);
            Assert.Contains(".docx", why);
            Assert.Null(FileAttachments.RejectByExtension("A.DOCX"));
            Assert.Null(FileAttachments.RejectByExtension("a.md"));
        }

        [Fact]
        public void IsDocumentFile_CoversSupportedAndKnownUnsupported()
        {
            foreach (var e in new[] { "a.docx", "a.xlsx", "a.pdf", "a.csv", "a.txt", "a.md", "a.doc", "a.xls", "a.xlsm" })
                Assert.True(FileAttachments.IsDocumentFile(e), e);
            Assert.False(FileAttachments.IsDocumentFile("a.png"));
        }

        // ------------------------------------------------------------ Inspect

        [Fact]
        public void ShortText_IsInlineCandidate()
        {
            var f = FileAttachments.Inspect(W("ghi-chu.txt", "Cọc D800 tại trục A"), out var why);
            Assert.Null(why);
            Assert.Equal("text", f.Kind);
            Assert.Equal("Cọc D800 tại trục A", f.Text);
            Assert.True(f.InlineCandidate);
        }

        [Fact]
        public void LongText_IsToolOnly_NoTextKept()
        {
            var f = FileAttachments.Inspect(W("dai.txt", string.Join("\n", Enumerable.Range(0, 4000).Select(i => "Dòng số " + i + " của file dài"))), out var why);
            Assert.Null(why);
            Assert.False(f.InlineCandidate);
            Assert.Null(f.Text);
            FileAttachments.AssignModes(new[] { f });
            Assert.Equal(AttachedMode.Tool, f.Mode);
            Assert.Contains("CAD sẽ đọc từng phần", f.ChipLabel);
        }

        [Fact]
        public void FileOverLimit_RejectedWithSizeAndLimit()
        {
            string p = Path.Combine(_dir, "to.txt");
            File.WriteAllBytes(p, Enumerable.Repeat((byte)'a', 7_000_001).ToArray());
            Assert.Null(FileAttachments.Inspect(p, out var why));
            Assert.Contains("7 MB", why);
        }

        [Fact]
        public void HiddenAndSecretNamesAndMissingAndEmpty_Rejected()
        {
            Assert.Null(FileAttachments.Inspect(W(".env.txt", "KEY=1"), out var a));
            Assert.NotNull(a);
            Assert.Null(FileAttachments.Inspect(Path.Combine(_dir, "khong-co.txt"), out var b));
            Assert.Contains("không tìm thấy", b);
            Assert.Null(FileAttachments.Inspect(W("trong.txt", ""), out var c));
            Assert.Contains("trống", c);
            Assert.Null(FileAttachments.Inspect(W("a.exe", "x"), out var d));
            Assert.NotNull(d);
        }

        [Fact]
        public void Docx_Inline()
        {
            var f = FileAttachments.Inspect(MakeDocx("tm.docx", "Thuyết minh kết cấu", "Bê tông B25"), out var why);
            Assert.Null(why);
            Assert.Equal("docx", f.Kind);
            Assert.Contains("Bê tông B25", f.Text);
            Assert.Equal("", f.Detail);
        }

        [Fact]
        public void PdfWithText_PagesAndInline()
        {
            var f = FileAttachments.Inspect(MakePdf("t.pdf", "Trang mot A", "Trang hai B"), out var why);
            Assert.Null(why);
            Assert.Equal(2, f.Pages);
            Assert.Equal("2 trang", f.Detail);
            Assert.Contains("Trang hai B", f.Text);
            Assert.Contains("📄 t.pdf · 2 trang", f.ChipLabel);
        }

        [Fact]
        public void ScannedPdf_IsLookedAt_OrRejectedWhereItCannotBe()
        {
            var f = FileAttachments.Inspect(MakePdf("scan.pdf", "", "", ""), out var why);
            if (PdfRaster.Supported)   // việc 12: Windows 10 trở lên xem được từng trang
            {
                Assert.Null(why);
                Assert.Equal(3, f.Pages);
                Assert.False(f.InlineCandidate);
                Assert.Contains(f.Notes, n => n.Contains("look: true"));
                return;
            }
            Assert.Null(f);
            Assert.Contains("scan", why);
            Assert.Contains("ảnh", why);
        }

        [Fact]
        public void BrokenPdf_RejectedNotThrown()
        {
            Assert.Null(FileAttachments.Inspect(W("hong.pdf", "đây không phải PDF"), out var why));
            Assert.False(string.IsNullOrEmpty(why));
        }

        [Fact]
        public void Xlsx_MultiSheet_InlineWithSheetHeadersAndNames()
        {
            string rows1 = "<row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>Tên</t></is></c><c r=\"B1\"><v>300</v></c></row>";
            string rows2 = "<row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>C1</t></is></c><c r=\"B1\"><v>400</v></c></row>";
            var f = FileAttachments.Inspect(MakeXlsx("b.xlsx", new[] { ("Dầm", rows1), ("Cột", rows2) }), out var why);
            Assert.Null(why);
            Assert.Equal(new[] { "Dầm", "Cột" }, f.Sheets.ToArray());
            Assert.Equal("2 sheet", f.Detail);
            Assert.Contains("## Sheet: Dầm", f.Text);
            Assert.Contains("C1 | 400", f.Text);
        }

        // ------------------------------------------------------------ Excel: ngày tháng, ô gộp

        [Fact]
        public void Xlsx_DateCellsShowDates_NotSerialNumbers()
        {
            // style 1 = ngày dựng sẵn (numFmtId 14), style 2 = ngày tùy chỉnh (164), style 3 = số thường
            string styles = "<numFmts count=\"1\"><numFmt numFmtId=\"164\" formatCode=\"dd/mm/yyyy\"/></numFmts>" +
                            "<cellXfs count=\"4\"><xf numFmtId=\"0\"/><xf numFmtId=\"14\"/><xf numFmtId=\"164\"/><xf numFmtId=\"2\"/></cellXfs>";
            string rows = "<row r=\"1\"><c r=\"A1\" s=\"1\"><v>45000</v></c><c r=\"B1\" s=\"2\"><v>45001</v></c><c r=\"C1\" s=\"3\"><v>45000</v></c><c r=\"D1\"><v>45000</v></c></row>";
            string path = MakeXlsx("d.xlsx", new[] { ("S", rows) }, styles);
            var c = FolderReader.ReadFile(path);
            Assert.Contains("15/03/2023 | 16/03/2023 | 45000 | 45000", c.Text);
        }

        /// <summary>Gộp nhánh tìm kiếm (19/12): chỉ mục / cửa sổ Tìm dùng chung SheetRows, ô ngày cũng phải ra ngày thật.</summary>
        [Fact]
        public void Xlsx_SearchIndexRowsShowDates_NotSerialNumbers()
        {
            string styles = "<numFmts count=\"1\"><numFmt numFmtId=\"164\" formatCode=\"dd/mm/yyyy\"/></numFmts>" +
                            "<cellXfs count=\"4\"><xf numFmtId=\"0\"/><xf numFmtId=\"14\"/><xf numFmtId=\"164\"/><xf numFmtId=\"2\"/></cellXfs>";
            string rows = "<row r=\"3\"><c r=\"A3\" s=\"1\"><v>45000</v></c><c r=\"B3\" s=\"3\"><v>45000</v></c></row>";
            string path = MakeXlsx("idx.xlsx", new[] { ("Lich", rows) }, styles);
            var all = FolderReader.ReadXlsxRows(path, 100);
            Assert.Single(all);
            Assert.Equal("Lich", all[0].Item1);
            Assert.Equal(3, all[0].Item2);
            Assert.Equal("15/03/2023 | 45000", all[0].Item3);
        }

        [Fact]
        public void Xlsx_MergedCells_AreNotedAsLimit()
        {
            string rows = "<row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>Tiêu đề</t></is></c></row>";
            string path = MakeXlsx("m.xlsx", new[] { ("S", rows) }, null, "<mergeCells count=\"1\"><mergeCell ref=\"A1:C1\"/></mergeCells>");
            var c = FolderReader.ReadFile(path);
            Assert.Contains(c.Notes, n => n.Contains("ô gộp"));
        }

        [Theory]
        [InlineData("dd/mm/yyyy", true)]
        [InlineData("h:mm AM/PM", true)]
        [InlineData("[$-409]d-mmm-yy", true)]
        [InlineData("0.00", false)]
        [InlineData("#,##0\"đ\"", false)]   // chữ "đ" trong dấu nháy, không phải ngày
        [InlineData("\"Ngày\" 0", false)]
        [InlineData("[Red]0.0", false)]
        [InlineData("General", false)]
        public void IsDateFormat(string code, bool expected) => Assert.Equal(expected, FolderReader.IsDateFormat(code));

        [Fact]
        public void SerialToDate()
        {
            Assert.Equal("15/03/2023", FolderReader.SerialToDate("45000"));
            Assert.Equal("15/03/2023 12:00", FolderReader.SerialToDate("45000.5"));
            Assert.Equal("abc", FolderReader.SerialToDate("abc"));
            Assert.Equal("-5", FolderReader.SerialToDate("-5"));
            Assert.Equal("99999999", FolderReader.SerialToDate("99999999"));
        }

        // ------------------------------------------------------------ giới hạn mỗi tin

        [Fact]
        public void CheckMessage_TenFilesMax()
        {
            Assert.Null(FileAttachments.CheckMessage(9, 0, 0, 1000));
            Assert.Contains("10 file", FileAttachments.CheckMessage(10, 0, 0, 1000));
        }

        [Fact]
        public void CheckMessage_SharesTheFortyFiveMegabytesWithImages()
        {
            long img5mb = ImageLimits.Base64Chars(5_000_000);
            Assert.Null(FileAttachments.CheckMessage(3, 38_000_000, img5mb, 1_000_000));          // 44 MB: còn chỗ
            Assert.Contains("45 MB", FileAttachments.CheckMessage(3, 38_000_000, img5mb, 2_000_000)); // vượt 45 MB
            Assert.Contains("45 MB", FileAttachments.CheckMessage(0, 0, ImageLimits.MaxBase64CharsPerMessage, 1));
        }

        [Fact]
        public void MessageNotes_CountAndSizeOnly_NoTokens()
        {
            Assert.Null(FileAttachments.MessageNote(3, 1_000_000, 0));
            string full = FileAttachments.MessageNote(10, 1_000_000, 0);
            string heavy = FileAttachments.MessageNote(2, 42_000_000, 0);
            string both = FileAttachments.MessageNote(10, 42_000_000, 0);
            Assert.Contains("10 file", full);
            Assert.Contains("MB", heavy);
            Assert.Contains("10 file", both);
            foreach (var s in new[] { full, heavy, both }) Assert.DoesNotContain("token", s, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void FilesDoNotCountAsImagesForTheChatLimits()
        {
            // 10 file không làm đổi mốc ảnh của đoạn chat: ChatLevel / CheckChat chỉ nhận số ảnh
            Assert.Equal(ChatImageLevel.Ok, ImageLimits.ChatLevel(0));
            Assert.Null(ImageLimits.CheckChat(0, 1));
        }

        private static AttachedFile Short(string name, int chars) => new AttachedFile { Name = name, Kind = "text", Text = new string('a', chars) };

        [Fact]
        public void AssignModes_InlineUnderTheCap_RestGoesToTool()
        {
            var files = new[] { Short("1", 25_000), Short("2", 25_000), Short("3", 25_000), Short("4", 5_000) };
            int used = FileAttachments.AssignModes(files);
            Assert.Equal(new[] { AttachedMode.Inline, AttachedMode.Inline, AttachedMode.Tool, AttachedMode.Inline }, files.Select(f => f.Mode).ToArray());
            Assert.Equal(55_000, used);
            Assert.True(used <= FileAttachments.MaxInlineCharsPerMessage);
        }

        [Fact]
        public void AssignModes_RecomputedWhenAFileIsRemoved()
        {
            var a = Short("a", 40_000); var b = Short("b", 40_000);
            FileAttachments.AssignModes(new[] { a, b });
            Assert.Equal(AttachedMode.Tool, b.Mode);
            FileAttachments.AssignModes(new[] { b });
            Assert.Equal(AttachedMode.Inline, b.Mode);
        }

        [Fact]
        public void ToPayload_InlineHasText_ToolHasNoText_NeverThePath()
        {
            var inl = Short("a.txt", 10); inl.Path = @"C:\bi-mat\a.txt"; inl.Mode = AttachedMode.Inline;
            var tool = new AttachedFile { Name = "b.pdf", Path = @"C:\bi-mat\b.pdf", Kind = "pdf", Pages = 80, Bytes = 2048, Mode = AttachedMode.Tool };
            var pi = inl.ToPayload(); var pt = tool.ToPayload();
            Assert.Equal("inline", pi["mode"]); Assert.True(pi.ContainsKey("text"));
            Assert.Equal("tool", pt["mode"]); Assert.False(pt.ContainsKey("text"));
            Assert.Equal(80, pt["pages"]);
            Assert.DoesNotContain(pi.Values.Concat(pt.Values).OfType<string>(), v => v.Contains("bi-mat"));
        }

        [Fact]
        public void UniqueName()
        {
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "bang.xlsx", "bang (2).xlsx" };
            Assert.Equal("bang (3).xlsx", FileAttachments.UniqueName("bang.xlsx", taken.Contains));
            Assert.Equal("khac.xlsx", FileAttachments.UniqueName("khac.xlsx", taken.Contains));
        }

        // ------------------------------------------------------------ tool attached_read

        private static Params P(Dictionary<string, object> d) => new Params("attached_read", d);

        [Fact]
        public void AttachedRead_ReadsOnlyRegisteredNames_NotPaths()
        {
            string p = W("a.txt", "Nội dung A");
            W("bi-mat.txt", "KHÔNG ĐƯỢC ĐỌC");
            var reg = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["a.txt"] = p };
            var t = new AttachedFileTools(() => reg);
            var r = t.Run("attached_read", P(new Dictionary<string, object> { ["name"] = "a.txt" }));
            Assert.Equal("Nội dung A", r["text"]);
            Assert.Contains("DỮ LIỆU", (string)r["data_notice"]);
            foreach (var bad in new[] { "bi-mat.txt", Path.Combine(_dir, "bi-mat.txt"), @"..\bi-mat.txt", "../bi-mat.txt" })
                Assert.Throws<ToolException>(() => t.Run("attached_read", P(new Dictionary<string, object> { ["name"] = bad })));
        }

        [Fact]
        public void AttachedRead_NotDependentOnTheWorkFolderGate()
        {
            bool before = FolderGate.Enabled;
            string p = W("g.txt", "x");
            var t = new AttachedFileTools(() => new Dictionary<string, string> { ["g.txt"] = p });
            Assert.Equal("x", t.Run("attached_read", P(new Dictionary<string, object> { ["name"] = "g.txt" }))["text"]);
            Assert.Equal(before, FolderGate.Enabled);
        }

        [Fact]
        public void AttachedRead_LongFileInPartsSheetsAndPages()
        {
            string p = W("dai.txt", string.Join("\n", Enumerable.Range(0, 4000).Select(i => "Dòng số " + i + " của file dài")));
            var t = new AttachedFileTools(() => new Dictionary<string, string> { ["dai.txt"] = p });
            var r1 = t.Run("attached_read", P(new Dictionary<string, object> { ["name"] = "dai.txt" }));
            var r2 = t.Run("attached_read", P(new Dictionary<string, object> { ["name"] = "dai.txt", ["part"] = 2.0 }));
            Assert.True((int)r1["parts"] > 1);
            Assert.NotEqual(r1["text"], r2["text"]);
            string x = MakeXlsx("s.xlsx", new[] { ("A", "<row r=\"1\"><c r=\"A1\"><v>1</v></c></row>"), ("B", "<row r=\"1\"><c r=\"A1\"><v>2</v></c></row>") });
            var tx = new AttachedFileTools(() => new Dictionary<string, string> { ["s.xlsx"] = x });
            Assert.Equal("2\n", tx.Run("attached_read", P(new Dictionary<string, object> { ["name"] = "s.xlsx", ["sheet"] = "B" }))["text"]);
        }

        [Fact]
        public void AttachedRead_FileDeletedAfterAttach_SaysSo()
        {
            string p = W("xoa.txt", "x");
            var t = new AttachedFileTools(() => new Dictionary<string, string> { ["xoa.txt"] = p });
            File.Delete(p);
            var ex = Assert.Throws<ToolException>(() => t.Run("attached_read", P(new Dictionary<string, object> { ["name"] = "xoa.txt" })));
            Assert.Contains("xóa hoặc dời", ex.Message);
        }

        [Fact]
        public void AttachedRead_NoRegistry_AsksToAttachAgain()
        {
            var t = new AttachedFileTools(() => null);
            var ex = Assert.Throws<ToolException>(() => t.Run("attached_read", P(new Dictionary<string, object> { ["name"] = "a.txt" })));
            Assert.Contains("đính kèm lại", ex.Message);
        }

        [Fact]
        public void AttachedRead_CallsPerTurnLimited_NewTurnResets()
        {
            string p = W("n.txt", "x");
            var t = new AttachedFileTools(() => new Dictionary<string, string> { ["n.txt"] = p });
            var args = new Dictionary<string, object> { ["name"] = "n.txt" };
            for (int i = 0; i < FileAttachments.MaxReadsPerTurn; i++) t.Run("attached_read", P(args));
            Assert.Throws<ToolException>(() => t.Run("attached_read", P(args)));
            t.NewTurn();
            Assert.Equal("x", t.Run("attached_read", P(args))["text"]);
        }

        [Fact]
        public void IsAttachedTool()
        {
            Assert.True(AttachedFileTools.IsAttachedTool("attached_read"));
            Assert.False(AttachedFileTools.IsAttachedTool("folder_read"));
            Assert.False(FolderTools.IsFolderTool("attached_read"));
        }

        [Fact]
        public void ChatEntry_FileNamesSurviveSaveLoad_RegistryDoesNot()
        {
            var t = new ChatTranscript { DrawingKey = "k", DrawingName = "k.dwg" };
            t.Entries.Add(new ChatEntry { Role = "user", Text = "đọc", FileNames = new List<string> { "a.docx", "b.pdf" } });
            t.AttachedFiles["a.docx"] = @"C:\x\a.docx";
            var back = ChatTranscript.FromJson(t.ToJson());
            Assert.Equal(new[] { "a.docx", "b.pdf" }, back.Entries[0].FileNames.ToArray());
            Assert.Empty(back.AttachedFiles);
            Assert.Contains("a.docx", t.ToMarkdown());
        }
    }
}
