using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Một góp ý trong sổ: đọc từ PDF của tư vấn, theo tới khi sửa xong (docs/ke-hoach-ve-shop.md, việc 11).</summary>
    public sealed class ShopComment
    {
        internal readonly Dictionary<string, object> Data;
        internal ShopComment(Dictionary<string, object> d) { Data = d; }
        private string S(string k) => ShopRecords.S(Data, k);
        private int N(string k) => Data.TryGetValue(k, out var v) && v is double d ? (int)d : 0;
        public int No => N("no");
        public int Page => N("page");
        public string File => S("pdf");
        public string Key => S("key");
        public string Status => S("status");
        /// <summary>[trái, trên, rộng, cao], phần của trang PDF; null = góp ý không ghi chỗ.</summary>
        public List<double> Region => Data.TryGetValue("region", out var v) && v is List<object> l && l.Count == 4 ? l.OfType<double>().ToList() : null;
        public bool Open => Status == "open";
        public string Text => S("text");
        public string Short => Text.Length == 0 ? "(không có chữ, xem hình trên trang)" : Text.Length > 120 ? Text.Substring(0, 120) + "…" : Text;

        /// <summary>Tờ của góp ý: theo chỗ của tờ, tờ dời file thì theo số tờ.</summary>
        public ShopSheet Sheet(ShopProject d)
        {
            string place = S("place"), number = S("sheet");
            if (number.Length == 0) return null;
            var at = d.Sheets.FirstOrDefault(s => !s.Planned && s.Place == place);
            if (at != null) return at;
            var same = d.Sheets.Where(s => !s.Planned && SheetNumbering.Key(s.Number) == SheetNumbering.Key(number)).ToList();
            return same.Count == 1 ? same[0] : null;
        }

        public Dictionary<string, object> Show(ShopProject d)
        {
            var r = new Dictionary<string, object> { ["no"] = No, ["status"] = Status, ["text"] = Short, ["pdf"] = File, ["page"] = Page, ["sheet"] = Sheet(d)?.Number ?? "?" };
            foreach (var k in new[] { "author", "date", "how", "closed" }) if (S(k).Length > 0) r[k] = S(k);
            if (Data.TryGetValue("region", out var g)) r["region"] = g;
            return r;
        }
    }

    public static class ShopComments
    {
        private const string ListKey = "comments";
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string> { ["open"] = "Chưa xử lý", ["done"] = "Đã sửa", ["rejected"] = "Không sửa" };

        public static List<ShopComment> All(ShopProject d) => d.Extra.TryGetValue(ListKey, out var v) && v is List<object> l ? l.OfType<Dictionary<string, object>>().Select(x => new ShopComment(x)).ToList() : new List<ShopComment>();

        /// <summary>Đưa ghi chú của một PDF vào sổ. Đưa lại cùng file thì chỉ thêm ghi chú mới, việc đã đánh dấu xong được giữ.</summary>
        public static string Import(ShopProject d, string pdf, IEnumerable<(PdfMarkup markup, ShopSheet sheet)> found)
        {
            var all = All(d);
            int next = all.Count == 0 ? 1 : all.Max(c => c.No) + 1, added = 0, replies = 0;
            var used = new HashSet<string>(all.Where(c => c.File.Equals(pdf, StringComparison.OrdinalIgnoreCase)).Select(c => c.Key));
            var seen = new Dictionary<string, int>();
            foreach (var (m, s) in found)
            {
                if (m.Reply) { replies++; continue; }   // câu trả lời trong cùng một góp ý
                string text = m.Text.Length > 0 ? m.Text : m.Quoted.Length > 0 ? "[" + m.Type + "] " + m.Quoted : "";
                string key = m.Page + "|" + m.Type + "|" + m.Author + "|" + text + "|" + (m.Region == null ? "" : string.Join(",", m.Region.Select(v => Math.Round(v, 2).ToString(CultureInfo.InvariantCulture))));
                int n = seen[key] = (seen.TryGetValue(key, out var k) ? k : 0) + 1;
                if (n > 1) key += "#" + n;
                if (!used.Add(key)) continue;
                var row = new Dictionary<string, object> { ["no"] = (double)next++, ["key"] = key, ["pdf"] = pdf, ["page"] = (double)m.Page, ["text"] = text, ["author"] = m.Author, ["date"] = m.Date, ["sheet"] = s?.Number ?? "", ["place"] = s?.Place ?? "", ["status"] = "open" };
                if (m.Region != null) row["region"] = m.Region.Cast<object>().ToList();
                all.Add(new ShopComment(row));
                added++;
            }
            d.Extra[ListKey] = all.Select(c => (object)c.Data).ToList();
            int lost = all.Count(c => c.File.Equals(pdf, StringComparison.OrdinalIgnoreCase) && c.Data["place"] as string == "");
            return $"thêm {added} góp ý" + (replies > 0 ? $", bỏ qua {replies} câu trả lời trong góp ý" : "") + (lost > 0 ? $"; {lost} góp ý chưa rõ thuộc tờ nào, hỏi người dùng" : "");
        }

        public static string Close(ShopProject d, int no, string status, string text, string date)
        {
            if (status == null || !Names.ContainsKey(status)) throw ToolException.Invalid("folder_sheets comment: status phải là done, rejected hoặc open.");
            var all = All(d);
            var c = all.FirstOrDefault(x => x.No == no) ?? throw ToolException.Invalid($"folder_sheets comment: sổ không có góp ý số {no}.");
            if (status != "open" && text.Length == 0) throw ToolException.Invalid("folder_sheets comment: cần text (đã sửa gì, hoặc vì sao không sửa).");
            c.Data["status"] = status; c.Data["how"] = status == "open" ? "" : text; c.Data["closed"] = status == "open" ? "" : date;
            d.Extra[ListKey] = all.Select(x => (object)x.Data).ToList();
            return $"góp ý {no}: {Names[status].ToLowerInvariant()}";
        }

        public static TableData Table(ShopProject d)
        {
            var t = new TableData { Kind = "comments", Title = "DANH SÁCH GÓP Ý", Headers = new List<string> { "STT", "Số bản vẽ", "File góp ý", "Trang", "Nội dung", "Người góp ý", "Ngày", "Tình trạng", "Cách xử lý", "Ngày xử lý" } };
            foreach (var c in All(d).OrderBy(c => c.No))
                t.Rows.Add(new List<object> { (double)c.No, c.Sheet(d)?.Number ?? ShopRecords.S(c.Data, "sheet"), c.File, (double)c.Page, c.Text, ShopRecords.S(c.Data, "author"), ShopRecords.S(c.Data, "date"), Names.TryGetValue(c.Status, out var n) ? n : c.Status, ShopRecords.S(c.Data, "how"), ShopRecords.S(c.Data, "closed") });
            return t;
        }
    }
}
