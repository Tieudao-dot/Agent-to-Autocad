using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    /// <summary>Một đoạn chat trên thanh tab.</summary>
    public sealed class ChatTab
    {
        public readonly string Id, Title, First;
        /// <summary>Phần tên sửa được (không kèm số).</summary>
        public readonly string Name;
        public readonly bool Active, Waiting;
        /// <summary>Tab gắn với lượt đang chạy (khác tab đang xem khi xem tab khác lúc CAD đang làm); có tin đang xếp hàng.</summary>
        public readonly bool Working, Queued;
        public ChatTab(string id, string title, string first, bool active, bool waiting = false, string name = null, bool? working = null, bool queued = false) { Working = working ?? active; Queued = queued; Name = name ?? title; Id = id; Title = title; First = first ?? ""; Active = active; Waiting = waiting; }
    }

    // ChatControl, part: thanh tab đoạn chat của bản vẽ (FB-17): chuyển, ＋, đổi tên, đóng.
    public sealed partial class ChatControl
    {
        private const string NewChatTip = "Chat mới — mở thêm một đoạn chat cho bản vẽ này; các đoạn cũ vẫn còn trên thanh tab";
        public const double TabMaxWidth = 150;

        public event Action<string> TabChosen, TabCloseRequested;
        /// <summary>Mã tab, tên mới (trống = quay về tên tự động).</summary>
        public event Action<string, string> TabRenamed;

        private DockPanel _tabRow;
        private HScrollRow _tabScroll;
        private FrameworkElement _activeTab;
        private List<ChatTab> _chatTabs = new List<ChatTab>();
        private readonly List<(ChatTab tab, TextBlock mark)> _tabMarks = new List<(ChatTab, TextBlock)>();
        private AskWindow _deleteWindow;

        private DockPanel BuildTabRow()
        {
            _tabRow = new DockPanel { Margin = new Thickness(6, 0, 6, 0) };
            var add = IconButton("＋", NewChatTip);
            add.Tag = "tab-add";
            add.Click += (s, e) => NewChatRequested?.Invoke();
            DockPanel.SetDock(add, Dock.Right);
            _tabRow.Children.Add(add);
            _tabScroll = new HScrollRow(new RowPanel());
            // khung chat vừa hiện / đổi bề rộng / thêm tab: lúc này mới biết tab đang mở nằm ở đâu
            _tabScroll.Viewer.ScrollChanged += (s, e) => { if (e.ExtentWidthChange != 0 || e.ViewportWidthChange != 0) _activeTab?.BringIntoView(); };
            _tabRow.Children.Add(_tabScroll);
            SetTabs(new List<ChatTab> { new ChatTab("", "Chat mới", "", true) });   // trước khi bản vẽ đầu tiên được nạp
            return _tabRow;
        }

        private bool _tabEditing;
        private List<ChatTab> _tabsAfterEdit;

        public void SetTabs(List<ChatTab> tabs) => Ui(() =>
        {
            // CAD vừa đặt tên xong trong lúc cậu đang gõ tên: chờ gõ xong rồi mới dựng lại thanh
            if (_tabEditing && tabs.Select(t => t.Id + t.Active).SequenceEqual(_chatTabs.Select(t => t.Id + t.Active))) { _tabsAfterEdit = tabs; return; }
            _tabEditing = false;
            _tabsAfterEdit = null;
            string asked = _ask == null ? null : TabInfo(_ask.Tab)?.Title;
            _chatTabs = tabs;
            if (_ask != null && TabInfo(_ask.Tab)?.Title != asked) RefreshAsk(_ask);   // mở thêm luồng lúc popup đang hỏi: popup phải nói rõ của luồng nào
            _tabMarks.Clear();
            _tabScroll.Items.Children.Clear();
            _activeTab = null;
            foreach (var t in tabs)
            {
                var chip = TabChip(t);
                _tabScroll.Items.Children.Add(chip);
                if (t.Active) _activeTab = chip;
            }
            RefreshTabMarks();
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => _activeTab?.BringIntoView()));
        });

        private Border TabChip(ChatTab t)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var mark = new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            _tabMarks.Add((t, mark));
            row.Children.Add(mark);
            var name = new TextBlock { Text = t.Title, MaxWidth = TabMaxWidth, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap, FontWeight = t.Active ? FontWeights.SemiBold : FontWeights.Normal };
            Theme.Ref(name, TextBlock.ForegroundProperty, t.Active ? Theme.Fg : Theme.MutedFg);
            var open = new Button
            {
                Content = name, Tag = "tab-open", Focusable = false, BorderThickness = new Thickness(0), Background = System.Windows.Media.Brushes.Transparent, Padding = new Thickness(5, 2, 3, 3),
                ToolTip = t.Title + (t.First.Length > 0 && t.First != t.Title ? "\nCâu đầu tiên: " + (t.First.Length > 300 ? t.First.Substring(0, 300) + "…" : t.First) : "") + (t.Active ? "\nĐang mở." : "\nBấm để chuyển sang đoạn chat này.") + " Bấm đúp để đổi tên.",
            };
            open.Click += (s, e) => { if (!t.Active) TabChosen?.Invoke(t.Id); };
            row.Children.Add(open);
            var close = IconButton("✕", "Đóng — xóa đoạn chat này (có hỏi lại)");
            ((TextBlock)close.Content).FontSize = 10;
            close.Width = close.MinWidth = 18;
            close.Tag = "tab-close";
            close.Click += (s, e) => TabCloseRequested?.Invoke(t.Id);
            row.Children.Add(close);
            // bấm lần đầu đã đổi tab và dựng lại thanh: lần bấm thứ hai rơi vào nút mới, vẫn được tính là bấm đúp
            open.MouseDoubleClick += (s, e) => { if (e.ChangedButton == MouseButton.Left) { e.Handled = true; EditTabName(t, row, open); } };
            var chip = new Border { Child = row, Tag = "tab:" + t.Id, CornerRadius = Theme.Corner, BorderThickness = new Thickness(1, 1, 1, t.Active ? 2 : 1), Margin = new Thickness(0, 0, 3, 3) };
            Theme.Ref(chip, Border.BackgroundProperty, t.Active ? Theme.CardBg : Theme.HeaderBg);
            Theme.Ref(chip, Border.BorderBrushProperty, t.Active ? Theme.Accent : Theme.Border);
            return chip;
        }

        private void EditTabName(ChatTab t, StackPanel row, Button open)
        {
            int at = row.Children.IndexOf(open);
            if (at < 0) return;   // đang đổi tên rồi
            var box = new TextBox { Text = t.Name, Tag = "tab-name", MinWidth = 90, MaxWidth = 180, MaxLength = ChatTranscript.MaxTabName, FontSize = 12, Padding = new Thickness(2, 1, 2, 1) };
            Theme.Ref(box, BackgroundProperty, Theme.InputBg);
            Theme.Ref(box, ForegroundProperty, Theme.Fg);
            bool done = false;
            void End(bool save)
            {
                if (done) return;
                done = true;
                var later = _tabsAfterEdit;
                _tabEditing = false;
                _tabsAfterEdit = null;
                if (save && box.Text.Trim() != t.Name) TabRenamed?.Invoke(t.Id, box.Text);
                else if (row.Children.Contains(box)) { row.Children.Remove(box); row.Children.Insert(at, open); if (later != null) SetTabs(later); }
            }
            box.PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.Enter && e.Key != Key.Escape) return;
                e.Handled = true;
                End(e.Key == Key.Enter);
                _input.Focus();
            };
            box.LostKeyboardFocus += (s, e) => End(true);
            row.Children.RemoveAt(at);
            row.Children.Insert(at, box);
            _tabEditing = true;
            box.Focus();
            box.SelectAll();
        }

        /// <summary>⏳ đang chạy, ⏸ đang chờ trả lời.</summary>
        private void RefreshTabMarks()
        {
            bool Asking(string id) => AllAsks.Any(p => p.Tab == id && !Held(p) && p.Live);
            foreach (var (tab, mark) in _tabMarks)
            {
                mark.Text = tab.Working && _busy ? "⏳" : (tab.Working ? Asking(_engineTab) : tab.Waiting || Asking(tab.Id)) ? "⏸" : tab.Queued ? "◷" : "";
                mark.ToolTip = mark.Text == "⏳" ? "CAD đang làm" : mark.Text == "◷" ? "Tin đang chờ, tự chạy khi luồng khác xong lượt" : mark.Text == "⏸" ? "CAD đang chờ cậu trả lời" : null;
                mark.Visibility = mark.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        /// <summary>Câu CAD đang chờ trả lời (không tính thẻ không bắt buộc); null = không có.</summary>
        public string WaitingQuestion
        {
            get
            {
                var p = Dispatcher.CheckAccess() ? AllAsks.FirstOrDefault(x => x.Tab == _engineTab && !x.Optional && x.Live) : null;
                if (p == null) return null;
                var v = p.View();
                return string.IsNullOrWhiteSpace(v.Text) ? v.Title : v.Text;
            }
        }

        /// <summary>Hỏi lại trước khi xóa một đoạn chat.</summary>
        public void AskCloseTab(string title, int messages, bool running, Action delete, bool queued = false) => AskDelete("Đóng đoạn chat", $"Xóa đoạn chat \"{title}\"?",
            new List<AskRow> { new AskRow($"Đoạn này có {messages} tin của cậu. Xóa rồi thì không lấy lại được; những gì đã vẽ trên bản vẽ vẫn giữ nguyên." + (running ? " CAD đang làm dở ở đoạn này nên sẽ dừng lượt trước." : "") + (queued ? " Tin đang chờ ở đoạn này sẽ bị bỏ, không gửi nữa." : "")) },
            "Giữ lại", running ? "Dừng lượt và xóa hẳn" : queued ? "Bỏ tin chờ và xóa hẳn" : "Xóa hẳn", delete);

        /// <summary>Popup hỏi lại trước khi xóa: phần giải thích, nút giữ và nút xóa. Đóng cửa sổ = không xóa.</summary>
        private void AskDelete(string title, string question, List<AskRow> rows, string keep, string remove, Action delete) => Ui(() =>
        {
            _deleteWindow?.Close();
            var w = new AskWindow(Resources, FontFamily, FontSize) { Title = "ClaudeCAD — " + char.ToLower(title[0]) + title.Substring(1) };
            var v = new AskView { Glyph = "✕", Title = title, Text = question };
            v.Top.Add(new AskSection { Rows = rows });
            v.Options.Add((keep, "", () => w.Close()));
            v.Options.Add((remove, "", () => { w.Close(); delete(); }));
            w.Set(v);
            w.Closed += (s, e) => { if (_deleteWindow == w) _deleteWindow = null; };
            _deleteWindow = w;
            ShowWindow(w);
            w.Activate();
        });

        // ---- test
        public AskWindow DeleteWindowForTest => _deleteWindow;
        public void EditTabNameForTest(int i)
        {
            var row = (StackPanel)((Border)_tabScroll.Items.Children[i]).Child;
            EditTabName(_chatTabs[i], row, row.Children.OfType<Button>().First());
        }
        public string TabMarkForTest(int i) => _tabMarks[i].mark.Text;
    }
}
