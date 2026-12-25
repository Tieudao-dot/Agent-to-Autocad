using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-13 đến FB-29 của docs/sua-loi-0.9.18.md: phần không cần AutoCAD.</summary>
    public class Feedback0918SecondTests : IDisposable
    {
        private readonly string _dir = Directory.CreateTempSubdirectory("cc-fb2").FullName;
        public void Dispose() => Directory.Delete(_dir, true);

        // ---- FB-23

        private static List<RuleCheck.Seg> Walls(int n, int seed, double size)
        {
            var rnd = new Random(seed);
            var res = new List<RuleCheck.Seg>();
            for (int i = 0; i < n; i++)
            {
                double x = (rnd.NextDouble() - 0.5) * size, y = (rnd.NextDouble() - 0.5) * size;
                double angle = rnd.Next(4) * Math.PI / 4 + (rnd.NextDouble() - 0.5) * 0.05;   // gần song song, có khi lệch hơn 2 độ
                double len = rnd.Next(12) == 0 ? 20000 + rnd.NextDouble() * 60000 : 200 + rnd.NextDouble() * 8000;
                if (rnd.Next(5) == 0) { x = Math.Round(x / 1400) * 1400; y = Math.Round(y / 1400) * 1400; angle = 0; }   // khoảng cách bằng nhau
                res.Add(new RuleCheck.Seg { Ax = x, Ay = y, Bx = x + len * Math.Cos(angle), By = y + len * Math.Sin(angle) });
            }
            return res;
        }

        [Theory]
        [InlineData(1, 60000)]
        [InlineData(2, 150000)]
        [InlineData(3, 400000)]
        [InlineData(4, 20000)]
        public void Corridors_found_on_the_grid_are_those_found_by_comparing_every_pair(int seed, double size)
        {
            var segs = Walls(900, seed, size);
            foreach (double req in new[] { 900.0, 1400.0, 3000.0 })
            {
                double min = Math.Max(0.35 * req, 300), max = req * 3, overlap = Math.Min(1000, 0.5 * req);
                var all = RuleCheck.OppositePairs(segs, min, max, overlap, null);
                var grid = RuleCheck.OppositePairs(segs, min, max, overlap, new RuleCheck.SegGrid(segs, max).Near);
                Assert.NotEmpty(all);
                Assert.Equal(all.OrderBy(k => k.Key), grid.OrderBy(k => k.Key));
            }
        }

        [Fact]
        public void Lines_too_long_for_the_grid_are_still_compared()
        {
            var segs = new List<RuleCheck.Seg>
            {
                new RuleCheck.Seg { Ax = 0, Ay = 0, Bx = 5e6, By = 0 },
                new RuleCheck.Seg { Ax = 4e6, Ay = 1200, Bx = 4.01e6, By = 1200 },
            };
            Assert.Single(RuleCheck.OppositePairs(segs, 490, 4200, 700, new RuleCheck.SegGrid(segs, 4200).Near));
        }

        [Fact]
        public void A_big_drawing_is_checked_in_reasonable_time()
        {
            var set = new Rule { Id = "1", Object = "hành lang", Param = "chiều rộng", Op = ">=", Value = 1.4, Unit = "m" };
            set.Layers.Add("W");
            var shapes = new List<VShape>();
            for (int i = 0; i < 30000; i++)
            {
                double x = i % 200 * 6000, y = i / 200 * 1700;
                shapes.Add(new VShape { Handle = i.ToString("X"), Layer = "W", Type = "LINE", Pts = { new[] { x, y }, new[] { x + 5000, y } }, Min = new[] { x, y }, Max = new[] { x + 5000, y } });
            }
            var sw = Stopwatch.StartNew();
            var rep = RuleCheck.Run(shapes, new[] { set });
            Assert.Empty(rep.Unchecked);
            Assert.True(rep.Passed + rep.Violations.Count > 0);
            Assert.True(sw.Elapsed.TotalSeconds < 20, sw.Elapsed.ToString());   // so từng cặp: 900 triệu lần
        }

        // ---- FB-17

        [Fact]
        public void Only_the_plugins_own_logs_older_than_the_limit_are_removed()
        {
            var now = DateTime.Now;
            void F(string name, int days) { var p = Path.Combine(_dir, name); File.WriteAllText(p, "x"); File.SetLastWriteTime(p, now.AddDays(-days)); }
            F("claudecad-20261201.log", 23); F("sidecar-20261201.log", 23); F("selftest-1.txt", 20);
            F("claudecad-20261224.log", 0); F("sidecar-20261215.log", 9); F("ghi-chu.txt", 100);
            Assert.Equal(3, Logger.CleanOld(now, _dir));
            Assert.Equal(new[] { "claudecad-20261224.log", "ghi-chu.txt", "sidecar-20261215.log" }, Directory.GetFiles(_dir).Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal));
        }

        // ---- FB-16

        [Fact]
        public void Opening_a_drawing_leaves_no_empty_chat_file()
        {
            var store = new ChatStore(_dir);
            Assert.True(store.Save(new ChatTranscript { DrawingKey = "k", DrawingName = "Drawing1" }));
            Assert.Empty(Directory.GetFiles(_dir));
        }

        [Fact]
        public void Anything_chosen_or_said_is_kept_and_a_cleared_chat_overwrites_its_file()
        {
            var store = new ChatStore(_dir);
            var t = new ChatTranscript { DrawingKey = "k", Skills = new List<string> { "a" } };
            store.Save(t);
            Assert.Equal(new[] { "a" }, store.Load("k", "").Skills);
            t.Skills = null;
            store.Save(t);   // file đã có: ghi đè, không để nội dung cũ sống lại
            Assert.Null(store.Load("k", "").Skills);
            store.Save(new ChatTranscript { DrawingKey = "k2", AutoDecide = true });
            Assert.True(store.Load("k2", "").AutoDecide);
        }

        [Fact]
        public void Empty_chats_left_by_earlier_versions_are_removed_and_nothing_else()
        {
            var now = DateTime.Now;
            string F(ChatTranscript t, double days = 5)
            {
                var f = Path.Combine(_dir, ChatTranscript.FileNameFor(t.DrawingKey));
                File.WriteAllText(f, t.ToJson());
                File.SetLastWriteTime(f, now.AddDays(-days));
                return f;
            }
            string empty = F(new ChatTranscript { DrawingKey = "unsaved:1", DrawingName = "Drawing1" });
            string selfTest = F(new ChatTranscript { DrawingKey = "c:/tmp/selftest.dwg", DrawingName = "selftest.dwg" });
            var said = new ChatTranscript { DrawingKey = "unsaved:2", DrawingName = "Drawing1" };
            said.Entries.Add(new ChatEntry { Role = "user", Text = "vẽ phòng" });
            var twoTabs = new ChatTranscript { DrawingKey = "tabs" };
            twoTabs.Tabs.Add(new ChatTranscript { DrawingKey = "tabs" });
            var keep = new List<string>
            {
                F(said),
                F(twoTabs),
                F(new ChatTranscript { DrawingKey = "notes", Notes = "nhà 3 tầng" }),
                F(new ChatTranscript { DrawingKey = "project", ProjectId = "p1" }),
                F(new ChatTranscript { DrawingKey = "folder", WorkFolder = "D:/A" }),
                F(new ChatTranscript { DrawingKey = "skills", Skills = new List<string>() }),
                F(new ChatTranscript { DrawingKey = "readonly", ReadOnly = true }),
                F(new ChatTranscript { DrawingKey = "auto", AutoDecide = true }),
                F(new ChatTranscript { DrawingKey = "asked", HistoryAsked = true }),
                F(new ChatTranscript { DrawingKey = "today" }, 0.1),
            };
            string broken = Path.Combine(_dir, "chat-hong.json"), backup = Path.Combine(_dir, "chat-1.json" + ChatStore.BeforeTabs), other = Path.Combine(_dir, "khac.json");
            foreach (var f in new[] { broken, backup, other }) { File.WriteAllText(f, "{}"); File.SetLastWriteTime(f, now.AddDays(-9)); keep.Add(f); }

            Assert.Equal(2, new ChatStore(_dir).CleanBlank(now));
            Assert.False(File.Exists(empty));
            Assert.False(File.Exists(selfTest));
            foreach (var f in keep) Assert.True(File.Exists(f), f);
            Assert.Equal(0, new ChatStore(Path.Combine(_dir, "khong-co")).CleanBlank(now));
        }

        // ---- FB-25

        [Fact]
        public void The_index_is_packed_and_an_old_plain_one_is_still_read()
        {
            string json = "{\"v\":1,\"t\":\"" + string.Concat(Enumerable.Range(0, 2000).Select(i => "Điều " + i + ". Hành lang thoát nạn rộng tối thiểu 1,4 m. ")) + "\"}";
            var data = FolderIndex.Pack(json);
            Assert.Equal(json, FolderIndex.Unpack(data, out bool packed));
            Assert.True(packed);
            Assert.True(data.Length * 4 < System.Text.Encoding.UTF8.GetByteCount(json));
            Assert.Equal(json, FolderIndex.Unpack(System.Text.Encoding.UTF8.GetBytes(json), out packed));
            Assert.False(packed);
        }

        // ---- FB-10

        [Fact]
        public void A_computed_number_that_comes_back_a_hair_off_is_the_same_number()
        {
            foreach (double v in new[] { 12.345, 33333.335, 0.005, -7.125, 1e6 + 0.015 })
            {
                Assert.Equal(DrawingSnapshot.N(v), DrawingSnapshot.N(v + 1e-9));
                Assert.Equal(DrawingSnapshot.N(v), DrawingSnapshot.N(v - 1e-9));
            }
            Assert.NotEqual(DrawingSnapshot.N(10), DrawingSnapshot.N(10.02));
        }

        // ---- FB-9

        [Fact]
        public void A_handle_used_up_with_nothing_behind_it_is_not_a_change_an_object_is()
        {
            var ok = SelfTestRules.CheckUntouched("Drawing1.dwg", "244", "245", 0, 0, 0, 0, new List<string>());
            Assert.True(ok.Ok);
            Assert.Contains("244 → 245", ok.Detail);
            var bad = SelfTestRules.CheckUntouched("Drawing1.dwg", "244", "245", 0, 0, 0, 0, new List<string> { "244 AcDbXrecord trong AcDbDictionary" });
            Assert.False(bad.Ok);
            Assert.Contains("AcDbXrecord", bad.Detail);
            Assert.False(SelfTestRules.CheckUntouched("Drawing1.dwg", "244", "245", 0, 0, 0, 5, new List<string>()).Ok);   // DBMOD đổi
            var own = SelfTestRules.CheckUntouched("Drawing1.dwg", "244", "245", 0, 0, 0, 0, new List<string>(), new List<string> { "MARKUPASSISTMODE" });
            Assert.True(own.Ok);   // thấy thật trên AutoCAD 2024: AutoCAD tự ghi khi đổi bản vẽ
            Assert.Contains("MARKUPASSISTMODE", own.Detail);
            Assert.False(SelfTestRules.CheckUntouched("a.dwg", "244", "246", 0, 0, 0, 0, new List<string> { "245 AcDbXrecord" }, new List<string> { "MARKUPASSISTMODE" }).Ok);
            Assert.False(SelfTestRules.CheckUntouched("Drawing1.dwg", "244", "245", 0, 0, 0, 0).Ok);                       // không tra được
        }

        // ---- FB-30

        [Fact]
        public void The_base_already_attached_is_recognised_in_an_unsaved_drawing_too()
        {
            string file = Path.Combine(_dir, "khu-a", "KT.dwg"), other = Path.Combine(_dir, "khu-b", "KT.dwg"), template = Path.Combine(_dir, "mau", "acadiso.dwt");
            string rel = Path.Combine(".", "khu-a", "KT.dwg");
            Assert.True(BaseRef.IsSameFile(file, file, rel, template, null));       // đo thật: chưa lưu, Filename là file mẫu
            Assert.False(BaseRef.IsSameFile(file, other, file, null, _dir));        // đã nạp: chỉ tin file thật sự nạp
            Assert.True(BaseRef.IsSameFile(file, null, rel, null, _dir));           // chưa nạp, bản vẽ chưa lưu
            Assert.True(BaseRef.IsSameFile(file, null, rel, Path.Combine(_dir, "a.dwg"), "/khac"));   // chưa nạp, bản vẽ đã lưu
            Assert.True(BaseRef.IsSameFile(file, "", file, null, null));
            Assert.False(BaseRef.IsSameFile(other, null, rel, null, _dir));
            Assert.False(BaseRef.IsSameFile(file, null, null, null, _dir));
        }

        // ---- FB-31

        [Fact]
        public void The_extents_of_a_drawing_hold_the_whole_of_every_object()
        {
            var ents = new List<CadEntity>
            {
                new CadEntity { Type = "POLYLINE", Closed = true, P1 = new[] { 60.0, 10 }, P2 = new[] { 60.0, 10 }, Min = new[] { 60.0, 10 }, Max = new[] { 70.0, 20 } },
                new CadEntity { Type = "INSERT", P1 = new[] { 65.0, 15 }, Min = new[] { 64.5, 14.5 }, Max = new[] { 65.5, 52.5 } },
                new CadEntity { Type = "TEXT", P1 = new[] { 0.0, 0 }, Min = new[] { 0.0, -0.5 }, Max = new[] { 3.0, 0.5 } },
                new CadEntity { Type = "ARC", P1 = new[] { 1.0, 0 }, P2 = new[] { 0.0, 1 }, Min = new[] { -1.0, -1 }, Max = new[] { 1.0, 1 }, Radius = 1 },
                new CadEntity { Type = "CIRCLE", P1 = new[] { 5.0, 5 }, Radius = 7 },
                new CadEntity { Type = "INSERT", Xref = true, P1 = new[] { -500.0, 0 }, Min = new[] { -900.0, 0 }, Max = new[] { 0.0, 0 } },
                new CadEntity { Type = "PROXY", Min = new[] { -900.0, 0 }, Max = new[] { 0.0, 0 } },
                new CadEntity { Type = "MTEXT", P1 = new[] { 2.0, 2 }, Min = new[] { 1e20, 1e20 }, Max = new[] { -1e20, -1e20 } },   // khung bao rỗng của AutoCAD
                new CadEntity { Type = "OTHER", P1 = new[] { double.NaN, 0 } },
            };
            var (min, max) = CadProfile.Bounds(ents);
            Assert.Equal(new[] { -2.0, -2 }, min);
            Assert.Equal(new[] { 70.0, 52.5 }, max);
            Assert.Equal((null, null), CadProfile.Bounds(new List<CadEntity>()));
        }

        // ---- FB-32

        [Fact]
        public void A_file_that_is_not_there_is_not_called_secret_and_a_secret_name_tells_nothing()
        {
            string Why(string name) => Assert.Throws<FolderException>(() => FolderReader.ReadFile(Path.Combine(_dir, name))).Message;
            Assert.Contains("Không có file này", Why("khong-co.docx"));
            Assert.Contains("Không có file này", Why(Path.Combine("khong-co", "a.docx")));
            Directory.CreateDirectory(Path.Combine(_dir, "thu-muc.docx"));
            Assert.Contains("Không có file này", Why("thu-muc.docx"));
            string absent = Why("khoa.pem"), env = Why(".env");
            File.WriteAllText(Path.Combine(_dir, "khoa.pem"), "x");
            File.WriteAllText(Path.Combine(_dir, ".env"), "x");
            Assert.Contains("không được đọc", absent);
            Assert.Equal(absent, Why("khoa.pem"));   // có hay không cũng cùng một câu
            Assert.Equal(env, Why(".env"));
        }

        // ---- FB-27, FB-28, FB-29

        [Fact]
        public void Text_without_accents_keeps_everything_else()
        {
            Assert.Equal("Phong KHACH 1/A, Dien", TextMatch.Plain("Phòng KHÁCH 1/A, Điện"));
            Assert.Equal("Phong", TextMatch.Plain("Pho\u0300ng"));
            Assert.Equal("", TextMatch.Plain(null));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(90)]
        [InlineData(180)]
        [InlineData(270)]
        public void Margins_turn_with_the_page(int turn)
        {
            var paper = SheetRules.Paper(297, 420, 7.5, 20, 8, 21, turn);
            var m = SheetRules.TurnedMargins(7.5, 20, 8, 21, turn);
            Assert.Equal(-m.left, paper.MinX, 6);   // (0,0) là góc vùng in được
            Assert.Equal(-m.bottom, paper.MinY, 6);
            Assert.Equal(56.5, m.left + m.bottom + m.right + m.top, 6);
        }

        [Fact]
        public void An_inch_base_comes_with_a_warning_to_measure()
        {
            Assert.Equal(25.4, BaseRef.UnitScale(1, 4, out var note), 9);
            Assert.Contains("đo một kích thước đã biết", note);
            BaseRef.UnitScale(6, 4, out var metres);
            Assert.DoesNotContain("inch", metres);
        }
    }
}
