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
    // ChatControl, part: Activation, device-lock, update, owner-message and term cards (display only; the logic lives in the controller).
    public sealed partial class ChatControl
    {
        // ---------------------------------------------------------------- card: activation (v0.9.4)

        private TextBlock _activationStatus;
        private TextBox _activationKey;
        private Button _activationGo, _activationAsk;
        private Border _activationCard;
        private bool _activationDone;

        /// <summary>
        /// This machine has no licence: machine code (copy), the owner's contact, "Gửi yêu cầu kích hoạt" (emails the
        /// owner a key and adds the machine to the owner's device list), "Kiểm tra lại" (activates once the owner set
        /// the machine Active in the list — no key needed) and a box for a key / offline code. Only the newest card is live.
        /// </summary>
        public void AddActivationCard(string machine, string device, string contact, string status, bool canCheck = false) => Ui(() =>
        {
            ExpandForDecision();
            // one live card: pressing Enter again while not activated brings the existing card back into view
            if (_activationCard != null && _activationCard.Parent != null && !_activationDone)
            {
                _activationCard.BringIntoView();
                _activationKey?.Focus();
                return;
            }
            _activationDone = false;
            var stack = new StackPanel();
            var title = new TextBlock { Text = "🔒 Kích hoạt ClaudeCAD", FontWeight = FontWeights.SemiBold, FontSize = FontSize + 1 };
            Theme.Ref(title, TextBlock.ForegroundProperty, Theme.Fg);
            stack.Children.Add(title);
            var intro = new TextBlock
            {
                Text = canCheck
                    ? "Máy này cần được chủ plugin cho phép mới dùng được plugin. " + contact + " để được duyệt. Được duyệt rồi thì lần mở AutoCAD sau là tự dùng được, hoặc bấm \"Kiểm tra lại\" để dùng ngay. Nếu nhận được key thì dán key vào ô dưới."
                    : "Máy này cần key kích hoạt để dùng plugin. " + contact + " để nhận key, rồi dán key vào ô dưới.",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 0)
            };
            Theme.Ref(intro, TextBlock.ForegroundProperty, Theme.Fg);
            stack.Children.Add(intro);

            var codeRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            var code = new TextBox { Text = machine, IsReadOnly = true, Focusable = true, FontFamily = new FontFamily("Consolas"), FontWeight = FontWeights.SemiBold, Padding = new Thickness(4, 1, 4, 1), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center, ToolTip = "Mã máy: gửi mã này cho chủ plugin" };
            Theme.Ref(code, BackgroundProperty, Theme.InputBg);
            Theme.Ref(code, ForegroundProperty, Theme.Fg);
            Theme.Ref(code, BorderBrushProperty, Theme.Border);
            var copy = SmallButton("Sao chép", "Sao chép mã máy");
            copy.Margin = new Thickness(6, 0, 0, 0);
            copy.VerticalAlignment = VerticalAlignment.Center;
            copy.Click += (s, e) =>
            {
                try { Clipboard.SetText($"Mã máy ClaudeCAD: {machine} ({device})"); copy.Content = "✓ Đã chép"; }
                catch { code.SelectAll(); code.Focus(); }
            };
            var label = MutedText("Mã máy: ");
            codeRow.Children.Add(label);
            codeRow.Children.Add(code);
            codeRow.Children.Add(copy);
            stack.Children.Add(codeRow);
            var dev = MutedText("Thiết bị: " + device);
            dev.FontSize = 11;
            stack.Children.Add(dev);

            var keyRow = new DockPanel { Margin = new Thickness(0, 8, 0, 0), LastChildFill = true };
            var go = new Button { Content = "Kích hoạt", ToolTip = "Kiểm tra key cho máy này rồi mở khung chat (key vĩnh viễn, cập nhật không hỏi lại)", Padding = new Thickness(12, 2, 12, 2), Margin = new Thickness(6, 0, 0, 0), FontWeight = FontWeights.SemiBold };
            DockPanel.SetDock(go, Dock.Right);
            keyRow.Children.Add(go);
            var key = new TextBox { Padding = new Thickness(3, 2, 3, 2), FontFamily = new FontFamily("Consolas"), ToolTip = "Key dạng XXXX-XXXX-XXXX-XXXX (hoặc mã kích hoạt offline bắt đầu bằng CCL1|)" };
            Theme.Ref(key, BackgroundProperty, Theme.InputBg);
            Theme.Ref(key, ForegroundProperty, Theme.Fg);
            Theme.Ref(key, BorderBrushProperty, Theme.Border);
            keyRow.Children.Add(key);
            stack.Children.Add(keyRow);

            var buttons = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            var ask = new Button { Content = "Gửi yêu cầu kích hoạt", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 6, 4), ToolTip = "Gửi mã máy và tên thiết bị tới email của chủ plugin" };
            buttons.Children.Add(ask);
            if (canCheck)
            {
                var check = new Button { Content = "Kiểm tra lại", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 6, 4), ToolTip = "Khi chủ plugin đã duyệt máy này trong danh sách thiết bị, bấm để kích hoạt (không cần key)" };
                check.Click += (s, e) => { SetActivationStatus("Đang kiểm tra với chủ plugin...", false); ActivationCheckRequested?.Invoke(); };
                buttons.Children.Add(check);
            }
            stack.Children.Add(buttons);
            var st = MutedText(status ?? "");
            st.TextWrapping = TextWrapping.Wrap;
            st.TextTrimming = TextTrimming.None;
            st.FontSize = 11;
            stack.Children.Add(st);

            void Submit()
            {
                var k = key.Text.Trim();
                if (k.Length == 0) { SetActivationStatus("Dán key chủ plugin gửi cho cậu vào ô trên.", true); return; }
                go.IsEnabled = false;
                SetActivationStatus("Đang kích hoạt...", false);
                ActivationKeySubmitted?.Invoke(k);
            }
            go.Click += (s, e) => Submit();
            key.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; Submit(); } };
            ask.Click += (s, e) => { ask.IsEnabled = false; SetActivationStatus("Đang gửi yêu cầu...", false); ActivationRequestRequested?.Invoke(); };

            ForwardWheel(code);
            ForwardWheel(key);
            _activationStatus = st;
            _activationKey = key;
            _activationGo = go;
            _activationAsk = ask;
            var card = Card(stack, "activation");
            _activationCard = card;
            card.Margin = new Thickness(0, 4, 0, 4);
            card.Effect = Theme.Shadow();
            AppendMessage(card);
            ScrollToEnd();
            key.Focus();
        });

        /// <summary>Status line of the activation card; done = activated (inputs locked).</summary>
        public void SetActivationStatus(string text, bool error, bool done = false) => Ui(() =>
        {
            if (_activationStatus == null) return;
            _activationStatus.Text = text ?? "";
            Theme.Ref(_activationStatus, TextBlock.ForegroundProperty, error ? Theme.ErrorFg : done ? Theme.Accent : Theme.MutedFg);
            if (_activationGo != null) _activationGo.IsEnabled = !done;
            if (_activationAsk != null) _activationAsk.IsEnabled = !done;
            if (_activationKey != null) _activationKey.IsReadOnly = done;
            if (done) _activationDone = true;
        });

        // ---------------------------------------------------------------- card: device lock (v0.9.4)

        private Border _lockedCard;
        private TextBlock _lockedMsg, _lockedStatus;

        /// <summary>
        /// 🔒 for a machine with a valid licence that the owner locked (Disabled), has not approved yet, or that
        /// could not reach the owner's device list for too long. One live card; "Kiểm tra lại" asks again.
        /// </summary>
        public void AddLockedCard(string message) => Ui(() =>
        {
            if (_lockedCard != null && _lockedCard.Parent != null)
            {
                _lockedMsg.Text = message ?? "";
                _lockedCard.BringIntoView();
                return;
            }
            var stack = new StackPanel();
            var title = new TextBlock { Text = "🔒 ClaudeCAD tạm khóa", FontWeight = FontWeights.SemiBold, FontSize = FontSize + 1 };
            Theme.Ref(title, TextBlock.ForegroundProperty, Theme.Fg);
            stack.Children.Add(title);
            var msg = new TextBlock { Text = message ?? "", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) };
            Theme.Ref(msg, TextBlock.ForegroundProperty, Theme.Fg);
            stack.Children.Add(msg);
            var buttons = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            var check = new Button { Content = "Kiểm tra lại", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 6, 4), ToolTip = "Hỏi lại chủ plugin xem máy này đã được cho phép dùng chưa" };
            check.Click += (s, e) => { SetLockedStatus("Đang kiểm tra với chủ plugin...", false); ActivationCheckRequested?.Invoke(); };
            buttons.Children.Add(check);
            stack.Children.Add(buttons);
            var st = MutedText("");
            st.TextWrapping = TextWrapping.Wrap;
            st.TextTrimming = TextTrimming.None;
            st.FontSize = 11;
            stack.Children.Add(st);
            _lockedMsg = msg;
            _lockedStatus = st;
            var card = Card(stack, "device-lock");
            _lockedCard = card;
            card.Margin = new Thickness(0, 4, 24, 4);
            Theme.Ref(card, Border.BorderBrushProperty, Theme.ErrorFg);
            _messages.Children.Add(card);
            ScrollToEnd();
        });

        /// <summary>Status line of the 🔒 card (the answer of "Kiểm tra lại").</summary>
        public void SetLockedStatus(string text, bool error) => Ui(() =>
        {
            if (_lockedStatus == null) return;
            _lockedStatus.Text = text ?? "";
            Theme.Ref(_lockedStatus, TextBlock.ForegroundProperty, error ? Theme.ErrorFg : Theme.MutedFg);
        });

        /// <summary>The owner allowed the machine again: the 🔒 card goes away.</summary>
        public void RemoveLockedCard() => Ui(() =>
        {
            if (_lockedCard == null) return;
            if (_lockedCard.Parent is Panel p) p.Children.Remove(_lockedCard);
            _lockedCard = null;
            _lockedMsg = null;
            _lockedStatus = null;
        });

        // ---------------------------------------------------------------- cards: owner notices (v0.9.9)

        private Border _updateCard;

        /// <summary>
        /// "Có phiên bản X" from the owner's Google Sheet or the newest release. url = the installer on the project's
        /// GitHub releases (built by NoticeLogic.DownloadUrl, never taken from the service) → "Tải về"; null = no
        /// button. "Để sau" hides the card until the next AutoCAD start. One live card.
        /// </summary>
        public void AddUpdateCard(string title, string detail, string url, bool warn) => Ui(() =>
        {
            RemoveUpdateCardCore();
            var stack = new StackPanel();
            stack.Children.Add(IconLine(warn ? "⚠" : "⬆", warn ? Theme.WarnFg : Theme.Accent, title, bold: true));
            if (!string.IsNullOrEmpty(detail))
            {
                var d = new TextBlock { Text = detail, TextWrapping = TextWrapping.Wrap, FontSize = 11, Margin = new Thickness(19, 2, 0, 0) };
                Theme.Ref(d, TextBlock.ForegroundProperty, Theme.MutedFg);
                stack.Children.Add(d);
            }
            var row = new WrapPanel { Margin = new Thickness(19, 6, 0, 0) };
            var status = MutedText("");
            status.FontSize = 11;
            if (url != null)
            {
                var dl = SmallButton("Tải về", "Mở trình duyệt tải bộ cài ClaudeCAD từ trang phát hành của dự án trên GitHub");
                dl.FontWeight = FontWeights.SemiBold;
                dl.Click += (s, e) =>
                {
                    try
                    {
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
                        Logger.Info("update download opened: " + url);
                        status.Text = "  → đang tải trong trình duyệt; chạy file vừa tải để cài";
                    }
                    catch (Exception ex)
                    {
                        Logger.Warn("update download not opened: " + ex.Message);
                        status.Text = "  → không mở được trình duyệt; tải tại " + url;
                    }
                };
                row.Children.Add(dl);
            }
            var later = SmallButton("Để sau", "Ẩn thẻ này tới lần mở AutoCAD sau");
            later.Click += (s, e) => RemoveUpdateCardCore();
            row.Children.Add(later);
            row.Children.Add(status);
            stack.Children.Add(row);
            var card = NoticeCard(stack, "update");
            if (warn) Theme.Ref(card, Border.BorderBrushProperty, Theme.WarnFg);
            _updateCard = card;
            AppendMessage(card);
            ScrollToEnd();
        });

        /// <summary>The owner no longer offers a version (or the machine runs it): the card goes away.</summary>
        public void RemoveUpdateCard() => Ui(RemoveUpdateCardCore);

        private void RemoveUpdateCardCore()
        {
            if (_updateCard?.Parent is Panel p) p.Children.Remove(_updateCard);
            _updateCard = null;
        }

        /// <summary>The owner's message (column "Thông báo"), plain text — no markdown, no links. Shown once per message.</summary>
        public void AddOwnerMessageCard(string text) => Ui(() =>
        {
            var stack = new StackPanel();
            stack.Children.Add(IconLine("✉", Theme.Accent, "Tin nhắn từ chủ plugin", bold: true));
            var t = new TextBlock { Text = text ?? "", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(19, 3, 0, 0) };
            Theme.Ref(t, TextBlock.ForegroundProperty, Theme.Fg);
            stack.Children.Add(t);
            var row = new WrapPanel { Margin = new Thickness(19, 6, 0, 0) };
            var ok = SmallButton("Đã đọc", "Ẩn tin nhắn này");
            row.Children.Add(ok);
            stack.Children.Add(row);
            var card = NoticeCard(stack, "owner-message");
            ok.Click += (s, e) => { if (card.Parent is Panel p) p.Children.Remove(card); };
            AppendMessage(card);
            ScrollToEnd();
        });

        /// <summary>⏳ "Còn N ngày sử dụng…" (the owner's term for this machine): one card per warning step.</summary>
        public void AddTermCard(string text, bool urgent) => Ui(() =>
        {
            var stack = new StackPanel();
            stack.Children.Add(IconLine("⏳", urgent ? Theme.WarnFg : Theme.Accent, text, bold: urgent));
            var row = new WrapPanel { Margin = new Thickness(19, 6, 0, 0) };
            var ok = SmallButton("Đã hiểu", "Ẩn thẻ này");
            row.Children.Add(ok);
            stack.Children.Add(row);
            var card = NoticeCard(stack, "term");
            if (urgent) Theme.Ref(card, Border.BorderBrushProperty, Theme.WarnFg);
            ok.Click += (s, e) => { if (card.Parent is Panel p) p.Children.Remove(card); };
            AppendMessage(card);
            ScrollToEnd();
        });
    }
}
