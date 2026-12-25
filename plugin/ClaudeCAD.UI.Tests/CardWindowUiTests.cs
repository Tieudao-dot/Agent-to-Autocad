using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.UI;
using Xunit;

namespace ClaudeCAD.UI.Tests
{
    /// <summary>FB-9: ⤢ mở thẻ / câu trả lời trong cửa sổ lớn; bấm trong cửa sổ như bấm trên thẻ.</summary>
    [Collection("WindowPlacement")]   // cùng đổi WindowPlacement.StoreFile (static): không chạy song song
    public class CardWindowUiTests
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

        private static ChatControl Palette()
        {
            var c = new ChatControl { Width = 360, Height = 700 };
            c.ApplySettings(new PaletteSettings());
            c.LoadTranscript(new ChatTranscript { DrawingName = "a.dwg" }, false);
            Lay(c);
            return c;
        }

        private static void Lay(ChatControl c, double width = 360)
        {
            Pump();
            c.Width = width;
            c.Measure(new Size(width, 700)); c.Arrange(new Rect(0, 0, width, 700)); c.UpdateLayout();
            Pump();
        }

        private static void ScrollTo(ChatControl c, double y, double width = 360)
        {
            c.ScrollForTest.ScrollToVerticalOffset(y);
            for (int i = 0; i < 3; i++) Lay(c, width);
        }

        private static Button Tagged(ChatControl c, string tag) => All<Button>(c).LastOrDefault(b => b.Tag as string == tag && b.Visibility == Visibility.Visible);
        private static Rect In(FrameworkElement e, UIElement view) => new Rect(e.TranslatePoint(new Point(0, 0), view), new Size(e.ActualWidth, e.ActualHeight));

        private static void Click(ButtonBase b) => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        private static Button Expand(ChatControl c) => All<Button>(c).Last(b => b.Tag as string == "expand" && b.Visibility == Visibility.Visible);
        private static Button Named(DependencyObject root, string text) => All<Button>(root).FirstOrDefault(b => b.Content as string == text);

        [Fact]
        public void PlanCardMovesToTheWindow_AnswerThere_ComesBackAnswered()
        {
            Sta(() =>
            {
                var c = Palette();
                var answers = new List<(string, string)>();
                c.PlanAnswered += (id, k) => answers.Add((id, k));
                c.AddPlanCard("p1", "vẽ tầng 1", new List<string> { "Lưới trục", "Tường", "Cửa" });
                Click(Expand(c)); Pump();
                var w = Assert.Single(c.OpenCardWindowsForTest);
                Assert.Null(Named(c, "Làm"));                       // chỉ có một bộ nút, đang ở cửa sổ
                Assert.Contains(All<TextBlock>(w), t => t.Text == "3. Cửa");
                var note = All<Button>(c).Single(b => b.Tag as string == "expanded-note");
                Click(note);                                        // không mở cửa sổ thứ hai
                Assert.Equal(1, c.CardWindowsForTest);
                Click(Named(w, "Làm"));
                Assert.Equal(new[] { ("p1", "go") }, answers.ToArray());
                w.Close(); Pump();
                Assert.Equal(0, c.CardWindowsForTest);
                Assert.False(Named(c, "Làm").IsEnabled);
                Assert.Contains(All<TextBlock>(c), t => t.Text.Contains("làm theo kế hoạch"));
                Click(Expand(c)); Pump();                            // mở lại được
                Assert.Equal(1, c.CardWindowsForTest);
                c.ClearHistory(); Pump();                            // đổi đoạn chat: cửa sổ đóng theo
                Assert.Equal(0, c.CardWindowsForTest);
            });
        }

