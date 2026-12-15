using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    // ChatControl, part: "Thư mục làm việc" — nút 📁 (ẩn khi tính năng tắt), chọn thư mục, chip "📁 tên · N file".
    public sealed partial class ChatControl
    {
        private string _folderName;
        private int _folderFiles;
        private int _folderInScope = -1;     // -1 = cả thư mục; còn lại = số file trong phạm vi đã tick
        private bool _folderFeature;

        /// <summary>Bấm chip 📁: bộ điều khiển liệt kê file rồi gọi ShowFolderPicker.</summary>
        public event Action FolderPickerRequested;
        /// <summary>File khách tick (đường dẫn tương đối "/"); danh sách rỗng = cả thư mục.</summary>
        public event Action<List<string>> FolderScopeChosen;

        /// <summary>Tính năng bật / tắt (FolderGate): tắt thì ẩn hẳn nút 📁 và chip.</summary>
        public void SetFolderFeature(bool enabled) => Ui(() =>
        {
            _folderFeature = enabled;
            _folderBtn.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
            RefreshChips();
        });

        /// <summary>Thư mục của đoạn chat đang mở (null = chưa gắn).</summary>
        public void SetWorkFolder(string name, int files, int inScope = -1) => Ui(() =>
        {
            _folderName = string.IsNullOrEmpty(name) ? null : name;
            _folderFiles = files;
            _folderInScope = inScope;
            _folderBtn.ToolTip = _folderName == null
                ? "Thư mục — gắn thư mục tài liệu (Word, Excel, PDF có chữ, txt) cho đoạn chat này; Claude chỉ đọc, không sửa file"
                : $"Thư mục — đang gắn \"{_folderName}\"; bấm để chọn thư mục khác";
            RefreshChips();
        });

        /// <summary>Đang gắn thư mục (cho lệnh tự kiểm tra / test).</summary>
        public string WorkFolderName => _folderName;
        public bool FolderButtonVisible => _folderBtn.Visibility == Visibility.Visible;
        public bool FolderChipShown { get; private set; }

        private void AddFolderChip()
        {
            FolderChipShown = false;
            if (!_folderFeature || _folderName == null) return;
            FolderChipShown = true;
            string more = _folderFiles >= FolderReader.MaxFiles ? "+" : "";
            string label = _folderInScope >= 0
                ? $"📁 {_folderName} · chọn {_folderInScope}/{_folderFiles}{more} file"
                : $"📁 {_folderName} · {_folderFiles}{more} file";
            var chip = Chip(label, () => FolderRemoveRequested?.Invoke(), "✕", () => FolderPickerRequested?.Invoke());
            if (chip is FrameworkElement fe) fe.ToolTip = "Bấm để chọn thư mục con / file Claude được đọc trong đoạn chat này, hoặc đổi thư mục. ✕ để bỏ thư mục";
            _chips.Children.Add(chip);
        }

        private void BrowseFolder()
        {
            if (!_folderFeature) return;
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Chọn thư mục tài liệu cho đoạn chat này (Claude chỉ đọc, không sửa file)",
                ShowNewFolderButton = false,
            })
            {
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK || string.IsNullOrWhiteSpace(dlg.SelectedPath)) return;
                FolderChosen?.Invoke(dlg.SelectedPath);
            }
        }

        // ================================================================= bảng chọn thư mục con / file

        private sealed class PickNode
        {
            public string Path;          // file: đường dẫn tương đối; thư mục: tiền tố
            public bool IsFile;
            public CheckBox Box;
            public PickNode Parent;
            public readonly List<PickNode> Children = new List<PickNode>();
        }

        private Popup _folderPopup;
        private List<PickNode> _pickFiles = new List<PickNode>();
        private TextBlock _pickInfo;
        private Button _pickApply;

        public bool FolderPickerOpen => _folderPopup != null && _folderPopup.IsOpen;

        /// <summary>Bảng tick: thư mục con (tick cả nhánh) và từng file. scope rỗng = mọi file đang được tick.</summary>
        public void ShowFolderPicker(string folderName, List<string> files, List<string> scope) => Ui(() =>
        {
            if (!_folderFeature) return;
            _pickFiles = new List<PickNode>();
            var tree = new TreeView { MaxHeight = 320, MinWidth = 300, BorderThickness = new Thickness(1), Margin = new Thickness(0, 4, 0, 4) };
            Theme.Ref(tree, BackgroundProperty, Theme.InputBg);
            Theme.Ref(tree, ForegroundProperty, Theme.Fg);
            Theme.Ref(tree, BorderBrushProperty, Theme.Border);
            var folders = new Dictionary<string, (PickNode node, ItemsControl item)>(StringComparer.OrdinalIgnoreCase);
            var rootNode = new PickNode { Path = "" };
            ItemsControl FolderItem(string dir, out PickNode node)
            {
                if (dir.Length == 0) { node = rootNode; return tree; }
                if (folders.TryGetValue(dir, out var f)) { node = f.node; return f.item; }
                int cut = dir.LastIndexOf('/');
                var parentItem = FolderItem(cut < 0 ? "" : dir.Substring(0, cut), out var parentNode);
                node = new PickNode { Path = dir, Parent = parentNode };
                parentNode.Children.Add(node);
                var item = new TreeViewItem { Header = MakePickBox(node, "📁 " + (cut < 0 ? dir : dir.Substring(cut + 1))), IsExpanded = true };
                parentItem.Items.Add(item);
                folders[dir] = (node, item);
                return item;
            }
            foreach (var f in files.OrderBy(x => x.Count(c => c == '/') == 0 ? 1 : 0).ThenBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                int cut = f.LastIndexOf('/');
                var parentItem = FolderItem(cut < 0 ? "" : f.Substring(0, cut), out var parentNode);
                var node = new PickNode { Path = f, IsFile = true, Parent = parentNode };
                parentNode.Children.Add(node);
                _pickFiles.Add(node);
                var box = MakePickBox(node, cut < 0 ? f : f.Substring(cut + 1));
                box.IsChecked = FolderScope.Allows(scope, f);
                parentItem.Items.Add(new TreeViewItem { Header = box });
            }
            foreach (var n in folders.Values.Select(v => v.node).OrderByDescending(n => n.Path.Length)) n.Box.IsChecked = FolderState(n);

            var head = new TextBlock { Text = $"Claude được đọc file nào trong \"{folderName}\"?", FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            Theme.Ref(head, TextBlock.ForegroundProperty, Theme.Fg);
            var hint = MutedText("Tick thư mục con để lấy cả nhánh, hoặc tick từng file. Lưu cho đoạn chat này; đoạn chat mới chọn lại.");
            hint.TextWrapping = TextWrapping.Wrap;
            hint.FontSize = 11;
            _pickInfo = MutedText("");
            _pickInfo.FontSize = 11;
            _pickApply = SmallButton("Áp dụng", "Claude chỉ được đọc các file đã tick trong đoạn chat này");
            _pickApply.Click += (s, e) => ApplyFolderPicker();
            var all = SmallButton("Cả thư mục", "Bỏ giới hạn: Claude đọc được mọi file trong thư mục");
            all.Click += (s, e) => { _folderPopup.IsOpen = false; FolderScopeChosen?.Invoke(new List<string>()); };
            var other = SmallButton("Chọn thư mục khác…", "Gắn thư mục khác cho đoạn chat này (phạm vi đã chọn bị bỏ)");
            other.Click += (s, e) => { _folderPopup.IsOpen = false; BrowseFolder(); };
            var buttons = new WrapPanel();
            foreach (var b in new[] { _pickApply, all, other }) { b.Margin = new Thickness(0, 0, 4, 0); buttons.Children.Add(b); }
            var panel = new StackPanel { Margin = new Thickness(8), MaxWidth = 420 };
            panel.Children.Add(head);
            panel.Children.Add(hint);
            if (files.Count == 0) panel.Children.Add(MutedText("Thư mục không có file đọc được."));
            else panel.Children.Add(tree);
            panel.Children.Add(_pickInfo);
            panel.Children.Add(buttons);
            var border = new Border { Child = panel, BorderThickness = new Thickness(1), CornerRadius = Theme.Corner };
            Theme.Ref(border, Border.BackgroundProperty, Theme.PanelBg);
            Theme.Ref(border, Border.BorderBrushProperty, Theme.Border);
            if (_folderPopup == null) _folderPopup = new Popup { PlacementTarget = _folderBtn, Placement = PlacementMode.Top, StaysOpen = false, AllowsTransparency = false };
            _folderPopup.Child = border;
            UpdatePickInfo();
            _folderPopup.IsOpen = true;
        });

        private CheckBox MakePickBox(PickNode node, string text)
        {
            var box = new CheckBox { Content = text, IsThreeState = false, VerticalAlignment = VerticalAlignment.Center };
            Theme.Ref(box, ForegroundProperty, Theme.Fg);
            node.Box = box;
            box.Click += (s, e) =>
            {
                bool on = box.IsChecked == true;
                SetDown(node, on);
                for (var p = node.Parent; p != null && p.Box != null; p = p.Parent) p.Box.IsChecked = FolderState(p);
                UpdatePickInfo();
            };
            return box;
        }

        private static void SetDown(PickNode n, bool on)
        {
            n.Box.IsChecked = on;
            foreach (var c in n.Children) SetDown(c, on);
        }

        /// <summary>Thư mục: tick khi mọi file bên trong được tick, trống khi không file nào, gạch (null) khi một phần.</summary>
        private static bool? FolderState(PickNode n)
        {
            var leaves = Leaves(n).ToList();
            int on = leaves.Count(l => l.Box.IsChecked == true);
            return on == 0 ? false : on == leaves.Count ? true : (bool?)null;
        }

        private static IEnumerable<PickNode> Leaves(PickNode n) => n.IsFile ? new[] { n } : n.Children.SelectMany(Leaves);

        private void UpdatePickInfo()
        {
            int on = _pickFiles.Count(f => f.Box.IsChecked == true);
            if (_pickInfo != null) _pickInfo.Text = on == _pickFiles.Count ? $"Đã tick cả {on} file (= cả thư mục)." : $"Đã tick {on}/{_pickFiles.Count} file.";
            if (_pickApply != null) _pickApply.IsEnabled = on > 0;
        }

        private void ApplyFolderPicker()
        {
            var picked = _pickFiles.Where(f => f.Box.IsChecked == true).Select(f => f.Path).ToList();
            if (picked.Count == 0) return;
            _folderPopup.IsOpen = false;
            FolderScopeChosen?.Invoke(picked.Count == _pickFiles.Count ? new List<string>() : picked);
        }

        /// <summary>Test: tick đúng các file này rồi bấm Áp dụng.</summary>
        public void PickFilesForTest(IEnumerable<string> files)
        {
            var set = new HashSet<string>(files, StringComparer.OrdinalIgnoreCase);
            foreach (var f in _pickFiles) f.Box.IsChecked = set.Contains(f.Path);
            ApplyFolderPicker();
        }

        /// <summary>Test: các file đang được tick trong bảng.</summary>
        public List<string> PickedFilesForTest => _pickFiles.Where(f => f.Box.IsChecked == true).Select(f => f.Path).ToList();
    }
}
