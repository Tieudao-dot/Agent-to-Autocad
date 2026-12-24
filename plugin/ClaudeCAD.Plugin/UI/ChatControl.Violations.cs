using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    /// <summary>Kết quả kiểm còn vi phạm, chờ người dùng chọn cách xử lý (FB-15).</summary>
    public sealed class ViolationAsk
    {
        public string Title = "", Summary = "", SetName = "";
        /// <summary>Nhóm: "Do lượt này", "Đã có từ trước"…</summary>
        public readonly List<(string header, List<RuleFinding> items)> Groups = new List<(string, List<RuleFinding>)>();
        /// <summary>Không kiểm được, ghi chú.</summary>
        public readonly List<AskRow> Extra = new List<AskRow>();
        /// <summary>false = chưa nhận (đang bận, sai bản vẽ): câu hỏi còn nguyên.</summary>
        public Func<List<RuleFinding>, bool> Fix;
        public Action Keep;
        public Action ClearMarks;
        public List<RuleFinding> All => Groups.SelectMany(g => g.items).ToList();
    }

    // ChatControl, part: popup vi phạm quy tắc: Sửa tất cả / Chọn từng cái / Giữ nguyên (FB-15 đợt 1).
    public sealed partial class ChatControl
    {
        /// <summary>Xóa đánh dấu vi phạm trên bản vẽ.</summary>
        public event Action RuleMarksClearRequested;

        public void AddViolations(ViolationAsk q, string chatText) => Ui(() =>
        {
            ExpandForDecision();
            var all = q.All;
            var fixable = all.Where(f => !f.ReadOnly).ToList();   // trong bản vẽ nền: chỉ báo
            var answer = new Button { Content = "Chọn cách xử lý", Tag = "violations-open", ToolTip = "Mở popup: sửa tất cả, chọn từng cái hoặc giữ nguyên", Padding = new Thickness(12, 2, 12, 2), FontWeight = FontWeights.SemiBold };
            answer.Click += (s, e) => ShowAsk(false, true);
            AddRuleCheckResult(chatText, all.SelectMany(f => f.Handles).Distinct().Take(200).ToList(), all.Select(f => (f.Message, f.Handles.ToList())).ToList(), answer);
            _openConfirmButtons.Add(answer);

            var ticks = all.ToDictionary(f => f, f => new AskRow("• " + f.Message, warn: true, handles: f.Handles.ToList()));
            bool picking = false;
            PendingAsk p = null;
            void Done()
            {
                answer.IsEnabled = false;
                _openConfirmButtons.Remove(answer);
                NextAsk(p);
            }
            void Fix(List<RuleFinding> items)
            {
                if (items.Count == 0) { ShowToast("Tích ít nhất một mục để sửa.", ToastKind.Info); return; }
                // gửi tin đi là khóa thẻ và đóng câu hỏi (AddUserCore); chưa nhận thì giữ nguyên để bấm lại
                if (q.Fix(items)) { if (_ask == p) Done(); else { answer.IsEnabled = false; NextAsk(p); } }
            }
            void Pick(bool on)
            {
                picking = on;
                foreach (var f in fixable) ticks[f].Checked = on ? (ticks[f].Checked ?? false) : (bool?)null;
                RefreshAsk(p);
            }
            p = new PendingAsk
            {
                Open = () => answer.IsEnabled,
                View = () =>
                {
                    var v = new AskView
                    {
                        Glyph = "⚠", Title = q.Title, Notice = q.Summary, ZoomRow = h => ZoomRequested?.Invoke(h),
                        Text = fixable.Count == 0 ? "Các vi phạm này nằm trong bản vẽ nền nên không sửa ở đây được. Mở đúng file nền để sửa." : picking ? "Tích các mục cần sửa. CAD nêu cách sửa từng mục, cậu đồng ý rồi mới sửa." : "Xử lý các vi phạm này thế nào? CAD nêu cách sửa trước, cậu đồng ý rồi mới sửa.",
                    };
                    v.Top.Add(new AskSection { Rows = { new AskRow(q.Summary) } });
                    foreach (var g in q.Groups.Where(x => x.items.Count > 0))
                    {
                        var s = new AskSection();
                        s.Rows.Add(new AskRow($"{g.header} ({g.items.Count})", bold: true));
                        foreach (var rule in g.items.GroupBy(f => f.Rule))
                        {
                            s.Rows.Add(new AskRow(RuleLogic.Describe(rule.Key) + (string.IsNullOrEmpty(rule.Key.Source) ? "" : " [" + rule.Key.Source + "]")));
                            s.Rows.AddRange(rule.Select(f => ticks[f]));
                        }
                        v.Top.Add(s);
                    }
                    if (q.Extra.Count > 0) v.Top.Add(new AskSection { Rows = q.Extra });
                    if (picking)
                    {
                        v.Options.Add(("Sửa các mục đã chọn", "Các mục còn lại giữ nguyên lần này", () => { var some = fixable.Where(f => ticks[f].Checked == true).ToList(); if (some.Count == 0) Fix(some); else Answer(p, () => Fix(some)); }));
                        v.Back = () => Pick(false);
                    }
                    else
                    {
                        if (fixable.Count > 0) v.Options.Add(($"Sửa tất cả ({fixable.Count})", fixable.Count < all.Count ? "Không gồm phần trong bản vẽ nền" : "", () => Answer(p, () => Fix(fixable))));
                        if (fixable.Count > 1) v.Options.Add(("Chọn từng cái để sửa", "", () => Pick(true)));
                        v.Options.Add(("Giữ nguyên", "Báo xong kèm các vi phạm này; lần sau không hỏi lại", () => Answer(p, () => { Done(); q.Keep(); })));
                    }
                    v.Other = t => SendTyped(t, p);
                    var hs = all.SelectMany(f => f.Handles).Distinct().Take(200).ToList();
                    if (hs.Count > 0) v.Zoom = () => ZoomRequested?.Invoke(hs);
                    if (q.ClearMarks != null) v.Buttons.Add(("Xóa đánh dấu", "Xóa mây đỏ và nhãn trên layer " + RuleGate.MarkLayer, q.ClearMarks));
                    return v;
                },
            };
            StartAsk(p);
        });
    }
}
