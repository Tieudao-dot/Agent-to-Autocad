using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-13: bảng quy tắc có sẵn cột vào thẳng bảng duyệt; chỗ không đọc chắc thì để ghi chú, không đoán số.</summary>
    public class RuleImportTests : IDisposable
    {
        private readonly string _dir = FolderReaderTests.TestRoot("ccad-ruleimp-");
        public RuleImportTests() { Directory.CreateDirectory(_dir); }
        public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }
        private string W(string n, string t) { string p = Path.Combine(_dir, n); File.WriteAllText(p, t, new UTF8Encoding(false)); return p; }
        private List<Rule> Read(string p) => RuleImport.FromFile(p, Path.GetFileName(p), "TL/" + Path.GetFileName(p), out _);

        [Fact]
        public void TemplateRoundTrips()
        {
            string p = Path.Combine(_dir, RuleImport.TemplateName);
            File.WriteAllBytes(p, RuleImport.TemplateXlsx());
            var r = Read(p);
            Assert.Equal(3, r.Count);
            Assert.All(r, x => Assert.Equal("measure", x.Kind));
            Assert.Equal(("Hành lang", "chiều rộng", ">=", 1.4, "m", "A-WALL"), (r[0].Object, r[0].Param, r[0].Op, r[0].Value.Value, r[0].Unit, r[0].Layers.Single()));
            Assert.Equal(("between", 150.0, 180.0, "mm"), (r[2].Op, r[2].Value.Value, r[2].Value2.Value, r[2].Unit));
            Assert.Equal(RuleImport.TemplateName, r[1].Source);   // không ghi nguồn: lấy tên file
            Assert.Equal("TL/" + RuleImport.TemplateName, r[1].SourcePath);
        }

        [Fact]
        public void PluginViews_RestoreTheSet()
        {
            var set = new RuleSet { Id = "rs1", Name = "PCCC" };
            set.Rules.Add(new Rule { Id = "1", Object = "Hành lang", Param = "chiều rộng", Op = ">=", Value = 1.4, Unit = "m", Source = "QCVN06 · Điều 3", SourceText = "không nhỏ hơn 1,4 m" });
            set.Rules.Add(new Rule { Id = "2", Object = "Bậc", Param = "chiều cao", Op = "between", Value = 15, Value2 = 18, Unit = "cm", Enabled = false });
            set.Rules.Add(new Rule { Id = "3", Object = "Cửa", Param = "", Kind = "note", SourceText = "mở ra ngoài" });
            set.Rules[0].Layers.AddRange(new[] { "A", "B" });
            foreach (var p in new[] { W("PCCC.md", RuleExport.ToMarkdown(set, "x", DateTime.Now)), Path.Combine(_dir, "PCCC.docx") })
            {
                if (p.EndsWith(".docx")) File.WriteAllBytes(p, RuleExport.ToDocx(set, "x", DateTime.Now));
                var r = Read(p);
                Assert.Equal(3, r.Count);
                Assert.Equal((">=", 1.4, "m", "QCVN06 · Điều 3"), (r[0].Op, r[0].Value.Value, r[0].Unit, r[0].Source));
                Assert.Equal(new[] { "A", "B" }, r[0].Layers);
                Assert.Equal(("between", 15.0, 18.0, "cm", false), (r[1].Op, r[1].Value.Value, r[1].Value2.Value, r[1].Unit, r[1].Enabled));
                Assert.Equal("note", r[2].Kind);
            }
            RuleImport.Leftovers(_dir, out var views, out var others);
            Assert.Single(views);
            Assert.Empty(others);
            File.WriteAllText(ProjectRules.DataFile(_dir, "PCCC"), "{}");
            W("cua toi.docx", "x"); W("tc.pdf", "x");
            RuleImport.Leftovers(_dir, out views, out others);
            Assert.Empty(views);
            Assert.Equal(new[] { "cua toi.docx", "tc.pdf" }, others.Select(Path.GetFileName));
        }

        [Theory]
        [InlineData("tối thiểu", "1,2", "m", ">=", 1.2)]
        [InlineData("không quá", "45", "m", "<=", 45)]
        [InlineData(">= 900 mm", "", "", ">=", 900)]
        [InlineData("≤ 1 200 mm", "", "", "<=", 1200)]
        public void Conditions(string cond, string value, string unit, string op, double v)
        {
            var r = Assert.Single(Read(W("a.csv", $"Đối tượng;Thông số;Điều kiện;Giá trị;Đơn vị\nCửa;chiều rộng;{cond};{value};{unit}")));
            Assert.Equal(("measure", op, v), (r.Kind, r.Op, r.Value.Value));
        }

        [Theory]
        [InlineData("≥", "1,4", "")]        // thiếu đơn vị
        [InlineData("≥", "1.200", "mm")]    // 1200 hay 1,2?
        [InlineData("≥ 1.200 mm", "", "")]
        [InlineData("≥", "25", "kN")]       // đơn vị lạ
        [InlineData("theo thiết kế", "", "")]
        [InlineData("", "5", "m")]          // không rõ lớn hơn hay nhỏ hơn
        public void Unsure_BecomesANote_KeepingTheWords(string cond, string value, string unit)
        {
            var r = Assert.Single(Read(W("b.csv", $"Đối tượng;Thông số;Điều kiện;Giá trị;Đơn vị\nCửa;chiều rộng;{cond};{value};{unit}")));
            Assert.Equal("note", r.Kind);
            Assert.Null(r.Value);
            foreach (var x in new[] { cond, value, unit }) Assert.Contains(x, r.SourceText);
        }

        [Fact]
        public void PlainDocument_HasNoTable()
        {
            Assert.Empty(Read(W("qc.md", "# Điều 3\nHành lang không nhỏ hơn 1,4 m\n| Tên | SL |\n|---|---|\n| a | 1 |")));
            Assert.Empty(Read(W("x.txt", "Chiều rộng hành lang, tối thiểu 1,4 m")));
        }
    }
}
