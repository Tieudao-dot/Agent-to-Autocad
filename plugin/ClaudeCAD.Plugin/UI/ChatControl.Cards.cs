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
    // ChatControl, part: Toasts, usage-limit card, account status and API key panel, login and welcome cards.
    public sealed partial class ChatControl
    {
        // ---------------------------------------------------------------- toasts

        public enum ToastKind { Info, Success, Warning, Error }

        /// <summary>
        /// Small notice floating over the chat that disappears by itself (click to close). At most 3 at once;
        /// the same text is not stacked twice. action/actionText: optional button (e.g. "Xem").
        /// </summary>
        public void ShowToast(string text, ToastKind kind = ToastKind.Info, double seconds = 4, string actionText = null, Action action = null) => Ui(() =>
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            foreach (var old in _toasts.Children.OfType<Border>().ToList())
                if ((old.Tag as string) == text) _toasts.Children.Remove(old);
            while (_toasts.Children.Count >= 3) _toasts.Children.RemoveAt(0);
            string icon = kind == ToastKind.Success ? "✓" : kind == ToastKind.Warning ? "⚠" : kind == ToastKind.Error ? "✕" : "ℹ";
            var row = new DockPanel();
            if (action != null && !string.IsNullOrEmpty(actionText))
            {
                var b = SmallButton(actionText, actionText);
                b.Margin = new Thickness(8, 0, 0, 0);
                b.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(b, Dock.Right);
                row.Children.Add(b);
                b.Click += (s, e) => action();
            }
            var t = new TextBlock { Text = icon + "  " + text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
            Theme.Ref(t, TextBlock.ForegroundProperty, kind == ToastKind.Error ? Theme.ErrorFg : Theme.Fg);
            row.Children.Add(t);
            var toast = new Border
            {
                Child = row, Tag = text, BorderThickness = new Thickness(1, 1, 1, 1), CornerRadius = Theme.Corner,
                Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 0, 6), Opacity = 0, Cursor = Cursors.Hand,
                ToolTip = "Bấm để đóng",
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 8, ShadowDepth = 1, Opacity = 0.35 },
            };
            Theme.Ref(toast, Border.BackgroundProperty, Theme.CardBg);
            Theme.Ref(toast, Border.BorderBrushProperty, kind == ToastKind.Error || kind == ToastKind.Warning ? Theme.ErrorFg : Theme.Accent);
            void Remove()
            {
                var fade = new System.Windows.Media.Animation.DoubleAnimation(toast.Opacity, 0, TimeSpan.FromMilliseconds(250));
                fade.Completed += (s, e) => _toasts.Children.Remove(toast);
                toast.BeginAnimation(OpacityProperty, fade);
            }
            toast.MouseLeftButtonUp += (s, e) => Remove();
            _toasts.Children.Add(toast);
            toast.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Max(1.5, seconds)) };
            timer.Tick += (s, e) =>
            {
                if (toast.IsMouseOver) return; // keep it while the user reads it
                timer.Stop();
                Remove();
            };
            timer.Start();
        });

        // ---------------------------------------------------------------- usage limit card

        /// <summary>
        /// The Claude plan's usage limit was reached: what limit, when it resets, buttons "Tự gửi lại lúc …"
        /// (sends the last request again when the limit resets) and "Dùng API key".
        /// </summary>
        public void AddLimitCard(string title, string detail, DateTime? resetsAt, bool canAutoRetry, bool autoRetryOn) => Ui(() =>
        {
            var stack = new StackPanel();
            stack.Children.Add(IconLine("⊗", Theme.ErrorFg, title, bold: true));
            SetCompactNote("⊗ " + FirstLine(title, 50));
            if (!string.IsNullOrEmpty(detail))
            {
                var d = new TextBlock { Text = detail, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) };
                Theme.Ref(d, TextBlock.ForegroundProperty, Theme.Fg);
                stack.Children.Add(d);
            }
            var countdown = MutedText("");
            countdown.FontSize = 11;
            stack.Children.Add(countdown);
            if (resetsAt.HasValue)
            {
                void Tick()
                {
                    var left = resetsAt.Value - DateTime.Now;
                    countdown.Text = left <= TimeSpan.Zero ? "Đã có thể dùng lại." : $"Còn khoảng {(left.TotalHours >= 1 ? $"{(int)left.TotalHours} giờ {left.Minutes} phút" : $"{Math.Max(1, (int)Math.Ceiling(left.TotalMinutes))} phút")}.";
                }
                Tick();
                var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
                timer.Tick += (s, e) =>
                {
                    Tick();
                    if (resetsAt.Value <= DateTime.Now) { timer.Stop(); _cardTimers.Remove(timer); }
                };
                timer.Start();
                _cardTimers.Add(timer);
            }
            var row = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            if (canAutoRetry && resetsAt.HasValue)
            {
                var auto = new ToggleButton
                {
                    Content = autoRetryOn ? $"✓ Sẽ tự gửi lại lúc {resetsAt.Value:HH:mm}" : $"Tự gửi lại lúc {resetsAt.Value:HH:mm}",
                    IsChecked = autoRetryOn, Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 6, 4),
                    ToolTip = "Khi hạn mức được làm mới, plugin tự gửi lại yêu cầu vừa rồi (cứ để AutoCAD mở)",
                };
                auto.Checked += (s, e) => { auto.Content = $"✓ Sẽ tự gửi lại lúc {resetsAt.Value:HH:mm}"; LimitAutoRetryToggled?.Invoke(true); };
                auto.Unchecked += (s, e) => { auto.Content = $"Tự gửi lại lúc {resetsAt.Value:HH:mm}"; LimitAutoRetryToggled?.Invoke(false); };
                row.Children.Add(auto);
            }
            var key = new Button { Content = "Dùng API key", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 6, 4), ToolTip = "API key Anthropic trả theo lượng dùng, không phụ thuộc hạn mức gói" };
            key.Click += (s, e) => ShowApiKeyPanel(ApiKeyMask?.Invoke());
            row.Children.Add(key);
            stack.Children.Add(row);
            var card = NoticeCard(stack, "limit");
            AppendMessage(card);
            ScrollToEnd();
        });

        // ---------------------------------------------------------------- account

        public void SetAccountStatus(string text) => Ui(() =>
        {
            if (_accountStatus == null) return;
            _accountStatus.Text = text ?? "";
            // Not signed in is the one time the account group matters: open it so the buttons are in view.
            if ((text ?? "").IndexOf("chưa đăng nhập", StringComparison.OrdinalIgnoreCase) >= 0) _accountCat?.Expand();
        });

        private Border BuildApiKeyPanel()
        {
            var p = new StackPanel { Margin = new Thickness(8) };
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var close = SmallButton("Đóng", "Đóng");
            close.Margin = new Thickness(0);
            var clear = SmallButton("Xóa key đã lưu", "Bỏ API key đã lưu: quay lại dùng tài khoản Claude đã đăng nhập");
            var save = SmallButton("Lưu", "Lưu key (mã hóa theo tài khoản Windows) và khởi động lại trợ lý");
            foreach (var b in new[] { close, clear, save }) { DockPanel.SetDock(b, Dock.Right); head.Children.Add(b); }
            var title = new TextBlock { Text = "Dùng API key Anthropic", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            Theme.Ref(title, TextBlock.ForegroundProperty, Theme.Fg);
            head.Children.Add(title);
            p.Children.Add(head);
            var hint = MutedText("Tạo key ở console.anthropic.com (trả theo lượng dùng, không dùng hạn mức gói Pro/Max). Key được lưu mã hóa cho riêng tài khoản Windows này và được ưu tiên hơn tài khoản Claude đã đăng nhập.");
            hint.TextWrapping = TextWrapping.Wrap;
            hint.FontSize = 11;
            p.Children.Add(hint);
            _apiKeyBox = new PasswordBox { Margin = new Thickness(0, 6, 0, 4), Padding = new Thickness(2), FontSize = 12 };
            Theme.Ref(_apiKeyBox, BackgroundProperty, Theme.InputBg);
            Theme.Ref(_apiKeyBox, ForegroundProperty, Theme.Fg);
            Theme.Ref(_apiKeyBox, BorderBrushProperty, Theme.Border);
            p.Children.Add(_apiKeyBox);
            _apiKeyInfo = MutedText("");
            _apiKeyInfo.FontSize = 11;
            p.Children.Add(_apiKeyInfo);
            var border = new Border { Child = p, BorderThickness = new Thickness(1), CornerRadius = Theme.Corner, Margin = new Thickness(6, 0, 6, 4), Visibility = Visibility.Collapsed };
            Theme.Ref(border, Border.BackgroundProperty, Theme.CardBg);
            Theme.Ref(border, Border.BorderBrushProperty, Theme.Border);
            void Close() { _apiKeyBox.Clear(); border.Visibility = Visibility.Collapsed; }
            close.Click += (s, e) => Close();
            clear.Click += (s, e) => { Close(); ApiKeyClearRequested?.Invoke(); };
            save.Click += (s, e) =>
            {
                var key = _apiKeyBox.Password.Trim();
                if (key.Length < 20) { _apiKeyInfo.Text = "Key chưa đúng (thường bắt đầu bằng sk-ant-)."; return; }
                Close();
                ApiKeySaveRequested?.Invoke(key);
            };
            _apiKeyBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; save.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); } };
            return border;
        }

        /// <summary>Opens the API key editor; savedMask = "sk-ant-…AbCd" when a key is already saved.</summary>
        public void ShowApiKeyPanel(string savedMask = null) => Ui(() =>
        {
            _apiKeyInfo.Text = string.IsNullOrEmpty(savedMask) ? "Chưa có key nào được lưu." : "Đang dùng key đã lưu: " + savedMask;
            _apiKeyPanel.Visibility = Visibility.Visible;
            _apiKeyBox.Focus();
        });

        // ---------------------------------------------------------------- cards: login, welcome

        /// <summary>Not signed in to Claude: one button opens the sign-in (browser).</summary>
        public void AddLoginCard(string text) => Ui(() =>
        {
            var stack = new StackPanel();
            ExpandForDecision();
            stack.Children.Add(IconLine("⚠", Theme.WarnFg, text));
            var b = new Button { Content = "Đăng nhập Claude", ToolTip = "Mở trình duyệt để đăng nhập tài khoản Claude Pro / Max; xong là gửi tin nhắn được ngay", Padding = new Thickness(12, 2, 12, 2), Margin = new Thickness(0, 6, 0, 0), FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Left };
            b.Click += (s, e) => LoginRequested?.Invoke();
            stack.Children.Add(b);
            AppendMessage(NoticeCard(stack));
            ScrollToEnd();
        });

        /// <summary>Example request of step 3 of the "Bắt đầu" card: drawn on a scratch drawing by the self-test too.</summary>
        public const string WelcomeExample = "Vẽ lưới trục 5x4 bước 4000";

        /// <summary>
        /// First start after installing (screen C): "Bắt đầu với ClaudeCAD — 3 bước" with numbered steps
        /// Kích hoạt → Đăng nhập Claude → Thử một yêu cầu mẫu. A finished step shows ✓, the step to do now
        /// has its number in the accent color and its buttons, a later step is muted. The other checks
        /// (Node.js, sidecar, skill) stay out of the way: one muted line, or a ⊗ line when one is missing.
        /// </summary>
        public void AddWelcomeCard(List<(string name, bool? ok, string detail)> checks, bool needLogin) => Ui(() =>
        {
            (string name, bool? ok, string detail) Find(string name) => checks.FirstOrDefault(c => c.name == name);
            var act = Find("Kích hoạt");
            var acc = Find("Tài khoản Claude");
            bool activated = act.name == null || act.ok != false;
            bool signedIn = !needLogin;

            var stack = new StackPanel();
            var head = new TextBlock { TextWrapping = TextWrapping.Wrap };
            head.Inlines.Add(new System.Windows.Documents.Run("Bắt đầu với ClaudeCAD") { FontWeight = FontWeights.SemiBold });
            var sub = new System.Windows.Documents.Run(" — 3 bước, khoảng 2 phút") { FontSize = 11 };
            sub.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, Theme.MutedFg);
            head.Inlines.Add(sub);
            Theme.Ref(head, TextBlock.ForegroundProperty, Theme.Fg);
            var headBar = new Border { Child = head, Padding = new Thickness(8, 5, 8, 5), BorderThickness = new Thickness(0, 0, 0, 1) };
            Theme.Ref(headBar, Border.BackgroundProperty, Theme.HeaderBg);
            Theme.Ref(headBar, Border.BorderBrushProperty, Theme.Border);
            stack.Children.Add(headBar);

            // a missing part of the plugin comes first: nothing below works without it
            var others = checks.Where(c => c.name != "Kích hoạt" && c.name != "Tài khoản Claude").ToList();
            foreach (var (name, ok, detail) in others.Where(c => c.ok == false))
            {
                var bad = IconLine("⊗", Theme.ErrorFg, name + (string.IsNullOrEmpty(detail) ? "" : " — " + detail));
                bad.Margin = new Thickness(8, 6, 8, 0);
                stack.Children.Add(bad);
            }

            // 1. activation
            var s1 = WelcomeStep(1, activated ? "done" : "now", "Kích hoạt máy này",
                activated ? (string.IsNullOrEmpty(act.detail) ? "Đã kích hoạt" : "Đã kích hoạt · " + act.detail) : "Máy này chưa có key kích hoạt.", true);
            stack.Children.Add(s1.root);

            // 2. sign-in
            var s2 = WelcomeStep(2, signedIn ? "done" : activated ? "now" : "later", "Đăng nhập Claude",
                signedIn ? (string.IsNullOrEmpty(acc.detail) ? "Đã đăng nhập" : acc.detail)
                         : "Trình duyệt mở trang cấp quyền, bấm đồng ý bằng tài khoản Pro / Max.", true);
            if (!signedIn && activated)
            {
                var row = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
                var login = AccentButton("Đăng nhập Claude", "Mở trình duyệt để đăng nhập tài khoản Claude Pro / Max; xong là gửi tin nhắn được ngay");
                login.Click += (s, e) => LoginRequested?.Invoke();
                row.Children.Add(login);
                var key = SmallButton("Dùng API key", "Dán API key Anthropic (trả theo lượng dùng) thay cho tài khoản Pro/Max");
                key.Click += (s, e) => ShowApiKeyPanel(ApiKeyMask?.Invoke());
                row.Children.Add(key);
                s2.body.Children.Add(row);
            }
            stack.Children.Add(s2.root);

            // 3. first request
            bool ready = activated && signedIn;
            var s3 = WelcomeStep(3, ready ? "now" : "later", "Thử một yêu cầu mẫu",
                $"\"{WelcomeExample}\" — Claude vẽ ngay trên bản vẽ đang mở; hoàn tác bằng 1 lần U.", false);
            var row3 = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            if (ready)
            {
                var tryIt = AccentButton("Điền vào ô nhập", "Đưa câu mẫu vào ô nhập để cậu xem lại rồi bấm Enter");
                tryIt.Click += (s, e) => SetInputText(WelcomeExample);
                row3.Children.Add(tryIt);
            }
            var test = SmallButton("Chạy tự kiểm tra", "CLAUDECHATSELFTEST: thử trên một bản vẽ tạm, mở báo cáo ✓/✗");
            test.Click += (s, e) => SelfTestRequested?.Invoke();
            row3.Children.Add(test);
            s3.body.Children.Add(row3);
            stack.Children.Add(s3.root);

            var okParts = others.Where(c => c.ok != false).Select(c => string.IsNullOrEmpty(c.detail) ? c.name : c.name + " " + c.detail);
            var hint = MutedText((okParts.Any() ? "Plugin: " + string.Join(" · ", okParts) + ". " : "")
                + "Mở nhanh khung chat: Ctrl+Shift+Space hoặc lệnh CC. Xem lại: ⚙ ▸ Hướng dẫn bắt đầu.");
            hint.TextWrapping = TextWrapping.Wrap;
            hint.TextTrimming = TextTrimming.None;
            hint.FontSize = 10;
            hint.Margin = new Thickness(8, 4, 8, 6);
            stack.Children.Add(hint);

            var card = new Border { Child = stack, BorderThickness = new Thickness(1), CornerRadius = Theme.Corner, Margin = new Thickness(0, 4, 0, 4), Tag = "welcome", Effect = Theme.Shadow() };
            Theme.Ref(card, Border.BackgroundProperty, Theme.CardBg);
            Theme.Ref(card, Border.BorderBrushProperty, Theme.Border);
            AppendMessage(card);
            ScrollToEnd();
        });

        /// <summary>
        /// One numbered row of the "Bắt đầu" card. <paramref name="state"/>: "done" (✓ green), "now" (number in
        /// the accent color, title in full color), "later" (all muted). Buttons go into the returned body.
        /// </summary>
        private (Border root, StackPanel body) WelcomeStep(int n, string state, string title, string detail, bool divider)
        {
            var mark = new TextBlock
            {
                Text = state == "done" ? "✓" : n.ToString(),
                Width = 18,
                TextAlignment = TextAlignment.Center,
                FontWeight = FontWeights.Bold,
                FontSize = 12,
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Top,
                Tag = "step-" + state,
            };
            Theme.Ref(mark, TextBlock.ForegroundProperty, state == "done" ? Theme.OkFg : state == "now" ? Theme.Accent : Theme.MutedFg);
            var body = new StackPanel();
            var t = new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            Theme.Ref(t, TextBlock.ForegroundProperty, state == "later" ? Theme.MutedFg : Theme.Fg);
            body.Children.Add(t);
            var d = MutedText(detail);
            d.TextWrapping = TextWrapping.Wrap;
            d.TextTrimming = TextTrimming.None;
            d.FontSize = 11;
            d.Margin = new Thickness(0, 1, 0, 0);
            body.Children.Add(d);
            var line = new DockPanel();
            DockPanel.SetDock(mark, Dock.Left);
            line.Children.Add(mark);
            line.Children.Add(body);
            var root = new Border { Child = line, Padding = new Thickness(8, 7, 8, 7), BorderThickness = new Thickness(0, 0, 0, divider ? 1 : 0) };
            Theme.Ref(root, Border.BorderBrushProperty, Theme.Border);
            return (root, body);
        }

        /// <summary>The one accent button of a card (Đồng ý, Đăng nhập Claude…), same look as the confirmation card.</summary>
        private static Button AccentButton(string text, string tip)
        {
            var b = new Button { Content = text, ToolTip = tip, Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 6, 4), FontWeight = FontWeights.SemiBold, FontSize = 11, Cursor = Cursors.Hand };
            Theme.Ref(b, BackgroundProperty, Theme.PressBg);
            Theme.Ref(b, ForegroundProperty, Theme.AccentFg);
            Theme.Ref(b, BorderBrushProperty, Theme.Accent);
            return b;
        }
    }
}
