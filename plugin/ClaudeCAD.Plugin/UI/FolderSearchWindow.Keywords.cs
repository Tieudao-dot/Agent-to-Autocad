using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    // FolderSearchWindow, part: hai tab kết quả "Theo file" / "Theo từ khóa" (FB-21, docs/spec-tim-theo-tu-khoa.md).
    public sealed partial class FolderSearchWindow
    {
        /// <summary>Số đoạn dựng thành dòng; nhiều hơn thì báo và mời bỏ bớt từ khóa.</summary>
        public const int MaxPassageRows = 300;

        private bool _byKeyword;
        private string _fileInfo = "", _limitNote;
        private bool _limitRules;
        private StackPanel _tabs, _keywords, _passages;
        private ToggleButton _tabFiles, _tabKeywords;
        private DockPanel _keywordPane;
        private KeywordSearch.Result _found;
        private readonly HashSet<string> _picked = new HashSet<string>(StringComparer.Ordinal);      // từ khóa đang tích (đã bỏ dấu)
        private readonly HashSet<string> _dropped = new HashSet<string>(StringComparer.Ordinal);     // đoạn đã bỏ tích
        private string _keywordsFor;
        private readonly List<(KeywordSearch.Keyword word, CheckBox box)> _wordRows = new List<(KeywordSearch.Keyword, CheckBox)>();
        private readonly List<(string key, SearchHit hit, CheckBox box)> _passageRows = new List<(string, SearchHit, CheckBox)>();
        private int _passageTotal;

        private StackPanel BuildTabs()
        {
            _tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed };
            _tabFiles = Tab("tab-files", "Mỗi đoạn tìm được một dòng, gom theo thư mục");
            _tabKeywords = Tab("tab-keywords", "Các từ khóa có trong tài liệu của dự án (không tính bản vẽ): tích nhiều từ để gom đoạn và tạo quy tắc");
            _tabFiles.Click += (s, e) => SelectTab(false);
            _tabKeywords.Click += (s, e) => SelectTab(true);
            _tabs.Children.Add(_tabFiles);
            _tabs.Children.Add(_tabKeywords);
            return _tabs;
        }

        private static ToggleButton Tab(string tag, string tip) => new ToggleButton { Tag = tag, ToolTip = tip, Padding = new Thickness(12, 3, 12, 3), Margin = new Thickness(0, 0, 4, 0) };

        private DockPanel BuildKeywordPane()
        {
            _keywordPane = new DockPanel { Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed };
            _keywords = new StackPanel();
            _passages = new StackPanel();
            var up = new ScrollViewer { Content = _keywords, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 210 };
            var line = new Border { Child = up, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 0, 0, 4) };
            Theme.Ref(line, Border.BorderBrushProperty, Theme.Border);
            DockPanel.SetDock(line, Dock.Top);
            _keywordPane.Children.Add(line);
            _keywordPane.Children.Add(new ScrollViewer { Content = _passages, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            // cửa sổ cao thì phần từ khóa được nhiều chỗ hơn, luôn chừa ít nhất nửa cho danh sách đoạn
            _keywordPane.SizeChanged += (s, e) => up.MaxHeight = Math.Max(90, _keywordPane.ActualHeight * 0.45);
            return _keywordPane;
        }

        private void SelectTab(bool byKeyword)
        {
            _byKeyword = byKeyword;
            _limitNote = null;
            _tabFiles.IsChecked = !byKeyword;
            _tabKeywords.IsChecked = byKeyword;
            _filePane.Visibility = byKeyword ? Visibility.Collapsed : Visibility.Visible;
            _keywordPane.Visibility = byKeyword ? Visibility.Visible : Visibility.Collapsed;
            UpdateButtons();
        }

        /// <summary>Kết quả tìm mới. Tìm lại cùng từ khóa (chỉ mục đọc thêm file, có cách nói cùng nghĩa) thì giữ các ô đã tích.</summary>
        private void ShowKeywords(FolderSearch.Result r)
        {
            _found = r?.Keywords;
            string q = TextMatch.Fold(_lastQuery);
            if (q != _keywordsFor) { _picked.Clear(); _dropped.Clear(); _keywordsFor = q; }
            _limitNote = null;
            _tabs.Visibility = _found == null ? Visibility.Collapsed : Visibility.Visible;
            _wordRows.Clear();
            _keywords.Children.Clear();
            if (_found != null)
            {
                _tabFiles.Content = $"Theo file ({r.Hits.Count})";
                _tabKeywords.Content = $"Theo từ khóa ({_found.Keywords.Count(k => k.Passages.Count > 0)})";
                Group("Từ cậu tìm và cách nói khác", _found.Asked.ToList(), null);
                Group("Cụm từ liên quan trong tài liệu", _found.Related.ToList(), "Không thấy cụm từ liên quan nào xuất hiện từ 2 lần trở lên.");
                var cov = r.CoverageNote();
                if (cov != null) _keywords.Children.Insert(0, Warn(cov));
            }
            _picked.IntersectWith(_wordRows.Select(x => x.word.Folded));
            ShowPassages();
            SelectTab(_byKeyword && _found != null);
        }

        private void Group(string title, List<KeywordSearch.Keyword> words, string empty)
        {
            var boxes = new List<CheckBox>();
            void All(bool on)
            {
                foreach (var b in boxes.Where(b => b.IsEnabled)) b.IsChecked = on;
                PickChanged();
            }
            var head = Head(title + (words.Count > 0 ? $" ({words.Count})" : ""), words.Count > 0 ? (Action<bool>)All : null);
            _keywords.Children.Add(head);
            if (words.Count == 0 && empty != null) _keywords.Children.Add(Muted(empty, 11));
            foreach (var w in words)
            {
                var text = new TextBlock { TextWrapping = TextWrapping.Wrap };
                text.Inlines.Add(new Run(w.Text));
                var count = new Run(w.Passages.Count == 0 ? "  không có trong tài liệu" : $"  {w.Passages.Count} chỗ · {w.Files} file" + (w.Kind == "abbr" ? " · viết tắt" : w.Kind == "meaning" ? " · cùng nghĩa" : "")) { FontSize = 11 };
                count.SetResourceReference(TextElement.ForegroundProperty, Theme.MutedFg);
                text.Inlines.Add(count);
                Theme.Ref(text, TextBlock.ForegroundProperty, Theme.Fg);
                var box = new CheckBox { Content = text, Tag = "keyword", IsChecked = _picked.Contains(w.Folded) && w.Passages.Count > 0, IsEnabled = w.Passages.Count > 0, Margin = new Thickness(6, 1, 0, 1) };
                box.Click += (s, e) => PickChanged();
                boxes.Add(box);
                _wordRows.Add((w, box));
                _keywords.Children.Add(box);
            }
        }

        /// <summary>Tiêu đề nhóm + "Chọn hết · Bỏ hết".</summary>
        private static DockPanel Head(string title, Action<bool> all)
        {
            var row = new DockPanel { Margin = new Thickness(0, 6, 0, 2), LastChildFill = true };
            if (all != null)
            {
                var links = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                foreach (var on in new[] { true, false })
                {
                    var t = new Button { Content = on ? "Chọn hết" : "Bỏ hết", Tag = on ? "all" : "none", FontSize = 11, Padding = new Thickness(6, 0, 6, 1), Margin = new Thickness(4, 0, 0, 0), Cursor = Cursors.Hand };
                    bool v = on;
                    t.Click += (s, e) => all(v);
                    links.Children.Add(t);
                }
                DockPanel.SetDock(links, Dock.Right);
                row.Children.Add(links);
            }
            var name = new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            Theme.Ref(name, TextBlock.ForegroundProperty, Theme.Fg);
            row.Children.Add(name);
            return row;
        }

        private void PickChanged()
        {
            _picked.Clear();
            _picked.UnionWith(_wordRows.Where(x => x.box.IsChecked == true).Select(x => x.word.Folded));
            ShowPassages();
            UpdateButtons();
        }

        private void ShowPassages()
        {
            _limitNote = null;
            _passages.Children.Clear();
            _passageRows.Clear();
            var picked = _wordRows.Where(x => _picked.Contains(x.word.Folded)).Select(x => x.word).ToList();
            _passageTotal = 0;
            if (_found == null) return;
            if (picked.Count == 0) { _passages.Children.Add(Muted("Tích một hoặc nhiều từ khóa ở trên để xem các đoạn chứa từ đó.", 12)); return; }
            var all = _found.Collect(picked);
            _passageTotal = all.Count;
            _passages.Children.Add(Head($"{all.Count} đoạn chứa {picked.Count} từ khóa đã tích", on =>
            {
                foreach (var x in _passageRows) { x.box.IsChecked = on; SetDropped(x.key, !on); }
                UpdateButtons();
            }));
            if (all.Count > MaxPassageRows) _passages.Children.Add(Warn($"Chỉ hiện {MaxPassageRows} đoạn đầu trong {all.Count} đoạn. Bỏ tích bớt từ khóa để xem đủ."));
            var words = picked.Select(k => k.Folded).ToList();
            foreach (var g in all.Take(MaxPassageRows).GroupBy(x => x.hit.VPath))
            {
                var file = new TextBlock { Text = "📄 " + g.Key + " (" + g.Count() + ")", FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 2) };
                Theme.Ref(file, TextBlock.ForegroundProperty, Theme.Fg);
                _passages.Children.Add(file);
                foreach (var (p, h) in g) _passages.Children.Add(PassageRow(p.Key, h, words));
            }
        }

        private void SetDropped(string key, bool drop) { if (drop) _dropped.Add(key); else _dropped.Remove(key); }

        private UIElement PassageRow(string key, SearchHit h, List<string> words)
        {
            var box = new CheckBox { Tag = "passage", IsChecked = !_dropped.Contains(key), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 3, 6, 0), ToolTip = "Bỏ tích nếu đoạn này không liên quan" };
            box.Click += (s, e) => { SetDropped(key, box.IsChecked != true); UpdateButtons(); };
            _passageRows.Add((key, h, box));
            var title = new TextBlock { TextWrapping = TextWrapping.Wrap, Cursor = Cursors.Hand, ToolTip = "Bấm để mở file (cụm từ được chép sẵn để Ctrl+F)" };
            title.Inlines.Add(new Run(h.File + " · " + h.Where) { FontWeight = FontWeights.SemiBold });
            var tag = new Run("  [" + h.Variant + "]") { FontSize = 11 };
            tag.SetResourceReference(TextElement.ForegroundProperty, Theme.Accent);
            title.Inlines.Add(tag);
            Theme.Ref(title, TextBlock.ForegroundProperty, Theme.Fg);
            title.MouseLeftButtonUp += (s, e) => _h.Open?.Invoke(h);
            var snip = Muted("", 12);
            snip.ToolTip = Preview(h.Text);
            string text = h.Snippet ?? "";
            int at = 0;
            foreach (var (start, length) in KeywordSearch.Highlights(text, words))
            {
                if (start > at) snip.Inlines.Add(new Run(text.Substring(at, start - at)));
                var b = new Run(text.Substring(start, length)) { FontWeight = FontWeights.Bold };
                b.SetResourceReference(TextElement.ForegroundProperty, Theme.Fg);
                snip.Inlines.Add(b);
                at = start + length;
            }
            if (at < text.Length) snip.Inlines.Add(new Run(text.Substring(at)));
            var stack = new StackPanel();
            stack.Children.Add(title);
            stack.Children.Add(snip);
            var row = new DockPanel { Margin = new Thickness(4, 2, 0, 4) };
            DockPanel.SetDock(box, Dock.Left);
            row.Children.Add(box);
            row.Children.Add(stack);
            return row;
        }

        private List<SearchHit> CheckedPassages() => _passageRows.Where(x => x.box.IsChecked == true).Select(x => x.hit).ToList();

        /// <summary>Gửi cho CAD / Tạo quy tắc với các đoạn đang tích của tab đang mở; quá mức thì báo, không tự cắt.</summary>
        private void Use(bool rules, Action<List<SearchHit>> go)
        {
            var c = Checked();
            if (c.Count == 0) return;
            _limitRules = rules;
            _limitNote = FolderSearch.TooMany(c, rules);
            ShowInfo();
            if (_limitNote == null) go?.Invoke(c);
        }

        private void ShowInfo()
        {
            int on = _passageRows.Count(x => x.box.IsChecked == true);
            if (_limitNote != null) _limitNote = FolderSearch.TooMany(Checked(), _limitRules);   // đếm lại khi bỏ bớt; đủ thì hết báo
            _info.Text = _limitNote != null ? "⚠ " + _limitNote : !_byKeyword ? _fileInfo
                : _picked.Count == 0 ? "Tích từ khóa để gom đoạn." : $"Đang tích {on}/{_passageTotal} đoạn (mỗi lần tạo quy tắc tối đa {FolderSearch.MaxRuleHits})";
            Theme.Ref(_info, TextBlock.ForegroundProperty, _limitNote != null ? Theme.WarnFg : Theme.MutedFg);
        }

        // ---- test
        public string InfoForTest => _info.Text;
        public bool ByKeywordForTest => _byKeyword;
        public IReadOnlyList<(string key, SearchHit hit, CheckBox box)> PassagesForTest => _passageRows;
        public IReadOnlyList<(KeywordSearch.Keyword word, CheckBox box)> KeywordsForTest => _wordRows;
    }
}
