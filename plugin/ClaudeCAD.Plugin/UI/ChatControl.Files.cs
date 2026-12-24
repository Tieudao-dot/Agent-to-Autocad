using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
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

    // ChatControl, part: dải "file khác đang chạy" (docs/spec-lam-viec-song-song.md, đợt 2 và 5).
    public sealed partial class ChatControl
    {
        private HScrollRow _fileRow;

        /// <summary>Tên file ghi trên popup của khung chat này; null = chỉ có một bản vẽ.</summary>
        public string PopupFile;

        private HScrollRow BuildFilesRow() => _fileRow = new HScrollRow(new RowPanel()) { Margin = new Thickness(6, 0, 6, 2), Visibility = Visibility.Collapsed };

        /// <summary>Các file khác đang chạy / đang chờ; bấm để mở file đó. Trống thì ẩn dải.</summary>
        public void SetFiles(List<FileChip> files) => Ui(() =>
        {
            _fileRow.Items.Children.Clear();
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
