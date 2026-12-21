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
    // ChatControl, part: Attachments: selection chip, images (browse, drop, paste, view capture), the layer picker and layer scope.
    public sealed partial class ChatControl
    {
        // ================================================================= attachments (features 1, 6)

        public void SetSelectionChip(PickedSelection sel, bool explicitPick) => Ui(() =>
        {
            _selection = sel != null && sel.Count > 0 ? sel : null;
            if (explicitPick || _selection == null) _selectionIncluded = true;
            _excludedLayers.Clear();
            RefreshChips();
        });

        private void BrowseImage()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Chọn ảnh phác thảo / ảnh scan",
                Filter = "Ảnh (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff",
                Multiselect = true,
            };
            if (dlg.ShowDialog() != true) return;
            foreach (var f in dlg.FileNames)
            {
                try { AddImage(ImageAttachment.FromFile(f)); }
                catch (Exception ex) { AddNote($"Không đọc được ảnh {System.IO.Path.GetFileName(f)}: {ex.Message}", true); }
            }
        }

        private void BrowseFile()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Chọn file gửi cho CAD (Word, Excel, PDF có chữ, txt)",
                Filter = "Tài liệu (*.docx;*.xlsx;*.pdf;*.csv;*.txt;*.md)|*.docx;*.xlsx;*.pdf;*.csv;*.txt;*.md|Mọi file (*.*)|*.*",
                Multiselect = true,
            };
            if (dlg.ShowDialog() != true) return;
            AddDroppedFiles(dlg.FileNames);
        }

        private void OnDrop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            AddDroppedFiles((string[])e.Data.GetData(DataFormats.FileDrop));
        }

        /// <summary>Đính kèm file theo đường dẫn (như kéo thả); dùng cho test và lệnh tự kiểm.</summary>
        public void AttachFiles(IEnumerable<string> paths) => AddDroppedFiles(paths);

        /// <summary>Ảnh → như trước; Word / Excel / PDF / chữ → đính kèm file; loại khác báo lý do thay vì bỏ qua im lặng.</summary>
        private void AddDroppedFiles(IEnumerable<string> paths)
        {
            var docs = new List<string>();
            foreach (var f in paths)
            {
                if (ImageAttachment.IsImageFile(f))
                {
                    try { AddImage(ImageAttachment.FromFile(f)); }
                    catch (Exception ex) { AddNote($"Không đọc được ảnh {System.IO.Path.GetFileName(f)}: {ex.Message}", true); }
                }
                else if (System.IO.Directory.Exists(f)) AddNote("Không đính kèm được thư mục. Chọn từng file, hoặc dùng nút 📁 nếu có.", true);
                else docs.Add(f);
            }
            if (docs.Count == 0) return;
            // reading a PDF / big workbook can take a moment: off the AutoCAD UI thread
            System.Threading.Tasks.Task.Run(() =>
            {
                foreach (var path in docs)
                {
                    string reject;
                    AttachedFile af = FileAttachments.Inspect(path, out reject);
                    string shown = System.IO.Path.GetFileName(path);
                    Ui(() => AddFileResult(path, shown, af, reject));
                }
            });
        }

        private void AddFileResult(string path, string shown, AttachedFile af, string reject)
        {
            if (af == null) { AddNote($"Không gửi được {shown}: {reject}", true); return; }
            string full = af.Path;
            if (_files.Any(x => string.Equals(x.Path, full, StringComparison.OrdinalIgnoreCase))) { AddNote($"{shown} đã đính kèm rồi.", true); return; }
            long imageChars = _images.Sum(i => (long)i.Base64.Length);
            string why = FileAttachments.CheckMessage(_files.Count, _files.Sum(x => x.Bytes), imageChars, af.Bytes);
            if (why != null) { AddNote(why, true); return; }
            // same name from another folder: keep both, tell them apart for Claude
            af.Name = FileAttachments.UniqueName(af.Name, n => _files.Any(x => string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase)));
            _files.Add(af);
            RefreshChips();
            var near = FileAttachments.MessageNote(_files.Count, _files.Sum(x => x.Bytes), imageChars);
            if (near != null) _toolStatus.Text = near;
        }

        /// <summary>Ảnh đã có trong đoạn chat này (tin trước + ảnh Tự kiểm / Thư mục làm việc); do bộ điều khiển báo.</summary>
        private int _chatImages;

        public void SetChatImageCount(int n) => Ui(() => { _chatImages = Math.Max(0, n); });

        private void AddImage(ImageAttachment img)
        {
            // per message (10 images, 45 MB), then the whole chat (warn 60, block 90; limits in ImageLimits)
            long chars = _images.Sum(i => (long)i.Base64.Length);
            long shared = chars + ImageLimits.Base64Chars(_files.Sum(x => x.Bytes)); // files share the 45 MB of the message
            string why = ImageLimits.CheckMessage(_images.Count, shared, img.Base64.Length);
            if (why != null) { AddNote(why, true); return; }
            int total = _chatImages + _images.Count;
            why = ImageLimits.CheckChat(total, 1);
            if (why != null) { AddCompactCard(why); return; } // blocked: offer "Nén ngay" with the reason
            _images.Add(img);
            RefreshChips();
            total++;
            if (ImageLimits.ChatLevel(total) != ImageLimits.ChatLevel(total - 1)) AddCompactCard(ImageLimits.ChatWarning(total));
            var near = ImageLimits.MessageNote(_images.Count, shared + img.Base64.Length);
            if (near != null) _toolStatus.Text = near;
        }

        private void RefreshChips()
        {
            _chips.Children.Clear();
            if (_selection != null)
            {
                var layers = _selection.Layers;
                int kept = LayerSelection.Filter(_selection.Handles, _selection.HandleLayers, _excludedLayers).Count;
                string onLayers = layers.Count > 0 ? $" trên {layers.Count} layer" : "";
                var label = _selectionIncluded
                    ? (kept == _selection.Count
                        ? $"Kèm {_selection.Count} đối tượng đang chọn{onLayers} ({_selection.Summary})"
                        : $"Kèm {kept}/{_selection.Count} đối tượng đang chọn (bỏ {_excludedLayers.Count} layer)")
                    : $"Không kèm {_selection.Count} đối tượng đang chọn";
                _chips.Children.Add(Chip(label, () => { _selectionIncluded = !_selectionIncluded; RefreshChips(); },
                    _selectionIncluded ? "✕" : "+", () => ZoomRequested?.Invoke(_selection.Handles)));
                if (_selectionIncluded && layers.Count > 0) _chips.Children.Add(SelectionLayerRow(layers));
            }
            if (_layerScope.Count > 0)
            {
                int total = _layerScope.Sum(l => _layerScopeCounts.TryGetValue(l, out var n) ? n : 0);
                var label = $"Layer: {LayerSelection.Label(_layerScope)} · {total} đối tượng";
                _chips.Children.Add(Chip(label, () => { ClearLayerScope(); RefreshChips(); }, "✕", () => OpenLayerPanel()));
            }
            AddFolderChip();
            AddRuleChip();
            foreach (var img in _images.ToList())
            {
                // many images: thumbnail + ✕ only (size in the tooltip), so ten of them wrap in two rows instead of five
                bool many = _images.Count > 3;
                var chip = Chip(many ? "" : $"Ảnh {img.Width}×{img.Height}", () => { _images.Remove(img); RefreshChips(); }, "✕", null, img.Thumbnail,
                    many ? $"Ảnh {img.Width}×{img.Height}" : null);
                _chips.Children.Add(chip);
            }
            FileAttachments.AssignModes(_files);
            foreach (var f in _files.ToList())
            {
                var file = f;
                var chip = Chip(file.ChipLabel, () => { _files.Remove(file); RefreshChips(); }, "✕", null, null,
                    file.Mode == AttachedMode.Inline
                        ? $"{file.Name} — nội dung được gửi kèm tin nhắn"
                        : $"{file.Name} — file dài: CAD sẽ đọc từng phần khi cần");
                _chips.Children.Add(chip);
            }
            _chips.Visibility = _chips.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>One small toggle per layer of the selection (tick = its objects are sent) + "Cả layer".</summary>
        private UIElement SelectionLayerRow(Dictionary<string, int> layers)
        {
            var row = new WrapPanel { Margin = new Thickness(6, 0, 0, 4) };
            var head = MutedText("Layer: ");
            head.FontSize = 11;
            row.Children.Add(head);
            foreach (var kv in layers.Take(12))
            {
                var name = kv.Key;
                bool on = !_excludedLayers.Contains(name);
                var b = new ToggleButton
                {
                    Content = $"{(on ? "☑" : "☐")} {name} {kv.Value}",
                    IsChecked = on,
                    FontSize = 11,
                    Padding = new Thickness(6, 0, 6, 1),
                    Margin = new Thickness(0, 0, 4, 2),
                    ToolTip = on ? $"Bỏ tick: không gửi {kv.Value} đối tượng trên {name}" : $"Tick: gửi kèm {kv.Value} đối tượng trên {name}",
                    Cursor = Cursors.Hand,
                };
                b.Click += (s, e) =>
                {
                    if (_excludedLayers.Contains(name)) _excludedLayers.Remove(name); else _excludedLayers.Add(name);
                    if (_excludedLayers.Count >= layers.Count) _excludedLayers.Remove(name); // keep at least one layer
                    RefreshChips();
                };
                row.Children.Add(b);
            }
            if (layers.Count > 12)
            {
                var more = MutedText($"… +{layers.Count - 12} layer");
                more.FontSize = 11;
                row.Children.Add(more);
            }
            var whole = SmallButton("→ Cả layer", "Dùng toàn bộ các layer đã tick (mọi đối tượng trên chúng), không chỉ phần đang chọn");
            whole.Click += (s, e) =>
            {
                SetLayerScope(layers.Keys.Where(l => !_excludedLayers.Contains(l)).ToList(), null);
                _selectionIncluded = false;
                RefreshChips();
            };
            row.Children.Add(whole);
            return row;
        }

        // ---------------------------------------------------------------- layer picker

        private Border BuildLayerPanel()
        {
            var p = new StackPanel { Margin = new Thickness(8) };
            // title on its own line (it was cut off when it shared the line with the buttons)
            var title = new TextBlock { Text = "Chọn layer để chat chỉnh sửa", FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) };
            Theme.Ref(title, TextBlock.ForegroundProperty, Theme.Fg);
            p.Children.Add(title);
            var head = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            var apply = SmallButton("Dùng layer đã chọn", "Gửi kèm các layer đã tick với tin nhắn tiếp theo");
            var none = SmallButton("Bỏ chọn", "Bỏ tick tất cả");
            var close = SmallButton("Đóng", "Đóng danh sách layer");
            foreach (var b in new[] { apply, none, close }) head.Children.Add(b);
            p.Children.Add(head);
            _layerSearch = InputBox();
            _layerSearch.Margin = new Thickness(0, 2, 0, 4);
            _layerSearch.ToolTip = "Lọc theo tên layer (gõ vài chữ, ví dụ: wall, A-D)";
            _layerSearch.TextChanged += (s, e) => RenderLayerRows();
            p.Children.Add(_layerSearch);
            _layerPanelInfo = MutedText("");
            _layerPanelInfo.FontSize = 11;
            _layerPanelInfo.TextWrapping = TextWrapping.Wrap;
            p.Children.Add(_layerPanelInfo);
            _layerList = new StackPanel();
            p.Children.Add(new ScrollViewer { Content = _layerList, MaxHeight = 260, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 4, 0, 0) });
            var border = new Border { Child = p, BorderThickness = new Thickness(1), CornerRadius = Theme.Corner, Margin = new Thickness(6, 0, 6, 4), Visibility = Visibility.Collapsed };
            Theme.Ref(border, Border.BackgroundProperty, Theme.CardBg);
            Theme.Ref(border, Border.BorderBrushProperty, Theme.Border);
            close.Click += (s, e) => border.Visibility = Visibility.Collapsed;
            none.Click += (s, e) => { _layerPicked.Clear(); RenderLayerRows(); };
            apply.Click += (s, e) =>
            {
                border.Visibility = Visibility.Collapsed;
                SetLayerScope(_layerRows.Where(r => _layerPicked.Contains(r.Name)).Select(r => r.Name).ToList(), _layerRows);
                RefreshChips();
                _input.Focus();
                if (_layerScope.Count > 0) _toolStatus.Text = $"Đã chọn {_layerScope.Count} layer — gõ yêu cầu, ví dụ \"đổi màu sang đỏ\" hoặc \"tăng chiều cao chữ lên 300\".";
            };
            return border;
        }

        private void ToggleLayerPanel()
        {
            if (_layerPanel.Visibility == Visibility.Visible) { _layerPanel.Visibility = Visibility.Collapsed; return; }
            OpenLayerPanel();
        }

        /// <summary>Opens the layer picker (also used by the UI tests).</summary>
        public void ShowLayerPicker() => Ui(OpenLayerPanel);

        private void OpenLayerPanel()
        {
            try { _layerRows = LayerSource?.Invoke() ?? new List<LayerRow>(); }
            catch (Exception ex) { Logger.Warn("layer list unavailable: " + ex.Message); _layerRows = new List<LayerRow>(); }
            _layerPicked.Clear();
            foreach (var l in _layerScope) _layerPicked.Add(l);
            _layerSearch.Text = "";
            RenderLayerRows();
            _layerPanel.Visibility = Visibility.Visible;
            _layerSearch.Focus();
        }

        private void RenderLayerRows()
        {
            _layerList.Children.Clear();
            var rows = LayerSelection.Search(_layerRows, _layerSearch.Text);
            int pickedObjects = _layerRows.Where(r => _layerPicked.Contains(r.Name)).Sum(r => r.Count);
            _layerPanelInfo.Text = _layerRows.Count == 0
                ? "Không đọc được layer của bản vẽ đang mở."
                : $"{_layerRows.Count} layer · đã tick {_layerPicked.Count} layer ({pickedObjects} đối tượng). Đang hiện {rows.Count}.";
            foreach (var r in rows.Take(300))
            {
                var name = r.Name;
                var line = new DockPanel { Margin = new Thickness(0, 0, 0, 1) };
                var count = MutedText(r.Count + (string.IsNullOrEmpty(r.State) ? "" : " · " + r.State));
                count.FontSize = 11;
                DockPanel.SetDock(count, Dock.Right);
                line.Children.Add(count);
                var swatch = new Border
                {
                    Width = 10, Height = 10, Margin = new Thickness(0, 0, 6, 0), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center,
                    Background = new SolidColorBrush(Color.FromRgb((byte)(r.Rgb >> 16), (byte)(r.Rgb >> 8), (byte)r.Rgb)),
                };
                Theme.Ref(swatch, Border.BorderBrushProperty, Theme.Border);
                var label = new TextBlock { Text = name, FontWeight = r.Current ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis };
                Theme.Ref(label, TextBlock.ForegroundProperty, r.Count == 0 ? Theme.MutedFg : Theme.Fg);
                var content = new StackPanel { Orientation = Orientation.Horizontal };
                content.Children.Add(swatch);
                content.Children.Add(label);
                var check = new CheckBox { Content = content, ToolTip = "Chọn layer này để gửi kèm tin nhắn (CAD chỉ sửa trong phạm vi layer đã chọn)", IsChecked = _layerPicked.Contains(name), VerticalAlignment = VerticalAlignment.Center };
                check.Checked += (s, e) => { _layerPicked.Add(name); UpdateLayerInfo(); };
                check.Unchecked += (s, e) => { _layerPicked.Remove(name); UpdateLayerInfo(); };
                line.Children.Add(check);
                _layerList.Children.Add(line);
            }
            if (rows.Count > 300)
            {
                var more = MutedText($"… còn {rows.Count - 300} layer — gõ để lọc.");
                more.FontSize = 11;
                _layerList.Children.Add(more);
            }
        }

        private void UpdateLayerInfo()
        {
            int pickedObjects = _layerRows.Where(r => _layerPicked.Contains(r.Name)).Sum(r => r.Count);
            _layerPanelInfo.Text = $"{_layerRows.Count} layer · đã tick {_layerPicked.Count} layer ({pickedObjects} đối tượng).";
        }

        /// <summary>Layers sent with the next message; counts from the picker rows (or the selection when converting).</summary>
        private void SetLayerScope(List<string> names, List<LayerRow> rows)
        {
            _layerScope.Clear();
            _layerScopeCounts.Clear();
            if (rows == null)
            {
                try { rows = LayerSource?.Invoke(); } catch { rows = null; }
            }
            foreach (var n in names)
            {
                _layerScope.Add(n);
                var r = rows?.FirstOrDefault(x => string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase));
                if (r != null) _layerScopeCounts[n] = r.Count;
            }
        }

        private void ClearLayerScope()
        {
            _layerScope.Clear();
            _layerScopeCounts.Clear();
        }

        /// <summary>Test / controller hook: choose layers as if ticked in the picker.</summary>
        public void SetLayerScopeForTest(Dictionary<string, int> layers) => Ui(() =>
        {
            ClearLayerScope();
            foreach (var kv in layers) { _layerScope.Add(kv.Key); _layerScopeCounts[kv.Key] = kv.Value; }
            RefreshChips();
        });

        private UIElement Chip(string text, Action toggle, string toggleText, Action click, ImageSource thumb = null, string tip = null)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            if (thumb != null) sp.Children.Add(new Image { Source = thumb, Height = 28, Margin = new Thickness(0, 0, 4, 0) });
            var t = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, FontSize = 11, MaxWidth = 260, TextTrimming = TextTrimming.CharacterEllipsis };
            Theme.Ref(t, TextBlock.ForegroundProperty, Theme.Fg);
            if (click != null) { t.Cursor = Cursors.Hand; t.ToolTip = "Bấm để xem trên bản vẽ"; t.MouseLeftButtonUp += (s, e) => click(); }
            if (text.Length > 0) sp.Children.Add(t);
            var x = new Button { Content = toggleText, Padding = new Thickness(4, 0, 4, 0), Margin = new Thickness(4, 0, 0, 0), FontSize = 10, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Cursor = Cursors.Hand };
            Theme.Ref(x, ForegroundProperty, Theme.MutedFg);
            x.Click += (s, e) => toggle();
            sp.Children.Add(x);
            var b = new Border { Child = sp, CornerRadius = Theme.Corner, Padding = new Thickness(8, 2, 4, 2), Margin = new Thickness(0, 0, 4, 4) };
            Theme.Ref(b, Border.BackgroundProperty, Theme.ChipBg);
            if (tip != null) b.ToolTip = tip;
            return b;
        }

        // ---------------------------------------------------------------- screenshot of the view

        public void AddImagePng(byte[] png) => Ui(() =>
        {
            var bmp = new System.Windows.Media.Imaging.BitmapImage();
            using (var ms = new System.IO.MemoryStream(png))
            {
                bmp.BeginInit();
                bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                bmp.StreamSource = ms;
                bmp.EndInit();
            }
            bmp.Freeze();
            AddImage(ImageAttachment.FromBitmap(bmp));
            _toolStatus.Text = "Đã chụp vùng đang xem — gõ yêu cầu (ví dụ \"chỗ này sai, sửa lại\") rồi gửi.";
            _input.Focus();
        });
    }
}
