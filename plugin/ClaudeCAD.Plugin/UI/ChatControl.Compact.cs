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
    // ChatControl, part: Status: connection, tool status, busy line, queued message, usage meter, busy state, compact mode.
    public sealed partial class ChatControl
    {
        // ================================================================= status

        public void SetToolStatus(string text) => Ui(() => _toolStatus.Text = text ?? "");

        public void SetConnection(string text, bool ok) => Ui(() =>
        {
            _connection.Text = text;
            _connection.ToolTip = string.IsNullOrEmpty(text) ? null : text; // usually cut next to the buttons
            Theme.Ref(_connection, TextBlock.ForegroundProperty, ok ? Theme.MutedFg : Theme.ErrorFg);
        });

        // ================================================================= compact mode

        private static string CompactTip(bool compact) => compact
            ? "Mở rộng — hiện lại đoạn chat của phiên này"
            : "Thu gọn — palette co lại chỉ còn ô nhập, Enter gửi nhanh; bấm lại để mở rộng";

        public bool IsCompact => _compact;

        /// <summary>
        /// Compact = toolbar row + a one-line status + the input. Nothing is unloaded: expanding shows the
        /// conversation exactly as it was.
        /// </summary>
        public void SetCompact(bool compact) => Ui(() =>
        {
            if (_compact == compact) return;
            _compact = compact;
            var rest = compact ? Visibility.Collapsed : Visibility.Visible;
            _middle.Visibility = rest;
            _ctxBar.Visibility = rest;
            _leftActions.Visibility = rest;
            _suggestions.Visibility = rest;
            _tabRow.Visibility = rest;
            if (compact)
            {
                // the inline editors need the full palette
                _layerPanel.Visibility = Visibility.Collapsed;
                _notesPanel.Visibility = Visibility.Collapsed;
                _apiKeyPanel.Visibility = Visibility.Collapsed;
                _settingsPopup.IsOpen = _skillsPopup.IsOpen = _macrosPopup.IsOpen = _versionsPopup.IsOpen = false;
            }
            else
            {
                SetCompactNote(null);
                ScrollToEnd(true);
            }
            _input.MinHeight = compact ? 26 : 52;
            // compact: the input sits right under the toolbar (a docked palette keeps its full height)
            DockPanel.SetDock(_bottomBorder, compact ? Dock.Top : Dock.Bottom);
            ((TextBlock)_compactBtn.Content).Text = compact ? "⌃" : "⌄";
            _compactBtn.ToolTip = CompactTip(compact);
            CompactChanged?.Invoke(compact);
            _input.Focus();
        });

        /// <summary>One line of news while compact ("✓ Đã xong: …"); null clears it. Ignored when expanded.</summary>
        private void SetCompactNote(string text)
        {
            if (string.IsNullOrEmpty(text) || !_compact)
            {
                _compactLine.Visibility = Visibility.Collapsed;
                _compactLineText.Text = "";
                return;
            }
            _compactLineText.Text = text + " · bấm để xem";
            _compactLine.Visibility = Visibility.Visible;
        }

        /// <summary>A card that needs a decision (confirmation, plan, sign-in, activation) opens the palette.</summary>
        private void ExpandForDecision()
        {
            if (_compact) SetCompact(false);
        }

        /// <summary>First line of a reply, cut for the compact status line.</summary>
        internal static string FirstLine(string markdown, int max = 60)
        {
            var plain = MarkdownLite.ToPlainText(markdown ?? "");
            var line = plain.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "";
            return line.Length <= max ? line : line.Substring(0, max).TrimEnd() + "…";
        }

        /// <summary>"Bước 3/7: Vẽ tường" while a turn reports its plan steps (report_progress); null otherwise.</summary>
        private string _progressLabel;

        private void UpdateBusyLine()
        {
            int tools = _current?.ToolCount ?? 0;
            _busyLine.Text = "● " + (_progressLabel ?? "Đang làm") + " · " + Elapsed(DateTime.UtcNow - _busySince)
                + (tools > 0 ? $" · {tools} thao tác" : "") + " — Esc để dừng";
        }

        /// <summary>"12 giây", "1 phút 12 giây".</summary>
        internal static string Elapsed(TimeSpan t)
        {
            int total = Math.Max(0, (int)t.TotalSeconds);
            return total < 60 ? $"{total} giây" : $"{total / 60} phút {total % 60} giây";
        }

        public void SetUsage(string text) => Ui(() => _usage.Text = text ?? "");

        /// <summary>
        /// Shows the message typed while Claude was working: it is sent when the turn ends. null hides the row.
        /// </summary>
        /// <param name="wait">"Đang chờ · sau luồng 1": tin của tab khác tab đang chạy; null = tin gõ thêm ở tab đang chạy.</param>
        /// <param name="now">hiện nút "Gửi ngay" (tin chuyển từ luồng khác, luồng này đang chạy).</param>
        public void SetQueued(string text, string wait = null, bool now = false) => Ui(() =>
        {
            _sendNow.Visibility = now ? Visibility.Visible : Visibility.Collapsed;
            if (string.IsNullOrWhiteSpace(text))
            {
                _queuedRow.Visibility = Visibility.Collapsed;
                _queuedText.Text = "";
                return;
            }
            var oneLine = text.Replace("\r", " ").Replace("\n", " ").Trim();
            _queuedText.Text = "⏳ " + (wait ?? "Chờ gửi khi CAD xong") + ": " + oneLine;
            _queuedRow.ToolTip = "Tin này tự gửi ngay khi CAD làm xong (lượt đang chạy hoặc đang nén):\n" + text;
            _queuedRow.Visibility = Visibility.Visible;
        });

        /// <summary>
        /// The 5-hour / weekly allowance as AutoCAD would show it: a label, a 3 px bar and the reset time.
        /// <paramref name="fraction"/> below 0 hides the row (nothing known yet, or plenty left).
        /// </summary>
        public void SetUsageMeter(string label, double fraction, string resetAt) => Ui(() =>
        {
            if (fraction < 0 || string.IsNullOrEmpty(label))
            {
                _usageMeter.Visibility = Visibility.Collapsed;
                return;
            }
            double f = Math.Max(0, Math.Min(1, fraction));
            _usageFill.Width = new GridLength(f, GridUnitType.Star);
            _usageRest.Width = new GridLength(1 - f, GridUnitType.Star);
            _usageLabel.Text = $"{label} · đã dùng {f * 100:0}%";
            _usageReset.Text = string.IsNullOrEmpty(resetAt) ? "" : "làm mới " + resetAt;
            _usageMeter.ToolTip = $"Hạn mức tài khoản Claude: đã dùng {f * 100:0}%"
                + (string.IsNullOrEmpty(resetAt) ? "" : $", làm mới lúc {resetAt}");
            _usageMeter.Visibility = Visibility.Visible;
        });

        /// <summary>Compacting: the status line says so and the card's button is locked. Typing goes on; a message sent now waits (FB-20).</summary>
        public void SetCompacting(bool on) => Ui(() =>
        {
            if (!_busy) _send.Content = on ? "Gửi thêm" : "Gửi";
            if (_compactButton != null) _compactButton.IsEnabled = !on;
            if (on)
            {
                _busyLine.Text = "● Đang nén hội thoại… (thường dưới một phút)";
                _busyLine.Visibility = Visibility.Visible;
            }
            else if (!_busy) _busyLine.Visibility = Visibility.Collapsed;
        });

        public void SetBusy(bool busy) => Ui(() =>
        {
            _busy = busy;
            _send.IsEnabled = !_viewingVersion;
            _send.Content = busy ? "Gửi thêm" : "Gửi";
            _send.ToolTip = busy
                ? "Gửi thêm ý — xếp hàng, tự gửi ngay khi CAD xong lượt này (Enter). Bấm ■ để dừng lượt đang chạy"
                : "Gửi (Enter). Shift+Enter xuống dòng, / để chọn mẫu lệnh, ↑↓ gọi lại tin đã gửi";
            _stop.IsEnabled = busy;
            if (busy)
            {
                if (!_busyTimer.IsEnabled) { _busySince = DateTime.UtcNow; _busyTimer.Start(); _progressLabel = null; }
                _busyLine.Visibility = Visibility.Visible;
                UpdateBusyLine();
            }
            else
            {
                _busyTimer.Stop();
                _busyLine.Visibility = Visibility.Collapsed;
                _progressLabel = null;
            }
            _pickSel.IsEnabled = _pickPt.IsEnabled = !busy;
            AutoBusy(busy);
            if (_peekPanel != null) ApplyPeek();
            foreach (var b in _macroRows.Children.OfType<FrameworkElement>().SelectMany(r => FindButtons(r)).Where(b => (b.Tag as string) == "run")) b.IsEnabled = !busy;
            if (_lastEditButton != null) _lastEditButton.IsEnabled = !busy;
            if (!busy) _toolStatus.Text = "";
            RefreshTabMarks();
            if (busy) ShowWaiting(); else AskAfterTurn();   // FB-10: lượt dừng chờ trả lời thì mở popup
        });

        private static void SafeCopy(string text)
        {
            try { Clipboard.SetText(text ?? ""); } catch { }
        }
    }
}
