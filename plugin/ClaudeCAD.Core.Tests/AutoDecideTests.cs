using System;
using System.Collections.Generic;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-24: "Tự động làm" (docs/spec-tu-dong-lam.md).</summary>
    public class AutoDecideTests
    {
        private static Rule R(string obj, string op, double v, string source = "") => new Rule { Id = RuleLogic.NewId(), Object = obj, Param = "chiều rộng", Op = op, Value = v, Unit = "mm", Source = source };
        private static RuleSet S(string id, string name, string origin, DateTime? updated, params Rule[] rules) { var s = new RuleSet { Id = id, Name = name, Origin = origin, Updated = updated }; s.Rules.AddRange(rules); return s; }
        private static ChatTranscript Reload(ChatTranscript t) => ChatTranscript.FromJson(t.ToJson());

        [Fact]
        public void TheTickBelongsToOneChat_NewChatsStartWithoutIt()
        {
            Assert.False(new ChatTranscript().AutoDecide);
            var a = new ChatTranscript { DrawingKey = "k", AutoDecide = true, AutoWarned = true, AutoTold = true };
            var b = a.NewTab();
            Assert.False(b.AutoDecide || b.AutoWarned || b.AutoTold);
            var back = Reload(a);
            Assert.True(back.AutoDecide && back.AutoWarned && back.AutoTold);
            Assert.False(back.Tabs[1].AutoDecide);
            var fromB = Reload(b);   // đang mở tab b: tab a vẫn giữ ô tick
            Assert.False(fromB.AutoDecide);
            Assert.True(fromB.Tabs[0].AutoDecide);
            Assert.DoesNotContain("auto_decide\":true", new ChatTranscript { DrawingKey = "k" }.ToJson().Replace(" ", ""));
        }

        [Fact]
        public void SaysOn_ThenOffOnce_ThenNothing()
        {
            Assert.Equal(true, AutoDecisions.ForMessage(true, false));
            Assert.Equal(true, AutoDecisions.ForMessage(true, true));
            Assert.Equal(false, AutoDecisions.ForMessage(false, true));
            Assert.Null(AutoDecisions.ForMessage(false, false));
        }

        [Fact]
        public void TwoSetsClash_FixedChoice_AndStillAskedWhenOff()
        {
            DateTime d1 = new DateTime(2026, 1, 1), d2 = new DateTime(2026, 2, 1);
            RuleSet dwg = S("1", "Mẫu", "dwg", d2, R("tường", "=", 220)), doc = S("2", "PCCC", "doc", d1, R("tường", "=", 200)), doc2 = S("3", "TCVN", "doc", d2, R("tường", "=", 250));
            RuleGroup.Clash C(params RuleSet[] s) => RuleGroup.Clashes(s).Single();
            Assert.Equal("2", RuleGroup.AutoPick(C(dwg, doc)).set.Id);          // tài liệu trước bản vẽ, dù cũ hơn
            Assert.Equal("3", RuleGroup.AutoPick(C(doc, doc2)).set.Id);         // cùng loại: lưu sau cùng
            doc2.Updated = d1;
            Assert.Equal("2", RuleGroup.AutoPick(C(doc, doc2)).set.Id);         // bằng nhau: đứng trước
            var sets = new[] { dwg, doc };
            var saved = new Dictionary<string, string>();
            var merged = RuleGroup.Merge(sets, RuleGroup.WithAuto(sets, saved));
            Assert.Equal(200, merged.Rules.Single().Value);
            Assert.False(merged.Rules.Single().Undecided);
            Assert.Empty(saved);                                                // không lưu: bỏ tick thì hỏi lại
            Assert.Single(RuleGroup.ToAsk(sets, RuleGroup.Merge(sets, saved), "vẽ tường dài 5 m"));
            saved[C(dwg, doc).Key] = "1";                                       // cậu đã chọn thì theo cậu
            Assert.Equal(220, RuleGroup.Merge(sets, RuleGroup.WithAuto(sets, saved)).Rules.Single().Value);
            var line = RuleGroup.Decision(C(dwg, doc)).Line;
            Assert.Contains("Hai bộ quy tắc trái nhau, tường", line);
            Assert.Contains("PCCC .doc, vì bộ lấy từ tài liệu", line);
        }

        [Fact]
        public void RequestAgainstARule_IsFound_AndReportedAsDrawnByTheRule()
        {
            var rule = R("tường", "=", 200, "QCVN06.pdf · Điều 3");
            var c = RequestConflicts.Find("vẽ tường rộng 150 mm", "PCCC", new[] { rule }.ToList(), null, null).Single();
            var d = c.Decision();
            Assert.Equal("rule", d.Basis);
            Assert.False(d.Assumed);
            Assert.Contains("150", d.Problem);
            Assert.Contains("200", d.Choice);
            Assert.Contains("Điều 3", d.BasisText);
        }

        [Fact]
        public void Report_AssumptionsFirst_NoDuplicates_RunningTotalReplaced()
        {
            Dictionary<string, object> M(string key, string problem, string choice, string basis) => new Dictionary<string, object> { ["key"] = key, ["problem"] = problem, ["choice"] = choice, ["basis"] = basis, ["handles"] = new List<object> { "1A" } };
            var l = new AutoDecisions();
            Assert.True(l.Add(AutoDecisions.Parse(M("bulk", "Xóa nhiều", "xóa 21", "auto"))));
            Assert.False(l.Add(AutoDecisions.Parse(M("bulk", "Xóa nhiều", "xóa 50", "auto"))));
            Assert.True(l.Add(AutoDecisions.Parse(M("d-1", "Bề rộng cửa", "700", "assumption"))));
            Assert.True(l.Add(AutoDecisions.Parse(M("d-1", "Cao cửa", "2200", "skill"))));   // trợ lý khởi động lại đếm từ đầu: không đè dòng cũ
            Assert.False(l.Add(AutoDecisions.Parse(M("d-9", "Cao cửa", "2200", "skill"))));
            var r = l.Report();
            Assert.Equal(new[] { "Bề rộng cửa", "Xóa nhiều", "Cao cửa" }, r.Select(x => x.Problem));
            Assert.Contains("xóa 50", r[1].Line);
            Assert.Equal("1A", r[1].Handles.Single());
            Assert.StartsWith("⚠ Giả định:", AutoDecisions.Mark(r[0]));
            Assert.StartsWith("CAD đã tự quyết (3), 1 giả định", AutoDecisions.Note(r));
            Assert.Null(AutoDecisions.Parse(M("x", "", "a", "rule")));
            Assert.True(AutoDecisions.Parse(M("x", "a", "b", "linh tinh")).Assumed);   // căn cứ lạ: coi là giả định
            for (int i = 0; i < 100; i++) l.Add(new AutoDecision { Problem = "p" + i, Choice = "c" });
            Assert.Equal(AutoDecisions.Max, l.Report().Count);
        }

        [Fact]
        public void ViolationsAtTheEnd_FixedOnlyInAutoMode()
        {
            var rule = R("tường", "=", 200);
            var rep = new RuleCheckReport();
            rep.Violations.Add(new RuleFinding { Rule = rule, Message = "Tường 150", Handles = { "A1" } });
            string Note(bool auto) => (string)RuleGate.ForClaude(rep, "PCCC", null, null, new[] { "A1" }, false, auto)["note"];
            Assert.StartsWith("Do NOT fix these yourself", Note(false));
            Assert.Contains("this_turn = true yourself", Note(true));
        }
    }
}
