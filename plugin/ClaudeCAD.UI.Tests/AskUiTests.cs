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
    [Collection("WindowPlacement")]   // cùng đổi WindowPlacement.StoreFile (static): không chạy song song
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
                var list = new List<ChatFound> { new ChatFound { Why = "cùng bản vẽ gốc", Key = "unsaved:1:drawing1.dwg", Name = "Drawing1.dwg", Last = new DateTime(2026, 12, 20), Messages = 3, FirstRequest = "vẽ tường" } };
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
        public void RuleSetsCard_OnByDefault_SwitchReviewRestore_AndExplainsWhenEmpty()
        {
            Sta(() =>
            {
                var c = Palette();
                var switched = new List<(string, bool)>(); var edit = new List<string>(); string restored = null; int import = 0;
                c.RuleSetSwitched += (id, on) => switched.Add((id, on));
                c.RuleSetEditRequested += edit.Add;
                c.RuleViewRestoreRequested += f => restored = f;
                c.RuleFileImportRequested += () => import++;
                Assert.Equal("Thêm bộ quy tắc từ file…", c.RuleAddItemsForTest()[0]);
                c.AddRuleSetsCard("A", "D:\\TC\\Quy tắc ClaudeCAD", new List<RuleChip> { new RuleChip("1", "PCCC", 7, true, new List<string> { ".doc" }), new RuleChip("2", "Kết cấu", 3, true, null, "máy khác") },
                    new List<string> { "D:\\TC\\cu.md" }, new List<string> { "tc.pdf" }, new List<string>()); Pump();
                Assert.True(Has(c, "có 2 bộ quy tắc, đã bật 1 bộ") && Has(c, "PCCC .doc · 7") && Has(c, "tc.pdf") && Has(c, "máy khác tạo hoặc sửa"));
                Button B(string t) => All<Button>(c).Last(b => b.Content as string == t);
                Click(B("Tắt"));
                Click(B("Dùng"));
                Assert.Equal(new[] { ("1", false), ("1", true) }, switched.ToArray());
                Click(B("Xem lại và dùng"));
                Assert.Equal(new[] { "2" }, edit.ToArray());
                Click(B("Khôi phục"));
                Assert.EndsWith("cu.md", restored);
                c.ClearHistory();
                c.AddRuleSetsCard("B", "D:\\B\\Quy tắc ClaudeCAD", new List<RuleChip>(), new List<string>(), new List<string>(), new List<string>()); Pump();
                Assert.True(Has(c, "chưa có bộ quy tắc nào") && Has(c, ".quytac.json"));
                Click(B("Thêm bộ quy tắc từ file…"));
                Assert.Equal(1, import);
                Assert.NotNull(B("Quét lại thư mục quy tắc"));
            });
        }

        [Fact]
        public void RuleChip_ManySets_TicksInTheMenu()
        {
            Sta(() =>
            {
                var c = Palette();
                c.SetFolderFeature(true);
                var switched = new List<(string, bool)>(); var edit = new List<string>();
                c.RuleSetSwitched += (id, on) => switched.Add((id, on));
                c.RuleSetEditRequested += edit.Add;
                var doc = new List<string> { ".doc" }; var dwg = new List<string> { ".dwg" };
                c.SetRuleBar(true, new List<RuleChip> { new RuleChip("a", "QCVN", 7, true, doc) }); Pump();
                Assert.Equal("📏 QCVN .doc · 7", c.RuleChipLabelForTest);
                c.SetRuleBar(true, new List<RuleChip> { new RuleChip("a", "QCVN", 7, true, doc), new RuleChip("b", "Bản vẽ mẫu", 3, true, dwg), new RuleChip("c", "Tắt", 9, false, doc), new RuleChip("d", "Máy B", 5, true, null, "sửa trên MAY-B") }, 1); Pump();
                Assert.Equal("📏 2 bộ .doc .dwg · 10 · ⚠ 1 bộ cần xem lại", c.RuleChipLabelForTest);
                var ticks = c.RuleTicksForTest();
                Assert.Equal(new[] { true, true, false, false }, ticks.Select(t => t.IsChecked).ToArray());
                Assert.Contains("xem lại", (string)ticks[3].Header);
                ticks[1].IsChecked = false;
                ticks[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                ticks[3].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Assert.Equal(new[] { ("b", false) }, switched.ToArray());
                Assert.Equal(new[] { "d" }, edit.ToArray());
            });
        }

        [Fact]
        public void PluginQuestion_OnlyItsOptions_AnswerDoesNotBecomeAMessage()
        {
            Sta(() =>
            {
                var c = Palette();
                int sent = 0; QuestionFlow got = null;
                c.SendRequested += m => sent++;
                var f = new QuestionFlow();
                var q = new UserQuestion { Text = "tường · chiều rộng: theo bộ quy tắc nào?" };
                q.Options.Add(new QuestionOption { Label = "Theo A .doc" }); q.Options.Add(new QuestionOption { Label = "Theo B .dwg" });
                f.Items.Add(q);
                c.AddAskCard(f, x => got = x); Pump();
                Assert.DoesNotContain(All<TextBox>(c.AskWindowForTest), t => t.Tag as string == "other");
                Assert.False(Has(c.AskWindowForTest, "đề xuất"));
                Click(Opt(c.AskWindowForTest, "Theo B"));
                Assert.Equal("Theo B .dwg", got.Items[0].Answer);
                Assert.Equal(0, sent);
                Assert.Null(c.AskWindowForTest);
            });
        }

        // ---- FB-14: popup 2 phần, popup làm xong

        [Fact]
        public void TwoParts_ExplanationScrolls_ButtonsStayOutsideIt()
        {
            Sta(() =>
            {
                var c = Palette();
                List<string> zoomed = null;
                c.ZoomRequested += h => zoomed = h;
                c.AddConfirmCard("c1", "Xóa 57 đối tượng?", 57, new List<string> { "2A" });
                c.SetConfirmDetails("c1", new List<AskRow> { new AskRow("• 57 LINE trên layer A-TEMP", handles: new List<string> { "2B" }) });
                c.SetConfirmDetails("khac", new List<AskRow> { new AskRow("của câu khác") }); Pump();
                var w = c.AskWindowForTest;
                var top = All<ScrollViewer>(w).Single(x => x.Tag as string == "top");
                var bottom = All<DockPanel>(w).Single(x => x.Tag as string == "bottom");
                Assert.True(Has(top, "57 LINE trên layer A-TEMP") && !Has(w, "của câu khác"));
                Assert.True(Has(bottom, "Xóa 57 đối tượng?"));
                Assert.Contains(All<Button>(bottom), b => b.Tag as string == "Đồng ý");
                Assert.DoesNotContain(All<Button>(top), b => b.Tag as string == "Đồng ý");
                All<TextBlock>(top).First(t => t.Text.Contains("57 LINE")).RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
                Assert.Equal(new[] { "2B" }, zoomed);
                c.ClearHistory(); Pump();

                c.AddPlanCard("p", "vẽ cả tầng", Enumerable.Range(1, 80).Select(n => "Bước dài số " + n).ToList()); Pump();
                w = c.AskWindowForTest; w.UpdateLayout();
                top = All<ScrollViewer>(w).Single(x => x.Tag as string == "top");
                Assert.True(top.ScrollableHeight > 0);
                var go = Opt(w, "Làm");
                var at = go.TransformToAncestor(w).Transform(new Point(0, go.ActualHeight));
                Assert.True(at.Y <= w.ActualHeight);
                c.ClearHistory();
            });
        }

        [Fact]
        public void SeveralQuestionsWait_RequiredFirst_OneAfterAnother()
        {
            Sta(() =>
            {
                var c = Palette();
                c.SetBusy(true);
                c.AddSkillDraftCard("chuan-x", "Chuẩn công ty", "x.md");
                c.AddPlanCard("p", "vẽ tầng 1", new List<string> { "Tường" });
                c.SetBusy(false); Pump();
                Assert.True(Has(c.AskWindowForTest, "Kế hoạch chờ cậu duyệt"));
                c.AskWindowForTest.Close(); Pump();
                var bar = All<Button>(c).Single(b => b.Tag as string == "ask-bar");
                Assert.Contains("2 câu", (string)bar.Content);
                Click(bar);
                Click(Opt(c.AskWindowForTest, "Bỏ"));
                Assert.True(Has(c.AskWindowForTest, "Bản nháp skill: chuan-x"));
                Click(Opt(c.AskWindowForTest, "Để sau"));
                Assert.Null(c.AskWindowForTest);
                Assert.Equal("", c.BusyLineForTest);
            });
        }

        [Fact]
        public void DonePopup_StaysUntilClosed_Merges_UndoOnlyWhileValid()
        {
            Sta(() =>
            {
                var c = Palette();
                int undo = 0;
                c.UndoTurnRequested += () => undo++;
                Button B(string t) => All<Button>(c.DoneWindowForTest).FirstOrDefault(b => (b.Content as string ?? "").Contains(t));
                c.ShowDone(new DoneItem { Turn = true, Summary = "Thêm 4", Markdown = "Đã vẽ **hành lang**", CanUndo = true, Zoom = new List<string> { "1" } }); Pump();
                Assert.True(Has(c.DoneWindowForTest, "Thêm 4"));
                Click(B("Hoàn tác"));
                Assert.Equal(1, undo);
                c.SetUndoAvailable(false); Pump();
                Assert.Null(B("Hoàn tác"));
                var first = c.DoneWindowForTest;
                c.ShowDone(new DoneItem { Title = "Đã lưu bộ quy tắc", Summary = "PCCC" }); Pump();
                Assert.Same(first, c.DoneWindowForTest);
                Assert.True(Has(first, "2 việc đã xong") && Has(first, "Thêm 4") && Has(c, "✓ Đã lưu bộ quy tắc: PCCC"));
                c.SetBusy(true); c.SetBusy(false); Pump();
                Assert.NotNull(c.DoneWindowForTest);                     // không tự đóng
                c.ClearHistory(); Pump();
                Assert.NotNull(c.DoneWindowForTest);
                Assert.Null(B("Xem trên bản vẽ"));                       // bản vẽ cũ: không còn nút trỏ vào đó
                Click(B("Đóng"));
                Assert.Null(c.DoneWindowForTest);
                c.ApplySettings(new PaletteSettings { DonePopup = false });
                c.ShowDone(new DoneItem { Turn = true, Summary = "x" }); Pump();
                Assert.Null(c.DoneWindowForTest);
            });
        }

        [Fact]
        public void Questions_ShowTheContextAndEarlierAnswers()
        {
            Sta(() =>
            {
                var c = Palette();
                var q = JsonCodec.ParseObject("{\"q\":[{\"question\":\"Theo điều nào?\",\"options\":[{\"label\":\"Điều 3\"}]},{\"question\":\"Dài?\"}],\"c\":\"| Điều | Rộng |\\n|---|---|\\n| 3 | 1,4 m |\"}");
                c.AddAskCard(QuestionFlow.Parse(q["q"], q["c"])); Pump();
                Assert.Contains("1,4 m", All<MarkdownView>(c.AskWindowForTest).Single().Markdown);
                Click(Opt(c.AskWindowForTest, "Điều 3"));
                Assert.True(Has(c.AskWindowForTest, "✓ Theo điều nào? → Điều 3"));
                c.ClearHistory();
            });
        }

        // ---- FB-15 đợt 1: vi phạm quy tắc

        [Fact]
        public void Violations_PickSome_RefusedKeepsAsking_KeepEndsIt()
        {
            Sta(() =>
            {
                var c = Palette();
                RuleFinding F(string id, string msg, string h) { var f = new RuleFinding { Rule = new Rule { Id = id, Object = "hành lang", Param = "chiều rộng", Op = ">=", Value = 1.4, Unit = "m", Source = "Điều 3" }, Message = msg }; f.Handles.Add(h); return f; }
                var a = F("1", "Rộng 1,2 m", "1A"); var b = F("2", "Rộng 1,3 m", "1B");
                List<RuleFinding> fix = null; int kept = 0, cleared = 0; bool accept = false;
                ViolationAsk Q()
                {
                    var q = new ViolationAsk { Title = "Chưa xong: còn 2 vi phạm quy tắc", Summary = "2 chỗ vi phạm", Fix = x => { fix = x; return accept; }, Keep = () => kept++, ClearMarks = () => cleared++ };
                    q.Groups.Add(("Do lượt này", new List<RuleFinding> { a }));
                    q.Groups.Add(("Đã có từ trước", new List<RuleFinding> { b }));
                    q.Extra.Add(new AskRow("Không kiểm được (1)", bold: true));
                    return q;
                }
                c.AddViolations(Q(), "📏 Kiểm tra: 2 vi phạm"); Pump();
                var w = c.AskWindowForTest;
                Assert.True(Has(w, "Do lượt này (1)") && Has(w, "Đã có từ trước (1)") && Has(w, "Điều 3") && Has(w, "Không kiểm được (1)"));
                Assert.Empty(All<CheckBox>(w));
                Click(Opt(w, "Chọn từng cái"));
                Click(Opt(w, "Sửa các mục đã chọn"));
                Assert.Null(fix);                                        // chưa tích gì
                All<CheckBox>(w).First().IsChecked = true;
                Click(Opt(w, "Sửa các mục đã chọn"));
                Assert.Same(a, Assert.Single(fix));
                Assert.NotNull(c.AskWindowForTest);                      // chưa nhận: còn hỏi
                Click(All<Button>(w).Single(x => x.Content as string == "‹ Quay lại"));
                Click(All<Button>(w).Single(x => x.Content as string == "Xóa đánh dấu"));
                Assert.Equal(1, cleared);
                accept = true;
                Click(Opt(w, "Sửa tất cả (2)"));
                Assert.Equal(2, fix.Count);
                Assert.Null(c.AskWindowForTest);
                c.AddViolations(Q(), "📏 Kiểm tra: 2 vi phạm"); Pump();
                Click(Opt(c.AskWindowForTest, "Giữ nguyên"));
                Assert.Equal(1, kept);
                Assert.Null(c.AskWindowForTest);
                Assert.All(All<Button>(c).Where(x => x.Tag as string == "violations-open"), x => Assert.False(x.IsEnabled));
            });
        }

        // ---- FB-15 đợt 2: đối tượng nào trong bản vẽ

        [Fact]
        public void ObjectMatch_OneAtATime_PickAgain_Absent_Later()
        {
            Sta(() =>
            {
                var c = Palette();
                List<ObjectMap> maps = null; List<string> absent = null; bool? all = null;
                ObjectMatchAsk Q(params string[] objects)
                {
                    maps = null; absent = null; all = null;
                    var q = new ObjectMatchAsk { Done = (m, a, f) => { maps = m; absent = a; all = f; } };
                    q.Names.Add(new DrawingName { Name = "A-DOOR", Count = 4, Kinds = "4 line", Handles = { "1" } });
                    q.Names.Add(new DrawingName { Name = "CUA-1", IsBlock = true, Count = 2, Kinds = "2 block", Handles = { "2" } });
                    foreach (var o in objects) q.Items.Add(new ObjectMatchAsk.Item { Object = o, Proposal = new ObjectMap { Object = o, Blocks = { "CUA-*" } }, Rules = { "chiều rộng ≥ 900 mm" } });
                    return q;
                }
                c.AddObjectMatch(Q("cửa", "bình", "thang")); Pump();
                var w = c.AskWindowForTest;
                Assert.True(Has(w, "Đối tượng 1/3") && Has(w, "block CUA-*") && Has(w, "chiều rộng ≥ 900 mm") && Has(w, "Block CUA-1 · 2 đối tượng"));
                Click(Opt(w, "Chọn lại"));
                var ticks = All<CheckBox>(w).ToList();
                Assert.Equal(new bool?[] { true, false }, ticks.Select(x => x.IsChecked).ToArray());   // cái đang đề xuất đứng đầu, tích sẵn
                ticks[0].IsChecked = false; ticks[1].IsChecked = true;
                Click(Opt(w, "Dùng các mục đã tích"));
                Assert.True(Has(w, "Đối tượng 2/3"));
                Click(Opt(w, "Không có trong bản vẽ"));
                Click(Opt(w, "Đúng"));
                Assert.Null(c.AskWindowForTest);
                Assert.Equal(new[] { "layer A-DOOR", "block CUA-*" }, maps.Select(m => m.Describe()).ToArray());
                Assert.Equal(new[] { "bình" }, absent.ToArray());
                Assert.True(all);

                c.AddObjectMatch(Q("cửa", "bình")); Pump();
                Click(Opt(c.AskWindowForTest, "Đúng hết 2"));
                Assert.Equal(2, maps.Count);
                c.AddObjectMatch(Q("cửa", "bình")); Pump();
                Click(Opt(c.AskWindowForTest, "Để sau"));
                Assert.Empty(maps);
                Assert.False(all);
                c.AddObjectMatch(Q("cửa")); Pump();
                c.AddUserMessage(new ChatEntry { Role = "user", Text = "vẽ tiếp" }); Pump();   // gõ tin khác: bỏ câu hỏi, chưa kiểm
                Assert.Null(c.AskWindowForTest);
                Assert.Null(maps);
            });
        }

        // ---- FB-18: thẻ tiến độ rà soát

        [Fact]
        public void ReviewCard_OneCard_StaysLast_StopOnce_GoneWhenDone()
        {
            Sta(() =>
            {
                var c = Palette();
                int stop = 0;
                c.ReviewStopRequested += () => stop++;
                Button B() => All<Button>(c).Single(b => b.Tag as string == "review-stop");
                c.SetReviewProgress("Đang đọc 120/340 file · lượt 3", 0.35, "Ước tính còn 220 file"); Pump();
                c.AddUserMessage(new ChatEntry { Role = "user", Text = "[Plugin tự gửi] Đọc tiếp" });
                c.SetReviewProgress("Đang đọc 130/340 file · lượt 4", 0.38, null); Pump();
                Assert.True(Has(c, "130/340") && !Has(c, "120/340"));
                Click(B());
                Assert.Equal(1, stop);
                Assert.False(B().IsEnabled);
                c.SetReviewProgress(null, 0, null); Pump();
                Assert.DoesNotContain(All<Button>(c), b => b.Tag as string == "review-stop");
                c.SetReviewProgress("x", 0, null); c.ClearHistory(); c.SetReviewProgress("y", 0, null); Pump();
                Assert.True(B().IsEnabled);
            });
        }

        [Fact]
        public void Violations_InsideAnXref_AreReportedButNeverOfferedForFixing()
        {
            Sta(() =>
            {
                var c = Palette();
                RuleFinding F(string id, string h, bool xref) { var f = new RuleFinding { Rule = new Rule { Id = id, Object = "cửa", Param = "chiều rộng", Op = ">=", Value = 900, Unit = "mm" }, Message = "Cửa " + h, ReadOnly = xref }; f.Handles.Add(h); return f; }
                var mine = F("1", "1A", false); var nen = F("1", "2F>3", true);
                List<RuleFinding> fix = null;
                ViolationAsk Q(params (string, List<RuleFinding>)[] g) { var q = new ViolationAsk { Title = "Còn vi phạm", Fix = x => { fix = x; return true; }, Keep = () => { } }; q.Groups.AddRange(g); return q; }
                c.AddViolations(Q(("Vi phạm", new List<RuleFinding> { mine }), ("Trong bản vẽ nền", new List<RuleFinding> { nen })), "📏"); Pump();
                Assert.True(Has(c.AskWindowForTest, "Trong bản vẽ nền (1)"));
                Click(Opt(c.AskWindowForTest, "Sửa tất cả (1)"));
                Assert.Same(mine, Assert.Single(fix));
                c.AddViolations(Q(("Trong bản vẽ nền", new List<RuleFinding> { nen })), "📏"); Pump();
                Assert.True(Has(c.AskWindowForTest, "không sửa ở đây được"));
                Assert.DoesNotContain(All<Button>(c.AskWindowForTest), b => b.Tag is string s && (s.StartsWith("Sửa") || s.StartsWith("Chọn từng")));
                Click(Opt(c.AskWindowForTest, "Giữ nguyên"));
                Assert.Null(c.AskWindowForTest);
            });
        }

        [Fact]
        public void Choice_OnePickAnswersOnce_AndLocksTheCard()
        {
            Sta(() =>
            {
                var c = Palette();
                var log = new List<string>();
                c.AddChoice("⚠", "Còn 2 vi phạm quy tắc", "Vẫn in?", new List<AskRow> { new AskRow("• Cửa hẹp", warn: true) }, ("Vẫn in", "Giữ nguyên", () => log.Add("in")), ("Xem vi phạm", "", () => log.Add("xem")), ("Hủy", "", () => log.Add("huy")));
                Pump();
                var w = c.AskWindowForTest;
                Assert.True(Has(w, "Vẫn in?") && Has(w, "Cửa hẹp"));
                Assert.Equal("Vẫn in?", c.WaitingQuestion);
                Click(Opt(w, "Xem vi phạm"));
                Assert.Equal(new[] { "xem" }, log);
                Assert.Null(c.AskWindowForTest);
                Assert.All(All<Button>(c).Where(b => b.Tag as string == "choice"), b => Assert.False(b.IsEnabled));
            });
        }

        [Fact]
        public void DonePopup_MoreButtonClosesItAndRuns()
        {
            Sta(() =>
            {
                var c = Palette();
                int more = 0;
                c.ShowDone(new DoneItem { Glyph = "⚠", Title = "Đã lưu, còn 1 vi phạm quy tắc", MoreLabel = "Xem vi phạm", More = () => more++ }); Pump();
                Click(All<Button>(c.DoneWindowForTest).Single(b => b.Content as string == "Xem vi phạm"));
                Assert.Equal(1, more);
                Assert.Null(c.DoneWindowForTest);
            });
        }

        // ---- FB-26: Hỏi kỹ

        [Fact]
        public void AskCareful_IsASetting_OffByDefault()
        {
            Sta(() =>
            {
                var c = new ChatControl { Width = 400, Height = 700 };
                PaletteSettings got = null;
                c.SettingsChanged += s => got = s;
                c.ApplySettings(new PaletteSettings());
                var f = typeof(ChatControl).GetField("_askCareful", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var box = (CheckBox)f.GetValue(c);   // nằm trong popup ⚙ chưa mở
                Assert.False(box.IsChecked);
                box.IsChecked = true; Pump();
                Assert.True(got.AskCareful);
                c.ApplySettings(new PaletteSettings { AskCareful = true });
                Assert.True(box.IsChecked);
            });
        }

        // ---- 0.9.18, FB-4 và FB-5

        [Fact]
        public void ReopenPalette_IsASetting_OnByDefault()
        {
            Sta(() =>
            {
                var c = new ChatControl { Width = 400, Height = 700 };
                PaletteSettings got = null;
                c.SettingsChanged += s => got = s;
                c.ApplySettings(new PaletteSettings());
                var f = typeof(ChatControl).GetField("_reopen", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var box = (CheckBox)f.GetValue(c);
                Assert.True(box.IsChecked);
                box.IsChecked = false; Pump();
                Assert.False(got.ReopenPalette);
                Assert.True(got.Hotkey);   // ô bên cạnh không đổi theo
                c.ApplySettings(new PaletteSettings { ReopenPalette = false });
                Assert.False(box.IsChecked);
            });
        }

        [Fact]
        public void LongAnswer_RedrawnLessOften_IsCompleteAtTheEnd()
        {
            Sta(() =>
            {
                var c = Palette();
                c.BeginAssistant();
                var text = string.Concat(Enumerable.Range(1, 400).Select(i => $"Dòng {i} của câu trả lời dài.\n\n")) + "Câu cuối cùng.";
                for (int i = 0; i < text.Length; i += 500) { c.AppendAssistant(text.Substring(i, Math.Min(500, text.Length - i))); Pump(); }
                c.EndAssistant(new ChatEntry { Role = "assistant", Text = text }, false); Pump();
                var doc = All<MarkdownView>(c).Last().Document;   // chữ thật sự đang hiện, không phải chuỗi gốc
                var shown = new System.Windows.Documents.TextRange(doc.ContentStart, doc.ContentEnd).Text;
                Assert.Contains("Dòng 1 của câu trả lời dài.", shown);
                Assert.Contains("Dòng 400 của câu trả lời dài.", shown);
                Assert.Contains("Câu cuối cùng.", shown);
            });
        }

        [Fact]
        public void Done_WithoutDecisions_HasNoSuchSection()
        {
            Sta(() =>
            {
                var c = Palette();
                c.ShowDone(new DoneItem { Turn = true, Summary = "Thêm 4", Markdown = "Đã vẽ" }); Pump();
                Assert.False(Has(c.DoneWindowForTest, "tự quyết"));
            });
        }

        // ---- FB-24: Tự động làm

        [Fact]
        public void AutoDecide_TickBesideSend_ShowsItIsOn_LockedWhileRunning()
        {
            Sta(() =>
            {
                var c = Palette();
                var log = new List<bool>();
                c.AutoDecideChanged += on => log.Add(on);
                var box = All<CheckBox>(c).Single(b => b.Tag as string == "auto-decide");
                var line = All<TextBlock>(c).Single(b => b.Tag as string == "auto-line");
                Assert.False(box.IsChecked);
                Assert.Equal(Visibility.Collapsed, line.Visibility);
                box.IsChecked = true; Pump();
                Assert.Equal(new[] { true }, log);
                Assert.Equal(Visibility.Visible, line.Visibility);
                c.SetAutoDecide(false); Pump();                          // mở đoạn chat khác: chỉ hiện, không báo ngược
                Assert.Single(log);
                Assert.False(box.IsChecked);
                Assert.Equal(Visibility.Collapsed, line.Visibility);
                c.SetBusy(true); Pump();
                Assert.False(box.IsEnabled);
                c.SetBusy(false); Pump();
                Assert.True(box.IsEnabled);
                // khung chat hẹp: ô tick và nút Gửi không bị các nút bên trái che
                foreach (double w in new[] { 280.0, 400.0 })
                {
                    c.Width = w;
                    c.Measure(new Size(w, 700)); c.Arrange(new Rect(0, 0, w, 700)); c.UpdateLayout();
                    var send = All<Button>(c).Single(b => b.Content as string == "Gửi");
                    double boxLeft = box.TranslatePoint(new Point(0, 0), c).X, sendLeft = send.TranslatePoint(new Point(0, 0), c).X;
                    Assert.True(boxLeft > 0 && boxLeft + box.ActualWidth <= sendLeft + 0.5 && sendLeft + send.ActualWidth <= w, $"{w}: {boxLeft} {box.ActualWidth} {sendLeft} {send.ActualWidth}");
                }
            });
        }

        [Fact]
        public void Done_ListsWhatWasDecided_AboveTheReply()
        {
            Sta(() =>
            {
                var c = Palette();
                List<string> zoomed = null;
                c.ZoomRequested += h => zoomed = h.ToList();
                var item = new DoneItem { Turn = true, Summary = "Thêm 4", Markdown = "Đã vẽ" };
                item.Decisions.Add(new AskRow("CAD đã tự quyết (2), 1 giả định cần cậu xem lại", bold: true));
                item.Decisions.Add(new AskRow("⚠ Giả định: Bề rộng cửa → 700", warn: true));
                item.Decisions.Add(new AskRow("• Sửa 30 đối tượng", handles: new List<string> { "1A" }));
                c.ShowDone(item); Pump();
                var w = c.DoneWindowForTest;
                Assert.True(Has(w, "CAD đã tự quyết (2)") && Has(w, "Giả định: Bề rộng cửa"));
                var row = All<TextBlock>(w).Single(t => t.Text == "• Sửa 30 đối tượng");
                row.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
                Assert.Equal(new[] { "1A" }, zoomed);
            });
        }

        // ---- FB-23: popup cân đối với nội dung

        private static AskWindow Popup(int planRows, int options, string detail, Rect screen, double font = 13, string text = "Làm theo kế hoạch này chứ?")
        {
            WindowTools.WorkArea = () => screen;
            var v = new AskView { Title = "Kế hoạch chờ cậu duyệt", Text = text, Other = t => true };
            if (planRows > 0) v.Top.Add(new AskSection { Rows = Enumerable.Range(1, planRows).Select(n => new AskRow($"{n}. Vẽ tường trục {n} dày 200, nối vào tường đã có rồi đặt cửa")).ToList() });
            for (int n = 1; n <= options; n++) v.Options.Add(("Lựa chọn " + n, detail, () => { }));
            var w = new AskWindow(null, new System.Windows.Media.FontFamily("Segoe UI"), font);
            w.Set(v);
            w.Show();
            Pump(); Pump();
            w.UpdateLayout();
            return w;
        }

        private static T Part<T>(AskWindow w, string tag) where T : FrameworkElement => All<T>(w).Single(x => x.Tag as string == tag);
        private static double Bottom(AskWindow w, FrameworkElement e) => e.TransformToAncestor(w).Transform(new Point(0, e.ActualHeight)).Y;

        private static void WithScreen(Action a)
        {
            var old = WindowTools.WorkArea;
            Sta(() => { try { a(); } finally { WindowTools.WorkArea = old; } });
        }

        [Fact]
        public void LongPlan_FourOptions_ExplanationGetsMostOfTheDefaultWindow()
        {
            WithScreen(() =>
            {
                var w = Popup(40, 4, "Mô tả ngắn của lựa chọn này để biết nó làm gì", new Rect(0, 0, 1000, 720));
                Assert.InRange(w.Width, 820, 900);
                Assert.InRange(w.Height, 560, 577);
                var top = Part<ScrollViewer>(w, "top"); var bottom = (FrameworkElement)Part<DockPanel>(w, "bottom").Parent;
                Assert.True(top.ActualHeight / (top.ActualHeight + bottom.ActualHeight) >= 0.55, $"trên {top.ActualHeight:0}, dưới {bottom.ActualHeight:0}");
                Assert.Equal(0, Part<ScrollViewer>(w, "question").ScrollableHeight);
                Assert.True(Bottom(w, Part<TextBox>(w, "other")) <= w.ActualHeight);   // ô trả lời khác không bị đẩy khuất
                Assert.True(Part<ScrollViewer>(w, "options").ActualHeight >= 55);
                w.Close();
            });
        }

        [Fact]
        public void ShortQuestion_CompactWindow_NoEmptySpace()
        {
            WithScreen(() =>
            {
                var w = Popup(0, 2, "", new Rect(0, 0, 1000, 720));
                Assert.Equal(560, w.Width, 0);
                Assert.InRange(w.Height, 259, 300);
                w.Close();
                w = Popup(3, 2, "", new Rect(0, 0, 1000, 720));
                Assert.Equal(0, Part<ScrollViewer>(w, "top").ScrollableHeight);
                Assert.Equal(0, Part<ScrollViewer>(w, "options").ScrollableHeight);
                Assert.True(w.Height < 420, $"cao {w.Height:0}");
                Assert.Equal(Visibility.Collapsed, Part<System.Windows.Controls.Primitives.Thumb>(w, "split").Visibility);   // đủ chỗ: không cần thanh kéo
                w.Close();
            });
        }

        [Fact]
        public void Splitter_IsRememberedForTheNextPopup_ResizedWindowToo()
        {
            WithScreen(() =>
            {
                var screen = new Rect(0, 0, 1000, 720);
                var w = Popup(40, 8, "Mô tả", screen);
                double before = Part<ScrollViewer>(w, "top").ActualHeight;
                Part<System.Windows.Controls.Primitives.Thumb>(w, "split").RaiseEvent(new System.Windows.Controls.Primitives.DragDeltaEventArgs(0, -80) { RoutedEvent = System.Windows.Controls.Primitives.Thumb.DragDeltaEvent });
                Pump(); w.UpdateLayout();
                double after = Part<ScrollViewer>(w, "top").ActualHeight;
                Assert.InRange(before - after, 70, 90);
                w.Close(); Pump();
                w = Popup(40, 8, "Mô tả", screen);
                Assert.InRange(Part<ScrollViewer>(w, "top").ActualHeight, after - 4, after + 4);
                w.Width = 700; w.Height = 500; Pump();
                w.Close(); Pump();
                w = Popup(40, 8, "Mô tả", screen);
                Assert.Equal((700.0, 500.0), (Math.Round(w.Width), Math.Round(w.Height)));
                w.Close(); Pump();
                w = Popup(0, 2, "", screen);                                            // popup ngắn không bị kéo to theo
                Assert.Equal(560, w.Width, 0);
                w.Close();
            });
        }

        [Fact]
        public void SmallScreen_LargeFont_ButtonsStayReachable()
        {
            WithScreen(() =>
            {
                var screen = new Rect(0, 0, 900, 560);
                var w = Popup(40, 4, "Mô tả", screen, 20);
                Assert.True(w.ActualHeight <= screen.Height && w.ActualWidth <= screen.Width, $"{w.ActualWidth:0}×{w.ActualHeight:0}");
                Assert.True(Bottom(w, Part<TextBox>(w, "other")) <= w.ActualHeight);
                Assert.True(Part<ScrollViewer>(w, "options").ActualHeight >= 40);
                w.Close();
            });
        }

        [Fact]
        public void NextQuestionWithMoreText_GrowsTheOpenPopup()
        {
            WithScreen(() =>
            {
                var w = Popup(0, 2, "", new Rect(0, 0, 1000, 720));
                double h = w.Height;
                var v = new AskView { Text = "Câu 2" };
                v.Top.Add(new AskSection { Rows = Enumerable.Range(1, 40).Select(n => new AskRow("Dòng " + n)).ToList() });
                w.Set(v); Pump();
                Assert.True(w.Height > h + 200 && w.Width > 800);
                w.Left += 40; Pump();                                                   // dời chỗ để chắc chắn được nhớ
                w.Close(); Pump();
                w = Popup(0, 2, "", new Rect(0, 0, 1000, 720));                         // tự nới không phải là người dùng kéo: popup ngắn sau vẫn gọn
                Assert.Equal(560, w.Width, 0);
                w.Close();
            });
        }
    }
}
