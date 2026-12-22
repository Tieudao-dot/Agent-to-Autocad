using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>.html → chữ: tiêu đề thành "#", bảng thành các ô cách " | ", bỏ script / style. Không tải gì từ mạng.</summary>
    public static class HtmlText
    {
        private static readonly Regex MetaRx = new Regex(@"<meta[^>]{0,300}?charset\s*=\s*[""']?\s*([\w-]+)", RegexOptions.IgnoreCase);
        private static readonly HashSet<string> Block = new HashSet<string>
        {
            "p", "div", "br", "tr", "table", "ul", "ol", "section", "article", "header", "footer", "hr", "pre", "blockquote", "dt", "dd", "title", "caption", "body",
        };
        private static readonly HashSet<string> Raw = new HashSet<string> { "script", "style", "noscript", "template", "svg" };

        public static string Read(string path) => Convert(Decode(File.ReadAllBytes(path)));

        /// <summary>BOM / UTF-8 trước; không phải thì theo khai báo charset của trang, rồi tới 1258.</summary>
        public static string Decode(byte[] b)
        {
            bool bom = b.Length >= 2 && ((b[0] == 0xFF && b[1] == 0xFE) || (b[0] == 0xFE && b[1] == 0xFF) || (b[0] == 0xEF && b[1] == 0xBB));
            if (!bom)
            {
                try { return new UTF8Encoding(false, true).GetString(b); }
                catch (ArgumentException) { }
                var m = MetaRx.Match(Encoding.GetEncoding(28591).GetString(b, 0, Math.Min(b.Length, 4096)));
                if (m.Success)
                {
                    DocFormats.CodePage(1258);   // nạp các bảng mã Windows trước khi tra theo tên
                    try { return Encoding.GetEncoding(m.Groups[1].Value).GetString(b); }
                    catch (ArgumentException) { }
                }
            }
            return FolderReader.DecodeText(b);
        }

        public static string Convert(string h)
        {
            var sb = new StringBuilder();
            var text = new StringBuilder();
            int cells = 0, pre = 0;

            void Text()
            {
                if (text.Length == 0) return;
                string t = WebUtility.HtmlDecode(text.ToString()).Replace('\u00A0', ' ');
                text.Clear();
                foreach (char c in t)
                {
                    if (pre > 0) { if (c != '\r') sb.Append(c); continue; }
                    if (char.IsWhiteSpace(c)) { if (sb.Length > 0 && !char.IsWhiteSpace(sb[sb.Length - 1])) sb.Append(' '); }
                    else sb.Append(c);
                }
            }
            void Line()
            {
                while (sb.Length > 0 && sb[sb.Length - 1] == ' ') sb.Length--;
                if (sb.Length > 0 && sb[sb.Length - 1] != '\n') sb.Append('\n');
            }

            int i = 0;
            while (i < h.Length)
            {
                char ch = h[i];
                bool tag = ch == '<' && i + 1 < h.Length && (char.IsLetter(h[i + 1]) || h[i + 1] == '/' || h[i + 1] == '!' || h[i + 1] == '?');
                if (!tag) { text.Append(ch); i++; continue; }
                Text();
                if (string.CompareOrdinal(h, i, "<!--", 0, 4) == 0)
                {
                    int e = h.IndexOf("-->", i + 4, StringComparison.Ordinal);
                    i = e < 0 ? h.Length : e + 3;
                    continue;
                }
                int end = TagEnd(h, i);
                int s = i + 1;
                bool close = s < h.Length && h[s] == '/';
                if (close) s++;
                int z = s;
                while (z < end && char.IsLetterOrDigit(h[z])) z++;
                string name = h.Substring(s, z - s).ToLowerInvariant();
                i = Math.Min(h.Length, end + 1);
                if (!close && Raw.Contains(name) && h[Math.Max(0, end - 1)] != '/')
                {
                    int e = h.IndexOf("</" + name, i, StringComparison.OrdinalIgnoreCase);
                    i = e < 0 ? h.Length : TagEnd(h, e) + 1;
                    continue;
                }
                if (name == "pre") pre = Math.Max(0, pre + (close ? -1 : 1));
                if (name.Length == 2 && name[0] == 'h' && name[1] >= '1' && name[1] <= '6')
                {
                    Line();
                    if (!close) sb.Append('#', name[1] - '0').Append(' ');
                }
                else if (name == "li") { Line(); if (!close) sb.Append("- "); }
                else if (name == "td" || name == "th") 
                {
                    if (!close && cells++ > 0) { while (sb.Length > 0 && sb[sb.Length - 1] == ' ') sb.Length--; sb.Append(" | "); }
                }
                else if (Block.Contains(name))
                {
                    if (name == "tr" || name == "table") { Line(); cells = 0; }
                    else if (cells == 0) Line();                       // <p> trong ô bảng: giữ cùng dòng
                    else if (sb.Length > 0 && !char.IsWhiteSpace(sb[sb.Length - 1])) sb.Append(' ');
                }
                if (name == "table" && close) cells = 0;
            }
            Text();
            return TextNorm.Nfc(Regex.Replace(sb.ToString().Trim(), @"[ \t]*\n(?:[ \t]*\n){2,}", "\n\n") + "\n");
        }

        /// <summary>Vị trí dấu &gt; đóng thẻ, bỏ qua &gt; nằm trong giá trị thuộc tính.</summary>
        private static int TagEnd(string h, int i)
        {
            char q = '\0';
            for (int k = i + 1; k < h.Length; k++)
            {
                char c = h[k];
                if (q != '\0') { if (c == q) q = '\0'; }
                else if ((c == '"' || c == '\'') && h[k - 1] == '=') q = c;
                else if (c == '>') return k;
            }
            int plain = h.IndexOf('>', i);   // dấu nháy không đóng: đừng nuốt cả phần còn lại của trang
            return plain < 0 ? h.Length : plain;
        }
    }
}
