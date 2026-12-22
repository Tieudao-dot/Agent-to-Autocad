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

        private static void Lay(ChatControl c)
        {
            Pump();
            c.Measure(new Size(360, 700)); c.Arrange(new Rect(0, 0, 360, 700)); c.UpdateLayout();
            Pump();
        }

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
                var before = ((SolidColorBrush)w.Background).Color;
                c.ApplySettings(new PaletteSettings { Theme = "light" }); Pump();
                var light = ((SolidColorBrush)w.Background).Color;
                c.ApplySettings(new PaletteSettings { Theme = "dark" }); Pump();
                Assert.NotEqual(light, ((SolidColorBrush)w.Background).Color);
                w.Close(); Pump();
                Click(Expand(c)); Pump();                            // nhớ cỡ chữ
                Assert.Equal(1.5, c.OpenCardWindowsForTest.Single().Zoom);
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
