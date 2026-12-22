using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.UI;
using Xunit;

namespace ClaudeCAD.UI.Tests
{
    /// <summary>FB-10: popup hỏi từng câu, chỉ khi lượt đã dừng chờ người dùng.</summary>
    public class AskUiTests
    {
        private static void Sta(Action a)
        {
            Exception error = null;
            var t = new Thread(() =>
            {
                WindowPlacement.StoreFile = Path.Combine(Path.GetTempPath(), "ccad-ui-win", Guid.NewGuid().ToString("N") + ".json");
                try { a(); } catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Exception("UI test failed: " + error.Message, error);
        }

        private static void Pump()
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }

        private static IEnumerable<T> All<T>(DependencyObject o) where T : DependencyObject
        {
            if (o == null) yield break;
            if (o is T x) yield return x;
            foreach (var c in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>()) foreach (var y in All<T>(c)) yield return y;
        }

        private static void Click(ButtonBase b) { b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pump(); }
        private static Button Opt(AskWindow w, string start) => All<Button>(w).First(b => b.Tag is string s && s.StartsWith(start));
        private static bool Has(DependencyObject o, string text) => All<TextBlock>(o).Any(t => t.Text.Contains(text));

        private static ChatControl Palette()
        {
            var c = new ChatControl { Width = 360, Height = 700 };
            c.ApplySettings(new PaletteSettings());
            c.LoadTranscript(new ChatTranscript { DrawingName = "a.dwg" }, false);
            Pump();
            return c;
        }

        [Fact]
        public void ConfirmWaitsForTheEndOfTheTurn_BarReopens_AnswerIsTheCardsButton()
        {
            Sta(() =>
            {
                var c = Palette();
                var got = new List<(string, bool)>();
                List<string> zoomed = null;
                int shown = 0;
                c.ConfirmAnswered += (id, ok) => got.Add((id, ok));
                c.ZoomRequested += h => zoomed = h;
                c.AskShown += (t, x) => shown++;
                c.SetBusy(true);
                c.AddConfirmCard("c1", "Xóa 57 đối tượng trên layer A-TEMP?", 57, new List<string> { "2A" }); Pump();
                Assert.Null(c.AskWindowForTest);                         // lượt còn chạy
                c.SetBusy(false); Pump();
                var w = c.AskWindowForTest;
                Assert.NotNull(w);
                Assert.Equal(1, shown);
                Assert.True(Has(w, "Cần xác nhận") && Has(w, "57"));
                Assert.Equal("⏸ Đang chờ cậu trả lời", c.BusyLineForTest);
                Click(All<Button>(w).First(b => (b.Content as string ?? "").Contains("Xem trên bản vẽ")));
                Assert.Equal(new[] { "2A" }, zoomed);
                w.Close(); Pump();
                Assert.True(c.AskBarVisibleForTest);                     // lỡ đóng: còn thanh mở lại
                Click(All<Button>(c).Single(b => b.Tag as string == "ask-bar"));
                Assert.False(c.AskBarVisibleForTest);
                Click(Opt(c.AskWindowForTest, "Đồng ý"));
                Assert.Equal(new[] { ("c1", true) }, got.ToArray());
                Assert.Null(c.AskWindowForTest);
                Assert.Equal("", c.BusyLineForTest);
                Assert.True(Has(c, "đã đồng ý"));                        // thẻ trong khung chat cũng đổi
            });
        }

        [Fact]
        public void AnsweringOnTheCard_OrTyping_ClosesThePopup()
        {
            Sta(() =>
            {
                var c = Palette();
                c.AddPlanCard("p", "vẽ tầng 1", new List<string> { "Tường" }); Pump();
                Assert.True(Has(c.AskWindowForTest, "1. Tường"));
                Click(All<Button>(c).Single(b => b.Content as string == "Bỏ" && (b.ToolTip as string) == "Không làm"));
                Assert.Null(c.AskWindowForTest);
                c.AddPlanCard("p2", "vẽ tầng 2", new List<string> { "Tường" }); Pump();
                c.AddUserMessage(new ChatEntry { Role = "user", Text = "thôi vẽ cửa trước" }); Pump();
                Assert.Null(c.AskWindowForTest);
                Assert.False(c.AskBarVisibleForTest);
            });
        }

        [Fact]
        public void ThreeQuestionsOneAtATime_ThenOneMessage()
        {
            Sta(() =>
            {
                var c = Palette();
                var sent = new List<string>();
                c.SendRequested += m => sent.Add(m.Text);
                QuestionFlow F() => QuestionFlow.Parse(JsonCodec.ParseObject("{\"q\":[{\"question\":\"Rộng?\",\"options\":[{\"label\":\"1,4 m\"},{\"label\":\"1,8 m\"}]},{\"question\":\"Dài?\"},{\"question\":\"Tỷ lệ?\",\"options\":[{\"label\":\"1:100\"},{\"label\":\"1:50\"}]}]}")["q"]);
                c.AddAskCard(F()); Pump();
                var w = c.AskWindowForTest;
                Assert.True(Has(w, "Câu 1/3") && Has(w, "Rộng?") && !Has(w, "Dài?"));
                Assert.NotNull(Opt(w, "1,4 m  (đề xuất)"));
                Click(Opt(w, "1,8 m"));
                Assert.True(Has(w, "Câu 2/3"));
                Click(All<Button>(w).Single(b => b.Tag as string == "other-send"));   // trống: chưa nhận
                Assert.True(Has(w, "Câu 2/3"));
                All<TextBox>(w).Single(t => t.Tag as string == "other").Text = "12 m";
                Click(All<Button>(w).Single(b => b.Tag as string == "other-send"));
                Assert.Empty(sent);
                Click(Opt(w, "1:100"));
                Assert.Equal(new[] { "• Rộng? → 1,8 m\n• Dài? → 12 m\n• Tỷ lệ? → 1:100" }, sent.ToArray());
                Assert.Null(c.AskWindowForTest);
            });
        }

        [Fact]
        public void OrdinaryReplyEndingWithAQuestion_NoPopup_NewChatClosesIt()
        {
            Sta(() =>
            {
                var c = Palette();
                c.SetBusy(true);
                c.EndAssistant(new ChatEntry { Role = "assistant", Text = "Đã vẽ xong. Cậu cần gì thêm không?" }, false);
                c.SetBusy(false); Pump();
                Assert.Null(c.AskWindowForTest);
                c.DeviationChosen = (id, r) => false;                    // chưa nhận: popup phải còn
                c.AddDeviationCard("d", "vẽ hành lang 1,2 m", new List<RequestConflict> { new RequestConflict { Object = "hành lang", Param = "chiều rộng", Requested = "1,2 m", Required = "≥ 1,4 m", Source = "Điều 3" } }); Pump();
                Click(Opt(c.AskWindowForTest, "Vẽ theo yêu cầu"));
                Assert.NotNull(c.AskWindowForTest);
                c.ClearHistory(); Pump();
                Assert.Null(c.AskWindowForTest);
                Assert.Equal("", c.BusyLineForTest);
            });
        }

        [Fact]
        public void OldChatsCard_LocksOnlyWhenAccepted_SkipRemovesIt()
        {
            Sta(() =>
            {
                var c = Palette();
                bool accept = false; bool? skipped = null; string got = null;
                c.OldChatChosen = k => { got = k; return accept; };
                c.OldChatsSkipped += lost => skipped = lost;
                var list = new List<ChatFound> { new ChatFound { Key = "unsaved:1:drawing1.dwg", Name = "Drawing1.dwg", Last = new DateTime(2026, 12, 20), Messages = 3, FirstRequest = "vẽ tường" } };
                c.AddOldChatsCard("Dùng lại?", list, "Bỏ qua"); Pump();
                Button Pick() => All<Button>(c).Single(b => b.Tag as string == "old-chat");
                Assert.True(Has(Pick(), "bản vẽ chưa lưu") && Has(Pick(), "vẽ tường"));
                Click(Pick());
                Assert.True(Pick().IsEnabled);
                accept = true;
                Click(Pick());
                Assert.Equal("unsaved:1:drawing1.dwg", got);
                Assert.False(Pick().IsEnabled);
                Click(All<Button>(c).Single(b => b.Content as string == "Bỏ qua"));
                Assert.True(skipped);
                Assert.DoesNotContain(All<Button>(c), b => b.Tag as string == "old-chat");
            });
        }

        [Fact]
        public void RuleSetsCard_UseReviewRestore_AndExplainsWhenEmpty()
        {
            Sta(() =>
            {
                var c = Palette();
                var chosen = new List<string>(); string restored = null; int import = 0;
                c.RuleSetChosen += chosen.Add;
                c.RuleViewRestoreRequested += f => restored = f;
                c.RuleFileImportRequested += () => import++;
                Assert.Equal("Thêm bộ quy tắc từ file…", c.RuleAddItemsForTest()[0]);
                c.AddRuleSetsCard("A", "D:\\TC\\Quy tắc ClaudeCAD", new List<(string, string, int, string)> { ("1", "PCCC", 7, null), ("2", "Kết cấu", 3, "máy khác") }, null,
                    new List<string> { "D:\\TC\\cu.md" }, new List<string> { "tc.pdf" }, new List<string>()); Pump();
                Assert.True(Has(c, "có 2 bộ quy tắc") && Has(c, "tc.pdf") && Has(c, "máy khác tạo hoặc sửa"));
                Button B(string t) => All<Button>(c).Last(b => b.Content as string == t);
                Click(B("Dùng"));
                Assert.False(B("Đang dùng").IsEnabled);
                Click(B("Xem lại và dùng"));
                Assert.True(B("Xem lại và dùng").IsEnabled);                 // chưa duyệt thì chưa coi là đang dùng
                Assert.Equal(new[] { "1", "2" }, chosen.ToArray());
                Click(B("Khôi phục"));
                Assert.EndsWith("cu.md", restored);
                c.ClearHistory();
                c.AddRuleSetsCard("B", "D:\\B\\Quy tắc ClaudeCAD", new List<(string, string, int, string)>(), null, new List<string>(), new List<string>(), new List<string>()); Pump();
                Assert.True(Has(c, "chưa có bộ quy tắc nào") && Has(c, ".quytac.json"));
                Click(B("Thêm bộ quy tắc từ file…"));
                Assert.Equal(1, import);
                Assert.NotNull(B("Quét lại thư mục quy tắc"));
            });
        }
    }
}
