using System.Collections.Generic;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Các lượt chat đang nằm trên cùng ngăn xếp hoàn tác của AutoCAD: mỗi lượt một nhóm, cộng một bước nếu plugin đánh dấu vi phạm
    /// sau lượt đó (đánh dấu nằm ngoài nhóm hoàn tác của lượt, FB-15).
    /// </summary>
    public sealed class UndoLedger
    {
        private readonly List<int> _steps = new List<int>();   // cuối = trên cùng

        public int Turns => _steps.Count;
        public void Reset() => _steps.Clear();
        public void AddTurn() => _steps.Add(1);
        /// <summary>Vừa ghi thêm một bước (đánh dấu) lên trên lượt cuối.</summary>
        public void AddMark() { if (_steps.Count > 0) _steps[_steps.Count - 1]++; }
        /// <summary>Một lệnh U vừa chạy.</summary>
        public void Undone()
        {
            if (_steps.Count == 0) return;
            if (--_steps[_steps.Count - 1] == 0) _steps.RemoveAt(_steps.Count - 1);
        }
        /// <summary>Số lệnh U để hoàn tác n lượt cuối (lượt không có trong sổ tính một lệnh).</summary>
        public int StepsFor(int n) => _steps.Skip(System.Math.Max(0, _steps.Count - n)).Sum() + System.Math.Max(0, n - _steps.Count);
    }
}
