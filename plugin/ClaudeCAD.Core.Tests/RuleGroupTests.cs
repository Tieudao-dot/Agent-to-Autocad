using System.Collections.Generic;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-19: mọi bộ quy tắc của dự án cùng bật, nhãn .doc / .dwg, hai bộ trái nhau thì hỏi.</summary>
    public class RuleGroupTests
    {
        private static Rule R(string obj, string op, double v, string unit = "mm", string source = "", string param = "chiều rộng", string scope = "", string layer = "A-WALL")
        {
            var r = new Rule { Id = RuleLogic.NewId(), Object = obj, Param = param, Op = op, Value = v, Unit = unit, Source = source, Scope = scope };
            r.Layers.Add(layer);
            return r;
        }
        private static RuleSet S(string id, string name, string origin, params Rule[] rules) { var s = new RuleSet { Id = id, Name = name, Origin = origin }; s.Rules.AddRange(rules); return s; }
        private static readonly Dictionary<string, string> None = new Dictionary<string, string>();

        [Fact]
        public void Tags_FromOrigin_OrFromTheSources()
        {
            Assert.Equal(new[] { ".doc" }, RuleGroup.Tags(S("1", "a", null, R("tường", "=", 200, source: "QCVN06.pdf · Điều 3"))));
            Assert.Equal(new[] { ".dwg" }, RuleGroup.Tags(S("1", "a", null, R("chữ", "=", 3, source: "Mẫu.DWG · chữ cao 300"))));
            Assert.Equal(new[] { ".doc", ".dwg" }, RuleGroup.Tags(S("1", "a", "dwg", R("tường", "=", 200, source: "tc.docx"))));
            Assert.Empty(RuleGroup.Tags(S("1", "a", null, R("tường", "=", 200))));
            var back = RuleSet.FromJson(JsonCodec.ParseObject(JsonCodec.Serialize(S("rs1", "a", "dwg", R("tường", "=", 200)).ToJson())));
            Assert.Equal("a .dwg", RuleGroup.Label(back));
            var withoutOrigin = S("rs1", "a", null, back.Rules.Single());
            Assert.Equal(RuleSet.ContentHash(withoutOrigin), RuleSet.ContentHash(back));   // nhãn không làm bộ phải duyệt lại
        }

        [Fact]
        public void Merge_AllSetsTogether_SourceNamesTheSet()
        {
            var a = S("1", "QCVN", "doc", R("hành lang", ">=", 1400, source: "Điều 3")); var b = S("2", "Mẫu", "dwg", R("cửa", ">=", 900));
            Assert.Null(RuleGroup.Merge(new RuleSet[0], None));
            Assert.Equal("Điều 3", RuleGroup.Merge(new[] { a }, None).Rules.Single().Source);
            var m = RuleGroup.Merge(new[] { a, b }, null);
            Assert.Equal("QCVN .doc + Mẫu .dwg", m.Name);
            Assert.Equal(new[] { "Điều 3 · bộ QCVN .doc", "bộ Mẫu .dwg" }, m.Rules.Select(r => r.Source).ToArray());
            Assert.Equal("Điều 3", a.Rules[0].Source);                       // bộ gốc không bị đổi
            var hit = RequestConflicts.Find("vẽ hành lang rộng 1,2 m", null, m.Rules, null, null).Single();
            Assert.Equal("Điều 3 · bộ QCVN .doc", hit.Source);
        }

        [Fact]
        public void Clash_OnlyWhenNoValueFitsBoth()
        {
            int N(Rule x, Rule y) => RuleGroup.Clashes(new[] { S("1", "a", null, x), S("2", "b", null, y) }).Count;
            Assert.Equal(1, N(R("tường", "=", 200), R("Tường", "=", 22, "cm")));
            Assert.Equal(0, N(R("tường", "=", 200), R("tường", "=", 20, "cm")));
            Assert.Equal(0, N(R("hành lang", ">=", 1200), R("hành lang", ">=", 1400)));   // cả hai cùng áp: số chặt hơn thắng
            Assert.Equal(1, N(R("hành lang", ">=", 1400), R("hành lang", "<=", 1.2, "m")));
            Assert.Equal(0, N(R("tường", "=", 200, scope: "tầng hầm"), R("tường", "=", 220, scope: "tầng 1")));
            Assert.Empty(RuleGroup.Clashes(new[] { S("1", "a", null, R("tường", "=", 200), R("tường", "=", 220)) }));   // trong một bộ: bảng duyệt đã báo
        }

        [Fact]
        public void Undecided_AskedBeforeDrawing_NotChecked_ThenTheChosenSetWins()
        {
            var a = S("1", "QCVN", "doc", R("tường", "=", 200)); var b = S("2", "Mẫu", "dwg", R("tường", "=", 220), R("cửa", ">=", 900, layer: "A-DOOR"));
            var sets = new[] { a, b };
            var m = RuleGroup.Merge(sets, None);
            Assert.Equal(2, m.Rules.Count(r => r.Undecided));
            Assert.Empty(RequestConflicts.Find("vẽ tường rộng 250", "x", m.Rules, null, null));
            Assert.Equal(2, RuleCheck.Run(new VShape[0], m.Rules.Where(r => r.Object == "tường")).Unchecked.Count(u => u.Value.Contains("chưa chọn")));
            Assert.Contains("ask_user", RuleLogic.FormatForClaude(m.Rules));
            Assert.Empty(RuleGroup.ToAsk(sets, m, "vẽ cửa đi"));
            Assert.Empty(RuleGroup.ToAsk(sets, m, "tường dày bao nhiêu?"));
            var ask = RuleGroup.ToAsk(sets, m, "vẽ tường trục A");
            var flow = RuleGroup.Questions(ask);
            Assert.Equal(new[] { "Theo QCVN .doc", "Theo Mẫu .dwg" }, flow.Current.Options.Select(o => o.Label).ToArray());
            Assert.StartsWith("= 220 mm", flow.Current.Options[1].Detail);
            var choices = new Dictionary<string, string> { [ask[0].Key] = RuleGroup.Picked(ask[0], "Theo Mẫu .dwg") };
            m = RuleGroup.Merge(sets, choices);
            Assert.Equal(220, m.Rules.Single(r => r.Object == "tường").Value);
            Assert.Empty(RuleGroup.ToAsk(sets, m, "vẽ tường trục A"));
            // bộ đã chọn bị bỏ tích: chỉ còn một bộ, không còn trái
            Assert.Equal(200, RuleGroup.Merge(new[] { a }, choices).Rules.Single().Value);
        }

        [Fact]
        public void OldChats_OneSet_BecomesAllOn_UnlessItWasSwitchedOff()
        {
            string Old(string extra) => "{\"drawing_key\":\"a\",\"entries\":[]" + extra + "}";
            Assert.Empty(ChatTranscript.FromJson(Old(",\"rule_set_id\":\"rs1\",\"rules_on\":true")).RulesOff);
            Assert.Equal(new[] { "rs1" }, ChatTranscript.FromJson(Old(",\"rule_set_id\":\"rs1\"")).RulesOff);
            Assert.Empty(ChatTranscript.FromJson(Old("")).RulesOff);
        }

        [Fact]
        public void Merge_JoinsTheObjectMaps()
        {
            var a = S("1", "a", null, R("cửa", ">=", 900)); var b = S("2", "b", null, R("cửa", "<=", 1200));
            a.Objects.Add(new ObjectMap { Object = "cửa", Blocks = { "D1" } }); b.Objects.Add(new ObjectMap { Object = "Cửa", Blocks = { "D2" }, Layers = { "X" } });
            var o = RuleGroup.Merge(new[] { a, b }, None).Objects.Single();
            Assert.Equal("layer X / block D1, D2", o.Describe());
            Assert.Single(a.Objects.Single().Blocks);
        }
    }
}
