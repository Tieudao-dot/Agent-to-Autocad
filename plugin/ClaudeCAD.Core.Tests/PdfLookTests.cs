using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Việc 11 (ghi chú trên PDF) và 12 (PDF scan).</summary>
    [Collection("scan-readings")]
    public sealed class PdfLookTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "pdflook-" + Guid.NewGuid().ToString("N"));
        private readonly string _old = ScanReadings.StoreDirectory;

        public PdfLookTests() { Directory.CreateDirectory(_dir); ScanReadings.StoreDirectory = Path.Combine(_dir, "store"); }
        public void Dispose() { ScanReadings.StoreDirectory = _old; try { Directory.Delete(_dir, true); } catch (Exception) { } }

        private string Pdf(string name, string annots = "", params string[] extra) => Write(Path.Combine(_dir, name), "Day thep D10", annots, extra);

        internal static string Write(string p, string words, string annots, params string[] extra)
        {
            // trang 1 có chữ, trang 2 trống (ảnh scan)
            var o = new List<string>
            {
                "<</Type/Catalog/Pages 2 0 R>>", "<</Type/Pages/Kids[4 0 R 6 0 R]/Count 2>>", "<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>",
                "<</Type/Page/Parent 2 0 R/MediaBox[0 0 400 200]/Contents 5 0 R/Resources<</Font<</F1 3 0 R>>>>/Annots[" + annots + "]>>",
                Stream("BT /F1 10 Tf 20 100 Td (" + words + ") Tj ET"),
                "<</Type/Page/Parent 2 0 R/MediaBox[0 0 400 200]/Contents 7 0 R/Resources<<>>>>", Stream("0 0 10 10 re f"),
            };
            o.AddRange(extra);
            var sb = new StringBuilder("%PDF-1.4\n");
            var off = new List<int>();
            for (int i = 0; i < o.Count; i++) { off.Add(sb.Length); sb.Append(i + 1).Append(" 0 obj\n").Append(o[i]).Append("\nendobj\n"); }
            int x = sb.Length;
            sb.Append("xref\n0 ").Append(o.Count + 1).Append("\n0000000000 65535 f \n");
            foreach (var f in off) sb.Append(f.ToString("D10")).Append(" 00000 n \n");
            sb.Append("trailer<</Size ").Append(o.Count + 1).Append("/Root 1 0 R>>\nstartxref\n").Append(x).Append("\n%%EOF");
            File.WriteAllBytes(p, Encoding.ASCII.GetBytes(sb.ToString()));
            return p;
        }

        private static string Stream(string s) => "<</Length " + s.Length + ">>\nstream\n" + s + "\nendstream";
        private static Params P(params (string k, object v)[] kv) => new Params("folder_read", kv.ToDictionary(x => x.k, x => x.v));
        // "Sửa lại" dạng UTF-16BE
        private static string Hex(string s) => "<FEFF" + string.Concat(Encoding.BigEndianUnicode.GetBytes(s).Select(b => b.ToString("X2"))) + ">";

        [Fact]
        public void Markups_AreListedWithPageAuthorAndPlace()
        {
            var f = Pdf("gopy.pdf", "8 0 R 9 0 R 10 0 R 11 0 R",
                "<</Type/Annot/Subtype/FreeText/Rect[200 150 300 200]/Contents " + Hex("Sửa lại cao độ") + "/T " + Hex("Tư vấn") + "/M(D:20261220080000+07'00')>>",
                "<</Type/Annot/Subtype/Highlight/Rect[15 95 120 115]/QuadPoints[15 115 120 115 15 95 120 95]>>",
                "<</Type/Annot/Subtype/Polygon/Rect[0 0 40 40]/Vertices[0 0 40 0 40 40]>>",
                "<</Type/Annot/Subtype/Link/Rect[0 0 10 10]>>");
            var m = PdfMarkups.Read(f);
            Assert.Equal(3, m.Count);
            Assert.Equal(("Sửa lại cao độ", "Tư vấn", "20/12/2026", 1), (m[0].Text, m[0].Author, m[0].Date, m[0].Page));
            Assert.Equal(new[] { 0.5, 0, 0.25, 0.25 }, m[0].Region);
            Assert.Contains("thep", m[1].Quoted);
            var r = PdfLook.Run(P(("markups", true)), f, "gopy.pdf", () => throw new Exception("không tốn ảnh"));
            Assert.Equal(3, r["count"]);
            Assert.Contains("1 ghi chú không có chữ", (string)r["note"]);
        }

        [Fact]
        public void NoMarkups_IsNotReportedAsNoComments()
        {
            var r = PdfLook.Run(P(("markups", true)), Pdf("sach.pdf"), "sach.pdf", () => { });
            Assert.Equal(0, r["count"]);
            Assert.Contains("không kết luận", (string)r["note"]);
        }

        [Fact]
        public void SavedReading_IsReadBack_UntilTheFileChanges()
        {
            var f = Pdf("s.pdf");
            Assert.Equal("", PdfText.Read(f, 2, 2).Pages[0]);
            PdfLook.Run(P(("save_text", "Cao độ +3.600"), ("page", 2.0)), f, "s.pdf", () => { });
            var t = PdfText.Read(f, 1, 2);
            Assert.Equal(0, t.BlankPages);
            Assert.StartsWith(ScanReadings.Mark, t.Pages[1]);
            Assert.Contains("+3.600", FolderReader.ReadFile(f, 1, null, 2).Text);
            Assert.DoesNotContain(ScanReadings.Mark, t.Pages[0]);
            File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddMinutes(5));
            Assert.Equal("", PdfText.Read(f, 2, 2).Pages[0]);
            Assert.Throws<ToolException>(() => PdfLook.Run(P(("save_text", "x"), ("page", 9.0)), f, "s.pdf", () => { }));
        }

        [Fact]
        public void Tiles_LargeSheetsAreSplit()
        {
            Assert.Equal((1, 1), PdfLook.Tiles(420, 297));
            Assert.Equal((2, 2), PdfLook.Tiles(841, 594));
            Assert.Equal((3, 2), PdfLook.Tiles(1189, 841));
        }

        [Fact]
        public void OnlyPdf() => Assert.Throws<ToolException>(() => PdfLook.Run(P(("look", true)), "a.docx", "a.docx", () => { }));

        [WindowsFact]
        public void Look_ReturnsThePage_AndCountsOneImage()
        {
            int n = 0;
            var r = PdfLook.Run(P(("look", true), ("page", 1.0), ("region", new List<object> { 0.5, 0.0, 0.5, 1.0 })), Pdf("l.pdf"), "l.pdf", () => n++);
            Assert.Equal(1, n);
            Assert.True(((string)r["image_base64"]).Length > 100);
            Assert.Equal(2, r["pages"]);
            Assert.Throws<ToolException>(() => PdfLook.Run(P(("look", true), ("region", new List<object> { 0.0, 0.0, 2.0, 1.0 })), Pdf("l.pdf"), "l.pdf", () => n++));
            Assert.Equal(1, n);
        }
    }
}
