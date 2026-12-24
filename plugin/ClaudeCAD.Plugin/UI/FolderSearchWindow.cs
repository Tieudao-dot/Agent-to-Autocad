using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    /// <summary>
    /// Cửa sổ "Tìm trong dự án" (docs/ke-hoach-tim-kiem-bo-quy-tac.md, đợt 1–2): ô tìm, kết quả theo điều / khoản nhóm theo thư
    /// mục, ô tích để gửi Claude hoặc tạo quy tắc, bấm để mở file. Cửa sổ nổi, không chặn AutoCAD. Lớp 1–2 chạy khi ngừng gõ
    /// (trên máy, không tốn lượt); lớp 3 (cách nói cùng nghĩa, hỏi Claude) chỉ khi bấm Enter / Tìm.
    /// </summary>
    public sealed partial class FolderSearchWindow : Window
    {
        /// <summary>Các hàm bộ điều khiển cung cấp (chạy ở luồng nền trừ khi ghi khác).</summary>
        public sealed class Hooks
        {
            public Func<string, IReadOnlyList<QueryVariant>, FolderSearch.Result> Search;
            /// <summary>Chữ trạng thái chỉ mục ("Đã đọc 40/52 file…").</summary>
            public Func<string> Status;
            /// <summary>Lớp 3: cách nói cùng nghĩa (null = không có / mất mạng → ném lỗi có thông báo).</summary>
            public Func<string, CancellationToken, Task<List<string>>> Meanings;
            public Func<string, List<QueryVariant>> Expand;
            public Action<SearchHit> Open, OpenFolder, EditAbbreviations;
            public Action<List<SearchHit>> SendToChat, CreateRules;
            /// <summary>FB-5 A3: mục lục của một file (đường dẫn ảo) → các dòng; ném lỗi = không đọc được.</summary>
            public Func<string, List<OutlineEntry>> Outline;
            /// <summary>Các file đã có trong chỉ mục (đường dẫn ảo), để chọn xem mục lục khi ô tìm trống.</summary>
            public Func<List<string>> Files;
        }

        private readonly Hooks _h;
        private readonly TextBox _box;
        private readonly TextBlock _status, _info, _meaningNote;
        private readonly WrapPanel _meanings;
        private readonly StackPanel _results;
        private readonly ScrollViewer _filePane;
        private readonly Button _send, _rules;
        private readonly DispatcherTimer _typing;
        private readonly List<(SearchHit hit, CheckBox box)> _rows = new List<(SearchHit, CheckBox)>();
        private readonly Dictionary<string, CheckBox> _meaningBoxes = new Dictionary<string, CheckBox>(StringComparer.OrdinalIgnoreCase);
        private CancellationTokenSource _cts;
        private int _gen;
        private string _meaningsFor;
        private bool _meaningsAsking;
        private FolderSearch.Result _lastResult;
        private string _lastQuery = "";
        /// <summary>Từ khóa (đã bỏ dấu) hỏi Claude bị lỗi trong lần mở cửa sổ này: không hỏi lại mỗi lần Enter (đỡ tốn lượt).</summary>
        private readonly HashSet<string> _meaningsFailed = new HashSet<string>(StringComparer.Ordinal);

        public FolderSearchWindow(string projectName, Hooks hooks, ResourceDictionary theme)
        {
            _h = hooks;
            Title = "ClaudeCAD — Tìm trong dự án \"" + projectName + "\"";
            Width = 560; Height = 640; MinWidth = 380; MinHeight = 300;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = false;
            if (theme != null) Resources.MergedDictionaries.Add(theme);
            Theme.Ref(this, BackgroundProperty, Theme.PanelBg);
            Theme.Ref(this, ForegroundProperty, Theme.Fg);

            var dock = new DockPanel { Margin = new Thickness(10) };
            var top = new StackPanel();
            var row = new DockPanel();
            var go = Btn("Tìm", "Tìm cả cách nói cùng nghĩa (hỏi CAD một lần, lưu lại cho lần sau)");
            go.Click += (s, e) => RunSearch(true);
            DockPanel.SetDock(go, Dock.Right);
            row.Children.Add(go);
            _box = new TextBox { Name = "SearchBox", Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(4, 3, 4, 3), FontSize = 14 };
            Theme.Ref(_box, BackgroundProperty, Theme.InputBg);
            Theme.Ref(_box, ForegroundProperty, Theme.Fg);
            _box.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; RunSearch(true); } };
            _box.TextChanged += (s, e) => { _typing.Stop(); _typing.Start(); };
            row.Children.Add(_box);
            top.Children.Add(row);
            top.Children.Add(_status = Muted("", 11));
            _meanings = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            top.Children.Add(_meanings);
            top.Children.Add(_meaningNote = Muted("", 11));
            top.Children.Add(BuildTabs());
            DockPanel.SetDock(top, Dock.Top);
            dock.Children.Add(top);

            var bottom = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            _send = Btn("Gửi cho CAD", "Chèn các đoạn đã tích vào ô nhập tin (chỉ những đoạn này được gửi)");
            _send.Click += (s, e) => Use(false, _h.SendToChat);
            _rules = Btn("Tạo quy tắc", "CAD đề xuất bảng quy tắc từ các điều khoản đã tích; cậu duyệt rồi mới lưu");
            _rules.Click += (s, e) => Use(true, _h.CreateRules);
            _rules.Visibility = _h.CreateRules == null ? Visibility.Collapsed : Visibility.Visible;
            var abbr = Btn("Viết tắt…", "Sửa từ điển viết tắt (PCCC = phòng cháy chữa cháy…)");
            abbr.Click += (s, e) => _h.EditAbbreviations?.Invoke(null);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var b in new[] { abbr, _rules, _send }) { b.Margin = new Thickness(6, 0, 0, 0); buttons.Children.Add(b); }
            DockPanel.SetDock(buttons, Dock.Right);
            bottom.Children.Add(buttons);
            bottom.Children.Add(_info = Muted("", 11));
            _info.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(bottom, Dock.Bottom);
            dock.Children.Add(bottom);

            _results = new StackPanel();
            _filePane = new ScrollViewer { Content = _results, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 6, 0, 0) };
            var panes = new Grid();
            panes.Children.Add(_filePane);
            panes.Children.Add(BuildKeywordPane());
            dock.Children.Add(panes);
            Content = dock;

            _typing = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            _typing.Tick += (s, e) => { _typing.Stop(); RunSearch(false); };
            Loaded += (s, e) => { _box.Focus(); RefreshStatus(); };
            Closed += (s, e) => { _cts?.Cancel(); _typing.Stop(); };
            UpdateButtons();
        }

        private static Button Btn(string text, string tip)
        {
            var b = new Button { Content = text, ToolTip = tip, Padding = new Thickness(10, 3, 10, 3), MinWidth = 60 };
            return b;
        }

        private static TextBlock Warn(string text)
        {
            var t = new TextBlock { Text = "⚠ " + text, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
            Theme.Ref(t, TextBlock.ForegroundProperty, Theme.WarnFg);
            return t;
        }

        public string CoverageShownForTest => _results.Children.OfType<TextBlock>().Select(t => t.Text).FirstOrDefault(t => t.StartsWith("⚠ "));

        private static TextBlock Muted(string text, double size = 12)
        {
            var t = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap };
            Theme.Ref(t, TextBlock.ForegroundProperty, Theme.MutedFg);
            return t;
        }

        public string Query { get => _box.Text; set => _box.Text = value; }

        /// <summary>Chỉ mục đổi (luồng nền gọi): cập nhật dòng trạng thái, tìm lại nếu đang có từ khóa.</summary>
        public void IndexChanged() => Dispatcher.BeginInvoke(new Action(() =>
        {
            RefreshStatus();
            if (_box.Text.Trim().Length >= 2 && (_lastResult == null || _lastResult.Hits.Count == 0)) RunSearch(false);
        }));

        private void RefreshStatus()
        {
            try { _status.Text = _h.Status?.Invoke() ?? ""; } catch (Exception) { }
        }

        /// <summary>Về luồng giao diện của cửa sổ (không cần SynchronizationContext của luồng gọi).</summary>
        private void OnUi(Action a) => Dispatcher.BeginInvoke(a);

        private List<QueryVariant> Variants(string q)
        {
            var list = _h.Expand != null ? _h.Expand(q) : new Abbreviations().Expand(q);
            if (_meaningsFor != null && string.Equals(TextMatch.Fold(_meaningsFor), TextMatch.Fold(q), StringComparison.Ordinal))
                foreach (var kv in _meaningBoxes.Where(k => k.Value.IsChecked == true))
                {
                    string f = TextMatch.Fold(kv.Key);
                    if (f.Length >= 2 && !list.Any(x => x.Folded == f)) list.Add(new QueryVariant { Text = kv.Key, Folded = f, Kind = "meaning" });
                }
            return list;
        }

        /// <summary>Tìm (lớp 1–2; withMeanings = thêm lớp 3 sau khi hỏi Claude).</summary>
        public void RunSearch(bool withMeanings)
        {
            string q = _box.Text.Trim();
            int gen = ++_gen;
            if (q.Length < 2) { Show(null, q); return; }
            if (_meaningsFor != null && !string.Equals(TextMatch.Fold(_meaningsFor), TextMatch.Fold(q), StringComparison.Ordinal))
            {
                _meanings.Children.Clear(); _meaningBoxes.Clear(); _meaningsFor = null; _meaningNote.Text = "";
            }
            var variants = Variants(q);
            Task.Run(() => _h.Search(q, variants)).ContinueWith(t => OnUi(() =>
            {
                if (gen != _gen) return;
                if (t.IsFaulted) { _info.Text = "Lỗi khi tìm: " + ErrorText.Reason(t.Exception); return; }
                Show(t.Result, q);
            }));
            if (withMeanings && _h.Meanings != null && _meaningsFor == null && !_meaningsAsking && !_meaningsFailed.Contains(TextMatch.Fold(q))) AskMeanings(q);
        }

        private void AskMeanings(string q)
        {
            _cts?.Cancel();
            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            _meaningNote.Text = "Đang hỏi CAD cách nói cùng nghĩa…";
            _meaningsAsking = true;
            Task<List<string>> ask;
            try { ask = _h.Meanings(q, token); }
            catch (Exception ex) { ask = Task.FromException<List<string>>(ex); }
            ask.ContinueWith(t => OnUi(() =>
            {
                _meaningsAsking = false;
                if (token.IsCancellationRequested) return;
                if (t.IsCanceled || t.IsFaulted || t.Result == null)
                {
                    _meaningsFailed.Add(TextMatch.Fold(q));
                    _meaningNote.Text = (ErrorText.Reason(t.Exception) ?? "Không hỏi được CAD") + " — đang tìm không dấu + viết tắt (mở lại cửa sổ để hỏi lại).";
                    return;
                }
                _meaningsFor = q;
                _meanings.Children.Clear(); _meaningBoxes.Clear();
                foreach (var m in t.Result.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).Take(10))
                {
                    var cb = new CheckBox { Content = m, IsChecked = true, Margin = new Thickness(0, 0, 10, 2), ToolTip = "Bỏ tích nếu không muốn tìm cách nói này" };
                    Theme.Ref(cb, ForegroundProperty, Theme.Fg);
                    cb.Click += (s, e) => RunSearch(false);
                    _meaningBoxes[m] = cb;
                    _meanings.Children.Add(cb);
                }
                _meaningNote.Text = _meaningBoxes.Count == 0 ? "CAD không gợi ý thêm cách nói nào." : "Cách nói cùng nghĩa (CAD gợi ý; bỏ tích cách không muốn):";
                RunSearch(false);
            }));
        }

        public int ResultCount => _rows.Count;
        public IReadOnlyList<SearchHit> Results => _rows.Select(r => r.hit).ToList();

        private void Show(FolderSearch.Result r, string q)
        {
            _lastResult = r; _lastQuery = q ?? "";
            _results.Children.Clear();
            _rows.Clear();
            RefreshStatus();
            ShowKeywords(r);
            if (r == null)
            {
                _fileInfo = q.Length == 0 ? "Gõ từ khóa, ví dụ \"lối thoát nạn\", \"PCCC\"; hoặc bấm 🗂 để xem mục lục một file." : "Gõ ít nhất 2 chữ.";
                if (q.Length == 0) ShowFileList();
                UpdateButtons();
                return;
            }
            if (r.Hits.Count == 0)
                _results.Children.Add(Muted(r.FilesSearched == 0 ? "Chưa có file nào đọc xong để tìm." : $"Không thấy \"{q}\" trong {r.FilesSearched} file.", 13));
            foreach (var g in r.Hits.GroupBy(h => h.Folder))
            {
                var head = new TextBlock { Text = "📁 " + g.Key + " (" + g.Count() + ")", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 2) };
                Theme.Ref(head, TextBlock.ForegroundProperty, Theme.Fg);
                _results.Children.Add(head);
                foreach (var h in g) _results.Children.Add(Row(h));
            }
            if (r.Unreadable.Count > 0)
            {
                var exp = new Expander { Header = $"{r.Unreadable.Count} file chưa tìm được chữ (PDF scan, file lỗi)", Margin = new Thickness(0, 10, 0, 0) };
                Theme.Ref(exp, ForegroundProperty, Theme.MutedFg);
                var sp = new StackPanel();
                foreach (var u in r.Unreadable.Take(50)) sp.Children.Add(Muted("• " + u, 11));
                sp.Children.Add(Muted("PDF scan: mở bằng Word hoặc Google Drive để chuyển sang chữ, rồi lưu bản có chữ vào thư mục.", 11));
                exp.Content = sp;
                _results.Children.Add(exp);
            }
            _fileInfo = $"{r.Hits.Count} chỗ trong {r.FilesSearched} file" + (r.Truncated ? " (còn nữa, tìm cụ thể hơn)" : "");
            var cov = r.CoverageNote();
            if (cov != null) _results.Children.Insert(0, Warn(cov));
            UpdateButtons();
        }

        private UIElement Row(SearchHit h)
        {
            var box = new CheckBox { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 3, 6, 0), ToolTip = "Tích để gửi đoạn này cho CAD / tạo quy tắc" };
            box.Click += (s, e) => UpdateButtons();
            _rows.Add((h, box));
            var title = new TextBlock { TextWrapping = TextWrapping.Wrap, Cursor = Cursors.Hand, ToolTip = "Bấm để mở file (cụm từ được chép sẵn để Ctrl+F)" };
            title.Inlines.Add(new System.Windows.Documents.Run(h.File + " · " + h.Where) { FontWeight = FontWeights.SemiBold });
            var tag = new System.Windows.Documents.Run("  [" + h.KindText + (h.Kind == "exact" ? "" : ": " + h.Variant) + "]") { FontSize = 11 };
            tag.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, h.Kind == "exact" ? Theme.OkFg : Theme.Accent);
            title.Inlines.Add(tag);
            Theme.Ref(title, TextBlock.ForegroundProperty, Theme.Fg);
            title.MouseLeftButtonUp += (s, e) => _h.Open?.Invoke(h);
            var snip = Muted(h.Snippet, 12);
            var open = new TextBlock { Text = "📂", Cursor = Cursors.Hand, ToolTip = "Mở thư mục chứa file", Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
            open.MouseLeftButtonUp += (s, e) => _h.OpenFolder?.Invoke(h);
            if (_h.Outline != null && h.Kind != "outline")
            {
                var toc = new TextBlock { Text = "🗂", Cursor = Cursors.Hand, ToolTip = "Xem mục lục của file này", Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
                toc.MouseLeftButtonUp += (s, e) => ShowOutline(h.VPath, h.Folder);
                DockPanel.SetDock(toc, Dock.Right);
                _pendingToc = toc;
            }
            var text = new StackPanel();
            text.Children.Add(title);
            text.Children.Add(snip);
            var dp = new DockPanel { Margin = new Thickness(4, 2, 0, 4) };
            DockPanel.SetDock(box, Dock.Left);
            DockPanel.SetDock(open, Dock.Right);
            dp.Children.Add(box);
            dp.Children.Add(open);
            if (_pendingToc != null) { dp.Children.Add(_pendingToc); _pendingToc = null; }
            dp.Children.Add(text);
            return dp;
        }

        private TextBlock _pendingToc;

        // ------------------------------------------------------------------ mục lục (FB-5 A3)

        /// <summary>Ô tìm trống: danh sách file đã lập chỉ mục, mỗi file một nút 🗂 Mục lục.</summary>
        private void ShowFileList()
        {
            if (_h.Files == null || _h.Outline == null) return;
            List<string> files;
            try { files = _h.Files() ?? new List<string>(); } catch (Exception) { return; }
            if (files.Count == 0) return;
            var head = new TextBlock { Text = "🗂 Mục lục tài liệu", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 2) };
            Theme.Ref(head, TextBlock.ForegroundProperty, Theme.Fg);
            _results.Children.Add(head);
            foreach (var f in files.Take(200))
            {
                var t = new TextBlock { Text = "🗂 " + f, Cursor = Cursors.Hand, ToolTip = "Xem mục lục", Margin = new Thickness(6, 1, 0, 1), TextWrapping = TextWrapping.Wrap };
                Theme.Ref(t, TextBlock.ForegroundProperty, Theme.LinkFg);
                string vpath = f;
                t.MouseLeftButtonUp += (s, e) => ShowOutline(vpath, null);
                _results.Children.Add(t);
            }
        }

        /// <summary>Mục lục một file: thụt lề theo cấp; tích dòng nào thì dòng đó đi theo nút Gửi cho CAD / Tạo quy tắc.</summary>
        public void ShowOutline(string vpath, string folder)
        {
            if (_h.Outline == null) return;
            List<OutlineEntry> entries;
            try { entries = _h.Outline(vpath) ?? new List<OutlineEntry>(); }
            catch (Exception ex) { _info.Text = "Không xem được mục lục: " + ErrorText.Reason(ex); return; }
            _results.Children.Clear();
            _rows.Clear();
            var back = new TextBlock { Text = "← Quay lại " + (_lastQuery.Length > 0 ? "kết quả tìm" : "danh sách file"), Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 0, 4) };
            Theme.Ref(back, TextBlock.ForegroundProperty, Theme.LinkFg);
            back.MouseLeftButtonUp += (s, e) => Show(_lastResult, _lastQuery);
            _results.Children.Add(back);
            var head = new TextBlock { Text = "🗂 Mục lục · " + vpath, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 4) };
            Theme.Ref(head, TextBlock.ForegroundProperty, Theme.Fg);
            _results.Children.Add(head);
            OutlineShownFor = vpath;
            if (entries.Count == 0)
            {
                _results.Children.Add(Muted("Không nhận được tiêu đề nào (file không có Chương / Mục / Điều / mục đánh số 3.2.1 / Heading của Word).", 12));
                _fileInfo = "0 mục";
                UpdateButtons();
                return;
            }
            foreach (var e in entries)
            {
                var hit = DocOutline.ToHit(e, vpath, folder ?? "");
                var box = new CheckBox { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 6, 0), ToolTip = "Tích để gửi đoạn này cho CAD / tạo quy tắc" };
                box.Click += (s, ev) => UpdateButtons();
                _rows.Add((hit, box));
                string rest = DocOutline.TitleWithoutLabel(e);
                var t = new TextBlock { TextWrapping = TextWrapping.Wrap, Cursor = Cursors.Hand, ToolTip = Preview(e.Text) };
                t.Inlines.Add(new System.Windows.Documents.Run(e.Label) { FontWeight = e.Level <= 1 ? FontWeights.SemiBold : FontWeights.Normal });
                if (rest.Length > 0) t.Inlines.Add(new System.Windows.Documents.Run(" — " + rest));
                if (e.Page > 0) t.Inlines.Add(new System.Windows.Documents.Run("  · tr. " + e.Page) { FontSize = 11 });
                Theme.Ref(t, TextBlock.ForegroundProperty, Theme.Fg);
                t.MouseLeftButtonUp += (s, ev) => _h.Open?.Invoke(hit);
                var dp = new DockPanel { Margin = new Thickness(4 + (e.Level - 1) * 18, 1, 0, 1) };
                DockPanel.SetDock(box, Dock.Left);
                dp.Children.Add(box);
                dp.Children.Add(t);
                _results.Children.Add(dp);
            }
            _fileInfo = $"{entries.Count} mục — bấm dòng để mở file, tích để gửi CAD / tạo quy tắc";
            UpdateButtons();
        }

        private static string Preview(string text)
        {
            string t = (text ?? "").Trim();
            return t.Length == 0 ? null : (t.Length > 600 ? t.Substring(0, 600) + "…" : t);
        }

        public string OutlineShownFor { get; private set; }
        public int OutlineRowsForTest => _rows.Count;

        private List<SearchHit> Checked() => _byKeyword ? CheckedPassages() : _rows.Where(r => r.box.IsChecked == true).Select(r => r.hit).ToList();

        private void UpdateButtons()
        {
            int n = Checked().Count;
            ShowInfo();
            _send.IsEnabled = _rules.IsEnabled = n > 0;
            _send.Content = n > 0 ? $"Gửi cho CAD ({n})" : "Gửi cho CAD";
            _rules.Content = n > 0 ? $"Tạo quy tắc ({n})" : "Tạo quy tắc";
        }

        /// <summary>Test: hiện kết quả như sau một lần tìm (không chạy luồng nền).</summary>
        public void ShowForTest(FolderSearch.Result r, string q) { _box.Text = q; _typing.Stop(); Show(r, q); }

        /// <summary>Test: tích các dòng theo thứ tự.</summary>
        public void CheckForTest(params int[] rows)
        {
            foreach (var i in rows) _rows[i].box.IsChecked = true;
            UpdateButtons();
        }

        public bool SendEnabledForTest => _send.IsEnabled;
        public void ClickSendForTest() => _send.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        public void ClickRulesForTest() => _rules.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        public IReadOnlyList<string> MeaningsShownForTest => _meaningBoxes.Keys.ToList();
        public string MeaningNoteForTest => _meaningNote.Text;
        public void PumpUntil(Func<bool> done, int ms = 3000)
        {
            var end = DateTime.UtcNow.AddMilliseconds(ms);
            while (!done() && DateTime.UtcNow < end)
            {
                var frame = new DispatcherFrame();
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
                Thread.Sleep(10);
            }
        }
    }

    /// <summary>Hộp nhập một dòng (tên dự án, tên bộ quy tắc).</summary>
    public sealed class TextPrompt : Window
    {
        private readonly TextBox _box;
        public string Value => _box.Text.Trim();

        public TextPrompt(string title, string label, string value, string okText = "OK")
        {
            Title = "ClaudeCAD — " + title;
            Width = 400; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; Topmost = true; ShowInTaskbar = false;
            var root = new StackPanel { Margin = new Thickness(14) };
            root.Children.Add(new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });
            _box = new TextBox { Text = value ?? "", Margin = new Thickness(0, 0, 0, 10) };
            root.Children.Add(_box);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var ok = new Button { Content = okText, IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(8, 2, 8, 2) };
            ok.Click += (s, e) => { if (Value.Length > 0) DialogResult = true; };
            buttons.Children.Add(ok);
            buttons.Children.Add(new Button { Content = "Hủy", IsCancel = true, MinWidth = 70, Padding = new Thickness(8, 2, 8, 2) });
            root.Children.Add(buttons);
            Content = root;
            Loaded += (s, e) => { _box.Focus(); _box.SelectAll(); };
        }
    }
}
