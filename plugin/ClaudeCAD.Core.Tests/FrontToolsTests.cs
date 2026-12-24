using System;
using System.Collections.Generic;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    public class FrontToolsTests
    {
        private static Dictionary<string, object> Call(string tool, Dictionary<string, object> p = null) => new Dictionary<string, object> { ["tool"] = tool, ["params"] = p ?? new Dictionary<string, object>() };
        private static Dictionary<string, object> Batch(params object[] calls) => new Dictionary<string, object> { ["calls"] = calls.ToList() };

        [Fact]
        public void DrawingRunsBehind_LookingAndPrintingWait()
        {
            foreach (var t in new[] { "draw_line", "erase_entities", "verify_drawing", "list_entities" }) Assert.False(FrontTools.Needs(t, null), t);
            foreach (var t in new[] { "capture_view", "zoom_extents", "plot_pdf", "undo_last_turn", "save_drawing" }) Assert.True(FrontTools.Needs(t, null), t);
        }

        [Fact]
        public void AnUnknownTool_Waits() => Assert.True(FrontTools.Needs("tool_moi_quen_khai_bao", null));

        [Fact]
        public void ABatch_WaitsWhenOneCallMust()
        {
            Assert.False(FrontTools.Needs("batch_execute", Batch(Call("draw_line"), Call("add_text"))));
            Assert.True(FrontTools.Needs("batch_execute", Batch(Call("draw_line"), Call("create_dim_style"))));
            Assert.True(FrontTools.Needs("batch_execute", Batch(Call("draw_hatch", new Dictionary<string, object> { ["inside_points"] = new List<object>() }))));
            Assert.False(FrontTools.Needs("draw_hatch", new Dictionary<string, object> { ["boundary_points"] = new List<object>() }));
        }

        [Fact]
        public void NoToolIsInTwoLists()
        {
            var all = FrontTools.Background.Concat(FrontTools.Front).Concat(FrontTools.NoDrawing).ToList();
            Assert.Equal(all.Count, all.Distinct().Count());
        }

        [Fact]
        public void ThreeFilesRun_TheFourthWaits_InOrder()
        {
            var t = new DateTime(2026, 12, 24, 8, 0, 0);
            var none = new DateTime[0];
            Assert.True(FileSlots.CanStart(2, none, t));
            Assert.False(FileSlots.CanStart(3, none, t));
            // một chỗ trống, hai file chờ: file chờ trước được chạy
            Assert.True(FileSlots.CanStart(2, new[] { t.AddMinutes(1) }, t));
            Assert.False(FileSlots.CanStart(2, new[] { t }, t.AddMinutes(1)));
            // tin mới gửi không chen trước file đang chờ
            Assert.False(FileSlots.CanStart(2, new[] { t }, t.AddMinutes(5)));
        }
    }
}
