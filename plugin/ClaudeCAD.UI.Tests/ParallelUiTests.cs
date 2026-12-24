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
    /// <summary>Hàng chờ giữa các tab (docs/spec-lam-viec-song-song.md, đợt 1): xem tab khác khi đang chạy, popup của tab đang chờ.</summary>
    [Collection("WindowPlacement")]
    public class ParallelUiTests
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
        private static bool Has(DependencyObject o, string text) => All<TextBlock>(o).Any(t => t.Text.Contains(text)) || All<TextBox>(o).Any(t => t.Text.Contains(text));

        private readonly ChatTranscript _a = new ChatTranscript { DrawingName = "a.dwg" };
        private ChatTranscript _b;

        private ChatControl Palette()
        {
            _a.Entries.Add(new ChatEntry { Role = "user", Text = "vẽ lưới trục" });
            _b = _a.NewTab();
            _b.Entries.Add(new ChatEntry { Role = "user", Text = "ghi kích thước" });
            var c = new ChatControl { Width = 360, Height = 700 };
            c.ApplySettings(new PaletteSettings());
            c.LoadTranscript(_a, false);
            Tabs(c, _a, _a);
            Pump();
            return c;
        }

        private void Tabs(ChatControl c, ChatTranscript view, ChatTranscript working, bool queued = false) =>
            c.SetTabs(new[] { _a, _b }.Select(x => new ChatTab(x.TabId, x.Title, x.FirstRequest, x == view, false, x.Topic, x == working, queued && x != working)).ToList());

        [Fact]
        public void LookingAtAnotherTab_TheRunningOneKeepsWriting()
        {
            Sta(() =>
            {
                var c = Palette();
                c.SetBusy(true);
                c.BeginAssistant();
                c.ShowPeek(_b);
                Tabs(c, _b, _a, queued: true);
                c.SetQueued("thêm chữ", TabQueueText.After(new[] { 1 }));
                Pump();
                Assert.True(c.Peeking);
                Assert.True(Has(c.ShownMessagesForTest, "ghi kích thước"));
                Assert.False(Has(c.ShownMessagesForTest, "vẽ lưới trục"));
                Assert.Equal("⏳ Đang chờ · sau luồng 1: thêm chữ", c.QueuedTextForTest);
                Assert.Equal(("⏳", "◷"), (c.TabMarkForTest(0), c.TabMarkForTest(1)));
                c.AddNote("ghi chú của luồng 1");
                Pump();
                Assert.False(Has(c.ShownMessagesForTest, "ghi chú của luồng 1"));   // không lẫn vào tab đang xem
                c.EndPeek();
                Pump();
                Assert.True(Has(c.ShownMessagesForTest, "vẽ lưới trục"));
                Assert.True(Has(c.ShownMessagesForTest, "ghi chú của luồng 1"));
            });
        }

        [Fact]
        public void QuestionOfTheFirstTab_StaysOpen_WhileTheSecondRuns_AndIsAnsweredLater()
        {
            Sta(() =>
            {
                var c = Palette();
                var answered = new List<(string id, bool yes)>();
                var later = new List<(string tab, Action run, Action drop)>();
                c.ConfirmAnswered += (id, yes) => answered.Add((id, yes));
                c.AnswerLater = (tab, run, drop) => later.Add((tab, run, drop));
                c.SetBusy(true);
                c.AddConfirmCard("k1", "Xóa 30 tường?", 30, new List<string>());
                Pump();
                Assert.Null(c.AskWindowForTest);   // lượt của chính tab đó chưa dừng
                c.SetBusy(false); Pump();
                Assert.NotNull(c.AskWindowForTest);

                c.LoadTranscript(_b, false, sameDrawing: true);   // tab 2 có tin chờ: chạy luôn
                Tabs(c, _b, _b);
                c.AddUserMessage(new ChatEntry { Role = "user", Text = "ghi chữ" });
                c.SetBusy(true); Pump();
                Assert.NotNull(c.AskWindowForTest);
                Assert.True(c.HasAsk(_a.TabId));
                Assert.Equal(("⏸", "⏳"), (c.TabMarkForTest(0), c.TabMarkForTest(1)));

                c.MarkAsksStale(_b.TabId); Pump();
                Assert.True(Has(c.AskWindowForTest, "luồng khác sửa"));

                Click(Opt(c.AskWindowForTest, "Đồng ý"));
                Assert.Empty(answered);   // chờ tab 2 xong lượt
                Assert.Equal(_a.TabId, later.Single().tab);
                Assert.Null(c.AskWindowForTest);

                c.SetBusy(false);
                c.LoadTranscript(_a, false, sameDrawing: true); Pump();
                later[0].run(); Pump();
                Assert.Equal(new[] { ("k1", true) }, answered);
                Assert.Null(c.AskWindowForTest);
                c.EndAsk();
            });
        }

        [Fact]
        public void DroppingAWaitingAnswer_BringsTheQuestionBack()
        {
            Sta(() =>
            {
                var c = Palette();
                Action drop = null;
                c.AnswerLater = (tab, run, d) => drop = d;
                c.AddConfirmCard("k1", "Xóa 30 tường?", 30, new List<string>()); Pump();
                c.LoadTranscript(_b, false, sameDrawing: true);
                c.SetBusy(true); Pump();
                Click(Opt(c.AskWindowForTest, "Đồng ý"));
                Assert.False(c.HasAsk(_a.TabId));
                drop(); Pump();
                Assert.True(c.HasAsk(_a.TabId));
                Assert.NotNull(c.AskWindowForTest);
                c.EndAsksOf(_a.TabId); Pump();
                Assert.Null(c.AskWindowForTest);
            });
        }

        [Fact]
        public void TypedAnswer_CarriesItsTab()
        {
            Sta(() =>
            {
                var c = Palette();
                ComposedMessage sent = null;
                c.SendRequested += m => sent = m;
                c.AddAskCard(new QuestionFlow { Items = { new UserQuestion { Text = "Tường dày bao nhiêu?", Options = { new QuestionOption { Label = "200" }, new QuestionOption { Label = "100" } } } } }); Pump();
                c.LoadTranscript(_b, false, sameDrawing: true);
                c.SetBusy(true); Pump();
                Click(Opt(c.AskWindowForTest, "200"));
                Assert.Equal(_a.TabId, sent.TabId);
                Assert.Contains("200", sent.Text);
            });
        }

        [Fact]
        public void LeavingTheDrawing_EndsEveryQuestion()
        {
            Sta(() =>
            {
                var c = Palette();
                c.AddConfirmCard("k1", "Xóa 30 tường?", 30, new List<string>()); Pump();
                c.LoadTranscript(_b, false, sameDrawing: true);
                c.LoadTranscript(new ChatTranscript { DrawingName = "b.dwg" }, false); Pump();
                Assert.False(c.HasAsk(_a.TabId));
                Assert.Null(c.AskWindowForTest);
            });
        }

        [Fact]
        public void UndoTakenByAnotherTab_IsShownDisabledWithTheReason()
        {
            Sta(() =>
            {
                var c = Palette();
                var changes = new ChangeSummary();
                changes.Added = 3;
                _a.Entries.Add(new ChatEntry { Role = "assistant", Text = "Đã vẽ", Changes = changes });
                Button Undo() => All<Button>(c.ShownMessagesForTest).Single(b => b.Content as string == "Hoàn tác lượt này" || All<TextBlock>(b).Any(t => t.Text == "Hoàn tác lượt này"));
                c.LoadTranscript(_a, false, sameDrawing: true, undoLost: "luồng khác đã sửa"); Pump();
                Assert.Equal((Visibility.Visible, false, "luồng khác đã sửa"), (Undo().Visibility, Undo().IsEnabled, Undo().ToolTip as string));
                c.LoadTranscript(_a, true, sameDrawing: true); Pump();
                Assert.True(Undo().IsEnabled);
            });
        }
    }
}
