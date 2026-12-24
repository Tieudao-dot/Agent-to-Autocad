using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    /// <summary>
    /// Bảng ghi chú chung của dự án (docs/spec-lam-viec-song-song.md, đợt 7): thêm, sửa, xóa từng dòng; dòng máy khác ghi thì xem lại rồi mới dùng.
    /// Mỗi lần Lưu chỉ gửi đi các dòng đã đổi.
    /// </summary>
    public sealed class SharedNotesWindow : Window
    {
        public sealed class Edits
        {
            public readonly List<string> Added = new List<string>();
            public readonly List<(SharedNote note, string text)> Changed = new List<(SharedNote, string)>();
            public readonly List<SharedNote> Removed = new List<SharedNote>();
            public bool Any => Added.Count + Changed.Count + Removed.Count > 0;
        }

        private readonly StackPanel _rows = new StackPanel();
        private readonly TextBox _new;
        private readonly Button _review;
        private readonly TextBlock _status;
        private readonly List<(SharedNote note, TextBox box)> _boxes = new List<(SharedNote, TextBox)>();
        private readonly List<SharedNote> _removed = new List<SharedNote>();

        /// <summary>Lưu các chỗ đã đổi; trả về bảng mới nhất và lời báo (null = lưu xong, không có gì để nói).</summary>
        public Func<Edits, (List<SharedNote> notes, string message)> Save;
        /// <summary>Đã xem lại các dòng máy khác ghi.</summary>
        public Func<List<SharedNote>, List<SharedNote>> Reviewed;

        public SharedNotesWindow(ResourceDictionary theme, string project, List<SharedNote> notes)
        {
            Title = "ClaudeCAD — ghi chú chung: " + project;
            Width = 560; Height = 460; MinWidth = 360; MinHeight = 260;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; ShowInTaskbar = false;
            if (theme != null) Resources.MergedDictionaries.Add(theme);
            Theme.Ref(this, BackgroundProperty, Theme.PanelBg);
            Theme.Ref(this, ForegroundProperty, Theme.Fg);
            var root = new DockPanel { Margin = new Thickness(12) };
            var info = Text("Số liệu đã chốt của dự án: lưới trục, cao độ, quy ước layer, tỉ lệ… Mọi file và luồng cùng dự án đọc bảng này khi bắt đầu lượt. Bộ quy tắc và chuẩn bản vẽ nền vẫn được ưu tiên hơn.", Theme.MutedFg);
            info.Margin = new Thickness(0, 0, 0, 8);
            DockPanel.SetDock(info, Dock.Top);
            root.Children.Add(info);
            _review = new Button { Tag = "notes-review", Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 0, 8), HorizontalAlignment = HorizontalAlignment.Left };
            _review.Click += (s, e) => Load(Reviewed(_boxes.Select(b => b.note).Where(n => n.Review).ToList()));
            DockPanel.SetDock(_review, Dock.Top);
            root.Children.Add(_review);

            var bottom = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            var close = new Button { Content = "Đóng", IsCancel = true, Tag = "notes-close", MinWidth = 70, Padding = new Thickness(8, 3, 8, 3) };
            close.Click += (s, e) => Close();
            DockPanel.SetDock(close, Dock.Right);
            bottom.Children.Add(close);
            var save = new Button { Content = "Lưu", Tag = "notes-save", MinWidth = 80, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 0), FontWeight = FontWeights.SemiBold };
            save.Click += (s, e) => SaveNow();
            DockPanel.SetDock(save, Dock.Right);
            bottom.Children.Add(save);
            _status = Text("", Theme.MutedFg);
            bottom.Children.Add(_status);
            DockPanel.SetDock(bottom, Dock.Bottom);
            root.Children.Add(bottom);

            var add = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            var label = Text("Thêm: ", Theme.Fg);
            label.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(label, Dock.Left);
            add.Children.Add(label);
            _new = Box("");
            _new.Tag = "notes-new";
            add.Children.Add(_new);
            DockPanel.SetDock(add, Dock.Bottom);
            root.Children.Add(add);

            root.Children.Add(new ScrollViewer { Content = _rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
            Content = root;
            Load(notes);
        }

        private static TextBlock Text(string s, string color)
        {
            var t = new TextBlock { Text = s, TextWrapping = TextWrapping.Wrap };
            Theme.Ref(t, TextBlock.ForegroundProperty, color);
            return t;
        }

        private static TextBox Box(string s)
        {
            var b = new TextBox { Text = s, MaxLength = SharedNotes.MaxText, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(3, 2, 3, 2) };
            Theme.Ref(b, BackgroundProperty, Theme.InputBg);
            Theme.Ref(b, ForegroundProperty, Theme.Fg);
            Theme.Ref(b, BorderBrushProperty, Theme.Border);
            return b;
        }

        private void Load(List<SharedNote> notes)
        {
            _boxes.Clear();
            _removed.Clear();
            _rows.Children.Clear();
            int review = notes.Count(n => n.Review);
            _review.Content = $"⚠ {review} dòng máy khác ghi, chưa dùng. Đã xem lại, dùng các dòng này";
            _review.Visibility = review > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (notes.Count == 0) _rows.Children.Add(Text("Chưa có dòng nào.", Theme.MutedFg));
            foreach (var n in notes)
            {
                var row = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
                var line = new DockPanel();
                var del = new Button { Content = "✕", Tag = "notes-remove", ToolTip = "Xóa dòng này (bấm Lưu mới xóa thật)", Width = 24, Margin = new Thickness(4, 0, 0, 0) };
                DockPanel.SetDock(del, Dock.Right);
                line.Children.Add(del);
                var box = Box(n.Text);
                line.Children.Add(box);
                row.Children.Add(line);
                var by = new[] { n.Review ? "⚠ chưa xem lại" : "", n.Source, n.Machine.Length > 0 ? "máy " + n.Machine : "", n.At > DateTime.MinValue ? n.At.ToLocalTime().ToString("dd/MM/yyyy") : "" };
                var src = Text(string.Join(" · ", by.Where(x => x.Length > 0)), n.Review ? Theme.WarnFg : Theme.MutedFg);
                src.FontSize = 11;
                row.Children.Add(src);
                var item = (n, box);
                del.Click += (s, e) => { _boxes.Remove(item); _removed.Add(n); _rows.Children.Remove(row); };
                _boxes.Add(item);
                _rows.Children.Add(row);
            }
        }

        private Edits Pending()
        {
            var e = new Edits();
            e.Removed.AddRange(_removed);
            foreach (var (note, box) in _boxes)
            {
                string t = SharedNotes.Clean(box.Text);
                if (t.Length == 0) e.Removed.Add(note);
                else if (t != note.Text) e.Changed.Add((note, t));
            }
            if (SharedNotes.Clean(_new.Text).Length > 0) e.Added.Add(_new.Text);
            return e;
        }

        private void SaveNow()
        {
            var e = Pending();
            if (!e.Any) { _status.Text = "Chưa đổi gì."; return; }
            var (notes, message) = Save(e);
            _status.Text = message ?? "Đã lưu. Các file và luồng khác dùng từ lượt sau.";
            if (notes == null) return;   // lỗi: giữ nguyên chữ đang gõ
            _new.Clear();
            Load(notes);
        }
    }
}
