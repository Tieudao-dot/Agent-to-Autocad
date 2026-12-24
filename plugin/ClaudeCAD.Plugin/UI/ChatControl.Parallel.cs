using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    // ChatControl, part: xem tab khác trong lúc một tab đang chạy, và câu hỏi của tab đang chờ (docs/spec-lam-viec-song-song.md, đợt 1).
    // "Tab đang làm" là tab gắn với lượt đang chạy: phần chat của nó nằm trong _messages kể cả khi màn hình đang xem tab khác.
    public sealed partial class ChatControl
    {
        /// <summary>Tab đang làm (TabId của đoạn chat vừa nạp bằng LoadTranscript).</summary>
        private string _engineTab;
        /// <summary>Lịch sử của tab đang xem khi khác tab đang làm; null = đang xem chính tab đang làm.</summary>
        private StackPanel _peekPanel;

        /// <summary>Trả lời một câu hỏi của tab không phải tab đang làm: (tab, việc phải làm khi tới lượt tab đó, trả câu hỏi lại nếu bỏ).</summary>
        public Action<string, Action, Action> AnswerLater;

        public bool Peeking => _peekPanel != null;

        // ------------------------------------------------------------------ xem tab khác

        /// <summary>Hiện lịch sử một tab khác. Phần chat của tab đang làm không bị đụng tới, chữ và thẻ vẫn vào đúng chỗ.</summary>
        public void ShowPeek(ChatTranscript t, string undoLost = null) => Ui(() =>
        {
            var panel = new StackPanel { Margin = _messages.Margin };
            _peekPanel = null;
            OnPanel(panel, () =>
            {
                RenderEntries(t, Math.Max(0, t.Entries.Count - TranscriptWindow));
                _lastAssistant?.SetUndo(false, DrewLast(t) ? undoLost : null);
                if (!string.IsNullOrEmpty(t.Waiting) && !HasAsk(t.TabId)) AddNoteCore("⏸ CAD đang chờ cậu trả lời: " + t.Waiting, false);
            });
            _peekPanel = panel;
            _scroll.Content = panel;
            ApplyPeek();
            _scroll.ScrollToEnd();
        });

        /// <summary>Quay lại tab đang làm.</summary>
        public void EndPeek() => Ui(EndPeekCore);

        private void EndPeekCore()
        {
            if (_peekPanel == null) return;
            _peekPanel = null;
            _scroll.Content = _messages;
            ApplyPeek();
            ScrollToEnd(true);
        }

        /// <summary>Đang xem tab khác: các nút đổi cài đặt của đoạn chat trỏ vào tab đang làm nên tạm khóa.</summary>
        private void ApplyPeek()
        {
            bool on = _peekPanel == null;
            _ctxBar.IsEnabled = _suggestions.IsEnabled = _contextStrip.IsEnabled = _folderBtn.IsEnabled = on;
            _autoBox.IsEnabled = on && !_busy;
        }

        /// <summary>Chip dự án / bộ quy tắc cũng là của tab đang làm.</summary>
        private bool PeekBlocks()
        {
            if (_peekPanel == null) return false;
            ShowToast("CAD đang làm ở luồng khác. Đổi dự án, bộ quy tắc, skill của luồng này khi lượt đó xong.", ToastKind.Info);
            return true;
        }

        /// <summary>Dựng tin vào một khung khác mà không làm mất trạng thái của tab đang làm.</summary>
        private void OnPanel(StackPanel panel, Action render)
        {
            var (messages, current, last, lastUser, edit, confirms, at) = (_messages, _current, _lastAssistant, _lastUserText, _lastEditButton, _openConfirmButtons.ToList(), _insertAt);
            _messages = panel;
            _current = _lastAssistant = null;
            _lastEditButton = null;
            _openConfirmButtons.Clear();
            _insertAt = -1;
            try
            {
                render();
                if (_lastEditButton != null) _lastEditButton.Visibility = Visibility.Collapsed;   // sửa tin: chỉ ở tab đang làm
            }
            finally
            {
                (_messages, _current, _lastAssistant, _lastUserText, _lastEditButton, _insertAt) = (messages, current, last, lastUser, edit, at);
                _openConfirmButtons.Clear();
                _openConfirmButtons.AddRange(confirms);
            }
        }

        /// <summary>Câu trả lời cuối của đoạn chat có sửa bản vẽ không.</summary>
        private static bool DrewLast(ChatTranscript t)
        {
            var a = t.Entries.LastOrDefault(e => e.Role == "assistant");
            return a?.Changes != null && !a.Changes.IsEmpty;
        }

        // ------------------------------------------------------------------ câu hỏi theo tab

        /// <summary>Câu của tab đang chạy lượt: chờ lượt dừng hẳn mới hiện. Câu của tab khác vẫn trả lời được.</summary>
        private bool Held(PendingAsk p) => _busy && p.Tab == _engineTab;

        private IEnumerable<PendingAsk> AllAsks => (_ask == null ? Enumerable.Empty<PendingAsk>() : new[] { _ask }).Concat(_askQueue);

        public bool HasAsk(string tab) => AllAsks.Any(p => p.Tab == tab && !p.Optional && p.Live);

        /// <summary>
        /// Làm câu trả lời ngay khi tab của câu hỏi đang rảnh; không thì gửi bộ điều khiển xếp hàng, tới lượt tab đó mới làm.
        /// </summary>
        private void Answer(PendingAsk p, Action act)
        {
            if (AnswerLater == null || (p.Tab == _engineTab && !_busy)) { act(); return; }
            p.Sent = true;
            NextAsk(p);
            AnswerLater(p.Tab, () =>
            {
                p.Sent = false;
                act();
                if (p.Live && !AllAsks.Contains(p)) StartAsk(p);   // chưa nhận được (sai bản vẽ, mất kết nối…): hỏi lại
            }, () => Ui(() => { p.Sent = false; if (p.Live) StartAsk(p); }));
        }

        /// <summary>Đóng các câu hỏi của một tab (đã trả lời bằng cách khác, hoặc tab đã đóng).</summary>
        public void EndAsksOf(string tab)
        {
            if (!Dispatcher.CheckAccess()) { Ui(() => EndAsksOf(tab)); return; }
            _askQueue.RemoveAll(p => p.Tab == tab);
            if (_ask != null && _ask.Tab != tab) { ShowWaiting(); return; }
            if (_ask != null && !_ask.Optional && tab != null) AskEnded?.Invoke(tab);
            _ask = null;
            NextAsk();
        }

        /// <summary>Bản vẽ vừa bị một tab sửa: câu hỏi đang chờ của các tab khác thêm một dòng nhắc.</summary>
        public void MarkAsksStale(string exceptTab) => Ui(() =>
        {
            foreach (var p in AllAsks) if (p.Tab != exceptTab) p.Stale = true;
            if (_ask != null && _ask.Stale && _ask.Live) RefreshAsk(_ask);
        });

        private ChatTab TabInfo(string id) => _chatTabs.Count > 1 ? _chatTabs.FirstOrDefault(t => t.Id == id) : null;

        /// <summary>Nội dung popup, kèm tên luồng khi bản vẽ có nhiều luồng và dòng nhắc bản vẽ đã đổi.</summary>
        private AskView ViewOf(PendingAsk p)
        {
            var v = p.View();
            var tab = TabInfo(p.Tab);
            if (tab != null) v.Title += " — luồng " + tab.Title;
            int more = AllAsks.Count(x => x != p && x.Live && !Held(x) && x.Tab != p.Tab);
            if (more > 0) v.Counter = (v.Counter.Length > 0 ? v.Counter + " · " : "") + $"còn {more} câu của luồng khác";
            if (PopupFile != null) v.Title += " — " + PopupFile;
            if (p.Stale) v.Top.Insert(0, new AskSection { Rows = { new AskRow("⚠ Bản vẽ đã được luồng khác sửa trong lúc câu này chờ. Xem lại bản vẽ trước khi trả lời.", warn: true) } });
            return v;
        }

        private void RefreshAsk(PendingAsk p) { if (_ask == p) _askWindow?.Set(ViewOf(p)); }

        // ---- test
        public StackPanel ShownMessagesForTest => (StackPanel)_scroll.Content;
        public string QueuedTextForTest => _queuedRow.Visibility == Visibility.Visible ? _queuedText.Text : "";
    }
}
