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
    // ChatControl, part: Skills popup, plain cards (Card / PlaceCard), skill-draft and plan cards.
    public sealed partial class ChatControl
    {
        // ================================================================= skills

        /// <summary>The library (every skill added so far) and the skills the current chat uses.</summary>
        public void SetSkills(List<SkillInfo> library, IEnumerable<string> chatSkills) => Ui(() =>
        {
            _skills = (library ?? new List<SkillInfo>()).Where(k => !k.Hidden).ToList(); // "Ẩn" by the owner: not listed
            _chatSkills = new HashSet<string>(chatSkills ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
            int used = _skills.Count(k => k.Error == null && _chatSkills.Contains(k.Name));
            MarkIcon(_skillsBtn, used > 0 ? $"đang dùng {used}" : null,
                "Skill — skill đang dùng ở đoạn chat này (− bỏ, + dùng) và thư viện skill đã thêm");
            RefreshSkillsPanel();
            RefreshContextStrip(); // dòng mờ "đang dùng" ở đầu vùng trò chuyện (FB-2)
        });

        private void RefreshSkillsPanel()
        {
            var used = _skills.Where(k => k.Error == null && _chatSkills.Contains(k.Name)).ToList();
            var rest = _skills.Where(k => !used.Contains(k)).ToList();
            _skillsHeader.Text = $"Skill — {used.Count} đang dùng · thư viện {_skills.Count}";
            _skillRows.Children.Clear();
            if (_skills.Count == 0)
            {
                _skillRows.Children.Add(Wrapped("Thư viện chưa có skill nào. Bấm + Add skill để thêm file .md hoặc Word .docx (chọn được nhiều file)."));
                return;
            }
            _skillRows.Children.Add(SectionTitle("ĐANG DÙNG TRONG ĐOẠN CHAT NÀY"));
            if (used.Count == 0)
            {
                var none = MutedText("Chưa dùng skill nào — bấm + ở skill bên dưới, hoặc + Add skill.");
                none.FontSize = 11;
                none.TextWrapping = TextWrapping.Wrap;
                none.Margin = new Thickness(0, 0, 0, 8);
                _skillRows.Children.Add(none);
            }
            foreach (var k in used) _skillRows.Children.Add(SkillRow(k, true));
            if (rest.Count > 0)
            {
                _skillRows.Children.Add(SectionTitle("THƯ VIỆN (chưa dùng trong đoạn chat này)"));
                foreach (var k in rest) _skillRows.Children.Add(SkillRow(k, false));
            }
        }

        /// <summary>Admin (pushed by the owner) · Default (shipped sample) · You (the user's own) — v0.9.6.</summary>
        private static Border SkillLabel(string label)
        {
            var t = new TextBlock { Text = label, FontSize = 9, FontWeight = FontWeights.SemiBold };
            Theme.Ref(t, TextBlock.ForegroundProperty, Theme.MutedFg);
            var b = new Border
            {
                Child = t, CornerRadius = Theme.Corner, Padding = new Thickness(4, 0, 4, 0), Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = label == "Admin" ? "Chủ plugin gửi tới máy này. Cậu sửa file thì skill thành của cậu (nhãn You) và không nhận cập nhật nữa."
                    : label == "Default" ? "Skill mẫu đi kèm plugin" : "Skill cậu tự thêm (hoặc đã sửa)",
            };
            Theme.Ref(b, Border.BackgroundProperty, Theme.ChipBg);
            return b;
        }

        private static TextBlock SectionTitle(string text)
        {
            var t = MutedText(text);
            t.FontSize = 10;
            t.FontWeight = FontWeights.SemiBold;
            t.Margin = new Thickness(0, 2, 0, 4);
            return t;
        }

        /// <summary>One skill: name · title, description, [Sửa] and "−" (in use) or "+" (library only).</summary>
        private UIElement SkillRow(SkillInfo k, bool inUse)
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var name = k.Name;
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            var fold = SmallButton(_expandedSkills.Contains(name) ? "⌃" : "⌄", _expandedSkills.Contains(name)
                ? "Thu gọn nội dung skill"
                : "Xem nội dung skill ngay tại đây (chỉ xem, không sửa file)");
            fold.MinWidth = 20;
            fold.Margin = new Thickness(0, 0, 4, 0);
            fold.Click += (s, e) =>
            {
                if (!_expandedSkills.Remove(name)) _expandedSkills.Add(name);
                RefreshSkillsPanel();
            };
            buttons.Children.Add(fold);
            var how = SkillEditMode == "word" ? "bằng Word" : SkillEditMode == "openwith" ? "bằng ứng dụng cậu chọn" : "bằng ứng dụng mặc định";
            var edit = SmallButton("Sửa", (k.Builtin || k.Admin
                ? $"Mở bản sao {how} để sửa; lưu xong plugin hỏi tên + mô tả để tạo skill mới (nhãn You), bản gốc giữ nguyên"
                : $"Mở {how} để sửa; lưu file là CAD dùng bản mới từ tin nhắn tiếp theo") + ". Bấm ▾ để chọn cách mở khác.");
            edit.Click += (s, e) => SkillEditRequested?.Invoke(name, null);
            edit.Margin = new Thickness(0);
            buttons.Children.Add(edit);
            var more = SmallButton("▾", "Chọn cách mở: ứng dụng mặc định, ứng dụng khác…, hoặc Word");
            more.MinWidth = 16;
            more.Padding = new Thickness(2, 0, 2, 0);
            more.Click += (s, e) =>
            {
                var menu = new ContextMenu { PlacementTarget = more, Placement = PlacementMode.Bottom };
                void Item(string text, string mode, bool enabled, string tip)
                {
                    var mi = new MenuItem { Header = (SkillEditMode == mode ? "✓ " : "   ") + text, IsEnabled = enabled, ToolTip = tip };
                    mi.Click += (o, a) => SkillEditRequested?.Invoke(name, mode);
                    menu.Items.Add(mi);
                }
                Item("Mở bằng ứng dụng mặc định", "app", true, "Ứng dụng Windows đang mở file .md (Notepad, VS Code…)");
                Item("Chọn ứng dụng khác…", "openwith", true, "Hộp \"Mở bằng…\" của Windows");
                Item("Mở bằng Word", "word", WordAvailable, WordAvailable
                    ? "Plugin chuyển skill sang Word; lưu trong Word là plugin chuyển lại và kiểm bảng layer"
                    : "Máy này chưa cài Microsoft Word");
                menu.IsOpen = true;
            };
            buttons.Children.Add(more);
            var toggle = SmallButton(inUse ? "−" : "+", inUse
                ? "Không dùng skill này trong đoạn chat hiện tại (vẫn giữ trong thư viện)"
                : "Dùng skill này trong đoạn chat hiện tại");
            toggle.MinWidth = 24;
            toggle.FontWeight = FontWeights.Bold;
            toggle.Margin = new Thickness(0);
            toggle.IsEnabled = k.Error == null;
            toggle.Click += (s, e) => SkillToggled?.Invoke(name, !inUse);
            buttons.Children.Add(toggle);
            DockPanel.SetDock(buttons, Dock.Right);
            row.Children.Add(buttons);

            var info = new StackPanel();
            var shown = k.DisplayName;
            var title = new TextBlock { Text = (inUse ? "✓ " : "") + shown + (k.Title != null && k.Title != shown && k.Title != k.Name ? "  ·  " + k.Title : ""), FontWeight = inUse ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            Theme.Ref(title, TextBlock.ForegroundProperty, Theme.Fg);
            var head = new DockPanel();
            var label = SkillLabel(k.Label);
            DockPanel.SetDock(label, Dock.Left);
            head.Children.Add(label);
            head.Children.Add(title);
            info.Children.Add(head);
            var when = k.Added.HasValue ? " " + k.Added.Value.ToString("dd/MM/yyyy") : "";
            string status = k.Error != null ? "⚠ " + k.Error
                : k.Warning != null ? "⚠ Bảng chuẩn chưa đọc được (chưa tự áp chuẩn): " + k.Warning
                : k.Admin ? "Chủ plugin gửi tới máy này" + when + (k.Name != shown ? " (thư mục " + k.Name + ", vì cậu đã có skill " + shown + ")" : "")
                : k.Builtin ? "Skill mẫu đi kèm plugin"
                : k.EditOf != null ? "Bản cậu sửa từ " + k.EditOf + when
                : "Đã thêm" + when;
            var st = new TextBlock { Text = status, FontSize = 11, TextWrapping = TextWrapping.Wrap };
            Theme.Ref(st, TextBlock.ForegroundProperty, k.Error != null ? Theme.ErrorFg : k.Warning != null ? Theme.WarnFg : Theme.MutedFg);
            info.Children.Add(st);
            if (!string.IsNullOrEmpty(k.Description))
            {
                var d = MutedText(k.Description);
                d.FontSize = 11;
                d.TextWrapping = TextWrapping.Wrap;
                d.MaxHeight = 30;
                d.ToolTip = k.Description + (string.IsNullOrEmpty(k.Source) ? "" : "\n\nNguồn: " + k.Source);
                info.Children.Add(d);
            }
            if (_expandedSkills.Contains(name)) info.Children.Add(SkillPreview(k));
            row.Children.Add(info);
            return row;
        }

        /// <summary>
        /// Read-only view of a skill (⌄): its Markdown laid out like a chat answer (headings, lists, the layer table),
        /// the frontmatter left out (the description is already shown above), in a box of limited height with a
        /// scroll bar. Reads the file only; re-read whenever the library refreshes (file watcher).
        /// </summary>
        private UIElement SkillPreview(SkillInfo k)
        {
            string body;
            try
            {
                var md = System.IO.File.ReadAllText(k.File, Encoding.UTF8);
                body = SkillStore.SplitFrontmatter(md).body;
                if (body.Length > 45000) body = body.Substring(0, 45000) + "\n\n…";
                if (body.Trim().Length == 0) body = "*(skill chưa có nội dung ngoài phần đầu)*";
            }
            catch (Exception ex) { body = "Không đọc được SKILL.md: " + ErrorText.Reason(ex); }
            var view = new MarkdownView { FontSize = Math.Max(10, FontSize - 1), Markdown = body, Name = "SkillPreview" };
            var scroll = new ScrollViewer
            {
                Content = view,
                MaxHeight = SkillPreviewHeight,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(6, 4, 6, 4),
            };
            var box = new Border { Child = scroll, BorderThickness = new Thickness(1), Margin = new Thickness(0, 4, 0, 0), CornerRadius = Theme.Corner };
            Theme.Ref(box, Border.BorderBrushProperty, Theme.Border);
            Theme.Ref(box, Border.BackgroundProperty, Theme.CodeBg);
            return box;
        }

        // ---------------------------------------------------------------- cards: skill draft, plan

        /// <summary>big: thẻ có ⤢ và cách đổi gọn / đầy đủ (null = chỉ chuyển sang cửa sổ).</summary>
        private Border Card(UIElement content, string tag, Action<bool> big = null)
        {
            var b = new Border { Child = content, BorderThickness = new Thickness(1), CornerRadius = Theme.Corner, Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 4, 0, 4), Tag = tag };
            Theme.Ref(b, Border.BackgroundProperty, Theme.CardBg);
            Theme.Ref(b, Border.BorderBrushProperty, Theme.Accent);
            return CardTitles.TryGetValue(tag, out var title) ? MakeExpandable(b, title, big) : b;
        }

        private void PlaceCard(Border b)
        {
            if (_current != null) _current.AddCard(b);
            else AppendMessage(b);
            ScrollToEnd();
        }

        /// <summary>Claude drafted a SKILL.md from the conversation: review it, then add it to the plugin.</summary>
        public void AddSkillDraftCard(string name, string description, string file) => Ui(() =>
        {
            var stack = new StackPanel();
            var t = new TextBlock { Text = "Bản nháp skill: " + name, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            Theme.Ref(t, TextBlock.ForegroundProperty, Theme.Fg);
            stack.Children.Add(t);
            if (!string.IsNullOrEmpty(description))
            {
                var d = MutedText(description);
                d.TextWrapping = TextWrapping.Wrap;
                d.FontSize = 11;
                stack.Children.Add(d);
            }
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            var open = new Button { Content = "Xem / sửa", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 6, 0), ToolTip = "Mở SKILL.md bản nháp để xem và sửa trước khi thêm" };
            var add = new Button { Content = "Thêm vào plugin", Padding = new Thickness(10, 2, 10, 2), FontWeight = FontWeights.SemiBold, ToolTip = "Thêm skill này (như + Add skill)" };
            var status = MutedText("");
            open.Click += (s, e) => SkillDraftOpenRequested?.Invoke(file);
            add.Click += (s, e) => { add.IsEnabled = false; status.Text = "  → đã gửi yêu cầu thêm"; SkillDraftAddRequested?.Invoke(file); };
            row.Children.Add(open);
            row.Children.Add(add);
            row.Children.Add(status);
            stack.Children.Add(row);
            UIElement full = null;   // cửa sổ lớn: cả nội dung bản nháp, đọc lại file mỗi lần mở (cậu có thể vừa sửa)
            PlaceCard(Card(stack, "skill-draft", big =>
            {
                if (full != null) { stack.Children.Remove(full); full = null; }
                if (!big) return;
                string body;
                try { body = SkillStore.SplitFrontmatter(System.IO.File.ReadAllText(file, Encoding.UTF8)).body; }
                catch (Exception ex) { body = "Không đọc được bản nháp: " + ErrorText.Reason(ex); }
                full = new MarkdownView { FontSize = FontSize, Markdown = body, Margin = new Thickness(0, 8, 0, 0) };
                stack.Children.Insert(Math.Max(1, stack.Children.IndexOf(row)), full);
            }));
            AskByCard("❓", "Bản nháp skill: " + name, "Thêm skill này vào plugin?", "", new List<AskRow> { new AskRow(description ?? "") }, null, new[] { add },
                (add, "Thêm vào plugin", "Dùng được ngay từ tin sau"), (open, "Xem / sửa", "Mở bản nháp để sửa trước khi thêm"));
        });

        /// <summary>Plan card ("Làm" / "Sửa kế hoạch" / "Bỏ") before a big multi-step task.</summary>
        public void AddPlanCard(string id, string summary, List<string> steps) => Ui(() =>
        {
            ExpandForDecision();
            var stack = new StackPanel();
            var t = new TextBlock { Text = "Kế hoạch: " + summary, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            Theme.Ref(t, TextBlock.ForegroundProperty, Theme.Fg);
            stack.Children.Add(t);
            int i = 0;
            foreach (var step in steps ?? new List<string>())
            {
                var st = new TextBlock { Text = $"{++i}. {step}", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8, 2, 0, 0) };
                Theme.Ref(st, TextBlock.ForegroundProperty, Theme.Fg);
                stack.Children.Add(st);
            }
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            var go = new Button { Content = "Làm", Padding = new Thickness(14, 2, 14, 2), Margin = new Thickness(0, 0, 6, 0), FontWeight = FontWeights.SemiBold, ToolTip = "CAD thực hiện đúng kế hoạch này" };
            var edit = new Button { Content = "Sửa kế hoạch", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 6, 0), ToolTip = "Gõ điều cần đổi, CAD lập lại kế hoạch" };
            var drop = new Button { Content = "Bỏ", Padding = new Thickness(10, 2, 10, 2), ToolTip = "Không làm" };
            var answer = MutedText("");
            void Done(string kind, string label)
            {
                go.IsEnabled = edit.IsEnabled = drop.IsEnabled = false;
                _openConfirmButtons.Remove(go);
                _openConfirmButtons.Remove(edit);
                _openConfirmButtons.Remove(drop);
                answer.Text = "  → " + label;
                PlanAnswered?.Invoke(id, kind);
            }
            go.Click += (s, e) => Done("go", "làm theo kế hoạch");
            edit.Click += (s, e) => Done("edit", "sửa kế hoạch");
            drop.Click += (s, e) => Done("cancel", "đã bỏ");
            _openConfirmButtons.Add(go);
            _openConfirmButtons.Add(edit);
            _openConfirmButtons.Add(drop);
            row.Children.Add(go);
            row.Children.Add(edit);
            row.Children.Add(drop);
            row.Children.Add(answer);
            stack.Children.Add(row);
            var card = Card(stack, "plan");
            PlaceCard(card);
            var rows = new List<AskRow> { new AskRow(summary, bold: true) };
            rows.AddRange((steps ?? new List<string>()).Select((x, n) => new AskRow($"{n + 1}. {x}")));
            AskByCard("❓", "Kế hoạch chờ cậu duyệt", "Làm theo kế hoạch này?", "việc này nhiều bước, CAD chờ cậu đồng ý mới vẽ", rows, null, null, (go, "Làm", "CAD thực hiện đúng kế hoạch này"), (edit, "Sửa kế hoạch", "Gõ điều cần đổi vào ô nhập"), (drop, "Bỏ", "Không làm"));
        });
    }
}
