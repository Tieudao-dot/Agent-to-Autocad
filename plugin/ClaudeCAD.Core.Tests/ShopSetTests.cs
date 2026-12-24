using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Writer;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Lần sửa, trình duyệt, in cả bộ, cộng nhiều file, kiểm cả bộ (docs/ke-hoach-ve-shop.md, đợt 4 và 5).</summary>
    [Collection("FolderGate")]
    public class ShopSetTests : IDisposable
    {
        private readonly string _dir = FolderReaderTests.TestRoot("ccad-set-");
        private readonly string _root;
        private readonly ShopStore _store;
        private readonly FolderTools _t;
        private readonly SheetStandard _std = new SheetStandard { TitleBlock = "KT" };
        private readonly Dictionary<string, CadDrawing> _cad = new Dictionary<string, CadDrawing>();
        private readonly Dictionary<string, FileShapes> _shapes = new Dictionary<string, FileShapes>();
        private readonly Dictionary<string, FileQuantity> _qty = new Dictionary<string, FileQuantity>();
        private readonly List<string> _printed = new List<string>();
        private RuleSet _set;
        private TableData _table;

        public ShopSetTests()
        {
            _root = Path.Combine(_dir, "du an");
            Directory.CreateDirectory(_root);
            _store = new ShopStore(Path.Combine(_dir, "p"), new[] { _root });
            _std.TitleTags["number"] = "SO"; _std.TitleTags["name"] = "TEN"; _std.TitleTags["revision"] = "LS"; _std.TitleTags["checked"] = "KIEM";
            FolderGate.Set(true);
            _t = new FolderTools(() => _root)
            {
                CadReader = f => _cad[Path.GetFileName(f)], ShapeReader = f => _shapes[Path.GetFileName(f)], QuantityReader = (f, n, h) => _qty[Path.GetFileName(f)],
                Shop = () => _store, ProjectSheet = () => _std, RuleSetOfChat = () => _set, TableReady = t => _table = t, SheetPlotter = Plot,
            };
        }

        public void Dispose() { FolderGate.Set(false); if (Directory.Exists(_dir)) foreach (var f in Directory.GetFiles(_dir, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal); try { Directory.Delete(_dir, true); } catch (IOException) { } }

        private void Plot(ShopSheet s, string full, string pdf, string style)
        {
            if (s.Number == "KT-09") throw new IOException("in lỗi");
            _printed.Add(s.Number);
            var b = new PdfDocumentBuilder();
            var font = b.AddStandard14Font(UglyToad.PdfPig.Fonts.Standard14Fonts.Standard14Font.Helvetica);
            b.AddPage(PageSize.A3, false).AddText(s.Number, 12, new UglyToad.PdfPig.Core.PdfPoint(50, 50), font);
            File.WriteAllBytes(pdf, b.Build());
        }

        /// <summary>Một file một tờ, khung nhìn 1:scale nhìn vùng [0,0]–[1000,1000].</summary>
        private void Sheet(string file, string number, string name, double scale = 100, string rev = "0", string check = "x")
        {
            File.WriteAllText(Path.Combine(_root, file), file);
            var d = new CadDrawing { File = file };
            var s = new CadSheet { Name = "T1", PaperW = 420, PaperH = 297, Total = 1 };
            s.Viewports.Add(new CadViewport { Scale = scale, Width = 100, Height = 100, Window = new double[] { 0, 0, 1000, 1000 } });
            s.Entities.Add(new CadEntity { Handle = "F" + number.Length, Type = "INSERT", Block = "KT", Attributes = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("SO", number), new KeyValuePair<string, string>("TEN", name), new KeyValuePair<string, string>("LS", rev), new KeyValuePair<string, string>("KIEM", check) } });
            d.Sheets.Add(s);
            _cad[file] = d;
            var sh = new FileShapes();
            sh.Shapes.Add(new VShape { Handle = "A1", Type = "LINE", Layer = "TUONG", Pts = { new double[] { 100, 100 }, new double[] { 900, 100 } }, Min = new double[] { 100, 100 }, Max = new double[] { 900, 100 } });
            sh.Shapes.Add(new VShape { Handle = "D1", Type = "DIM", Layer = "DIM", Min = new double[] { 100, 200 }, Max = new double[] { 900, 250 }, Box = new List<double[]>() });
            _shapes[file] = sh;
        }

        private Dictionary<string, object> Run(string tool, string json) => _t.Run(tool, new Params(tool, JsonCodec.ParseObject(json)));
        private static List<string> L(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) ? ((List<object>)v).Select(x => x.ToString()).ToList() : new List<string>();
        private ShopSheet Get(string n) => _store.Load().Sheets.Single(s => s.Number == n);

        // ---------------------------------------------------------------- lần sửa, trình duyệt

        [Theory]
        [InlineData("", "1")]
        [InlineData("0", "1")]
        [InlineData("09", "10")]
        [InlineData("R9", "R10")]
        [InlineData("A", "B")]
        [InlineData("AZ", "BA")]
        [InlineData("Z", "AA")]
        [InlineData("lần đầu", null)]
        public void NextRevision(string now, string want) => Assert.Equal(want, ShopRecords.Next(now));

        [Fact]
        public void Revise_OnlyTheGivenSheet_SurvivesRescan_AndIsChecked()
        {
            Sheet("a.dwg", "KT-01", "Mặt bằng"); Sheet("b.dwg", "KT-02", "Mặt cắt");
            Run("folder_sheets", "{}");
            Run("folder_sheets", "{\"action\":\"revise\",\"sheets\":[\"KT-02\"],\"date\":\"2026-12-24\",\"text\":\"Sửa cửa\"}");
            Assert.Equal("1", ShopRecords.LastRevision(Get("KT-02")));
            Assert.Equal("", ShopRecords.LastRevision(Get("KT-01")));
            var r = Run("folder_sheets", "{}");
            Assert.Contains(L(r, "issues"), i => i.StartsWith("REVISION_MISMATCH") && i.Contains("KT-02"));
            Sheet("b.dwg", "KT-02", "Mặt cắt", rev: "1"); File.AppendAllText(Path.Combine(_root, "b.dwg"), "x");
            Assert.Empty(L(Run("folder_sheets", "{}"), "issues"));
            Assert.Equal(new object[] { "1", "24/12/2026", "Sửa cửa" }, ShopRecords.RevisionTable(Get("KT-02"), null).Rows.Single());
            Assert.Throws<ToolException>(() => Run("folder_sheets", "{\"action\":\"revise\",\"sheets\":[\"KT-02\"],\"date\":\"mai\",\"text\":\"x\"}"));
        }

        [Fact]
        public void SubmittalLog_KeepsEveryRound()
        {
            Sheet("a.dwg", "KT-01", "Mặt bằng"); Sheet("b.dwg", "KT-02", "Mặt cắt");
            Run("folder_sheets", "{}");
            Assert.Throws<ToolException>(() => Run("folder_sheets", "{\"action\":\"result\",\"sheets\":[\"KT-01\"],\"date\":\"2/1/2027\",\"status\":\"approved\"}"));
            Run("folder_sheets", "{\"action\":\"submit\",\"sheets\":[\"KT-01\"],\"date\":\"24/12/2026\",\"to\":\"Tư vấn\"}");
            Assert.NotEmpty(L(Run("folder_sheets", "{\"action\":\"submit\",\"sheets\":[\"KT-01\"],\"date\":\"25/12/2026\"}"), "notes"));   // lần trước chưa trả lời
            Run("folder_sheets", "{\"action\":\"result\",\"sheets\":[\"KT-01\"],\"date\":\"2/1/2027\",\"status\":\"revise\",\"text\":\"thiếu cao độ\"}");
            Run("folder_sheets", "{\"action\":\"submit\",\"sheets\":[\"KT-01\"],\"date\":\"5/1/2027\"}");
            var log = Run("folder_sheets", "{\"action\":\"log\"}");
            Assert.Equal(4, log["row_count"]);   // ba lần của KT-01 + KT-02 chưa trình
            Assert.Equal("Sửa, trình lại", _table.Rows[1][8]);
            Assert.Equal("Chờ trả lời", _table.Rows[2][8]);
            Assert.Equal("Chưa trình", _table.Rows[3][8]);
        }

        // ---------------------------------------------------------------- in cả bộ

        [Fact]
        public void Plot_InOrder_Merges_ReportsMissing_AsksBeforeOverwrite()
        {
            Sheet("a.dwg", "KT-10", "C"); Sheet("b.dwg", "KT-02", "B"); Sheet("c.dwg", "KT-01", "A");
            Run("folder_sheets", "{}");
            Assert.Equal(3, Run("folder_plot", "{\"action\":\"plan\"}")["count"]);
            Assert.Empty(_printed);
            Run("folder_plot", "{\"action\":\"run\"}");
            Assert.Equal(new[] { "KT-01", "KT-02", "KT-10" }, _printed);
            Assert.Equal(new[] { "KT-01.pdf", "KT-02.pdf", "KT-10.pdf" }, Directory.GetFiles(Path.Combine(_store.Folder, "PDF")).Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal));
            Assert.Throws<ToolException>(() => Run("folder_plot", "{\"action\":\"run\"}"));
            Run("folder_plot", "{\"action\":\"plan\"}");
            Assert.Contains("KT-02.pdf", _t.ShowPlotPlan());
            Run("folder_plot", "{\"action\":\"run\",\"overwrite\":true}");

            var r = Run("folder_plot", "{\"action\":\"run\",\"merge\":true,\"name\":\"Bo KT\"}");
            Assert.Equal(3, r["pages"]);
            using (var d = PdfDocument.Open((string)r["output"])) Assert.Equal(new[] { "KT-01", "KT-02", "KT-10" }, d.GetPages().Select(x => string.Concat(x.Letters.Select(l => l.Value))));

            File.Delete(Path.Combine(_root, "b.dwg"));
            var ex = Assert.Throws<ToolException>(() => Run("folder_plot", "{\"action\":\"run\",\"merge\":true,\"name\":\"Thieu\"}"));
            Assert.Contains("b.dwg", ex.Message);
        }

        [Fact]
        public void Plot_OneFailure_DoesNotMergeSilently()
        {
            Sheet("a.dwg", "KT-01", "A"); Sheet("b.dwg", "KT-09", "B");
            Run("folder_sheets", "{}");
            var r = Run("folder_plot", "{\"action\":\"run\",\"merge\":true}");
            Assert.False(r.ContainsKey("output"));
            Assert.Contains("KT-09", L(r, "not_printed").Single());
        }

        [Fact]
        public void Gate_Plot_NeedsTheRequest_AndTheCardForOverwrite()
        {
            Assert.NotNull(OutputGate.Refusal("folder_plot", null, "x.dwg", _ => false, "vẽ thêm cửa", "", null));
            Assert.Null(OutputGate.Refusal("folder_plot", null, "x.dwg", _ => false, "in cả bộ ra pdf", "", null));
            var p = new Dictionary<string, object> { ["overwrite"] = true };
            Assert.NotNull(OutputGate.OverwriteRefusal("folder_plot", p, null));
            Assert.Null(OutputGate.OverwriteRefusal("folder_plot", p, "folder_plot"));
            Assert.False(OutputGate.Applies("sheet_rules", new Dictionary<string, object> { ["action"] = "propose" }));
            Assert.NotNull(OutputGate.Refusal("sheet_rules", null, "x.dwg", _ => false, "lưu quy tắc", "", null));
        }

        // ---------------------------------------------------------------- khối lượng nhiều file

        private static CadEntity Door(string h) => new CadEntity { Type = "INSERT", Block = "CUA", Handle = h, Layer = "CUA" };

        [Fact]
        public void Quantities_SharedBaseOnce_NoTotalsWhenAFileIsIncomplete()
        {
            Sheet("a.dwg", "KT-01", "A"); Sheet("b.dwg", "KT-02", "B");
            foreach (var f in new[] { "nen.dwg", "long.dwg" }) File.WriteAllText(Path.Combine(_root, f), f);
            Run("folder_sheets", "{\"action\":\"scan\"}".Replace("scan", "show"));
            _store.Update(d => { d.ReplaceFile("a.dwg", new[] { new ShopSheet { Number = "KT-01", File = "a.dwg", Handle = "1" } }); d.ReplaceFile("b.dwg", new[] { new ShopSheet { Number = "KT-02", File = "b.dwg", Handle = "1" } }); });
            string nen = Path.Combine(_root, "nen.dwg"), lon = Path.Combine(_root, "long.dwg");
            _qty["a.dwg"] = new FileQuantity { Mm = 1, Entities = { Door("1"), Door("2") }, Bases = { ("nen", nen, false) } };
            _qty["b.dwg"] = new FileQuantity { Mm = 1000, Entities = { Door("1"), new CadEntity { Type = "LINE", Layer = "T", Length = 1.004 } }, Bases = { ("nen", nen, true) } };
            _qty["nen.dwg"] = new FileQuantity { Mm = 1, Entities = { Door("9"), new CadEntity { Type = "LINE", Layer = "T", Length = 1004 } }, Bases = { ("long", lon, true) } };   // nền overlay của nền: không hiện ở ngoài
            string g = "{\"groups\":[{\"name\":\"Cửa\",\"measure\":\"count\",\"blocks\":[\"CUA\"]},{\"name\":\"Tường\",\"measure\":\"length\",\"layers\":[\"T\"]}]";
            var r = Run("folder_quantities", g + "}");
            Assert.Equal("done", r["state"]);
            Assert.Equal(4.0, _table.Rows[0][3]);
            Assert.Equal(2.01, _table.Rows[1][3]);     // 1,004 + 1,004 rồi mới làm tròn
            Assert.True(_store.Load().Extra.ContainsKey("project_quantities"));
            Assert.Equal(2.01, TableData.FromJson((Dictionary<string, object>)_store.Load().Extra["project_quantities"]).Rows[1][3]);

            _qty["b.dwg"].Incomplete = "quá 150000 đối tượng"; File.AppendAllText(Path.Combine(_root, "b.dwg"), "x");
            r = Run("folder_quantities", g + "}");
            Assert.Equal("incomplete", r["state"]);
            Assert.False(r.ContainsKey("rows"));
            Assert.Contains("b.dwg", L(r, "not_read").Single());
            Assert.Equal("done", Run("folder_quantities", g + ",\"skip\":[\"b.dwg\"]}")["state"]);
        }

        // ---------------------------------------------------------------- kiểm cả bộ

        [Fact]
        public void Check_WithoutRules_NeverConcludesPass()
        {
            Sheet("a.dwg", "KT-01", "Mặt bằng");
            Run("folder_sheets", "{}");
            var r = Run("folder_check", "{}");
            Assert.Contains("KHÔNG kết luận", (string)r["conclusion"]);
            Assert.Equal(0, r["issues_total"]);
            Assert.Contains(L(r, "no_rule"), x => x.StartsWith("tỷ lệ cho phép"));
        }

        [Fact]
        public void Check_FindsSeededErrors_PerSheet_WithRuleAndSource_AndFollowsTheRuleFile()
        {
            Sheet("a.dwg", "KT-01", "Mặt bằng"); Sheet("b.dwg", "A2", "Mặt cắt", 75, check: ""); Sheet("c.dwg", "KT-03", "Trống"); Sheet("d.dwg", "KT-01", "Trùng");
            _shapes["c.dwg"].Shapes.Clear();
            _shapes["a.dwg"].Shapes.RemoveAll(s => s.Type == "DIM");
            Run("folder_sheets", "{}");
            Assert.Throws<ToolException>(() => Run("sheet_rules", "{\"action\":\"save\"}"));
            Run("sheet_rules", "{\"action\":\"propose\",\"rules\":{\"numbering\":[\"KT-##\"],\"required\":[\"checked\"],\"scales\":[50,\"1:100\"],\"dimensions\":[\"*mặt bằng*\"],\"sources\":{\"scales\":\"CDKT.pdf · trang 3\"}}}");
            Assert.Throws<ToolException>(() => Run("sheet_rules", "{\"action\":\"save\"}"));   // chưa hiện trên thẻ
            Assert.Contains("1:50", _t.ShowSheetRules());
            Run("sheet_rules", "{\"action\":\"save\"}");

            var r = Run("folder_check", "{}");
            Assert.StartsWith("Chưa đạt", (string)r["conclusion"]);
            Assert.Contains(L(r, "whole_set"), x => x.Contains("KT-01") && x.Contains("trùng"));
            string Of(string file) => string.Join("\n", ((List<object>)r["by_sheet"]).Cast<Dictionary<string, object>>().Where(x => (string)x["file"] == file).SelectMany(x => (List<object>)x["issues"]));
            Assert.Contains("phải có kích thước", Of("a.dwg"));
            Assert.Contains("không theo mẫu KT-##", Of("b.dwg")); Assert.Contains("1:75", Of("b.dwg")); Assert.Contains("CDKT.pdf · trang 3", Of("b.dwg")); Assert.Contains("\"checked\" của khung tên để trống", Of("b.dwg"));
            Assert.Contains("Tờ trống", Of("c.dwg"));
            Assert.Equal("", Of("d.dwg"));
            Assert.Contains(L(r, "no_rule"), x => x.StartsWith("khổ giấy"));

            // đổi file quy tắc thì kết quả đổi theo
            Run("sheet_rules", "{\"action\":\"propose\",\"rules\":{\"scales\":[50,75,100]}}"); _t.ShowSheetRules(); Run("sheet_rules", "{\"action\":\"save\"}");
            r = Run("folder_check", "{}");
            Assert.DoesNotContain("1:75", Of("b.dwg"));
        }

        [Fact]
        public void Check_DrawingRules_GoToTheSheetThatShowsThem()
        {
            Sheet("a.dwg", "KT-01", "Mặt bằng");
            _shapes["a.dwg"].Shapes.Add(new VShape { Handle = "T1", Type = "TEXT", Layer = "CHU", Text = "nhỏ", TextHeight = 100, Min = new double[] { 500, 500 }, Max = new double[] { 600, 600 }, Insert = new double[] { 500, 500 }, Box = new List<double[]> { new double[] { 500, 500 }, new double[] { 600, 500 }, new double[] { 600, 600 }, new double[] { 500, 600 } } });
            Run("folder_sheets", "{}");
            _set = new RuleSet { Id = "x", Name = "Bộ" };
            _set.Rules.Add(new Rule { Id = "1", Object = "chữ", Param = "chiều cao chữ", Op = ">=", Value = 2.5, Unit = "mm", Source = "Tiêu chuẩn.pdf", Layers = { "CHU" } });
            _set.Rules.Add(new Rule { Id = "2", Object = "ống", Param = "độ dốc", Kind = "note" });
            var r = Run("folder_check", "{}");
            var sheet = ((List<object>)r["by_sheet"]).Cast<Dictionary<string, object>>().Single();
            Assert.Contains(((List<object>)sheet["issues"]).Cast<string>(), x => x.Contains("Tiêu chuẩn.pdf"));
            Assert.Single(L(r, "check_by_eye"));
        }

        [Fact]
        public void SheetRules_FromAnotherMachine_AreNotUsedUntilApproved_AndBringTheStandard()
        {
            Sheet("a.dwg", "KT-01", "A");
            Run("folder_sheets", "{}");
            var other = new SheetRuleStore(Path.Combine(_dir, "may khac"), _root);
            other.Save(new SheetRules { Scales = { 50 }, Standard = "# Chuẩn\n" }, false);
            var r = Run("folder_check", "{}");
            Assert.Contains(L(r, "no_rule"), x => x.Contains("chưa được duyệt trên máy này"));
            Assert.Equal(0, r["issues_total"]);
            Assert.Throws<ToolException>(() => Run("sheet_rules", "{\"action\":\"propose\",\"rules\":{\"papers\":[\"A1\"]}}"));
            Run("sheet_rules", "{\"action\":\"propose\",\"from_file\":true}"); _t.ShowSheetRules(); Run("sheet_rules", "{\"action\":\"save\"}");
            Assert.Equal(1, Run("folder_check", "{}")["issues_total"]);
            Assert.Equal("# Chuẩn\n", File.ReadAllText(ProjectStandard.FilePath(_store.ProjectDir)));
            // máy khác sửa trong lúc chờ duyệt: không đè
            Run("sheet_rules", "{\"action\":\"propose\",\"rules\":{\"papers\":[\"A1\"]}}"); _t.ShowSheetRules();
            other.Save(new SheetRules { Scales = { 20 } }, false);
            Assert.Throws<ToolException>(() => Run("sheet_rules", "{\"action\":\"save\"}"));
            Assert.Equal(20, other.Read().Scales.Single());
        }

        [Fact]
        public void SheetRules_AreInvisibleToTheOldRuleReader()
        {
            new SheetRuleStore(Path.Combine(_dir, "p"), _root).Save(new SheetRules { Scales = { 50 } }, false);
            Assert.Empty(ProjectRules.ReadFolder(Path.Combine(_root, RuleExport.FolderName)));
        }

        // ---------------------------------------------------------------- góp ý PDF → tờ

        [Fact]
        public void Markup_Page_FindsItsSheet_OrSaysUnknown()
        {
            var d = new ShopProject { Sheets = { new ShopSheet { Number = "KT-01" }, new ShopSheet { Number = "KT-02" }, new ShopSheet { Number = "KT-03" } } };
            (string, double, double) W(string t, double x, double y) => (t, x, y);
            Assert.Equal("KT-02", PdfMarkups.SheetOf(new[] { W("xem", .1, .1), W("KT-01", .2, .1), W("KT-02", .9, .95) }, "bo.pdf", 5, d).Number);
            Assert.Equal("KT-01", PdfMarkups.SheetOf(new[] { W("KT", .9, .9), W("-", .91, .9), W("01", .92, .9) }, "bo.pdf", 5, d).Number);
            Assert.Null(PdfMarkups.SheetOf(new[] { W("KT-01", .2, .1), W("KT-02", .3, .1) }, "bo.pdf", 5, d));
            Assert.Equal("KT-03", PdfMarkups.SheetOf(new (string, double, double)[0], "KT-03_gop y.pdf", 1, d).Number);
            Assert.Null(PdfMarkups.SheetOf(new (string, double, double)[0], "KT-03.pdf", 2, d));
        }

        // ---------------------------------------------------------------- hoàn thiện sau đợt 5

        [Fact]
        public void History_SurvivesARenamedFile_AndAMissingOne()
        {
            Sheet("a.dwg", "KT-01", "Mặt bằng"); Sheet("b.dwg", "KT-02", "Mặt cắt");
            Run("folder_sheets", "{}");
            Run("folder_sheets", "{\"action\":\"submit\",\"sheets\":[\"KT-01\",\"KT-02\"],\"date\":\"24/12/2026\"}");
            File.Move(Path.Combine(_root, "a.dwg"), Path.Combine(_root, "moi.dwg")); _cad["moi.dwg"] = _cad["a.dwg"];
            string held = File.ReadAllText(Path.Combine(_root, "b.dwg")); File.Delete(Path.Combine(_root, "b.dwg"));
            var r = Run("folder_sheets", "{}");
            Assert.Contains(L(r, "notes"), n => n.Contains("KT-01") && n.Contains("moi.dwg"));
            Assert.Contains(L(r, "notes"), n => n.Contains("vẫn giữ") && n.Contains("KT-02"));
            Assert.Single(ShopRecords.Submittals(Get("KT-01")));
            File.WriteAllText(Path.Combine(_root, "b.dwg"), held);
            Run("folder_sheets", "{}");
            Assert.Single(ShopRecords.Submittals(Get("KT-02")));
            Assert.Empty(_store.Load().Removed);
        }

        [Fact]
        public void Pointer_FollowsARenamedFile_ButNotALostSheet()
        {
            var p = new SheetPointer { File = "a.dwg", TargetFile = "cu.dwg", TargetHandle = "1F", Number = "KT-05", Value = "KT-05" };
            var moved = new ShopSheet { Number = "KT-05", File = "moi.dwg", Handle = "1F" };
            Assert.Same(moved, p.Find(new List<ShopSheet> { moved }));
            Assert.Null(p.Find(new List<ShopSheet> { moved, new ShopSheet { Number = "KT-07", File = "cu.dwg", Handle = "2A" } }));
        }

        [Theory]
        [InlineData(84100, 59400, 1, 100, null, 841, 594)]      // block khung A1 chèn tỷ lệ 100, bản vẽ mm
        [InlineData(29.7, 42, 1000, 0.1, null, 297, 420)]       // bản vẽ mét, khung A3 đứng
        [InlineData(42050, 29700, 1, 1, 100.0, 420, 297)]       // khung vẽ to sẵn, tỷ lệ ghi trong khung tên
        [InlineData(5000, 9000, 1, 1, null, 297, 420)]          // không ra khổ nào: A3 theo chiều khung
        public void ModelSheet_PaperAndDirection(double dx, double dy, double mm, double block, double? text, double w, double h) => Assert.Equal((w, h), SheetScan.ModelPaper(dx, dy, mm, block, text));

        [Fact]
        public void StaleDims_AreFound_WhenTheDrawingWasMovedByHand()
        {
            VShape Axis(double x) => new VShape { Handle = "A" + x, Type = "LINE", Pts = { new[] { x, 0.0 }, new[] { x, 5000.0 } }, Min = new[] { x, 0.0 }, Max = new[] { x, 5000.0 } };
            var c = DimChainData.Read(new Dictionary<string, object> { ["sources"] = new List<object> { "A0", "A3000" }, ["dims"] = new List<object> { "D1", "D2" }, ["horizontal"] = true });
            var lines = new List<double[]> { new[] { 0.0, 0, 3000, 0 }, new[] { 3000.0, 0, 7000, 0 } };
            var at = new[] { 0.0, -500 };
            Assert.Null(c.Compare(new[] { Axis(0), Axis(3000), Axis(7000) }, lines, at));
            Assert.Contains("2 kích thước lệch", c.Compare(new[] { Axis(0), Axis(3200), Axis(7000) }, lines, at));
            Assert.Contains("2 chỗ đo", c.Compare(new[] { Axis(0), Axis(7000) }, lines, at));
            Assert.Null(c.Compare(new[] { Axis(0), Axis(3000), Axis(7000) }, new List<double[]> { null, lines[1] }, at));   // xóa bớt một kích thước là ý người vẽ
        }

        [Fact]
        public void BigDrawing_IsCheckedInTiles_SameResultAsWhole_AndInTime()
        {
            VShape Line(string h, double x1, double y1, double x2, double y2) => new VShape { Handle = h, Type = "LINE", Layer = "T", Pts = { new[] { x1, y1 }, new[] { x2, y2 } }, Min = new[] { Math.Min(x1, x2), Math.Min(y1, y2) }, Max = new[] { Math.Max(x1, x2), Math.Max(y1, y2) } };
            List<VShape> Make(int n)
            {
                var l = new List<VShape>();
                for (int i = 0; i < n; i++) { double x = i % 200 * 1000, y = i / 200 * 1000; l.Add(Line("L" + i, x, y, x + 600, y)); if (i % 1000 == 7) l.Add(Line("X" + i, x, y, x + 600, y)); }
                return l;
            }
            string Key(VIssue i) => i.Code + ":" + string.Join(",", i.Handles.OrderBy(h => h));
            var o = new VOptions { MaxIssues = 100000 };
            var whole = Make(2000); foreach (var s in whole) s.OfTurn = true;
            var tiled = FolderTools.CheckTiles(Make(2000), o, System.Diagnostics.Stopwatch.StartNew(), out bool all);
            Assert.True(all);
            Assert.Equal(VerifyRules.Check(whole, o).Issues.Select(Key).OrderBy(x => x), tiled.Issues.Select(Key).OrderBy(x => x));
            Assert.Equal(2, tiled.Issues.Count(i => i.Code == "DUPLICATE"));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Assert.Equal(20, FolderTools.CheckTiles(Make(20000), o, System.Diagnostics.Stopwatch.StartNew(), out all).Issues.Count(i => i.Code == "DUPLICATE"));
            Assert.True(all, "hết giờ sau " + sw.Elapsed);
        }

        [Fact]
        public void Comments_AreFollowedUntilDone()
        {
            Sheet("a.dwg", "KT-01", "Mặt bằng"); Sheet("b.dwg", "KT-02", "Mặt cắt");
            Run("folder_sheets", "{}");
            PdfMarkup M(int page, string text, bool reply = false) => new PdfMarkup { Page = page, Type = "Text", Text = text, Author = "TV", Reply = reply, Region = new[] { .1, .2, .1, .1 } };
            string said = null;
            _store.Update(d => said = ShopComments.Import(d, "gop y.pdf", new[] { (M(1, "thiếu cao độ"), d.Sheets.Single(s => s.Number == "KT-01")), (M(2, "?"), (ShopSheet)null), (M(1, "đồng ý", true), null) }));
            Assert.Contains("thêm 2 góp ý", said); Assert.Contains("1 góp ý chưa rõ", said);
            var r = Run("folder_check", "{}");
            Assert.Contains(((List<object>)r["by_sheet"]).Cast<Dictionary<string, object>>().Where(x => (string)x["number"] == "KT-01").SelectMany(x => (List<object>)x["issues"]).Cast<string>(), i => i.Contains("thiếu cao độ"));
            Assert.Contains(L(r, "whole_set"), i => i.Contains("Góp ý số 2"));
            Assert.Throws<ToolException>(() => Run("folder_sheets", "{\"action\":\"comment\",\"items\":[1],\"status\":\"done\"}"));   // phải nói đã sửa gì
            Run("folder_sheets", "{\"action\":\"comment\",\"items\":[1],\"status\":\"done\",\"text\":\"đã ghi cao độ\",\"date\":\"25/12/2026\"}");
            // đưa lại PDF đó (thêm một góp ý): việc đã xong vẫn xong
            _store.Update(d => said = ShopComments.Import(d, "gop y.pdf", new[] { (M(1, "thiếu cao độ"), d.Sheets.Single(s => s.Number == "KT-01")), (M(1, "thiếu cao độ"), d.Sheets.Single(s => s.Number == "KT-01")) }));
            Assert.Contains("thêm 1 góp ý", said);
            r = Run("folder_sheets", "{\"action\":\"comments\"}");
            Assert.Equal(2, r["open"]); Assert.Equal(3, r["total"]);
            Assert.Equal(new object[] { "Đã sửa", "đã ghi cao độ", "25/12/2026" }, _table.Rows[0].Skip(7));
        }

        [Fact]
        public void Comments_FromAPdfInTheProject_GoToTheirSheet_AndTheFileIsNotTouched()
        {
            Sheet("a.dwg", "KT-01", "A"); Sheet("b.dwg", "KT-02", "B");
            Run("folder_sheets", "{}");
            string pdf = PdfLookTests.Write(Path.Combine(_root, "gop y.pdf"), "KT-02", "8 0 R 9 0 R",
                "<</Type/Annot/Subtype/FreeText/Rect[200 150 300 200]/Contents(Thieu cao do)/T(TV)>>", "<</Type/Annot/Subtype/Polygon/Rect[0 0 40 40]/Vertices[0 0 40 0 40 40]>>");
            var before = File.ReadAllBytes(pdf);
            var r = Run("folder_sheets", "{\"action\":\"comments\",\"pdf\":\"gop y.pdf\"}");
            Assert.Equal(2, r["open"]);
            var c = ((List<object>)r["comments"]).Cast<Dictionary<string, object>>().ToList();
            Assert.All(c, x => Assert.Equal("KT-02", x["sheet"]));
            Assert.Equal("Thieu cao do", c[0]["text"]);
            Assert.Contains("xem hình", (string)c[1]["text"]);
            Assert.Equal(2, Run("folder_sheets", "{\"action\":\"comments\",\"pdf\":\"gop y.pdf\"}")["total"]);
            Assert.Equal(before, File.ReadAllBytes(pdf));
            Assert.Throws<ToolException>(() => Run("folder_sheets", "{\"action\":\"comments\",\"pdf\":\"a.dwg\"}"));
        }

        [Fact]
        public void Print_RemindsWhatIsUnfinished_OnTheSheetsBeingPrinted_Once()
        {
            Sheet("a.dwg", "KT-01", "A"); Sheet("b.dwg", "KT-02", "B"); Sheet("c.dwg", "KT-03", "C");
            Run("folder_sheets", "{}");
            int reads = 0;
            _t.StaleReader = f => { reads++; return f.EndsWith("a.dwg") ? new List<(string, double[], string)> { ("T1", new[] { 0.0, 0 }, "kích thước lệch"), ("Khác", new[] { 0.0, 0 }, "trang không in") } : new List<(string, double[], string)>(); };
            _store.Update(d => ShopComments.Import(d, "g.pdf", new[] { (new PdfMarkup { Page = 1, Type = "Text", Text = "sai cao độ" }, d.Sheets.Single(s => s.Number == "KT-02")) }));
            Run("folder_sheets", "{\"action\":\"submit\",\"sheets\":[\"KT-02\"],\"date\":\"24/12/2026\"}");
            Run("folder_sheets", "{\"action\":\"result\",\"sheets\":[\"KT-02\"],\"date\":\"25/12/2026\",\"status\":\"revise\"}");

            var plan = L(Run("folder_plot", "{}"), "before_print");
            Assert.Equal(3, plan.Count);
            Assert.Contains(plan, x => x == "Tờ KT-01: kích thước lệch"); Assert.Contains(plan, x => x.Contains("góp ý số 1")); Assert.Contains(plan, x => x.Contains("chưa ghi lần sửa mới"));
            Assert.Contains("3 chỗ chưa xong", _t.ShowPlotPlan());
            var ex = Assert.Throws<ToolException>(() => Run("folder_plot", "{\"action\":\"run\"}"));
            Assert.Contains("sai cao độ", ex.Message);
            Assert.Empty(_printed);
            Assert.Equal(3, reads);   // file không đổi thì không đọc lại
            Assert.Equal(1, Run("folder_plot", "{\"action\":\"run\",\"sheets\":[\"KT-03\"]}")["printed"]);   // tờ không vướng gì thì in luôn
            Assert.Equal(3, Run("folder_plot", "{\"action\":\"run\",\"overwrite\":true,\"print_anyway\":true}")["printed"]);
        }

        // ---------------------------------------------------------------- hồ sơ trình, bảng tình trạng

        private string SubmitRoot => Path.Combine(_store.Folder, FolderTools.SubmitFolder);

        [Fact]
        public void Submit_CollectsEverything_LogsIt_AndNoticesLaterChanges()
        {
            Sheet("a.dwg", "KT-01", "A"); Sheet("b.dwg", "KT-02", "B");
            Directory.CreateDirectory(Path.Combine(_root, "nen"));
            string bas = Path.Combine(_root, "nen", "mb.dwg"), logo = Path.Combine(_dir, "logo.png");
            File.WriteAllText(bas, "nền"); File.WriteAllText(logo, "ảnh");
            _t.AttachmentReader = f => Path.GetFileName(f) == "mb.dwg" ? new List<(string, string)> { ("logo.png", logo) } : new List<(string, string)> { ("nen/mb.dwg", bas), ("mat.jpg", null) };
            _store.Update(d => { foreach (var n in new[] { "a", "b" }) d.ReplaceFile(n + ".dwg", SheetScan.Rows(_cad[n + ".dwg"], n + ".dwg", _std, new List<string>())); });

            var plan = Run("folder_submit", "{\"date\":\"24/12/2026\",\"to\":\"Tư vấn\",\"merge\":true}");
            Assert.Equal(4, plan["files_copied"]);   // nền dùng chung chỉ chép một lần
            Assert.Contains(L(plan, "notes"), n => n.Contains("mat.jpg"));
            Assert.Equal(new[] { logo }, L(plan, "outside_project"));
            Assert.Throws<ToolException>(() => Run("folder_submit", "{\"action\":\"run\"}"));   // thẻ chưa hiện
            Assert.False(Directory.Exists(SubmitRoot));
            Assert.Contains("logo.png", _t.ShowSubmitPlan());
            var r = Run("folder_submit", "{\"action\":\"run\"}");
            string dir = (string)r["output"];
            Assert.Equal("2026-12-24", Path.GetFileName(dir));
            var have = Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Select(f => f.Substring(dir.Length + 1).Replace('\\', '/')).OrderBy(x => x, StringComparer.Ordinal);
            Assert.Equal(new[] { "DWG/a.dwg", "DWG/b.dwg", "DWG/nen/logo.png", "DWG/nen/mb.dwg", "PDF/Ca bo.pdf", "PDF/KT-01.pdf", "PDF/KT-02.pdf", "Phieu trinh.xlsx", "ho-so.json" }, have);
            var log = ShopRecords.Submittals(Get("KT-01")).Single();
            Assert.Equal(("24/12/2026", "Tư vấn", "pending", "2026-12-24"), (ShopRecords.S(log, "sent"), ShopRecords.S(log, "to"), ShopRecords.S(log, "status"), ShopRecords.S(log, "package")));

            Dictionary<string, object> Package() => (Dictionary<string, object>)((List<object>)Run("folder_submit", "{\"action\":\"list\"}")["packages"]).Single();
            Assert.Contains("còn nguyên", (string)Package()["check"]);
            string one = Path.Combine(dir, "DWG", "a.dwg");
            Assert.True((File.GetAttributes(one) & FileAttributes.ReadOnly) != 0);
            File.SetAttributes(one, FileAttributes.Normal); File.WriteAllText(one, "sửa");
            Assert.Equal(new[] { "DWG/a.dwg: đã bị sửa" }, L(Package(), "changed"));

            // cùng ngày trình lần nữa: thư mục khác, hồ sơ cũ còn nguyên
            Assert.Contains(L(Run("folder_submit", "{\"date\":\"24/12/2026\",\"sheets\":[\"KT-01\"]}"), "notes"), n => n.Contains("chưa có kết quả"));
            _t.ShowSubmitPlan();
            Assert.Equal("2026-12-24 (2)", Run("folder_submit", "{\"action\":\"run\"}")["package"]);
            Assert.Equal(2, ShopRecords.Submittals(Get("KT-01")).Count);
        }

        [Fact]
        public void Submit_ThatFails_LeavesNoFolder_AndNoLog()
        {
            Sheet("a.dwg", "KT-01", "A"); Sheet("z.dwg", "KT-09", "Z");   // KT-09 in lỗi
            Run("folder_sheets", "{}");
            Run("folder_submit", "{\"date\":\"24/12/2026\"}"); _t.ShowSubmitPlan();
            Assert.Contains("KT-09", Assert.Throws<ToolException>(() => Run("folder_submit", "{\"action\":\"run\"}")).Message);
            Assert.Empty(Directory.GetDirectories(SubmitRoot));
            Assert.Empty(ShopRecords.Submittals(Get("KT-01")));

            // bản vẽ đổi sau khi duyệt; bản vẽ chưa lưu
            Run("folder_submit", "{\"date\":\"24/12/2026\",\"sheets\":[\"KT-01\"]}"); _t.ShowSubmitPlan();
            File.WriteAllText(Path.Combine(_root, "a.dwg"), "đã sửa thêm");
            Assert.Contains("đã đổi", Assert.Throws<ToolException>(() => Run("folder_submit", "{\"action\":\"run\"}")).Message);
            Assert.Empty(Directory.GetDirectories(SubmitRoot));
            _t.Unsaved = f => true;
            Assert.Contains("chưa lưu", Assert.Throws<ToolException>(() => Run("folder_submit", "{\"date\":\"24/12/2026\",\"sheets\":[\"KT-01\"]}")).Message);
        }

        [Fact]
        public void Board_ShowsWhatNeedsWorkFirst()
        {
            for (int i = 1; i <= 5; i++) Sheet("t" + i + ".dwg", "KT-0" + i, "Tờ | " + i);
            Run("folder_sheets", "{}");
            Run("folder_sheets", "{\"action\":\"plan\",\"sheets\":[{\"number\":\"KT-06\",\"name\":\"Chi tiết\"}]}");
            Run("folder_sheets", "{\"action\":\"submit\",\"sheets\":[\"KT-02\",\"KT-03\",\"KT-04\",\"KT-05\"],\"date\":\"20/12/2026\"}");
            Run("folder_sheets", "{\"action\":\"result\",\"sheets\":[\"KT-04\",\"KT-05\"],\"date\":\"22/12/2026\",\"status\":\"revise\"}");
            Run("folder_sheets", "{\"action\":\"result\",\"sheets\":[\"KT-03\"],\"date\":\"22/12/2026\",\"status\":\"approved\"}");
            Run("folder_sheets", "{\"action\":\"revise\",\"sheets\":[\"KT-05\"],\"date\":\"23/12/2026\",\"text\":\"sửa\"}");
            _store.Update(d => ShopComments.Import(d, "g.pdf", new[] { (new PdfMarkup { Page = 1, Type = "Text", Text = "x" }, d.Sheets.Single(s => s.Number == "KT-04")) }));
            string md = null;
            _t.BoardReady = m => md = m;
            var r = Run("folder_sheets", "{\"action\":\"board\"}");
            Assert.Equal(new[] { "KT-04" }, L(r, "returned"));
            var rows = md.Split('\n').Where(l => l.StartsWith("| KT")).Select(l => l.Split('|').Select(c => c.Trim()).ToArray()).ToList();
            Assert.Equal(new[] { "KT-04 Bị trả 22/12/2026, cần sửa", "KT-05 Đã sửa, chưa trình lại", "KT-01 Đang vẽ", "KT-06 Chưa vẽ", "KT-02 Đã trình 20/12/2026, chờ trả lời", "KT-03 Duyệt 22/12/2026" }, rows.Select(c => c[1] + " " + c[3]));
            Assert.All(rows, c => Assert.Equal(7, c.Length));   // dấu | trong tên tờ không làm vỡ bảng
            Assert.Equal("[1](gopy:1)", rows[0][5]);
            Assert.Contains("1 góp ý chưa xử lý", md);
        }

        // ---------------------------------------------------------------- đi hết quy trình

        /// <summary>
        /// Bộ 5 tờ, cả hai kiểu file, với hai bộ chuẩn khác nhau (tên block, tên ô, cách đánh số, tỷ lệ): quét, lập quy tắc, kiểm, in gộp, trình, nhận góp ý,
        /// sửa một tờ, kiểm lại, in lại, trình lại. Không có dòng nào của plugin đổi theo bộ chuẩn.
        /// </summary>
        [Theory]
        [InlineData(false, "KT", "SO", "TEN", "LS", "KT-0", "KT-##", 100)]
        [InlineData(true, "KT", "SO", "TEN", "LS", "KT-0", "KT-##", 100)]
        [InlineData(false, "TITLE_A1", "DWG_NO", "DWG_TITLE", "REV", "M.2.0", "M.#.##", 50)]
        [InlineData(true, "TITLE_A1", "DWG_NO", "DWG_TITLE", "REV", "M.2.0", "M.#.##", 50)]
        public void WholeWorkflow_FiveSheets(bool oneFile, string block, string number, string name, string rev, string prefix, string pattern, int scale)
        {
            _std.TitleBlock = block; _std.TitleTags.Clear();
            _std.TitleTags["number"] = number; _std.TitleTags["name"] = name; _std.TitleTags["revision"] = rev;
            var revs = Enumerable.Range(1, 5).ToDictionary(i => i, i => "0");
            string FileOf(int i) => oneFile ? "bo.dwg" : "to" + i + ".dwg";
            void Draw()
            {
                foreach (var g in Enumerable.Range(1, 5).GroupBy(FileOf))
                {
                    var d = new CadDrawing { File = g.Key };
                    var sh = new FileShapes();
                    foreach (int i in g)
                    {
                        double x = i * 10000;
                        var s = new CadSheet { Name = "Tờ " + i, Order = i, PaperW = 841, PaperH = 594, Total = 1 };
                        s.Viewports.Add(new CadViewport { Scale = scale, Width = 700, Height = 500, Window = new[] { x, 0, x + 5000, 5000 } });
                        s.Entities.Add(new CadEntity { Handle = "F" + i, Type = "INSERT", Block = block, Attributes = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(number, prefix + i), new KeyValuePair<string, string>(name, "Tờ số " + i), new KeyValuePair<string, string>(rev, revs[i]) } });
                        d.Sheets.Add(s);
                        sh.Shapes.Add(new VShape { Handle = "L" + i, Type = "LINE", Layer = "TUONG", Pts = { new[] { x + 100, 100 }, new[] { x + 900, 100 } }, Min = new[] { x + 100, 100 }, Max = new[] { x + 900, 100 } });
                    }
                    _cad[g.Key] = d; _shapes[g.Key] = sh;
                    File.WriteAllText(Path.Combine(_root, g.Key), string.Join(",", revs.Values));
                    File.SetLastWriteTimeUtc(Path.Combine(_root, g.Key), DateTime.UtcNow.AddSeconds(revs.Values.Count(v => v != "0")));
                }
            }
            Draw();
            var r = Run("folder_sheets", "{}");
            Assert.Equal(5, r["count"]); Assert.Empty(L(r, "issues"));

            Run("sheet_rules", $"{{\"action\":\"propose\",\"rules\":{{\"numbering\":[\"{pattern}\"],\"required\":[\"number\",\"name\",\"revision\"],\"scales\":[{scale}],\"papers\":[\"A1\"]}}}}");
            _t.ShowSheetRules(); Run("sheet_rules", "{\"action\":\"save\"}");
            r = Run("folder_check", "{}");
            Assert.Equal(0, r["issues_total"]); Assert.Equal(5, r["sheets_checked"]);

            r = Run("folder_plot", "{\"action\":\"run\",\"merge\":true,\"name\":\"lan 1\"}");
            Assert.Equal(5, r["pages"]);
            Assert.Equal(Enumerable.Range(1, 5).Select(i => prefix + i), _printed);
            string all = string.Join(",", Enumerable.Range(1, 5).Select(i => $"\"{prefix}{i}\""));
            Run("folder_sheets", $"{{\"action\":\"submit\",\"sheets\":[{all}],\"date\":\"24/12/2026\",\"to\":\"Tư vấn\"}}");

            // góp ý trên tờ 3
            _store.Update(d => ShopComments.Import(d, "gop y.pdf", new[] { (new PdfMarkup { Page = 3, Type = "Text", Text = "thiếu kích thước" }, d.Sheets.Single(s => s.Number == prefix + "3")) }));
            Run("folder_sheets", $"{{\"action\":\"result\",\"sheets\":[\"{prefix}3\"],\"date\":\"26/12/2026\",\"status\":\"revise\"}}");
            Run("folder_sheets", $"{{\"action\":\"revise\",\"sheets\":[\"{prefix}3\"],\"date\":\"27/12/2026\",\"text\":\"thêm kích thước\"}}");
            r = Run("folder_check", "{}");
            Assert.Equal(2, r["issues_total"]);   // góp ý còn mở + khung tên chưa ghi lần sửa
            Assert.Equal(prefix + "3", ((List<object>)r["by_sheet"]).Cast<Dictionary<string, object>>().Single()["number"]);

            revs[3] = "1"; Draw();
            Run("folder_sheets", "{\"action\":\"comment\",\"items\":[1],\"status\":\"done\",\"text\":\"đã thêm kích thước\"}");
            Run("folder_sheets", "{}");
            Assert.Equal(0, Run("folder_check", "{}")["issues_total"]);
            Assert.Equal(new[] { "", "", "1", "", "" }, _store.Load().Ordered().Select(ShopRecords.LastRevision));
            Assert.Equal(1, Run("folder_plot", $"{{\"action\":\"run\",\"sheets\":[\"{prefix}3\"]}}")["printed"]);
            Run("folder_sheets", $"{{\"action\":\"submit\",\"sheets\":[\"{prefix}3\"],\"date\":\"28/12/2026\"}}");
            Assert.Equal(6, Run("folder_sheets", "{\"action\":\"log\"}")["row_count"]);
        }
    }
}
