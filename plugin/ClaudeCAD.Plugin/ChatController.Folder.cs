using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.Sidecar;
using ClaudeCAD.Plugin.UI;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: "Thư mục làm việc" — thư mục gắn theo đoạn chat, cổng FolderGate, ba tool chỉ đọc
    // (docs/ke-hoach-thu-muc-lam-viec.md). Chỉ đọc: không có đường nào ghi, sửa, xóa file trong thư mục.
    public sealed partial class ChatController
    {
        private FolderTools _folderTools;

        public const string FolderNotice =
            "📁 Nội dung các file Claude đọc trong thư mục này sẽ được gửi tới Claude để trả lời. Claude chỉ đọc, không sửa, không xóa file. " +
            "File ẩn, file chứa khóa / mật khẩu (.env, .pem, .key, .pfx…) và file trên 20 MB không được đọc.";

        /// <summary>Gọi một lần trong constructor.</summary>
        private void InitFolder(ChatControl ui)
        {
            _folderTools = new FolderTools(() => FolderGate.Enabled ? _transcript?.WorkFolder : null, EncodeFolderImage, () => _transcript?.WorkScope);
            try
            {
                // thư mục plugin (và thư mục bundle chứa nó) không được chọn làm thư mục làm việc
                string dll = PluginPaths.DllDirectory;
                if (!string.IsNullOrEmpty(dll))
                {
                    FolderReader.ExtraBlocked.Add(dll);
                    var parent = Path.GetDirectoryName(dll);
                    if (!string.IsNullOrEmpty(parent) && parent.EndsWith(".bundle", StringComparison.OrdinalIgnoreCase)) FolderReader.ExtraBlocked.Add(parent);
                    var contents = PluginPaths.ContentsDirectory;
                    if (!string.IsNullOrEmpty(contents)) FolderReader.ExtraBlocked.Add(contents);
                }
            }
            catch (Exception ex) { Logger.Warn("folder: blocked list: " + ex.Message); }
            ui.FolderChosen += path => Guard("folder", () => OnFolderChosen(path));
            ui.FolderRemoveRequested += () => Guard("folder", RemoveWorkFolder);
            ui.FolderPickerRequested += () => Guard("folder", OpenFolderPicker);
            ui.FolderScopeChosen += files => Guard("folder", () => OnFolderScopeChosen(files));
            FolderGate.Changed += OnFolderGateChanged;
        }

        /// <summary>Ảnh trong thư mục → cùng cách thu nhỏ / nén như ảnh đính kèm (cạnh dài ≤ 1568 px, PNG hoặc JPEG ≤ 3,5 MB).</summary>
        private static FolderImage EncodeFolderImage(string path)
        {
            var a = ImageAttachment.FromFile(path);
            return new FolderImage { MediaType = a.MediaType, Base64 = a.Base64, Width = a.Width, Height = a.Height };
        }

        private void DisposeFolder() => FolderGate.Changed -= OnFolderGateChanged;

        /// <summary>Cổng đổi (thread Bảo mật gọi FolderGate.Set): hiện / ẩn nút; tool bị từ chối ngay trong FolderTools.</summary>
        private void OnFolderGateChanged()
        {
            Logger.Info("folder feature " + (FolderGate.Enabled ? "on" : "off"));
            ShowWorkFolder();
        }

        /// <summary>Nút 📁 và chip theo cổng + thư mục của đoạn chat đang mở (gọi khi đổi đoạn chat / bản vẽ).</summary>
        private void ShowWorkFolder()
        {
            bool on = FolderGate.Enabled;
            Ui.SetFolderFeature(on);
            string root = on ? _transcript?.WorkFolder : null;
            if (root == null) { Ui.SetWorkFolder(null, 0); return; }
            var scope = _transcript?.WorkScope;
            Task.Run(() =>
            {
                var files = ListFiles(root);
                int inScope = scope == null || scope.Count == 0 ? -1 : FolderScope.Count(scope, files);
                Ui.SetWorkFolder(Path.GetFileName(root.TrimEnd('\\', '/')), files.Count, inScope);
            });
        }

        private static List<string> ListFiles(string root)
        {
            if (FolderReader.CheckRoot(root) != null) return new List<string>();
            try { return FolderReader.List(root).Files.Select(f => f.Path).ToList(); }
            catch (Exception) { return new List<string>(); }
        }

        /// <summary>Bấm chip 📁: liệt kê file (ngoài luồng chính) rồi mở bảng tick.</summary>
        private void OpenFolderPicker()
        {
            string root = FolderGate.Enabled ? _transcript?.WorkFolder : null;
            if (root == null) return;
            if (_busy) { Ui.ShowToast("Claude đang làm, chờ xong lượt rồi đổi phạm vi.", ChatControl.ToastKind.Info); return; }
            var scope = _transcript.WorkScope ?? new List<string>();
            Task.Run(() =>
            {
                string why = FolderReader.CheckRoot(root);
                if (why != null) { Ui.ShowToast("Không đọc được thư mục: " + why + ".", ChatControl.ToastKind.Warning, 6); return; }
                Ui.ShowFolderPicker(Path.GetFileName(root.TrimEnd('\\', '/')), ListFiles(root), scope);
            });
        }

        private void OnFolderScopeChosen(List<string> files)
        {
            if (_transcript?.WorkFolder == null || !FolderGate.Enabled) return;
            if (_busy) { Ui.ShowToast("Claude đang làm, chờ xong lượt rồi đổi phạm vi.", ChatControl.ToastKind.Info); return; }
            string root = _transcript.WorkFolder;
            Task.Run(() =>
            {
                var scope = FolderScope.Compact(files ?? new List<string>(), ListFiles(root));
                Ui.Enqueue(() =>
                {
                    if (_transcript?.WorkFolder != root) return;   // đoạn chat / thư mục đã đổi trong lúc chờ
                    _transcript.WorkScope = scope.Count > 0 ? scope : null;
                    SaveTranscript();
                    Logger.Info("folder scope: " + (scope.Count == 0 ? "whole folder" : scope.Count + " item(s)"));
                    ShowWorkFolder();
                });
            });
        }

        private void OnFolderChosen(string path)
        {
            if (!FolderGate.Enabled) return;
            if (_busy) { Ui.ShowToast("Claude đang làm, chờ xong lượt rồi đổi thư mục.", ChatControl.ToastKind.Info); return; }
            string why = FolderReader.CheckRoot(path);
            if (why != null) { Ui.ShowToast("Không dùng được thư mục này: " + why + ".", ChatControl.ToastKind.Warning, 6); return; }
            if (_transcript == null) return;
            _transcript.WorkFolder = Path.GetFullPath(path);
            _transcript.WorkScope = null; // a new folder starts with all of it
            SaveTranscript();
            Logger.Info("folder attached: " + Path.GetFileName(_transcript.WorkFolder.TrimEnd('\\', '/')));
            if (!_settings.FolderNoticeShown)
            {
                _settings.FolderNoticeShown = true;
                _settings.Save();
                Ui.AddNote(FolderNotice);
            }
            ShowWorkFolder();
        }

        private void RemoveWorkFolder()
        {
            if (_transcript == null || _transcript.WorkFolder == null) return;
            if (_busy) { Ui.ShowToast("Claude đang làm, chờ xong lượt rồi bỏ thư mục.", ChatControl.ToastKind.Info); return; }
            _transcript.WorkFolder = null;
            _transcript.WorkScope = null;
            SaveTranscript();
            ShowWorkFolder();
        }

        /// <summary>Phần "folder" của user_message: chỉ khi cổng bật và đoạn chat có thư mục dùng được.</summary>
        private void AddFolderToPayload(Dictionary<string, object> payload)
        {
            _folderTools?.NewTurn();
            _attachedTools?.NewTurn();
            string root = FolderGate.Enabled ? _transcript?.WorkFolder : null;
            if (root == null || FolderReader.CheckRoot(root) != null) return;
            payload["folder"] = new Dictionary<string, object> { ["name"] = Path.GetFileName(root.TrimEnd('\\', '/')) };
        }

        /// <summary>Ba tool thư mục: ngoài luồng chính AutoCAD (đọc file lớn không làm treo AutoCAD).</summary>
        private Task<Dictionary<string, object>> HandleFolderToolAsync(Dictionary<string, object> msg)
        {
            string id = msg.TryGetValue("id", out var idv) ? idv as string : null;
            string tool = msg.TryGetValue("tool", out var tv) ? tv as string : null;
            return Task.Run(() =>
            {
                try
                {
                    var p = new Params(tool, msg.TryGetValue("params", out var pv) ? pv as Dictionary<string, object> : null);
                    return ToolDispatcher.Ok(id, _folderTools.Run(tool, p));
                }
                catch (Exception ex)
                {
                    Logger.Info($"tool {tool} refused / failed: {(ex is ToolException te ? te.Code : ex.GetType().Name)}");
                    return ToolDispatcher.ErrorEnvelope(id, tool, ex);
                }
            });
        }

        // ---------------------------------------------------------------- file đính kèm (Word / Excel / PDF / chữ)

        private AttachedFileTools _attachedTools;

        /// <summary>Phần "files" của attachments: file ngắn nhúng chữ, file dài chỉ gửi tên / số trang; ghi nhớ file để tool đọc từng phần.</summary>
        private void AddFilesToPayload(Dictionary<string, object> attachments, ComposedMessage m)
        {
            var reg = _transcript?.AttachedFiles;
            foreach (var f in m.Files)
            {
                // a name already used by another file of this chat would let attached_read open the wrong one
                if (reg != null && reg.TryGetValue(f.Name, out var old) && !string.Equals(old, f.Path, StringComparison.OrdinalIgnoreCase))
                    f.Name = FileAttachments.UniqueName(f.Name, n => reg.ContainsKey(n));
                if (reg != null) reg[f.Name] = f.Path;
                Logger.Info($"attach file: {f.Name} ({f.Kind}, {(f.Bytes + 1023) / 1024} KB, {(f.Mode == AttachedMode.Inline ? "inline" : "tool")})");
            }
            attachments["files"] = m.Files.Select(f => (object)f.ToPayload()).ToList();
        }

        private AttachedFileTools AttachedTools()
        {
            if (_attachedTools == null) _attachedTools = new AttachedFileTools(() => _transcript?.AttachedFiles);
            return _attachedTools;
        }

        /// <summary>Tool attached_read: ngoài luồng chính AutoCAD, chỉ đọc đúng file đã đính kèm trong đoạn chat này.</summary>
        private Task<Dictionary<string, object>> HandleAttachedToolAsync(Dictionary<string, object> msg)
        {
            string id = msg.TryGetValue("id", out var idv) ? idv as string : null;
            string tool = msg.TryGetValue("tool", out var tv) ? tv as string : null;
            var tools = AttachedTools();
            return Task.Run(() =>
            {
                try
                {
                    var p = new Params(tool, msg.TryGetValue("params", out var pv) ? pv as Dictionary<string, object> : null);
                    return ToolDispatcher.Ok(id, tools.Run(tool, p));
                }
                catch (Exception ex)
                {
                    Logger.Info($"tool {tool} refused / failed: {(ex is ToolException te ? te.Code : ex.GetType().Name)}");
                    return ToolDispatcher.ErrorEnvelope(id, tool, ex);
                }
            });
        }
    }
}
