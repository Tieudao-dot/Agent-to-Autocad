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
        /// <summary>"Xóa dự án…" (id); bộ điều khiển hỏi lại bằng AskDeleteProject.</summary>
        public event Action<string> ProjectDeleteRequested;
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
            RefreshContextStrip();
        });

        /// <summary>Dự án của đoạn chat đang mở (null = chưa gắn); folders = số thư mục của dự án.</summary>
        public void SetWorkFolder(string name, int files, int inScope = -1, int folders = 1) => Ui(() =>
        {
            _folderCount = Math.Max(1, folders);
            _folderName = string.IsNullOrEmpty(name) ? null : name;
            _folderFiles = files;
            _folderInScope = inScope;
            _folderBtn.ToolTip = _folderName == null
                ? "Dự án — gắn các thư mục tài liệu (Word, Excel, PDF có chữ, txt) cho đoạn chat này; CAD chỉ đọc, không sửa file"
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
            if (chip is FrameworkElement fe) fe.ToolTip = "Bấm để chọn thư mục con / file CAD được đọc trong đoạn chat này. ✕ để bỏ dự án khỏi đoạn chat (dự án vẫn giữ)";
            _chips.Children.Add(chip);
            var find = Chip("🔍 Tìm trong dự án", () => SearchRequested?.Invoke(), "↗", () => SearchRequested?.Invoke());
            if (find is FrameworkElement ff) ff.ToolTip = "Tìm theo từ khóa trong mọi thư mục của dự án (không dấu, viết tắt, cách nói cùng nghĩa); kết quả theo điều / khoản";
            _chips.Children.Add(find);
            SearchChipShown = true;
        }

        public bool SearchChipShown { get; private set; }

        private void FolderButtonClicked()
        {
            if (!_folderFeature || PeekBlocks()) return;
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
        public ContextMenu ProjectMenuForTest => _projectMenu;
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
                m.Items.Add(Item("Xóa dự án \"" + cur.Name + "\"…", () => ProjectDeleteRequested?.Invoke(cur.Id)));
            }
            var rest = projects.Where(p => p.Id != currentId).ToList();
            if (rest.Count > 0)
            {
                var del = new MenuItem { Header = cur != null ? "Xóa dự án khác" : "Xóa dự án" };
                foreach (var p in rest)
                {
                    var it = Item(p.Name + "  (" + p.Folders.Count + " thư mục)…", () => ProjectDeleteRequested?.Invoke(p.Id));
                    it.ToolTip = string.Join("\n", p.Folders);
                    del.Items.Add(it);
                }
                m.Items.Add(del);
            }
            m.Items.Add(new Separator());
            m.Items.Add(Item("Từ điển viết tắt…", () => AbbreviationsRequested?.Invoke()));
            if (cur != null) m.Items.Add(Item("Bảng ghi chú chung…", () => SharedNotesRequested?.Invoke()));
            _projectMenu = m;
            m.IsOpen = true;
        });

        /// <summary>Hỏi lại trước khi xóa dự án. onlyHere = tên các bộ quy tắc không có bản mới nhất trong thư mục dự án.</summary>
        public void AskDeleteProject(string name, int folders, int ruleSets, List<string> onlyHere, Action delete)
        {
            var rows = new List<AskRow>
            {
                new AskRow($"{folders} thư mục · {ruleSets} bộ quy tắc", bold: true),
                new AskRow("File tài liệu và thư mục trên máy KHÔNG bị xóa."),
            };
            if (folders > 0) rows.Add(new AskRow($"Thư mục \"{RuleExport.FolderName}\" trong thư mục dự án cũng giữ lại, vì dự án khác hoặc máy khác có thể đang dùng."));
            if (onlyHere != null && onlyHere.Count > 0)
                rows.Add(new AskRow($"⚠ {onlyHere.Count} bộ quy tắc chỉ có trên máy này (hoặc bản trên máy này mới hơn), xóa dự án là mất: {string.Join(", ", onlyHere.Take(8))}{(onlyHere.Count > 8 ? "…" : "")}.", warn: true));
            rows.Add(new AskRow("Đoạn chat đang gắn dự án này trở về chưa gắn dự án; lịch sử chat giữ nguyên.", muted: true));
            AskDelete("Xóa dự án", $"Xóa dự án \"{name}\"?", rows, "Hủy", "Xóa dự án", delete);
        }

        private void BrowseFolder()
        {
            if (!_folderFeature) return;
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Chọn thư mục tài liệu cho dự án (CAD chỉ đọc, không sửa file)",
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

            var head = new TextBlock { Text = $"CAD được đọc file nào trong \"{folderName}\"?", FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            Theme.Ref(head, TextBlock.ForegroundProperty, Theme.Fg);
            var hint = MutedText("Tick thư mục con để lấy cả nhánh, hoặc tick từng file. Lưu cho đoạn chat này; đoạn chat mới đọc lại cả dự án.");
            hint.TextWrapping = TextWrapping.Wrap;
            hint.FontSize = 11;
            _pickInfo = MutedText("");
            _pickInfo.FontSize = 11;
            _pickApply = SmallButton("Áp dụng", "CAD chỉ được đọc các file đã tick trong đoạn chat này");
            _pickApply.Click += (s, e) => ApplyFolderPicker();
            var all = SmallButton("Cả thư mục", "Bỏ giới hạn: CAD đọc được mọi file trong thư mục");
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

        // FB-2: thanh riêng ở đầu khung chat đổi thành chip 📏 trong hàng chip; bấm chip mở menu bật / sửa / đổi / kiểm tra.
        private bool _ruleVisible;
        private List<RuleChip> _ruleSets = new List<RuleChip>();
        private int _ruleChoices;
        private string _ruleText = "";
        private FrameworkElement _ruleChip;

        private List<RuleChip> RulesOn => _ruleSets.Where(s => s.On && s.Review == null).ToList();
        private List<RuleChip> RulesToReview => _ruleSets.Where(s => s.On && s.Review != null).ToList();

        /// <summary>Tích / bỏ tích một bộ cho đoạn chat này (mã bộ, bật).</summary>
        public event Action<string, bool> RuleSetSwitched;
        /// <summary>Mở bảng duyệt của bộ (sửa, hoặc xem lại bộ máy khác vừa sửa).</summary>
        public event Action<string> RuleSetEditRequested;
        /// <summary>Quên các lựa chọn "theo bộ nào" khi hai bộ trái nhau.</summary>
        public event Action RuleChoicesResetRequested;
        public event Action CheckDrawingRequested;
        /// <summary>(mã bộ, đuôi): mở file ".docx" / ".pdf" / ".md" của bộ; đuôi null = mở thư mục "Quy tắc ClaudeCAD".</summary>
        public event Action<string, string> RuleFilesRequested;
        /// <summary>FB-3: ghi lại file quy tắc của các bộ vào thư mục dự án.</summary>
        public event Action RuleExportRequested;

        /// <summary>Các bộ quy tắc của dự án (FB-19: mọi bộ đã duyệt tự bật). choices = số chỗ hai bộ trái nhau cậu đã chọn.</summary>
        public void SetRuleBar(bool visible, List<RuleChip> sets = null, int choices = 0) => Ui(() =>
        {
            _ruleVisible = visible;
            _ruleSets = sets ?? new List<RuleChip>();
            _ruleChoices = choices;
            _ruleText = _ruleSets.Count == 0 ? "📏 Chưa có bộ quy tắc — bấm để thêm từ file, tìm điều khoản hoặc quét lại"
                : string.Join("\n", _ruleSets.Select(s => $"📏 {s.Label} · {s.Rules} quy tắc" + (!s.On ? " (đang tắt)" : s.Review != null ? $" · ⚠ cần xem lại — {s.Review}" : " (đang bật)")));
            RefreshChips();
            RefreshContextStrip();
        });

        /// <summary>"PCCC .doc · 7", "3 bộ .doc .dwg · 25".</summary>
        private string RuleChipLabel()
        {
            if (_ruleSets.Count == 0) return "📏 Chưa có quy tắc";
            var on = RulesOn;
            int review = RulesToReview.Count;
            string warn = review == 0 ? "" : on.Count == 0 ? " · ⚠ xem lại" : $" · ⚠ {review} bộ cần xem lại";
            if (on.Count == 0) return (review > 0 ? $"📏 {review} bộ" : "📏 Đang tắt quy tắc") + warn;
            return "📏 " + (on.Count == 1 ? on[0].Label : string.Join(" ", new[] { on.Count + " bộ" }.Concat(on.SelectMany(s => s.Tags).Distinct().OrderBy(t => t)))) + " · " + on.Sum(s => s.Rules) + warn;
        }

        private bool RuleChipWanted => _ruleVisible && _folderFeature;

        /// <summary>Chip 📏 (gọi từ RefreshChips, sau chip dự án và 🔍).</summary>
        private void AddRuleChip()
        {
            _ruleChip = null;
            if (!RuleChipWanted) return;
            string label = RuleChipLabel();
            var t = new TextBlock { Text = label + " ▾", VerticalAlignment = VerticalAlignment.Center, FontSize = 11, MaxWidth = 220, TextTrimming = TextTrimming.CharacterEllipsis };
            Theme.Ref(t, TextBlock.ForegroundProperty, Theme.Fg);
            var b = new Border
            {
                Child = t,
                CornerRadius = Theme.Corner,
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(0, 0, 4, 4),
                Cursor = System.Windows.Input.Cursors.Hand,
                Opacity = _ruleSets.Count > 0 && RulesOn.Count == 0 && RulesToReview.Count == 0 ? 0.65 : 1,
                ToolTip = _ruleText + "\nBấm để tắt bớt, sửa bộ quy tắc hoặc kiểm tra bản vẽ",
            };
            Theme.Ref(b, Border.BackgroundProperty, Theme.ChipBg);
            b.MouseLeftButtonUp += (s, e) => OpenRuleMenu();
            _ruleChip = b;
            _chips.Children.Add(b);
        }

        private void OpenRuleMenu()
        {
            if (PeekBlocks()) return;
            var m = new ContextMenu { PlacementTarget = _ruleChip, Placement = PlacementMode.Top };
            bool any = RulesOn.Count > 0;
            if (_ruleSets.Count == 0)
            {
                foreach (var it in RuleAddItems()) m.Items.Add(it);
                m.Items.Add(new Separator());
                m.Items.Add(new MenuItem { Header = "Bộ quy tắc nằm ở: <thư mục dự án>\\" + RuleExport.FolderName + "\\*" + ProjectRules.DataExtension, IsEnabled = false });
            }
            else
            {
                foreach (var t in RuleTicks()) m.Items.Add(t);
                m.Items.Add(new Separator());
                m.Items.Add(PerSet("Sửa bộ quy tắc…", "Mở bảng duyệt quy tắc: sửa số, xóa dòng, chọn layer", id => RuleSetEditRequested?.Invoke(id)));
                if (_ruleChoices > 0)
                {
                    var again = new MenuItem { Header = $"Chọn lại chỗ hai bộ trái nhau ({_ruleChoices})", ToolTip = "Bỏ lựa chọn \"theo bộ nào\" của đoạn chat này; lần vẽ tới plugin hỏi lại" };
                    again.Click += (s, e) => RuleChoicesResetRequested?.Invoke();
                    m.Items.Add(again);
                }
                m.Items.Add(new Separator());
                var check = new MenuItem { Header = "Kiểm tra bản vẽ", IsEnabled = any,
                    ToolTip = "Dò bản vẽ theo các bộ quy tắc đang bật (đối tượng đang chọn, hoặc cả bản vẽ nếu không chọn gì)" };
                check.Click += (s, e) => CheckDrawingRequested?.Invoke();
                m.Items.Add(check);
                var match = new MenuItem { Header = "Khớp đối tượng với layer / block…", IsEnabled = any, ToolTip = "Xem và sửa: mỗi đối tượng của bộ quy tắc nằm ở layer / block nào" };
                match.Click += (s, e) => ObjectMatchRequested?.Invoke();
                m.Items.Add(match);
                var clear = new MenuItem { Header = "Xóa đánh dấu kiểm tra", ToolTip = "Xóa mây đỏ và nhãn trên layer " + RuleGate.MarkLayer };
                clear.Click += (s, e) => RuleMarksClearRequested?.Invoke();
                m.Items.Add(clear);
                m.Items.Add(new Separator());
                foreach (var it in RuleFileItems()) m.Items.Add(it);
                m.Items.Add(new Separator());
                foreach (var it in RuleAddItems()) m.Items.Add(it);
            }
            m.IsOpen = true;
        }

        /// <summary>Mục file quy tắc của menu chip 📏 (FB-3): mở file .docx / .pdf / .md, mở thư mục, xuất lại.</summary>
        private List<MenuItem> RuleFileItems()
        {
            var items = new List<MenuItem>();
            var open = new MenuItem { Header = "Mở file quy tắc", IsEnabled = _ruleSets.Count > 0, ToolTip = "Bản xem của bộ quy tắc trong thư mục \"" + RuleExport.FolderName + "\" của dự án" };
            foreach (var set in _ruleSets)
            {
                // một bộ: ba đuôi nằm thẳng trong menu con; nhiều bộ: mỗi bộ một menu con
                var parent = _ruleSets.Count == 1 ? open : new MenuItem { Header = set.Label };
                if (parent != open) open.Items.Add(parent);
                foreach (var ext in new[] { ".docx", ".pdf", ".md" })
                {
                    string x = ext, id = set.Id;
                    var sub = new MenuItem { Header = ext == ".docx" ? "Word (.docx)" : ext == ".pdf" ? "PDF (.pdf)" : "Markdown (.md)" };
                    sub.Click += (s, e) => RuleFilesRequested?.Invoke(id, x);
                    parent.Items.Add(sub);
                }
            }
            items.Add(open);
            var folder = new MenuItem { Header = "Mở thư mục quy tắc" };
            folder.Click += (s, e) => RuleFilesRequested?.Invoke(null, null);
            items.Add(folder);
            var export = new MenuItem { Header = "Xuất file quy tắc vào thư mục dự án", IsEnabled = _ruleSets.Count > 0,
                ToolTip = "Ghi lại .docx, .pdf, .md của các bộ quy tắc (bản xem; sửa trong bảng duyệt rồi Lưu là tự ghi lại)" };
            export.Click += (s, e) => RuleExportRequested?.Invoke();
            items.Add(export);
            return items;
        }

        /// <summary>Test: các mục menu chip 📏 (chữ, bật / tắt).</summary>
        public List<string> RuleMenuItemsForTest()
        {
            var list = new List<string>();
            foreach (var it in RuleFileItems()) list.Add(it.Header + (it.IsEnabled ? "" : " (mờ)"));
            return list;
        }

        public void RaiseRuleFilesForTest(string id, string ext) => RuleFilesRequested?.Invoke(id, ext);
        /// <summary>Test: các ô tích bộ quy tắc trong menu 📏.</summary>
        public List<MenuItem> RuleTicksForTest() => RuleTicks();
        public string RuleChipLabelForTest => RuleChipLabel();
        public void RaiseRuleExportForTest() => RuleExportRequested?.Invoke();

        public bool RuleBarVisible => _ruleChip != null && _chips.Children.Contains(_ruleChip);
        public string RuleBarText => _ruleText;

        /// <summary>Mỗi bộ một ô tích, tích sẵn; bỏ tích thì đoạn chat này không dùng bộ đó. Bộ chưa duyệt: bấm để xem lại.</summary>
        private List<MenuItem> RuleTicks()
        {
            var items = new List<MenuItem>();
            foreach (var s in _ruleSets)
            {
                string id = s.Id;
                MenuItem it;
                if (s.Review != null)
                {
                    it = new MenuItem { Header = $"⚠ {s.Label}: xem lại và dùng…", ToolTip = s.Review };
                    it.Click += (o, e) => RuleSetEditRequested?.Invoke(id);
                }
                else
                {
                    it = new MenuItem { Header = $"{s.Label} · {s.Rules} quy tắc", IsCheckable = true, IsChecked = s.On, StaysOpenOnClick = true, ToolTip = "Bỏ tích: đoạn chat này không vẽ theo và không kiểm theo bộ này" };
                    var me = it;
                    it.Click += (o, e) => RuleSetSwitched?.Invoke(id, me.IsChecked);
                }
                items.Add(it);
            }
            return items;
        }

        /// <summary>Một bộ: bấm là làm; nhiều bộ: menu con chọn bộ.</summary>
        private MenuItem PerSet(string header, string tip, Action<string> run)
        {
            var it = new MenuItem { Header = header, ToolTip = tip };
            if (_ruleSets.Count == 1) { it.Click += (s, e) => run(_ruleSets[0].Id); return it; }
            foreach (var set in _ruleSets)
            {
                string id = set.Id;
                var sub = new MenuItem { Header = set.Label };
                sub.Click += (s, e) => { e.Handled = true; run(id); };
                it.Items.Add(sub);
            }
            return it;
        }

        public void ClickCheckDrawingForTest() => CheckDrawingRequested?.Invoke();

        /// <summary>Mở hộp chọn thư mục (sau khi tạo dự án mới).</summary>
        public void BrowseFolderForProject() => Ui(BrowseFolder);

        // ================================================================= kết quả kiểm theo quy tắc (đợt 4)

        /// <summary>
        /// Tin kết quả kiểm bản vẽ theo bộ quy tắc: tóm tắt + mỗi vi phạm một dòng bấm được (phóng tới), "Phóng tới tất cả",
        /// nút mở lại popup chọn cách xử lý (answer; null = không có gì để hỏi).
        /// </summary>
        public void AddRuleCheckResult(string summary, List<string> allHandles, List<(string message, List<string> handles)> rows, Button answer) => Ui(() =>
        {
            var panel = new StackPanel { Margin = new Thickness(6) };
            var head = new TextBlock { Text = summary.Split('\n')[0], TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold };
            Theme.Ref(head, TextBlock.ForegroundProperty, Theme.Fg);
            panel.Children.Add(head);
            var onlyBig = new List<UIElement>();   // khung chat hiện 40 dòng, cửa sổ lớn (⤢) hiện hết
            var onlySmall = new List<UIElement>();
            foreach (var r in rows)
            {
                var t = new TextBlock { Text = "• " + r.message, TextWrapping = TextWrapping.Wrap, Cursor = System.Windows.Input.Cursors.Hand, ToolTip = "Bấm để phóng tới chỗ này", Margin = new Thickness(6, 1, 0, 1) };
                Theme.Ref(t, TextBlock.ForegroundProperty, Theme.LinkFg);
                var hs = r.handles;
                t.MouseLeftButtonUp += (s, e) => ZoomRequested?.Invoke(hs);
                if (panel.Children.Count > 40) { onlyBig.Add(t); t.Visibility = Visibility.Collapsed; }
                panel.Children.Add(t);
            }
            if (rows.Count > 40) { var more = MutedText($"… và {rows.Count - 40} chỗ khác (bấm ⤢ để xem hết)"); onlySmall.Add(more); panel.Children.Add(more); }
            Expander detail = null;
            var rest = string.Join("\n", summary.Split('\n').Skip(1)).Trim();
            if (rest.Length > 0)
            {
                var exp = new Expander { Header = "Chi tiết", Margin = new Thickness(0, 4, 0, 0) };
                Theme.Ref(exp, ForegroundProperty, Theme.MutedFg);
                var body = MutedText(rest);
                body.TextWrapping = TextWrapping.Wrap;
                exp.Content = body;
                detail = exp;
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
            if (answer != null) buttons.Children.Add(answer);
            if (buttons.Children.Count > 0) panel.Children.Add(buttons);
            var card = new Border { Child = panel, BorderThickness = new Thickness(1), CornerRadius = Theme.Corner, Margin = new Thickness(4) };
            Theme.Ref(card, Border.BackgroundProperty, Theme.CardBg);
            Theme.Ref(card, Border.BorderBrushProperty, Theme.Border);
            LastRuleCheckText = summary;
            MakeExpandable(card, "Kết quả kiểm tra bản vẽ", big => { Swap(onlyBig, onlySmall, big); if (detail != null) detail.IsExpanded = big; });
            AppendMessage(card);
            ScrollToEnd();
        });

        public string LastRuleCheckText { get; private set; }
    }
}
