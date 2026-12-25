using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;

namespace ClaudeCAD.Plugin.UI
{
    // ChatControl, part: Building blocks: buttons, icon buttons, the collapsible Category header, text helpers, the ⚙ settings panel layout, UI-thread dispatch (Ui / Enqueue), appending messages and scrolling.
    public sealed partial class ChatControl
    {
        // ================================================================= building blocks

        private Button MakeButton(string text, string tip)
        {
            var b = new Button { Content = text, ToolTip = tip, MinWidth = 40, Margin = new Thickness(4, 0, 0, 0), Padding = new Thickness(8, 2, 8, 2) };
            return b;
        }

        /// <summary>
        /// Toolbar button the way AutoCAD palettes have them: a 16 px glyph, no text, and a tooltip that
        /// says in one short line what it does. <paramref name="tip"/> is "Tên — giải thích ngắn".
        /// </summary>
        private Button IconButton(string glyph, string tip)
        {
            var b = new Button
            {
                Content = new TextBlock { Text = glyph, FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                ToolTip = tip,
                Width = 24,
                Height = 22,
                MinWidth = 24,
                Margin = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(0),
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                Focusable = false,
            };
            Theme.Ref(b, ForegroundProperty, Theme.Fg);
            return b;
        }

        private static Button SmallButton(string text, string tip)
        {
            var b = new Button { Content = text, ToolTip = tip, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(6, 0, 6, 1), FontSize = 11, Cursor = Cursors.Hand };
            return b;
        }

        /// <summary>Check box label that wraps instead of being cut off in narrow panels.</summary>
        private static TextBlock Wrapped(string text) => new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };

        private static TextBlock MutedText(string text)
        {
            var t = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            Theme.Ref(t, TextBlock.ForegroundProperty, Theme.MutedFg);
            return t;
        }

        /// <summary>
        /// A collapsible group the way AutoCAD palettes have them (the General / Geometry rows in
        /// Properties): a flat header strip with a ▾ / ▸ glyph, no rounded chevron box.
        /// </summary>
        private sealed class Category
        {
            public readonly Border Root;
            private readonly TextBlock _glyph;
            private readonly TextBlock _title;
            private readonly FrameworkElement _content;

