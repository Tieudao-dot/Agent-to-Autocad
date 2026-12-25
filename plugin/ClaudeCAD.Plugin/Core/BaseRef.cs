using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// "Bản vẽ gốc" G3 (docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md): bản vẽ gốc gắn làm NỀN (xref overlay) trong bản vẽ đang mở.
    /// Đối tượng bên trong nền được gọi bằng "TÊN-NỀN|handle" (giống cách AutoCAD đặt tên layer của xref), dùng được ở mọi chỗ
    /// nhận handle của bắt điểm ({"snap": "end", "of": "HaTang|2F1A"}) và get_snap_points. Phần không phụ thuộc AutoCAD ở đây.
    /// </summary>
    public static class BaseRef
    {
        private static readonly Regex Rx = new Regex(@"^([^|<>/\\"":;?*=`]{1,100})\|([0-9A-Fa-f]{1,16})$");

        /// <summary>"HaTang|2F1A" → ("HaTang", "2F1A"). false = không phải tham chiếu vào nền.</summary>
        public static bool TrySplit(string s, out string xref, out string handle)
        {
            xref = handle = null;
            if (string.IsNullOrEmpty(s)) return false;
            var m = Rx.Match(s.Trim());
            if (!m.Success) return false;
            xref = m.Groups[1].Value.Trim();
            handle = m.Groups[2].Value.ToUpperInvariant();
            return xref.Length > 0;
        }

        public static string Make(string xref, string handle) => xref + "|" + handle;

        /// <summary>
        /// Tỷ lệ chèn nền để trùng kích thước thật: mm của một đơn vị nền / mm của một đơn vị bản vẽ đang mở (mét → mm = 1000).
        /// Một bên không đặt đơn vị: 1 kèm ghi chú (không đoán).
        /// </summary>
        public static double UnitScale(int baseInsUnits, int hostInsUnits, out string note)
        {
            note = null;
            var (bn, bmm) = CadProfile.Units(baseInsUnits);
            var (hn, hmm) = CadProfile.Units(hostInsUnits);
            if (bmm <= 0 || hmm <= 0)
            {
                note = $"Không đổi đơn vị (nền: {bn}, bản vẽ đang mở: {hn}): chèn tỷ lệ 1. Hỏi khách đơn vị nếu kích thước lệch.";
                return 1;
            }
            double s = bmm / hmm;
            if (Math.Abs(s - 1) > 1e-12) note = $"Nền đơn vị {bn}, bản vẽ đang mở {hn}: chèn tỷ lệ {ProjectStandard.Num(s)}."
                // FB-29: bản vẽ bắt đầu từ mẫu inch thường vẽ theo mm mà vẫn ghi đơn vị inch
                + (baseInsUnits == 1 || hostInsUnits == 1 ? " Bản vẽ ghi đơn vị inch có thể thật ra vẽ theo mm: đo một kích thước đã biết (cửa, cột) trong nền trước khi dùng; lệch 25,4 lần thì hỏi khách." : "");
            return s;
        }

        /// <summary>
        /// Nền đang gắn có phải file này không (FB-30). loaded = file AutoCAD thật sự đã nạp cho nền: có thì chỉ tin nó. Nền chưa nạp thì ghép
        /// đường dẫn ghi trong bản vẽ với thư mục của bản vẽ; bản vẽ chưa lưu (hostFile null) thì với thư mục làm việc.
        /// </summary>
        public static bool IsSameFile(string file, string loaded, string pathName, string hostFile, string workDir)
        {
            if (!string.IsNullOrEmpty(loaded) && System.IO.Path.IsPathRooted(loaded)) return SaveCheck.SameFile(loaded, file);
            if (string.IsNullOrEmpty(pathName)) return false;
            try
            {
                if (System.IO.Path.IsPathRooted(pathName)) return SaveCheck.SameFile(pathName, file);
                string dir = string.IsNullOrEmpty(hostFile) ? workDir : System.IO.Path.GetDirectoryName(hostFile);
                return !string.IsNullOrEmpty(dir) && SaveCheck.SameFile(System.IO.Path.Combine(dir, pathName), file);
            }
            catch (ArgumentException) { return false; }
        }

        /// <summary>Tên xref từ tên file: bỏ ký tự AutoCAD không cho trong tên block; trùng thì thêm -2, -3…</summary>
        public static string XrefName(string fileName, Func<string, bool> taken)
        {
            // không dùng Path.GetFileNameWithoutExtension: .NET Framework (AutoCAD 2022–2024) ném lỗi khi tên có ký tự như "|"
            string n = fileName ?? "";
            n = n.Substring(n.LastIndexOfAny(new[] { '/', '\\' }) + 1);
            int dot = n.LastIndexOf('.');
            if (dot >= 0) n = n.Substring(0, dot);
            n = Regex.Replace(n, @"[<>/\\"":;?*|,=`]", "_").Trim();
            if (n.Length == 0) n = "NEN";
            if (n.Length > 60) n = n.Substring(0, 60);
            string name = n;
            for (int i = 2; taken != null && taken(name) && i < 1000; i++) name = n + "-" + i;
            return name;
        }

        /// <summary>Hộp [minX, minY] – [maxX, maxY] nằm hẳn ngoài mọi phạm vi nền (mỗi phạm vi nới thêm margin × cạnh lớn).</summary>
        public static bool OutsideAll(double[] min, double[] max, IList<double[]> bases, double margin = 0.05)
        {
            if (min == null || max == null || bases == null || bases.Count == 0) return false;
            foreach (var b in bases)
            {
                double pad = Math.Max(b[2] - b[0], b[3] - b[1]) * margin;
                bool overlap = max[0] >= b[0] - pad && min[0] <= b[2] + pad && max[1] >= b[1] - pad && min[1] <= b[3] + pad;
                if (overlap) return false;
            }
            return true;
        }
    }
}
