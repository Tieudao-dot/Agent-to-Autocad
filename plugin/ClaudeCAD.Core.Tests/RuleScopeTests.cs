using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-15 đợt 3 (block lồng nhau, nền, trang in) và đợt 4 (khoảng cách giữa đối tượng, mật độ theo diện tích).</summary>
    public class RuleScopeTests
    {
        private static Rule R(string obj, string param, string op, double v, string unit, params string[] layers)
        {
            var r = new Rule { Id = obj + param, Object = obj, Param = param, Op = op, Value = v, Unit = unit };
            r.Layers.AddRange(layers);
            return r;
        }
        private static VShape Line(string h, string layer, double x1, double y1, double x2, double y2) => new VShape { Handle = h, Layer = layer, Type = "LINE", Pts = { new[] { x1, y1 }, new[] { x2, y2 } }, Min = new[] { Math.Min(x1, x2), Math.Min(y1, y2) }, Max = new[] { Math.Max(x1, x2), Math.Max(y1, y2) } };
        private static VShape Dev(string h, string name, double x, double y, string layer = "TB", double size = 200) => new VShape { Handle = h, Layer = layer, Type = "OTHER", Block = name, Insert = new[] { x, y }, Min = new[] { x, y }, Max = new[] { x + size, y + size } };
        private static VShape Text(string h, string text, double x, double y, double height = 250, string layer = "CHU") => new VShape { Handle = h, Layer = layer, Type = "TEXT", Text = text, TextHeight = height, Insert = new[] { x, y }, Min = new[] { x, y }, Max = new[] { x + 1000, y + height } };
        private static VShape Room(string h, double x, double y, double w, double d, string layer = "PHONG") => new VShape { Handle = h, Layer = layer, Type = "POLY", Closed = true, Pts = { new[] { x, y }, new[] { x + w, y }, new[] { x + w, y + d }, new[] { x, y + d } }, Min = new[] { x, y }, Max = new[] { x + w, y + d } };
        private static BlockItem Item(VShape s, BlockContent c = null, Affine2? m = null) => new BlockItem { Shape = s, Content = c, Matrix = m ?? Affine2.Identity };
        private static BlockContent Block(string name, params BlockItem[] items) { var c = new BlockContent { Name = name }; c.Items.AddRange(items); return c; }
        private static Affine2 At(double x, double y, double scale = 1, double deg = 0) { double a = deg * Math.PI / 180, c = Math.Cos(a) * scale, s = Math.Sin(a) * scale; return new Affine2(c, s, -s, c, x, y); }
        private static ObjectMap Map(string obj, string block = null, string layer = null, string shape = "") => new ObjectMap { Object = obj, Blocks = block == null ? new List<string>() : new List<string> { block }, Layers = layer == null ? new List<string>() : new List<string> { layer }, Shape = shape };

        // ------------------------------------------------------------ block lồng nhau

        [Fact]
        public void NestedBlocks_CoordinatesLayersAndPlace()
        {
            var door = Block("CUA-1", Item(Line("a", "0", 0, 0, 800, 0)));
            var floor = Block("TANG-1", Item(Dev("d", "CUA-1", 1000, 0, "A-DOOR", 800), door, At(1000, 0)), Item(Line("w", "A-WALL", 0, 0, 5000, 0)));
            var r = NestedShapes.Expand(new[] { Item(Dev("F", "TANG-1", 10000, 0, "0"), floor, At(10000, 0, 1, 90)) }, 100);
            Assert.Equal(new[] { "F", "F>d", "F>w", "F>d>a" }, r.Shapes.Select(s => s.Handle));
            Assert.Equal(4, r.Total);
            var leaf = r.Shapes[3];
            Assert.Equal("A-DOOR", leaf.Layer);                                  // layer 0 theo chỗ chèn
            Assert.Equal(new[] { 10000.0, 1000, 10000, 1800 }, leaf.Pts.SelectMany(p => p).Select(v => Math.Round(v, 6)));
            Assert.Equal(("trong block TANG-1", "trong block CUA-1"), (r.Shapes[1].Place, leaf.Place));
            Assert.Null(r.Shapes[0].Place);
            Assert.Equal("F", NestedShapes.Top(leaf.Handle));
        }

        [Fact]
        public void ViolationsInXref_AreCountedApart_AndDoNotCrowdOutTheDrawing()
        {
            VShape Door(string h, bool xref) { var s = Dev(h, "CUA", 0, 0, "A-DOOR", 800); s.ReadOnly = xref; return s; }
            var rule = R("cửa", "chiều rộng", ">=", 900, "mm", "A-DOOR");
            var shapes = Enumerable.Range(0, 60).Select(i => Door("X" + i, true)).Concat(new[] { Door("A1", false), Door("A2", false) }).ToList();
            var rep = RuleCheck.Run(shapes, new[] { rule });
            Assert.Equal((2, 60), (rep.Own, rep.InXref));                                     // gồm cả phần không liệt kê
            Assert.Equal((10, 10), (rep.Omitted, rep.OmittedInXref));
            Assert.Equal(2, rep.Violations.Count(v => !v.ReadOnly));                          // nền nhiều lỗi vẫn thấy đủ lỗi của bản vẽ
            string sum = RuleCheck.Summary(rep, "PCCC", "cả bản vẽ");
            Assert.Contains("2 vi phạm của bản vẽ, 60 trong bản vẽ nền", sum);
            Assert.Equal("2 vi phạm quy tắc (thêm 50 trong bản vẽ nền)", RuleCheck.Title(rep.Violations));
            Assert.Equal("50 vi phạm quy tắc trong bản vẽ nền", RuleCheck.Title(rep.Violations.Where(v => v.ReadOnly).ToList()));
            Assert.Equal("2 vi phạm quy tắc", RuleCheck.Title(rep.Violations.Where(v => !v.ReadOnly).ToList()));
            var ai = RuleGate.ForClaude(rep, "PCCC", null, null, new[] { "A1" }, false);
            Assert.Equal((2, 50), ((int)ai["violations_left"], (int)ai["in_attached_drawings"]));
            var first = (Dictionary<string, object>)((List<object>)ai["violations"])[0];
            Assert.Null(first["read_only"]);                                                  // lỗi của bản vẽ đứng trước
        }

        [Theory]
        [InlineData(899, 1)]
        [InlineData(900, 0)]
        public void DoorInsideABlock_IsMeasuredOnce_AndSaysWhere(double width, int violations)
        {
            var door = Block("CUA-1", Item(Line("a", "A-DOOR", 0, 0, width, 0)), Item(Room("b", 0, 0, 50, 50, "A-DOOR")));
            var floor = Block("TANG-1", Item(Dev("d", "CUA-1", 0, 0, "A-DOOR", width), door));
            var shapes = NestedShapes.Expand(new[] { Item(Dev("F", "TANG-1", 0, 0, "0"), floor) }, 100).Shapes;
            var rep = RuleCheck.Run(shapes, new[] { R("cửa", "chiều rộng", ">=", 900, "mm", "A-DOOR"), R("cửa", "số lượng", "=", 1, "cái", "A-DOOR") });
            Assert.Equal(violations, rep.Violations.Count);                      // nét bên trong cửa không thành "cửa" thứ hai
            Assert.Equal(2, rep.Checked);
            if (violations > 0) { Assert.Contains("(trong block TANG-1)", rep.Violations[0].Message); Assert.False(rep.Violations[0].ReadOnly); }
        }

        [Fact]
        public void EveryInsertCounts_AndTheTurnOwnsWhatItInserted()
        {
            var room = Block("WC", Item(Dev("b", "BINH", 0, 0)));
            var shapes = NestedShapes.Expand(new[] { Item(Dev("1", "WC", 0, 0), room), Item(Dev("2", "WC", 9000, 0), room, At(9000, 0)) }, 100).Shapes;
            var rep = RuleCheck.Run(shapes, new[] { R("bình", "số lượng", ">=", 3, "cái") }, maps: new[] { Map("bình", "BINH") });
            Assert.StartsWith("Có 2 bình", Assert.Single(rep.Violations).Message);
            var width = RuleCheck.Run(shapes, new[] { R("bình", "chiều rộng", ">=", 300, "mm") }, maps: new[] { Map("bình", "BINH") }).Violations;
            Assert.True(RuleGate.FromTurn(width[0], new HashSet<string> { "1" }, null));
            Assert.False(RuleGate.FromTurn(width[1], new HashSet<string> { "1" }, null));
            Assert.Contains("handle 1;", RuleGate.FixLine(width[0]));            // CAD chỉ dùng được handle của chỗ chèn
            Assert.Contains("every insert", RuleGate.FixLine(width[0]));
        }

        [Fact]
        public void ScaledMirroredAndStretchedInserts()
        {
            var arc = new VShape { Handle = "p", Layer = "L", Type = "POLY", Closed = true, Pts = { new[] { 0.0, 0 }, new[] { 200.0, 0 } }, Bulges = new List<double> { 1, 1 }, Min = new[] { 0.0, -100 }, Max = new[] { 200.0, 100 } };
            var circle = new VShape { Handle = "c", Layer = "L", Type = "CIRCLE", Center = new[] { 50.0, 0 }, Radius = 10, Min = new[] { 40.0, -10 }, Max = new[] { 60.0, 10 } };
            var c = Block("B", Item(arc), Item(circle), Item(Text("t", "A", 0, 0, 100)));
            VShape[] Put(Affine2 m) => NestedShapes.Expand(new[] { Item(Dev("I", "B", 0, 0), c, m) }, 50).Shapes.Skip(1).ToArray();
            var twice = Put(new Affine2(-2, 0, 0, 2, 0, 0));                     // đối xứng, tỷ lệ 2
            Assert.Equal(-1, twice[0].Bulges[0]);
            Assert.Equal(Math.PI * 200 * 200, RuleCheck.Measure(twice[0], "area").Value, 3);
            Assert.Equal((20.0, -100.0, 200.0), (twice[1].Radius, twice[1].Center[0], twice[2].TextHeight));
            var wide = Put(new Affine2(3, 0, 0, 1, 0, 0));                       // kéo dẹt: tròn không còn là tròn
            Assert.Equal("OTHER", wide[1].Type);
            Assert.Equal(new[] { 120.0, 180.0 }, new[] { wide[1].Min[0], wide[1].Max[0] });
            Assert.InRange(RuleCheck.Measure(wide[0], "area").Value, 3 * Math.PI * 1e4 * 0.98, 3 * Math.PI * 1e4);
        }

        [Fact]
        public void Limits_DirectObjectsFirst_XrefLast_TotalIsHonest()
        {
            var nen = Block("KT", Enumerable.Range(0, 50).Select(i => Item(Line("x" + i, "W", 0, i, 1, i))).ToArray());
            nen.XrefFile = "KT.dwg"; nen.Unread = 1000;
            var blk = Block("B", Enumerable.Range(0, 10).Select(i => Item(Line("b" + i, "W", 0, i, 1, i))).ToArray());
            var r = NestedShapes.Expand(new[] { Item(Dev("X", "KT", 0, 0), nen), Item(Dev("I", "B", 0, 0), blk), Item(Line("d", "W", 0, 0, 1, 0)) }, 20);
            Assert.Equal(20, r.Shapes.Count);
            Assert.Equal(3 + 10 + 1050, r.Total);
            Assert.Equal(10, r.Shapes.Count(s => s.Place == "trong block B"));
            Assert.Equal(7, r.Shapes.Count(s => s.ReadOnly));
        }

        [Fact]
        public void DeepNesting_AndMissingXref_AreSaidOutLoud()
        {
            BlockContent c = Block("DAY", Item(Line("z", "W", 0, 0, 1, 0)));
            for (int i = 0; i < 12; i++) c = Block("B" + i, Item(Dev("i" + i, "B", 0, 0), c));
            var lost = new BlockContent { Name = "KT", XrefFile = "KT.dwg", Problem = "chưa nạp hoặc không tìm thấy file" };
            var r = NestedShapes.Expand(new[] { Item(Dev("1", "B", 0, 0), c), Item(Dev("2", "KT", 0, 0), lost) }, 1000);
            Assert.Contains(r.Notes, n => n.StartsWith("Nền KT.dwg: chưa nạp"));
            Assert.Contains(r.Notes, n => n.Contains("quá 8 cấp"));
        }

        [Fact]
        public void ManyInserts_StayFast()
        {
            var c = Block("B", Enumerable.Range(0, 100).Select(i => Item(Line("b" + i, "W", 0, i, 1, i))).ToArray());
            var sw = Stopwatch.StartNew();
            var r = NestedShapes.Expand(Enumerable.Range(0, 5000).Select(i => Item(Dev("I" + i, "B", i, 0), c, At(i, 0))), 60000);
            Assert.Equal(60000, r.Shapes.Count);
            Assert.Equal(505000, r.Total);
            Assert.True(sw.ElapsedMilliseconds < 5000, sw.ElapsedMilliseconds + " ms");
        }

        // ------------------------------------------------------------ nền (xref)

        private static List<VShape> WithXref(double gap, bool wallInModel)
        {
            var nen = Block("KT-T1", Item(Line("a", "KT-T1|A-WALL", 0, 0, 10000, 0)), Item(wallInModel ? Text("t", "x", 0, 0) : Line("b", "KT-T1|A-WALL", 0, gap, 10000, gap)));
            nen.XrefFile = "KT-T1.dwg";
            var items = new List<BlockItem> { Item(Dev("X", "KT-T1", 0, 0, "A-WALL"), nen) };
            if (wallInModel) items.Add(Item(Line("m", "A-WALL", 0, gap, 10000, gap)));
            return NestedShapes.Expand(items, 100).Shapes;
        }

        [Fact]
        public void Xref_LayersMatchWithoutThePrefix_ReportedOnly_KeySurvivesAReload()
        {
            var rule = R("hành lang", "chiều rộng", ">=", 1400, "mm", "A-WALL");
            var v = Assert.Single(RuleCheck.Run(WithXref(1399, false), new[] { rule }).Violations);
            Assert.True(v.ReadOnly);
            Assert.EndsWith("(trong nền KT-T1.dwg)", v.Message);
            var again = WithXref(1399, false);
            foreach (var s in again.Where(s => s.Parent != null)) s.Handle = "X>FF" + s.Handle;   // nạp lại nền: handle bên trong đổi
            Assert.Equal(RuleGate.Key(v), RuleGate.Key(RuleCheck.Run(again, new[] { rule }).Violations.Single()));
            Assert.False(Assert.Single(RuleCheck.Run(WithXref(1300, true), new[] { rule }).Violations).ReadOnly);   // một bên là tường của bản vẽ này: sửa được
        }

        [Fact]
        public void XrefInsertItself_IsNotAnObject() =>
            Assert.Contains("không có đối tượng", RuleCheck.Run(new[] { WithXref(1, false)[0] }, new[] { R("cửa", "chiều rộng", ">=", 1, "mm", "A-WALL") }).Unchecked.Single().Value);

        // ------------------------------------------------------------ trang in

        [Fact]
        public void Sheets_TextInPaperSize_CountOnlyWhenModelHasNone_NoOtherMeasure()
        {
            VShape Sheet(VShape s) { s.Layout = "A1"; s.PaperMm = 1; return s; }
            var text = R("chữ", "chiều cao chữ", ">=", 2.5, "mm", "CHU");
            var rep = RuleCheck.Run(new[] { Text("m", "MODEL", 0, 0, 250), Sheet(Text("p", "KHUNG TÊN", 0, 0, 2)) }, new[] { text }, 1, 100);
            var v = Assert.Single(rep.Violations);
            Assert.Contains("trên layout A1", v.Message);
            Assert.Equal("A1", v.Layout);
            Assert.Empty(RuleGate.Marks(rep.Violations, new VShape[0], 1, 100));
            var count = R("cửa", "số lượng", "=", 1, "cái", "TB");
            Assert.Empty(RuleCheck.Run(new[] { Dev("1", "CUA", 0, 0), Sheet(Dev("2", "CUA", 0, 0)) }, new[] { count }).Violations);   // ký hiệu ở bảng chú thích
            Assert.Empty(RuleCheck.Run(new[] { Sheet(Dev("2", "KHUNG", 0, 0)) }, new[] { count }).Violations);
            Assert.Single(RuleCheck.Run(new[] { Sheet(Dev("2", "CUA", 0, 0)) }, new[] { R("cửa", "chiều rộng", ">=", 900, "mm", "TB") }).Unchecked);
        }

        // ------------------------------------------------------------ đợt 4: khoảng cách

        [Theory]
        [InlineData("khoảng cách", null)]
        [InlineData("khoảng cách giữa các đầu báo", null)]
        [InlineData("khoảng cách tối đa", null)]
        [InlineData("khoang cach toi da", null)]
        [InlineData("khoảng cách tới cửa thoát nạn", "cửa thoát nạn")]
        [InlineData("Khoảng cách đến tường gần nhất", "tường")]
        [InlineData("khoang cach toi tuong", "tuong")]
        [InlineData("khoảng cách tối đa tới đầu báo", null)]
        [InlineData("diện tích mỗi cái trong phòng ngủ", "phòng ngủ")]
        [InlineData("diện tích bảo vệ của một đầu báo", "phòng")]
        [InlineData("mật độ", "phòng")]
        [InlineData("diện tích", null)]
        public void Target_OfTheRule(string param, string target) => Assert.Equal(target, RuleLogic.Target(R("đầu báo", param, "<=", 9, "m")));

        [Fact]
        public void ParamKey_NewKindsDoNotStealOldOnes()
        {
            Assert.Equal(new[] { "gap", "gap", "width", "density", "density", "area", "area", "width", "length" },
                new[] { "khoảng cách tới cửa rộng", "khoảng cách", "khoảng cách thông thủy", "mật độ", "diện tích mỗi cái", "diện tích mỗi phòng", "diện tích", "chiều rộng", "chiều dài" }.Select(RuleLogic.ParamKey));
        }

        [Theory]
        [InlineData(9000, 0)]
        [InlineData(9001, 1)]
        [InlineData(10000, 1)]
        public void Detectors_NearestNeighbour(double apart, int violations)
        {
            var map = new[] { Map("đầu báo", "DB") };
            var rep = RuleCheck.Run(new[] { Dev("1", "DB", 0, 0), Dev("2", "DB", apart, 0), Text("n", "DB1", 10, 10, layer: "TB") }, new[] { R("đầu báo", "khoảng cách", "<=", 9, "m") }, maps: map);
            Assert.Equal(violations, rep.Violations.Count);                      // một cặp, báo một lần
            if (apart == 10000) { Assert.Equal("Đầu báo cách đầu báo gần nhất 10 m, yêu cầu ≤ 9 m, thừa 1 m", rep.Violations[0].Message); Assert.Equal(new[] { "1", "2" }, rep.Violations[0].Handles); }
        }

        [Fact]
        public void Distance_AtLeast_Duplicates_AndSingle()
        {
            var map = new[] { Map("đầu phun", "DP") };
            RuleCheckReport Run(string op, double v, params VShape[] s) => RuleCheck.Run(s, new[] { R("đầu phun", "khoảng cách", op, v, "m") }, maps: map);
            Assert.Single(Run(">=", 1.8, Dev("1", "DP", 0, 0), Dev("2", "DP", 1500, 0), Dev("3", "DP", 9000, 0)).Violations);
            // chèn trùng chỗ: cái trùng không che mất hàng xóm thật
            Assert.Equal(2, Run("<=", 4, Dev("1", "DP", 0, 0), Dev("2", "DP", 0, 0), Dev("3", "DP", 5000, 0)).Violations.Count);
            Assert.Contains("chỉ có 1", Run("<=", 4, Dev("1", "DP", 0, 0)).Unchecked.Single().Value);
        }

        [Fact]
        public void Distance_ToAnotherGroup_AndToWalls()
        {
            var maps = new[] { Map("bình", "BINH"), Map("cửa thoát", "CUA"), Map("tường", null, "A-WALL", "line") };
            var shapes = new[] { Dev("b1", "BINH", 0, 0), Dev("b2", "BINH", 50000, 0), Dev("c", "CUA", 3000, 4000), Line("w", "A-WALL", -5000, 700, 60000, 700) };
            var rep = RuleCheck.Run(shapes, new[] { R("bình", "khoảng cách tới cửa thoát", "<=", 20, "m") }, maps: maps);
            var v = Assert.Single(rep.Violations);
            Assert.Equal(new[] { "b2", "c" }, v.Handles);
            Assert.Equal(1, rep.Passed);
            Assert.Contains(rep.Notes, n => n.Contains("đường thẳng"));
            Assert.Equal(2, RuleCheck.Run(shapes, new[] { R("bình", "khoảng cách tới tường", "<=", 0.5, "m") }, maps: maps).Violations.Count);   // vuông góc tới nét tường, không phải tới đầu mút
            Assert.Contains("chưa xác định \"cửa thoát\"", RuleCheck.Run(shapes, new[] { R("bình", "khoảng cách tới cửa thoát", "<=", 20, "m") }, maps: maps.Take(1).ToList()).Unchecked.Single().Value);
        }

        [Fact]
        public void Gap_BetweenWallsStillWorks()
        {
            var rep = RuleCheck.Run(new[] { Line("a", "W", 0, 0, 9000, 0), Line("b", "W", 0, 1399, 9000, 1399) }, new[] { R("lối đi", "khoảng cách", ">=", 1.4, "m", "W") });
            Assert.True(Assert.Single(rep.Violations).Gap);
        }

        [Fact]
        public void SecondObject_IsAskedForToo_AndKeepsRulesApart()
        {
            var set = new RuleSet { Id = "s", Name = "PCCC" };
            set.Rules.Add(R("bình", "khoảng cách tới cửa thoát", "<=", 20, "m"));
            set.Rules.Add(R("bình", "khoảng cách tới tường", "<=", 1, "m"));
            var shapes = new List<VShape> { Dev("1", "BINH", 0, 0) };
            var names = ObjectMatch.Inventory(shapes);
            Assert.Equal(new[] { "bình", "cửa thoát", "tường" }, ObjectMatch.Needed(set, shapes, names, null));
            Assert.Contains("bình: khoảng cách tới cửa thoát", ObjectMatch.ForAi(set, new List<string> { "cửa thoát" }, names));
            RuleLogic.MarkConflicts(set.Rules);
            Assert.All(set.Rules, r => Assert.Null(r.Conflict));
        }

        // ------------------------------------------------------------ đợt 4: mật độ

        private static RuleCheckReport Dense(string op, double m2, int items, double areaM2, params VShape[] more)
        {
            var l = new List<VShape> { Room("P", 0, 0, 10000, areaM2 * 100) };
            for (int i = 0; i < items; i++) l.Add(Dev("b" + i, "BINH", 500 + i * 100, 500));
            l.AddRange(more);
            return RuleCheck.Run(l, new[] { R("bình", "diện tích mỗi cái trong phòng", op, m2, "m2") }, maps: new[] { Map("bình", "BINH"), Map("phòng", null, "PHONG", "closed") });
        }

        [Theory]
        [InlineData(120, 2, 1)]    // 120 m², 1 bình / 50 m²: cần 3
        [InlineData(120, 3, 0)]
        [InlineData(100, 2, 0)]
        [InlineData(100.001, 2, 1)]
        [InlineData(50, 1, 0)]
        public void Density_AtLeast(double area, int items, int violations) => Assert.Equal(violations, Dense("<=", 50, items, area).Violations.Count);

        [Fact]
        public void Density_MessageNamesTheRoom()
        {
            var v = Assert.Single(Dense("<=", 50, 2, 120, Text("t1", "12,5", 100, 100, 900), Text("t2", "KHO 01", 200, 200, 300), Text("t3", "ghi chú", 200, 900, 100)).Violations);
            Assert.Equal("Phòng \"KHO 01\" 120 m2 có 2 bình, cần ít nhất 3 (1 cái / 50 m2)", v.Message);
            Assert.Equal("P", v.Handles[0]);
            Assert.True(RuleGate.FromTurn(v, new HashSet<string>(), new[] { "TB" }));   // lượt vừa xóa một bình
        }

        [Fact]
        public void Density_AtMost_SmallRoomMayHaveOne()
        {
            Assert.Empty(Dense(">=", 12, 2, 30).Violations);
            Assert.Contains("tối đa 2", Dense(">=", 12, 3, 30).Violations.Single().Message);
            Assert.Empty(Dense(">=", 12, 1, 8).Violations);
        }

        [Fact]
        public void Density_WallMounted_Outside_MissingBoundary_WrongUnit()
        {
            Assert.Empty(Dense("<=", 50, 0, 50, Dev("m", "BINH", -100, 2000)).Violations);     // đặt sát tường, lệch 100 mm ngoài nét
            var far = Dense("<=", 50, 0, 50, Dev("m", "BINH", -2000, 2000));
            Assert.Single(far.Violations);
            Assert.Contains(far.Notes, n => n.StartsWith("1 bình nằm ngoài"));
            var maps = new[] { Map("bình", "BINH"), Map("phòng", null, "PHONG") };
            var open = new[] { Dev("b", "BINH", 0, 0), Line("l", "PHONG", 0, 0, 1, 1) };
            Assert.Contains("thiếu ranh giới phòng", RuleCheck.Run(open, new[] { R("bình", "mật độ", "<=", 50, "m2") }, maps: maps).Unchecked.Single().Value);
            Assert.Contains("diện tích mỗi cái", RuleCheck.Run(open, new[] { R("bình", "mật độ", ">=", 1, "cái") }, maps: maps).Unchecked.Single().Value);
        }

        [Fact]
        public void Density_RoomInXref_CanStillBeFixedHere()
        {
            var nen = Block("KT", Item(Room("p", 0, 0, 10000, 12000, "KT|PHONG")));
            nen.XrefFile = "KT.dwg";
            var shapes = NestedShapes.Expand(new[] { Item(Dev("X", "KT", 0, 0), nen), Item(Dev("b", "BINH", 5, 5)) }, 100).Shapes;
            var v = RuleCheck.Run(shapes, new[] { R("bình", "mật độ", "<=", 50, "m2") }, maps: new[] { Map("bình", "BINH"), Map("phòng", null, "PHONG") }).Violations.Single();
            Assert.False(v.ReadOnly);
            Assert.Contains("trong nền KT.dwg", v.Message);
        }

        // FB-34: phòng 100 m² và một bình trong nền; "ở đây" = vẽ trong bản vẽ đang mở
        private static (RuleCheckReport rep, List<VShape> shapes) RoomAndOneInXref(params VShape[] here)
        {
            var nen = Block("KT", Item(Room("p", 0, 0, 10000, 10000, "KT|PHONG")), Item(Dev("n", "BINH", 5000, 5000, "KT|TB")));
            nen.XrefFile = "KT.dwg";
            var items = new List<BlockItem> { Item(Dev("X", "KT", 0, 0), nen) };
            items.AddRange(here.Select(s => Item(s)));
            var shapes = NestedShapes.Expand(items, 200).Shapes;
            return (RuleCheck.Run(shapes, new[] { R("bình", "mật độ", "<=", 30, "m2") }, maps: new[] { Map("bình", "BINH"), Map("phòng", null, "PHONG") }), shapes);   // cần 4
        }

        [Fact]
        public void Density_AllInXref_BelongsToTheXref_AndGetsNoMark()
        {
            var (rep, shapes) = RoomAndOneInXref();
            Assert.Equal((0, 1), (rep.Own, rep.InXref));
            Assert.True(Assert.Single(rep.Violations).ReadOnly);
            Assert.Empty(RuleGate.Marks(rep.Violations, shapes, 1, 100));
        }

        [Fact]
        public void Density_OneDevicePlacedHere_TheRoomCountsForThisDrawing()
        {
            var (rep, shapes) = RoomAndOneInXref(Dev("b", "BINH", 2000, 2000));
            Assert.Equal((1, 0), (rep.Own, rep.InXref));
            Assert.Contains("có 2 bình", rep.Violations.Single().Message);
            Assert.Single(RuleGate.Marks(rep.Violations, shapes, 1, 100));
        }

        [Fact]
        public void Density_RoomDrawnHere_AlwaysCountsForThisDrawing()
        {
            var (rep, shapes) = RoomAndOneInXref(Room("q", 20000, 0, 10000, 10000));   // phòng ở đây chưa có bình nào
            Assert.Equal((1, 1), (rep.Own, rep.InXref));
            Assert.Contains("có 0 bình", rep.Violations.Single(v => !v.ReadOnly).Message);
            Assert.Single(RuleGate.Marks(rep.Violations, shapes, 1, 100));   // chỉ phòng của bản vẽ này
        }

        [Fact]
        public void Density_ManyRoomsInXref_DoNotPushOutTheRoomsDrawnHere()
        {
            var nen = Block("KT", Enumerable.Range(0, 70).Select(i => Item(Room("p" + i, i * 20000, 50000, 10000, 10000, "KT|PHONG"))).Concat(new[] { Item(Dev("n", "BINH", 5000, 55000)) }).ToArray());
            nen.XrefFile = "KT.dwg";
            var shapes = NestedShapes.Expand(new[] { Item(Dev("X", "KT", 0, 0), nen), Item(Room("q", 0, 0, 10000, 10000)) }, 500).Shapes;
            var rep = RuleCheck.Run(shapes, new[] { R("bình", "mật độ", "<=", 30, "m2") }, maps: new[] { Map("bình", "BINH"), Map("phòng", null, "PHONG") });
            Assert.Equal((1, 70), (rep.Own, rep.InXref));
        }

        [Fact]
        public void Marks_OnlyWhatThisDrawingCanFix()
        {
            var rule = R("hành lang", "chiều rộng", ">=", 1400, "mm", "A-WALL");
            var inXref = WithXref(1300, false);
            Assert.Empty(RuleGate.Marks(RuleCheck.Run(inXref, new[] { rule }).Violations, inXref, 1, 100));
            var shared = WithXref(1300, true);   // một bên là tường của bản vẽ này
            Assert.Single(RuleGate.Marks(RuleCheck.Run(shared, new[] { rule }).Violations, shared, 1, 100));
        }

        [Fact]
        public void CurvedBoundary_AreaIsExact()
        {
            var half = new VShape { Type = "POLY", Closed = true, Pts = { new[] { 0.0, 0 }, new[] { 2000.0, 0 } }, Bulges = new List<double> { 1, 0 } };   // nửa hình tròn bán kính 1000
            Assert.Equal(Math.PI * 1e6 / 2, RuleCheck.Measure(half, "area").Value, 3);
            Assert.All(RuleCheck.Flatten(half), p => Assert.True(p[1] <= 1e-6));      // bulge dương, đi sang phải: cung võng xuống
        }

        [Fact]
        public void PrintAnyway_CountsAsAPrintRequest() => Assert.True(PrintIntent.Asked("Vẫn in PDF, giữ nguyên các vi phạm quy tắc."));
    }
}
