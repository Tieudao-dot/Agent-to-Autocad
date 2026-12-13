using System;
using System.Windows;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    // ChatControl, part: "Thư mục làm việc" — nút 📁 (ẩn khi tính năng tắt), chọn thư mục, chip "📁 tên · N file".
    public sealed partial class ChatControl
    {
        private string _folderName;
        private int _folderFiles;
        private bool _folderFeature;

        /// <summary>Tính năng bật / tắt (FolderGate): tắt thì ẩn hẳn nút 📁 và chip.</summary>
        public void SetFolderFeature(bool enabled) => Ui(() =>
        {
            _folderFeature = enabled;
            _folderBtn.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
            RefreshChips();
        });

        /// <summary>Thư mục của đoạn chat đang mở (null = chưa gắn).</summary>
        public void SetWorkFolder(string name, int files) => Ui(() =>
        {
            _folderName = string.IsNullOrEmpty(name) ? null : name;
            _folderFiles = files;
            _folderBtn.ToolTip = _folderName == null
                ? "Thư mục — gắn thư mục tài liệu (Word, Excel, PDF có chữ, txt) cho đoạn chat này; Claude chỉ đọc, không sửa file"
                : $"Thư mục — đang gắn \"{_folderName}\"; bấm để chọn thư mục khác";
            RefreshChips();
        });

        /// <summary>Đang gắn thư mục (cho lệnh tự kiểm tra / test).</summary>
        public string WorkFolderName => _folderName;
        public bool FolderButtonVisible => _folderBtn.Visibility == Visibility.Visible;
        public bool FolderChipShown { get; private set; }

        private void AddFolderChip()
        {
            FolderChipShown = false;
            if (!_folderFeature || _folderName == null) return;
            FolderChipShown = true;
            string label = $"📁 {_folderName} · {_folderFiles}{(_folderFiles >= FolderReader.MaxFiles ? "+" : "")} file";
            _chips.Children.Add(Chip(label, () => FolderRemoveRequested?.Invoke(), "✕", () => BrowseFolder()));
        }

        private void BrowseFolder()
        {
            if (!_folderFeature) return;
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Chọn thư mục tài liệu cho đoạn chat này (Claude chỉ đọc, không sửa file)",
                ShowNewFolderButton = false,
            })
            {
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK || string.IsNullOrWhiteSpace(dlg.SelectedPath)) return;
                FolderChosen?.Invoke(dlg.SelectedPath);
            }
        }
    }
}
