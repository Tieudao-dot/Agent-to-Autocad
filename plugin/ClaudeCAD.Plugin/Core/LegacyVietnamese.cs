using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Bảng mã của một font chữ trong bản vẽ.</summary>
    public enum VnEncoding
    {
        /// <summary>Font Unicode / font thường: không đổi gì.</summary>
        None,
        /// <summary>TCVN3 (ABC), font .VnTime, .VnArial…</summary>
        Tcvn3,
        /// <summary>TCVN3, font chữ hoa (.VnTimeH…): gõ chữ thường, hiện chữ hoa.</summary>
        Tcvn3Upper,
        /// <summary>VNI Windows, font VNI-Times, VNI-Helve…</summary>
        Vni,
        /// <summary>Font tiếng Việt tự chế (vn*.shx…): không biết chắc bảng mã, giữ nguyên chữ gốc và báo.</summary>
        Unsure,
    }

    /// <summary>Kết quả đọc một đoạn chữ.</summary>
    public struct VnText
    {
        public string Text;
        /// <summary>Có đổi từ font cũ sang Unicode.</summary>
        public bool Converted;
        /// <summary>Có vẻ là font cũ nhưng không chắc bảng mã: Text là chữ gốc.</summary>
        public bool Unsure;
    }

    /// <summary>
    /// Chữ font cũ TCVN3 / VNI ↔ Unicode (docs/ke-hoach-ve-shop.md, việc 13a). Chỉ đổi khi TÊN FONT cho biết bảng mã; không đoán theo nội dung.
    /// Dùng khi ĐỌC: bản vẽ không bị đổi. Chiều ngược (<see cref="Encode"/>) để lệnh sửa chữ không ghi Unicode vào font cũ.
    /// </summary>
    public static class LegacyVietnamese
    {
        // ------------------------------------------------------------------ bảng mã

        private const string TcvnFrom = "µ¸©·ÌÐª×Ýßã«âïóý¡¨§®Üò¥¬¦\u00AD¹¶ÊÇÈÉË¾»¼½ÆÑÎÏÕÒÓÔÖØÞäáèåæçéíêëìîôñøõö÷ùúþûü¢£¤";
        private const string TcvnTo   = "àáâãèéêìíòóôõùúýĂăĐđĩũƠơƯưạảấầẩẫậắằẳẵặẹẻẽếềểễệỉịọỏốồổỗộớờởỡợụủứừửữựỳỵỷỹÂÊÔ";

        // VNI: nguyên âm + dấu đi sau (hai ký tự), và các ký tự đứng một mình
        private static readonly (char vowel, string marks, string to)[] VniPairs =
        {
            ('a', "ùøûõïêéèúüëâáàåãä", "áàảãạăắằẳẵặâấầẩẫậ"),
            ('e', "ùøûõïâáàåãä", "éèẻẽẹêếềểễệ"),
            ('o', "ùøûõïâáàåãä", "óòỏõọôốồổỗộ"),
            ('ô', "ùøûõï", "ớờởỡợ"),
            ('u', "ùøûõï", "úùủũụ"),
            ('ö', "ùøûõï", "ứừửữự"),
            ('y', "ùøûõ", "ýỳỷỹ"),
        };
        private const string VniOneFrom = "ôöñíìæóòî";
        private const string VniOneTo   = "ơưđíìỉĩịỵ";

        // file lưu với bảng mã Windows-1258: AutoCAD trả các byte này ra ký tự khác Windows-1252
        private const string Cp1258 = "ĂăĐđƠơƯư\u0300\u0309\u0303\u0301\u0323₫";
        private const string Cp1252 = "Ãã\u00D0\u00F0Õõ\u00DD\u00FD\u00CC\u00D2\u00DE\u00EC\u00F2\u00FE";

        private static readonly CultureInfo Vn = CultureInfo.InvariantCulture;
        private static readonly Dictionary<char, char> Tcvn = Zip(TcvnFrom, TcvnTo), TcvnBack = Zip(TcvnTo, TcvnFrom);
        private static readonly Dictionary<char, char> VniOne = Zip(VniOneFrom, VniOneTo), VniOneBack = Zip(VniOneTo, VniOneFrom);
        private static readonly Dictionary<(char, char), char> VniTwo = new Dictionary<(char, char), char>();
        private static readonly Dictionary<char, string> VniTwoBack = new Dictionary<char, string>();
        private static readonly Dictionary<char, char> From1258 = Zip(Cp1258, Cp1252);

        static LegacyVietnamese()
        {
            foreach (var (v, marks, to) in VniPairs)
                for (int i = 0; i < marks.Length; i++) { VniTwo[(v, marks[i])] = to[i]; VniTwoBack[to[i]] = v.ToString() + marks[i]; }
        }

        private static Dictionary<char, char> Zip(string from, string to)
        {
            if (from.Length != to.Length) throw new InvalidOperationException("bảng mã lệch: " + from.Length + " / " + to.Length);
            var d = new Dictionary<char, char>();
            for (int i = 0; i < from.Length; i++) d[from[i]] = to[i];
            return d;
        }

        // ------------------------------------------------------------------ nhận font

        /// <summary>Bảng mã theo tên font (tên TrueType hoặc tên file .ttf / .shx).</summary>
        public static VnEncoding OfFont(string font)
        {
            var f = (font ?? "").Trim().Trim('"').ToLowerInvariant();
            int cut = f.LastIndexOfAny(new[] { '\\', '/' });
            if (cut >= 0) f = f.Substring(cut + 1);
            f = f.TrimStart('@');
            bool shx = f.EndsWith(".shx", StringComparison.Ordinal);
            string name = shx || f.EndsWith(".ttf", StringComparison.Ordinal) ? f.Substring(0, f.Length - 4) : f;
            if (name.Length == 0) return VnEncoding.None;
            if (name.StartsWith("vni-", StringComparison.Ordinal) || name.StartsWith("vni ", StringComparison.Ordinal)) return VnEncoding.Vni;
            if (name.StartsWith(".vn", StringComparison.Ordinal))
            {
                // .VnTimeH, .VnArialH, .VnArial NarrowH: chữ H cuối tên = font chữ hoa
                var core = name.Replace(" bold", "").Replace(" italic", "").TrimEnd();
                return core.EndsWith("h", StringComparison.Ordinal) ? VnEncoding.Tcvn3Upper : VnEncoding.Tcvn3;
            }
            if (shx && (name.StartsWith("vn", StringComparison.Ordinal) || name.StartsWith("tcvn", StringComparison.Ordinal) || name.StartsWith("abc", StringComparison.Ordinal)))
                return VnEncoding.Unsure;
            return VnEncoding.None;
        }

        /// <summary>Kiểu chữ: ưu tiên tên TrueType; không có thì tên file font.</summary>
        public static VnEncoding OfStyle(string typeFace, string fileName) => OfFont(string.IsNullOrWhiteSpace(typeFace) ? fileName : typeFace);

        // ------------------------------------------------------------------ đọc

        public static VnText Decode(string s, VnEncoding enc)
        {
            var same = new VnText { Text = s };
            if (string.IsNullOrEmpty(s) || enc == VnEncoding.None) return same;
            string u = Unescape(s);
            // đã là Unicode dựng sẵn (ạ, ế…): font cũ không có các chữ này, để nguyên
            if (u.Any(c => c >= '\u1EA0' && c <= '\u1EF9')) return same;
            bool high = u.Any(c => c >= '\u0080');
            if (enc == VnEncoding.Unsure) { same.Unsure = u.Any(IsAccentLike); return same; }
            if (high && u.Any(From1258.ContainsKey))
            {
                // chỉ có ă, đ, ơ, ư mà không có dấu hiệu khác: có thể là Unicode thật, có thể là byte 1258. Không đoán.
                if (!u.Any(c => c >= '\u0080' && !"ĂăĐđƠơƯư".Contains(c))) { same.Unsure = true; return same; }
                u = new string(u.Select(c => From1258.TryGetValue(c, out var b) ? b : c).ToArray());
            }
            string r = enc == VnEncoding.Vni ? DecodeVni(u) : new string(u.Select(c => Tcvn.TryGetValue(c, out var t) ? t : c).ToArray());
            if (enc == VnEncoding.Tcvn3Upper) r = UpperKeepCodes(r);
            return new VnText { Text = r, Converted = r != s };
        }

        private static bool IsAccentLike(char c) => c >= '\u00A1' && "°±²³×·Øø¼½¾µ÷".IndexOf(c) < 0;

        private static string DecodeVni(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i], low = char.ToLower(c, Vn);
                if (i + 1 < s.Length && VniTwo.TryGetValue((low, char.ToLower(s[i + 1], Vn)), out var two)) { sb.Append(low == c ? two : char.ToUpper(two, Vn)); i++; }
                else if (VniOne.TryGetValue(low, out var one)) sb.Append(low == c ? one : char.ToUpper(one, Vn));
                else sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>Chữ hoa, trừ mã điều khiển của AutoCAD (%%c = Ø, %%d = độ…).</summary>
        private static string UpperKeepCodes(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '%' && i + 2 < s.Length && s[i + 1] == '%') { sb.Append(s, i, 3); i += 2; }
                else sb.Append(char.ToUpper(s[i], Vn));
            }
            return sb.ToString();
        }

        /// <summary>\U+00B5 (AutoCAD ghi ký tự ngoài bảng mã của file) → ký tự.</summary>
        private static string Unescape(string s)
        {
            int at = s.IndexOf("\\U+", StringComparison.OrdinalIgnoreCase);
            if (at < 0) return s;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 6 < s.Length && (s[i + 1] == 'U' || s[i + 1] == 'u') && s[i + 2] == '+'
                    && int.TryParse(s.Substring(i + 3, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code)) { sb.Append((char)code); i += 6; }
                else sb.Append(s[i]);
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ ghi ngược

        /// <summary>Unicode → mã của font cũ, để chữ hiện đúng trên font đó. null = có chữ font này không hiện được.</summary>
        public static string Encode(string s, VnEncoding enc)
        {
            if (string.IsNullOrEmpty(s) || enc == VnEncoding.None || enc == VnEncoding.Unsure) return s;
            s = s.Normalize(NormalizationForm.FormC);
            if (enc == VnEncoding.Tcvn3Upper) s = LowerKeepCodes(s);
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (c < '\u0080' || "°±".IndexOf(c) >= 0) { sb.Append(c); continue; }
                if (enc == VnEncoding.Vni)
                {
                    char low = char.ToLower(c, Vn);
                    if (VniTwoBack.TryGetValue(low, out var two)) sb.Append(low == c ? two : two.ToUpper(Vn));
                    else if (VniOneBack.TryGetValue(low, out var one)) sb.Append(low == c ? one : char.ToUpper(one, Vn));
                    else return null;
                }
                else if (TcvnBack.TryGetValue(c, out var t)) sb.Append(t);
                else return null;   // TCVN3 thường không có chữ hoa mang dấu (À, Ế…): phải dùng font …H
            }
            return sb.ToString();
        }

        private static string LowerKeepCodes(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '%' && i + 2 < s.Length && s[i + 1] == '%') { sb.Append(s, i, 3); i += 2; }
                else sb.Append(s[i] < '\u0080' ? s[i] : char.ToLower(s[i], Vn));
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ MTEXT

        /// <summary>Một mẩu của MTEXT.Contents: mã định dạng (giữ nguyên) hoặc chữ (kèm bảng mã đang áp dụng).</summary>
        public sealed class MPart
        {
            /// <summary>text | code | font | break | stack | open | close</summary>
            public string Kind;
            public string Raw;
            public VnEncoding Enc;
        }

        /// <summary>Tách Contents theo mã định dạng; font ghi trong đoạn (\f…; \F…;) có hiệu lực trong cặp { } chứa nó.</summary>
        public static List<MPart> Split(string contents, VnEncoding style)
        {
            var parts = new List<MPart>();
            var stack = new Stack<VnEncoding>();
            var enc = style;
            var text = new StringBuilder();
            string s = contents ?? "";
            void Flush() { if (text.Length > 0) { parts.Add(new MPart { Kind = "text", Raw = text.ToString(), Enc = enc }); text.Clear(); } }
            void Code(string kind, int from, int to) { Flush(); parts.Add(new MPart { Kind = kind, Raw = s.Substring(from, to - from), Enc = enc }); }
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '{') { Code("open", i, i + 1); stack.Push(enc); continue; }
                if (c == '}') { Code("close", i, i + 1); if (stack.Count > 0) enc = stack.Pop(); continue; }
                if (c != '\\' || i + 1 >= s.Length) { text.Append(c); continue; }
                char k = s[i + 1];
                if (k == '\\' || k == '{' || k == '}') { Code("escape", i, i + 2); i++; continue; }
                if (k == 'U' && i + 6 < s.Length && s[i + 2] == '+') { text.Append(s, i, 7); i += 6; continue; }
                if ("PNX".IndexOf(k) >= 0) { Code("break", i, i + 2); i++; continue; }
                if ("~LlOoKk".IndexOf(k) >= 0) { Code("code", i, i + 2); i++; continue; }
                if ("fFACcHQTWpS".IndexOf(k) >= 0)
                {
                    int end = i + 2;
                    while (end < s.Length && s[end] != ';') end += s[end] == '\\' && end + 1 < s.Length ? 2 : 1;   // \; trong \S không phải dấu kết
                    end = Math.Min(s.Length, end + 1);
                    Code(k == 'f' || k == 'F' ? "font" : k == 'S' ? "stack" : "code", i, end);
                    if (k == 'f' || k == 'F') { enc = OfFont(s.Substring(i + 2, end - i - 2).TrimEnd(';').Split('|')[0]); parts[parts.Count - 1].Enc = enc; }
                    i = end - 1;
                    continue;
                }
                text.Append(c);
            }
            Flush();
            return parts;
        }

        /// <summary>MTEXT có phần nào dùng font cũ không (không có thì đọc bằng MText.Text như trước).</summary>
        public static bool MTextIsLegacy(string contents, VnEncoding style) => style != VnEncoding.None || Split(contents, style).Any(p => p.Kind == "font" && p.Enc != VnEncoding.None);

        /// <summary>Chữ thuần của MTEXT, phần font cũ đã đổi sang Unicode.</summary>
        public static VnText MTextPlain(string contents, VnEncoding style)
        {
            var r = new VnText();
            var sb = new StringBuilder();
            foreach (var p in Split(contents, style))
                switch (p.Kind)
                {
                    case "text": case "stack":
                        string raw = p.Kind == "text" ? p.Raw : p.Raw.Substring(2).TrimEnd(';').Replace('^', '/').Replace('#', '/');
                        var t = Decode(raw, p.Enc);
                        r.Converted |= t.Converted; r.Unsure |= t.Unsure;
                        sb.Append(t.Converted ? t.Text : Unescape(t.Text));
                        break;
                    case "escape": sb.Append(p.Raw[1]); break;
                    case "break": sb.Append("\r\n"); break;
                    case "code": if (p.Raw == "\\~") sb.Append(' '); break;
                }
            r.Text = sb.ToString();
            return r;
        }

        /// <summary>Font Unicode thay cho một font cũ: nhóm có chân (Time) → Times New Roman, còn lại → Arial.</summary>
        public static string UnicodeFont(string old)
        {
            string f = (old ?? "").ToLowerInvariant();
            return f.Contains("time") || f.Contains("bodoni") || f.Contains("centur") || f.Contains("vni-book") ? "Times New Roman" : "Arial";
        }

        /// <summary>
        /// Đổi hẳn Contents của MTEXT sang Unicode: chữ đổi mã, font cũ ghi trong đoạn thay bằng font Unicode (giữ đậm, nghiêng).
        /// unsure = có phần không chắc bảng mã: không đổi đối tượng này.
        /// </summary>
        public static string ToUnicodeMText(string contents, VnEncoding style, string font, out bool unsure)
        {
            unsure = false;
            var sb = new StringBuilder();
            foreach (var p in Split(contents, style))
            {
                if (p.Kind == "font" && p.Enc != VnEncoding.None)
                {
                    if (p.Enc == VnEncoding.Unsure) { unsure = true; return contents; }
                    var parts = p.Raw.Substring(2).TrimEnd(';').Split('|');
                    sb.Append("\\f").Append(font ?? UnicodeFont(parts[0])).Append(string.Concat(parts.Skip(1).Where(x => x.StartsWith("b", StringComparison.OrdinalIgnoreCase) || x.StartsWith("i", StringComparison.OrdinalIgnoreCase)).Select(x => "|" + x))).Append("|c0;");
                    continue;
                }
                if (p.Kind != "text" && p.Kind != "stack") { sb.Append(p.Raw); continue; }
                var t = Decode(p.Kind == "text" ? p.Raw : p.Raw.Substring(2), p.Enc);
                if (t.Unsure) { unsure = true; return contents; }
                sb.Append(p.Kind == "text" ? "" : p.Raw.Substring(0, 2)).Append(t.Text);
            }
            return sb.ToString();
        }

        /// <summary>Đổi phần chữ của Contents (giữ nguyên mã định dạng): decode = đọc ra Unicode; ngược lại = ghi về font cũ. null = không ghi được.</summary>
        public static string MTextMap(string contents, VnEncoding style, bool decode)
        {
            var sb = new StringBuilder();
            foreach (var p in Split(contents, style))
            {
                if (p.Kind != "text" && p.Kind != "stack") { sb.Append(p.Raw); continue; }
                string body = p.Kind == "text" ? p.Raw : p.Raw.Substring(2);
                string to = decode ? Decode(body, p.Enc).Text : Encode(body, p.Enc);
                if (to == null) return null;
                sb.Append(p.Kind == "text" ? "" : p.Raw.Substring(0, 2)).Append(to);
            }
            return sb.ToString();
        }
    }
}
