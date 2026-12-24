using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.UI;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: "Bản vẽ gốc" G2 — đề xuất chuẩn từ bản vẽ gốc (folder_cad_standard) → thẻ duyệt → chuẩn dự án
    // (standard.md trong thư mục dự án) nạp vào mọi lượt vẽ, sau skill. docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md.
    public sealed partial class ChatController
    {
        // đề xuất chờ khách bấm trên thẻ (theo id); chỉ giữ trong phiên AutoCAD
        private readonly ConcurrentDictionary<string, (BaseStandardProposal prop, string projectId)> _baseProposals =
            new ConcurrentDictionary<string, (BaseStandardProposal, string)>();

        // chuẩn của riêng skill trong lượt (để so lệch); _turnSkillStandard thì đã gộp chuẩn dự án
        private DrawingStandard _turnSkillOnlyStandard;

        private void InitBaseDrawing(ChatControl ui)
        {
            _folderTools.SkillStandard = () => _turnSkillOnlyStandard ?? LoadStandard(ChatSkills());
            _folderTools.ActiveRules = () => ActiveRuleSet()?.Rules;   // FB-3 Q3: thẻ bản vẽ gốc so cả với bộ quy tắc
            _folderTools.StandardProposed += OnBaseStandardProposed;
            ui.BaseStandardApplyRequested += id => Guard("base standard", () => ApplyBaseStandard(id));
            ui.BaseStandardRulesRequested += id => Guard("base rules", () => BaseStandardToRules(id));
            ui.BaseStandardViewRequested += id => Guard("base view", () => ViewBaseStandard(id));
        }

        /// <summary>Chuẩn gộp skill + bản vẽ gốc của dự án (bản vẽ gốc thắng, FB-6): gợi ý layer, so lệch bộ quy tắc.</summary>
        private DrawingStandard TurnStandardWithProject(DrawingStandard skill) => ProjectStandard.WithProject(skill, LoadProjectStandard());

        private void OnBaseStandardProposed(BaseStandardProposal prop)
        {
            var p = CurrentProject();
            _baseProposals[prop.Id] = (prop, p?.Id);
            Ui.AddBaseStandardCard(prop.Id, Path.GetFileName(prop.File),
                prop.Layers.Select(l => $"{l.Name}: {l.Purpose}" + (l.Aci.HasValue ? $" · màu {l.Aci}" : "") + (string.IsNullOrEmpty(l.Linetype) ? "" : " · " + l.Linetype)).ToList(),
                prop.Texts.Select(t => $"{t.Purpose}: {ProjectStandard.Num(t.PaperMm)} mm trên giấy (cao {ProjectStandard.Num(t.ModelHeight)} trong bản vẽ, {t.Count} chữ)").ToList(),
                prop.Differences.ToList(), prop.Rejected.ToList(), prop.SheetLines());
        }

        private bool TryProposal(string id, out BaseStandardProposal prop, out WorkProject project)
        {
            prop = null;
            project = null;
            if (!FolderGate.Enabled) { Ui.ShowToast("Tính năng Thư mục làm việc đang tắt trên máy này.", ChatControl.ToastKind.Warning); return false; }
            if (!_baseProposals.TryGetValue(id, out var e)) { Ui.ShowToast("Đề xuất này đã cũ (AutoCAD đã mở lại): nhờ CAD đọc lại bản vẽ gốc.", ChatControl.ToastKind.Warning); return false; }
            project = string.IsNullOrEmpty(e.projectId) ? null : _projects.Get(e.projectId);
            if (project == null) { Ui.ShowToast("Không còn dự án của đề xuất này.", ChatControl.ToastKind.Warning); return false; }
            prop = e.prop;
            return true;
        }

        private void ApplyBaseStandard(string id)
        {
            if (!TryProposal(id, out var prop, out var project)) return;
            ProjectStandard.Save(_projects.ProjectDir(project.Id), prop.Markdown);
            try { new SheetRuleStore(_projects.ProjectDir(project.Id), project.Folders.FirstOrDefault()).ShareStandard(prop.Markdown); }   // máy khác kiểm theo đúng chuẩn này
            catch (Exception ex) { Logger.Warn("share standard: " + ex.Message); }
            Logger.Info($"project standard saved: {prop.Layers.Count} layer(s), {prop.Texts.Count} text size(s) from base drawing");
            Ui.ShowDone(new DoneItem { Title = $"Đã lưu chuẩn dự án \"{project.Name}\"", Summary = $"{prop.Layers.Count} layer, {prop.Texts.Count} cỡ chữ" + (prop.HasSheetPart ? $", {prop.SheetLines().Count} mục trình bày tờ" : "") + ". Áp dụng từ lượt sau." });
        }

        private void BaseStandardToRules(string id)
        {
            if (!TryProposal(id, out var prop, out var project)) return;
            var rules = ProjectStandard.ToRules(prop);
            if (rules.Count == 0) { Ui.ShowToast("Đề xuất này không có cỡ chữ (cần tỷ lệ in).", ChatControl.ToastKind.Info); return; }
            // gộp vào bộ đã lấy từ bản vẽ; bộ lấy từ tài liệu để riêng (nhãn .doc / .dwg, FB-19)
            var existing = Rules(project).All().FirstOrDefault(s => s.ReviewReason == null && s.Origin == "dwg");
            if (existing != null)
            {
                var set = new RuleSet { Id = existing.Id, Name = existing.Name, Origin = existing.Origin };
                set.Rules.AddRange(existing.Rules.Select(r => r.Clone()));
                set.Rules.AddRange(rules);
                OpenRuleWindow(project, set, false);
            }
            else
            {
                var set = new RuleSet { Id = RuleLogic.NewId(), Name = "Từ bản vẽ gốc " + Path.GetFileNameWithoutExtension(prop.File), Origin = "dwg" };
                set.Rules.AddRange(rules);
                OpenRuleWindow(project, set, true);
            }
        }

        private void ViewBaseStandard(string id)
        {
            if (!_baseProposals.TryGetValue(id, out var e)) return;
            var dir = Path.Combine(Path.GetTempPath(), "ClaudeCAD-chuan");
            Directory.CreateDirectory(dir);
            var f = Path.Combine(dir, "chuan-" + id + ".md");
            File.WriteAllText(f, e.prop.Markdown, new System.Text.UTF8Encoding(false));
            OpenFile(f);
        }
    }
}
