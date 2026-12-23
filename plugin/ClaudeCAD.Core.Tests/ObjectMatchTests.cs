using System.Collections.Generic;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-15 đợt 2: đối tượng của quy tắc ↔ layer / block của bản vẽ.</summary>
    public class ObjectMatchTests
    {
        private static Rule R(string id, string obj, string param, double v, string unit, params string[] layers)
        {
            var r = new Rule { Id = id, Object = obj, Param = param, Op = ">=", Value = v, Unit = unit };
            r.Layers.AddRange(layers);
            return r;
        }
        private static VShape Block(string h, string layer, string name, double w = 900) => new VShape { Handle = h, Layer = layer, Block = name, Type = "OTHER", Insert = new[] { 0.0, 0 }, Min = new[] { 0.0, 0 }, Max = new[] { w, w } };
        private static VShape Line(string h, string layer, double y) => new VShape { Handle = h, Layer = layer, Type = "LINE", Pts = { new[] { 0.0, y }, new[] { 9000.0, y } }, Min = new[] { 0.0, y }, Max = new[] { 9000.0, y } };
        private static RuleSet Set(params Rule[] rules) { var s = new RuleSet { Id = "rs1", Name = "PCCC" }; s.Rules.AddRange(rules); return s; }
        private static ObjectMap Map(string obj, string[] layers, string[] blocks, string shape = "") => new ObjectMap { Object = obj, Layers = layers.ToList(), Blocks = blocks.ToList(), Shape = shape };

        [Fact]
        public void Matches_BlocksByName_OthersByLayerAndShape()
        {
            var door = Map("cửa", new string[0], new[] { "CUA-*" });
            Assert.True(door.Matches(Block("1", "0", "cua-di-01")));
            Assert.False(door.Matches(Block("1", "0", "BAN-CUA-01")));
            var both = Map("cửa", new[] { "A-DOOR" }, new[] { "D1" });
            Assert.False(both.Matches(Block("1", "A-DOOR", "TAY-NAM")));       // block khác trên cùng layer không phải cửa
            Assert.True(both.Matches(Line("2", "a-door", 0)));
            Assert.False(Map("phòng", new[] { "R" }, new string[0], "closed").Matches(Line("2", "R", 0)));
            Assert.True(ObjectMap.Like("A(1)+?", "a(1)+x"));
        }

        [Fact]
        public void Sure_OnlyWhenTheNameSaysTheSameAsTheAi()
        {
            var names = ObjectMatch.Inventory(new[] { Block("1", "0", "CUA-1"), Block("2", "0", "BAN-01"), Line("3", "TUONG", 0), Line("4", "NET-MANH", 0) });
            Assert.True(ObjectMatch.Sure(Map("cửa", new string[0], new[] { "CUA-*" }), "cửa", names));
            Assert.True(ObjectMatch.Sure(Map("tường", new[] { "TUONG" }, new string[0]), "tường", names));
            Assert.False(ObjectMatch.Sure(Map("cửa", new string[0], new[] { "BAN-01" }), "cửa", names));                     // tên không nói vậy
            Assert.False(ObjectMatch.Sure(Map("tường", new[] { "TUONG", "NET-MANH" }, new string[0]), "tường", names));      // AI lấy thêm layer lạ
            Assert.False(ObjectMatch.Sure(Map("tường", new[] { "TUONG" }, new string[0], "closed"), "tường", names));
            Assert.False(ObjectMatch.Sure(Map("hành lang", new[] { "NET-MANH" }, new string[0]), "hành lang", names));
            Assert.False(ObjectMatch.Sure(null, "cửa", names));
        }

        [Fact]
        public void Check_UsesTheMap_UnknownIsUnchecked_AbsentCountStillFails()
        {
            var width = R("1", "Cửa thoát", "chiều rộng", 900, "mm"); var count = R("2", "cửa thoát", "số lượng", 2, "cái");
            var shapes = new[] { Block("A", "X", "CUA-1", 900), Block("B", "Y", "CUA-2", 899) };
            var none = RuleCheck.Run(shapes, new[] { width, count });
            Assert.Equal(2, none.Unchecked.Count(u => u.Value.StartsWith("chưa xác định đối tượng")));
            var rep = RuleCheck.Run(shapes, new[] { width, count }, maps: new[] { Map("cua thoat", new string[0], new[] { "CUA-*" }) });
            Assert.Equal("B", Assert.Single(rep.Violations).Handles.Single());
            Assert.Equal(2, rep.Passed);                                        // cửa A đủ rộng, đủ 2 cửa
            var absent = RuleCheck.Run(shapes, new[] { width, count }, absent: new[] { "cua thoat" });
            Assert.Contains(absent.Unchecked, u => u.Key == width && u.Value.Contains("xác nhận không có"));
            Assert.Equal(count, Assert.Single(absent.Violations).Rule);
        }

        [Fact]
        public void Needed_OncePerProject_ThenOnlyForNewLookalikeNames()
        {
            var set = Set(R("1", "cửa", "chiều rộng", 900, "mm"), R("2", "cửa", "số lượng", 1, "cái"), R("3", "tường", "chiều dài", 1, "m", "A-WALL"), new Rule { Id = "4", Object = "vật liệu", Kind = "note" });
            var a = new List<VShape> { Block("1", "X", "CUA-1"), Line("2", "A-WALL", 0) };
            var names = ObjectMatch.Inventory(a);
            Assert.Equal(new[] { "cửa" }, ObjectMatch.Needed(set, a, names, null));
            ObjectMatch.Apply(set, new[] { Map("cửa", new string[0], new[] { "CUA-1" }) }, names, true);
            Assert.Empty(ObjectMatch.Needed(set, a, names, null));
            // bản vẽ khác cùng dự án: tên đã biết thì không hỏi; tên lạ không liên quan cũng không
            var b = new List<VShape> { Block("9", "KHAC", "CUA-1"), Line("8", "A-WALL", 0), Line("7", "TRUC", 0) };
            Assert.Empty(ObjectMatch.Needed(set, b, ObjectMatch.Inventory(b), null));
            b.Add(Block("5", "X", "CUA-KINH"));
            Assert.Equal(new[] { "cửa" }, ObjectMatch.Needed(set, b, ObjectMatch.Inventory(b), null));
            // đã nói không có: chỉ hỏi lại khi có tên mới giống
            var c = new List<VShape> { Line("8", "A-WALL", 0) };
            Assert.Equal(new[] { "cửa" }, ObjectMatch.Needed(set, c, ObjectMatch.Inventory(c), null));
            Assert.Empty(ObjectMatch.Needed(set, c, ObjectMatch.Inventory(c), new[] { "cua" }));
        }

        [Fact]
        public void FromAi_DropsNamesNotInTheDrawing_AndObjectsNotAsked()
        {
            var names = ObjectMatch.Inventory(new[] { Block("1", "X", "CUA-1"), Line("2", "A-WALL", 0) });
            var rows = JsonCodec.ParseObject("{\"r\":[{\"object\":\"Cua\",\"layers\":[\"BIA\"],\"blocks\":[\"CUA-*\",\"*\"],\"why\":\"tên\\nblock\"},{\"object\":\"hành lang\",\"layers\":[\"BIA\"],\"blocks\":[]},{\"object\":\"khác\",\"layers\":[\"X\"]},5]}")["r"] as List<object>;
            var r = ObjectMatch.FromAi(rows, new List<string> { "cửa", "hành lang" }, names);
            var door = Assert.Single(r).Value;
            Assert.Equal(("cửa", "CUA-*", "tên block"), (door.map.Object, Assert.Single(door.map.Blocks), door.why));   // "*" một mình không phải tên
            Assert.Empty(door.map.Layers);
            Assert.Equal("CUA-1", ObjectMatch.Guess("cửa", names).Blocks.Single());
            string sent = ObjectMatch.ForAi(Set(R("1", "cửa", "chiều rộng", 900, "mm")), new List<string> { "cửa" }, names);
            Assert.Contains("CUA-1", sent);
            Assert.DoesNotContain("9000", sent);                                // không gửi hình
        }

        [Fact]
        public void SavedWithTheSet_OldHashUnchanged_ChangeNeedsReview()
        {
            var set = Set(R("1", "cửa", "chiều rộng", 900, "mm"));
            string before = RuleSet.ContentHash(set);
            Assert.False(JsonCodec.Serialize(set.ToJson()).Contains("\"shape\""));
            ObjectMatch.Apply(set, new[] { Map("cửa", new[] { "A" }, new[] { "D" }, "line") }, ObjectMatch.Inventory(new[] { Block("1", "A", "D") }), true);
            var back = RuleSet.FromJson(JsonCodec.ParseObject(JsonCodec.Serialize(set.ToJson())));
            Assert.Equal("layer A (đường) / block D", back.Objects.Single().Describe());
            Assert.Equal(set.SeenNames, back.SeenNames);
            Assert.NotEqual(before, RuleSet.ContentHash(set));
            Assert.Equal(RuleSet.ContentHash(set), RuleSet.ContentHash(back));
            ObjectMatch.Apply(set, new[] { Map("CỬA", new[] { "B" }, new string[0]) }, new DrawingName[0], true);
            Assert.Equal(new[] { "A", "B" }, set.Objects.Single().Layers);
            ObjectMatch.Apply(set, new[] { Map("cửa", new[] { "C" }, new string[0]) }, new DrawingName[0], false);
            Assert.Equal("layer C", set.Objects.Single().Describe());
            var t = new ChatTranscript { DrawingKey = "a" };
            t.AbsentObjects.Add("rs1|cua");
            Assert.Equal(t.AbsentObjects, ChatTranscript.FromJson(t.ToJson()).AbsentObjects);
        }
    }
}
