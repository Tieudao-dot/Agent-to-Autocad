using System;
using System.Collections.Generic;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Bảng tình trạng các tờ, hiện ngay trong khung chat. Suy từ danh sách tờ, sổ trình duyệt và sổ góp ý; không đọc bản vẽ.</summary>
    public static class ShopBoard
    {
        public const int MaxRows = 60;

        public static string Status(ShopSheet s)
        {
            if (s.Planned) return "Chưa vẽ";
            var last = ShopRecords.Submittals(s).LastOrDefault();
            if (last == null) return "Đang vẽ";
            string st = ShopRecords.S(last, "status"), rev = ShopRecords.LastRevision(s), sent = ShopRecords.S(last, "sent"), back = ShopRecords.S(last, "returned");
            bool newer = !ShopRecords.S(last, "rev").Equals(rev.Length > 0 ? rev : s.Revision, StringComparison.OrdinalIgnoreCase);
            if (newer) return "Đã sửa, chưa trình lại";
            if (st == "pending") return "Đã trình " + sent + ", chờ trả lời";
            if (st == "revise" || st == "rejected") return "Bị trả " + back + ", cần sửa";
            return (ShopRecords.Statuses.TryGetValue(st, out var n) ? n : st) + " " + back;
        }

        /// <summary>Việc còn phải làm đứng trước.</summary>
        private static int Order(string status, int open) => status.StartsWith("Bị trả", StringComparison.Ordinal) ? 0 : open > 0 ? 1 : status.StartsWith("Đã sửa", StringComparison.Ordinal) ? 2 : status == "Đang vẽ" ? 3 : status == "Chưa vẽ" ? 4 : status.StartsWith("Đã trình", StringComparison.Ordinal) ? 5 : 6;

        public static string Group(string status) => status.StartsWith("Đã trình", StringComparison.Ordinal) ? "Đã trình, chờ trả lời" : status.StartsWith("Bị trả", StringComparison.Ordinal) ? "Bị trả, cần sửa" : status.TrimEnd("0123456789/ ".ToCharArray());

        private static string Cell(string s) => (s ?? "").Replace("\r", " ").Replace("\n", " ").Replace("|", "/").Replace("[", "(").Replace("]", ")").Replace("*", "").Replace("`", "'").Trim();

        public static string Markdown(ShopProject d)
        {
            if (d.Sheets.Count == 0) return "Dự án chưa có danh sách tờ. Nhắn \"quét danh sách tờ\" để CAD đọc khung tên các bản vẽ.";
            var open = ShopComments.All(d).Where(c => c.Open).ToList();
            var by = open.Select(c => (c, s: c.Sheet(d))).Where(x => x.s != null).GroupBy(x => x.s).ToDictionary(g => g.Key, g => g.Select(x => x.c.No).ToList());
            var rows = d.Ordered().Select(s => (s, st: Status(s), nos: by.TryGetValue(s, out var l) ? l : new List<int>())).ToList();
            var text = new List<string> { $"**{rows.Count} tờ:** " + string.Join(" · ", rows.GroupBy(r => Group(r.st)).OrderBy(g => Order(g.First().st, 0)).Select(g => $"{g.Count()} {g.Key.ToLowerInvariant()}")) + (open.Count > 0 ? $" · **{open.Count} góp ý chưa xử lý**" : ""), "" };
            // OrderBy giữ thứ tự số tờ trong cùng một nhóm
            var show = rows.OrderBy(r => Order(r.st, r.nos.Count)).Take(MaxRows).ToList();
            text.Add("| Số tờ | Tên | Tình trạng | Lần sửa | Góp ý còn mở |");
            text.Add("| --- | --- | --- | --- | --- |");
            foreach (var (s, st, nos) in show)
                text.Add($"| {Cell(s.Number.Length > 0 ? s.Number : s.File + " · " + s.Layout)} | {Cell(s.Name)} | {Cell(st)} | {Cell(ShopRecords.LastRevision(s).Length > 0 ? ShopRecords.LastRevision(s) : s.Revision)} | "
                    + string.Join(", ", nos.Take(6).Select(n => $"[{n}](gopy:{n})")) + (nos.Count > 6 ? $" và {nos.Count - 6} nữa" : "") + " |");
            var after = new List<string>();
            if (rows.Count > show.Count) after.Add($"Còn {rows.Count - show.Count} tờ không hiện hết; nhắn \"xuất sổ trình duyệt ra Excel\" để có đủ.");
            int lost = open.Count - by.Values.Sum(l => l.Count), both = ShopMerge.Show(d).Count;
            if (lost > 0) after.Add($"{lost} góp ý chưa rõ thuộc tờ nào.");
            if (both > 0) after.Add($"{both} chỗ hai máy ghi khác nhau, nhắn \"xem chỗ khác nhau\" để chọn.");
            after.Add("Theo danh sách cập nhật lúc " + d.Updated.ToLocalTime().ToString("HH:mm dd/MM/yyyy") + ". Bản vẽ sửa sau lúc đó thì quét lại.");
            text.Add(""); text.AddRange(after);
            return string.Join("\n", text);
        }
    }
}
