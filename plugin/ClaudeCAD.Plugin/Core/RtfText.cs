using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>.rtf → chữ: đoạn văn, bảng (ô cách " | "), tiếng Việt qua \uN và bảng mã của phông (charset 163 = 1258). Bỏ ảnh, đối tượng nhúng.</summary>
    public static class RtfText
    {
        private struct State
        {
            public bool Skip, Hidden, FontTable;
            public int Uc, Font;
        }

        // nhóm không phải nội dung
        private static readonly HashSet<string> SkipDest = new HashSet<string>
        {
            "colortbl", "stylesheet", "info", "pict", "object", "header", "headerl", "headerr", "headerf", "footer", "footerl", "footerr", "footerf",
            "fldinst", "listtable", "listoverridetable", "revtbl", "rsidtbl", "generator", "themedata", "colorschememapping", "datastore",
            "latentstyles", "xmlnstbl", "filetbl", "private", "nonshppict", "bkmkstart", "bkmkend", "atnid", "atnauthor", "annotation", "template",
        };

        public static string Read(string path, List<string> notes)
        {
            byte[] b = File.ReadAllBytes(path);
            string t = Convert(b, out int pictures);
            if (pictures > 0) notes?.Add($"Bỏ qua: {pictures} ảnh / đối tượng nhúng.");
            return t;
        }

        public static string Convert(byte[] b, out int pictures)
        {
            pictures = 0;
            if (b.Length < 5 || b[0] != '{' || b[1] != '\\' || b[2] != 'r' || b[3] != 't' || b[4] != 'f')
                throw new FolderException("Không phải file .rtf (sai phần đầu file).");
            var sb = new StringBuilder();
            var bytes = new List<byte>();         // các \'hh liền nhau: giải mã chung một lần
            var charsets = new Dictionary<int, int>();
            var stack = new Stack<State>();
            var st = new State { Uc = 1, Font = -1 };
            int ansi = 1252, defFont = -1, fontDef = -1, skipChars = 0;
            Encoding pending = null;

            Encoding Enc()
            {
                int f = st.Font >= 0 ? st.Font : defFont;
                int cp = charsets.TryGetValue(f, out var c) && c > 0 ? c : ansi;
                return DocFormats.CodePage(cp) ?? Encoding.GetEncoding(28591);
            }
            void Flush()
            {
                if (bytes.Count == 0) return;
                sb.Append((pending ?? Enc()).GetString(bytes.ToArray()));
                bytes.Clear();
            }
            void PutByte(byte x)
            {
                if (skipChars > 0) { skipChars--; return; }
                if (st.Skip || st.Hidden || st.FontTable) return;
                if (bytes.Count == 0) pending = Enc();
                bytes.Add(x);
            }
            void Put(string s)
            {
                if (st.Skip || st.Hidden || st.FontTable) return;
                Flush();
                sb.Append(s);
            }

            int i = 0;
            while (i < b.Length)
            {
                byte ch = b[i];
                if (ch == '{') { Flush(); skipChars = 0; stack.Push(st); i++; continue; }
                if (ch == '}') { Flush(); skipChars = 0; if (stack.Count > 0) st = stack.Pop(); i++; if (stack.Count == 0) break; continue; }
                if (ch == '\r' || ch == '\n' || ch == 0) { i++; continue; }
                if (ch != '\\') { PutByte(ch); i++; continue; }

                if (++i >= b.Length) break;
                char c = (char)b[i];
                if (!IsLetter(c))
                {
                    i++;
                    switch (c)
                    {
                        case '\'':
                            if (i + 1 < b.Length && Hex(b[i]) >= 0 && Hex(b[i + 1]) >= 0) { PutByte((byte)(Hex(b[i]) * 16 + Hex(b[i + 1]))); i += 2; }
                            break;
                        case '*':
                            // {\*\lệnh …}: phần mở rộng không bắt buộc hiểu, bỏ cả nhóm
                            st.Skip = true;
                            break;
                        case '~': Put(" "); break;
                        case '_': Put("-"); break;
                        case '\r': case '\n': Put("\n"); break;
                        case '\\': case '{': case '}': PutByte((byte)c); break;
                    }
                    continue;
                }
                int s0 = i;
                while (i < b.Length && IsLetter((char)b[i])) i++;
                string w = Encoding.ASCII.GetString(b, s0, i - s0);
                int num = 0; bool has = false, neg = false;
                if (i < b.Length && b[i] == '-') { neg = true; i++; }
                while (i < b.Length && b[i] >= '0' && b[i] <= '9') { has = true; if (num < 100000000) num = num * 10 + (b[i] - '0'); i++; }
                if (neg) num = -num;
                if (i < b.Length && b[i] == ' ') i++;

                switch (w)
                {
                    case "bin": i = (int)Math.Min(b.Length, i + (long)Math.Max(0, num)); break;
                    case "ansicpg": if (num > 0) ansi = num; break;
                    case "deff": defFont = num; break;
                    case "fonttbl": st.FontTable = true; break;
                    case "f": if (st.FontTable) fontDef = num; else { Flush(); st.Font = num; } break;
                    case "fcharset": if (st.FontTable && fontDef >= 0) charsets[fontDef] = Charset(num); break;
                    case "plain": Flush(); st.Font = -1; st.Hidden = false; break;
                    case "v": Flush(); st.Hidden = !has || num != 0; break;
                    case "uc": st.Uc = Math.Max(0, num); break;
                    case "u":
                        if (has) { Put(((char)(ushort)num).ToString()); skipChars = st.Uc; }
                        break;
                    case "par": case "line": case "row": case "nestrow": case "sect": case "page": Put("\n"); break;
                    case "cell": case "nestcell": Put(" | "); break;
                    case "tab": Put("\t"); break;
                    case "emdash": Put("—"); break;
                    case "endash": Put("–"); break;
                    case "bullet": Put("•"); break;
                    case "lquote": Put("‘"); break;
                    case "rquote": Put("’"); break;
                    case "ldblquote": Put("“"); break;
                    case "rdblquote": Put("”"); break;
                    case "emspace": case "enspace": Put(" "); break;
                    case "shppict": pictures++; break;   // ảnh của Word: {\*\shppict{\pict …}}, bản sao nonshppict không đếm lại
                    default:
                        if (SkipDest.Contains(w))
                        {
                            if ((w == "pict" || w == "object") && !st.Skip) pictures++;
                            Flush();
                            st.Skip = true;
                        }
                        break;
                }
            }
            Flush();
            return Clean(sb.ToString());
        }

        /// <summary>Dòng bảng bỏ " | " thừa ở cuối; tối đa một dòng trống liền nhau; dấu tiếng Việt về dạng dựng sẵn.</summary>
        private static string Clean(string s)
        {
            var sb = new StringBuilder();
            int blank = 1;
            foreach (var l in s.Split('\n'))
            {
                string t = l.TrimEnd();
                if (t.EndsWith(" |", StringComparison.Ordinal)) t = t.Substring(0, t.Length - 2).TrimEnd();
                if (t.Trim(' ', '|', '\t').Length == 0) { if (blank++ == 0) sb.Append('\n'); continue; }
                blank = 0;
                sb.Append(t).Append('\n');
            }
            return TextNorm.Nfc(sb.ToString().TrimEnd('\n') + (sb.Length > 0 ? "\n" : ""));
        }

        private static bool IsLetter(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
        private static int Hex(byte x) => x >= '0' && x <= '9' ? x - '0' : x >= 'a' && x <= 'f' ? x - 'a' + 10 : x >= 'A' && x <= 'F' ? x - 'A' + 10 : -1;

        private static int Charset(int c)
        {
            switch (c)
            {
                case 163: return 1258; case 128: return 932; case 129: return 949; case 134: return 936; case 136: return 950;
                case 161: return 1253; case 162: return 1254; case 177: return 1255; case 178: return 1256; case 186: return 1257;
                case 204: return 1251; case 222: return 874; case 238: return 1250;
                default: return 0;   // 0 / 1 = theo bảng mã của file
            }
        }
    }

    internal static class TextNorm
    {
        /// <summary>Dạng dựng sẵn; chữ có ký tự thay thế lẻ thì giữ nguyên.</summary>
        internal static string Nfc(string s)
        {
            try { return s.Normalize(NormalizationForm.FormC); }
            catch (ArgumentException) { return s; }
        }
    }
}
