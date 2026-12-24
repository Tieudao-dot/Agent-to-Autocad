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
    /// <summary>FB-17: thanh tab đoạn chat.</summary>
    [Collection("WindowPlacement")]
    public class ChatTabsUiTests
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
        private static List<Button> Tagged(ChatControl c, string tag) => All<Button>(c).Where(b => b.Tag as string == tag).ToList();

        private static ChatControl Palette(int tabs, int active = 0)
        {
            var c = new ChatControl { Width = 360, Height = 700 };
            c.ApplySettings(new PaletteSettings());
            c.SetTabs(Enumerable.Range(0, tabs).Select(i => new ChatTab("t" + i, "Đoạn chat số " + i, "câu đầu " + i, i == active, i == 1 && active != 1)).ToList());
            Layout(c);
            return c;
        }

        private static void Layout(ChatControl c)
        {
            Pump();
            c.Measure(new Size(360, 700));
            c.Arrange(new Rect(0, 0, 360, 700));
            c.UpdateLayout();
            Pump();
        }

        [Fact]
        public void ClickSwitches_PlusAdds_CloseAsks()
        {
            Sta(() =>
            {
                var c = Palette(3);
                var log = new List<string>();
                c.TabChosen += id => log.Add("open " + id);
                c.TabCloseRequested += id => log.Add("close " + id);
                c.NewChatRequested += () => log.Add("new");
                Click(Tagged(c, "tab-open")[0]);   // đang mở: không làm gì
                Click(Tagged(c, "tab-open")[2]);
                Click(Tagged(c, "tab-close")[1]);
                Click(Tagged(c, "tab-add").Single());
                Assert.Equal(new[] { "open t2", "close t1", "new" }, log);
            });
        }

        [Fact]
        public void ManyTabs_OneRowThatScrolls_PlusStaysInView()
        {
            Sta(() =>
            {
                var c = Palette(10, 9);
                var add = Tagged(c, "tab-add").Single();
                double right = add.TranslatePoint(new Point(add.ActualWidth, 0), c).X;
                Assert.True(right > 0 && right <= 360, $"＋ ở x={right:0}");
                var row = All<HScrollRow>(c).Single(r => All<Button>(r).Any(b => b.Tag as string == "tab-open"));
                Assert.True(row.ActualHeight < 34, $"thanh tab cao {row.ActualHeight:0}px");
                Assert.True(row.Viewer.ScrollableWidth > 0);
                Layout(c);
                Assert.True(row.Viewer.HorizontalOffset > 0, "tab đang mở phải được cuộn vào tầm nhìn");
                c.SetCompact(true);
                Layout(c);
                Assert.False(add.IsVisible && add.ActualHeight > 0 && ((FrameworkElement)add.Parent).Visibility == Visibility.Visible);
            });
        }

        [Fact]
        public void Marks_BusyOnTheOpenTab_WaitingOnTheOther()
        {
            Sta(() =>
            {
                var c = Palette(3);
                Assert.Equal(("", "⏸", ""), (c.TabMarkForTest(0), c.TabMarkForTest(1), c.TabMarkForTest(2)));
                c.SetBusy(true); Pump();
                Assert.Equal("⏳", c.TabMarkForTest(0));
                c.SetBusy(false); Pump();
                Assert.Equal("", c.TabMarkForTest(0));
            });
        }

        [Fact]
        public void PendingQuestion_MarksTheTab_AndCanBeRemembered()
        {
            Sta(() =>
            {
                var c = Palette(1);
                Assert.Null(c.WaitingQuestion);
                c.AddAskCard(new QuestionFlow { Items = { new UserQuestion { Text = "Cửa rộng bao nhiêu?" } } });
                Pump();
                Assert.Equal("⏸", c.TabMarkForTest(0));
                Assert.Equal("Cửa rộng bao nhiêu?", c.WaitingQuestion);
                c.LoadTranscript(new ChatTranscript(), false);   // chuyển tab
                Pump();
                Assert.Equal("", c.TabMarkForTest(0));
                Assert.Null(c.WaitingQuestion);
            });
        }

        [Fact]
        public void Rename_CommitsTheNewName()
        {
            Sta(() =>
            {
                var c = Palette(2);
                var got = new List<string>();
                c.TabRenamed += (id, n) => got.Add(id + "=" + n);
                c.EditTabNameForTest(1);
                var box = All<TextBox>(c).Single(b => b.Tag as string == "tab-name");
                Assert.Equal("Đoạn chat số 1", box.Text);
                box.Text = "Mặt bằng";
                box.RaiseEvent(new System.Windows.Input.KeyboardFocusChangedEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, 0, box, null) { RoutedEvent = System.Windows.Input.Keyboard.LostKeyboardFocusEvent });
                Assert.Equal("t1=Mặt bằng", Assert.Single(got));
            });
        }

        [Fact]
        public void Rename_EditsOnlyTheName_AndANameFromCadWaits()
        {
            Sta(() =>
            {
                var c = Palette(1);
                List<ChatTab> Tabs(string name) => new List<ChatTab> { new ChatTab("a", "1 · " + name, "vẽ cho tớ lưới trục", true, name: name) };
                c.SetTabs(Tabs("Lưới")); Layout(c);
                var got = new List<string>();
                c.TabRenamed += (id, n) => got.Add(n);
                TextBox Box() => All<TextBox>(c).SingleOrDefault(b => b.Tag as string == "tab-name");
                void Leave(TextBox b) => b.RaiseEvent(new System.Windows.Input.KeyboardFocusChangedEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, 0, b, null) { RoutedEvent = System.Windows.Input.Keyboard.LostKeyboardFocusEvent });
                c.EditTabNameForTest(0);
                var box = Box();
                Assert.Equal("Lưới", box.Text);              // không có số
                c.SetTabs(Tabs("Lưới trục")); Pump();        // CAD đặt tên xong giữa lúc đang gõ
                Assert.Same(box, Box());
                Leave(box); Pump();                          // không sửa gì
                Assert.Empty(got);
                Assert.Null(Box());
                Assert.Contains(All<TextBlock>(c), t => t.Text == "1 · Lưới trục");
                Assert.Contains("vẽ cho tớ lưới trục", (string)Tagged(c, "tab-open").Single().ToolTip);
            });
        }

        [Fact]
        public void ClosePopup_KeepDoesNothing_DeleteDeletes()
        {
            Sta(() =>
            {
                var c = Palette(2);
                int deleted = 0;
                c.AskCloseTab("Vẽ tường", 3, false, () => deleted++);
                Pump();
                Button Opt(string start) => All<Button>(c.DeleteWindowForTest).First(b => b.Tag is string s && s.StartsWith(start));
                Assert.Contains(All<TextBlock>(c.DeleteWindowForTest), t => t.Text.Contains("Vẽ tường"));
                Click(Opt("Giữ lại"));
                Assert.Equal(0, deleted);
                Assert.Null(c.DeleteWindowForTest);
                c.AskCloseTab("Vẽ tường", 3, true, () => deleted++);
                Pump();
                Click(Opt("Dừng lượt và xóa hẳn"));
                Assert.Equal(1, deleted);
                Assert.Null(c.DeleteWindowForTest);
            });
        }

        [Fact]
        public void ProjectMenu_CanDeleteTheCurrentAndAnyOtherProject()
        {
            Sta(() =>
            {
                var c = Palette(1);
                c.SetFolderFeature(true);
                var asked = new List<string>();
                c.ProjectDeleteRequested += asked.Add;
                var items = Enumerable.Range(0, 20).Select(i => new ChatControl.ProjectItem { Id = "p" + i, Name = "DA" + i }).ToList();
                c.ShowProjectMenu(items, "p3");
                MenuItem Top(string h) => c.ProjectMenuForTest.Items.OfType<MenuItem>().Single(m => (string)m.Header == h);
                Top("Xóa dự án \"DA3\"…").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                var other = Top("Xóa dự án khác").Items.OfType<MenuItem>().ToList();
                Assert.Equal(19, other.Count);                                        // cả các dự án ngoài 15 dòng đầu của menu
                other.Last().RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Assert.Equal(new[] { "p3", "p19" }, asked);
                c.ShowProjectMenu(items, null);
                Assert.Equal(20, Top("Xóa dự án").Items.Count);
                c.ShowProjectMenu(new List<ChatControl.ProjectItem>(), null);
                Assert.DoesNotContain(c.ProjectMenuItemsForTest, h => h.StartsWith("Xóa"));
            });
        }

        [Fact]
        public void ShopBoard_OpensFromTheProjectMenu_AndIsReplacedByTheNextOne()
        {
            Sta(() =>
            {
                var c = Palette(1);
                c.SetFolderFeature(true);
                int asked = 0;
                c.ShopBoardRequested += () => asked++;
                c.ShowProjectMenu(new List<ChatControl.ProjectItem> { new ChatControl.ProjectItem { Id = "p", Name = "DA", Folders = { "C:\\DA" } } }, "p");
                c.ProjectMenuForTest.Items.OfType<MenuItem>().Single(m => ((string)m.Header).Contains("Tình trạng các tờ")).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Assert.Equal(1, asked);
                c.ShowShopBoard("| Số tờ | Góp ý |\n| --- | --- |\n| KT-01 | [3](gopy:3) |");
                Pump();
                c.ShowShopBoard("lần hai");
                Pump();
                Assert.Equal("lần hai", c.BoardForTest);
            });
        }

        [Fact]
        public void DeleteProjectPopup_SaysWhatStays_AndWhatIsLost()
        {
            Sta(() =>
            {
                var c = Palette(1);
                int deleted = 0;
                c.AskDeleteProject("Chung cư A", 2, 3, new List<string> { "PCCC" }, () => deleted++);
                Pump();
                string text = string.Join("\n", All<TextBlock>(c.DeleteWindowForTest).Select(t => t.Text));
                foreach (var s in new[] { "Chung cư A", "2 thư mục · 3 bộ quy tắc", "KHÔNG bị xóa", RuleExport.FolderName, "chỉ có trên máy này", "PCCC" }) Assert.Contains(s, text);
                Button Opt(string start) => All<Button>(c.DeleteWindowForTest).First(b => b.Tag is string s && s.StartsWith(start));
                Click(Opt("Hủy"));
                Assert.Equal(0, deleted);
                c.AskDeleteProject("Chung cư A", 2, 3, new List<string>(), () => deleted++);
                Pump();
                Assert.DoesNotContain(All<TextBlock>(c.DeleteWindowForTest), t => t.Text.Contains("chỉ có trên máy này"));
                Click(Opt("Xóa dự án"));
                Assert.Equal(1, deleted);
            });
        }
    }
}
