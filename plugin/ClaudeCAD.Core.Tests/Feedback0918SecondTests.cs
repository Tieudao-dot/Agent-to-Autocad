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
