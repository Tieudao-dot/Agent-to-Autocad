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

        public void Dispose() { FolderGate.Set(false); try { Directory.Delete(_dir, true); } catch (IOException) { } }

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
    }
}
