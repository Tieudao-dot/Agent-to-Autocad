using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    // ChatControl, part: popup hỏi khi lượt dừng chờ người dùng (FB-10, docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md mục 20).
    public sealed partial class ChatControl
    {
        private sealed class PendingAsk
        {
            public Func<AskView> View;
            /// <summary>Còn chờ trả lời không (đã bấm ở thẻ hay ở popup thì thôi).</summary>
            public Func<bool> Open;
            /// <summary>Không bắt buộc (bản nháp skill, chuẩn bản vẽ gốc…): hỏi sau các câu bắt buộc, có "Để sau".</summary>
            public bool Optional;
            /// <summary>Đoạn chat (tab) đã hỏi câu này.</summary>
            public string Tab;
            /// <summary>Đã trả lời, đang chờ tới lượt tab đó.</summary>
            public bool Sent;
            /// <summary>Tab khác đã sửa bản vẽ trong lúc câu này chờ.</summary>
            public bool Stale;
            public bool Live => !Sent && Open();
        }

        private PendingAsk _ask;
        /// <summary>Các câu khác còn chờ: trả lời xong câu này thì hiện câu kế.</summary>
        private readonly List<PendingAsk> _askQueue = new List<PendingAsk>();
        private AskWindow _askWindow;
        private Button _askBar;

        /// <summary>Popup vừa hiện (tiêu đề, câu hỏi): bộ điều khiển nháy taskbar / báo Windows khi AutoCAD ở nền.</summary>
        public event Action<string, string> AskShown;

        private const string WaitingText = "⏸ Đang chờ cậu trả lời";

        /// <summary>
        /// Thẻ có nút (xác nhận, kế hoạch, trái quy tắc) thành câu hỏi trên popup. Nút trên popup bấm hộ CHÍNH nút của thẻ, nên hai
        /// nơi luôn cùng một kết quả. Đang chạy lượt thì chờ lượt dừng hẳn mới hiện.
        /// </summary>
        /// <param name="rows">Phần giải thích ở trên (đọc lúc mở popup nên bổ sung sau được).</param>
        /// <param name="closes">Các nút mà bấm xong là hết câu hỏi (null = mọi nút); khác null thì câu này không bắt buộc.</param>
        private void AskByCard(string glyph, string title, string text, string why, List<AskRow> rows, List<string> handles, Button[] closes, params (Button button, string label, string detail)[] buttons)
        {
            PendingAsk p = null;
            bool later = false;
            bool Open() => !later && (closes ?? buttons.Select(b => b.button)).Any(b => b.IsEnabled);
            p = new PendingAsk
            {
                Open = Open,
                Optional = closes != null,
                View = () =>
                {
                    var v = new AskView { Glyph = glyph, Title = title, Text = text, Why = why, ZoomRow = h => ZoomRequested?.Invoke(h) };
                    if (rows != null && rows.Count > 0) v.Top.Add(new AskSection { Rows = rows });
                    foreach (var b in buttons.Where(x => x.button.IsEnabled))
                        v.Options.Add((b.label, b.detail, () => Answer(p, () =>
                        {
                            b.button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                            if (!Open() && _ask == p) NextAsk();
                        })));
                    if (closes != null) v.Options.Add(("Để sau", "Thẻ vẫn còn trong khung chat", () => { later = true; NextAsk(p); }));
                    v.Other = t => SendTyped(t, p);
                    if (handles != null && handles.Count > 0) v.Zoom = () => ZoomRequested?.Invoke(handles);
                    return v;
                },
            };
            foreach (var b in buttons) b.button.IsEnabledChanged += (s, e) => { if (_ask == p && !Open()) NextAsk(); };
            StartAsk(p);
        }

        /// <summary>Thẻ + popup một câu hỏi của plugin với vài lựa chọn; chọn một cái là xong câu.</summary>
        public void AddChoice(string glyph, string title, string text, List<AskRow> rows, params (string label, string detail, Action pick)[] options) => Ui(() =>
        {
            ExpandForDecision();
            var stack = new StackPanel();
            stack.Children.Add(IconLine(glyph, Theme.WarnFg, title, true));
            var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8, 2, 0, 0) };
            Theme.Ref(t, TextBlock.ForegroundProperty, Theme.Fg);
            stack.Children.Add(t);
            var row = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            var buttons = new List<(Button button, string label, string detail)>();
            foreach (var o in options)
            {
                var b = new Button { Content = o.label, Tag = "choice", ToolTip = o.detail.Length > 0 ? o.detail : null, Padding = new Thickness(12, 2, 12, 2), Margin = new Thickness(0, 0, 6, 4) };
                b.Click += (s, e) =>
                {
                    foreach (var x in buttons) { x.button.IsEnabled = false; _openConfirmButtons.Remove(x.button); }
                    o.pick();
                };
                buttons.Add((b, o.label, o.detail));
                _openConfirmButtons.Add(b);
                row.Children.Add(b);
            }
            stack.Children.Add(row);
            PlaceCard(Card(stack, "choice"));
            AskByCard(glyph, title, text, "", rows, null, null, buttons.ToArray());
        });

        /// <summary>ask_user: CAD thiếu thông tin / gặp hai điều khoản mâu thuẫn. Hỏi lần lượt, xong câu cuối gửi một tin.</summary>
        /// <param name="answered">khác null: câu hỏi của plugin, chỉ chọn trong các đáp án, trả lời xong thì gọi hàm này thay vì gửi tin.</param>
        public void AddAskCard(QuestionFlow flow, Action<QuestionFlow> answered = null) => Ui(() =>
        {
            ExpandForDecision();
            var stack = new StackPanel();
            stack.Children.Add(IconLine("❓", Theme.WarnFg, flow.Items.Count > 1 ? $"CAD cần cậu trả lời {flow.Items.Count} câu" : "CAD cần cậu trả lời", true));
            int n = 0;
            foreach (var q in flow.Items)
            {
                var t = new TextBlock { Text = (flow.Items.Count > 1 ? ++n + ". " : "") + q.Text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8, 2, 0, 0) };
                Theme.Ref(t, TextBlock.ForegroundProperty, Theme.Fg);
                stack.Children.Add(t);
            }
            var reply = new Button { Content = "Trả lời", Tag = "ask-open", ToolTip = "Mở popup để trả lời từng câu; hoặc gõ thẳng câu trả lời vào ô nhập", Padding = new Thickness(12, 2, 12, 2), Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, FontWeight = FontWeights.SemiBold };
            reply.Click += (s, e) => ShowAsk(false, true);
            stack.Children.Add(reply);
            _openConfirmButtons.Add(reply);   // gõ trả lời ở ô nhập: thẻ tự khóa như các thẻ khác
            PlaceCard(Card(stack, "ask"));

            PendingAsk p = null;
            void Next()
            {
                if (!flow.Done) { RefreshAsk(p); return; }
                string message = flow.Message();
                NextAsk(p);
                reply.IsEnabled = false;
                _openConfirmButtons.Remove(reply);
                if (answered != null) Answer(p, () => answered(flow)); else SendRequested?.Invoke(new ComposedMessage { Text = message, TabId = p.Tab, Answers = true });
            }
            p = new PendingAsk
            {
                Open = () => reply.IsEnabled && !flow.Done,
                View = () =>
                {
                    var q = flow.Current;
                    var v = new AskView { Counter = flow.Counter, Text = q.Text, Why = q.Why, ZoomRow = h => ZoomRequested?.Invoke(h) };
                    if (flow.Context.Length > 0) v.Top.Add(new AskSection { Markdown = flow.Context });
                    if (flow.Index > 0) v.Top.Add(new AskSection { Rows = flow.Items.Take(flow.Index).Select(x => new AskRow($"✓ {x.Text} → {x.Answer}", muted: true)).ToList() });
                    for (int i = 0; i < q.Options.Count; i++)
                    {
                        var o = q.Options[i];
                        v.Options.Add((o.Label + (i == 0 && q.Options.Count > 1 && answered == null ? "  (đề xuất)" : ""), o.Detail, () => { if (flow.Answer(o.Label)) Next(); }));
                    }
                    if (answered == null) v.Other = t => { if (!flow.Answer(t)) return false; Next(); return true; };
                    if (q.Handles.Count > 0) v.Zoom = () => ZoomRequested?.Invoke(q.Handles);
                    if (flow.Index > 0) v.Back = () => { if (flow.Back()) RefreshAsk(p); };
                    return v;
                },
            };
            StartAsk(p);
        });

        private bool SendTyped(string text, PendingAsk p)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            EndAsksOf(p.Tab);
            SendRequested?.Invoke(new ComposedMessage { Text = text.Trim(), TabId = p.Tab });
            return true;
        }

        private void StartAsk(PendingAsk p)
        {
            if (p.Tab == null) p.Tab = _engineTab;
            if (_ask != null && !_ask.Live) { _ask = null; }
            // câu bắt buộc chen lên trước câu không bắt buộc
            if (_ask == null) _ask = p;
            else if (Held(p) && !Held(_ask)) _askQueue.Add(p);   // popup đang là câu của tab khác: để yên, hết lượt mới tới câu này
            else if (_ask.Optional && !p.Optional) { _askQueue.Insert(0, _ask); _ask = p; }
            else { int at = p.Optional ? _askQueue.Count : _askQueue.TakeWhile(x => !x.Optional).Count(); _askQueue.Insert(at, p); }
            if (Held(p)) return;
            if (_ask == p) ShowAsk(true); else ShowWaiting();
        }

        /// <summary>Câu đang hiện đã xong: sang câu kế còn chờ, hết thì đóng popup. Đang chạy lượt (câu trả lời vừa gửi đi) thì để hết lượt.</summary>
        /// <param name="done">câu vừa xong; đang hiện câu khác thì chỉ bỏ nó khỏi hàng. null = câu đang hiện.</param>
        private void NextAsk(PendingAsk done = null)
        {
            var ended = done ?? _ask;
            if (ended?.Tab != null && !ended.Optional) AskEnded?.Invoke(ended.Tab);
            if (done != null && _ask != done) { _askQueue.Remove(done); ShowWaiting(); return; }
            _ask = null;
            _askQueue.RemoveAll(x => !x.Live);
            _ask = _askQueue.FirstOrDefault(x => !Held(x)) ?? _askQueue.FirstOrDefault();
            if (_ask != null) _askQueue.Remove(_ask);
            if (_ask != null && !Held(_ask)) { ShowAsk(false); return; }
            CloseAskWindow();
        }

        /// <summary>Lượt vừa dừng: còn câu chờ thì hiện popup.</summary>
        private void AskAfterTurn()
        {
            if (_ask == null || !_ask.Live) { if (_ask != null || _askQueue.Count > 0) NextAsk(); return; }
            if (_askWindow == null) { ShowAsk(true); return; }
            // popup đang là câu của luồng khác: để yên, nhưng vẫn báo có thêm câu mới
            RefreshAsk(_ask);
            ShowWaiting();
            var fresh = _askQueue.FirstOrDefault(x => x.Tab == _engineTab && x.Live);
            if (fresh == null) return;
            var view = ViewOf(fresh);
            AskShown?.Invoke(view.Title, view.Notice.Length > 0 ? view.Notice : view.Text);
        }

        private void ShowAsk(bool announce, bool byUser = false)
        {
            if (_ask == null || Held(_ask)) return;
            if (!_ask.Live) { NextAsk(); return; }
            var view = ViewOf(_ask);
            if (_askWindow == null && _asking != null && _asking != this && _asking._askWindow != null)
            {
                if (!byUser && !(_asking._ask?.Optional == true && !_ask.Optional))   // câu bắt buộc chen lên trước câu không bắt buộc của file khác
                {
                    // popup đang là câu của file khác: xếp sau, trả lời xong câu đó thì tới câu này
                    if (!_askNext.Contains(this)) _askNext.Add(this);
                    ShowWaiting();
                    if (announce) AskShown?.Invoke(view.Title, view.Notice.Length > 0 ? view.Notice : view.Text);
                    return;
                }
                var other = _asking;   // câu kia lùi lại sau
                if (!_askNext.Contains(other)) _askNext.Add(other);
                other.CloseAskWindow(false);
            }
            _asking = this;
            _askNext.Remove(this);
            try
            {
                if (_askWindow == null)
                {
                    var w = new AskWindow(Resources, FontFamily, FontSize);
                    w.Closed += (s, e) => { if (_askWindow != w) return; _askWindow = null; ShowWaiting(); NextFileAsk(); };
                    w.Set(view);
                    _askWindow = w;
                    ShowWindow(w);
                }
                else { _askWindow.Set(view); if (_askWindow.WindowState == WindowState.Minimized) _askWindow.WindowState = WindowState.Normal; if (!announce) _askWindow.Activate(); }
            }
            catch (Exception ex) { _askWindow = null; Logger.Warn("ask window: " + ex.Message); }   // thẻ trong khung chat vẫn trả lời được
            ShowWaiting();
            if (announce) AskShown?.Invoke(view.Title, view.Notice.Length > 0 ? view.Notice : view.Text);
        }

        /// <summary>Câu hỏi của tab đang làm đã xong hoặc không còn hiệu lực: đóng popup, bỏ trạng thái chờ. Câu của tab khác giữ nguyên.</summary>
        public void EndAsk() => EndAsksOf(_engineTab);

        private void EndAllAsks()
        {
            _ask = null;
            _askQueue.Clear();
            CloseAskWindow();
        }

        // popup câu hỏi: mỗi lúc một cái cho mọi file (mọi khung chat chạy trên cùng luồng giao diện)
        [ThreadStatic] private static ChatControl _asking;
        [ThreadStatic] private static List<ChatControl> _askWaiting;
        private static List<ChatControl> _askNext => _askWaiting ?? (_askWaiting = new List<ChatControl>());

        private void NextFileAsk()
        {
            if (_asking != this) return;
            _asking = null;
            while (_askNext.Count > 0)
            {
                var n = _askNext.FirstOrDefault(x => x._ask?.Optional == false) ?? _askNext[0];
                _askNext.Remove(n);
                if (n._ask == null || !n._ask.Live || n.Held(n._ask)) continue;
                n.ShowAsk(false);
                return;
            }
        }

        private void CloseAskWindow(bool next = true)
        {
            var w = _askWindow;
            _askWindow = null;
            if (w != null) try { w.Close(); } catch (InvalidOperationException) { }
            ShowWaiting();
            if (next) NextFileAsk();
        }

        /// <summary>Dòng trạng thái "đang chờ" và thanh nổi mở lại popup (khi popup đã bị đóng).</summary>
        private void ShowWaiting()
        {
            bool waiting = _ask != null && !Held(_ask) && _ask.Live;
            RefreshTabMarks();
            if (!_busy)
            {
                if (waiting) { _busyLine.Text = WaitingText; _busyLine.Visibility = Visibility.Visible; }
                else if (_busyLine.Text == WaitingText) _busyLine.Visibility = Visibility.Collapsed;
            }
            if (_askBar == null)
            {
                if (!waiting) return;
                _askBar = new Button { Content = "", Tag = "ask-bar", Padding = new Thickness(10, 4, 10, 5), Margin = new Thickness(8, 0, 8, 8), VerticalAlignment = VerticalAlignment.Bottom, BorderThickness = new Thickness(2), FontWeight = FontWeights.SemiBold };
                Theme.Ref(_askBar, BorderBrushProperty, Theme.WarnFg);
                _askBar.Click += (s, e) => ShowAsk(false, true);
                Grid.SetRow(_askBar, 1);
                _middle.Children.Add(_askBar);
            }
            _askBar.Content = $"❓ Có {1 + _askQueue.Count(x => x.Live && !Held(x))} câu hỏi đang chờ — bấm để trả lời";
            _askBar.Visibility = waiting && _askWindow == null ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>Một câu hỏi của tab này vừa xong: tin chuyển đang chờ câu đó có thể chạy.</summary>
        public event Action<string> AskEnded;

        // ---- test
        public AskWindow AskWindowForTest => _askWindow;
        public bool AskBarVisibleForTest => _askBar != null && _askBar.Visibility == Visibility.Visible;
        public string BusyLineForTest => _busyLine.Visibility == Visibility.Visible ? _busyLine.Text : "";
    }
}
