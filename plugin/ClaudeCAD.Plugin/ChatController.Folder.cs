using System;
using System.Collections.Generic;
using System.IO;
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
            _folderTools = new FolderTools(() => FolderGate.Enabled ? _transcript?.WorkFolder : null, EncodeFolderImage);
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
            Task.Run(() =>
            {
                int n = CountFiles(root, out _);
                Ui.SetWorkFolder(Path.GetFileName(root.TrimEnd('\\', '/')), n);
            });
        }

        private static int CountFiles(string root, out string error)
        {
            error = FolderReader.CheckRoot(root);
            if (error != null) return 0;
            try { return FolderReader.List(root).Files.Count; }
            catch (Exception ex) { error = ex.Message; return 0; }
        }

        private void OnFolderChosen(string path)
        {
            if (!FolderGate.Enabled) return;
            if (_busy) { Ui.ShowToast("Claude đang làm, chờ xong lượt rồi đổi thư mục.", ChatControl.ToastKind.Info); return; }
            string why = FolderReader.CheckRoot(path);
            if (why != null) { Ui.ShowToast("Không dùng được thư mục này: " + why + ".", ChatControl.ToastKind.Warning, 6); return; }
            if (_transcript == null) return;
            _transcript.WorkFolder = Path.GetFullPath(path);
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
            SaveTranscript();
            ShowWorkFolder();
        }

        /// <summary>Phần "folder" của user_message: chỉ khi cổng bật và đoạn chat có thư mục dùng được.</summary>
        private void AddFolderToPayload(Dictionary<string, object> payload)
        {
            _folderTools?.NewTurn();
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
    }
}