        [Fact]
        public void RuleCheckShowsEveryRowOnlyInTheWindow_AndZoomsFromThere()
        {
            Sta(() =>
            {
                var c = Palette();
                var zoomed = new List<string>();
                c.ZoomRequested += h => zoomed.AddRange(h);
                var rows = Enumerable.Range(0, 55).Select(i => ("vi phạm " + i, new List<string> { "H" + i })).ToList();
                c.AddRuleCheckResult("📏 Kiểm tra: 55 vi phạm\nchi tiết", new List<string>(), rows, null);
                int Shown(DependencyObject o) => All<TextBlock>(o).Count(t => t.Text.StartsWith("• vi phạm") && t.Visibility == Visibility.Visible);
                Assert.Equal(40, Shown(c));
                Click(Expand(c)); Pump();
                var w = c.OpenCardWindowsForTest.Single();
                Assert.Equal(55, Shown(w));
                var last = All<TextBlock>(w).Single(t => t.Text == "• vi phạm 54");
                last.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
                Assert.Equal(new[] { "H54" }, zoomed.ToArray());
                Assert.Equal(1, c.CardWindowsForTest);
                w.Close(); Pump();
                Assert.Equal(40, Shown(c));
            });
        }

        [Fact]
        public void AnswerWithAWideTable_ScrollsSideways_ZoomsAndFollowsTheTheme()
        {
            Sta(() =>
            {
                var c = Palette();
                c.EndAssistant(new ChatEntry { Role = "assistant", Text = "ngắn" }, false);
                Lay(c);
                Assert.DoesNotContain(All<Button>(c), b => b.Tag as string == "expand" && b.Visibility == Visibility.Visible);
                string head = "|" + string.Join("|", Enumerable.Range(1, 12).Select(i => "Cột " + i)) + "|";
                string line = "|" + string.Concat(Enumerable.Repeat("---|", 12));
                c.EndAssistant(new ChatEntry { Role = "assistant", Text = head + "\n" + line + "\n" + head }, false);
                Lay(c);
                Click(Expand(c)); Pump();
                var w = c.OpenCardWindowsForTest.Single();
                w.UpdateLayout(); Pump();
                Assert.True(w.ContentWidth >= 12 * 120, "rộng " + w.ContentWidth);
                w.SetZoom(1.5); Pump();
                Assert.Equal(1.5, w.Zoom);
                Assert.Contains("Cột 12", All<MarkdownView>(w).Single().Markdown);
                c.SetDark(false); Pump();
                var light = ((SolidColorBrush)w.Background).Color;
                c.SetDark(true); Pump();
                Assert.NotEqual(light, ((SolidColorBrush)w.Background).Color);
                w.Close(); Pump();
                Click(Expand(c)); Pump();                            // nhớ cỡ chữ
                Assert.Equal(1.5, c.OpenCardWindowsForTest.Single().Zoom);
                c.ClearHistory();
            });
        }

        [Fact]
        public void LongAnswer_ButtonHasALabel_FollowsTheScroll_AndIsAtTheEnd()
        {
            Sta(() =>
            {
                var c = Palette();
                c.EndAssistant(new ChatEntry { Role = "assistant", Text = string.Join("\n\n", Enumerable.Range(0, 80).Select(i => "Đoạn " + i + ": tường 220, cửa đi 900, cửa sổ 1200, dầm 220x400.")) }, false);
                var view = c.ScrollForTest;
                ScrollTo(c, 0);
                Assert.True(view.ScrollableHeight > 700, "cuộn được " + view.ScrollableHeight);
                Assert.Equal(ChatControl.ExpandText, Tagged(c, "expand").Content);
                Assert.Null(Tagged(c, "expand-sticky"));                 // nút ở dòng tên còn trong tầm nhìn

                ScrollTo(c, view.ScrollableHeight / 2);
                var sticky = Tagged(c, "expand-sticky");
                Assert.NotNull(sticky);
                Assert.Equal(ChatControl.ExpandText, sticky.Content);
                var r = In(sticky, view);
                Assert.True(r.Top >= 0 && r.Bottom < 40 && r.Right <= view.ViewportWidth + 0.5 && r.Left > view.ViewportWidth / 2, "chỗ nút: " + r);
                Click(sticky); Pump();
                Assert.Contains("Đoạn 79", All<MarkdownView>(c.OpenCardWindowsForTest.Single()).Single().Markdown);
                c.OpenCardWindowsForTest.Single().Close(); Pump();

                ScrollTo(c, view.ScrollableHeight);
                var end = Tagged(c, "expand-end");
                Assert.Equal(ChatControl.ExpandText, end.Content);
                r = In(end, view);
                Assert.True(r.Top > 0 && r.Bottom <= view.ViewportHeight, "nút cuối tin: " + r);
                Click(end); Pump();
                Assert.Equal(1, c.CardWindowsForTest);
                c.ClearHistory(); Lay(c);
                Assert.Null(Tagged(c, "expand-sticky"));
            });
        }

