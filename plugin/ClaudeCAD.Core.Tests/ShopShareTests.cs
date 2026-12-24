using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Nhiều máy cùng ghi danh sách tờ của một dự án (docs/ke-hoach-ve-shop.md, phần nhiều người cùng làm).</summary>
    [Collection("FolderGate")]
    public class ShopShareTests : IDisposable
    {
        private readonly string _dir = FolderReaderTests.TestRoot("ccad-share-");
        private readonly string _root;
        private readonly ShopStore _a, _b;
        private readonly double _wait = ShopStore.LockSeconds;

        public ShopShareTests()
        {
            _root = Path.Combine(_dir, "du an");
            Directory.CreateDirectory(_root);
            _a = new ShopStore(Path.Combine(_dir, "may-a"), new[] { _root });
            _b = new ShopStore(Path.Combine(_dir, "may-b"), new[] { _root });
            _a.Update(d => { foreach (var n in new[] { "KT-01", "KT-02" }) d.Sheets.Add(new ShopSheet { Number = n, Name = n, File = n + ".dwg", Layout = "T", Block = "KT", Handle = "1" }); });
            _b.Update(d => d.Extra["nothing"] = "x");
        }

        public void Dispose() { ShopStore.LockSeconds = _wait; try { Directory.Delete(_dir, true); } catch (IOException) { } }

        private string Shared => Path.Combine(_a.Folder, ShopStore.FileName);
        private static ShopSheet At(ShopProject d, string n) => d.Sheets.Single(s => s.Number == n);
        private static string Texts(ShopProject d, string n) => string.Join(";", ShopRecords.Revisions(At(d, n)).Select(r => ShopRecords.S(r, "no") + "=" + ShopRecords.S(r, "text")));
        private static string Revise(ShopStore s, string n, string text) => s.Update(d => ShopRecords.AddRevision(At(d, n), null, "24/12/2026", text));

        /// <summary>Ghi lúc không vào được thư mục chung.</summary>
        private string Offline(Func<string> write)
        {
            ShopStore.LockSeconds = 0.1;
            using (new FileStream(Shared + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)) return write();
        }

        [Fact]
        public void TwoMachines_TakeTurns_NothingIsLost()
        {
            Assert.Null(Revise(_a, "KT-01", "a")); Assert.Null(Revise(_b, "KT-02", "b")); Assert.Null(Revise(_a, "KT-02", "a2"));
            foreach (var s in new[] { _a, _b }) { Assert.Equal("1=a", Texts(s.Load(), "KT-01")); Assert.Equal("1=b;2=a2", Texts(s.Load(), "KT-02")); }
            Assert.False(File.Exists(Shared + ".lock"));
        }

        [Fact]
        public void ManyWritesAtTheSameTime_AllAreKept()
        {
            var stores = Enumerable.Range(0, 4).Select(i => new ShopStore(Path.Combine(_dir, "m" + i), new[] { _root })).ToList();
            Parallel.For(0, 40, i => Assert.Null(stores[i % 4].Update(d => d.Sheets.Add(new ShopSheet { Number = "S-" + i.ToString("00") }))));
            Assert.Equal(42, _a.Load().Sheets.Count);
        }

        [Fact]
        public void AClockThatRunsFast_DoesNotHideOtherMachines()
        {
            _a.Update(d => { });
            foreach (var f in new[] { Shared, Path.Combine(_dir, "may-a", ShopStore.FileName) })
            {
                var j = JsonCodec.ParseObject(File.ReadAllText(f));
                j["updated"] = DateTime.UtcNow.AddHours(3).ToString("o");
                File.WriteAllText(f, JsonCodec.Serialize(j));
            }
            Revise(_b, "KT-02", "b");
            Assert.Equal("1=b", Texts(_a.Load(), "KT-02"));
        }

        [Fact]
        public void WorkDoneOffline_IsMergedLater()
        {
            string w = Offline(() => { _a.Update(d => { d.Sheets.Add(new ShopSheet { Number = "KT-09" }); d.Sheets.Remove(At(d, "KT-02")); }); return Revise(_a, "KT-01", "a"); });
            Assert.Contains("lưu trên máy này", w);
            Assert.Equal("", Texts(_b.Load(), "KT-01"));
            Assert.Equal("1=a", Texts(_a.Load(), "KT-01"));
            _b.Update(d => d.Sheets.Add(new ShopSheet { Number = "KT-08" }));
            Assert.Null(_a.Update(d => { }));
            var all = _b.Load();
            Assert.Equal(new[] { "KT-01", "KT-08", "KT-09" }, all.Ordered().Select(s => s.Number));   // tờ A đã bỏ thì bỏ, tờ B thêm thì còn
            Assert.Equal("1=a", Texts(all, "KT-01"));
        }

        [Fact]
        public void ASyncServiceThatPutsAnOlderFileBack_IsRepaired()
        {
            string before = File.ReadAllText(Shared);
            Revise(_a, "KT-01", "a");
            File.WriteAllText(Shared, before);   // bản của máy B thắng khi đồng bộ, phần của A không vào
            Revise(_b, "KT-02", "b");
            Assert.Equal("1=a", Texts(_a.Load(), "KT-01"));
            _a.Update(d => { });
            Assert.Equal("1=a", Texts(_b.Load(), "KT-01")); Assert.Equal("1=b", Texts(_b.Load(), "KT-02"));
        }

        [Theory]
        [InlineData("kept", "1=b")]
        [InlineData("other", "1=a")]
        [InlineData("both", "1=b;2=a")]
        public void SameRevisionOnBoth_AsksInsteadOfChoosing(string use, string want)
        {
            Offline(() => Revise(_a, "KT-01", "a"));
            Revise(_b, "KT-01", "b");
            Assert.Contains("khác nhau", _a.Update(d => { }));
            Assert.Equal("1=b", Texts(_b.Load(), "KT-01"));
            var c = (Dictionary<string, object>)Assert.Single(ShopMerge.Show(_b.Load()));
            Assert.Equal("tờ KT-01, lần sửa 1", c["what"]); Assert.Contains("b", (string)c["kept"]); Assert.Contains("a", (string)c["other"]);
            _b.Update(d => ShopMerge.Settle(d, (int)c["no"], use));
            foreach (var s in new[] { _a, _b }) { Assert.Equal(want, Texts(s.Load(), "KT-01")); Assert.Empty(ShopMerge.Show(s.Load())); }
            Assert.Null(_a.Update(d => { }));
            Assert.Empty(ShopMerge.Show(_b.Load()));
        }

        [Fact]
        public void Comments_FromTwoMachines_KeepBoth_WithDifferentNumbers()
        {
            PdfMarkup M(string t) => new PdfMarkup { Page = 1, Type = "Text", Text = t, Author = "TV" };
            _a.Update(d => ShopComments.Import(d, "x.pdf", new[] { (M("chung"), (ShopSheet)null) }));
            _b.Update(d => { });
            string w = null;
            Offline(() => _a.Update(d => { ShopComments.Import(d, "a.pdf", new[] { (M("của A"), (ShopSheet)null) }); ShopComments.Close(d, 1, "done", "A sửa", "24/12/2026"); }));
            _b.Update(d => { ShopComments.Import(d, "b.pdf", new[] { (M("của B"), (ShopSheet)null) }); ShopComments.Close(d, 1, "rejected", "B không sửa", "24/12/2026"); });
            w = _a.Update(d => { });
            Assert.Contains("đổi thành số 3", w);
            var all = ShopComments.All(_b.Load());
            Assert.Equal(new[] { "1 chung", "2 của B", "3 của A" }, all.Select(c => c.No + " " + c.Text));
            Assert.Equal("rejected", all[0].Status);
            var c1 = (Dictionary<string, object>)Assert.Single(ShopMerge.Show(_b.Load()));
            Assert.Contains("A sửa", (string)c1["other"]);
            _b.Update(d => ShopMerge.Settle(d, (int)c1["no"], "other"));
            Assert.Equal(("done", 1), (ShopComments.All(_a.Load())[0].Status, ShopComments.All(_a.Load())[0].No));
        }

        [Fact]
        public void ABrokenSharedFile_IsKeptAside_AndRebuilt()
        {
            File.WriteAllText(Shared, "{\"sheets\": [");
            Assert.Contains("bị hỏng", _a.Update(d => { }));
            Assert.Single(Directory.GetFiles(_a.Folder, "*.hong"));
            Assert.Equal(2, _b.Load().Sheets.Count);
        }

        [Fact]
        public void AFailedChange_WritesNothing_AndReleasesTheLock()
        {
            string before = File.ReadAllText(Shared);
            Assert.Throws<ToolException>(() => _a.Update(d => { d.Sheets.Clear(); throw ToolException.Invalid("x"); }));
            Assert.Equal(before, File.ReadAllText(Shared));
            Assert.Null(Revise(_b, "KT-01", "b"));
        }

        // ---------------------------------------------------------------- xong góp ý, chỗ góp ý

        private void Comments(string sheet, params string[] texts) =>
            _a.Update(d => ShopComments.Import(d, "g.pdf", texts.Select(t => (new PdfMarkup { Page = 1, Type = "Text", Text = t }, At(d, sheet)))));

        [Fact]
        public void FinishingComments_OneRevisionUntilItIsSubmitted()
        {
            Comments("KT-01", "thiếu cao độ", "sai trục", "chữ nhỏ");
            CommentFinish Plan(string text, params int[] items) => CommentFinish.Plan(_a.Load(), items, text, "25/12/2026", null, true, "kt-01.dwg");
            var f = Plan("thêm cao độ", 1);
            var lines = f.Lines(r => "khung tên", "mây");
            Assert.Contains(lines, l => l.Contains("thêm lần sửa 1")); Assert.Contains(lines, l => l.Contains("góp ý 1 ghi là đã sửa"));
            Assert.Equal("", Texts(_a.Load(), "KT-01"));   // lập kế hoạch thì chưa ghi gì
            _a.Update(f.Apply);
            f = Plan("sửa trục", 2);
            Assert.True(f.Rows[0].Reuse);
            _a.Update(f.Apply);
            Assert.Equal("1=thêm cao độ; sửa trục", Texts(_a.Load(), "KT-01"));
            Assert.Equal("1", At(_a.Load(), "KT-01").Revision);
            _a.Update(d => ShopRecords.Submit(At(d, "KT-01"), "26/12/2026", "TV", ""));
            _a.Update(Plan("chữ to hơn", 3).Apply);
            Assert.Equal("1=thêm cao độ; sửa trục;2=chữ to hơn", Texts(_a.Load(), "KT-01"));
            Assert.DoesNotContain(ShopComments.All(_a.Load()), c => c.Open);
            Assert.Throws<ToolException>(() => Plan("lại", 3));   // đã xong rồi
        }

        [Fact]
        public void FinishingComments_ClosedFile_IsSaid_AndUnknownSheetIsRefused()
        {
            Comments("KT-02", "x");
            var f = CommentFinish.Plan(_a.Load(), new[] { 1 }, "sửa", "25/12/2026", null, true, "KT-01.dwg");
            Assert.Contains(f.Lines(r => throw new Exception(), null), l => l.Contains("CHƯA đổi vì file không mở"));
            _a.Update(d => ShopComments.Import(d, "h.pdf", new[] { (new PdfMarkup { Page = 1, Type = "Text", Text = "chung" }, (ShopSheet)null) }));
            Assert.Throws<ToolException>(() => CommentFinish.Plan(_a.Load(), new[] { 2 }, "sửa", "25/12/2026", null, true, "KT-01.dwg"));
        }

        [Fact]
        public void CloudAreas_JoinWhatIsClose()
        {
            var a = CommentFinish.Areas(new[] { new double[] { 0, 0, 10, 10 }, new double[] { 15, 0, 20, 10 }, new double[] { 500, 500, 510, 510 } }, 3);
            Assert.Equal(2, a.Count);
            Assert.Equal(new double[] { -3, -3, 23, 13 }, a[0]);
        }

        [Fact]
        public void CommentPlace_GoesFromThePdfPageToPaperToModel()
        {
            var limits = new double[] { -5, -10, 415, 287 };   // A3, lề máy in 5 / 10 mm
            var page = CommentPlace.Page(limits, null, 420, 297);
            Assert.Equal(limits, page);
            var box = CommentPlace.OnPaper(new[] { 0.5, 0, 0.1, 0.2 }, page);   // giữa, sát mép trên
            Assert.Equal(new[] { 205, 227.6, 247, 287 }, box.Select(v => Math.Round(v, 6)));
            // khung nhìn 1:100, tâm (200, 200), rộng 200 × 200 mm, nhìn từ (1000, 2000)
            var vp = new CadViewport { Center = new double[] { 200, 200 }, Width = 200, Height = 200, Window = new double[] { 1000, 2000, 21000, 22000 } };
            var m = CommentPlace.InModel(new double[] { 150, 150, 160, 170 }, new[] { vp });
            Assert.Equal(new double[] { 6000, 7000, 7000, 9000 }, m);
            Assert.Null(CommentPlace.InModel(new double[] { 390, 10, 400, 20 }, new[] { vp }));   // góp ý ở khung tên
            Assert.Equal(new double[] { 0, 0, 420, 297 }, CommentPlace.Page(new double[] { 0, 0, 12, 9 }, new double[] { 10, 10, 410, 287 }, 420, 297));   // giới hạn trang sai: theo khung
            Assert.Null(CommentPlace.Page(null, new double[] { 300, 10, 410, 60 }, 420, 297));   // ô tên ở góc không phải khung bản vẽ
        }

        [Theory]
        [InlineData("gopy:3", 3)]
        [InlineData("GOPY: 12", 12)]
        [InlineData("gopy:x", null)]
        [InlineData("handle:2F", null)]
        [InlineData(null, null)]
        public void CommentLink(string url, int? no) => Assert.Equal(no, CommentPlace.FromUrl(url));
    }
}
