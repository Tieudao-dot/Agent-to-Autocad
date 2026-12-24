using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Đánh số ký hiệu trên mặt bằng (docs/ke-hoach-ve-shop.md, việc 5): thứ tự theo hàng / cột, số tiếp theo.</summary>
    public static class BlockNumbering
    {
        /// <summary>
        /// Thứ tự: rows = từ trên xuống, mỗi hàng trái sang phải; columns = trái sang phải, mỗi cột trên xuống. Lệch nhau dưới tolerance thì cùng hàng / cột.
        /// </summary>
        public static List<int> Order(IList<double[]> pts, bool columns, double tolerance)
        {
            double Main(int i) => columns ? pts[i][0] : -pts[i][1];
            double Cross(int i) => columns ? -pts[i][1] : pts[i][0];
            var res = new List<int>();
            var band = new List<int>();
            double start = 0;
            foreach (int i in Enumerable.Range(0, pts.Count).OrderBy(Main))
            {
                if (band.Count > 0 && Main(i) - start > tolerance) { res.AddRange(band.OrderBy(Cross)); band.Clear(); }
                if (band.Count == 0) start = Main(i);
                band.Add(i);
            }
            res.AddRange(band.OrderBy(Cross));
            return res;
        }

        public static string Format(string prefix, int n, int digits) => (prefix ?? "") + n.ToString(CultureInfo.InvariantCulture).PadLeft(Math.Max(1, digits), '0');

        /// <summary>Số lớn nhất đang dùng với tiền tố này (0 = chưa có).</summary>
        public static int Max(IEnumerable<string> values, string prefix) => values
            .Select(v => (v ?? "").Trim()).Where(v => v.StartsWith(prefix ?? "", StringComparison.OrdinalIgnoreCase))
            .Select(v => int.TryParse(v.Substring((prefix ?? "").Length), NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0).DefaultIfEmpty(0).Max();
    }
}
