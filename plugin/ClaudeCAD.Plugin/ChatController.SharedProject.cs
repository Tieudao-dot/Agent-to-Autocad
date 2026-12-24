using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.UI;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: nhiều file cùng một dự án (docs/spec-lam-viec-song-song.md, đợt 4): bộ quy tắc giữ nguyên trong lượt, file khác sửa thì báo.
    public sealed partial class ChatController
    {
        private List<RuleSet> _turnSets;                     // bộ quy tắc lúc lượt bắt đầu; null = không trong lượt
        private Dictionary<string, string> _turnChoices;

        /// <summary>Đầu lượt: chốt bộ quy tắc và lựa chọn "theo bộ nào" cho cả lượt.</summary>
        private void FreezeRules()
        {
            _turnSets = null;
            _turnChoices = null;
            var sets = ActiveSets();
            _turnChoices = Choices();
            _turnSets = sets;
        }

        private void ThawRules() { _turnSets = null; _turnChoices = null; }

        /// <summary>Chỗ hai bộ trái nhau theo bộ nào: của dự án, cộng lựa chọn cũ của đoạn chat.</summary>
        private Dictionary<string, string> Choices()
        {
            if (_turnChoices != null) return new Dictionary<string, string>(_turnChoices);
            var p = CurrentProject();
            return p == null ? new Dictionary<string, string>(_transcript?.RuleChoices ?? new Dictionary<string, string>()) : ProjectChoices.Merge(_transcript?.RuleChoices, ProjectChoices.Load(_projects.ProjectDir(p.Id)));
        }

        /// <summary>Báo các file khác cùng dự án: vừa sửa gì.</summary>
        private void TellProject(string projectId, string what) => _hub.ProjectChanged(this, projectId, what);

        internal void OnProjectChanged(string projectId, string what, string file) => Ui.Enqueue(() => Guard("project changed", () =>
        {
            if (!_started || _transcript?.ProjectId != projectId) return;
            ShowRuleBar(CurrentProject());
            Ui.AddNote($"📏 {what} vừa được sửa ở {file}. " + (_busy ? "Lượt đang chạy giữ bản lúc bắt đầu; lượt sau dùng bản mới." : "Tin tới dùng bản mới."));
        }));

        /// <summary>Bản vẽ khác vừa lưu mà bản này đang dùng làm nền (xref): nhắc nạp lại.</summary>
        internal void OnDrawingSaved(string file)
        {
            if (Home == null || Home.IsDisposed || !_started) return;
            string name = Path.GetFileName(file);
            bool uses = false;
            using (var tr = Home.Database.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in (BlockTable)tr.GetObject(Home.Database.BlockTableId, OpenMode.ForRead))
                    if (tr.GetObject(id, OpenMode.ForRead) is BlockTableRecord b && b.IsFromExternalReference && string.Equals(Path.GetFileName(b.PathName ?? ""), name, StringComparison.OrdinalIgnoreCase)) { uses = true; break; }
                tr.Commit();
            }
            if (uses) Ui.AddNote($"🔗 Bản vẽ nền {name} vừa được lưu. Nạp lại xref (lệnh XREF ▸ Reload) để thấy phần mới.");
        }
    }
}
