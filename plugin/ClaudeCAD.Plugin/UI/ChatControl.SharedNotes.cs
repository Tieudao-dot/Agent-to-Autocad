using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    // ChatControl, part: thẻ + popup CAD đề xuất ghi vào bảng ghi chú chung của dự án (docs/spec-lam-viec-song-song.md, đợt 7).
    public sealed partial class ChatControl
    {
        /// <summary>Menu 📁 ▸ Bảng ghi chú chung…</summary>
        public event Action SharedNotesRequested;

        public ResourceDictionary ThemeResources => Resources;

        /// <param name="items">nội dung, lời nhắc nếu trái bộ quy tắc (null = không).</param>
        /// <param name="save">các dòng được tích.</param>
        public void AddNoteProposal(List<(string text, string warning)> items, Action<List<string>> save) => Ui(() =>
        {
            PendingAsk p = null;
            var rows = new List<AskRow>();
            var ticks = new List<(AskRow row, string text)>();
            var stack = new StackPanel();
            stack.Children.Add(IconLine("📌", Theme.WarnFg, "CAD đề xuất ghi vào bảng ghi chú chung của dự án", true));
            foreach (var (text, warning) in items)
            {
                var r = new AskRow(text) { Checked = warning == null };   // trái quy tắc thì không tích sẵn
                rows.Add(r);
                ticks.Add((r, text));
                if (warning != null) rows.Add(new AskRow("⚠ " + warning, warn: true));
                var t = new TextBlock { Text = "• " + text + (warning != null ? "\n   ⚠ " + warning : ""), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8, 2, 0, 0) };
                Theme.Ref(t, TextBlock.ForegroundProperty, Theme.Fg);
                stack.Children.Add(t);
            }
            var open = new Button { Content = "Chọn dòng để ghi", Tag = "note-open", Padding = new Thickness(12, 2, 12, 2), Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, FontWeight = FontWeights.SemiBold };
            open.Click += (s, e) => ShowNote();
            stack.Children.Add(open);
            PlaceCard(Card(stack, "note"));

            void ShowNote()
            {
                if (_ask != p && !_askQueue.Contains(p)) { StartAsk(p); return; }   // đã bấm "Để sau"
                ShowAsk(false, true);
            }
            void End() { open.IsEnabled = false; NextAsk(p); }
            p = new PendingAsk
            {
                Optional = true,
                Open = () => open.IsEnabled,
                View = () =>
                {
                    var v = new AskView
                    {
                        Glyph = "📌", Title = "Ghi vào bảng ghi chú chung?", Text = "Ghi các dòng đã tích?", Why = "mọi file và luồng cùng dự án sẽ dùng từ lượt sau",
                        Notice = "CAD đề xuất ghi " + items.Count + " dòng vào bảng ghi chú chung.",
                    };
                    v.Top.Add(new AskSection { Rows = rows });
                    v.Options.Add(("Ghi các dòng đã tích", "", () =>
                    {
                        var chosen = ticks.Where(t => t.row.Checked == true).Select(t => t.text).ToList();
                        if (chosen.Count == 0) { ShowToast("Tích ít nhất một dòng, hoặc bấm Không ghi.", ToastKind.Info); return; }
                        End();
                        save(chosen);
                    }));
                    v.Options.Add(("Không ghi", "", End));
                    v.Options.Add(("Để sau", "Thẻ vẫn còn trong khung chat", () => NextAsk(p)));
                    return v;
                },
            };
            StartAsk(p);
        });
    }
}
