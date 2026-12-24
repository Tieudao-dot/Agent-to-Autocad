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
    // ChatControl, part: Conversation: transcript loading and window, user / assistant messages, step progress, tool rows, notes, error and confirmation cards.
    public sealed partial class ChatControl
    {
        // ================================================================= history rendering

        public void ClearHistory() => Ui(() => ClearHistoryCore(false));

        /// <param name="sameDrawing">đổi tab của cùng bản vẽ: câu hỏi đang chờ của các tab và popup làm xong vẫn dùng được.</param>
        private void ClearHistoryCore(bool sameDrawing)
        {
            if (!sameDrawing)
            {
                EndAllAsks();
                DetachDone();   // FB-14
            }
            EndPeekCore();
            RemoveReviewCard();
            CloseCardWindows();
            _messages.Children.Clear();
            _current = null;
            _lastAssistant = null;
            _lastEditButton = null;
            _openConfirmButtons.Clear();
            foreach (var t in _cardTimers) t.Stop(); // limit-card countdowns of removed cards (up to a week otherwise)
            _cardTimers.Clear();
            _toolStatus.Text = "";
        }

        /// <summary>Messages built when a conversation opens; older ones on "Xem thêm" (each reply is a rich-text block: 400 are slow).</summary>
        public const int TranscriptWindow = 60;

        /// <param name="undoLost">vì sao lượt cuối không hoàn tác được nữa (tab khác đã vẽ sau); null = không có gì để nói.</param>
        public void LoadTranscript(ChatTranscript t, bool canUndoLast, bool sameDrawing = false, string undoLost = null) => Ui(() =>
        {
            ClearHistoryCore(sameDrawing);
            _engineTab = t.TabId;
            RenderEntries(t, Math.Max(0, t.Entries.Count - TranscriptWindow));
            if (t.Entries.Count > 0) _lastAssistant?.SetUndo(canUndoLast, DrewLast(t) ? undoLost : null);
            ScrollToEnd(true);
            ShowWaiting();
        });

        private void RenderEntries(ChatTranscript t, int from)
        {
            if (t.Entries.Count == 0)
            {
                AddNote("Chào cậu! Gõ yêu cầu bằng tiếng Việt, ví dụ \"vẽ lưới trục 5x4 bước 4000\". Gõ / để chọn mẫu lệnh, Enter để gửi.");
                return;
            }
            AddNote($"Lịch sử chat của {(string.IsNullOrEmpty(t.DrawingName) ? "bản vẽ này" : t.DrawingName)} — {t.Entries.Count} mục. CAD vẫn nhớ ngữ cảnh cuộc chat.");
            if (from > 0) AppendMessage(MoreButton(t, from));
            foreach (var e in t.Entries.Skip(from)) RenderEntry(e);
        }

        private void RenderEntry(ChatEntry e)
        {
            switch (e.Role)
            {
                case "user": AddUserCore(e); break;
                case "assistant":
                    var v = NewAssistant();
                    foreach (var tl in e.Tools) v.AddTool(tl);
                    v.Finish(e, false);
                    break;
                case "error": AddNoteCore(e.Text, true); break;
                default: AddNoteCore(e.Text, false); break;
            }
        }

        private Button MoreButton(ChatTranscript t, int from)
        {
            var more = new Button { Content = $"Xem thêm {Math.Min(from, TranscriptWindow)} tin cũ hơn ({from} tin chưa hiện)", ToolTip = "Hiện thêm tin cũ của đoạn chat này; các thẻ và nút đang mở vẫn giữ nguyên", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 2, 0, 6), HorizontalAlignment = HorizontalAlignment.Center };
            more.Click += (s, e) => ShowOlder(t, more, from);
            return more;
        }

        /// <summary>
        /// "Xem thêm": the older messages are inserted where the button was. Nothing below is rebuilt, so open cards
        /// (confirmation, plan, usage limit), "Hoàn tác lượt này" / "Lưu macro" and a reply being written stay.
        /// </summary>
        private void ShowOlder(ChatTranscript t, Button more, int from)
        {
            if (more.Parent is StackPanel shown && shown != _messages) { OnPanel(shown, () => ShowOlder(t, more, from)); return; }   // đang xem tab khác
            int at = _messages.Children.IndexOf(more);
            if (at < 0) return;
            _messages.Children.RemoveAt(at);
            int newFrom = Math.Max(0, from - TranscriptWindow);
            var current = _current;
            var last = _lastAssistant;
            var lastUser = _lastUserText;
            var edit = _lastEditButton;
            var confirms = _openConfirmButtons.ToList();
            _openConfirmButtons.Clear();
            _current = null;
            _lastAssistant = null;
            _lastEditButton = null; // only the newest request keeps its "Sửa" button
            _insertAt = at;
            try
            {
                if (newFrom > 0) AppendMessage(MoreButton(t, newFrom));
                foreach (var e in t.Entries.Skip(newFrom).Take(Math.Max(0, from - newFrom))) RenderEntry(e);
                EndAssistantCore();
                _lastAssistant?.SetUndo(false);
                if (_lastEditButton != null) _lastEditButton.Visibility = Visibility.Collapsed;
            }
            finally
            {
                _insertAt = -1;
                _current = current;
                _lastAssistant = last;
                _lastUserText = lastUser;
                _lastEditButton = edit;
                _openConfirmButtons.Clear();
                _openConfirmButtons.AddRange(confirms);
            }
        }

        public void AddUserMessage(ChatEntry e) => Ui(() => { EndAsk(); SetCompactNote(null); AddUserCore(e); ScrollToEnd(true); });   // gõ trả lời ở ô nhập: câu đang chờ đã xong

        private void AddUserCore(ChatEntry e)
        {
            EndAssistantCore();
            _lastUserText = e.Text ?? "";
            foreach (var b in _openConfirmButtons) b.IsEnabled = false; // answered by typing instead
            _openConfirmButtons.Clear();
            var tb = new TextBox { Text = e.Text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Padding = new Thickness(0) };
            Theme.Ref(tb, ForegroundProperty, Theme.Fg);
            ForwardWheel(tb);
            var stack = new StackPanel();
            stack.Children.Add(SpeakerLabel(e.From == null ? "CẬU" : "✉ TỪ " + e.From.ToUpperInvariant()));
            stack.Children.Add(tb);
            var extras = new List<string>();
            if (e.SelectionCount > 0) extras.Add($"kèm {e.SelectionCount} đối tượng");
            if (e.ImageCount > 0) extras.Add($"kèm {e.ImageCount} ảnh");
            if (e.FileNames.Count > 0) extras.Add(e.FileNames.Count == 1 ? $"kèm file {e.FileNames[0]}" : $"kèm {e.FileNames.Count} file");
            if (e.Layers.Count > 0) extras.Add($"layer {LayerSelection.Label(e.Layers, 2)}");
            var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 3, 0, 0) };
            if (extras.Count > 0) { var x = MutedText(string.Join(" · ", extras) + "  "); x.FontSize = 11; footer.Children.Add(x); }
            var copy = SmallButton("Copy", "Copy tin nhắn");
            copy.Click += (s, a) => SafeCopy(e.Text);
            footer.Children.Add(copy);
            var saveTpl = SmallButton("☆ Mẫu", "Lưu tin nhắn này thành mẫu lệnh (gõ / để dùng lại)");
            saveTpl.Click += (s, a) =>
            {
                saveTpl.IsEnabled = false;
                var first = (e.Text ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
                var editor = InlinePrompt("Tên mẫu:", first.Length > 40 ? first.Substring(0, 40).TrimEnd() : first, "Lưu",
                    title => TemplateSaveRequested?.Invoke(title, e.Text), () => saveTpl.IsEnabled = true);
                stack.Children.Add(editor);
            };
            footer.Children.Add(saveTpl);
            var edit = SmallButton("Sửa", "Sửa và gửi lại (hoàn tác lượt trước nếu nó đã thay đổi bản vẽ)");
            edit.Click += (s, a) => EditLastRequested?.Invoke();
            footer.Children.Add(edit);
            if (_lastEditButton != null) _lastEditButton.Visibility = Visibility.Collapsed; // only the last request can be edited
            _lastEditButton = edit;
            edit.IsEnabled = !_busy;
            stack.Children.Add(footer);
            // Flat full-width block with a small speaker label, the way AutoCAD palettes list things —
            // no chat bubble, no right alignment.
            var border = new Border
            {
                CornerRadius = Theme.Corner,
                Padding = new Thickness(8, 4, 8, 5),
                Margin = new Thickness(0, 0, 0, 0),
                BorderThickness = new Thickness(0, 0, 0, 1),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Child = stack,
            };
            Theme.Ref(border, Border.BackgroundProperty, Theme.UserBg);
            Theme.Ref(border, Border.BorderBrushProperty, Theme.Border);
            AppendMessage(border);
        }

        public void BeginAssistant() => Ui(() =>
        {
            if (_current == null) { _current = NewAssistant(); ScrollToEnd(); }
        });

        private AssistantView NewAssistant()
        {
            var v = new AssistantView(this);
            AppendMessage(v.Root);
            _lastAssistant?.SetUndo(false);
            _lastAssistant = v;
            return v;
        }

        public void AppendAssistant(string delta) => Ui(() =>
        {
            if (string.IsNullOrEmpty(delta)) return;
            if (_current == null) _current = NewAssistant();
            _current.Append(delta);
            ScrollToEnd();
        });

        /// <summary>
        /// Step progress of the running turn (screen D): <paramref name="steps"/> are the steps of the plan the user
        /// approved (or that Claude declared), <paramref name="step"/> the 1-based step Claude is starting now.
        /// </summary>
        public void SetProgress(List<string> steps, int step, string note) => Ui(() =>
        {
            if (steps == null || steps.Count == 0) return;
            step = Math.Max(1, Math.Min(step, steps.Count));
            if (_current == null) _current = NewAssistant();
            _current.SetProgress(steps, step, note);
            _progressLabel = $"Bước {step}/{steps.Count}: {FirstLine(steps[step - 1], 40)}";
            if (_busy) UpdateBusyLine();
        });

        /// <summary>The turn is over: <paramref name="clean"/> = Claude finished it (no error, not stopped).</summary>
        public void EndProgress(bool clean) => Ui(() => _current?.SettleProgress(clean));

        public void UpdateTool(ToolLogEntry e) => Ui(() =>
        {
            if (_current == null) _current = NewAssistant();
            _current.AddTool(e);
        });

        /// <summary>Turn finished: final markdown, buttons "Xem kết quả" / "Hoàn tác lượt này".</summary>
        public void EndAssistant(ChatEntry e, bool canUndo, bool canSaveMacro = false) => Ui(() =>
        {
            if (_current == null) _current = NewAssistant();
            _current.Finish(e, canUndo, canSaveMacro);
            _current = null;
            if (_compact)
            {
                var line = FirstLine(e?.Text);
                SetCompactNote(line.Length > 0 ? "✓ Đã xong: " + line : "✓ Đã xong");
            }
            ScrollToEnd();
        });

        /// <summary>Removes the (empty) bubble of a turn that produced nothing.</summary>
        public void DiscardAssistant() => Ui(() =>
        {
            if (_current == null) return;
            _messages.Children.Remove(_current.Root);
            if (_lastAssistant == _current) _lastAssistant = null;
            _current = null;
        });

        private void EndAssistantCore()
        {
            if (_current != null) { _current.Flush(); _current.SettleProgress(false); _current.Settle(); _current = null; }
        }

        public void SetUndoAvailable(bool available) => Ui(() => { _lastAssistant?.SetUndo(available); DoneUndoChanged(available); });

        public void AddNote(string text, bool isError = false) => Ui(() => { AddNoteCore(text, isError); ScrollToEnd(); });

        private void AddNoteCore(string text, bool isError)
        {
            if (!isError && text != null && text.Length > LongNoteChars) { AppendMessage(LongNote(text)); return; }
            var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontStyle = FontStyles.Italic, Margin = new Thickness(4) };
            Theme.Ref(t, TextBlock.ForegroundProperty, isError ? Theme.ErrorFg : Theme.MutedFg);
            AppendMessage(t);
        }

        /// <summary>
        /// A message line the way AutoCAD reports things: a colored glyph (⊗ error, ⚠ warning) and plain
        /// text. The color sits on the glyph only — cards are not tinted red.
        /// </summary>
        private static DockPanel IconLine(string glyph, string glyphKey, string text, bool bold = false)
        {
            var line = new DockPanel();
            var g = new TextBlock { Text = glyph, FontSize = 13, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Top };
            Theme.Ref(g, TextBlock.ForegroundProperty, glyphKey);
            DockPanel.SetDock(g, Dock.Left);
            line.Children.Add(g);
            var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal };
            Theme.Ref(t, TextBlock.ForegroundProperty, Theme.Fg);
            line.Children.Add(t);
            return line;
        }

        /// <summary>Card frame shared by the error / sign-in / limit cards: neutral border, thin shadow.</summary>
        private static Border NoticeCard(UIElement child, object tag = null)
        {
            var b = new Border { Child = child, BorderThickness = new Thickness(1), CornerRadius = Theme.Corner, Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 4, 0, 4), Tag = tag, Effect = Theme.Shadow() };
            Theme.Ref(b, Border.BackgroundProperty, Theme.CardBg);
            Theme.Ref(b, Border.BorderBrushProperty, Theme.Border);
            return b;
        }

        private Border _compactCard;
        private Button _compactButton;

        /// <summary>
        /// Long conversation opened again, a failed compaction, too many pictures: a notice in the chat, not a dialog, with
        /// "Nén ngay". Only one such card at a time.
        /// </summary>
        public void AddCompactCard(string text) => Ui(() =>
        {
            RemoveCompactCardCore();
            var stack = new StackPanel();
            stack.Children.Add(IconLine("ⓘ", Theme.WarnFg, text));
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            var b = SmallButton("Nén ngay", "Tóm tắt phần hội thoại cũ để mỗi tin sau tốn ít token hơn. Khung chat vẫn hiện đủ lịch sử; CAD chỉ còn nhớ bản tóm tắt (thông số đã chọn vẫn giữ).");
            b.Click += (s, e) => { b.IsEnabled = false; CompactRequested?.Invoke(); };
            row.Children.Add(b);
            stack.Children.Add(row);
            _compactButton = b;
            _compactCard = NoticeCard(stack, "compact");
            AppendMessage(_compactCard);
            ScrollToEnd();
        });

        public void RemoveCompactCard() => Ui(RemoveCompactCardCore);

        private void RemoveCompactCardCore()
        {
            if (_compactCard?.Parent is Panel p) p.Children.Remove(_compactCard);
            _compactCard = null;
            _compactButton = null;
        }

        /// <summary>Error card with "Thử lại" (feature 13).</summary>
        public void AddErrorCard(string text, bool canRetry) => Ui(() =>
        {
            var stack = new StackPanel();
            stack.Children.Add(IconLine("⊗", Theme.ErrorFg, text));
            SetCompactNote("⊗ Lượt chưa xong: " + FirstLine(text, 40));
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            if (canRetry)
            {
                var retry = SmallButton("Thử lại", "Gửi lại yêu cầu vừa rồi");
                retry.Click += (s, e) => { retry.IsEnabled = false; RetryRequested?.Invoke(); };
                row.Children.Add(retry);
            }
            var report = SmallButton("Gửi báo cáo lỗi", "Gom thông tin máy và log thành một file .zip trên Desktop để gửi cho người hỗ trợ");
            report.Click += (s, e) => ReportRequested?.Invoke();
            row.Children.Add(report);
            stack.Children.Add(row);
            AppendMessage(NoticeCard(stack));
            ScrollToEnd();
        });

        private (string id, List<AskRow> rows) _confirmRows;

        /// <summary>Danh sách đối tượng của câu xác nhận (đọc từ bản vẽ, tới sau thẻ): thêm vào phần trên của popup.</summary>
        public void SetConfirmDetails(string id, List<AskRow> rows) => Ui(() =>
        {
            if (_confirmRows.id != id || rows == null) return;
            _confirmRows.rows.AddRange(rows);
            if (_ask != null) RefreshAsk(_ask);
        });

        /// <summary>Confirmation card with Đồng ý / Hủy / Xem trước (feature 11).</summary>
        public void AddConfirmCard(string id, string text, int? count, List<string> handles) => Ui(() =>
        {
            ExpandForDecision();
            // Header strip with a warning glyph, the count as a large figure, one accent button.
            // The warning lives in the glyph: the card itself is not tinted.
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            var warn = new TextBlock { Text = "⚠", FontSize = 13, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            Theme.Ref(warn, TextBlock.ForegroundProperty, Theme.WarnFg);
            head.Children.Add(warn);
            var title = new TextBlock { Text = "Xác nhận thay đổi", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            Theme.Ref(title, TextBlock.ForegroundProperty, Theme.Fg);
            head.Children.Add(title);
            var headBorder = new Border { Child = head, Padding = new Thickness(8, 4, 8, 4), BorderThickness = new Thickness(0, 0, 0, 1) };
            Theme.Ref(headBorder, Border.BackgroundProperty, Theme.HeaderBg);
            Theme.Ref(headBorder, Border.BorderBrushProperty, Theme.Border);

            var body = new StackPanel { Margin = new Thickness(8, 6, 8, 6) };
            int affected = count ?? handles?.Count ?? 0;
            if (affected > 0)
            {
                var figure = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
                var n = new TextBlock { Text = affected.ToString(CultureInfo.InvariantCulture), FontSize = 20, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 6, 0) };
                Theme.Ref(n, TextBlock.ForegroundProperty, Theme.Fg);
                figure.Children.Add(n);
                var unit = MutedText("đối tượng bị ảnh hưởng");
                unit.FontSize = 11;
                unit.VerticalAlignment = VerticalAlignment.Bottom;
                unit.Margin = new Thickness(0, 0, 0, 3);
                figure.Children.Add(unit);
                body.Children.Add(figure);
            }
            var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
            Theme.Ref(t, TextBlock.ForegroundProperty, Theme.Fg);
            body.Children.Add(t);

            if (handles != null && handles.Count > 0)
            {
                var preview = new Button
                {
                    Content = $"⌖ Xem trên bản vẽ — tô sáng {handles.Count} đối tượng",
                    ToolTip = "Zoom tới các đối tượng này và chọn sẵn chúng bằng đúng kiểu chọn của AutoCAD (Esc trong bản vẽ để bỏ chọn)",
                    Padding = new Thickness(8, 3, 8, 3),
                    Margin = new Thickness(0, 6, 0, 0),
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                };
                preview.Click += (s, e) => ZoomRequested?.Invoke(handles);
                body.Children.Add(preview);
            }

            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            var yes = new Button { Content = "Đồng ý", ToolTip = "Cho CAD làm việc vừa nêu; trước khi sửa plugin lưu một phiên bản (hoàn tác được bằng 1 lần U)", Padding = new Thickness(14, 3, 14, 3), Margin = new Thickness(0, 0, 6, 0), FontWeight = FontWeights.SemiBold };
            Theme.Ref(yes, BackgroundProperty, Theme.PressBg);
            Theme.Ref(yes, ForegroundProperty, Theme.AccentFg);
            Theme.Ref(yes, BorderBrushProperty, Theme.Accent);
            var no = new Button { Content = "Không", ToolTip = "Không làm việc này; bản vẽ không bị đụng tới", Padding = new Thickness(14, 3, 14, 3), Margin = new Thickness(0, 0, 6, 0) };
            row.Children.Add(yes);
            row.Children.Add(no);
            var answer = MutedText("");
            void Done(bool ok)
            {
                yes.IsEnabled = no.IsEnabled = false;
                _openConfirmButtons.Remove(yes);
                _openConfirmButtons.Remove(no);
                answer.Text = ok ? "  → đã đồng ý" : "  → đã hủy";
                ConfirmAnswered?.Invoke(id, ok);
            }
            yes.Click += (s, e) => Done(true);
            no.Click += (s, e) => Done(false);
            _openConfirmButtons.Add(yes);
            _openConfirmButtons.Add(no);
            row.Children.Add(answer);
            body.Children.Add(row);

            var note = MutedText("Trước khi sửa, plugin lưu một phiên bản của bản vẽ. Sau đó vẫn hoàn tác được — tương đương 1 lần U.");
            note.FontSize = 11;
            note.TextWrapping = TextWrapping.Wrap;
            note.TextTrimming = TextTrimming.None;
            note.Margin = new Thickness(0, 6, 0, 0);
            body.Children.Add(note);

            var stack = new StackPanel();
            stack.Children.Add(headBorder);
            stack.Children.Add(body);
            var b = new Border { Child = stack, BorderThickness = new Thickness(1), CornerRadius = Theme.Corner, Margin = new Thickness(0, 4, 0, 4), Tag = "confirm", Effect = Theme.Shadow() };
            Theme.Ref(b, Border.BackgroundProperty, Theme.CardBg);
            Theme.Ref(b, Border.BorderBrushProperty, Theme.Border);
            MakeExpandable(b, CardTitles["confirm"]);
            if (_current != null) _current.AddCard(b);       // inside the turn's block: text after it continues there
            else AppendMessage(b);
            ScrollToEnd();
            var rows = new List<AskRow>();
            if (affected > 0) rows.Add(new AskRow(affected.ToString(CultureInfo.InvariantCulture) + " đối tượng bị ảnh hưởng", bold: true));
            _confirmRows = (id, rows);
            AskByCard("⚠", "Cần xác nhận", text, "thao tác này sửa / xóa nhiều đối tượng có sẵn", rows, handles, null, (yes, "Đồng ý", "Lưu một phiên bản bản vẽ rồi làm"), (no, "Không", "Không đụng tới bản vẽ"));
        });
    }
}
