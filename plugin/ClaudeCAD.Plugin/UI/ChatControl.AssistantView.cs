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
    // ChatControl, part: AssistantView: one assistant turn (text, tool steps, plan progress, cards, buttons).
    public sealed partial class ChatControl
    {
        // ================================================================= one assistant turn

        private sealed class AssistantView
        {
            private readonly ChatControl _owner;
            private readonly StringBuilder _text = new StringBuilder();
            private readonly MarkdownView _md = new MarkdownView();
            private readonly Category _toolsCat;
            private readonly StackPanel _toolRows = new StackPanel();
            private readonly List<(ToolLogEntry entry, TextBlock row)> _tools = new List<(ToolLogEntry, TextBlock)>();
            private readonly WrapPanel _actions = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            private readonly StackPanel _cards = new StackPanel();
            private readonly StackPanel _changes = new StackPanel();
            private readonly StackPanel _prompts = new StackPanel();
            private readonly string _userText;
            private readonly DispatcherTimer _renderTimer;
            private Button _undo;
            private bool _dirty;

            public Border Root { get; }

            public AssistantView(ChatControl owner)
            {
                _owner = owner;
                _userText = owner._lastUserText ?? "";
                _md.FontSize = owner.FontSize;
                _md.HandleLinkClicked += h => owner.ZoomRequested?.Invoke(h);
                _toolsCat = new Category("Thao tác", _toolRows, expanded: false) { Visibility = Visibility.Collapsed };
                var stack = new StackPanel();
                // ⤢ ở dòng tên, ở hàng nút cuối tin và theo khi cuộn: hiện khi câu trả lời có bảng hoặc cao quá nửa vùng trò chuyện (FB-9)
                var speaker = new Grid();
                speaker.Children.Add(SpeakerLabel("CAD"));
                _expand = owner.ExpandButton();
                _expand.Visibility = Visibility.Collapsed;
                _expandEnd = owner.ExpandButton("expand-end");
                _expandEnd.Margin = new Thickness(0, 0, 6, 0);
                void OpenBig() => owner.OpenAnswer(this, _text.ToString(), v => _big = v);
                _expand.Click += (s, e) => OpenBig();
                _expandEnd.Click += (s, e) => OpenBig();
                _md.SetValue(ExpandTargetProperty, new ExpandTarget { Open = OpenBig, Can = () => _expand.Visibility == Visibility.Visible, Refresh = UpdateExpand });
                speaker.Children.Add(_expand);
                stack.Children.Add(speaker);
                _md.SizeChanged += (s, e) => UpdateExpand();
                _planRows = new StackPanel();
                _planBar = new Grid { Height = 3, Margin = new Thickness(0, 0, 0, 3) };
                _planBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0, GridUnitType.Star) });
                _planBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var fill = new Border();
                Theme.Ref(fill, Border.BackgroundProperty, Theme.Accent);
                var rest = new Border();
                Theme.Ref(rest, Border.BackgroundProperty, Theme.Border);
                Grid.SetColumn(rest, 1);
                _planBar.Children.Add(fill);
                _planBar.Children.Add(rest);
                var planBody = new StackPanel();
                planBody.Children.Add(_planBar);
                planBody.Children.Add(_planRows);
                _planCat = new Category("Bước", planBody, expanded: true) { Visibility = Visibility.Collapsed };
                stack.Children.Add(_planCat.Root);
                stack.Children.Add(_toolsCat.Root);
                stack.Children.Add(_md);
                stack.Children.Add(_cards);
                stack.Children.Add(_changes);
                stack.Children.Add(_actions);
                stack.Children.Add(_prompts);
                // Flat, full width, a thin rule under it: a palette list entry, not a card.
                Root = new Border
                {
                    CornerRadius = Theme.Corner,
                    Padding = new Thickness(8, 4, 8, 5),
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Child = stack,
                    Tag = this,
                };
                // bấm đúp vào chỗ trống quanh tin; trong phần chữ thì bấm đúp vẫn là chọn từ để chép
                Root.MouseLeftButtonDown += (s, e) =>
                {
                    if (e.ClickCount != 2 || !ReferenceEquals(e.OriginalSource, Root) || _expand.Visibility != Visibility.Visible) return;
                    e.Handled = true;
                    OpenBig();
                };
                Theme.Ref(Root, Border.BackgroundProperty, Theme.AssistantBg);
                Theme.Ref(Root, Border.BorderBrushProperty, Theme.Border);
                _renderTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(RenderPace.FastMs) };
                _renderTimer.Tick += (s, e) => { _renderTimer.Stop(); if (_dirty) { _dirty = false; ShowTimed(); } };
            }

            private readonly Button _expand, _expandEnd;
            private MarkdownView _big;   // cửa sổ lớn đang mở của câu trả lời này
            private bool _table;

            private double _showMs;   // what the last redraw cost, layout included

            private void ShowTimed()
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                Show();
                // WPF lays the new text out afterwards, before anything of Loaded priority runs
                Root.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => _showMs = sw.Elapsed.TotalMilliseconds));
            }

            private void Show()
            {
                string text = _text.ToString();
                _md.Markdown = text;
                if (_big != null) _owner.AnswerChanged(this, _big, text);
                _table = TableColumns(text) > 0;
                UpdateExpand();
            }

            private void UpdateExpand()
            {
                bool show = _text.Length > 0 && (_table || _owner.IsTall(_md.ActualHeight));
                _expand.Visibility = _expandEnd.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                _md.Margin = new Thickness(0, 0, show ? 8 : 0, 0);   // cùng với lề của tin là đủ chỗ cho icon khi khung chat hẹp
            }

            public void AddCard(UIElement card) => _cards.Children.Add(card);

            /// <summary>Number of tool calls of this turn so far (the busy line shows it).</summary>
            public int ToolCount => _tools.Count;

            public void Append(string delta)
            {
                _text.Append(delta);
                _dirty = true;
                if (_renderTimer.IsEnabled) return; // throttled re-render while streaming, slower for a long answer (FB-5)
                _renderTimer.Interval = TimeSpan.FromMilliseconds(RenderPace.NextMs(_text.Length, _showMs));
                _renderTimer.Start();
            }

            public void Flush()
            {
                _renderTimer.Stop();
                Show();
                _dirty = false;
            }

            public void Rerender()
            {
                _md.FontSize = _owner.FontSize;
                _md.Render();
            }

            private bool _live, _settled;
            private readonly Category _planCat;
            private readonly StackPanel _planRows;
            private readonly Grid _planBar;
            private List<string> _planSteps;
            private int _planStep;
            private string _planNote;
            private bool? _planClean;

            /// <summary>Current step (1-based) and number of steps, 0 when the turn reports no steps.</summary>
            internal (int step, int total) Progress => (_planStep, _planSteps?.Count ?? 0);

            /// <summary>
            /// The approved plan as ✓ done / ● now / ○ not yet, with a 3 px bar of the finished steps. Only what
            /// Claude reported: the step it is starting, never a guessed percentage.
            /// </summary>
            public void SetProgress(List<string> steps, int step, string note)
            {
                if (_planClean != null) return; // the turn is over
                _planSteps = steps.ToList();
                _planStep = step;
                _planNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
                if (_planCat.Visibility != Visibility.Visible) _toolsCat.Collapse(); // first report: the steps take over
                _planCat.Visibility = Visibility.Visible;
                _planCat.Expand();
                PaintPlan();
            }

            /// <summary>End of the turn: the step in progress is done if Claude finished cleanly, else marked unfinished.</summary>
            public void SettleProgress(bool clean)
            {
                if (_planSteps == null || _planClean != null) return;
                _planClean = clean;
                PaintPlan();
                _planCat.Collapse();
            }

            private void PaintPlan()
            {
                int n = _planSteps.Count;
                _planRows.Children.Clear();
                for (int i = 1; i <= n; i++)
                {
                    string name = _planSteps[i - 1];
                    string state, text, color;
                    if (i < _planStep || (i == _planStep && _planClean == true)) { state = "done"; text = "✓ " + name; color = Theme.OkFg; }
                    else if (i == _planStep && _planClean == false) { state = "stopped"; text = "○ " + name + " — dừng giữa chừng"; color = Theme.WarnFg; }
                    else if (i == _planStep) { state = "now"; text = "● " + name + (_planNote != null ? " — " + _planNote : ""); color = Theme.Fg; }
                    else { state = "later"; text = "○ " + name; color = Theme.MutedFg; }
                    var row = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 11, Margin = new Thickness(14, 0, 0, 1), Tag = "plan-" + state };
                    if (state == "now") row.FontWeight = FontWeights.SemiBold;
                    Theme.Ref(row, TextBlock.ForegroundProperty, color);
                    _planRows.Children.Add(row);
                }
                int done = _planStep - 1 + (_planClean == true ? 1 : 0);
                _planBar.ColumnDefinitions[0].Width = new GridLength(done, GridUnitType.Star);
                _planBar.ColumnDefinitions[1].Width = new GridLength(n - done, GridUnitType.Star);
                _planBar.ToolTip = $"{done}/{n} bước đã xong";
                string cur = n > 0 ? _planSteps[_planStep - 1] : "";
                _planCat.SetTitle(_planClean == null ? $"Bước {_planStep}/{n}: {cur}"
                    : _planClean == true ? $"Đã làm {done}/{n} bước" + (done < n ? $" · dừng sau bước {_planStep}" : "")
                    : $"Dừng ở bước {_planStep}/{n}: {cur}");
            }

            /// <summary>
            /// Tool activity (feature 12) as a step list (screen D): while the turn runs the group is open and
            /// reads "Đang làm · bước 3: Vẽ tường"; each step is one row, ✓ done, ● running, ⚠ error. The same
            /// tool called several times in a row is one step "×46", so a wall of LINE calls stays one line.
            /// Steps that have not started are not shown: the plugin does not know them, and no % is made up.
            /// </summary>
            public void AddTool(ToolLogEntry e)
            {
                _toolsCat.Visibility = Visibility.Visible;
                // with plan steps on screen the commands stay folded under them (screen D: "Xem chi tiết lệnh")
                if (!_live && !_settled) { _live = true; if (_planSteps == null) _toolsCat.Expand(); }
                TextBlock row = null;
                if (e.State != "running")
                {
                    var idx = _tools.FindIndex(t => t.entry.State == "running" && t.entry.Tool == e.Tool);
                    if (idx >= 0)
                    {
                        row = _tools[idx].row;
                        _tools[idx] = (e, row);
                    }
                }
                if (row == null)
                {
                    var last = _tools.Count > 0 ? _tools[_tools.Count - 1] : default;
                    if (last.row != null && last.entry.Tool == e.Tool && last.entry.State != "error") row = last.row;
                    else
                    {
                        row = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11, Margin = new Thickness(14, 0, 0, 1) };
                        _toolRows.Children.Add(row);
                    }
                    _tools.Add((e, row));
                }
                Paint(row);
                UpdateHeader();
            }

            /// <summary>Number of steps (rows) so far.</summary>
            internal int StepCount => _toolRows.Children.Count;

            private void Paint(TextBlock row)
            {
                var group = _tools.Where(t => t.row == row).Select(t => t.entry).ToList();
                var e = group[group.Count - 1];
                string label = ToolLabels.Describe(e.Tool);
                string times = group.Count > 1 ? " ×" + group.Count : "";
                long ms = group.Sum(g => g.Ms);
                if (group.Any(g => g.State == "running"))
                {
                    row.Text = _settled ? $"○ {label}{times} — chưa xong" : $"● {label}{times} — đang chạy";
                    row.Tag = "running";
                    Theme.Ref(row, TextBlock.ForegroundProperty, _settled ? Theme.MutedFg : Theme.Fg);
                }
                else if (e.State == "error")
                {
                    row.Text = $"⚠ {label}{times} — {ErrorText.ForStep(e.Error)} ({ms} ms)";
                    row.Tag = "error";
                    Theme.Ref(row, TextBlock.ForegroundProperty, Theme.ErrorFg);
                }
                else
                {
                    row.Text = $"✓ {label}{times}{(string.IsNullOrEmpty(e.Summary) ? "" : " — " + e.Summary)} ({ms} ms)";
                    row.Tag = "done";
                    Theme.Ref(row, TextBlock.ForegroundProperty, Theme.OkFg);
                }
            }

            private void UpdateHeader()
            {
                if (_live)
                {
                    var cur = _tools.Count > 0 ? ToolLabels.Describe(_tools[_tools.Count - 1].entry.Tool) : "";
                    _toolsCat.SetTitle($"Đang làm · bước {StepCount}: {cur}");
                    return;
                }
                int errors = _tools.Count(t => t.entry.State == "error");
                long ms = _tools.Sum(t => t.entry.Ms);
                _toolsCat.SetTitle($"Thao tác ({_tools.Count}{(errors > 0 ? $", {errors} lỗi" : "")}) · {ms / 1000.0:0.0} s");
            }

            /// <summary>The turn is over (finished, stopped or failed): back to the folded "Thao tác (N)" summary.</summary>
            public void Settle()
            {
                if (_settled) return;
                _settled = true;
                bool wasLive = _live;
                _live = false;
                foreach (TextBlock row in _toolRows.Children) Paint(row);
                UpdateHeader();
                if (wasLive) _toolsCat.Collapse();
            }

            public void Finish(ChatEntry e, bool canUndo, bool canSaveMacro = false)
            {
                SettleProgress(true); // no-op when the controller already said how the turn ended
                Settle();
                _text.Clear();
                _text.Append(e.Text ?? "");
                Flush();
                _actions.Children.Clear();
                ShowChanges(e.Changes);
                ShowSelfCheck(e.SelfCheck);
                if (e.Handles.Count > 0)
                {
                    var view = SmallButton($"Xem kết quả ({e.Handles.Count})", "Zoom tới và tô sáng các đối tượng vừa vẽ / sửa");
                    view.Click += (s, a) => _owner.ZoomRequested?.Invoke(e.Handles);
                    _actions.Children.Add(view);
                }
                _undo = SmallButton("Hoàn tác lượt này", "Hoàn tác toàn bộ thay đổi của lượt này (một lệnh U)");
                _undo.Click += (s, a) => { _undo.IsEnabled = false; _owner.UndoTurnRequested?.Invoke(); };
                _actions.Children.Add(_undo);
                SetUndo(canUndo);
                var copy = SmallButton("Copy", "Copy câu trả lời");
                copy.Click += (s, a) => SafeCopy(MarkdownLite.ToPlainText(e.Text ?? ""));
                _actions.Children.Add(copy);
                _actions.Children.Add(_expandEnd);
                if (canSaveMacro)
                {
                    var save = SmallButton("💾 Lưu macro", "Lưu các thao tác vẽ của lượt này để chạy lại sau mà không cần CAD (không tốn token)");
                    save.Click += (s, a) =>
                    {
                        save.IsEnabled = false;
                        var first = _userText.Replace("\r", " ").Replace("\n", " ").Trim();
                        _prompts.Children.Add(_owner.InlinePrompt("Tên macro:", first.Length > 40 ? first.Substring(0, 40).TrimEnd() : first, "Lưu",
                            name => { save.Content = "✓ Đã lưu macro"; _owner.MacroSaveRequested?.Invoke(e, name); },
                            () => save.IsEnabled = true));
                    };
                    _actions.Children.Add(save);
                }
            }

            /// <summary>"Thêm 15 · Sửa 3 · Xóa 0" with one clickable row per kind and layer.</summary>
            private void ShowChanges(ChangeSummary c)
            {
                _changes.Children.Clear();
                if (c == null || c.IsEmpty) return;
                var box = new StackPanel();
                var head = new TextBlock { Text = "Thay đổi: " + c.Headline, FontWeight = FontWeights.SemiBold, FontSize = 11 };
                Theme.Ref(head, TextBlock.ForegroundProperty, Theme.Fg);
                box.Children.Add(head);
                foreach (var r in c.Rows.Take(8))
                {
                    var row = new TextBlock { Text = $"• {ChangeSummary.KindLabel(r.Kind)} {r.Count} trên {r.Layer}", FontSize = 11, Margin = new Thickness(6, 1, 0, 0) };
                    if (r.Kind != "erased" && r.Handles.Count > 0)
                    {
                        Theme.Ref(row, TextBlock.ForegroundProperty, Theme.LinkFg);
                        row.Cursor = Cursors.Hand;
                        row.ToolTip = "Bấm để xem trên bản vẽ";
                        var hs = r.Handles;
                        row.MouseLeftButtonUp += (s, a) => _owner.ZoomRequested?.Invoke(hs);
                    }
                    else Theme.Ref(row, TextBlock.ForegroundProperty, Theme.MutedFg);
                    box.Children.Add(row);
                }
                if (c.Rows.Count > 8)
                {
                    var more = MutedText($"… và {c.Rows.Count - 8} dòng nữa");
                    more.FontSize = 11;
                    more.Margin = new Thickness(6, 1, 0, 0);
                    box.Children.Add(more);
                }
                var b = new Border { Child = box, BorderThickness = new Thickness(1), CornerRadius = Theme.Corner, Padding = new Thickness(8, 3, 8, 4), Margin = new Thickness(0, 4, 0, 0) };
                Theme.Ref(b, Border.BackgroundProperty, Theme.CardBg);
                Theme.Ref(b, Border.BorderBrushProperty, Theme.Border);
                _changes.Children.Add(b);
            }

            /// <summary>
            /// "Tự kiểm" card (docs/ke-hoach-tu-kiem.md): the last verify_drawing of the turn — ✓ clean or ✗ with the
            /// issues still open, each clickable, and one button that selects every object with an issue.
            /// </summary>
            private void ShowSelfCheck(SelfCheckSummary c)
            {
                if (c == null) return;
                var box = new StackPanel();
                var headRow = new StackPanel { Orientation = Orientation.Horizontal };
                var mark = new TextBlock { Text = c.Ok ? "✓" : "✗", FontWeight = FontWeights.Bold, FontSize = 12, Margin = new Thickness(0, 0, 5, 0) };
                Theme.Ref(mark, TextBlock.ForegroundProperty, c.Ok ? Theme.OkFg : Theme.ErrorFg);
                headRow.Children.Add(mark);
                var head = new TextBlock { Text = c.Headline, FontWeight = FontWeights.SemiBold, FontSize = 11, TextWrapping = TextWrapping.Wrap };
                Theme.Ref(head, TextBlock.ForegroundProperty, Theme.Fg);
                headRow.Children.Add(head);
                box.Children.Add(headRow);
                foreach (var i in c.Items.Take(6))
                {
                    var row = new TextBlock { Text = "• " + i.Message, FontSize = 11, Margin = new Thickness(6, 1, 0, 0), TextWrapping = TextWrapping.Wrap };
                    if (i.Handles.Count > 0)
                    {
                        Theme.Ref(row, TextBlock.ForegroundProperty, Theme.LinkFg);
                        row.Cursor = Cursors.Hand;
                        row.ToolTip = $"{VerifyRules.Label(i.Code)} ({i.Code}) — bấm để xem trên bản vẽ";
                        var hs = i.Handles;
                        row.MouseLeftButtonUp += (s, a) => _owner.ZoomRequested?.Invoke(hs);
                    }
                    else Theme.Ref(row, TextBlock.ForegroundProperty, Theme.MutedFg);
                    box.Children.Add(row);
                }
                int rest = c.Remaining - Math.Min(6, c.Items.Count);
                if (rest > 0)
                {
                    var more = MutedText($"… và {rest} lỗi nữa");
                    more.FontSize = 11;
                    more.Margin = new Thickness(6, 1, 0, 0);
                    box.Children.Add(more);
                }
                var all = c.AllHandles();
                if (!c.Ok && all.Count > 0)
                {
                    var pick = SmallButton($"Chọn đối tượng lỗi ({all.Count})", "Zoom tới và chọn sẵn mọi đối tượng còn lỗi trong bản vẽ (Esc để bỏ chọn)");
                    pick.Margin = new Thickness(0, 4, 0, 0);
                    pick.HorizontalAlignment = HorizontalAlignment.Left;
                    pick.Click += (s, a) => _owner.ZoomRequested?.Invoke(all);
                    box.Children.Add(pick);
                }
                var b = new Border { Child = box, BorderThickness = new Thickness(1), CornerRadius = Theme.Corner, Padding = new Thickness(8, 3, 8, 4), Margin = new Thickness(0, 4, 0, 0) };
                Theme.Ref(b, Border.BackgroundProperty, Theme.CardBg);
                Theme.Ref(b, Border.BorderBrushProperty, c.Ok ? Theme.Border : Theme.ErrorFg);
                b.Tag = "selfcheck";
                _changes.Children.Add(b);
            }

            public void SetUndo(bool available)
            {
                if (_undo == null) return;
                _undo.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
                _undo.IsEnabled = available;
            }
        }
    }
}
