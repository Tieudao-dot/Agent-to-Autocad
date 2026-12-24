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
    /// <summary>FB-7 đợt 1: các đuôi file mới (docs/nghien-cuu-duoi-file-xay-dung.md).</summary>
    public class DocFormatsTests : IDisposable
    {
        private readonly string _dir = FolderReaderTests.TestRoot("ccad-fmt-");
        public DocFormatsTests() { Directory.CreateDirectory(_dir); }
        public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

        private string B(string name, byte[] b) { string p = Path.Combine(_dir, name); File.WriteAllBytes(p, b); return p; }
        private string W(string name, string t) => B(name, new UTF8Encoding(false).GetBytes(t));
        private string Zip(string name, params (string Name, string Body)[] parts)
        {
            string p = Path.Combine(_dir, name);
            using (var z = ZipFile.Open(p, ZipArchiveMode.Create))
                foreach (var x in parts)
                    using (var w = new StreamWriter(z.CreateEntry(x.Name).Open(), new UTF8Encoding(false))) w.Write(x.Body);
            return p;
        }

        private const string RelType = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private const string PkgNs = "xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"";
        private const string SlideNs = "xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:r=\"" + RelType + "\"";

        private string MakeXlsm(string name) => Zip(name,
            ("xl/workbook.xml", "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"" + RelType + "\"><sheets><sheet name=\"Dự toán\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>"),
            ("xl/_rels/workbook.xml.rels", "<Relationships " + PkgNs + "><Relationship Id=\"rId1\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Target=\"vbaProject.bin\"/></Relationships>"),
            ("xl/vbaProject.bin", "Sub Auto_Open()"),
            ("xl/worksheets/sheet1.xml", "<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData><row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>Bê tông móng</t></is></c><c r=\"B1\"><v>12.5</v></c></row></sheetData></worksheet>"));

        private static string Sp(string type, string text) =>
            "<p:sp><p:nvSpPr><p:cNvPr id=\"1\" name=\"x\"/><p:cNvSpPr/><p:nvPr>" + (type == null ? "" : "<p:ph type=\"" + type + "\"/>") + "</p:nvPr></p:nvSpPr><p:txBody>" +
            string.Concat(text.Split('\n').Select(t => "<a:p><a:r><a:t>" + t + "</a:t></a:r></a:p>")) + "</p:txBody></p:sp>";

        private string MakePptx(string name) => Zip(name,
            // thứ tự trình chiếu (rId2 trước) khác thứ tự tên file
            ("ppt/presentation.xml", "<p:presentation " + SlideNs + "><p:sldIdLst><p:sldId id=\"256\" r:id=\"rId2\"/><p:sldId id=\"257\" r:id=\"rId1\"/></p:sldIdLst></p:presentation>"),
            ("ppt/_rels/presentation.xml.rels", "<Relationships " + PkgNs + "><Relationship Id=\"rId1\" Type=\"" + RelType + "/slide\" Target=\"slides/slide1.xml\"/><Relationship Id=\"rId2\" Type=\"" + RelType + "/slide\" Target=\"slides/slide2.xml\"/></Relationships>"),
            ("ppt/slides/slide1.xml", "<p:sld " + SlideNs + " show=\"0\"><p:cSld><p:spTree>" + Sp(null, "Ý một\nÝ hai") + Sp("sldNum", "2") + "<p:pic/>" +
                "<p:graphicFrame><a:graphic><a:graphicData><a:tbl><a:tr><a:tc><a:txBody><a:p><a:r><a:t>Tầng</a:t></a:r></a:p></a:txBody></a:tc><a:tc><a:txBody><a:p><a:r><a:t>Cao</a:t></a:r></a:p></a:txBody></a:tc></a:tr></a:tbl></a:graphicData></a:graphic></p:graphicFrame></p:spTree></p:cSld></p:sld>"),
            ("ppt/slides/slide2.xml", "<p:sld " + SlideNs + "><p:cSld><p:spTree>" + Sp("title", "Phương án kết cấu") + Sp("body", "Cột 400x400") + "</p:spTree></p:cSld></p:sld>"),
            ("ppt/slides/_rels/slide2.xml.rels", "<Relationships " + PkgNs + "><Relationship Id=\"rId1\" Type=\"" + RelType + "/notesSlide\" Target=\"../notesSlides/notesSlide1.xml\"/></Relationships>"),
            ("ppt/notesSlides/notesSlide1.xml", "<p:notes " + SlideNs + "><p:cSld><p:spTree>" + Sp("body", "Nhớ hỏi chủ đầu tư") + "</p:spTree></p:cSld></p:notes>"));

        // ------------------------------------------------------------ bảng đuôi

        [Theory]
        [InlineData("a.XLSM", "xlsx")] [InlineData("a.xltx", "xlsx")] [InlineData("a.docm", "docx")] [InlineData("a.dotx", "docx")]
        [InlineData("a.pptx", "pptx")] [InlineData("a.rtf", "rtf")] [InlineData("a.htm", "html")] [InlineData("a.dwt", "cad")] [InlineData("a.dws", "cad")]
        [InlineData("a.e2k", "data")] [InlineData("a.$2k", "data")] [InlineData("a.std", "data")] [InlineData("a.xml", "data")]
        [InlineData("a.txt", "text")] [InlineData("a.png", "image")] [InlineData("a.edb", "other")] [InlineData("khong-duoi", "other")]
        public void KindOf_Table(string name, string kind) => Assert.Equal(kind, FolderReader.KindOf(name));

        [Fact]
        public void Advice_OnlyForUnreadable_AndFilterCoversReadable()
        {
            foreach (var x in new[] { "a.rvt", "a.edb", "a.sdb", "a.doc", "a.xls", "a.mpp", "a.zip", "a.dgn" })
            {
                Assert.NotNull(DocFormats.Advice(x));
                Assert.Equal("other", DocFormats.KindOf(x));
            }
            Assert.Null(DocFormats.Advice("a.xlsm"));
            // hộp chọn file: mọi đuôi liệt kê (trừ *.*) đều đính kèm được; số phần tử của bộ lọc phải chẵn, không thì hộp chọn file ném lỗi
            var f = DocFormats.DialogFilter.Split('|');
            Assert.Equal(0, f.Length % 2);
            foreach (var e in f.Where((_, i) => i % 2 == 1).SelectMany(x => x.Split(';')).Where(x => x != "*.*"))
                Assert.Null(FileAttachments.RejectByExtension("a" + e.Substring(1)));
            Assert.Contains("*.xlsm", DocFormats.DialogFilter);
        }

        [Fact]
        public void Unreadable_SaysHowToExport()
        {
            var ex = Assert.Throws<FolderException>(() => FolderReader.ReadFile(W("mo-hinh.edb", "x")));
            Assert.Contains(".e2k", ex.Message);
        }

        // ------------------------------------------------------------ Office

        [Fact]
        public void Xlsm_ReadsCells_NeverTheMacro()
        {
            var c = FolderReader.ReadFile(MakeXlsm("du-toan.xlsm"));
            Assert.Equal("Bê tông móng | 12.5\n", c.Text);
            Assert.Equal(new[] { "Dự toán" }, c.Sheets);
            var f = FileAttachments.Inspect(Path.Combine(_dir, "du-toan.xlsm"), out var why);
            Assert.Null(why);
            Assert.DoesNotContain("Auto_Open", f.Text);
        }

        [Fact]
        public void Docm_ReadsLikeDocx()
        {
            string p = Zip("tm.docm", ("word/document.xml", "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body><w:p><w:r><w:t>Thuyết minh</w:t></w:r></w:p></w:body></w:document>"));
            Assert.Contains("Thuyết minh", FolderReader.ReadFile(p).Text);
        }

        [Theory]
        [InlineData("mk.xlsm")] [InlineData("mk.docx")] [InlineData("mk.pptx")]
        public void PasswordOrOldFormat_SaidClearly(string name)
        {
            string p = B(name, new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0 });
            Assert.Contains("mật khẩu", Assert.Throws<FolderException>(() => FolderReader.ReadFile(p)).Message);
            Assert.Null(FileAttachments.Inspect(p, out var why));
            Assert.Contains("mật khẩu", why);
            Assert.DoesNotContain("PDF", why);
        }

        [Fact]
        public void Pptx_ShowOrder_Title_Table_Notes_Hidden()
        {
            var c = FolderReader.ReadFile(MakePptx("bao-cao.pptx"));
            Assert.Equal("## Slide 1: Phương án kết cấu\nCột 400x400\nGhi chú người nói: Nhớ hỏi chủ đầu tư\n\n## Slide 2 (đang ẩn)\nÝ một\nÝ hai\nTầng | Cao\n\n", c.Text);
            Assert.Contains(c.Notes, n => n.Contains("2 slide"));
            Assert.Contains(c.Notes, n => n.Contains("1 ảnh"));
        }

        [Fact]
        public void Pptx_Broken_IsReported()
        {
            Assert.Contains("PowerPoint", Assert.Throws<FolderException>(() => FolderReader.ReadFile(W("hong.pptx", "abc"))).Message);
            Assert.Contains("PowerPoint", Assert.Throws<FolderException>(() => FolderReader.ReadFile(Zip("rong.pptx", ("a.txt", "x")))).Message);
        }

        // ------------------------------------------------------------ rtf

        private string Rtf(string body) => FolderReader.ReadFile(B(Guid.NewGuid().ToString("N") + ".rtf", Encoding.GetEncoding(28591).GetBytes(body))).Text;

        [Fact]
        public void Rtf_UnicodeFallbackSkipped_AndDestinationsDropped()
        {
            string t = Rtf(@"{\rtf1\ansi\ansicpg1252\deff0{\fonttbl{\f0\fnil Arial;}}{\colortbl;\red0\green0\blue0;}{\info{\title Bi mat}}{\*\generator Word;}" +
                           @"\uc1 B\u234?t\u244?ng \b m\u225\'e1c\b0  M250\par{\header Dau trang}D\'e7ng 2 \{a\} \v an\v0\par}");
            Assert.Equal("Bêtông mác M250\nDçng 2 {a}\n", t);
        }

        [Fact]
        public void Rtf_VietnameseFontCharset_AndTable()
        {
            // charset 163 → 1258: "a" + dấu huyền tổ hợp (CC) → "à"; "\'fd" = ư? dùng ê (EA) và ơ (F5)
            string t = Rtf(@"{\rtf1\ansi\ansicpg1252{\fonttbl{\f0 Arial;}{\f1\fcharset163 Times;}}\f1 nh\'e0 a\'cc t\'ea\cell c\'f5\cell\row\f0 x\'f5\par}");
            Assert.Equal("nhà à tê | cơ\nxõ\n", t);
        }

        [Fact]
        public void Rtf_BinaryPictureSkipped_CountedOnce()
        {
            var notes = new List<string>();
            string p = B("anh.rtf", Encoding.GetEncoding(28591).GetBytes(@"{\rtf1 A{\*\shppict{\pict\bin5 }}}}}}}{\nonshppict{\pict 0102}}B\par}"));
            Assert.Equal("AB\n", RtfText.Read(p, notes));
            Assert.Contains("1 ảnh", Assert.Single(notes));
        }

        [Fact]
        public void Rtf_NotRtf_Or_Truncated()
        {
            Assert.Throws<FolderException>(() => FolderReader.ReadFile(W("gia.rtf", "xin chào")));
            Assert.Equal("abc\n", Rtf(@"{\rtf1 abc\"));
        }

        // ------------------------------------------------------------ html

        [Fact]
        public void Html_HeadingsTablesLists_NoScript()
        {
            string t = HtmlText.Convert("<html><head><title>QCVN</title><style>p{a>b}</style><script>if (a<b) x('</p>');</script></head><body><!-- <p>ẩn</p> -->" +
                "<h2>Điều 5.  Lối\n ra</h2><p title=\"a>b\">Rộng &ge; 1,2&nbsp;m &amp; 1 < 2</p><ul><li>một<li>hai</ul>" +
                "<table><tr><th>Tầng </th><th><p>Cao</p></th></tr><tr><td>1</td><td></td><td>3,6</td></tr></table>Hết</body></html>");
            Assert.Equal("QCVN\n## Điều 5. Lối ra\nRộng ≥ 1,2 m & 1 < 2\n- một\n- hai\nTầng | Cao\n1 | | 3,6\nHết\n", t);
        }

        [Fact]
        public void Html_CharsetFromMeta()
        {
            byte[] b = Encoding.GetEncoding(28591).GetBytes("<html><meta http-equiv=\"Content-Type\" content=\"text/html; charset=windows-1258\"><p>nh\u00e0 c\u00f5</p></html>");
            Assert.Equal("nhà cơ\n", FolderReader.ReadFile(B("cu.html", b)).Text);
        }

        [Fact]
        public void Html_UnclosedQuoteOrTag_DoesNotLoseText()
        {
            Assert.Contains("còn", HtmlText.Convert("<p class=\"x>còn</p>"));
            HtmlText.Convert("<p"); HtmlText.Convert("<script>"); HtmlText.Convert("");
        }

        // ------------------------------------------------------------ file số liệu

        [Fact]
        public void Data_RawText_WithNote_BinaryRefused()
        {
            var c = FolderReader.ReadFile(W("nha.e2k", "$ STORIES\n  STORY \"T1\"  HEIGHT 3600\n"));
            Assert.Equal("data", c.Kind);
            Assert.Contains("HEIGHT 3600", c.Text);
            Assert.Contains(c.Notes, n => n.Contains("ETABS"));
            Assert.Contains("nhị phân", Assert.Throws<FolderException>(() => FolderReader.ReadFile(B("la.std", new byte[] { 1, 2, 0, 0, 5 }))).Message);
            Assert.Contains("<a>é</a>", FolderReader.ReadFile(B("u16.xml", Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("<a>é</a>")).ToArray())).Text);
        }

        [Fact]
        public void SplitLines_LabelsLines_NoFalseClauses_Capped()
        {
            var segs = Segmenter.SplitLines(string.Join("\n", Enumerable.Range(1, 200).Select(i => i + ".2 Cot C" + i)), out var cut);
            Assert.False(cut);
            Assert.All(segs, s => Assert.StartsWith("Dòng ", s.Label));
            Assert.StartsWith("Dòng 1–", segs[0].Label);
            Assert.EndsWith("–200", segs.Last().Label);
            Assert.True(Segmenter.SplitLines(new string('x', 5_000_000), out cut).Count <= Segmenter.MaxDataSegments);
            Assert.True(cut);
        }

        [Fact]
        public void Index_FindsNewKinds_AndRereadsFileSkippedBefore()
        {
            MakePptx("bao-cao.pptx"); MakeXlsm("du-toan.xlsm");
            W("nha.e2k", "STORY \"MAIDUOI\" HEIGHT 3600"); W("qc.html", "<h1>Điều 7. Bậc thang</h1><p>cao 150</p>"); W("m.rvt", "x");
            IndexedFile At(string n) => FolderIndex.IndexAt(_dir, new FolderFile { Path = n, Bytes = new FileInfo(Path.Combine(_dir, n)).Length, Kind = FolderReader.KindOf(n) }, 1);
            Assert.Contains(At("bao-cao.pptx").Segments, s => s.Text.Contains("Cột 400x400"));
            Assert.Contains(At("du-toan.xlsm").Segments, s => s.Text.Contains("Bê tông móng"));
            Assert.Contains(At("nha.e2k").Segments, s => s.Text.Contains("MAIDUOI") && s.Label == "Dòng 1");
            Assert.Contains(At("qc.html").Segments, s => s.Label == "Điều 7");
            Assert.Contains("Revit", At("m.rvt").Note);
        }
    }
}
