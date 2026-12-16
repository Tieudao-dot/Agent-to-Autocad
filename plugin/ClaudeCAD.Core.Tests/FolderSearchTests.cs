using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Tìm theo từ khóa (đợt 1, docs/ke-hoach-tim-kiem-bo-quy-tac.md): bỏ dấu, viết tắt, cắt điều khoản, chỉ mục, dự án.</summary>
    [Collection("FolderGate")]
    public class FolderSearchTests : IDisposable
    {
        private readonly string _root, _store;

        public FolderSearchTests()
        {
            _root = FolderReaderTests.TestRoot("ccad-search-");
            Directory.CreateDirectory(_root);
            _store = FolderReaderTests.TestRoot("ccad-index-");
            FolderIndex.StoreDirectory = _store;
            FolderIndex.ResetForTest();
        }

        public void Dispose()
        {
            FolderIndex.ResetForTest();
            foreach (var d in new[] { _root, _store }) try { Directory.Delete(d, true); } catch (IOException) { }
        }

        private string W(string rel, string text, string root = null)
        {
            string p = Path.Combine(root ?? _root, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, text, new UTF8Encoding(false));
            return p;
        }

        private static FolderSearch.Result Find(FolderSet set, string q, Abbreviations ab = null) =>
            FolderSearch.Run(set, (ab ?? new Abbreviations()).Expand(q));

        // ------------------------------------------------------------ lớp 1: bỏ dấu

        [Fact]
        public void Fold_RemovesDiacriticsCaseAndPunctuation()
        {
            Assert.Equal("phong chay chua chay", TextMatch.Fold("  PHÒNG cháy,  chữa-cháy! "));
            Assert.Equal("duong thoat nan", TextMatch.Fold("Đường thoát nạn"));
            Assert.Equal("dieu 5 1 2", TextMatch.Fold("Điều 5.1.2"));
            var f = TextMatch.Fold("Lối  thoát nạn", out var map);
            Assert.Equal(f.Length, map.Length);
            Assert.Equal('n', "Lối  thoát nạn"[map[f.IndexOf("nan", StringComparison.Ordinal)]]);
        }

        [Fact]
        public void IndexOfWords_MatchesWholeWordsOnly()
        {
            Assert.True(TextMatch.IndexOfWords("he thong pccc toa nha", "pccc") > 0);
            Assert.Equal(-1, TextMatch.IndexOfWords("pcccx", "pccc"));
            Assert.Equal(-1, TextMatch.IndexOfWords("phong chayy", "phong chay"));
            Assert.True(TextMatch.HasAllWords("chieu rong toi thieu cua hanh lang", "hanh lang rong"));
        }

        // ------------------------------------------------------------ lớp 2: viết tắt

        [Fact]
        public void Abbreviations_ExpandBothWays_AndUserLines()
        {
            var ab = new Abbreviations(new[] { "# ghi chú", "KC = kết cấu", "sai dòng", "=x" });
            var v = ab.Expand("Quy định PCCC").Select(x => x.Folded).ToList();
            Assert.Contains("quy dinh pccc", v);
            Assert.Contains("quy dinh phong chay chua chay", v);
            var back = ab.Expand("phòng cháy chữa cháy").Select(x => x.Folded).ToList();
            Assert.Contains("pccc", back);
            Assert.Contains("ban ve kc", ab.Expand("bản vẽ kết cấu").Select(x => x.Folded));
            Assert.Equal("abbr", ab.Expand("PCCC").Last().Kind);
        }

        // ------------------------------------------------------------ cắt điều khoản

        [Fact]
        public void Segmenter_SplitsArticlesClausesAndNumberedHeadings()
        {
            string text = "QUY CHUẨN KỸ THUẬT\nLời nói đầu ngắn.\n" +
                          "Điều 1. Phạm vi điều chỉnh\nQuy chuẩn này áp dụng cho nhà ở.\n" +
                          "Điều 2. Lối thoát nạn\n1. Chiều rộng hành lang không nhỏ hơn 1,4 m.\n2. Cửa thoát nạn rộng tối thiểu 0,8 m.\n" +
                          "Chương II\n3.2.1 Cầu thang bộ\nBậc thang cao không quá 0,15 m.\n";
            var s = Segmenter.Split(text);
            var labels = s.Select(x => x.Label).ToList();
            Assert.Contains("Điều 1", labels);
            Assert.Contains("Điều 2", labels);
            Assert.Contains("Điều 2 khoản 1", labels);
            Assert.Contains("Điều 2 khoản 2", labels);
            Assert.Contains("Chương II", labels);
            Assert.Contains("3.2.1", labels);
            Assert.Contains(s, x => x.Label == "Điều 2 khoản 1" && x.Text.Contains("1,4 m"));
            Assert.Equal("Đoạn 1", s[0].Label);   // chữ trước Điều 1
        }

        [Fact]
        public void Segmenter_KhoanOnlyInsideArticle_AndPages()
        {
            var s = Segmenter.Split("1. Mục đầu danh sách\n2. Mục hai\n");
            Assert.DoesNotContain(s, x => x.Label.Contains("khoản"));
            string p1 = "Điều 7. Thang máy\nThang máy chữa cháy.\n", p2 = "Điều 8. Họng nước\nHọng nước vách tường.\n";
            var pages = Segmenter.Split(p1 + p2, new[] { 0, p1.Length });
            Assert.Equal(1, pages.Single(x => x.Label == "Điều 7").Page);
            Assert.Equal(2, pages.Single(x => x.Label == "Điều 8").Page);
        }

        [Fact]
        public void Segmenter_LongArticleIsCutInParts()
        {
            string body = string.Join("\n\n", Enumerable.Range(0, 60).Select(i => "Đoạn " + i + " " + new string('x', 90)));
            var s = Segmenter.Split("Điều 9. Dài\n" + body);
            Assert.True(s.Count >= 2);
            Assert.All(s, x => Assert.True(x.Text.Length <= Segmenter.MaxSegmentChars));
            Assert.Contains(s, x => x.Label == "Điều 9 (tiếp)");
        }

        // ------------------------------------------------------------ chỉ mục + tìm

        [Fact]
        public void Index_SearchFindsClausesWithoutAccentsAndAbbreviation()
        {
            W("QCVN06.txt", "Điều 3. Yêu cầu chung\nHệ thống phòng cháy chữa cháy phải được kiểm tra.\nĐiều 4. Hành lang\n1. Chiều rộng hành lang thoát nạn không nhỏ hơn 1,4 m.\n");
            W("sub/ghichu.md", "# Ghi chú\nCần thẩm duyệt PCCC trước khi thi công.\n");
            var set = FolderSet.From(new[] { _root });
            var idx = FolderIndex.For(_root);
            idx.UpdateNow();
            Assert.Equal(2, idx.Total);
            Assert.Equal(2, idx.Done);

            var r = Find(set, "phong chay chua chay");
            Assert.Contains(r.Hits, h => h.File == "QCVN06.txt" && h.Label == "Điều 3" && h.Kind == "exact" && h.Matched == "phòng cháy chữa cháy");
            Assert.Contains(r.Hits, h => h.VPath == "sub/ghichu.md" && h.Kind == "abbr");
            Assert.Equal(2, r.FilesSearched);

            var h2 = Find(set, "HANH LANG thoat nan").Hits.Single();
            Assert.Equal("Điều 4 khoản 1", h2.Label);
            Assert.Contains("1,4 m", h2.Text);

            Assert.Contains(Find(set, "hanh lang rong").Hits, h => h.Kind == "words");   // đủ từ, không liền nhau
            Assert.Empty(Find(set, "thang máy").Hits);
        }

        [Fact]
        public void Index_UpdatesOnlyChangedFiles_SavesAndReloads()
        {
            W("a.txt", "Điều 1. Cầu thang\nBậc cao 0,15 m.");
            W("b.txt", "Điều 2. Cửa\nCửa rộng 0,9 m.");
            var idx = FolderIndex.For(_root);
            idx.UpdateNow();
            var before = idx.Snapshot().Single(f => f.Path == "b.txt");
            W("a.txt", "Điều 1. Cầu thang\nBậc cao 0,17 m, chiếu nghỉ rộng.");
            File.SetLastWriteTimeUtc(Path.Combine(_root, "a.txt"), DateTime.UtcNow.AddMinutes(1));
            File.Delete(Path.Combine(_root, "b.txt"));
            W("c.txt", "Thang máy chữa cháy");
            idx.UpdateNow();
            var snap = idx.Snapshot();
            Assert.DoesNotContain(snap, f => f.Path == "b.txt");
            Assert.Contains(snap, f => f.Path == "c.txt");
            Assert.Contains("0,17", snap.Single(f => f.Path == "a.txt").Segments.Single().Text);
            Assert.True(File.Exists(idx.StoreFile));

            // mở lại AutoCAD: nạp từ file, không đọc lại file không đổi
            FolderIndex.ResetForTest();
            var again = FolderIndex.For(_root);
            File.WriteAllText(Path.Combine(_root, "c.txt"), "Thang máy chữa cháy"); // cùng nội dung, giờ sửa đổi → đọc lại
            again.UpdateNow();
            Assert.Equal(2, again.Total);
            Assert.Contains(Find(FolderSet.From(new[] { _root }), "chieu nghi").Hits, h => h.File == "a.txt");
            Assert.NotNull(before);
        }

        [Fact]
        public void Index_ReportsUnreadableAndSkipsImages()
        {
            W("a.txt", "chữ");
            File.WriteAllBytes(Path.Combine(_root, "anh.png"), new byte[] { 1, 2, 3 });
            File.WriteAllBytes(Path.Combine(_root, "hong.docx"), new byte[] { 1, 2, 3 });
            var idx = FolderIndex.For(_root);
            idx.UpdateNow();
            var snap = idx.Snapshot();
            Assert.Equal("skip", snap.Single(f => f.Path == "anh.png").Status);
            Assert.Equal("error", snap.Single(f => f.Path == "hong.docx").Status);
            var r = Find(FolderSet.From(new[] { _root }), "chu");
            Assert.Single(r.Unreadable);
            Assert.StartsWith("hong.docx", r.Unreadable[0]);
        }

        [Fact]
        public void Index_DocxHeadingsAndXlsxRows()
        {
            File.WriteAllBytes(Path.Combine(_root, "tm.docx"), MarkdownToDocx.Convert("# Thuyết minh\n\n## 2.3 Thoát nạn\n\nChiều rộng vế thang 1,2 m.\n\nĐiều 6. Bãi đỗ xe\n\nKhoảng cách giữa hai xe 0,6 m."));
            var idx = FolderIndex.For(_root);
            idx.UpdateNow();
            var segs = idx.Snapshot().Single().Segments;
            Assert.Contains(segs, s => s.Label == "2.3" && s.Text.Contains("1,2 m"));
            Assert.Contains(segs, s => s.Label == "Điều 6");
            var hit = Find(FolderSet.From(new[] { _root }), "ve thang").Hits.Single();
            Assert.Equal("2.3", hit.Label);
        }

        // ------------------------------------------------------------ dự án nhiều thư mục

        [Fact]
        public void FolderSet_SinglePathsUnchanged_MultiPrefixedByFolderName()
        {
            string other = FolderReaderTests.TestRoot("ccad-search2-");
            try
            {
                W("x/a.txt", "Hành lang", _root);
                W("b.txt", "Hành lang", other);
                var one = FolderSet.From(new[] { _root });
                Assert.False(one.Multi);
                Assert.Equal("x/a.txt", one.List().Files.Single().Path);
                Assert.Equal(_root, one.Split("x/a.txt").root.Full);

                var two = FolderSet.From(new[] { _root, other });
                Assert.True(two.Multi);
                var paths = two.List().Files.Select(f => f.Path).ToList();
                string a1 = two.Roots[0].Alias, a2 = two.Roots[1].Alias;
                Assert.Contains(a1 + "/x/a.txt", paths);
                Assert.Contains(a2 + "/b.txt", paths);
                Assert.Equal(other, two.Split(a2 + "/b.txt").root.Full);
                Assert.Throws<FolderException>(() => two.Split("khong-co/b.txt"));
                Assert.Throws<FolderException>(() => two.Split(""));

                FolderIndex.For(_root).UpdateNow();
                FolderIndex.For(other).UpdateNow();
                var r = Find(two, "hanh lang");
                Assert.Equal(2, r.Hits.Count);
                Assert.Equal(a1, r.Hits[0].Folder);   // nhóm theo thứ tự thư mục
                Assert.Equal(a2, r.Hits[1].Folder);
                // phạm vi: chỉ nhánh thứ hai
                var only = FolderSearch.Run(two, new Abbreviations().Expand("hanh lang"), p => FolderScope.Allows(new[] { a2 }, p));
                Assert.Single(only.Hits);
            }
            finally { try { Directory.Delete(other, true); } catch (IOException) { } }
        }

        [Fact]
        public void FolderTools_MultiFolderListReadAndIndexedSearch()
        {
            string other = FolderReaderTests.TestRoot("ccad-search3-");
            try
            {
                W("a.txt", "Điều 2. Lối thoát nạn\n1. Cửa rộng 0,9 m.");
                W("b.txt", "Thiết kế PCCC", other);
                var set = FolderSet.From(new[] { _root, other });
                var tools = new FolderTools(() => set);
                FolderGate.Set(true);
                try
                {
                    var list = tools.Run("folder_list", new Params("folder_list", new Dictionary<string, object>()));
                    Assert.Equal(2, (int)list["count"]);
                    Assert.NotNull(list["folders_note"]);
                    string a2 = set.Roots[1].Alias;
                    var read = tools.Run("folder_read", new Params("folder_read", new Dictionary<string, object> { ["path"] = a2 + "/b.txt" }));
                    Assert.Contains("PCCC", (string)read["text"]);
                    FolderIndex.For(_root).UpdateNow();
                    FolderIndex.For(other).UpdateNow();
                    var found = tools.Run("folder_search", new Params("folder_search", new Dictionary<string, object> { ["query"] = "phong chay chua chay" }));
                    var hit = (Dictionary<string, object>)((List<object>)found["hits"]).Single();
                    Assert.Equal(a2 + "/b.txt", hit["path"]);
                    Assert.Equal("viết tắt", hit["match"]);
                    var cua = tools.Run("folder_search", new Params("folder_search", new Dictionary<string, object> { ["query"] = "cua rong" }));
                    Assert.Equal("Điều 2 khoản 1", ((Dictionary<string, object>)((List<object>)cua["hits"]).Single())["where"]);
                }
                finally { FolderGate.Set(false); }
            }
            finally { try { Directory.Delete(other, true); } catch (IOException) { } }
        }

        [Fact]
        public void FolderSet_DuplicateNamesGetSuffix()
        {
            var s = FolderSet.From(new[] { Path.Combine("a", "Docs"), Path.Combine("b", "Docs") });
            Assert.Equal("Docs", s.Roots[0].Alias);
            Assert.Equal("Docs (2)", s.Roots[1].Alias);
        }

        [Fact]
        public void ProjectStore_CreateSaveLoadAndSingleFolderMigration()
        {
            string dir = FolderReaderTests.TestRoot("ccad-proj-");
            try
            {
                var st = new ProjectStore(dir);
                var p = st.Create("  Dự án A  ", new[] { _root });
                Assert.Equal("Dự án A", p.Name);
                Assert.True(ProjectStore.AddFolder(p, Path.Combine(_root, "x")));
                Assert.False(ProjectStore.AddFolder(p, _root + Path.DirectorySeparatorChar));   // đã có
                p.ActiveRuleSet = "rs1";
                st.Save(p);
                var back = st.Get(p.Id);
                Assert.Equal(2, back.Folders.Count);
                Assert.Equal("rs1", back.ActiveRuleSet);
                Assert.Single(st.All());
                Assert.Null(st.Get("../x"));

                var m = st.ForSingleFolder(Path.Combine(_root, "y"));
                Assert.Equal("y", m.Name);
                Assert.Equal(m.Id, st.ForSingleFolder(Path.Combine(_root, "y")).Id);   // lần sau dùng lại
                st.Delete(m.Id);
                Assert.Single(st.All());
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }
    }
}
