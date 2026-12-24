using System;
using System.Collections.Generic;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Xong một hay nhiều góp ý: mọi việc sổ sách đi kèm (lần sửa, khung tên, bảng, mây, đánh dấu góp ý), lập một lần để người dùng duyệt một lần
    /// (docs/ke-hoach-ve-shop.md, sửa theo góp ý).
    /// </summary>
    public sealed class CommentFinish
    {
        public sealed class Row
        {
            public ShopSheet Sheet;
            public List<ShopComment> Comments;
            /// <summary>Số lần sửa; "" = không ghi lần sửa.</summary>
            public string Revision = "";
            /// <summary>Lần sửa đang mở (chưa trình): ghi thêm vào đó, không tăng số cho từng góp ý.</summary>
            public bool Reuse;
            /// <summary>Tờ nằm trong bản vẽ đang mở.</summary>
            public bool Here;
        }

        public readonly List<Row> Rows = new List<Row>();
        public string Text = "", Date = "";

        /// <param name="file">đường dẫn trong dự án của bản vẽ đang mở.</param>
        public static CommentFinish Plan(ShopProject d, IList<int> items, string text, string date, string no, bool revise, string file)
        {
            var f = new CommentFinish { Text = (text ?? "").Trim(), Date = date };
            if (items.Count == 0) throw ToolException.Invalid("finish_comments: cần items (số góp ý trong sổ).");
            if (f.Text.Length == 0) throw ToolException.Invalid("finish_comments: cần text (đã sửa gì).");
            var all = ShopComments.All(d);
            var picked = items.Distinct().Select(n => all.FirstOrDefault(c => c.No == n) ?? throw ToolException.Invalid($"finish_comments: sổ không có góp ý số {n}.")).ToList();
            var closed = picked.Where(c => !c.Open).Select(c => c.No).ToList();
            if (closed.Count > 0) throw ToolException.Invalid("finish_comments: góp ý đã đánh dấu xử lý rồi: " + string.Join(", ", closed) + ".");
            var lost = picked.Where(c => c.Sheet(d) == null).Select(c => c.No).ToList();
            if (lost.Count > 0) throw ToolException.Invalid("finish_comments: chưa rõ góp ý " + string.Join(", ", lost) + " thuộc tờ nào. Hỏi người dùng; góp ý chung không thuộc tờ nào thì đánh dấu bằng folder_sheets action comment.");
            foreach (var g in picked.GroupBy(c => c.Sheet(d)))
            {
                var row = new Row { Sheet = g.Key, Comments = g.ToList(), Here = file != null && g.Key.File.Equals(file, StringComparison.OrdinalIgnoreCase) };
                if (revise)
                {
                    string last = ShopRecords.LastRevision(g.Key);
                    row.Reuse = last.Length > 0 && string.IsNullOrWhiteSpace(no) && !ShopRecords.Submittals(g.Key).Any(s => ShopRecords.S(s, "rev").Equals(last, StringComparison.OrdinalIgnoreCase));
                    row.Revision = row.Reuse ? last : !string.IsNullOrWhiteSpace(no) ? no.Trim() : ShopRecords.Next(last.Length > 0 ? last : g.Key.Revision) ?? throw ToolException.Invalid($"Tờ {g.Key.Number}: không suy được số lần sửa kế tiếp. Hỏi người dùng rồi truyền no.");
                }
                f.Rows.Add(row);
            }
            return f;
        }

        /// <summary>Ghi vào danh sách tờ: lần sửa và góp ý. Gọi sau khi khung tên đã ghi được.</summary>
        public void Apply(ShopProject d)
        {
            foreach (var r in Rows)
            {
                var s = d.Sheets.FirstOrDefault(x => !x.Planned && x.Place == r.Sheet.Place) ?? throw ToolException.Invalid($"finish_comments: tờ {r.Sheet.Number} không còn trong danh sách, quét lại rồi làm lại.");
                if (r.Revision.Length > 0)
                {
                    if (r.Reuse) ShopRecords.ExtendRevision(s, r.Revision, Date, Text); else ShopRecords.AddRevision(s, r.Revision, Date, Text);
                    if (r.Here) { s.Revision = r.Revision; s.Date = Date; }
                }
                foreach (var c in r.Comments) ShopComments.Close(d, c.No, "done", Text, Date);
            }
        }

        /// <summary>Các việc sẽ làm, để hiện nguyên trên thẻ hỏi.</summary>
        public List<string> Lines(Func<Row, string> title, string cloud)
        {
            var l = new List<string>();
            foreach (var r in Rows)
            {
                string on = "Tờ " + r.Sheet.Number + ": ";
                if (r.Revision.Length > 0)
                {
                    l.Add(on + (r.Reuse ? $"ghi thêm vào lần sửa {r.Revision} (chưa trình)" : $"thêm lần sửa {r.Revision}") + $", ngày {Date}: {Text}");
                    l.Add(on + (r.Here ? title(r) : $"khung tên ở {r.Sheet.File} CHƯA đổi vì file không mở ở đây; sẽ hỏi riêng"));
                }
                foreach (var c in r.Comments) l.Add(on + $"góp ý {c.No} ghi là đã sửa ({c.Short})");
            }
            if (cloud != null) l.Add(cloud);
            if (Rows.Any(r => r.Here && r.Revision.Length > 0)) l.Add("Cập nhật bảng lần sửa và danh mục trong bản vẽ đang mở, nếu có");
            return l;
        }

        /// <summary>Gộp các hình bao gần nhau thành một vùng khoanh mây.</summary>
        public static List<double[]> Areas(IEnumerable<double[]> boxes, double pad)
        {
            var l = boxes.Select(b => new[] { b[0] - pad, b[1] - pad, b[2] + pad, b[3] + pad }).ToList();
            for (bool again = true; again;)
            {
                again = false;
                for (int i = 0; i < l.Count && !again; i++)
                    for (int j = i + 1; j < l.Count && !again; j++)
                    {
                        if (l[i][0] > l[j][2] || l[j][0] > l[i][2] || l[i][1] > l[j][3] || l[j][1] > l[i][3]) continue;
                        l[i] = new[] { Math.Min(l[i][0], l[j][0]), Math.Min(l[i][1], l[j][1]), Math.Max(l[i][2], l[j][2]), Math.Max(l[i][3], l[j][3]) };
                        l.RemoveAt(j);
                        again = true;
                    }
            }
            return l;
        }
    }

    /// <summary>Chỗ của một góp ý trên trang PDF (tỷ lệ của trang) → chỗ trên tờ giấy và trong Model.</summary>
    public static class CommentPlace
    {
        /// <param name="region">[trái, trên, rộng, cao], phần của trang.</param>
        /// <param name="page">tờ giấy trong bản vẽ [x1, y1, x2, y2].</param>
        public static double[] OnPaper(IList<double> region, double[] page)
        {
            double w = page[2] - page[0], h = page[3] - page[1];
            return new[] { page[0] + region[0] * w, page[3] - (region[1] + region[3]) * h, page[0] + (region[0] + region[2]) * w, page[3] - region[1] * h };
        }

        /// <summary>
        /// Tờ giấy của một trang. limits (mép giấy AutoCAD ghi trong trang) khớp khổ giấy thì dùng; không thì lấy khung tên làm tâm. frame = null khi không biết.
        /// </summary>
        public static double[] Page(double[] limits, double[] frame, double w, double h)
        {
            bool Near(double a, double b) => Math.Abs(a - b) <= b * 0.02;
            if (limits != null && Near(limits[2] - limits[0], w) && Near(limits[3] - limits[1], h)) return limits;
            // khung tên chỉ dùng được khi nó là cả khung bản vẽ, không phải ô tên ở góc
            if (frame == null || frame[2] - frame[0] < w * 0.7 || frame[3] - frame[1] < h * 0.7) return null;
            double cx = (frame[0] + frame[2]) / 2, cy = (frame[1] + frame[3]) / 2;
            return new[] { cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2 };
        }

        /// <summary>Vùng tương ứng trong Model qua khung nhìn chứa tâm vùng đó; null = chỗ này không nằm trong khung nhìn nào.</summary>
        public static double[] InModel(double[] box, IEnumerable<CadViewport> viewports)
        {
            double cx = (box[0] + box[2]) / 2, cy = (box[1] + box[3]) / 2;
            var v = viewports.Where(x => x.Center != null && x.Window != null && x.Width > 0 && x.Height > 0 && Math.Abs(cx - x.Center[0]) <= x.Width / 2 && Math.Abs(cy - x.Center[1]) <= x.Height / 2).OrderBy(x => x.Width * x.Height).FirstOrDefault();
            if (v == null) return null;
            double kx = (v.Window[2] - v.Window[0]) / v.Width, ky = (v.Window[3] - v.Window[1]) / v.Height, x0 = v.Center[0] - v.Width / 2, y0 = v.Center[1] - v.Height / 2;
            return new[] { v.Window[0] + (box[0] - x0) * kx, v.Window[1] + (box[1] - y0) * ky, v.Window[0] + (box[2] - x0) * kx, v.Window[1] + (box[3] - y0) * ky };
        }

        /// <summary>"gopy:3" → 3; không phải liên kết góp ý → null.</summary>
        public static int? FromUrl(string url) => url != null && url.StartsWith("gopy:", StringComparison.OrdinalIgnoreCase) && int.TryParse(url.Substring(5).Trim(), out int n) && n > 0 ? n : (int?)null;
    }
}
