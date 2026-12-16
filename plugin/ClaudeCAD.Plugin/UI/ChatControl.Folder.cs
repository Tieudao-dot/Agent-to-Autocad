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
        private int _folderCount = 1;         // số thư mục của dự án đang gắn

        /// <summary>Bấm 📁: bộ điều khiển gọi ShowProjectMenu với danh sách dự án.</summary>
        public event Action FolderMenuRequested;
        /// <summary>Chọn dự án có sẵn cho đoạn chat (id).</summary>
        public event Action<string> ProjectChosen;
        /// <summary>"Dự án mới…": tên đã nhập; bộ điều khiển tạo rồi mở hộp chọn thư mục.</summary>
        public event Action<string> ProjectCreateRequested;
        public event Action<string> ProjectRenameRequested;
        /// <summary>Bỏ một thư mục khỏi dự án (đường dẫn đầy đủ).</summary>
        public event Action<string> ProjectFolderRemoveRequested;
        /// <summary>🔍 Tìm trong dự án.</summary>
        public event Action SearchRequested;
        /// <summary>Sửa từ điển viết tắt.</summary>
        public event Action AbbreviationsRequested;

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

        /// <summary>Dự án của đoạn chat đang mở (null = chưa gắn); folders = số thư mục của dự án.</summary>
        public void SetWorkFolder(string name, int files, int inScope = -1, int folders = 1) => Ui(() =>
        {
            _folderCount = Math.Max(1, folders);
            _folderName = string.IsNullOrEmpty(name) ? null : name;
            _folderFiles = files;
            _folderInScope = inScope;
            _folderBtn.ToolTip = _folderName == null
                ? "Dự án — gắn các thư mục tài liệu (Word, Excel, PDF có chữ, txt) cho đoạn chat này; Claude chỉ đọc, không sửa file"
                : $"Dự án — đang gắn \"{_folderName}\"; bấm để thêm thư mục, đổi dự án";
            RefreshChips();
        });

        /// <summary>Đang gắn thư mục (cho lệnh tự kiểm tra / test).</summary>
        public string WorkFolderName => _folderName;
        public bool FolderButtonVisible => _folderBtn.Visibility == Visibility.Visible;
        public bool FolderChipShown { get; private set; }

        private void AddFolderChip()
        {
            FolderChipShown = false;
            SearchChipShown = false;
            if (!_folderFeature || _folderName == null) return;
            FolderChipShown = true;
            string more = _folderFiles >= FolderReader.MaxFiles ? "+" : "";
            string dirs = _folderCount > 1 ? $" · {_folderCount} thư mục" : "";
            string label = _folderInScope >= 0
                ? $"📁 {_folderName}{dirs} · chọn {_folderInScope}/{_folderFiles}{more} file"
                : $"📁 {_folderName}{dirs} · {_folderFiles}{more} file";
            var chip = Chip(label, () => FolderRemoveRequested?.Invoke(), "✕", () => FolderPickerRequested?.Invoke());
            if (chip is FrameworkElement fe) fe.ToolTip = "Bấm để chọn thư mục con / file Claude được đọc trong đoạn chat này. ✕ để bỏ dự án khỏi đoạn chat (dự án vẫn giữ)";
            _chips.Children.Add(chip);
            var find = Chip("🔍 Tìm trong dự án", () => SearchRequested?.Invoke(), "↗", () => SearchRequested?.Invoke());
            if (find is FrameworkElement ff) ff.ToolTip = "Tìm theo từ khóa trong mọi thư mục của dự án (không dấu, viết tắt, cách nói cùng nghĩa); kết quả theo điều / khoản";
            _chips.Children.Add(find);
            SearchChipShown = true;
        }

        public bool SearchChipShown { get; private set; }

        private void FolderButtonClicked()
        {
            if (!_folderFeature) return;
            if (FolderMenuRequested == null) { BrowseFolder(); return; }
            FolderMenuRequested.Invoke();
        }

        /// <summary>Một dự án trong menu 📁.</summary>
        public sealed class ProjectItem
        {
            public string Id, Name;
            public List<string> Folders = new List<string>();
        }

        private ContextMenu _projectMenu;
        public bool ProjectMenuOpen => _projectMenu != null && _projectMenu.IsOpen;
        public IReadOnlyList<string> ProjectMenuItemsForTest =>
            _projectMenu == null ? new List<string>() : _projectMenu.Items.OfType<MenuItem>().Select(m => (string)m.Header).ToList();

        /// <summary>Menu 📁: chọn dự án, dự án mới, thêm / bỏ thư mục, đổi tên, viết tắt.</summary>
        public void ShowProjectMenu(List<ProjectItem> projects, string currentId) => Ui(() =>
        {
            if (!_folderFeature) return;
            var m = new ContextMenu { PlacementTarget = _folderBtn, Placement = PlacementMode.Top };
            MenuItem Item(string header, Action a, bool enabled = true)
            {
                var it = new MenuItem { Header = header, IsEnabled = enabled };
                it.Click += (s, e) => a();
                return it;
            }
            var cur = projects.FirstOrDefault(p => p.Id == currentId);
            foreach (var p in projects.Take(15))
            {
                var it = Item(p.Name + "  (" + p.Folders.Count + " thư mục)", () => ProjectChosen?.Invoke(p.Id));
                it.IsCheckable = false;
                it.IsChecked = p.Id == currentId;
                it.ToolTip = string.Join("\n", p.Folders);
                m.Items.Add(it);
            }
            if (projects.Count > 0) m.Items.Add(new Separator());
            m.Items.Add(Item("＋ Dự án mới…", () =>
            {
                var dlg = new TextPrompt("Dự án mới", "Tên dự án (ví dụ: Chung cư A — PCCC). Sau đó chọn thư mục tài liệu đầu tiên.", "", "Tạo");
                if (dlg.ShowDialog() == true) ProjectCreateRequested?.Invoke(dlg.Value);
            }));
            if (cur != null)
            {
                m.Items.Add(Item("＋ Thêm thư mục vào \"" + cur.Name + "\"…", BrowseFolder, cur.Folders.Count < WorkProject.MaxFolders));
                if (cur.Folders.Count > 0)
                {
                    var rm = new MenuItem { Header = "Bỏ thư mục khỏi dự án" };
                    foreach (var f in cur.Folders) rm.Items.Add(Item(f, () => ProjectFolderRemoveRequested?.Invoke(f)));
                    m.Items.Add(rm);
                }
                m.Items.Add(Item("Đổi tên dự án…", () =>
                {
                    var dlg = new TextPrompt("Đổi tên dự án", "Tên mới:", cur.Name, "Đổi tên");
                    if (dlg.ShowDialog() == true) ProjectRenameRequested?.Invoke(dlg.Value);
                }));
                m.Items.Add(Item("Bỏ dự án khỏi đoạn chat", () => FolderRemoveRequested?.Invoke()));
            }
            m.Items.Add(new Separator());
            m.Items.Add(Item("Từ điển viết tắt…", () => AbbreviationsRequested?.Invoke()));
            _projectMenu = m;
            m.IsOpen = true;
        });

        private void BrowseFolder()
        {
            if (!_folderFeature) return;
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Chọn thư mục tài liệu cho dự án (Claude chỉ đọc, không sửa file)",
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
            var hint = MutedText("Tick thư mục con để lấy cả nhánh, hoặc tick từng file. Lưu cho đoạn chat này; đoạn chat mới đọc lại cả dự án.");
            hint.TextWrapping = TextWrapping.Wrap;
            hint.FontSize = 11;
            _pickInfo = MutedText("");
            _pickInfo.FontSize = 11;
            _pickApply = SmallButton("Áp dụng", "Claude chỉ được đọc các file đã tick trong đoạn chat này");
            _pickApply.Click += (s, e) => ApplyFolderPicker();
            var all = SmallButton("Cả thư mục", "Bỏ giới hạn: Claude đọc được mọi file trong thư mục");
            all.Click += (s, e) => { _folderPopup.IsOpen = false; FolderScopeChosen?.Invoke(new List<string>()); };
            var other = SmallButton("Thêm thư mục…", "Thêm một thư mục tài liệu vào dự án (phạm vi đã chọn bị bỏ)");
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

        // ================================================================= thanh bộ quy tắc (đợt 3)

        private Border _ruleBar;
        private TextBlock _ruleBarText;
        private CheckBox _ruleBarOn;
        private Button _ruleBarCheck, _ruleBarEdit, _ruleBarSwitch;
        private bool _ruleBarUpdating;

        /// <summary>Bật / tắt bộ quy tắc đang chọn cho đoạn chat.</summary>
        public event Action<bool> RuleSetToggled;
        /// <summary>Mở menu đổi bộ quy tắc (bộ điều khiển gọi ShowRuleSetMenu).</summary>
        public event Action RuleSetMenuRequested;
        public event Action<string> RuleSetChosen;     // null = không dùng bộ nào
        public event Action RuleSetEditRequested;
        public event Action CheckDrawingRequested;

        private Border BuildRuleBar()
        {
            var row = new DockPanel { LastChildFill = true };
            _ruleBarCheck = SmallButton("Kiểm tra bản vẽ", "Dò bản vẽ theo bộ quy tắc đang bật (đối tượng đang chọn, hoặc cả bản vẽ nếu không chọn gì)");
            _ruleBarCheck.Click += (s, e) => CheckDrawingRequested?.Invoke();
            _ruleBarEdit = SmallButton("Sửa", "Mở bảng duyệt quy tắc: sửa số, xóa dòng, chọn layer");
            _ruleBarEdit.Click += (s, e) => RuleSetEditRequested?.Invoke();
            _ruleBarSwitch = SmallButton("Đổi ▾", "Chọn bộ quy tắc khác của dự án");
            _ruleBarSwitch.Click += (s, e) => RuleSetMenuRequested?.Invoke();
            foreach (var b in new[] { _ruleBarCheck, _ruleBarEdit, _ruleBarSwitch }) { b.Margin = new Thickness(4, 0, 0, 0); DockPanel.SetDock(b, Dock.Right); row.Children.Add(b); }
            _ruleBarOn = new CheckBox { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), ToolTip = "Bật: Claude vẽ theo các quy tắc liên quan và kiểm nhanh phần vừa vẽ" };
            _ruleBarOn.Click += (s, e) => { if (!_ruleBarUpdating) RuleSetToggled?.Invoke(_ruleBarOn.IsChecked == true); };
            DockPanel.SetDock(_ruleBarOn, Dock.Left);
            row.Children.Add(_ruleBarOn);
            _ruleBarText = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 11 };
            Theme.Ref(_ruleBarText, TextBlock.ForegroundProperty, Theme.Fg);
            row.Children.Add(_ruleBarText);
            var b0 = new Border { Child = row, Padding = new Thickness(6, 3, 6, 3), Margin = new Thickness(6, 0, 6, 4), BorderThickness = new Thickness(1), CornerRadius = Theme.Corner, Visibility = Visibility.Collapsed };
            Theme.Ref(b0, Border.BackgroundProperty, Theme.HeaderBg);
            Theme.Ref(b0, Border.BorderBrushProperty, Theme.Border);
            return b0;
        }

        /// <summary>
        /// Thanh bộ quy tắc: hiện khi tính năng bật và đoạn chat có dự án. name = bộ đang chọn (null = chưa có / không dùng),
        /// sets = số bộ của dự án, rules = số quy tắc đang bật của bộ.
        /// </summary>
        public void SetRuleBar(bool visible, string name, bool on, int rules, int sets) => Ui(() =>
        {
            _ruleBar.Visibility = visible && _folderFeature ? Visibility.Visible : Visibility.Collapsed;
            _ruleBarUpdating = true;
            _ruleBarOn.IsChecked = on && name != null;
            _ruleBarOn.IsEnabled = name != null;
            _ruleBarUpdating = false;
            _ruleBarText.Text = name == null
                ? (sets == 0 ? "📏 Chưa có bộ quy tắc — tìm điều khoản (🔍), tích rồi bấm Tạo quy tắc" : "📏 Không dùng bộ quy tắc nào")
                : $"📏 Bộ quy tắc: {name} · {rules} quy tắc" + (on ? "" : " (đang tắt)");
            _ruleBarText.ToolTip = _ruleBarText.Text;
            _ruleBarEdit.IsEnabled = name != null;
            _ruleBarCheck.IsEnabled = name != null && on;
            _ruleBarSwitch.Visibility = sets > 0 ? Visibility.Visible : Visibility.Collapsed;
        });

        public bool RuleBarVisible => _ruleBar.Visibility == Visibility.Visible;
        public string RuleBarText => _ruleBarText.Text;

        public void ShowRuleSetMenu(List<KeyValuePair<string, string>> sets, string currentId) => Ui(() =>
        {
            var m = new ContextMenu { PlacementTarget = _ruleBarSwitch, Placement = PlacementMode.Bottom };
            foreach (var kv in sets)
            {
                var it = new MenuItem { Header = kv.Value, IsChecked = kv.Key == currentId };
                string id = kv.Key;
                it.Click += (s, e) => RuleSetChosen?.Invoke(id);
                m.Items.Add(it);
            }
            m.Items.Add(new Separator());
            var none = new MenuItem { Header = "Không dùng bộ quy tắc", IsChecked = currentId == null };
            none.Click += (s, e) => RuleSetChosen?.Invoke(null);
            m.Items.Add(none);
            m.IsOpen = true;
        });

        public void ClickCheckDrawingForTest() => CheckDrawingRequested?.Invoke();

        /// <summary>Mở hộp chọn thư mục (sau khi tạo dự án mới).</summary>
        public void BrowseFolderForProject() => Ui(BrowseFolder);

        // ================================================================= kết quả kiểm theo quy tắc (đợt 4)

        /// <summary>
        /// Tin kết quả kiểm bản vẽ theo bộ quy tắc: tóm tắt + mỗi vi phạm một dòng bấm được (phóng tới), "Phóng tới tất cả",
        /// "Nhờ Claude sửa" (chỉ chèn yêu cầu vào ô nhập; không tự sửa).
        /// </summary>
        public void AddRuleCheckResult(string summary, List<string> allHandles, List<(string message, List<string> handles)> rows, Action askFix) => Ui(() =>
        {
            var panel = new StackPanel { Margin = new Thickness(6) };
            var head = new TextBlock { Text = summary.Split('\n')[0], TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold };
            Theme.Ref(head, TextBlock.ForegroundProperty, Theme.Fg);
            panel.Children.Add(head);
            foreach (var r in rows.Take(40))
            {
                var t = new TextBlock { Text = "• " + r.message, TextWrapping = TextWrapping.Wrap, Cursor = System.Windows.Input.Cursors.Hand, ToolTip = "Bấm để phóng tới chỗ này", Margin = new Thickness(6, 1, 0, 1) };
                Theme.Ref(t, TextBlock.ForegroundProperty, Theme.LinkFg);
                var hs = r.handles;
                t.MouseLeftButtonUp += (s, e) => ZoomRequested?.Invoke(hs);
                panel.Children.Add(t);
            }
            if (rows.Count > 40) panel.Children.Add(MutedText($"… và {rows.Count - 40} chỗ khác"));
            var rest = string.Join("\n", summary.Split('\n').Skip(1)).Trim();
            if (rest.Length > 0)
            {
                var exp = new Expander { Header = "Chi tiết", Margin = new Thickness(0, 4, 0, 0) };
                Theme.Ref(exp, ForegroundProperty, Theme.MutedFg);
                var body = MutedText(rest);
                body.TextWrapping = TextWrapping.Wrap;
                exp.Content = body;
                panel.Children.Add(exp);
            }
            var buttons = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            if (allHandles.Count > 0)
            {
                var z = SmallButton("Phóng tới tất cả", "Phóng tới mọi chỗ vi phạm");
                z.Click += (s, e) => ZoomRequested?.Invoke(allHandles);
                z.Margin = new Thickness(0, 0, 4, 0);
                buttons.Children.Add(z);
            }
            if (askFix != null)
            {
                var f = SmallButton("Nhờ Claude sửa", "Chèn yêu cầu sửa các vi phạm vào ô nhập; cậu xem rồi mới gửi");
                f.Click += (s, e) => askFix();
                buttons.Children.Add(f);
            }
            if (buttons.Children.Count > 0) panel.Children.Add(buttons);
            var card = new Border { Child = panel, BorderThickness = new Thickness(1), CornerRadius = Theme.Corner, Margin = new Thickness(4) };
            Theme.Ref(card, Border.BackgroundProperty, Theme.CardBg);
            Theme.Ref(card, Border.BorderBrushProperty, Theme.Border);
            LastRuleCheckText = summary;
            AppendMessage(card);
            ScrollToEnd();
        });

        public string LastRuleCheckText { get; private set; }
    }
}
