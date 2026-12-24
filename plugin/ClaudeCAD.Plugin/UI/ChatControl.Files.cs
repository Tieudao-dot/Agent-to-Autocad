using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    /// <summary>Một file khác đang có việc, trên dải đầu khung chat.</summary>
    public sealed class FileChip
    {
        public string Name = "", Mark = "", Text = "";
        /// <summary>Cần người dùng (mở ra, trả lời).</summary>
        public bool Urgent;
        public Action Open;
    }

    /// <summary>Một file trong bảng "đang chạy": mỗi dòng một luồng đang có việc.</summary>
    public sealed class FileBoard
    {
        public string Name = "", Usage = "";
        public List<(string text, bool urgent, Action open)> Rows = new List<(string, bool, Action)>();
    }

    // ChatControl, part: dải "file khác đang chạy" (docs/spec-lam-viec-song-song.md, đợt 2 và 5).
    public sealed partial class ChatControl
    {
        private HScrollRow _fileRow;

        /// <summary>Tên file ghi trên popup của khung chat này; null = chỉ có một bản vẽ.</summary>
        public string PopupFile;

        private HScrollRow BuildFilesRow() => _fileRow = new HScrollRow(new RowPanel()) { Margin = new Thickness(6, 0, 6, 2), Visibility = Visibility.Collapsed };

        /// <summary>Các file khác đang chạy / đang chờ; bấm để mở file đó. Trống thì ẩn dải.</summary>
        /// <param name="board">bảng mọi file và luồng đang có việc, lập lúc bấm nút ☰ để số liệu luôn mới.</param>
        public void SetFiles(List<FileChip> files, Func<List<FileBoard>> board = null) => Ui(() =>
        {
            _fileRow.Items.Children.Clear();
            if (board != null && files.Count > 0)
            {
                var all = new Button { Content = "☰", Tag = "file-board", ToolTip = "Mọi file và luồng đang có việc", FontSize = 11, Padding = new Thickness(6, 1, 6, 2), Margin = new Thickness(0, 0, 4, 0) };
                all.Click += (s, e) => { var m = BoardMenu(board()); m.PlacementTarget = all; m.IsOpen = true; };
                _fileRow.Items.Children.Add(all);
            }
            foreach (var f in files.OrderByDescending(x => x.Urgent))
            {
                var label = new TextBlock { Text = $"{f.Mark} {f.Name} · {f.Text}", FontSize = 11, MaxWidth = 260, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = f.Urgent ? FontWeights.SemiBold : FontWeights.Normal };
                Theme.Ref(label, TextBlock.ForegroundProperty, f.Urgent ? Theme.WarnFg : Theme.MutedFg);
                var b = new Button { Content = label, Tag = "file-chip", ToolTip = $"{f.Name}: {f.Text}. Bấm để mở bản vẽ này.", Padding = new Thickness(6, 1, 6, 2), Margin = new Thickness(0, 0, 4, 0) };
                b.Click += (s, e) => f.Open?.Invoke();
                _fileRow.Items.Children.Add(b);
            }
            _fileRow.Visibility = files.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        });

        public static ContextMenu BoardMenu(List<FileBoard> files)
        {
            var m = new ContextMenu { Placement = PlacementMode.Bottom };
            foreach (var f in files)
            {
                if (m.Items.Count > 0) m.Items.Add(new Separator());
                m.Items.Add(new MenuItem { Header = new TextBlock { Text = f.Name, FontWeight = FontWeights.SemiBold }, IsEnabled = false });
                foreach (var r in f.Rows)
                {
                    var it = new MenuItem { Header = new TextBlock { Text = r.text, FontWeight = r.urgent ? FontWeights.SemiBold : FontWeights.Normal }, Tag = "board-row", ToolTip = "Mở luồng này" };
                    it.Click += (s, e) => r.open?.Invoke();
                    m.Items.Add(it);
                }
                if (!string.IsNullOrEmpty(f.Usage)) m.Items.Add(new MenuItem { Header = new TextBlock { Text = f.Usage, FontSize = 11 }, IsEnabled = false });
            }
            return m;
        }

        /// <summary>Có câu bắt buộc đang chờ trả lời (của bất kỳ luồng nào). Luồng nào gọi cũng được.</summary>
        public bool AnyAsk => Dispatcher.CheckAccess() ? AllAsks.Any(p => !p.Optional && p.Live && !Held(p)) : Dispatcher.Invoke(() => AnyAsk);

        /// <summary>Bản vẽ đã đóng: đóng các cửa sổ của khung chat này.</summary>
        public void Shut() => Ui(() =>
        {
            _busyTimer.Stop();
            EndAllAsks();
            _askNext.Remove(this);
            CloseDone();
            CloseCardWindows();
            try { _deleteWindow?.Close(); } catch (InvalidOperationException) { }
        });
    }
}
