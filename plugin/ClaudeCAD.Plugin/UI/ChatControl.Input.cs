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
    // ChatControl, part: The input box: keys (Enter / Esc / history), paste, sending, slash templates and @ names popups.
    public sealed partial class ChatControl
    {
        // ================================================================= input

        public void FocusInput() => Ui(() => _input.Focus());

        public void InsertAtCaret(string text) => Ui(() =>
        {
            int i = _input.CaretIndex;
            string before = i > 0 && !char.IsWhiteSpace(_input.Text[i - 1]) ? " " : "";
            _input.Text = _input.Text.Insert(i, before + text);
            _input.CaretIndex = i + before.Length + text.Length;
            _input.Focus();
        });

        public bool InputEmpty => string.IsNullOrWhiteSpace(_input.Text) && _files.Count == 0 && _images.Count == 0;

        public void SetInputText(string text) => Ui(() =>
        {
            _input.Text = text ?? "";
            _input.CaretIndex = _input.Text.Length;
            _input.Focus();
        });

        private void OnInputKeyDown(object sender, KeyEventArgs e)
        {
            if (_mentionPopup.IsOpen)
            {
                switch (e.Key)
                {
                    case Key.Down: _mentionList.SelectedIndex = Math.Min(_mentionList.Items.Count - 1, _mentionList.SelectedIndex + 1); _mentionList.ScrollIntoView(_mentionList.SelectedItem); e.Handled = true; return;
                    case Key.Up: _mentionList.SelectedIndex = Math.Max(0, _mentionList.SelectedIndex - 1); _mentionList.ScrollIntoView(_mentionList.SelectedItem); e.Handled = true; return;
                    case Key.Enter:
                    case Key.Tab: AcceptMention(); e.Handled = true; return;
                    case Key.Escape: _mentionPopup.IsOpen = false; e.Handled = true; return;
                }
            }
            if (_slashPopup.IsOpen)
            {
                switch (e.Key)
                {
                    case Key.Down: _slashList.SelectedIndex = Math.Min(_slashList.Items.Count - 1, _slashList.SelectedIndex + 1); e.Handled = true; return;
                    case Key.Up: _slashList.SelectedIndex = Math.Max(0, _slashList.SelectedIndex - 1); e.Handled = true; return;
                    case Key.Enter:
                    case Key.Tab: AcceptTemplate(); e.Handled = true; return;
                    case Key.Escape: _slashPopup.IsOpen = false; e.Handled = true; return;
                }
            }
            if (e.Key == Key.Escape && _busy)
            {
                // AutoCAD habit: Esc cancels what is running. Only while the caret is in the palette —
                // Esc in the drawing stays AutoCAD's own.
                e.Handled = true;
                StopRequested?.Invoke();
                return;
            }
            if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0)
            {
                e.Handled = true;
                SubmitInput();
                return;
            }
            if (e.Key == Key.Up && Keyboard.Modifiers == ModifierKeys.None && _input.GetLineIndexFromCharacterIndex(_input.CaretIndex) <= 0)
            {
                var prev = _history.Previous(_input.Text);
                if (prev != null) { _input.Text = prev; _input.CaretIndex = prev.Length; e.Handled = true; }
                return;
            }
            if (e.Key == Key.Down && Keyboard.Modifiers == ModifierKeys.None && _input.GetLineIndexFromCharacterIndex(_input.CaretIndex) >= _input.LineCount - 1)
            {
                var next = _history.Next();
                if (next != null) { _input.Text = next; _input.CaretIndex = next.Length; e.Handled = true; }
                return;
            }
            if (e.Key == Key.V && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
            {
                bool image;
                try
                {
                    // file(s) copied in File Explorer: documents are attached (images dropped here are left to the normal paste)
                    if (Clipboard.ContainsFileDropList())
                    {
                        var paths = Clipboard.GetFileDropList().Cast<string>().ToList();
                        if (paths.Any(x => FileAttachments.IsDocumentFile(x) || ImageAttachment.IsImageFile(x)))
                        {
                            e.Handled = true;
                            AddDroppedFiles(paths);
                            return;
                        }
                    }
                    // Excel/Word also put a bitmap of the cells on the clipboard: text wins
                    image = !Clipboard.ContainsText() && Clipboard.ContainsImage();
                }
                catch { return; } // clipboard busy (clipboard manager, remote desktop): let the normal text paste happen
                if (!image) return;
                try
                {
                    e.Handled = true;
                    var img = Clipboard.GetImage();
                    // screenshots often come as Bgra32 with alpha = 0: drop the alpha channel
                    AddImage(ImageAttachment.FromBitmap(new System.Windows.Media.Imaging.FormatConvertedBitmap(img, PixelFormats.Bgr32, null, 0)));
                }
                catch (Exception ex)
                {
                    e.Handled = true;
                    AddNote("Không dán được ảnh: " + ErrorText.Reason(ex), true);
                }
            }
        }

        /// <summary>Excel paste → Markdown table (feature 7).</summary>
        private void OnPasting(object sender, DataObjectPastingEventArgs e)
        {
            if (!e.SourceDataObject.GetDataPresent(DataFormats.UnicodeText, true)) return;
            var text = e.SourceDataObject.GetData(DataFormats.UnicodeText, true) as string;
            var table = ClipboardText.TsvToMarkdownTable(text, out var rows, out var cols);
            if (table == null) return;
            e.CancelCommand();
            InsertAtCaret("\n" + table + "\n");
            _toolStatus.Text = $"Đã dán bảng {rows} hàng × {cols} cột (dạng bảng Markdown).";
        }

        private void SubmitInput()
        {
            // While Claude is working the message is not lost and not blocked: the controller queues it
            // and sends it when the turn ends (the row above the input shows it, with "Bỏ").
            if (_viewingVersion) { _toolStatus.Text = "Đang xem phiên bản cũ (chỉ xem) — bấm \"Đóng — về bản hiện tại\" rồi chat."; return; }
            _slashPopup.IsOpen = false;
            var text = _input.Text.Trim();
            if (text.Length == 0 && _images.Count == 0 && _files.Count == 0) return;
            if (text.Length == 0) text = _images.Count == 0 ? "Đọc file đính kèm và cho tớ biết nội dung chính." : "Vẽ theo ảnh đính kèm.";
            FileAttachments.AssignModes(_files);
            var msg = new ComposedMessage
            {
                Text = text,
                Images = _images.ToList(),
                Files = _files.ToList(),
                IncludeSelection = _selection != null && _selection.Count > 0 && _selectionIncluded,
                ExcludedLayers = _excludedLayers.ToList(),
                Layers = _layerScope.ToList(),
                LayerCounts = new Dictionary<string, int>(_layerScopeCounts),
            };
            _input.Clear();
            _images.Clear();
            _files.Clear();
            ClearLayerScope();
            _layerPanel.Visibility = Visibility.Collapsed;
            ClearSuggestionsCore();
            _mentionPopup.IsOpen = false;
            _settings.AddHistory(text);
            _history = new InputHistoryCursor(_settings.History);
            RefreshChips();
            SendRequested?.Invoke(msg);
        }

        // ================================================================= slash templates

        private void UpdateSlashPopup()
        {
            var t = _input.Text;
            if (!t.StartsWith("/") || t.Contains(" ") || t.Contains("\n") || _templates.Count == 0)
            {
                _slashPopup.IsOpen = false;
                return;
            }
            var matches = QuickTemplates.Filter(_templates, t);
            _slashList.Items.Clear();
            foreach (var m in matches.Take(30))
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Tag = m };
                row.Children.Add(new TextBlock { Text = "/" + m.Name, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 8, 0) });
                var title = MutedText(m.Title);
                row.Children.Add(title);
                _slashList.Items.Add(new ListBoxItem { Content = row, Tag = m });
            }
            if (_slashList.Items.Count == 0) { _slashPopup.IsOpen = false; return; }
            _slashList.SelectedIndex = 0;
            _slashPopup.IsOpen = true;
        }

        private void AcceptTemplate()
        {
            if (!(_slashList.SelectedItem is ListBoxItem item) || !(item.Tag is QuickTemplate t)) return;
            _slashPopup.IsOpen = false;
            var text = QuickTemplates.Expand(t.Text, out var start, out var len);
            _input.Text = text;
            _input.Focus();
            if (start >= 0) _input.Select(start, len);
            else _input.CaretIndex = text.Length;
        }

        // ---------------------------------------------------------------- @ names

        private void UpdateMentionPopup()
        {
            if (!Mentions.TryGetToken(_input.Text, _input.CaretIndex, out var start, out var q))
            {
                _mentionPopup.IsOpen = false;
                _mentionCache = null;
                return;
            }
            if (_mentionCache == null || start != _mentionStart)
            {
                try { _mentionCache = MentionSource?.Invoke() ?? new List<MentionItem>(); }
                catch (Exception ex) { Logger.Warn("@ names unavailable: " + ex.Message); _mentionCache = new List<MentionItem>(); }
            }
            _mentionStart = start;
            _mentionList.Items.Clear();
            foreach (var m in Mentions.Filter(_mentionCache, q))
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(new TextBlock { Text = m.Name, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 8, 0) });
                row.Children.Add(MutedText(m.KindLabel));
                _mentionList.Items.Add(new ListBoxItem { Content = row, Tag = m });
            }
            if (_mentionList.Items.Count == 0) { _mentionPopup.IsOpen = false; return; }
            _mentionList.SelectedIndex = 0;
            _mentionPopup.IsOpen = true;
        }

        private void AcceptMention()
        {
            if (!(_mentionList.SelectedItem is ListBoxItem item) || !(item.Tag is MentionItem m)) return;
            _mentionPopup.IsOpen = false;
            if (!Mentions.TryGetToken(_input.Text, _input.CaretIndex, out var start, out _)) return;
            var text = Mentions.Insert(_input.Text, start, _input.CaretIndex, m.Name, out var caret);
            _mentionCache = null;
            _input.Text = text;
            _input.CaretIndex = Math.Min(caret, text.Length);
            _input.Focus();
        }
    }
}
