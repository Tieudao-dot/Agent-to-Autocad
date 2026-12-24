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
        public void OpeningASecondTab_WhileAQuestionIsOpen_NamesTheTabInThePopup()
        {
            Sta(() =>
            {
                var c = Palette();
                ChatTab Of(ChatTranscript x) => new ChatTab(x.TabId, x.Title, x.FirstRequest, x == _a, false, x.Topic, x == _a, false);
                c.SetTabs(new List<ChatTab> { Of(_a) });
                c.AddConfirmCard("k1", "Xóa 30 tường?", 30, new List<string>()); Pump();
                Assert.False(Has(c.AskWindowForTest, "luồng " + _a.Title));
                c.SetTabs(new List<ChatTab> { Of(_a), Of(_b) }); Pump();
                Assert.True(Has(c.AskWindowForTest, "luồng " + _a.Title));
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

        [Fact]
        public void NoteProposal_SavesOnlyTickedLines_ConflictStartsUnticked_LaterKeepsTheCard()
        {
            Sta(() =>
            {
                var c = Palette();
                List<string> saved = null;
                c.AddNoteProposal(new List<(string, string)> { ("Lưới trục 6×4", null), ("Tường 100", "Trái bộ quy tắc: tường 200") }, s => saved = s); Pump();
                Assert.False(c.HasAsk(_a.TabId));   // không bắt buộc
                Assert.Equal(new bool?[] { true, false }, All<CheckBox>(c.AskWindowForTest).Select(b => b.IsChecked).ToArray());
                Click(Opt(c.AskWindowForTest, "Để sau"));
                Assert.Null(c.AskWindowForTest);
                Assert.Null(saved);
                Click(All<Button>(c.ShownMessagesForTest).Single(b => b.Tag as string == "note-open"));
                Click(Opt(c.AskWindowForTest, "Ghi các dòng"));
                Assert.Equal(new[] { "Lưới trục 6×4" }, saved);
                Assert.Null(c.AskWindowForTest);
            });
        }

        [Fact]
        public void SharedNotesWindow_SendsOnlyWhatChanged()
        {
            Sta(() =>
            {
                var notes = new List<SharedNote> { new SharedNote { Id = "1", Text = "a1" }, new SharedNote { Id = "2", Text = "b2", Review = true }, new SharedNote { Id = "3", Text = "c3" } };
                var w = new SharedNotesWindow(null, "Nhà A", notes);
                SharedNotesWindow.Edits got = null;
                List<SharedNote> seen = null;
                w.Save = e => { got = e; return (notes, null); };
                w.Reviewed = s => { seen = s; foreach (var n in s) n.Review = false; return notes; };
                Button Tag(string t, int i = 0) => All<Button>(w).Where(b => b.Tag as string == t).ElementAt(i);
                Assert.Equal(Visibility.Visible, Tag("notes-review").Visibility);
                Click(Tag("notes-review"));
                Assert.Equal("2", seen.Single().Id);
                Assert.Equal(Visibility.Collapsed, Tag("notes-review").Visibility);
                Click(Tag("notes-save"));
                Assert.Null(got);   // chưa đổi gì
                All<TextBox>(w).First(b => b.Text == "a1").Text = "a1 mới";
                Click(Tag("notes-remove", 2));
                All<TextBox>(w).First(b => b.Tag as string == "notes-new").Text = "d4";
                Click(Tag("notes-save"));
                Assert.Equal(("1", "a1 mới"), (got.Changed.Single().note.Id, got.Changed.Single().text));
                Assert.Equal("3", got.Removed.Single().Id);
                Assert.Equal("d4", got.Added.Single());
            });
        }

        [Fact]
        public void OtherFiles_ShowInAStrip_UrgentFirst_AndOpenOnClick()
        {
            Sta(() =>
            {
                var c = Palette();
                string opened = null;
                c.SetFiles(new List<FileChip>
                {
                    new FileChip { Name = "KetCau.dwg", Mark = "⏳", Text = "đang chạy", Open = () => opened = "KetCau" },
                    new FileChip { Name = "MEP.dwg", Mark = "🔔", Text = "cần cậu mở ra để làm tiếp", Urgent = true, Open = () => opened = "MEP" },
                });
                Pump();
                var chips = All<Button>(c).Where(b => b.Tag as string == "file-chip").ToList();
                Assert.StartsWith("🔔 MEP.dwg", ((TextBlock)chips[0].Content).Text);
                Click(chips[1]);
                Assert.Equal("KetCau", opened);
                c.SetFiles(new List<FileChip>()); Pump();
                Assert.Empty(All<Button>(c).Where(b => b.Tag as string == "file-chip"));
            });
        }

        [Fact]
        public void Board_ListsEveryFileAndTab_BuiltWhenOpened_AndOpensTheTab()
        {
            Sta(() =>
            {
                var c = Palette();
                int built = 0;
                string opened = null;
                Func<List<FileBoard>> board = () => { built++; return new List<FileBoard>
                {
                    new FileBoard { Name = "A.dwg (đang mở)", Usage = "Lượt vừa rồi: ↑1k", Rows = { ("⏳ Luồng 1: đang chạy", false, null), ("◷ Luồng 2: 1 tin đang chờ", false, () => opened = "A2") } },
                    new FileBoard { Name = "B.dwg", Rows = { ("⏸ Luồng 1: chờ cậu trả lời", true, () => opened = "B1") } },
                }; };
                c.SetFiles(new List<FileChip>(), board); Pump();
                Assert.Empty(All<Button>(c).Where(b => b.Tag as string == "file-board"));   // không file nào khác có việc
                c.SetFiles(new List<FileChip> { new FileChip { Name = "B.dwg", Mark = "⏸", Text = "chờ cậu trả lời" } }, board); Pump();
                Assert.Single(All<Button>(c).Where(b => b.Tag as string == "file-board"));
                Assert.Equal(0, built);
                var rows = ChatControl.BoardMenu(board()).Items.OfType<MenuItem>().Where(i => i.Tag as string == "board-row").ToList();
                Assert.Equal(3, rows.Count);
                rows[2].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Assert.Equal("B1", opened);
            });
        }

        [Fact]
        public void PopupSaysWhichFileAsks()
        {
            Sta(() =>
            {
                var c = Palette();
                c.PopupFile = "KetCau.dwg";
                c.AddConfirmCard("k1", "Xóa 30 tường?", 30, new List<string>()); Pump();
                Assert.True(Has(c.AskWindowForTest, "KetCau.dwg"));
                Assert.True(c.AnyAsk);
                c.Shut(); Pump();
                Assert.Null(c.AskWindowForTest);
                Assert.False(c.AnyAsk);
            });
        }

        [Fact]
        public void TwoFilesAsk_OnePopupAtATime()
        {
            Sta(() =>
            {
                var a = Palette();
                var b = new ChatControl { Width = 360, Height = 700 };
                b.ApplySettings(new PaletteSettings());
                b.LoadTranscript(new ChatTranscript { DrawingName = "b.dwg" }, false);
                int shown = 0;
                b.AskShown += (t, x) => shown++;
                a.AddConfirmCard("a", "Xóa ở file A?", 1, new List<string>()); Pump();
                b.AddConfirmCard("b", "Xóa ở file B?", 1, new List<string>()); Pump();
                Assert.NotNull(a.AskWindowForTest);
                Assert.Null(b.AskWindowForTest);
                Assert.Equal(1, shown);                       // vẫn báo là file B có câu hỏi
                Assert.True(b.AskBarVisibleForTest);
                Click(Opt(a.AskWindowForTest, "Không"));
                Assert.Null(a.AskWindowForTest);
                Assert.True(Has(b.AskWindowForTest, "file B"));
                Click(Opt(b.AskWindowForTest, "Không"));
                Assert.Null(b.AskWindowForTest);
            });
        }

        [Fact]
        public void RequiredQuestionOfAnotherFile_GoesBeforeAnOptionalOne()
        {
            Sta(() =>
            {
                var a = Palette();
                var b = new ChatControl { Width = 360, Height = 700 };
                b.ApplySettings(new PaletteSettings());
                b.LoadTranscript(new ChatTranscript { DrawingName = "b.dwg" }, false);
                a.AddNoteProposal(new List<(string, string)> { ("Lưới trục 6×4", null) }, s => { }); Pump();
                Assert.NotNull(a.AskWindowForTest);
                b.AddConfirmCard("b", "Xóa ở file B?", 1, new List<string>()); Pump();
                Assert.Null(a.AskWindowForTest);
                Assert.True(Has(b.AskWindowForTest, "file B"));
                Click(Opt(b.AskWindowForTest, "Không"));
                Assert.NotNull(a.AskWindowForTest);   // xong câu bắt buộc thì câu kia hiện lại
                a.EndAsk(); a.Shut();
            });
        }

        [Fact]
        public void SendNow_OnlyForAPassedMessageOfTheRunningTab()
        {
            Sta(() =>
            {
                var c = Palette();
                int sent = 0;
                c.SendNowRequested += () => sent++;
                Button Now() => All<Button>(c).Single(b => b.Tag as string == "send-now");
                c.SetQueued("✉ từ luồng 1: đổi", null, true); Pump();
                Assert.Equal(Visibility.Visible, Now().Visibility);
                Click(Now());
                Assert.Equal(1, sent);
                c.SetQueued("tin thường"); Pump();
                Assert.Equal(Visibility.Collapsed, Now().Visibility);
            });
        }

        [Fact]
        public void QueuedSelections_AreJoined_WithoutDuplicates()
        {
            var a = new ClaudeCAD.Plugin.Drawing.PickedSelection { Handles = { "1A", "2B" }, HandleLayers = { "TUONG", "COT" }, Summary = "2 line" };
            var b = new ClaudeCAD.Plugin.Drawing.PickedSelection { Handles = { "2b", "3C" }, HandleLayers = { "COT", "DIM" } };
            var j = ClaudeCAD.Plugin.Drawing.PickedSelection.Join(a, b);
            Assert.Equal(new[] { "1A", "2B", "3C" }, j.Handles);
            Assert.Equal(new[] { "TUONG", "COT", "DIM" }, j.HandleLayers);
            Assert.Same(a, ClaudeCAD.Plugin.Drawing.PickedSelection.Join(a, null));
            var only = a.Only(new List<string> { "2B" });
            Assert.Equal(("2B", "COT"), (only.Handles.Single(), only.HandleLayers.Single()));
            Assert.Null(a.Only(new List<string>()));
        }

        [Fact]
        public void AnotherFileStartingATurn_DoesNotTakeThePopup_ButTheUserCan()
        {
            Sta(() =>
            {
                var a = Palette();
                var b = new ChatControl { Width = 360, Height = 700 };
                b.ApplySettings(new PaletteSettings());
                b.LoadTranscript(new ChatTranscript { DrawingName = "b.dwg" }, false);
                a.AddConfirmCard("a", "Xóa ở file A?", 1, new List<string>()); Pump();
                b.AddConfirmCard("b", "Xóa ở file B?", 1, new List<string>()); Pump();
                b.SetBusy(true); b.SetBusy(false); Pump();
                Assert.NotNull(a.AskWindowForTest);
                Assert.Null(b.AskWindowForTest);
                Click(All<Button>(b).Single(x => x.Tag as string == "ask-bar"));
                Assert.Null(a.AskWindowForTest);
                Assert.True(a.AskBarVisibleForTest);
                Assert.NotNull(b.AskWindowForTest);
                Click(Opt(b.AskWindowForTest, "Không"));
                Assert.NotNull(a.AskWindowForTest);   // quay lại câu của file A
                a.EndAsk();
            });
        }
    }
}
