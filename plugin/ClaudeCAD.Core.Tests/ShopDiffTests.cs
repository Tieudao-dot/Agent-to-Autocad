using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>So hai lần trình và dọn lỗi an toàn nhiều file. "Bản vẽ" giả: nội dung file là khóa tra ra hình.</summary>
    [Collection("FolderGate")]
    public class ShopDiffTests : IDisposable
    {
        private readonly string _dir = FolderReaderTests.TestRoot("ccad-diff-");
        private readonly string _root;
        private readonly ShopStore _store;
        private readonly FolderTools _t;
        private readonly SheetStandard _std = new SheetStandard { TitleBlock = "KT" };
        private readonly Dictionary<string, FileShapes> _shapes = new Dictionary<string, FileShapes>();
        private readonly Dictionary<string, List<(string, string)>> _parts = new Dictionary<string, List<(string, string)>>();
        private TableData _table;

        public ShopDiffTests()
        {
            _root = Path.Combine(_dir, "du an");
            Directory.CreateDirectory(_root);
            _store = new ShopStore(Path.Combine(_dir, "p"), new[] { _root });
            _std.TitleTags["number"] = "SO"; _std.TitleTags["name"] = "TEN";
            FolderGate.Set(true);
            _t = new FolderTools(() => _root)
            {
                CadReader = Cad, ShapeReader = f => _shapes[File.ReadAllText(f)], Shop = () => _store, ProjectSheet = () => _std, TableReady = t => _table = t,
                SheetPlotter = (s, f, pdf, st) => File.WriteAllBytes(pdf, new UglyToad.PdfPig.Writer.PdfDocumentBuilder().Also(b => b.AddPage(UglyToad.PdfPig.Content.PageSize.A3, false)).Build()),
                AttachmentReader = f => _parts.TryGetValue(Path.GetFileName(f), out var l) ? l : new List<(string, string)>(),
            };
        }

        public void Dispose() { FolderGate.Set(false); foreach (var f in Directory.GetFiles(_dir, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal); try { Directory.Delete(_dir, true); } catch (IOException) { } }

        /// <summary>Hai tờ trong một file: T1 nhìn [0..1000], T2 nhìn [2000..3000].</summary>
        private CadDrawing Cad(string full)
        {
            string n = Path.GetFileNameWithoutExtension(full);
            var d = new CadDrawing { File = Path.GetFileName(full), Total = _shapes[File.ReadAllText(full)].Shapes.Count(s => s.Parent == null) };
            for (int i = 1; i <= 2; i++)
            {
                var s = new CadSheet { Name = "T" + i, Order = i, PaperW = 420, PaperH = 297, Total = 1 };
                double x = (i - 1) * 2000;
                s.Viewports.Add(new CadViewport { Scale = 100, Width = 100, Height = 100, Window = new[] { x, 0, x + 1000, 1000 } });
                s.Entities.Add(new CadEntity { Handle = "F" + i, Type = "INSERT", Block = "KT", Attributes = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("SO", n + "-" + i), new KeyValuePair<string, string>("TEN", "Tờ " + i) } });
                d.Sheets.Add(s);
            }
            return d;
        }

        private static VShape Line(string h, double x1, double y1, double x2, double y2, string layer = "TUONG") => new VShape
        { Handle = h, Type = "LINE", Layer = layer, Pts = { new[] { x1, y1 }, new[] { x2, y2 } }, Min = new[] { Math.Min(x1, x2), Math.Min(y1, y2) }, Max = new[] { Math.Max(x1, x2), Math.Max(y1, y2) } };
        private static VShape Text(string h, double x, double y, string t) => new VShape { Handle = h, Type = "TEXT", Layer = "CHU", Text = t, Insert = new[] { x, y }, TextHeight = 250, Min = new[] { x, y }, Max = new[] { x + 50, y + 10 } };
        private static FileShapes Of(params VShape[] s) => new FileShapes { Shapes = s.ToList() };
        private void Save(string file, string key, FileShapes s) { _shapes[key] = s; File.WriteAllText(Path.Combine(_root, file), key); }
        private Dictionary<string, object> Run(string tool, string json) => _t.Run(tool, new Params(tool, JsonCodec.ParseObject(json)));
        private static List<string> L(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) ? ((List<object>)v).Select(x => x.ToString()).ToList() : new List<string>();
        private string Submit(string more = "") { Run("folder_sheets", "{}"); Run("folder_submit", "{\"date\":\"24/12/2026\"" + more + "}"); _t.ShowSubmitPlan(); return (string)Run("folder_submit", "{\"action\":\"run\"}")["package"]; }
        private static Dictionary<string, object> Row(Dictionary<string, object> r, string n) => ((List<object>)r["changed_sheets"]).Cast<Dictionary<string, object>>().Single(x => (string)x["number"] == n);

        [Fact]
        public void Compare_SaysWhichSheetChanged_AndRemindsOfTheRevision()
        {
            Save("A.dwg", "a1", Of(Line("1", 0, 0, 100, 0), Text("2", 2100, 100, "D10a200"), Line("3", 2100, 500, 2200, 500)));
            Save("B.dwg", "b1", Of(Line("1", 0, 0, 100, 0)));
            string first = Submit();
            // A: thép trên tờ 2 đổi chữ, thêm một nét; nét "1" xóa đi vẽ lại y như cũ
            Save("A.dwg", "a2", Of(Line("9", 0, 0, 100, 0), Text("2", 2100, 100, "D12a150"), Line("3", 2100, 500, 2200, 500), Line("A", 2110, 520, 2150, 520)));
            var r = Run("folder_submit", "{\"action\":\"compare\"}");
            Assert.Equal(first, r["from"]);
            Assert.Equal(new[] { "A-1", "B-1", "B-2" }, L(r, "unchanged").OrderBy(x => x));
            var row = Row(r, "A-2");
            Assert.Equal((1, 1, 0), (row["added"], row["changed"], row["removed"]));
            Assert.Equal("sửa chữ \"D10a200\" → \"D12a150\" (layer CHU) [2]", L(row, "changes")[0]);
            Assert.Equal(new[] { "A-2" }, L(r, "changed_without_revision"));
            Assert.Equal(2, _table.Rows.Count);
            Run("folder_sheets", "{\"action\":\"revise\",\"sheets\":[\"A-2\"],\"date\":\"25/12/2026\",\"text\":\"đổi thép\"}");
            Assert.Empty(L(Run("folder_submit", "{\"action\":\"compare\"}"), "changed_without_revision"));

            // hai hồ sơ với nhau: bản vẽ sửa tiếp sau đó không ảnh hưởng
            string second = Submit(",\"sheets\":[\"A-1\",\"A-2\"]");
            Assert.NotEqual(first, second);
            Save("A.dwg", "a3", Of());
            r = Run("folder_submit", "{\"action\":\"compare\",\"from\":\"" + first + "\",\"with\":\"" + second + "\"}");
            Assert.Equal(1, Row(r, "A-2")["changed"]);
            Assert.Equal(new[] { "A-1" }, L(r, "unchanged"));
            Assert.Equal(new[] { "B-1", "B-2" }, L(r, "not_compared"));   // không có trong hồ sơ sau: không được gọi là giữ nguyên
            Assert.Throws<ToolException>(() => Run("folder_submit", "{\"action\":\"compare\",\"from\":\"" + first + "\",\"with\":\"" + first + "\"}"));
            Assert.Throws<ToolException>(() => Run("folder_submit", "{\"action\":\"compare\",\"from\":\"..\"}"));
        }

        [Fact]
        public void Compare_ReportsChangedBases_TamperedPackages_AndNeverGuesses()
        {
            Save("A.dwg", "a1", Of(Line("1", 0, 0, 100, 0)));
            Save("B.dwg", "b1", Of(Line("1", 0, 0, 100, 0)));
            string nen = Path.Combine(_root, "nen.png"); File.WriteAllText(nen, "x");
            _parts["A.dwg"] = new List<(string, string)> { ("nen.png", nen) };
            Run("folder_sheets", "{}");
            string pack = Path.Combine(_store.Folder, FolderTools.SubmitFolder, Submit());
            File.WriteAllText(nen, "y");
            var cut = Of(Line("1", 0, 0, 100, 0)); cut.Incomplete = "đọc 1 / 9 đối tượng";
            Save("B.dwg", "b2", cut);
            var r = Run("folder_submit", "{\"action\":\"compare\"}");
            Assert.Contains("nen.png", Assert.Single(L(r, "bases_changed")));
            Assert.Equal(new[] { "B-1", "B-2" }, L(r, "not_compared"));
            Assert.Equal(new[] { "A-1", "A-2" }, L(r, "unchanged"));
            string copy = Path.Combine(pack, "DWG", "A.dwg");
            File.SetAttributes(copy, FileAttributes.Normal); _shapes["sửa trộm"] = Of(); File.WriteAllText(copy, "sửa trộm");
            Assert.Contains(L(Run("folder_submit", "{\"action\":\"compare\"}"), "notes"), n => n.Contains("đã bị sửa sau khi trình"));
        }

        [Fact]
        public void Diff_ComparesWholeBlocks_IgnoresBases_AndMergesRegions()
        {
            VShape block = new VShape { Handle = "B", Type = "OTHER", Block = "COT", Layer = "COT", Insert = new[] { 5.0, 5 }, Min = new[] { 0.0, 0 }, Max = new[] { 10.0, 10 } };
            VShape In(string h, double x, string xref = null) { var l = Line("B>" + h, x, 0, x, 10); l.Parent = block; l.InXref = xref; return l; }
            Assert.Empty(ShopDiff.Compare(Of(block, In("1", 1), In("2", 2)), Of(block, In("8", 2), In("9", 1))));   // chỉ đổi thứ tự và handle bên trong
            Assert.Equal("changed", Assert.Single(ShopDiff.Compare(Of(block, In("1", 1), In("2", 2)), Of(block, In("1", 1), In("2", 3)))).Kind);
            Assert.Empty(ShopDiff.Compare(Of(block, In("1", 1, "n.dwg")), Of(block, In("1", 7, "n.dwg"))));
            // hai nét y nhau, xóa một: vẫn thấy
            Assert.Equal("removed", Assert.Single(ShopDiff.Compare(Of(Line("1", 0, 0, 9, 0), Line("2", 0, 0, 9, 0)), Of(Line("1", 0, 0, 9, 0)))).Kind);
            var a = new VShape { Handle = "D", Type = "DIM", Layer = "D", Content = "", Min = new[] { 0.0, 0 }, Max = new[] { 1.0, 1 } };
            var b = new VShape { Handle = "D", Type = "DIM", Layer = "D", Content = "200", Min = a.Min, Max = a.Max };
            Assert.Single(ShopDiff.Compare(Of(a), Of(b)));   // số ghi đè bằng tay
            var reg = ShopDiff.Regions(new[] { new double[] { 0, 0, 1, 1 }, new double[] { 10, 0, 11, 1 }, new double[] { 4, 0, 6, 1 }, new double[] { 100, 0, 101, 1 } }, 5);
            Assert.Equal(2, reg.Count);
            Assert.Contains(reg, x => x[0] == 0 && x[2] == 11);
        }

        // ---------------------------------------------------------------- dọn lỗi an toàn

        private static VShape Poly(string h, bool closed, params double[] xy)
        {
            var s = new VShape { Handle = h, Type = "POLY", Layer = "TUONG", Closed = closed };
            for (int i = 0; i < xy.Length; i += 2) s.Pts.Add(new[] { xy[i], xy[i + 1] });
            s.Min = new[] { s.Pts.Min(p => p[0]), s.Pts.Min(p => p[1]) }; s.Max = new[] { s.Pts.Max(p => p[0]), s.Pts.Max(p => p[1]) };
            return s;
        }

        [Fact]
        public void SafeFix_TakesOnlyCertainThings()
        {
            var e = new FileEdit();
            Assert.True(FolderTools.FindSafe(Of(
                Line("1", 0, 0, 100, 0), Line("2", 100, 0, 0, 0), Line("3", 0, 0, 100, 0),           // ba nét chồng nhau, một nét vẽ ngược
                Line("4", 0, 0, 100, 0, "DIM"),                                                       // khác layer: để nguyên
                Line("5", 500, 500, 500, 500),
                Text("6", 700, 700, "A"), Text("7", 700, 700, "A"),                                   // chữ trùng: người dùng tự xem
                Poly("8", false, 200, 200, 300, 200, 300, 300, 200, 200),
                Poly("9", false, 400, 200, 460, 200, 460, 300, 400, 205),                             // hở 5 mm: không chắc
                Line("A", 0, 900, 100, 900), Line("B", 100.5, 900, 200, 900)), e));                   // hở 0,5 mm: không đụng
            Assert.Equal(new[] { "2", "3", "5" }, e.Erase.Keys.OrderBy(x => x));
            Assert.Equal("1", e.Erase["2"]);
            Assert.Equal("", e.Erase["5"]);
            Assert.Equal(new[] { "8" }, e.Close);
            Assert.Equal("xóa 2 nét trùng, xóa 1 nét dài gần 0, đóng 1 polyline đã khép", e.Text);
        }

        [Fact]
        public void SafeFix_NeverErasesEveryCopy_OnABigDrawing()
        {
            var all = new List<VShape>();
            var rnd = new Random(7);
            for (int i = 0; i < 700; i++)
            {
                double x = rnd.Next(0, 50) * 100, y = rnd.Next(0, 50) * 100, w = rnd.Next(1, 20) * 100;
                for (int k = 0; k <= i % 3; k++) all.Add(k == 1 ? Line(all.Count.ToString("X"), x + w, y, x, y) : Line(all.Count.ToString("X"), x, y, x + w, y));
            }
            var e = new FileEdit();
            Assert.True(FolderTools.FindSafe(new FileShapes { Shapes = all }, e));
            string Key(VShape s) => s.Min[0] + "," + s.Min[1] + "," + s.Max[0];
            var left = all.Where(s => !e.Erase.ContainsKey(s.Handle)).Select(Key).ToList();
            Assert.Equal(all.Select(Key).Distinct().OrderBy(x => x), left.OrderBy(x => x));   // mỗi chỗ còn đúng một nét
        }

        [Fact]
        public void SafeFix_GoesThroughTheCard_KeepsCopies_AndRejectsAWrongWrite()
        {
            Save("A.dwg", "a1", Of(Line("1", 0, 0, 100, 0), Line("2", 0, 0, 100, 0)));
            Save("B.dwg", "b1", Of(Line("1", 0, 0, 100, 0)));
            Save("C.dwg", "c1", Of(Line("1", 0, 0, 100, 0), Line("2", 0, 0, 100, 0)));
            Save("D.dwg", "d1", Of(Line("1", 0, 0, 100, 0), Line("2", 0, 0, 100, 0)));
            _shapes["sạch"] = Of(Line("1", 0, 0, 100, 0));
            _shapes["mất"] = Of();
            _t.SheetEditor = (src, dst, e) =>
            {
                string n = e.File;
                if (n == "D.dwg") { e.Kept.Add("2 nằm trên layer đang khóa"); File.WriteAllText(dst, "d1"); return; }
                e.Gone[""] = 1;
                File.WriteAllText(dst, n == "C.dwg" ? "mất" : "sạch");   // C: AutoCAD ghi thiếu một nét
            };
            Run("folder_sheets", "{}");
            Assert.Throws<ToolException>(() => Run("folder_edit", "{\"fix_safe\":[\"all\"],\"set_all\":{\"name\":\"x\"}}"));
            var plan = Run("folder_edit", "{\"fix_safe\":[\"all\"]}");
            Assert.Equal(3, plan["files"]);
            Assert.Throws<ToolException>(() => Run("folder_edit", "{\"action\":\"run\"}"));
            Assert.Contains("A.dwg: xóa 1 nét trùng", _t.ShowEditPlan());
            var r = Run("folder_edit", "{\"action\":\"run\"}");
            Assert.Equal(1, r["written"]);
            Assert.Equal(new[] { "sạch", "b1", "c1", "d1" }, new[] { "A", "B", "C", "D" }.Select(f => File.ReadAllText(Path.Combine(_root, f + ".dwg"))));
            Assert.Contains(L(r, "results"), x => x.StartsWith("D.dwg: kept") && x.Contains("layer đang khóa"));
            Run("folder_edit", "{\"restore\":\"" + r["backup"] + "\"}"); _t.ShowEditPlan(); Run("folder_edit", "{\"action\":\"run\"}");
            Assert.Equal("a1", File.ReadAllText(Path.Combine(_root, "A.dwg")));
        }
    }

    internal static class TestExt { public static T Also<T>(this T x, Action<T> f) { f(x); return x; } }
}
