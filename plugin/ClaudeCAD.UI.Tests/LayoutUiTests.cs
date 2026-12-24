using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.UI;
using Xunit;

namespace ClaudeCAD.UI.Tests
{
    /// <summary>
    /// FB-1 / FB-2 (docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md mục 10): gợi ý và chip mỗi thứ một hàng ngang cuộn được, mũi
    /// tên ‹ › chỉ hiện khi còn nội dung bị che, chip 📏 thay thanh quy tắc, thanh trên gọn, dòng mờ "đang dùng".
    /// </summary>
    public class LayoutUiTests
    {
        private const double W = 360, H = 700;

        private static void Sta(Action a)
        {
            Exception error = null;
            var t = new Thread(() => { try { a(); } catch (Exception ex) { error = ex; } });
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

        private static void Layout(ChatControl c)
        {
            Pump();
            c.Measure(new Size(W, H));
            c.Arrange(new Rect(0, 0, W, H));
            c.UpdateLayout();
            Pump();
        }

        private static T Field<T>(ChatControl c, string name) =>
            (T)typeof(ChatControl).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(c);

        private static ChatControl Palette()
        {
            var c = new ChatControl { Width = W, Height = H };
            c.ApplySettings(new PaletteSettings());
            c.SetConnection("Đã kết nối · Opus 5.5 · Claude login", true);
            c.LoadTranscript(new ChatTranscript { DrawingName = "Nha-pho.dwg" }, false);
            return c;
        }

        private static readonly string[] Suggestions =
        {
            "Vẽ bảng ký hiệu QCVN 06 và khoảng cách thoát nạn cho tầng hầm",
            "Vẽ lại mặt bằng TAHK tầng Tum theo hồ sơ mới nhất",
            "Vẽ sơ đồ nguyên lý TAHK phần thang bộ và sảnh thang máy",
        };

        [Fact]
        public void SuggestionsAndChipsStayInTwoRowsThatScrollSideways()
        {
            Sta(() =>
            {
                var c = Palette();
                c.SetFolderFeature(true);
                c.SetWorkFolder("ShopTAKH", 71);
                c.SetRuleBar(true, new List<RuleChip> { new RuleChip("1", "PCCC dự án A", 7, true) });
                c.AddSuggestions(Suggestions);
                Layout(c);

                var sugRow = Field<HScrollRow>(c, "_suggestionRow");
                var chipRow = Field<HScrollRow>(c, "_chipRow");
                Assert.Equal(Visibility.Visible, sugRow.Visibility);
                Assert.Equal(Visibility.Visible, chipRow.Visibility);
                Assert.Equal(3, sugRow.Items.Children.Count);
                Assert.Equal(Orientation.Horizontal, sugRow.Items.Orientation);
                // một hàng mỗi loại: không cao hơn một chip, không rộng hơn palette
                Assert.True(sugRow.ActualHeight < 40, $"hàng gợi ý cao {sugRow.ActualHeight:0}px");
                Assert.True(chipRow.ActualHeight < 40, $"hàng chip cao {chipRow.ActualHeight:0}px");
                Assert.True(sugRow.ActualWidth <= W && chipRow.ActualWidth <= W);
                // chữ dài cắt "…" ở bề rộng cố định, tooltip có đủ câu
                var first = (Button)sugRow.Items.Children[0];
                var label = (TextBlock)first.Content;
                Assert.Equal(ChatControl.SuggestionMaxWidth, label.MaxWidth);
                Assert.Equal(TextTrimming.CharacterEllipsis, label.TextTrimming);
                Assert.Equal(TextWrapping.NoWrap, label.TextWrapping);
                Assert.Contains(Suggestions[0], (string)first.ToolTip);
                // thanh quy tắc cũ không còn; chip 📏 nằm trong hàng chip
                Assert.True(c.RuleBarVisible);
                Assert.Contains(chipRow.Items.Children.OfType<Border>(), b => b.Child is TextBlock t && t.Text.StartsWith("📏 PCCC dự án A · 7"));
            });
        }

        [Fact]
        public void ArrowsShowOnlyWhereContentIsHidden()
        {
            Sta(() =>
            {
                var c = Palette();
                c.AddSuggestions(Suggestions);
                Layout(c);
                var row = Field<HScrollRow>(c, "_suggestionRow");
                Assert.True(row.Viewer.ScrollableWidth > 0, "3 gợi ý dài không vừa 360px");
                Assert.Equal(Visibility.Collapsed, row.Left.Visibility);      // đầu hàng: không có ‹
                Assert.Equal(Visibility.Visible, row.Right.Visibility);       // còn nội dung bên phải: có ›
                Assert.Equal(HScrollRow.ArrowWidth, row.Right.Width);

                row.Right.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Layout(c);
                Assert.True(row.Viewer.HorizontalOffset > 0);
                Assert.Equal(Visibility.Visible, row.Left.Visibility);

                row.ScrollBy(10000);                                          // tới cuối hàng: › ẩn
                Layout(c);
                Assert.Equal(Visibility.Collapsed, row.Right.Visibility);
                row.ScrollBy(-10000);                                         // về đầu: ‹ ẩn
                Layout(c);
                Assert.Equal(Visibility.Collapsed, row.Left.Visibility);
                Assert.Equal(ScrollBarVisibility.Hidden, row.Viewer.HorizontalScrollBarVisibility); // không thanh cuộn Windows

                c.ClearSuggestions();
                Layout(c);
                Assert.Equal(Visibility.Collapsed, row.Visibility);          // trống thì hàng không chiếm chỗ
            });
        }

        [Fact]
        public void ClickingASuggestionStillSendsItsSentence()
        {
            Sta(() =>
            {
                var c = Palette();
                string sent = null;
                c.SendRequested += m => sent = m.Text;
                c.AddSuggestions(Suggestions);
                Layout(c);
                var row = Field<HScrollRow>(c, "_suggestionRow");
                ((Button)row.Items.Children[1]).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Assert.Equal(Suggestions[1], sent);
            });
        }

        [Fact]
        public void RuleChipMenuKeepsEveryRuleAction()
        {
            Sta(() =>
            {
                var c = Palette();
                c.SetFolderFeature(true);
                c.SetWorkFolder("ShopTAKH", 71);
                c.SetRuleBar(true);
                Assert.True(c.RuleBarVisible);
                Assert.Contains("Chưa có bộ quy tắc", c.RuleBarText);
                c.SetRuleBar(true, new List<RuleChip> { new RuleChip("1", "PCCC dự án A", 7, false) });
                Assert.Contains("đang tắt", c.RuleBarText);
                var chip = Field<FrameworkElement>(c, "_ruleChip");
                Assert.True(chip.Opacity < 1);                                 // bộ đang tắt: chip mờ
                c.SetFolderFeature(false);
                Assert.False(c.RuleBarVisible);
            });
        }

        [Fact]
        public void ContextStripShowsSkillsAndRulesFaintlyAndFullOnHover()
        {
            Sta(() =>
            {
                var c = Palette();
                Layout(c);
                Assert.False(c.ContextStripVisible);                           // không dùng gì: không có dòng
                c.SetSkills(new List<SkillInfo>
                {
                    new SkillInfo { Name = "chuan-nha-pho" },
                    new SkillInfo { Name = "mep-ha-tang" },
                    new SkillInfo { Name = "khong-dung" },
                }, new[] { "chuan-nha-pho", "mep-ha-tang" });
                c.SetFolderFeature(true);
                c.SetWorkFolder("ShopTAKH", 71);
                c.SetRuleBar(true, new List<RuleChip> { new RuleChip("1", "PCCC dự án A", 7, true) });
                Layout(c);
                Assert.True(c.ContextStripVisible);
                Assert.Equal("Đang dùng: ✦ chuan-nha-pho, mep-ha-tang · 📏 PCCC dự án A · 7", c.ContextStripText);
                Assert.DoesNotContain("khong-dung", c.ContextStripFullText);
                Assert.True(c.ContextStripOpacity < 0.6);                      // mờ
                c.HoverContextStripForTest(true);
                Assert.Equal(1, c.ContextStripOpacity);                        // rê chuột: rõ và đủ danh sách
                Assert.Contains("📏 Bộ quy tắc: PCCC dự án A · 7 quy tắc (đang bật)", c.ContextStripFullText);
                c.HoverContextStripForTest(false);
                c.SetSkills(new List<SkillInfo> { new SkillInfo { Name = "chuan-nha-pho" } }, new string[0]);
                Assert.Equal("Đang dùng: 📏 PCCC dự án A · 7", c.ContextStripText);
            });
        }

        [Fact]
        public void ToolbarIsTwoSingleLines()
        {
            Sta(() =>
            {
                var c = Palette();
                c.SetUsage("Lượt vừa rồi: 192k token vào · 3k ra");
                Layout(c);
                var ctx = Field<HScrollRow>(c, "_ctxRow");
                Assert.True(ctx.ActualHeight < 36, $"thanh công cụ cao {ctx.ActualHeight:0}px (không xuống dòng)");
                Assert.Equal(Visibility.Collapsed, Field<TextBlock>(c, "_usage").Visibility); // dòng lượt vừa rồi vào tooltip
                var tip = (string)typeof(ChatControl).GetMethod("StatusTip", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(c, null);
                Assert.Contains("Lượt vừa rồi: 192k", tip);
                Assert.Contains("Đã kết nối", tip);
                var ro = Field<System.Windows.Controls.Primitives.ToggleButton>(c, "_readOnlyBtn");
                Assert.Equal("🔓", ro.Content);
                c.SetReadOnly(true);
                Assert.Equal("🔒 Chỉ xem", ro.Content);
            });
        }
    }
}
