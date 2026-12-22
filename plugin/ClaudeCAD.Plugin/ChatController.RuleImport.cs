using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.UI;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: thêm bộ quy tắc từ file, quét lại, thẻ chọn bộ của dự án (FB-13, kế hoạch mục 23).
    public sealed partial class ChatController
    {
        private void InitRuleImport(ChatControl ui)
        {
            ui.RuleFileImportRequested += () => Guard("rule file", ImportRuleFile);
            ui.RuleRescanRequested += () => Guard("rule rescan", () => ScanRules(true));
            ui.RuleTemplateRequested += () => Guard("rule template", SaveRuleTemplate);
            ui.RuleAskCadRequested += () => Guard("rule ask", () => Prefill("Rà soát tài liệu dự án và lập bộ quy tắc cần theo khi vẽ, ghi rõ nguồn từng quy tắc."));
            ui.RuleViewRestoreRequested += f => Guard("rule restore", () => ReadRuleFile(CurrentProject(), f));
        }

        private void Prefill(string text)
        {
            Ui.SetInputText(text);
            Ui.SetToolStatus("Xem lại câu rồi bấm Gửi (CAD phải đọc tài liệu nên có tốn token).");
        }

        private void ImportRuleFile()
        {
            var p = CurrentProject();
            if (p == null || p.Folders.Count == 0) { Ui.ShowToast("Gắn thư mục dự án (📁) trước rồi thêm bộ quy tắc.", ChatControl.ToastKind.Info, 6); return; }
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Chọn file quy tắc / tiêu chuẩn của dự án",
                Filter = "Quy tắc, tiêu chuẩn (Excel, Word, PDF, chữ)|*.xlsx;*.xlsm;*.docx;*.docm;*.pdf;*.md;*.txt;*.csv;*.rtf;*.html;*.htm|Mọi file (*.*)|*.*",
                InitialDirectory = Directory.Exists(p.Folders[0]) ? p.Folders[0] : null,
            };
            if (dlg.ShowDialog() == true) ReadRuleFile(p, dlg.FileName);
        }

        /// <summary>File có bảng đúng cột: vào thẳng bảng duyệt. Văn bản: soạn sẵn câu nhờ CAD đọc, người dùng bấm Gửi mới tốn token.</summary>
        private void ReadRuleFile(WorkProject p, string file)
        {
            if (p == null) return;
            var set = FoldersOf(p);
            string vpath = VirtualPath(set, file);
            string id = p.Id;
            Task.Run(() =>
            {
                List<Rule> rules = null;
                string error = null;
                int skipped = 0;
                try
                {
                    string advice = DocFormats.Advice(file);
                    if (advice != null) error = "Chưa đọc được loại file này. " + advice + " rồi thêm lại.";
                    else
                    {
                        rules = RuleImport.FromFile(file, Path.GetFileName(file), vpath, out skipped);
                        if (rules.Count == 0)
                        {
                            var c = FolderReader.ReadFile(file);
                            if (c.Unreadable) error = c.Text;
                        }
                    }
                }
                catch (Exception ex) { error = "Không đọc được file: " + ErrorText.Reason(ex) + "."; }
                Ui.Enqueue(() => Guard("rule file", () =>
                {
                    var now = CurrentProject();
                    if (now == null || now.Id != id) return;   // đã đổi đoạn chat trong lúc đọc
                    if (error != null) { Ui.AddErrorCard(Path.GetFileName(file) + ": " + error, false); return; }
                    if (rules.Count > 0)
                    {
                        Logger.Info($"rule file imported: {rules.Count} rule(s), {skipped} row(s) skipped");
                        var s = new RuleSet { Id = RuleLogic.NewId(), Name = RuleImport.NameOf(file) };
                        s.Rules.AddRange(rules);
                        int notes = rules.Count(r => r.Kind == "note");
                        Ui.ShowToast($"Lấy được {rules.Count} quy tắc từ bảng trong file, không dùng AI. Kiểm từng dòng rồi Lưu." + (notes > 0 ? $" {notes} dòng thiếu số hoặc đơn vị nên để dạng ghi chú." : "")
                            + (skipped > 0 ? $" Bỏ {skipped} dòng không có đối tượng." : ""), ChatControl.ToastKind.Info, 10);
                        OpenRuleWindow(p, s, true);
                        return;
                    }
                    if (vpath == null || vpath.Split('/').Any(RuleExport.IsFolderName))
                    {
                        Ui.AddNote(vpath == null
                            ? $"{Path.GetFileName(file)} nằm ngoài thư mục dự án nên CAD không đọc được. Chép file vào thư mục dự án rồi thêm lại."
                            : $"{Path.GetFileName(file)} là văn bản, CAD phải đọc để rút quy tắc, nhưng CAD không đọc trong thư mục \"{RuleExport.FolderName}\". Chuyển file ra một thư mục khác của dự án rồi thêm lại.");
                        return;
                    }
                    Prefill($"Đọc trọn file \"{vpath}\" và lập bộ quy tắc từ file này, ghi rõ điều khoản nguồn của từng quy tắc.");
                }));
            });
        }

        /// <summary>Đường dẫn đầy đủ → đường dẫn trong dự án ("/"); null = ngoài dự án.</summary>
        private static string VirtualPath(FolderSet set, string file)
        {
            if (set == null) return null;
            foreach (var r in set.Roots)
            {
                string root = r.Full.TrimEnd('\\', '/') + "\\";
                if (file.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return set.Join(r, file.Substring(root.Length).Replace('\\', '/'));
            }
            return null;
        }

        private void SaveRuleTemplate()
        {
            var p = CurrentProject();
            var dlg = new Microsoft.Win32.SaveFileDialog { Title = "Lưu file Excel mẫu", FileName = RuleImport.TemplateName, Filter = "Excel (*.xlsx)|*.xlsx", InitialDirectory = p != null && p.Folders.Count > 0 && Directory.Exists(p.Folders[0]) ? p.Folders[0] : null };
            if (dlg.ShowDialog() != true) return;
            try { File.WriteAllBytes(dlg.FileName, RuleImport.TemplateXlsx()); }
            catch (Exception ex) { Ui.ShowToast("Không lưu được file mẫu: " + ErrorText.Reason(ex), ChatControl.ToastKind.Error, 6); return; }
            Ui.ShowDone(new DoneItem { Title = "Đã lưu file Excel mẫu", Summary = dlg.FileName + ". Điền xong thì bấm 📏 ▸ Thêm bộ quy tắc từ file…" });
        }

        /// <summary>
        /// Đọc lại các bộ quy tắc của dự án và hiện thẻ chọn (không tự bật bộ nào). asked: người dùng bấm Quét lại nên trả lời cả khi
        /// không có bộ nào; tự chạy lúc gắn dự án thì chỉ hiện khi có gì để chọn.
        /// </summary>
        private void ScanRules(bool asked)
        {
            var p = CurrentProject();
            if (p == null || _transcript == null) return;
            var store = Rules(p);
            string id = p.Id, cur = _transcript.RuleSetId;
            Task.Run(() =>
            {
                var problems = new List<string>();
                List<RuleSet> sets;
                var views = new List<string>();
                var others = new List<string>();
                try
                {
                    sets = store.All(problems);
                    foreach (var f in store.RuleFolders)
                    {
                        RuleImport.Leftovers(f, out var v, out var o);
                        views.AddRange(v); others.AddRange(o);
                    }
                }
                catch (Exception ex) { Logger.Warn("rules scan: " + ex.Message); sets = new List<RuleSet>(); problems.Add(ErrorText.Reason(ex)); }
                Ui.Enqueue(() => Guard("rule rescan", () =>
                {
                    var now = CurrentProject();
                    if (now == null || now.Id != id) return;
                    ShowRuleBar(now);
                    if (!asked && sets.Count == 0 && views.Count == 0) return;
                    Ui.AddRuleSetsCard(now.Name, store.WriteFolder, sets.Select(s => (s.Id, s.Name, s.Rules.Count(r => r.Enabled), s.ReviewReason)).ToList(), cur, views, others.Select(Path.GetFileName).ToList(), problems);
                }));
            });
        }
    }
}
