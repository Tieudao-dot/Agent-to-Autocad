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
    // ChatControl, part: Next-step suggestions, read-only (Chỉ xem), project notes, macros, version history.
    public sealed partial class ChatControl
    {
        // ================================================================= v0.6: suggestions, read-only, notes, @, macros, cards

        private static IEnumerable<Button> FindButtons(DependencyObject root)
        {
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                if (child is Button b) yield return b;
                foreach (var x in FindButtons(child)) yield return x;
            }
        }

        private TextBox InputBox(double minWidth = 120)
        {
            var tb = new TextBox { MinWidth = minWidth, FontSize = 12, Padding = new Thickness(2) };
            Theme.Ref(tb, BackgroundProperty, Theme.InputBg);
            Theme.Ref(tb, ForegroundProperty, Theme.Fg);
            Theme.Ref(tb, TextBoxBase.CaretBrushProperty, Theme.Fg);
            Theme.Ref(tb, BorderBrushProperty, Theme.Border);
            return tb;
        }

        /// <summary>Small inline editor (label, text box, OK / Hủy) that removes itself when done.</summary>
        private FrameworkElement InlinePrompt(string label, string initial, string okText, Action<string> ok, Action cancelled = null)
        {
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
            var l = MutedText(label + " ");
            l.FontSize = 11;
            DockPanel.SetDock(l, Dock.Left);
            row.Children.Add(l);
            var okB = SmallButton(okText, okText);
            var cancel = SmallButton("Hủy", "Hủy");
            cancel.Margin = new Thickness(0);
            DockPanel.SetDock(cancel, Dock.Right);
            DockPanel.SetDock(okB, Dock.Right);
            row.Children.Add(cancel);
            row.Children.Add(okB);
            var tb = InputBox();
            tb.Text = initial ?? "";
            ForwardWheel(tb);
            tb.Margin = new Thickness(0, 0, 6, 0);
            row.Children.Add(tb);
            void Close() { if (row.Parent is Panel p) p.Children.Remove(row); }
            void Ok()
            {
                var v = tb.Text.Trim();
                if (v.Length == 0) return;
                Close();
                ok(v);
            }
            okB.Click += (s, e) => Ok();
            cancel.Click += (s, e) => { Close(); cancelled?.Invoke(); };
            tb.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter) { e.Handled = true; Ok(); }
                else if (e.Key == Key.Escape) { e.Handled = true; Close(); cancelled?.Invoke(); }
            };
            tb.Loaded += (s, e) => { tb.Focus(); tb.SelectAll(); };
            return row;
        }

        // ---------------------------------------------------------------- next-step suggestions

        /// <summary>Adds next-step buttons under the last reply (at most 4, duplicates ignored).</summary>
        public void AddSuggestions(IEnumerable<string> items) => Ui(() =>
        {
            if (!_settings.Suggestions || items == null) return; // the controller drops stale ones
            var existing = _suggestions.Children.OfType<Button>().Select(b => b.Tag as string).ToList();
            foreach (var raw in items)
            {
                var text = (raw ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
                if (text.Length == 0 || text.Length > 200) continue;
                if (existing.Any(x => string.Equals(x, text, StringComparison.OrdinalIgnoreCase))) continue;
                if (existing.Count >= 4) break;
                existing.Add(text);
                var label = new TextBlock { Text = "→ " + text, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap, MaxWidth = SuggestionMaxWidth, FontSize = 12 };
                Theme.Ref(label, TextBlock.ForegroundProperty, Theme.Fg);
                var b = new Button { Content = label, Tag = text, ToolTip = "Bấm để gửi: " + text + "\nChuột phải: đưa vào ô nhập để sửa trước khi gửi", Padding = new Thickness(8, 1, 8, 2), Margin = new Thickness(0, 0, 4, 0), BorderThickness = new Thickness(1), Cursor = Cursors.Hand };
                Theme.Ref(b, BackgroundProperty, Theme.ChipBg);
                Theme.Ref(b, BorderBrushProperty, Theme.Border);
                b.Click += (s, e) =>
                {
                    if (_busy) return;
                    _input.Text = text;
                    SubmitInput();
                };
                b.MouseRightButtonUp += (s, e) => { e.Handled = true; ClearSuggestionsCore(); SetInputText(text); };
                _suggestions.Children.Add(b);
            }
            _suggestions.Visibility = _suggestions.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        });

        public void ClearSuggestions() => Ui(ClearSuggestionsCore);

        private void ClearSuggestionsCore()
        {
            _suggestions.Children.Clear();
            _suggestions.Visibility = Visibility.Collapsed;
        }

        // ---------------------------------------------------------------- read-only ("Chỉ xem")

        public void SetReadOnly(bool on) => Ui(() =>
        {
            _suppressReadOnlyEvent = true;
            try { _readOnlyBtn.IsChecked = on; }
            finally { _suppressReadOnlyEvent = false; }
            PaintReadOnly();
        });

        private void PaintReadOnly()
        {
            bool on = _readOnlyBtn.IsChecked == true;
            _readOnlyBtn.Content = on ? "🔒 Chỉ xem" : "🔓"; // FB-2: lúc sửa được chỉ còn biểu tượng; Chỉ xem vẫn hiện chữ cho dễ thấy
            _readOnlyBtn.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
            _readOnlyBtn.ToolTip = on
                ? "Đang bật Chỉ xem: CAD chỉ đọc, đo, hỏi đáp — không sửa bản vẽ này. Bấm để cho phép sửa."
                : "🔓 Sửa được — bấm để bật Chỉ xem: CAD chỉ được đọc, đo, hỏi đáp, không sửa bản vẽ này";
            if (on)
            {
                Theme.Ref(_readOnlyBtn, ForegroundProperty, Theme.ErrorFg);
                Theme.Ref(_readOnlyBtn, BackgroundProperty, Theme.InputBg); // the default light chrome made the dark-theme red unreadable
                Theme.Ref(_readOnlyBtn, BorderBrushProperty, Theme.ErrorFg);
            }
            else
            {
                _readOnlyBtn.ClearValue(ForegroundProperty);
                _readOnlyBtn.ClearValue(BackgroundProperty);
                _readOnlyBtn.ClearValue(BorderBrushProperty);
            }
        }

        // ---------------------------------------------------------------- project notes

        private Border BuildNotesPanel()
        {
            var p = new StackPanel { Margin = new Thickness(8) };
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var close = SmallButton("Đóng", "Đóng (không lưu)");
            close.Margin = new Thickness(0);
            var save = SmallButton("Lưu", "Lưu ghi chú — gửi kèm từ tin nhắn tiếp theo");
            DockPanel.SetDock(close, Dock.Right);
            DockPanel.SetDock(save, Dock.Right);
            head.Children.Add(close);
            head.Children.Add(save);
            var title = new TextBlock { Text = "Ghi chú gửi kèm mọi tin nhắn", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            Theme.Ref(title, TextBlock.ForegroundProperty, Theme.Fg);
            head.Children.Add(title);
            p.Children.Add(head);
            var hint = MutedText("Ví dụ: cao độ ±0.000 = +3.200; tường bao 220, tường ngăn 110; khung tên công ty X ở layout A3.");
            hint.FontSize = 11;
            hint.TextWrapping = TextWrapping.Wrap;
            p.Children.Add(hint);
            TextBox Box()
            {
                var tb = InputBox();
                tb.AcceptsReturn = true;
                tb.TextWrapping = TextWrapping.Wrap;
                tb.Height = 72;
                tb.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                tb.MaxLength = ProjectNotes.MaxChars;
                tb.Margin = new Thickness(0, 2, 0, 4);
                return tb;
            }
            _notesFolderLabel = MutedText("");
            _notesFolderLabel.FontSize = 11;
            _notesFolderLabel.TextWrapping = TextWrapping.Wrap;
            _notesFolderLabel.Margin = new Thickness(0, 6, 0, 0);
            p.Children.Add(_notesFolderLabel);
            _notesFolder = Box();
            p.Children.Add(_notesFolder);
            var dl = MutedText("Riêng bản vẽ này");
            dl.FontSize = 11;
            p.Children.Add(dl);
            _notesDrawing = Box();
            p.Children.Add(_notesDrawing);
            var border = new Border { Child = p, BorderThickness = new Thickness(1), CornerRadius = Theme.Corner, Margin = new Thickness(6, 0, 6, 4), Visibility = Visibility.Collapsed };
            Theme.Ref(border, Border.BackgroundProperty, Theme.CardBg);
            Theme.Ref(border, Border.BorderBrushProperty, Theme.Border);
            close.Click += (s, e) => border.Visibility = Visibility.Collapsed;
            save.Click += (s, e) =>
            {
                border.Visibility = Visibility.Collapsed;
                NotesSaved?.Invoke(_notesFolder.IsEnabled ? _notesFolder.Text : null, _notesDrawing.Text);
            };
            return border;
        }

        /// <summary>Drawing switched: the notes editor and the layer picker / chosen layers belong to the old one.</summary>
        public void CloseDrawingPanels() => Ui(() =>
        {
            _notesPanel.Visibility = Visibility.Collapsed;
            _layerPanel.Visibility = Visibility.Collapsed;
            _layerRows = new List<LayerRow>();
            ClearLayerScope();
            RefreshChips();
        });

        /// <summary>Opens the notes editor. folderFile = null when the drawing was never saved.</summary>
        public void ShowNotes(string folderText, string drawingText, string folderFile) => Ui(() =>
        {
            if (_notesPanel.Visibility == Visibility.Visible) { _notesPanel.Visibility = Visibility.Collapsed; return; }
            _notesFolder.Text = folderText ?? "";
            _notesDrawing.Text = drawingText ?? "";
            _notesFolder.IsEnabled = folderFile != null;
            _notesFolderLabel.Text = folderFile != null
                ? "Dự án — dùng chung cho mọi bản vẽ trong thư mục (file " + System.IO.Path.GetFileName(folderFile) + " cạnh bản vẽ)"
                : "Dự án — lưu bản vẽ trước để có ghi chú chung cho cả thư mục";
            _notesPanel.Visibility = Visibility.Visible;
            (folderFile != null ? _notesFolder : _notesDrawing).Focus();
        });

        public void SetNotesIndicator(bool any) => Ui(() =>
        {
            MarkIcon(_notesBtn, any ? "đang có ghi chú" : null,
                "Ghi chú dự án — gửi kèm mọi tin nhắn (cao độ, chiều dày tường, khung tên…)");
        });

        // ---------------------------------------------------------------- macros

        public void SetMacros(List<Macro> macros) => Ui(() =>
        {
            _macros = macros ?? new List<Macro>();
            MarkIcon(_macrosBtn, _macros.Count > 0 ? $"đã lưu {_macros.Count}" : null,
                "Macro — chạy lại các lượt vẽ đã lưu, không cần CAD (không tốn token)");
            RefreshMacrosPanel();
        });

        private void RefreshMacrosPanel()
        {
            _macroRows.Children.Clear();
            if (_macros.Count == 0)
            {
                var t = MutedText("Chưa có macro. Sau một lượt vẽ ưng ý, bấm \"Lưu macro\" dưới câu trả lời của CAD.");
                t.TextWrapping = TextWrapping.Wrap;
                _macroRows.Children.Add(t);
                return;
            }
            foreach (var m in _macros)
            {
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
                var name = m.Name;
                var run = SmallButton("▶ Chạy", "Vẽ lại đúng như lúc lưu (cùng tọa độ)");
                run.Tag = "run";
                run.IsEnabled = !_busy;
                run.Click += (s, e) => { _macrosPopup.IsOpen = false; MacroRunRequested?.Invoke(name, false); };
                var at = SmallButton("📍 Tại điểm", m.BasePoint != null ? "Chọn điểm chèn trên bản vẽ: macro được dời tới đó" : "Macro này không có điểm gốc (không tạo đối tượng mới)");
                at.Tag = m.BasePoint != null ? "run" : null; // SetBusy must not enable it for macros without a base point
                at.IsEnabled = !_busy && m.BasePoint != null;
                at.Click += (s, e) => { _macrosPopup.IsOpen = false; MacroRunRequested?.Invoke(name, true); };
                var del = SmallButton("Xóa", "Xóa macro");
                del.Margin = new Thickness(0);
                del.Click += (s, e) => MacroDeleteRequested?.Invoke(name);
                buttons.Children.Add(run);
                buttons.Children.Add(at);
                buttons.Children.Add(del);
                DockPanel.SetDock(buttons, Dock.Right);
                row.Children.Add(buttons);
                var info = new StackPanel();
                var title = new TextBlock { Text = m.Name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
                Theme.Ref(title, TextBlock.ForegroundProperty, Theme.Fg);
                info.Children.Add(title);
                var d = MutedText(MacroLogic.Describe(m) + " · " + m.Created.ToString("dd/MM/yyyy"));
                d.FontSize = 11;
                d.ToolTip = string.IsNullOrEmpty(m.Description) ? null : m.Description;
                info.Children.Add(d);
                row.Children.Add(info);
                _macroRows.Children.Add(row);
            }
        }

        // ---------------------------------------------------------------- version history

        public void SetVersions(List<VersionInfo> versions) => Ui(() =>
        {
            _versions = versions ?? new List<VersionInfo>();
            MarkIcon(_versionsBtn, _versions.Count > 0 ? $"có {_versions.Count} bản" : null,
                "Phiên bản — bản sao bản vẽ trước khi chat sửa (30 phút/lần, giữ 10 bản): mở ra xem, Đóng để về bản hiện tại");
            RefreshVersionsPanel();
        });

        private void RefreshVersionsPanel()
        {
            _versionRows.Children.Clear();
            if (_versions.Count == 0)
            {
                var t = MutedText("Chưa có phiên bản nào. Lần đầu chat sửa bản vẽ này, plugin sẽ lưu một bản sao trước khi sửa.");
                t.TextWrapping = TextWrapping.Wrap;
                _versionRows.Children.Add(t);
                return;
            }
            foreach (var v in _versions)
            {
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                var id = v.Id;
                var open = SmallButton("Xem", "Mở bản sao này trong một tab chỉ xem; bản vẽ hiện tại không bị đụng tới");
                open.Margin = new Thickness(0);
                open.VerticalAlignment = VerticalAlignment.Top;
                open.Click += (s, e) => { _versionsPopup.IsOpen = false; VersionOpenRequested?.Invoke(id); };
                DockPanel.SetDock(open, Dock.Right);
                row.Children.Add(open);
                var info = new StackPanel();
                var title = new TextBlock { Text = v.Time.ToString("HH:mm  dd/MM/yyyy"), FontWeight = FontWeights.SemiBold };
                Theme.Ref(title, TextBlock.ForegroundProperty, Theme.Fg);
                info.Children.Add(title);
                var label = MutedText("Trước lượt: " + (string.IsNullOrEmpty(v.Label) ? "(không rõ)" : v.Label) + (v.Bytes > 0 ? $" · {v.Bytes / 1048576.0:0.0} MB" : ""));
                label.FontSize = 11;
                label.TextWrapping = TextWrapping.Wrap;
                info.Children.Add(label);
                row.Children.Add(info);
                _versionRows.Children.Add(row);
            }
        }

        /// <summary>An old version is the active drawing: show the banner and block sending.</summary>
        public void ShowVersionBanner(string text) => Ui(() =>
        {
            _viewingVersion = true;
            _versionBannerText.Text = "👁 " + text;
            _versionBanner.Visibility = Visibility.Visible;
            _send.IsEnabled = false;
            foreach (var b in _openConfirmButtons) b.IsEnabled = false; // plan / confirm cards wait for the real drawing
        });

        public void HideVersionBanner() => Ui(() =>
        {
            _viewingVersion = false;
            _versionBanner.Visibility = Visibility.Collapsed;
            _send.IsEnabled = true;
            foreach (var b in _openConfirmButtons) b.IsEnabled = true;
        });
    }
}
