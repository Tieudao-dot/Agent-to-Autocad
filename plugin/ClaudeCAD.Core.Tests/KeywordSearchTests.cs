using System.Collections.Generic;
using System.Linq;
using System.Text;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-21: tab "Theo từ khóa".</summary>
    public class KeywordSearchTests
    {
        private static KeywordSearch.Doc Doc(string path, params string[] parts) => new KeywordSearch.Doc
        {
            VPath = path, File = path.Split('/').Last(), Folder = "TC",
            Segments = parts.Select((t, i) => new IndexSegment { Label = "Điều " + (i + 1), Title = "", Text = t, Order = i }).ToList(),
        };

        private static KeywordSearch.Result Run(string q, params KeywordSearch.Doc[] docs) => KeywordSearch.Build(docs, new Abbreviations().Expand(q));

        private static readonly KeywordSearch.Doc Qc = Doc("TC/QCVN06.docx",
            "Chiều rộng lối thoát nạn không nhỏ hơn 1,2 m. Cửa thoát nạn phải mở ra ngoài.",
            "Tính chiều rộng lối thoát nạn theo số người; cửa thoát nạn của tầng hầm.",
            "Cầu thang bộ.",
            "Chiều rộng LỐI THOÁT NẠN và cua thoat nan.");

        [Fact]
        public void Related_ComesFromTheText_MergedAcrossAccentsAndCase_Counted()
        {
            var r = Run("lối thoát nạn", Qc);
            var mine = Assert.Single(r.Asked);
            Assert.Equal(("lối thoát nạn", 3, 1), (mine.Text, mine.Passages.Count, mine.Files));
            var rel = r.Related.ToDictionary(k => k.Text);
            Assert.Equal(3, rel["chiều rộng lối thoát nạn"].Passages.Count);
            Assert.Equal(3, rel["cửa thoát nạn"].Passages.Count);      // có dấu, không dấu là một
            Assert.DoesNotContain("rộng lối thoát nạn", rel.Keys);     // mảnh của cụm dài hơn
            Assert.DoesNotContain(rel.Keys, k => k.EndsWith(" phải") || k.EndsWith(" của") || k.Contains("ngoài") || k.EndsWith("và"));
            Assert.All(r.Related, k => Assert.InRange(k.Folded.Split(' ').Length, 2, KeywordSearch.MaxWords));
        }

        [Fact]
        public void Phrases_DoNotCrossPunctuationOrNumbers_ButCrossOnePdfLineBreak()
        {
            var r = Run("hành lang", Doc("a.pdf", "Bậc thang, hành lang 1 giữa", "Bậc thang, hành lang 2 giữa", "chiều rộng\nhành lang", "chiều rộng hành lang", "tường ngăn\n\nhành lang", "tường ngăn\n\nhành lang"));
            Assert.Equal(new[] { "chiều rộng hành lang" }, r.Related.Select(k => k.Text));
        }

        [Fact]
        public void NumberedItems_DoNotLeaveATrailingNumberWord()
        {
            var r = Run("lối thoát nạn", Doc("a.docx", "Cửa thoát nạn số 1", "Cửa thoát nạn số 2", "Số lối thoát nạn", "Số lối thoát nạn"));
            Assert.Equal(new[] { "cửa thoát nạn", "số lối thoát nạn", "thoát nạn" }, r.Related.Select(k => k.Text).OrderBy(x => x, System.StringComparer.Ordinal));
        }

        [Fact]
        public void OnceIsNotEnough_AndAtMostThirty()
        {
            Assert.Empty(Run("hành lang", Doc("a.docx", "hành lang bên")).Related);
            var many = Enumerable.Range(0, 60).SelectMany(i => new[] { "hành lang " + Word(i), "hành lang " + Word(i) }).ToArray();
            Assert.Equal(KeywordSearch.MaxRelated, Run("hành lang", Doc("a.docx", many)).Related.Count());
        }

        private static string Word(int i) => "x" + (char)('a' + i / 26) + (char)('a' + i % 26);

        [Fact]
        public void DecomposedAccents_AreReadAsOneWord()
        {
            string nfd = "cửa thoát nạn".Normalize(NormalizationForm.FormD);
            var r = Run("lối thoát nạn", Doc("a.pdf", nfd, "Cửa thoát nạn"));
            Assert.Equal("cửa thoát nạn", Assert.Single(r.Related).Text);
            Assert.Equal(2, r.Related.Single().Passages.Count);
        }

        [Fact]
        public void Abbreviations_ShowOnlyWhenPresent_TypedWordAlways()
        {
            var r = Run("PCCC", Doc("a.docx", "phòng cháy chữa cháy"));
            Assert.Equal(new[] { ("PCCC", 0), ("phong chay chua chay", 1) }, r.Asked.Select(k => (k.Text, k.Passages.Count)));
        }

        [Fact]
        public void Collect_UnionWithoutRepeats_InFileOrder()
        {
            var r = Run("lối thoát nạn", Qc, Doc("TC/TM.docx", "Lối thoát nạn tầng 1"));
            var all = r.Collect(r.Keywords);
            Assert.Equal(new[] { "TC/QCVN06.docx·Điều 1", "TC/QCVN06.docx·Điều 2", "TC/QCVN06.docx·Điều 4", "TC/TM.docx·Điều 1" }, all.Select(x => x.hit.VPath + "·" + x.hit.Label));
            Assert.Equal(4, all.Select(x => x.passage.Key).Distinct().Count());
            Assert.Contains("cửa thoát nạn", all[0].hit.Variant);
            Assert.Equal("keyword", all[0].hit.Kind);
            Assert.Empty(r.Collect(new List<KeywordSearch.Keyword>()));
        }

        [Fact]
        public void Highlights_MapBackToTheOriginal_AndMerge()
        {
            const string t = "…Chiều rộng LỐI THOÁT NẠN, cửa";
            var h = KeywordSearch.Highlights(t, new[] { "loi thoat nan", "chieu rong loi thoat nan", "cua" });
            Assert.Equal(new[] { "Chiều rộng LỐI THOÁT NẠN", "cửa" }, h.Select(x => t.Substring(x.start, x.length)));
        }

        [Fact]
        public void TooMany_SaysSo_InsteadOfCutting()
        {
            List<SearchHit> H(int n, int chars) => Enumerable.Range(0, n).Select(i => new SearchHit { VPath = "a", Label = "Điều " + i, Text = new string('x', chars) }).ToList();
            Assert.Null(FolderSearch.TooMany(H(20, 100), true));
            Assert.Contains("Bỏ tích bớt 5 đoạn", FolderSearch.TooMany(H(25, 100), true));
            Assert.Null(FolderSearch.TooMany(H(12, 100), false));
            Assert.Contains("tối đa 12", FolderSearch.TooMany(H(13, 100), false));
            Assert.Contains("ký tự", FolderSearch.TooMany(H(12, 2400), false));
            // vừa mức thì đúng là không mất chữ nào
            var fit = H(12, 1500);
            Assert.Null(FolderSearch.TooMany(fit, false));
            Assert.Equal(12 * 1500, FolderSearch.FormatExcerpts(fit).Count(c => c == 'x'));
        }
    }
}
