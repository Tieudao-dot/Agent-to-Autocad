using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Sửa nhiều file, ký hiệu trỏ tờ, chuỗi kích thước, giao cắt, đổi font (docs/ke-hoach-ve-shop.md, đợt 3).</summary>
    [Collection("FolderGate")]
    public class ShopEditTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "shop-" + Guid.NewGuid().ToString("N"));
        private readonly string _root;
        private readonly ShopStore _store;
        private readonly SheetStandard _std = new SheetStandard { TitleBlock = "KT" };
        private bool _breakWrite;

        public ShopEditTests()
        {
            _root = Path.Combine(_dir, "du an");
            Directory.CreateDirectory(_root);
            _store = new ShopStore(Path.Combine(_dir, "p"), new[] { _root });
            _std.TitleTags["number"] = "SO"; _std.TitleTags["name"] = "TEN"; _std.TitleTags["date"] = "NGAY";
            FolderGate.Set(true);
        }

        public void Dispose() { FolderGate.Set(false); try { Directory.Delete(_dir, true); } catch (IOException) { } }

        // "bản vẽ" giả: mỗi dòng "handle|tag=chữ|tag=chữ" hoặc "REF handle|tag|file|đích|chữ"
        private static CadDrawing Read(string full)
        {
            var d = new CadDrawing { File = Path.GetFileName(full) };
            var s = new CadSheet { Name = "T1" };
            foreach (var line in File.ReadAllLines(full))
            {
                var p = line.Split('|');
                var e = new CadEntity { Type = "INSERT", Handle = p[0].Replace("REF ", ""), Attributes = new List<KeyValuePair<string, string>>() };
                if (line.StartsWith("REF "))
                {
                    e.Block = "KH"; e.Attributes.Add(new KeyValuePair<string, string>(p[1], p[4]));
                    e.SheetRef = new Dictionary<string, object> { ["tag"] = p[1], ["file"] = p[2], ["handle"] = p[3], ["number"] = p[4] };
                }
                else { e.Block = "KT"; foreach (var a in p.Skip(1)) e.Attributes.Add(new KeyValuePair<string, string>(a.Split('=')[0], a.Split('=')[1])); }
                s.Entities.Add(e); s.Total++;
            }
            d.Sheets.Add(s);
            return d;
        }

        private void Write(string src, string dst, FileEdit e)
        {
            var lines = File.ReadAllLines(src);
            foreach (var b in e.Blocks)
                for (int i = 0; i < lines.Length; i++)
                {
                    var p = lines[i].Split('|');
                    if (p[0] == "REF " + b.Key) { p[4] = (string)b.Value.Values.Single(); lines[i] = string.Join("|", p); }
                    else if (p[0] == b.Key) lines[i] = p[0] + "|" + string.Join("|", p.Skip(1).Select(a => b.Value.TryGetValue(a.Split('=')[0], out var v) && !_breakWrite ? a.Split('=')[0] + "=" + v : a));
                }
            File.WriteAllLines(dst, lines);
        }

        private FolderTools Tools(params string[] open)
        {
            File.WriteAllText(Path.Combine(_root, "a.dwg"), "1|SO=KT-01|TEN=Mặt bằng|NGAY=1\nREF 9|TO|b.dwg|1|KT-02");
            File.WriteAllText(Path.Combine(_root, "b.dwg"), "1|SO=KT-02|TEN=Chi tiết|NGAY=1");
            File.WriteAllText(Path.Combine(_root, "c.dwg"), "1|SO=KT-03|TEN=Mặt cắt|NGAY=1");
            return new FolderTools(() => _root) { CadReader = Read, SheetEditor = Write, Shop = () => _store, ProjectSheet = () => _std, OpenFiles = () => new HashSet<string>(open.Select(o => Path.Combine(_root, o))) };
        }

        private static Dictionary<string, object> Run(FolderTools t, string tool, string json) => t.Run(tool, new Params(tool, JsonCodec.ParseObject(json)));
        private string Text(string f) => File.ReadAllText(Path.Combine(_root, f));

        [Fact]
        public void Edit_NeedsThePlanOnTheCard_ChangesFilesAndMarks_KeepsCopies_Restores()
        {
            var t = Tools();
            Run(t, "folder_sheets", "{\"action\":\"scan\"}");
            var plan = Run(t, "folder_edit", "{\"action\":\"plan\",\"changes\":[{\"number\":\"KT-02\",\"set\":{\"number\":\"KT-12\"}}]}");
            Assert.Equal(2, plan["files"]);     // b.dwg và ký hiệu trong a.dwg
            Assert.Contains("KT-02", Text("b.dwg"));
            Assert.Throws<ToolException>(() => Run(t, "folder_edit", "{\"action\":\"run\"}"));   // người dùng chưa thấy
            string card = t.ShowEditPlan();
            Assert.Contains("b.dwg", card); Assert.Contains("KT-12", card);
            var r = Run(t, "folder_edit", "{\"action\":\"run\"}");
            Assert.Equal(2, r["written"]);
            Assert.Contains("SO=KT-12", Text("b.dwg"));
            Assert.EndsWith("KT-12", Text("a.dwg").Trim());
            string stamp = (string)r["backup"];
            Assert.Contains("KT-02", File.ReadAllText(Path.Combine(_store.Folder, SheetBatch.BackupFolder, stamp, "b.dwg")));
            // bản sao và thư mục của plugin không bị quét thành tờ
            Assert.Equal(3, Run(t, "folder_sheets", "{\"action\":\"scan\"}")["count"]);
            Assert.Throws<ToolException>(() => Run(t, "folder_edit", "{\"action\":\"run\"}"));   // một lần đồng ý chỉ chạy một kế hoạch

            System.Threading.Thread.Sleep(1100);
            Run(t, "folder_edit", "{\"action\":\"plan\",\"restore\":\"" + stamp + "\"}");
            t.ShowEditPlan();
            Run(t, "folder_edit", "{\"action\":\"run\"}");
            Assert.Contains("SO=KT-02", Text("b.dwg"));
        }

        [Fact]
        public void Edit_ReportsOpenAndBusyFiles_ChangedSincePlan_AndBadWrites()
        {
            var t = Tools("c.dwg");
            Run(t, "folder_sheets", "{}");
            using (new FileStream(Path.Combine(_root, "b.dwg"), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var p = Run(t, "folder_edit", "{\"set_all\":{\"date\":\"2\"}}");
                Assert.Equal(1, p["files"]);
                Assert.Equal(2, ((List<object>)p["skipped"]).Count);
            }
            t.ShowEditPlan();
            File.SetLastWriteTimeUtc(Path.Combine(_root, "a.dwg"), DateTime.UtcNow.AddMinutes(1));
            Assert.Contains("changed", (string)((List<object>)Run(t, "folder_edit", "{\"action\":\"run\"}")["results"])[0]);

            _breakWrite = true;
            string before = Text("b.dwg");
            Run(t, "folder_edit", "{\"changes\":[{\"number\":\"KT-02\",\"set\":{\"date\":\"3\"}}]}");
            t.ShowEditPlan();
            var r = Run(t, "folder_edit", "{\"action\":\"run\"}");
            Assert.Equal(0, r["written"]);
            Assert.Equal(before, Text("b.dwg"));
            Assert.Empty(Directory.GetFiles(_root, "~ccad-*"));
        }

        [Fact]
        public void Edit_ReadOnlyChat_IsRefused_NewFileNeverOverwrites()
        {
            var t = Tools();
            Run(t, "folder_sheets", "{}");
            Assert.Throws<ToolException>(() => Run(t, "folder_edit", "{\"new_files\":[{\"file\":\"b.dwg\",\"template\":\"a.dwg\"}]}"));
            Assert.ThrowsAny<Exception>(() => Run(t, "folder_edit", "{\"new_files\":[{\"file\":\"../ngoai.dwg\",\"template\":\"a.dwg\"}]}"));
            Run(t, "folder_edit", "{\"new_files\":[{\"file\":\"moi/d.dwg\",\"template\":\"b.dwg\",\"set\":{\"number\":\"KT-04\"}}]}");
            t.ShowEditPlan();
            t.EditRefusal = () => "chỉ xem";
            Assert.Equal(ErrorCodes.ReadOnly, Assert.Throws<ToolException>(() => Run(t, "folder_edit", "{\"action\":\"run\"}")).Code);
            t.EditRefusal = null;
            Assert.Equal(1, Run(t, "folder_edit", "{\"action\":\"run\"}")["written"]);
            Assert.Contains("SO=KT-04", Text("moi/d.dwg"));
        }

        [Fact]
        public void Gate_CardOnly_AndReadActionsPass()
        {
            var p = new Dictionary<string, object> { ["action"] = "plan" };
            Assert.False(OutputGate.Applies("folder_edit", p));
            Assert.False(OutputGate.Applies("convert_fonts", null));
            p["action"] = "run"; Assert.True(OutputGate.Applies("folder_edit", p));
            Assert.True(OutputGate.Applies("plot_pdf", null));
            foreach (var tool in OutputGate.CardOnly)
            {
                Assert.NotNull(OutputGate.Refusal(tool, null, "x.dwg", _ => false, "sửa hết đi, đổi font luôn", "", null));
                Assert.Null(OutputGate.Refusal(tool, null, "x.dwg", _ => false, "", "", tool));
            }
        }

        private static PlanSeg Seg(double a, double b, double c, double d, string h = "1", string l = "A") => new PlanSeg { X1 = a, Y1 = b, X2 = c, Y2 = d, Handle = h, Layer = l };

        [Fact]
        public void Crossings_MatchBruteForce()
        {
            var rnd = new Random(7);
            PlanSeg R(int i, string l) { double x = rnd.Next(10000), y = rnd.Next(10000); return Seg(x, y, x + rnd.Next(-3000, 3000), y + rnd.Next(-3000, 3000), l + i, l); }
            var a = Enumerable.Range(0, 300).Select(i => R(i, "A")).ToList();
            var b = Enumerable.Range(0, 300).Select(i => R(i, "B")).Concat(new[] { Seg(0, 5000, 10000, 5000, "Bh", "B"), Seg(5000, 0, 5000, 10000, "Bv", "B") }).ToList();
            int want = a.Sum(x => b.Count(y => Crossings.Meet(x, y, out _) != null));
            var got = Crossings.Find(a, b, 0, 100000, out bool full);
            Assert.True(full);
            Assert.True(want > 100);
            Assert.Equal(want, got.Sum(c => c.Merged));
        }

        [Fact]
        public void Crossings_MergeDucts_Overlap_Levels()
        {
            var a = new[] { Seg(0, 0, 1000, 0, "1"), Seg(0, 100, 1000, 100, "2") };
            var b = new[] { Seg(500, -500, 500, 500, "3", "B"), Seg(600, -500, 600, 500, "4", "B") };
            Assert.Equal(4, Crossings.Find(a, b, 0, 99, out _).Count);
            Assert.Single(Crossings.Find(a, b, 150, 99, out _));
            Assert.True(Crossings.Find(a, new[] { Seg(400, 0, 700, 0, "5", "B") }, 0, 99, out _).Single().Overlap);
            Assert.Empty(Crossings.Find(a, new[] { Seg(1000, 0, 2000, 0, "5", "B") }, 0, 99, out _));   // nối đuôi
            var c = Crossings.Find(a, b, 150, 99, out _);
            Crossings.AttachLevels(c, new[] { new PlanText { X = 520, Y = 20, Text = "BOP +2.850" }, new PlanText { X = 530, Y = 0, Text = "D200" }, new PlanText { X = 9999, Y = 0, Text = "+3.000" } }, 500);
            Assert.Equal("BOP +2.850", c[0].Levels.Single().text.Text);
        }

        [Theory]
        [InlineData("+3.200", true)]
        [InlineData("±0.000", true)]
        [InlineData("Cao độ đáy ống: 2850", true)]
        [InlineData("EL. 12.5", true)]
        [InlineData("H=2.7", true)]
        [InlineData("D200", false)]
        [InlineData("1:100", false)]
        [InlineData("3200", false)]
        [InlineData("Phòng ngủ 1", false)]
        public void LevelText(string s, bool want) => Assert.Equal(want, Crossings.IsLevel(s));

        [Fact]
        public void DimStations_AxesAndWalls()
        {
            VShape L(string h, double x1, double y1, double x2, double y2) => new VShape { Handle = h, Type = "LINE", Pts = { new[] { x1, y1 }, new[] { x2, y2 } } };
            var axes = new List<VShape> { L("a", 0, 0, 0, 9000), L("b", 6000, 0, 6000, 9000), L("c", 3000, 0, 3000, 9000), L("n", 0, 0, 6000, 0) };
            var st = DimStations.Find(axes, true, null, -1000);
            Assert.Equal(new[] { 0.0, 3000, 6000 }, st.Select(s => s.At));
            Assert.All(st, s => Assert.Equal(0, s.Origin[1]));     // gióng từ đầu gần đường kích thước
            var wall = new VShape { Handle = "w", Type = "POLY", Closed = true, Pts = { new[] { 0.0, 0 }, new[] { 200, 0.0 }, new[] { 200, 5000.0 }, new[] { 0, 5000.0 } } };
            Assert.Equal(new[] { 0.0, 200, 3000 }, DimStations.Find(new List<VShape> { wall, axes[2] }, true, 2500, -1000).Select(s => s.At));
            Assert.Equal(new[] { 200.0, 3000 }, DimStations.Find(new List<VShape> { wall, axes[2] }, true, 2500, -1000, new[] { 100.0, 4000 }).Select(s => s.At));
        }

        [Fact]
        public void Segments_BulgeIsOnTheArc()
        {
            // nửa đường tròn bán kính 100, ngược chiều kim đồng hồ từ (100,0) sang (-100,0): qua (0,100)
            var s = new VShape { Handle = "p", Type = "POLY", Pts = { new[] { 100.0, 0 }, new[] { -100.0, 0 } }, Bulges = new List<double> { 1, 0 } };
            var g = Crossings.Segments(s);
            Assert.All(g, x => Assert.Equal(100, Math.Sqrt(x.X1 * x.X1 + x.Y1 * x.Y1), 6));
            Assert.Contains(g, x => Math.Abs(x.X2) < 1e-6 && Math.Abs(x.Y2 - 100) < 1e-6);
        }

        [Fact]
        public void LegacyMText_ToUnicode_ReplacesOnlyOldFonts()
        {
            string src = LegacyVietnamese.MTextMap("{\\f.VnTime|b1|i0|c0|p0;Tường xây}\\P{\\fArial|b0;D200}", VnEncoding.None, false);
            string to = LegacyVietnamese.ToUnicodeMText(src, VnEncoding.None, null, out bool unsure);
            Assert.False(unsure);
            Assert.Contains("\\fTimes New Roman|b1|i0|c0;Tường xây", to);
            Assert.Contains("\\fArial|b0;D200", to);
        }

        [Fact]
        public void Pointer_FollowsTheSheet_NotTheNumber()
        {
            var d = new ShopProject { Sheets = { new ShopSheet { Number = "KT-12", File = "b.dwg", Handle = "1", Block = "KT" } }, Pointers = { new SheetPointer { File = "a.dwg", Handle = "9", Tag = "TO", Value = "KT-02", TargetFile = "b.dwg", TargetHandle = "1", Number = "KT-02" } } };
            Assert.Contains(SheetScan.Check(d), i => i.code == "REF_MISMATCH");
            d = ShopProject.FromJson(JsonCodec.ParseObject(JsonCodec.Serialize(d.ToJson())));
            Assert.Equal("KT-12", d.Pointers[0].Find(d.Sheets).Number);
            d.Sheets.Clear();
            Assert.Contains(SheetScan.Check(d), i => i.code == "REF_LOST");
        }
    }
}
