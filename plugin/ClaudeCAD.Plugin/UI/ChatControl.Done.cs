using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    /// <summary>Một việc vừa làm xong, hiện trên popup "Đã xong" (FB-14).</summary>
    public sealed class DoneItem
    {
        public string Glyph = "✓", Title = "Đã xong", Summary = "";
        /// <summary>Nội dung đầy đủ (Markdown) ở phần trên.</summary>
        public string Markdown = "";
        public List<AskRow> Rows = new List<AskRow>();
        /// <summary>Mục "CAD đã tự quyết" (FB-24), đứng trên cùng.</summary>
        public List<AskRow> Decisions = new List<AskRow>();
        public List<string> Zoom;
        /// <summary>Nút thêm (vd. "Xem vi phạm"); bấm xong đóng popup.</summary>
        public string MoreLabel;
        public Action More;
        /// <summary>Lượt vẽ hoàn tác được bằng một lệnh U; chỉ còn hiệu lực tới khi có thay đổi khác.</summary>
        public bool CanUndo;
        /// <summary>Kết quả của một lượt: khung chat đã có sẵn câu trả lời nên không ghi thêm dòng.</summary>
        public bool Turn;
        public DateTime At = DateTime.Now;
    }

    // ChatControl, part: popup báo làm xong (FB-14, docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md mục 24).
    public sealed partial class ChatControl
    {
        private const int MaxDone = 20;
        private readonly List<DoneItem> _done = new List<DoneItem>();   // mới nhất đứng đầu
        private AskWindow _doneWindow;
        private DoneItem _undoItem;
        private bool _undoOk;

        /// <summary>
        /// Báo làm xong: popup đứng yên tới khi bấm Đóng / Esc; nhiều việc xong liên tiếp gộp vào một popup. Tắt popup trong ⚙ thì
        /// việc ngoài lượt báo bằng dòng nổi như trước.
        /// </summary>
        public void ShowDone(DoneItem item) => Ui(() =>
        {
            if (!item.Turn)
            {
                AddNote(item.Glyph + " " + item.Title + (item.Summary.Length > 0 ? ": " + item.Summary : ""));
                if (_settings == null || !_settings.DonePopup) ShowToast(item.Title + (item.Summary.Length > 0 ? ". " + item.Summary : ""), item.Glyph == "✓" ? ToastKind.Success : ToastKind.Warning, 6);
            }
            if (_settings != null && !_settings.DonePopup) return;
            _done.Insert(0, item);
            if (_done.Count > MaxDone) _done.RemoveAt(MaxDone);
            if (item.CanUndo) { _undoItem = item; _undoOk = true; }
            RefreshDone(true);
        });

        private void RefreshDone(bool show)
        {
            if (_done.Count == 0 || (_doneWindow == null && !show)) return;
            var view = DoneView();
            try
            {
                if (_doneWindow != null)
                {
                    _doneWindow.Set(view);
                    if (show && _doneWindow.WindowState == WindowState.Minimized) _doneWindow.WindowState = WindowState.Normal;
                }
                else
                {
                    var w = new AskWindow(Resources, FontFamily, FontSize, done: true);
                    w.Closed += (s, e) => { if (_doneWindow == w) { _doneWindow = null; _done.Clear(); _undoItem = null; } };
                    w.Set(view);
                    _doneWindow = w;
                    ShowWindow(w);
                }
                RaiseAsk();
            }
            catch (Exception ex) { _doneWindow = null; _done.Clear(); Logger.Warn("done window: " + ex.Message); }   // khung chat vẫn có đủ nội dung
        }

        /// <summary>Popup câu hỏi luôn nằm trên popup làm xong.</summary>
        private void RaiseAsk()
        {
            if (_askWindow == null || !_askWindow.IsVisible) return;
            _askWindow.Topmost = true;
            _askWindow.Topmost = false;
        }

        private AskView DoneView()
        {
            var last = _done[0];
            var v = new AskView { Glyph = last.Glyph, Title = _done.Count == 1 ? last.Title : $"{_done.Count} việc đã xong", Text = (_done.Count > 1 ? last.Title + ": " : "") + last.Summary, ZoomRow = h => ZoomRequested?.Invoke(h) };
            if (PopupFile != null) v.Title += " — " + PopupFile;
            foreach (var d in _done)
            {
                var s = new AskSection { Markdown = d.Markdown };
                if (_done.Count > 1) v.Top.Add(new AskSection { Rows = { new AskRow($"{d.Glyph} {d.At:HH:mm} · {d.Title}" + (d.Summary.Length > 0 ? ": " + d.Summary : ""), bold: true) } });
                if (d.Decisions.Count > 0) v.Top.Add(new AskSection { Rows = d.Decisions });
                s.Rows.AddRange(d.Rows);
                v.Top.Add(s);
            }
            v.Buttons.Add(("Đóng", "Đóng thông báo (Esc)", CloseDone));
            if (last.More != null) v.Buttons.Add((last.MoreLabel, "", () => { var more = last.More; CloseDone(); more(); }));
            if (last.Zoom != null && last.Zoom.Count > 0) v.Zoom = () => ZoomRequested?.Invoke(last.Zoom);
            if (_undoOk && _undoItem == last) v.Buttons.Add(("↶ Hoàn tác lượt này", "Hoàn tác toàn bộ thay đổi của lượt này (một lệnh U)", () => UndoTurnRequested?.Invoke()));
            return v;
        }

        /// <summary>Nút Hoàn tác chỉ còn khi lượt đó vẫn là thay đổi cuối của bản vẽ.</summary>
        public void SetDoneUndo(bool available) => Ui(() => DoneUndoChanged(available));

        private void DoneUndoChanged(bool available)
        {
            if (_undoOk == available) return;
            _undoOk = available;
            RefreshDone(false);
        }

        /// <summary>Đổi bản vẽ / đoạn chat: popup vẫn đứng yên chờ Đóng, nhưng không còn nút trỏ vào bản vẽ cũ.</summary>
        private void DetachDone()
        {
            _undoItem = null; _undoOk = false;
            foreach (var d in _done) { d.Zoom = null; d.More = null; foreach (var r in d.Rows.Concat(d.Decisions)) r.Handles = null; }
            RefreshDone(false);
        }

        public void CloseDone()
        {
            try { _doneWindow?.Close(); } catch (InvalidOperationException) { }
        }

        // ---- test
        public AskWindow DoneWindowForTest => _doneWindow;
    }
}
