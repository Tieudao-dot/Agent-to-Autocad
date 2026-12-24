using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-8: rà soát phải qua mọi file; file nào không xem được phải có tên và lý do trong báo cáo.</summary>
    [Collection("FolderGate")]
    public class FolderReviewTests : IDisposable
    {
        private readonly string _root = FolderReaderTests.TestRoot("ccad-review-");
        private readonly List<string> _reports = new List<string>();
        private List<string> _scope = new List<string>();
        private readonly FolderTools _tools;
        private object _chat = new object();
        private int _imageCalls;

        public FolderReviewTests()
        {
            Directory.CreateDirectory(_root);
            FolderIndex.ResetForTest();
            FolderIndex.StoreDirectory = Path.Combine(_root + "-idx");
            FolderGate.Set(true);
            _tools = new FolderTools(() => FolderSet.From(new[] { _root }), p =>
            {
                _imageCalls++;
                if (p.Contains("hong")) throw new InvalidOperationException("x");
                return new FolderImage { MediaType = "image/png", Base64 = "iVBO", Width = 10, Height = 10 };
            }, () => _scope);
            _tools.ReviewKey = () => _chat;
            _tools.CoverageReported += _reports.Add;
            _tools.CadReader = f =>
            {
                var d = new CadDrawing { InsUnits = 4 };
                d.Layers.Add(new CadLayer { Name = "T" });
                for (int i = 0; i < 300; i++) d.Entities.Add(new CadEntity { Type = "TEXT", Layer = "T", Handle = i.ToString("X"), Text = "CHU-" + i, Height = 250, P1 = new[] { 0.0, 0.0 } });
                d.Total = 300;
                return d;
            };
        }

        public void Dispose()
        {
            FolderGate.Set(false);
            FolderTools.IndexWaitMs = 0;
            FolderIndex.ResetForTest();
            foreach (var d in new[] { _root, _root + "-idx" }) try { Directory.Delete(d, true); } catch (IOException) { }
        }

        private string W(string rel, string text)
        {
            string p = Path.Combine(_root, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, text, new UTF8Encoding(false));
            return p;
        }

        [Fact]
        public void PluginFolderHiddenAndSecretFiles_AreNamedButNotCountedAsUnreadable()
        {
            W("a.txt", "một");
            W(".env", "KEY=1"); W(".git/x", "x"); W(RuleExport.FolderName + "/b.txt", "quy tắc");
            All(out var last);
            var p = (Dictionary<string, object>)last["progress"];
            Assert.Equal((1, 1, 0, 3), ((int)p["files"], (int)p["read"], (int)p["not_viewable"], (int)p["skipped_by_rule"]));
            Assert.Equal("rà soát: đã đọc 1/1 file", last["summary"]);
            string report = (string)last["report"];
            Assert.Contains(": 1 file.", report);
            Assert.Contains("không xem được 0", report);
            Assert.DoesNotContain("KHÔNG XEM ĐƯỢC", report);
            string part = report.Substring(report.IndexOf("BỎ QUA THEO QUY ĐỊNH", StringComparison.Ordinal));
            foreach (var name in new[] { ".env", ".git/", RuleExport.FolderName + "/" }) Assert.Contains(name, part);
            var s = _tools.ReviewStatusNow();
            Assert.Equal((1, 1, 0), (s.Total, s.Read, s.Bad));
        }

        private Dictionary<string, object> Step(params (string, object)[] kv) =>
            _tools.Run("folder_review", new Params("folder_review", kv.ToDictionary(x => x.Item1, x => x.Item2)));

        private static List<Dictionary<string, object>> Items(Dictionary<string, object> r) =>
            r.TryGetValue("items", out var v) ? ((List<object>)v).Cast<Dictionary<string, object>>().ToList() : new List<Dictionary<string, object>>();

        /// <summary>Chạy tới hết như CAD; trả chữ nhận được theo từng file.</summary>
        private Dictionary<string, string> All(out Dictionary<string, object> last, params (string, object)[] first)
        {
            var got = new Dictionary<string, string>();
            last = Step(first);
            for (int guard = 0; ; guard++)
            {
                Assert.True(guard < 500);
                foreach (var i in Items(last)) got[(string)i["path"]] = (got.TryGetValue((string)i["path"], out var t) ? t : "") + (i.TryGetValue("text", out var x) ? (string)x : "[hồ sơ]");
                if (last.ContainsKey("image_base64")) got[(string)last["file"]] = "[ảnh]";
                if ((string)last["state"] != "more") return got;
                last = Step(first.Where(k => k.Item1 == "sub").ToArray());
            }
        }

        [Fact]
        public void EveryFileIsHandedOutCompletely_OrNamedWithAReason()
        {
            string longText = string.Concat(Enumerable.Range(0, 6000).Select(i => "Dòng " + i + " nội dung\n"));
            for (int i = 0; i < 60; i++) W($"nho/f{i:D2}.txt", "nội dung " + i);
            W("dai.txt", longText); W("a/b/c/d/e/f/g/sau.txt", "file sâu 8 cấp");
            W("ban-ve.dwg", "x"); W("anh.png", "x"); W("hong.png", "x"); W("mo-hinh.rvt", "x"); W("khong-duoi", "x");
            W("trong.txt", ""); W("hong.docx", "không phải zip"); W(".env", "KEY=1"); W("khoa.pem", "k"); W("~$mo.docx", "k"); W("rac.std", "a\0b");
            using (var f = File.Create(Path.Combine(_root, "nang.txt"))) f.SetLength(FolderReader.MaxFileBytes + 1);

            var got = All(out var last);
            Assert.Equal("done", last["state"]);
            Assert.Equal(longText, got["dai.txt"]);   // đủ từng chữ, không cắt
            for (int i = 0; i < 60; i++) Assert.Equal("nội dung " + i, got[$"nho/f{i:D2}.txt"]);
            Assert.Equal("file sâu 8 cấp", got["a/b/c/d/e/f/g/sau.txt"]);
            Assert.StartsWith("[hồ sơ]", got["ban-ve.dwg"]);
            for (int i = 0; i < 300; i++) Assert.Contains("CHU-" + i + "\n", got["ban-ve.dwg"]);   // mọi chữ, không chỉ chữ tiêu biểu
            Assert.Equal("[ảnh]", got["anh.png"]);

            // báo cáo do plugin lập: có tên MỌI file trên đĩa
            string rep = Assert.Single(_reports);
            foreach (var f in Directory.GetFiles(_root, "*", SearchOption.AllDirectories))
                Assert.Contains(f.Substring(_root.Length + 1).Replace('\\', '/'), rep);
            Assert.Contains("Revit", rep); Assert.Contains("khóa / mật khẩu", rep); Assert.Contains("20 MB", rep); Assert.Contains("nhị phân", rep);
            Assert.Contains("không mở được ảnh", rep); Assert.Contains("file trống", rep); Assert.Contains("không có đuôi", rep);
            Assert.Contains("chưa đọc tới 0", rep);
        }

        [Fact]
        public void Budget_PausesWithTheRemainingNames_ThenGoesOnNextTurn_WithoutRepeating()
        {
            for (int i = 0; i < 24; i++) W($"f{i:D2}.txt", "F" + i + "|" + new string('x', 24000));
            for (int i = 0; i < FolderReview.MaxImagesPerTurn + 3; i++) W($"p{i:D2}.png", "x");
            var got = All(out var last);
            Assert.Equal("paused", last["state"]);
            Assert.Empty(_reports);                                     // plugin tự chạy tiếp: chưa báo gì cho khách
            Assert.Contains("tự chạy lượt kế", (string)last["next"]);
            _tools.ReportReview("cậu bấm Dừng");
            Assert.Contains("cậu bấm Dừng; nhắn \"đọc tiếp\"", _reports.Single());
            foreach (var f in Directory.GetFiles(_root).Select(Path.GetFileName).Where(n => !got.ContainsKey(n))) Assert.Contains("• " + f, _reports.Single());

            var seen = new HashSet<string>(got.Keys);
            for (int turn = 0; (string)last["state"] == "paused"; turn++)
            {
                Assert.True(turn < 5);
                _tools.NewTurn();
                got = All(out last);
                Assert.All(got.Keys, k => Assert.True(seen.Add(k), k + " bị đưa lại"));
            }
            Assert.Equal(24 + FolderReview.MaxImagesPerTurn + 3, seen.Count);
            Assert.Contains("chưa đọc tới 0", _reports.Last());
        }

        [Fact]
        public void ChangedAndNewFilesAreReadAgain_OtherChatStartsOver_RestartToo()
        {
            W("a.txt", "một"); W("b.txt", "hai");
            All(out _);
            _tools.NewTurn();
            Assert.Empty(All(out var again));
            Assert.Equal("done", again["state"]);
            W("a.txt", "một đã sửa"); W("c.txt", "ba");
            _tools.NewTurn();
            Assert.Equal(new[] { "a.txt", "c.txt" }, All(out _).Keys.OrderBy(x => x));
            Assert.Equal(3, All(out _, ("restart", true)).Count);
            _chat = new object();   // đoạn chat khác chưa đọc gì
            Assert.Equal(3, All(out _).Count);
        }

        [Fact]
        public void FilesAddedOrDeletedDuringTheReview()
        {
            for (int i = 0; i < 4; i++) W($"f{i}.txt", new string('x', 20000));
            var r = Step();
            Assert.Equal("more", r["state"]);
            File.Delete(Path.Combine(_root, "f3.txt")); W("moi.txt", "thêm giữa chừng");
            var got = All(out _);
            Assert.Equal("thêm giữa chừng", got["moi.txt"]);
            Assert.Contains("f3.txt", _reports.Last());
            Assert.Contains("chưa đọc tới 0", _reports.Last());
        }

        [Fact]
        public void ScopeAndSubfolder_SayWhatWasLeftOut()
        {
            W("KetCau/a.txt", "a"); W("KienTruc/b.txt", "b");
            Assert.Equal(new[] { "KetCau/a.txt" }, All(out _, ("sub", "KetCau")).Keys);
            Assert.Contains("còn 1 file chưa xem", _reports.Last());
            _scope = new List<string> { "KetCau" };
            _tools.NewTurn();
            All(out _);
            Assert.Contains("ngoài phạm vi", _reports.Last());
            Assert.Contains("KienTruc/b.txt", _reports.Last());
        }

        [Fact]
        public void ReportOnly_ReadsNothing_NamesEverythingUnread()
        {
            W("a.txt", "a"); W("b.png", "b");
            var r = Step(("report", true));
            Assert.Empty(Items(r));
            Assert.Equal(0, _imageCalls);
            Assert.False(_tools.ReviewedThisTurn().Progressed);
            _tools.ReportReview("x");
            Assert.Contains("• a.txt", _reports.Single());
            Assert.Contains("chưa đọc tới 2", _reports.Single());
        }

        [Fact]
        public void NewTurnDoesNotWaitForARunningStep()
        {
            // bộ đọc bản vẽ chờ luồng chính AutoCAD; NewTurn chạy trên chính luồng đó: không được khóa chéo
            W("a.dwg", "x");
            var inside = new System.Threading.ManualResetEventSlim();
            var release = new System.Threading.ManualResetEventSlim();
            _tools.CadReader = _ => { inside.Set(); release.Wait(10000); return new CadDrawing(); };
            var step = new System.Threading.Thread(() => Step());
            step.Start();
            Assert.True(inside.Wait(10000));
            var turn = new System.Threading.Thread(() => _tools.NewTurn());
            turn.Start();
            bool free = turn.Join(3000);
            release.Set(); step.Join(10000);
            Assert.True(free);
        }

        [Fact]
        public void Search_ScansEveryFile_AndReportsTheOnesItCannot()
        {
            FolderTools.IndexWaitMs = 20000;
            for (int i = 0; i < 80; i++) W($"f{i:D2}.txt", "Điều 1. Hành lang thoát nạn");
            W("anh.png", "x"); W("m.rvt", "x"); W("k.pem", "x");
            var r = _tools.Run("folder_search", new Params("folder_search", new Dictionary<string, object> { ["query"] = "hanh lang" }));
            Assert.Equal(80, r["searched_files"]);
            Assert.Equal(80, ((Dictionary<string, object>)r["files_with_hits"]).Count);
            Assert.True(r.ContainsKey("truncated"));
            foreach (var n in new[] { "anh.png", "m.rvt", "k.pem" }) { Assert.Contains(n, (string)r["not_searched"]); Assert.Contains(n, _reports.Single()); }
        }

        // ---- FB-18: plugin tự chạy nhiều lượt

        [Fact]
        public void RunsTurnAfterTurn_UntilTheListIsEmpty_OneReport()
        {
            for (int i = 0; i < 60; i++) W($"f{i:D2}.txt", new string('x', 24000));   // 1,44 triệu ký tự
            for (int i = 0; i < 30; i++) W($"p{i:D2}.png", "x");
            var run = new ReviewRun();
            var seen = new HashSet<string>();
            string estimate = null;
            while (true)
            {
                foreach (var k in All(out _).Keys) Assert.True(seen.Add(k));
                var next = run.AfterTurn(_tools.ReviewedThisTurn(), null);
                if (next != ReviewRun.Next.Continue) { Assert.Equal(ReviewRun.Next.Finish, next); break; }
                Assert.Empty(_reports);
                estimate = estimate ?? run.Estimate(_tools.ReviewStatusNow());
                Assert.StartsWith("[Plugin tự gửi] Đọc tiếp: lượt " + run.Turn, run.Message(_tools.ReviewStatusNow()));
                _tools.NewTurn();
                Assert.Null(_tools.ReviewedThisTurn());
            }
            Assert.Equal(90, seen.Count);
            Assert.InRange(run.Turn, 4, 6);
            Assert.Contains("30 ảnh", estimate);
            Assert.Single(_reports);
        }

        [Fact]
        public void Run_StopsOnNoProgress_Limit_ProblemOrStop()
        {
            ReviewStatus S(int pending, bool progressed = true) => new ReviewStatus { Total = 100, Pending = pending, Progressed = progressed };
            var r = new ReviewRun();
            Assert.Equal(ReviewRun.Next.Stop, r.AfterTurn(S(5, false), null));
            Assert.Contains("không đọc thêm được", r.StopReason);
            r = new ReviewRun();
            for (int i = 1; i < ReviewRun.MaxTurns; i++) Assert.Equal(ReviewRun.Next.Continue, r.AfterTurn(S(50), null));
            Assert.Equal(ReviewRun.Next.Stop, r.AfterTurn(S(50), null));
            Assert.Contains("20 lượt", r.StopReason);
            r = new ReviewRun();
            Assert.Equal(ReviewRun.Next.Stop, r.AfterTurn(S(5), "lượt bị lỗi"));
            r = new ReviewRun { StopAsked = true };
            r.AfterTurn(S(5), "lượt bị lỗi");
            Assert.Equal("cậu bấm Dừng", r.StopReason);
            Assert.Equal(ReviewRun.Next.Finish, r.AfterTurn(S(0), null));
            Assert.Null(new ReviewRun().Estimate(new ReviewStatus { Total = 5, Pending = 2, PendingBytes = 1000 }));
        }

        [Fact]
        public void OnlyUnreadableFiles_EndsInOneTurn()
        {
            W("hong.docx", "không phải zip"); W("m.rvt", "x"); W("cu.doc", "x");
            All(out var last);
            Assert.Equal("done", last["state"]);
            Assert.Equal(ReviewRun.Next.Finish, new ReviewRun().AfterTurn(_tools.ReviewedThisTurn(), null));
            foreach (var n in new[] { "hong.docx", "m.rvt", "cu.doc" }) Assert.Contains(n, _reports.Single());
        }

        [Fact]
        public void LockedFile_TriedAgainBeforeReporting()
        {
            W("a.dwg", "x"); W("b.dwg", "x");
            int a = 0, b = 0;
            _tools.CadReader = f =>
            {
                if (f.EndsWith("a.dwg")) { if (++a == 1) throw new FolderException("khóa"); return new CadDrawing(); }
                b++;
                throw new FolderException("khóa");
            };
            All(out _);
            Assert.Equal((1, 1), (a, b));                                 // lỗi nội dung: thử lại vô ích
            string p = W("mo.txt", "đang mở");
            using (new FileStream(p, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                if (OperatingSystem.IsWindows())
                {
                    _tools.NewTurn();
                    All(out _);
                    Assert.Contains("đã thử lại vẫn không được", _reports.Last());
                }
            }
            _tools.NewTurn();
            Assert.Equal("đang mở", OperatingSystem.IsWindows() ? All(out _)["mo.txt"] : "đang mở");
        }
    }
}
