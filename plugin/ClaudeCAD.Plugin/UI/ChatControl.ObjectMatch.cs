using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    /// <summary>Hỏi từng đối tượng của bộ quy tắc nằm ở layer / block nào (FB-15 đợt 2).</summary>
    public sealed class ObjectMatchAsk
    {
        public sealed class Item
        {
            public string Object = "", Why = "";
            /// <summary>Đề xuất (AI hoặc đoán theo tên); null = không đoán được.</summary>
            public ObjectMap Proposal;
            /// <summary>Đoán khá chắc: không cần hỏi, trừ khi bật Hỏi kỹ.</summary>
            public bool Sure;
            public List<string> Rules = new List<string>();
        }
        public readonly List<Item> Items = new List<Item>();
        public List<DrawingName> Names = new List<DrawingName>();
        /// <summary>(đã xác nhận, không có trong bản vẽ, xong hết hay bấm Để sau).</summary>
        public Action<List<ObjectMap>, List<string>, bool> Done;
    }

    // ChatControl, part: popup xác nhận đối tượng của bộ quy tắc: Đúng / Chọn lại / Không có trong bản vẽ.
    public sealed partial class ChatControl
    {
        /// <summary>Menu 📏 ▸ Khớp đối tượng với layer / block…</summary>
        public event Action ObjectMatchRequested;

        public void AddObjectMatch(ObjectMatchAsk q) => Ui(() =>
        {
            ExpandForDecision();
            var stack = new StackPanel();
            stack.Children.Add(IconLine("❓", Theme.WarnFg, $"Bộ quy tắc có {q.Items.Count} đối tượng cần cậu xác nhận nằm ở layer / block nào: {string.Join(", ", q.Items.Select(i => i.Object))}", true));
            var open = new Button { Content = "Xác nhận", Tag = "match-open", ToolTip = "Mở popup, xác nhận từng đối tượng; lưu lại cho cả dự án", Padding = new Thickness(12, 2, 12, 2), Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, FontWeight = FontWeights.SemiBold };
            open.Click += (s, e) => ShowAsk(false);
            stack.Children.Add(open);
            _openConfirmButtons.Add(open);
            PlaceCard(Card(stack, "ask"));

            int at = 0;
            bool picking = false;
            var answers = new List<(ObjectMap map, bool absent)>();
            PendingAsk p = null;
            List<AskRow> ticks = null;
            void End(bool all)
            {
                open.IsEnabled = false;
                _openConfirmButtons.Remove(open);
                NextAsk();
                q.Done(answers.Where(a => a.map != null).Select(a => a.map).ToList(), answers.Select((a, i) => a.absent ? q.Items[i].Object : null).Where(x => x != null).ToList(), all);
            }
            void Answer(ObjectMap map, bool absent)
            {
                answers.Add((map, absent));
                at++;
                picking = false;
                ticks = null;
                if (at < q.Items.Count) _askWindow?.Set(p.View()); else End(true);
            }
            List<DrawingName> In(ObjectMap m) => m == null ? new List<DrawingName>() : q.Names.Where(n => (n.IsBlock ? m.Blocks : m.Layers).Any(x => ObjectMap.Like(x, n.Name))).ToList();
            p = new PendingAsk
            {
                Open = () => open.IsEnabled && at < q.Items.Count,
                View = () =>
                {
                    var it = q.Items[at];
                    var proposed = In(it.Proposal);
                    var v = new AskView
                    {
                        Title = "Đối tượng nào trong bản vẽ?", Counter = q.Items.Count > 1 ? $"Đối tượng {at + 1}/{q.Items.Count}" : "", ZoomRow = h => ZoomRequested?.Invoke(h),
                        Notice = $"\"{it.Object}\" nằm ở layer / block nào?",
                    };
                    var top = new AskSection();
                    top.Rows.Add(new AskRow("Quy tắc: " + it.Object, bold: true));
                    top.Rows.AddRange(it.Rules.Select(r => new AskRow("• " + r)));
                    v.Top.Add(top);
                    AskRow Row(DrawingName n) => new AskRow($"{n.Label} · {n.Count} đối tượng ({n.Kinds})", handles: n.Handles);
                    if (picking)
                    {
                        if (ticks == null)
                        {
                            // tên gần nhất với đối tượng lên trước
                            var near = RuleLogic.SuggestLayers(it.Object, q.Names.Select(n => n.Name));
                            ticks = q.Names.OrderByDescending(n => proposed.Contains(n)).ThenByDescending(n => near.Contains(n.Name)).Select(n => { var r = Row(n); r.Checked = proposed.Contains(n); return r; }).ToList();
                        }
                        v.Top.Add(new AskSection { Rows = ticks });
                        v.Text = "Tích layer / block của \"" + it.Object + "\". Bấm tên để xem trên bản vẽ.";
                        v.Options.Add(("Dùng các mục đã tích", "", () =>
                        {
                            var order = q.Names.OrderByDescending(n => proposed.Contains(n)).ThenByDescending(n => RuleLogic.SuggestLayers(it.Object, q.Names.Select(x => x.Name)).Contains(n.Name)).ToList();
                            var chosen = order.Where((n, i) => ticks[i].Checked == true).ToList();
                            if (chosen.Count == 0) { ShowToast("Tích ít nhất một layer hoặc block.", ToastKind.Info); return; }
                            Answer(ObjectMatch.Picked(it.Object, chosen), false);
                        }));
                        v.Back = () => { picking = false; ticks = null; _askWindow?.Set(p.View()); };
                    }
                    else
                    {
                        var s = new AskSection();
                        if (it.Proposal != null)
                        {
                            s.Rows.Add(new AskRow("CAD đoán là: " + it.Proposal.Describe(), bold: true));
                            if (it.Why.Length > 0) s.Rows.Add(new AskRow(it.Why, muted: true));
                            s.Rows.AddRange(proposed.Select(Row));
                            var hs = proposed.SelectMany(n => n.Handles).Distinct().Take(ObjectMatch.MaxHandles).ToList();
                            if (hs.Count > 0) v.Zoom = () => ZoomRequested?.Invoke(hs);
                            v.Text = $"\"{it.Object}\" đúng là các đối tượng này không?";
                            v.Options.Add(("Đúng", "Lưu lại, bản vẽ khác cùng dự án dùng luôn", () => Answer(it.Proposal, false)));
                            v.Options.Add(("Chọn lại", "Tự chọn layer / block trong danh sách", () => { picking = true; _askWindow?.Set(p.View()); }));
                        }
                        else
                        {
                            s.Rows.Add(new AskRow("CAD chưa đoán được đối tượng này nằm ở đâu.", warn: true));
                            v.Text = $"\"{it.Object}\" nằm ở layer / block nào?";
                            v.Options.Add(("Chọn layer / block", "Tự chọn trong danh sách", () => { picking = true; _askWindow?.Set(p.View()); }));
                        }
                        v.Top.Add(s);
                        int rest = q.Items.Skip(at).Count(x => x.Proposal != null);
                        if (it.Proposal != null && rest > 1 && q.Items.Skip(at).All(x => x.Proposal != null))
                            v.Options.Add(($"Đúng hết {rest} đề xuất còn lại", string.Join("; ", q.Items.Skip(at).Select(x => x.Object + " → " + x.Proposal.Describe())), () => { while (at < q.Items.Count) { answers.Add((q.Items[at].Proposal, false)); at++; } End(true); }));
                        v.Options.Add(("Không có trong bản vẽ", "Chỉ cho bản vẽ này", () => Answer(null, true)));
                        v.Options.Add(("Để sau", "Kiểm trước các quy tắc đã biết đối tượng", () => End(false)));
                        if (at > 0) v.Back = () => { at--; answers.RemoveAt(answers.Count - 1); _askWindow?.Set(p.View()); };
                    }
                    return v;
                },
            };
            StartAsk(p);
        });
    }
}