            public Category(string title, FrameworkElement content, bool expanded = true)
            {
                _content = content;
                _glyph = new TextBlock { Text = expanded ? "▾" : "▸", FontSize = 9, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
                Theme.Ref(_glyph, TextBlock.ForegroundProperty, Theme.MutedFg);
                _title = new TextBlock { Text = title, FontSize = 11, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                Theme.Ref(_title, TextBlock.ForegroundProperty, Theme.MutedFg);
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(_glyph);
                row.Children.Add(_title);

                var header = new Button
                {
                    Content = row,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(6, 2, 6, 2),
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Focusable = false,
                    ToolTip = "Bấm để mở / thu gọn",
                };
                Theme.Ref(header, Control.BackgroundProperty, Theme.HeaderBg);
                Theme.Ref(header, Control.BorderBrushProperty, Theme.Border);
                header.Click += (s, e) => Toggle();

                _content.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
                var stack = new StackPanel();
                stack.Children.Add(header);
                stack.Children.Add(_content);
                Root = new Border { Child = stack, CornerRadius = Theme.Corner, Margin = new Thickness(0, 2, 0, 2) };
            }

            public Visibility Visibility
            {
                get => Root.Visibility;
                set => Root.Visibility = value;
            }

            public void SetTitle(string text) => _title.Text = text;

            /// <summary>Opens the group if it is collapsed (e.g. the account group while not signed in).</summary>
            public void Expand()
            {
                if (_content.Visibility != Visibility.Visible) Toggle();
            }

            public void Collapse()
            {
                if (_content.Visibility == Visibility.Visible) Toggle();
            }

            public void Toggle()
            {
                bool open = _content.Visibility == Visibility.Visible;
                _content.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
                _glyph.Text = open ? "▸" : "▾";
            }
        }

        /// <summary>
        /// An icon button has no room for a count, so "there is something here" shows as the accent color
        /// (like an active toggle in AutoCAD) and the count goes in the tooltip.
        /// </summary>
        private static void MarkIcon(Button b, string state, string tip)
        {
            if (b == null) return;
            b.ToolTip = string.IsNullOrEmpty(state) ? tip : tip + " · " + state;
            Theme.Ref(b, ForegroundProperty, string.IsNullOrEmpty(state) ? Theme.Fg : Theme.Accent);
        }

        /// <summary>Small "CẬU" / "CAD" label above a message block, instead of a chat bubble.</summary>
        private static TextBlock SpeakerLabel(string who)
        {
            var t = MutedText(who);
            t.FontSize = 10;
            t.FontWeight = FontWeights.SemiBold;
            t.Margin = new Thickness(0, 0, 0, 1);
            return t;
        }

        /// <summary><paramref name="width"/> = NaN lets the combo fill its cell (the settings grid).</summary>
        private static ComboBox MakeCombo(string[] items, double width)
        {
            var c = new ComboBox { Width = width, Margin = new Thickness(2, 0, 0, 0), FontSize = 12 };
            if (double.IsNaN(width)) { c.Width = double.NaN; c.HorizontalAlignment = HorizontalAlignment.Stretch; c.Margin = new Thickness(0); }
            foreach (var i in items) c.Items.Add(i);
            c.SelectedIndex = 0;
            return c;
        }

        private FrameworkElement BuildSettingsPanel()
        {
            // Laid out like the Properties palette: collapsible groups of two-column rows
            // (name on the left, value on the right).
            var p = new StackPanel { Width = 320 };
            var border = new Border { BorderThickness = new Thickness(1), Child = p, CornerRadius = Theme.Corner, Effect = Theme.Shadow() };
            Theme.Ref(border, Border.BackgroundProperty, Theme.PanelBg);
            Theme.Ref(border, Border.BorderBrushProperty, Theme.Border);

            Grid NewGrid()
            {
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                return g;
            }

            // One row of a group: the name, then the control. Both carry the explanation.
            void Row(Grid g, string name, FrameworkElement value, string tip)
            {
                int r = g.RowDefinitions.Count;
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var label = new TextBlock
                {
                    Text = name,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(6, 3, 6, 3),
                    ToolTip = tip,
                };
                Theme.Ref(label, TextBlock.ForegroundProperty, Theme.Fg);
                var cell = new Border { Child = value, BorderThickness = new Thickness(1, 0, 0, 1), Padding = new Thickness(4, 2, 4, 2) };
                Theme.Ref(cell, Border.BorderBrushProperty, Theme.Border);
                var labelCell = new Border { Child = label, BorderThickness = new Thickness(0, 0, 0, 1) };
                Theme.Ref(labelCell, Border.BorderBrushProperty, Theme.Border);
                value.ToolTip = tip;
                value.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetRow(labelCell, r);
                Grid.SetColumn(labelCell, 0);
                Grid.SetRow(cell, r);
                Grid.SetColumn(cell, 1);
                g.Children.Add(labelCell);
                g.Children.Add(cell);
            }

            // A checkbox row: a bare box in the value cell, like the yes/no properties in AutoCAD.
            CheckBox CheckRow(Grid g, string name, string tip, bool on = true)
            {
                var c = new CheckBox { IsChecked = on, HorizontalAlignment = HorizontalAlignment.Left };
                Theme.Ref(c, ForegroundProperty, Theme.Fg);
                c.Checked += (s, e) => OnSettingsUi();
                c.Unchecked += (s, e) => OnSettingsUi();
                Row(g, name, c, tip);
                return c;
            }

            // ---- Chung: giao diện
            var look = NewGrid();
            _theme = MakeCombo(new[] { "Theo AutoCAD", "Tối", "Sáng" }, double.NaN);
            Row(look, "Giao diện", _theme, "Màu khung chat: theo theme AutoCAD (khuyên dùng), hoặc ép tối / sáng");
            var fonts = new StackPanel { Orientation = Orientation.Horizontal };
            var minus = SmallButton("A−", "Chữ nhỏ hơn (Ctrl + lăn chuột xuống)");
            var plus = SmallButton("A+", "Chữ to hơn (Ctrl + lăn chuột lên)");
            minus.Click += (s, e) => ChangeFont(-1);
            plus.Click += (s, e) => ChangeFont(+1);
            fonts.Children.Add(minus);
            fonts.Children.Add(plus);
            Row(look, "Cỡ chữ", fonts, "Mặc định theo cỡ chữ palette của AutoCAD; chọn cỡ ở đây thì giữ cỡ của cậu");
            _notify = CheckRow(look, "Báo khi lượt xong", "Bong bóng ở icon ClaudeCAD trên thanh trạng thái khi khung chat đang đóng / tự ẩn; và thông báo Windows khi AutoCAD không phải cửa sổ trước mặt");
            _donePopup = CheckRow(look, "Popup khi làm xong", "Vẽ xong, kiểm tra xong, lưu / xuất xong thì hiện popup tóm tắt, đứng yên tới khi cậu bấm Đóng. Popup câu hỏi luôn hiện, không tắt được");
            _hotkey = CheckRow(look, "Phím tắt Ctrl+Shift+Space", "Mở palette và đặt con trỏ vào ô nhập (lệnh tắt: CC)");
            _reopen = CheckRow(look, "Tự mở khi mở AutoCAD", "Lần trước khung chat đang mở thì lần sau AutoCAD khởi động khung chat tự mở lại. Cậu đóng khung chat thì lần sau không tự mở");
            p.Children.Add(new Category("CHUNG — GIAO DIỆN", look).Root);

            // ---- Cách Claude làm việc
            var work = NewGrid();
            _model = MakeCombo(PaletteSettings.Models.Select(PaletteSettings.ModelLabel).ToArray(), double.NaN);
            Row(work, "Model", _model, "Model Claude dùng cho các lượt sau; mặc định là model của trợ lý");
            _effort = MakeCombo(new[] { "Mặc định", "low — nhanh", "medium", "high", "xhigh — kỹ nhất" }, double.NaN);
            Row(work, "Mức suy nghĩ", _effort, "Càng cao CAD càng cân nhắc kỹ nhưng chậm và tốn token hơn");
            _visualCheck = CheckRow(work, "Tự kiểm tra bằng ảnh", "CAD chụp vùng vừa vẽ (capture_view) để tự soát lỗi; tốn thêm ít token cho mỗi ảnh");
            _planFirst = CheckRow(work, "Kế hoạch trước việc lớn", "Thẻ kế hoạch có nút Làm / Sửa kế hoạch trước khi CAD vẽ việc nhiều bước");
            _askCareful = CheckRow(work, "Hỏi kỹ", "Bật: CAD hỏi cả những chỗ mức vừa (kích thước phụ, tỉ lệ…). Tắt: CAD tự quyết các chỗ đó và ghi trong báo cáo cuối; việc lớn và việc khó hoàn tác vẫn luôn hỏi", on: false);
            _askCareful.Tag = "ask-careful";
            _suggestCheck = CheckRow(work, "Gợi ý bước tiếp theo", "2–3 nút gợi ý dưới câu trả lời; bấm là gửi");
            p.Children.Add(new Category("CÁCH CLAUDE LÀM VIỆC", work).Root);

            // ---- An toàn bản vẽ
            var safety = NewGrid();
            _versionsCheck = CheckRow(safety, "Lưu phiên bản trước khi sửa", "Bản sao DWG trong %LocalAppData%\\ClaudeCAD\\versions (30 phút/lần, giữ 10 bản); mở xem bằng nút ⟲");
            _sideSnapshot = CheckRow(safety, "Biên bản cạnh bản vẽ", "Biên bản thay đổi lưu thêm trong thư mục ẩn .claudecad cạnh file DWG, để máy khác có cài plugin cũng biết bản vẽ đã được sửa tay", on: false);
            p.Children.Add(new Category("AN TOÀN BẢN VẼ", safety).Root);

            // ---- Tài khoản AI (thu gọn)
            var account = new StackPanel { Margin = new Thickness(6, 4, 6, 6) };
            _accountStatus = MutedText("Đang kiểm tra...");
            _accountStatus.TextWrapping = TextWrapping.Wrap;
            _accountStatus.TextTrimming = TextTrimming.None;
            _accountStatus.FontSize = 11;
            account.Children.Add(_accountStatus);
            var accButtons = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            Button Act(WrapPanel into, string text, string tip, Action a)
            {
                var b = SmallButton(text, tip);
                b.Margin = new Thickness(0, 0, 6, 4);
                b.Click += (s, e) => { _settingsPopup.IsOpen = false; a(); };
                into.Children.Add(b);
                return b;
            }
            Act(accButtons, "Đăng nhập Claude", "Đăng nhập tài khoản Claude Pro/Max trên trình duyệt (dùng Claude Code có sẵn trong plugin)", () => LoginRequested?.Invoke());
            Act(accButtons, "Đổi tài khoản", "Đăng xuất tài khoản hiện tại rồi đăng nhập tài khoản Claude khác", () => SwitchAccountRequested?.Invoke());
            Act(accButtons, "Đăng xuất", "Đăng xuất tài khoản Claude trên máy này (cả Claude Code nếu có)", () => LogoutRequested?.Invoke());
            Act(accButtons, "Dùng API key", "Dán API key Anthropic (trả theo lượng dùng) thay cho tài khoản Pro/Max", () => ShowApiKeyPanel(ApiKeyMask?.Invoke()));
            account.Children.Add(accButtons);
            _accountCat = new Category("TÀI KHOẢN AI", account, expanded: false);
            p.Children.Add(_accountCat.Root);

            // ---- Trợ giúp (thu gọn)
            var help = new StackPanel { Margin = new Thickness(6, 4, 6, 6) };
            var helpButtons = new WrapPanel();
            Act(helpButtons, "Gửi báo cáo lỗi", "Gom thông tin máy, log, kết quả tự kiểm tra thành một file .zip trên Desktop để gửi cho người hỗ trợ", () => ReportRequested?.Invoke());
            Act(helpButtons, "Hướng dẫn bắt đầu", "Kiểm tra cài đặt, đăng nhập, tự kiểm tra", () => WelcomeRequested?.Invoke());
            Act(helpButtons, "⟳ Kiểm tra cập nhật", "Hỏi ngay chủ plugin và trang phát hành: có bản mới cho máy này không (tối đa 1 lần mỗi phút)", () => CheckUpdatesRequested?.Invoke());
            Act(helpButtons, "↺ Tìm đoạn chat cũ", "Xem các đoạn chat đã lưu trên máy và gắn lại vào bản vẽ đang mở (như lệnh CLAUDECHATHISTORY)", () => OldChatsRequested?.Invoke());
            help.Children.Add(helpButtons);
            p.Children.Add(new Category("TRỢ GIÚP", help, expanded: false).Root);

            _model.SelectionChanged += (s, e) => OnSettingsUi();
            _effort.SelectionChanged += (s, e) => OnSettingsUi();
            _theme.SelectionChanged += (s, e) => OnSettingsUi();
            _notify.Checked += (s, e) => OnSettingsUi();
            _notify.Unchecked += (s, e) => OnSettingsUi();
            return border;
        }

        private void Ui(Action a)
        {
            void Safe()
            {
                try { a(); }
                catch (Exception ex) { Logger.Error("palette UI update failed", ex); }
            }
            if (Dispatcher.CheckAccess()) Safe();
            else Dispatcher.BeginInvoke((Action)Safe);
        }

        /// <summary>
        /// Queues work behind all UI updates already posted (same Dispatcher queue), so the
        /// controller's end-of-turn work never overtakes the last streamed text or tool rows.
        /// </summary>
        public void Enqueue(Action a) => Dispatcher.BeginInvoke((Action)(() =>
        {
            try { a(); }
            catch (Exception ex) { Logger.Error("palette queued action failed", ex); }
        }));

        internal static void ForwardWheel(UIElement element)
        {
            element.PreviewMouseWheel += (s, e) =>
            {
                if (e.Handled || (Keyboard.Modifiers & ModifierKeys.Control) != 0) return;
                e.Handled = true;
                var parent = (element as FrameworkElement)?.Parent as UIElement;
                parent?.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent, Source = element });
            };
        }

        /// <summary>
        /// Follows new content only when the user is at (or near) the bottom: scrolling up to read an earlier answer
        /// while Claude is still writing no longer jumps back down on every word. force: the user's own message, a
        /// conversation opening.
        /// </summary>
        // ≥ 0 while older messages are inserted above the live ones ("Xem thêm"), else -1 (append)
        private int _insertAt = -1;

        private void AppendMessage(UIElement element)
        {
            if (_insertAt >= 0) _messages.Children.Insert(_insertAt++, element);
            else _messages.Children.Add(element);
        }

        private void ScrollToEnd(bool force = false)
        {
            if (force || _scroll.VerticalOffset >= _scroll.ScrollableHeight - 80) _scroll.ScrollToEnd();
        }
    }
}
