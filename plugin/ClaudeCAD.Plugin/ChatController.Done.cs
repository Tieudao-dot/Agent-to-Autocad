using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: nội dung popup làm xong và danh sách đối tượng của câu xác nhận (FB-14).
    public sealed partial class ChatController
    {
        private static readonly HashSet<string> FileTools = new HashSet<string> { "plot_pdf", "save_drawing", "export_excel" };
        /// <summary>Lượt này có lệnh ghi file chạy xong. Lệnh vừa có bước xem trước vừa có bước ghi thì tên lệnh không đủ để biết.</summary>
        private bool _wroteFiles;

        /// <summary>Lượt xong: chỉ báo popup khi có vẽ / sửa hoặc xuất file; lượt chỉ hỏi đáp thì đọc trong khung chat.</summary>
        private void ShowTurnDone(ChatEntry a, bool wrote, RuleCheckReport rules = null, List<RuleFinding> kept = null, Action review = null)
        {
            var decisions = ReportDecisions();   // FB-24: ghi vào khung chat cả khi không có popup
            bool files = a.Tools.Any(t => t.State == "done" && FileTools.Contains(t.Tool)) || _wroteFiles;
            if (!wrote && !files && review == null) return;
            var check = a.SelfCheck;
            bool ok = check == null || check.Ok;
            var item = new DoneItem
            {
                Turn = true, Glyph = ok ? "✓" : "⚠", Title = ok ? "Đã xong" : $"Đã vẽ, còn {check.Remaining} lỗi Tự kiểm", Markdown = a.Text ?? "", CanUndo = wrote, Zoom = a.Handles.ToList(),
                Summary = string.Join("\n", new[] { a.Changes != null && !a.Changes.IsEmpty ? a.Changes.Headline : files ? "Đã xuất / lưu file" : "", check?.Headline ?? "" }.Where(x => x.Length > 0)),
            };
            item.Decisions.AddRange(decisions);
            if (check != null) item.Rows.AddRange(check.Items.Select(i => new AskRow("• " + i.Message, handles: i.Handles.ToList())));
            if (rules != null)
            {
                item.Summary += $"\nQuy tắc: {rules.Passed} chỗ đạt, {rules.Violations.Count + rules.Omitted} vi phạm" + (rules.Unchecked.Count > 0 ? $", {rules.Unchecked.Count} quy tắc không kiểm được" : "");
                if (kept != null || rules.Violations.Count > 0)
                {
                    item.Glyph = "⚠";
                    if (review != null) { item.Title = $"Đã xong, còn {kept.Count} vi phạm quy tắc"; item.MoreLabel = "Xem vi phạm"; item.More = review; }
                    else item.Title = $"Đã xong, giữ nguyên {(kept ?? rules.Violations).Count} vi phạm theo lựa chọn của cậu";
                    item.Rows.AddRange((kept ?? rules.Violations).Select(f => new AskRow("• " + f.Message, warn: true, handles: f.Handles.ToList())));
                }
                item.Rows.AddRange(UncheckedRows(rules));
            }
            Ui.ShowDone(item);
        }

        /// <summary>Luồng chính AutoCAD: đối tượng gom theo loại và layer, mỗi nhóm một dòng bấm được.</summary>
        private static List<AskRow> DescribeObjects(List<string> handles)
        {
            var groups = new Dictionary<string, List<string>>();
            var db = AcApp.DocumentManager.MdiActiveDocument?.Database;
            if (db == null) return null;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var h in handles)
                {
                    if (!long.TryParse(h, NumberStyles.HexNumber, null, out var v) || !db.TryGetObjectId(new Handle(v), out var id) || id.IsErased) continue;
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Entity e)) continue;
                    string key = $"{id.ObjectClass.DxfName} trên layer {e.Layer}";
                    if (!groups.TryGetValue(key, out var l)) groups[key] = l = new List<string>();
                    l.Add(h);
                }
                tr.Commit();
            }
            return groups.OrderByDescending(g => g.Value.Count).Take(100).Select(g => new AskRow($"• {g.Value.Count} {g.Key}", handles: g.Value)).ToList();
        }
    }
}