        [Fact]
        public void NarrowPalette_IconOnly_NextToTheText()
        {
            Sta(() =>
            {
                var c = Palette();
                c.EndAssistant(new ChatEntry { Role = "assistant", Text = string.Join("\n\n", Enumerable.Range(0, 80).Select(i => "Đoạn " + i + ": tường 220, cửa đi 900, cửa sổ 1200.")) }, false);
                Lay(c, 300);
                ScrollTo(c, 600, 300);
                var sticky = Tagged(c, "expand-sticky");
                Assert.Equal("⤢", sticky.Content);
                Assert.Equal("Mở trong cửa sổ lớn", sticky.ToolTip);
                double text = In(All<MarkdownView>(c).Last(), c.ScrollForTest).Right, left = In(sticky, c.ScrollForTest).Left;
                Assert.True(left >= text - 0.5, $"nút che chữ: nút từ {left}, chữ tới {text}");
                ScrollTo(c, 600);                                        // kéo rộng ra thì có chữ lại
                Assert.Equal(ChatControl.ExpandText, Tagged(c, "expand-sticky").Content);
                c.ClearHistory();
            });
        }

        [Fact]
        public void LongCard_SameButtons_ShortOnesOnlyTheCorner()
        {
            Sta(() =>
            {
                var c = Palette();
                c.EndAssistant(new ChatEntry { Role = "assistant", Text = "ngắn" }, false);
                c.AddRuleCheckResult("📏 Kiểm tra: 1 vi phạm", new List<string>(), new List<(string, List<string>)> { ("vi phạm", new List<string>()) }, null);
                Lay(c); Lay(c);
                Assert.Null(Tagged(c, "expand-end"));
                var corner = Tagged(c, "expand");
                var head = All<TextBlock>(c).Single(t => t.Text == "📏 Kiểm tra: 1 vi phạm");
                Assert.True(In(head, c).Right <= In(corner, c).Left + 0.5, "nút đè dòng đầu của thẻ");

                c.AddRuleCheckResult("📏 Kiểm tra: 40 vi phạm", new List<string>(), Enumerable.Range(0, 40).Select(i => ("vi phạm " + i, new List<string>())).ToList(), null);
                Lay(c);
                ScrollTo(c, c.ScrollForTest.ScrollableHeight);
                Assert.NotNull(Tagged(c, "expand-end"));
                var sticky = Tagged(c, "expand-sticky");
                Assert.NotNull(sticky);
                Click(sticky); Pump(); Lay(c); Lay(c);
                var w = c.OpenCardWindowsForTest.Single();
                Assert.Contains(All<TextBlock>(w), t => t.Text == "• vi phạm 39");
                Assert.Null(Tagged(c, "expand-sticky"));                 // thẻ đang ở cửa sổ lớn
                Assert.Null(Tagged(c, "expand-end"));
                w.Close(); Lay(c); Lay(c);
                Assert.NotNull(Tagged(c, "expand-end"));
                c.ClearHistory();
            });
        }

        [Fact]
        public void LongReportIsCappedInTheChat_FullInTheWindow()
        {
            Sta(() =>
            {
                var c = Palette();
                string rep = "📋 Rà soát thư mục dự án: 200 file.\n" + string.Join("\n", Enumerable.Range(0, 200).Select(i => "• ho-so-" + i + ".pdf"));
                c.AddNote(rep);
                Lay(c);
                var box = All<TextBox>(c).Single(t => t.Text == rep);
                Assert.True(((ScrollViewer)box.Parent).ActualHeight <= 231);
                Click(Expand(c)); Pump();
                var w = c.OpenCardWindowsForTest.Single();
                Assert.Contains(All<TextBox>(w), t => t.Text == rep);
                Assert.True(double.IsPositiveInfinity(((ScrollViewer)box.Parent).MaxHeight));
                c.ClearHistory();
            });
        }
    }
}
