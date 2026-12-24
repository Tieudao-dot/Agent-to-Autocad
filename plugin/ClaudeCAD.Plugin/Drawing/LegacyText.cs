using System;
using Autodesk.AutoCAD.DatabaseServices;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>
    /// Chữ của đối tượng AutoCAD, phần font cũ (TCVN3, VNI) đã đổi sang Unicode (<see cref="LegacyVietnamese"/>). Mọi chỗ ĐỌC chữ đi qua đây.
    /// Font thường: trả đúng chữ AutoCAD đưa như trước. Không ghi gì vào bản vẽ.
    /// </summary>
    public static class LegacyText
    {
        public static VnEncoding StyleEncoding(ObjectId style)
        {
            if (style.IsNull || style.IsErased) return VnEncoding.None;
            try
            {
                using (var tr = style.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    var s = (TextStyleTableRecord)tr.GetObject(style, OpenMode.ForRead);
                    return LegacyVietnamese.OfStyle(s.Font.TypeFace, s.FileName);
                }
            }
            catch (Exception) { return VnEncoding.None; }
        }

        public static VnText Read(DBText t)
        {
            if (t is AttributeReference ar && ar.IsMTextAttribute) using (var m = ar.MTextAttribute) return Read(m);
            return LegacyVietnamese.Decode(t.TextString, StyleEncoding(t.TextStyleId));
        }

        public static VnText Read(MText m)
        {
            string contents = m.Contents;
            var enc = StyleEncoding(m.TextStyleId);
            return LegacyVietnamese.MTextIsLegacy(contents, enc) ? LegacyVietnamese.MTextPlain(contents, enc) : new VnText { Text = m.Text };
        }

        public static VnText Read(Dimension d)
        {
            string s = d.DimensionText;
            if (string.IsNullOrEmpty(s)) return new VnText { Text = s };
            var enc = StyleEncoding(d.TextStyleId);
            if (enc == VnEncoding.None && s.IndexOf("\\f", StringComparison.OrdinalIgnoreCase) < 0) return new VnText { Text = s };
            // chữ kích thước viết như MTEXT: giữ mã định dạng, chỉ đổi phần chữ
            string t = LegacyVietnamese.MTextMap(s, enc, true);
            return new VnText { Text = t, Converted = t != s };
        }

        public static VnText Read(Table tb, int row, int col)
        {
            var cell = tb.Cells[row, col];
            string s = cell.TextString;
            if (string.IsNullOrEmpty(s)) return new VnText { Text = s };
            ObjectId style = ObjectId.Null;
            try { style = cell.TextStyleId ?? ObjectId.Null; } catch (Exception) { }
            return LegacyVietnamese.Decode(s, StyleEncoding(style));
        }

        public static string Of(DBText t) => Read(t).Text;
        public static string Of(MText m) => Read(m).Text;
        public static string Of(Dimension d) => Read(d).Text;

        /// <summary>Sửa một chuỗi thường đang dùng font cũ: đọc ra Unicode, sửa, ghi lại đúng mã của font.</summary>
        public static string Edit(string raw, ObjectId style, Func<string, string> edit, string tool)
        {
            var enc = StyleEncoding(style);
            if (enc == VnEncoding.None || enc == VnEncoding.Unsure) return edit(raw);
            return LegacyVietnamese.Encode(edit(LegacyVietnamese.Decode(raw, enc).Text), enc) ?? throw CannotWrite(tool);
        }

        /// <summary>Như <see cref="Edit"/> cho Contents của MTEXT (giữ mã định dạng).</summary>
        public static string EditMText(string contents, ObjectId style, Func<string, string> edit, string tool)
        {
            var enc = StyleEncoding(style);
            if (!LegacyVietnamese.MTextIsLegacy(contents, enc)) return edit(contents);
            return LegacyVietnamese.MTextMap(edit(LegacyVietnamese.MTextMap(contents, enc, true)), enc, false) ?? throw CannotWrite(tool);
        }

        private static ToolException CannotWrite(string tool) =>
            ToolException.Invalid($"{tool}: chữ này dùng font cũ (TCVN3 / VNI) và font đó không có một số ký tự vừa nhập (thường là chữ HOA có dấu). Dùng chữ thường, hoặc hỏi người dùng có đổi chữ này sang font Unicode không.");
    }
}
