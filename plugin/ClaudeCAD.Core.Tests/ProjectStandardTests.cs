using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>"Bản vẽ gốc" G2: hồ sơ bản vẽ → chuẩn dự án (khách duyệt), gộp với skill, quy tắc chiều cao chữ.</summary>
    [Collection("FolderGate")]
    public class ProjectStandardTests : IDisposable
    {
        private static CadDrawing Base()
        {
            var d = new CadDrawing { File = "BanVe/HaTang.dwg", InsUnits = 6 };   // mét
            d.Layers.Add(new CadLayer { Name = "C-ROAD-CL", Color = 1, Linetype = "Center", Lineweight = 0.25 });
            d.Layers.Add(new CadLayer { Name = "C-ROAD-EDGE", Color = 7, Linetype = "Continuous", Lineweight = 0.5 });
            d.Layers.Add(new CadLayer { Name = "C-MH", Color = -1, Rgb = "255,128,0", Linetype = "Continuous" });
            d.Layers.Add(new CadLayer { Name = "0", Color = 7 });
            d.Entities.Add(new CadEntity { Type = "TEXT", Layer = "C-TEXT", Text = "ĐƯỜNG D1", Height = 0.7, P1 = new[] { 1.0, 1.0 } });
            d.Entities.Add(new CadEntity { Type = "TEXT", Layer = "C-TEXT", Text = "ĐƯỜNG D2", Height = 0.7, P1 = new[] { 2.0, 1.0 } });
            d.Entities.Add(new CadEntity { Type = "MTEXT", Layer = "C-LEVEL", Text = "+3.20", Height = 0.5, P1 = new[] { 3.0, 1.0 } });
            d.Total = d.Entities.Count;
            return d;
        }

        private static List<KeyValuePair<string, string>> L(params (string, string)[] x) => x.Select(t => new KeyValuePair<string, string>(t.Item1, t.Item2)).ToList();
        private static List<KeyValuePair<double, string>> T(params (double, string)[] x) => x.Select(t => new KeyValuePair<double, string>(t.Item1, t.Item2)).ToList();

        [Fact]
        public void Propose_TakesColorsFromFile_RejectsUnknownAndSystemLayers()
        {
            var p = ProjectStandard.Propose(Base(), L(("c-road-cl", "tim đường"), ("C-MH", "hố ga"), ("KHONG-CO", "x"), ("0", "nền")), null, null, null);
            Assert.Equal(new[] { "C-ROAD-CL", "C-MH" }, p.Layers.Select(l => l.Name).ToArray());   // tên đúng như trong file
            Assert.Equal(1, p.Layers[0].Aci);
            Assert.Equal("CENTER", p.Layers[0].Linetype);
            Assert.Equal(0.25, p.Layers[0].Lineweight);
            Assert.Null(p.Layers[1].Aci);                                                          // màu thật: không ép ra ACI
            Assert.Contains(p.Rejected, r => r.Contains("KHONG-CO"));
            Assert.Contains(p.Rejected, r => r.Contains("layer 0"));
        }

        [Fact]
        public void Markdown_ReadsBackAsAStandard_WithoutProblems()
        {
            var p = ProjectStandard.Propose(Base(), L(("C-ROAD-CL", "tim đường | trục"), ("C-ROAD-EDGE", "mép đường")),
                T((0.7, "Tên đường"), (0.5, "Cao độ")), 200, null);
            var problems = new List<string>();
            var std = DrawingStandard.Parse(p.Markdown, ProjectStandard.SourceName, problems);
            Assert.Empty(problems);
            Assert.Equal(2, std.Layers.Count);
            Assert.Equal(1, std.Layers["C-ROAD-CL"].Color);
            Assert.Equal("CENTER", std.Layers["C-ROAD-CL"].Linetype);
            Assert.Equal(0.5, std.Layers["C-ROAD-EDGE"].Lineweight);
            Assert.Equal(new[] { 3.5, 2.5 }, std.Texts.Select(t => t.PaperMm).ToArray());   // 0,7 m × 1000 / 200 = 3,5 mm
            Assert.Contains("tim đường / trục", p.Markdown);                                // "|" trong lời diễn giải không phá bảng
        }

        [Fact]
        public void Texts_NeedScaleUnitsAndRealHeights()
        {
            var noScale = ProjectStandard.Propose(Base(), null, T((0.7, "Tên đường")), null, null);
            Assert.Empty(noScale.Texts);
            Assert.Contains(noScale.Rejected, r => r.Contains("tỷ lệ in"));
            var fake = ProjectStandard.Propose(Base(), null, T((1.2, "Tiêu đề")), 200, null);
            Assert.Contains(fake.Rejected, r => r.Contains("không có trong bản vẽ"));
            var d = Base(); d.InsUnits = 0;
            Assert.Contains(ProjectStandard.Propose(d, null, T((0.7, "x")), 200, null).Rejected, r => r.Contains("không đặt đơn vị"));
            var near = ProjectStandard.Propose(Base(), null, T((0.7049, "Tên đường")), 200, null);   // sai số 1 %
            Assert.Single(near.Texts);
            Assert.Equal(2, near.Texts[0].Count);
        }

        [Fact]
        public void Differences_WithTheSkill()
        {
            var skill = DrawingStandard.Parse("## Bảng layer chuẩn\n\n| Layer | Nội dung | Màu | Linetype | Lineweight |\n| --- | --- | --- | --- | --- |\n" +
                                              "| `C-ROAD-CL` | tim | 1 | CENTER | 0.35 |\n\n### Chữ và kích thước theo tỷ lệ in\n\n| Loại | Trên giấy |\n| --- | --- |\n| Tên | 2.5 mm |\n", "ve-ha-tang");
            var p = ProjectStandard.Propose(Base(), L(("C-ROAD-CL", "tim"), ("C-ROAD-EDGE", "mép")), T((0.7, "Tên đường"), (0.5, "Cao độ")), 200, skill);
            Assert.Contains(p.Differences, x => x.Contains("C-ROAD-CL: lineweight 0.25 (bản vẽ) ≠ 0.35 (skill)"));
            Assert.Contains(p.Differences, x => x.Contains("Layer C-ROAD-EDGE không có trong bảng layer của skill"));
            Assert.Contains(p.Differences, x => x.Contains("3.5 mm trên giấy: skill không có cỡ này"));
            Assert.DoesNotContain(p.Differences, x => x.Contains("Cao độ"));                // 2,5 mm có trong skill
            Assert.Empty(ProjectStandard.Propose(Base(), L(("C-ROAD-CL", "tim")), null, null, null).Differences);
        }

        [Fact]
        public void WithProject_SkillWins_ProjectAdds()
        {
            var skill = DrawingStandard.Parse("## Bảng layer chuẩn\n\n| Layer | Nội dung | Màu |\n| --- | --- | --- |\n| `C-ROAD-CL` | tim | 3 |\n", "ve-ha-tang");
            var proj = DrawingStandard.Parse(ProjectStandard.Propose(Base(), L(("C-ROAD-CL", "tim"), ("C-MH", "hố ga")), null, null, null).Markdown, ProjectStandard.SourceName);
            var m = ProjectStandard.WithProject(skill, proj);
            Assert.Equal(3, m.Layers["C-ROAD-CL"].Color);                                    // skill thắng
            Assert.True(m.Layers.ContainsKey("C-MH"));                                        // dự án bổ sung
            Assert.Same(skill, ProjectStandard.WithProject(skill, null));
            Assert.Same(proj, ProjectStandard.WithProject(null, proj));
        }

        [Fact]
        public void Rules_TextHeightPerLayer_PaperMm()
        {
            var p = ProjectStandard.Propose(Base(), null, T((0.7, "tên đường")), 200, null);
            var r = ProjectStandard.ToRules(p).Single();
            Assert.Equal("text_height", RuleLogic.ParamKey(r.Param));
            Assert.True(r.Measurable);
            Assert.Equal(3.5, r.Value);
            Assert.Equal("mm", r.Unit);
            Assert.Equal(new[] { "C-TEXT" }, r.Layers.ToArray());
            Assert.Contains("HaTang.dwg", r.Source);
        }

        // ------------------------------------------------------------ lưu / đọc + tool

        private readonly string _root;

        public ProjectStandardTests()
        {
            _root = FolderReaderTests.TestRoot("ccad-std-");
            Directory.CreateDirectory(Path.Combine(_root, "BanVe"));
            File.WriteAllText(Path.Combine(_root, "BanVe", "HaTang.dwg"), "giả");
        }

        public void Dispose()
        {
            FolderGate.Set(false);
            try { Directory.Delete(_root, true); } catch (IOException) { }
        }

        [Fact]
        public void SaveAndLoad()
        {
            string dir = Path.Combine(_root, "du-an");
            Assert.Null(ProjectStandard.Load(dir));
            ProjectStandard.Save(dir, ProjectStandard.Propose(Base(), L(("C-ROAD-CL", "tim")), null, null, null).Markdown);
            var std = ProjectStandard.Load(dir);
            Assert.True(std.Layers.ContainsKey("C-ROAD-CL"));
            Assert.Equal(ProjectStandard.SourceName, std.Sources.Single());
        }

        private static Params P(params (string, object)[] kv)
        {
            var d = new Dictionary<string, object>();
            foreach (var (k, v) in kv) d[k] = v;
            return new Params("folder_cad_standard", d);
        }

        private static Dictionary<string, object> Row(params (string, object)[] kv) => kv.ToDictionary(x => x.Item1, x => x.Item2);

        [Fact]
        public void Tool_ShowsCardOnly_AndReportsRejectedAndDifferences()
        {
            FolderGate.Set(true);
            var t = new FolderTools(() => _root) { CadReader = _ => Base() };
            BaseStandardProposal shown = null;
            t.StandardProposed += x => shown = x;
            t.SkillStandard = () => DrawingStandard.Parse("## Bảng layer chuẩn\n\n| Layer | Màu |\n| --- | --- |\n| `C-ROAD-CL` | 3 |\n", "ve-ha-tang");
            var r = t.Run("folder_cad_standard", P(("path", "BanVe/HaTang.dwg"),
                ("layers", new List<object> { Row(("name", "C-ROAD-CL"), ("purpose", "tim đường")), Row(("name", "XX"), ("purpose", "?")) }),
                ("texts", new List<object> { Row(("height", 0.7), ("purpose", "Tên đường")) }), ("scale", 200.0)));
            Assert.NotNull(shown);
            Assert.Equal(1, r["layers"]);
            Assert.Equal(1, r["texts"]);
            Assert.Contains("CHƯA áp dụng", (string)r["status"]);
            Assert.Contains(((List<object>)r["rejected"]).Cast<string>(), x => x.Contains("XX"));
            Assert.Contains(((List<object>)r["differences"]).Cast<string>(), x => x.Contains("màu 1 (bản vẽ) ≠ 3 (skill)"));
            var none = Assert.Throws<ToolException>(() => t.Run("folder_cad_standard", P(("path", "BanVe/HaTang.dwg"), ("layers", new List<object> { Row(("name", "XX")) }))));
            Assert.Contains("folder_cad_profile", none.Message);
            FolderGate.Set(false);
            Assert.Throws<ToolException>(() => t.Run("folder_cad_standard", P(("path", "BanVe/HaTang.dwg"), ("layers", new List<object> { Row(("name", "C-ROAD-CL")) }))));
        }
    }
}
