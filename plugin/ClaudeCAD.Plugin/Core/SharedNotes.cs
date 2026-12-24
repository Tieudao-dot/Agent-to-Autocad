using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Một dòng của bảng ghi chú chung.</summary>
    public sealed class SharedNote
    {
        public string Id = Guid.NewGuid().ToString("N").Substring(0, 12);
        public string Text = "";
        /// <summary>File / luồng đã ghi, vd. "KetCau.dwg · luồng 1".</summary>
        public string Source = "";
        public DateTime At = DateTime.UtcNow;
        public string Machine = "";
        /// <summary>Máy khác thêm / sửa, máy này chưa xem lại: chưa gửi cho CAD.</summary>
        public bool Review;

        internal string Mark => Id + "|" + Text;
    }

    /// <summary>
    /// Bảng ghi chú chung của dự án (docs/spec-lam-viec-song-song.md, đợt 7): số liệu đã chốt mà mọi file và luồng cùng dự án đọc khi bắt đầu lượt.
    /// Nằm trong thư mục "Quy tắc ClaudeCAD" của dự án. Mỗi lần ghi đều đọc lại file rồi chỉ đổi đúng dòng đó, nên hai file cùng ghi không mất dòng nào.
    /// </summary>
    public sealed class SharedNotes
    {
        /// <summary>Tool chỉ có khi đoạn chat gắn dự án (khớp với agent/src/tools/folder.ts).</summary>
        public static readonly string[] ProjectTools = { "propose_project_note" };
        public const string FileName = "Ghi chú chung.ghichu.json";
        public const int MaxNotes = 100, MaxText = 300, MaxPrompt = 6000;
        private const long MaxFileBytes = 1024 * 1024;

        private readonly string _file, _approvedFile;

        /// <param name="folder">thư mục quy tắc của dự án; null = dự án chưa có thư mục, bảng nằm trên máy này.</param>
        /// <param name="projectDir">thư mục dự án trên máy này (%AppData%): nhớ dòng nào máy này đã xem.</param>
        public SharedNotes(string folder, string projectDir)
        {
            _file = Path.Combine(folder ?? projectDir, FileName);
            _approvedFile = Path.Combine(projectDir, "ghi-chu-da-xem.json");
        }

        public string FilePath => _file;

        public static string Clean(string s)
        {
            string t = string.Join(" ", RuleLogic.Clean(s ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            return t.Length <= MaxText ? t : t.Substring(0, char.IsHighSurrogate(t[MaxText - 1]) ? MaxText - 1 : MaxText);
        }

        /// <summary>Các dòng đang có, cũ trước. File hỏng ném lỗi (không coi là bảng trống, để không ghi đè mất).</summary>
        public List<SharedNote> All()
        {
            var seen = Approved();
            var list = Read();
            foreach (var n in list) n.Review = !seen.Contains(n.Mark);
            return list;
        }

        /// <summary>Người dùng thêm (hoặc duyệt đề xuất). Trả về các dòng thật sự mới.</summary>
        public List<SharedNote> Add(IEnumerable<string> texts, string source, string machine, DateTime utcNow) => Change(list =>
        {
            var added = new List<SharedNote>();
            foreach (var text in texts.Select(Clean).Where(t => t.Length > 0))
            {
                var same = list.FirstOrDefault(n => TextMatch.Fold(n.Text) == TextMatch.Fold(text));
                if (same != null) { if (same.Review) { same.Review = false; same.Text = text; } continue; }
                if (list.Count >= MaxNotes) throw new InvalidOperationException($"bảng ghi chú chung đã đủ {MaxNotes} dòng, xóa bớt rồi thêm");
                var n2 = new SharedNote { Text = text, Source = Clean(source), Machine = machine ?? "", At = utcNow };
                list.Add(n2);
                added.Add(n2);
            }
            return added;
        });

        /// <param name="before">chữ lúc mở bảng: dòng đã bị nơi khác sửa thì không đè.</param>
        /// <returns>false = dòng đã bị sửa / xóa ở nơi khác.</returns>
        public bool Edit(string id, string before, string text, string source, string machine, DateTime utcNow) => Change(list =>
        {
            var n = list.FirstOrDefault(x => x.Id == id);
            string t = Clean(text);
            if (n == null || n.Text != before || t.Length == 0) return false;
            n.Text = t;
            n.Source = Clean(source);
            n.Machine = machine ?? "";
            n.At = utcNow;
            n.Review = false;
            return true;
        });

        public bool Remove(string id, string before) => Change(list =>
        {
            int i = list.FindIndex(x => x.Id == id && x.Text == before);
            if (i < 0) return false;
            list.RemoveAt(i);
            return true;
        });

        /// <summary>Đã xem lại các dòng máy khác ghi: từ giờ dùng được trên máy này.</summary>
        public void Approve(IEnumerable<SharedNote> notes) => SaveApproved(Approved().Concat(notes.Select(n => n.Mark)), null);

        /// <summary>Phần gửi kèm tin: chỉ các dòng máy này đã xem, mới trước nếu quá dài. null = không có gì.</summary>
        public static string ForPrompt(IEnumerable<SharedNote> notes)
        {
            var lines = new List<string>();
            int total = 0;
            foreach (var n in notes.Where(x => !x.Review).Reverse())
            {
                string line = "- " + Clean(n.Text) + (n.Source.Length > 0 ? $" ({Clean(n.Source)}, {n.At.ToLocalTime():dd/MM/yyyy})" : "");
                if (total + line.Length > MaxPrompt) break;
                total += line.Length + 1;
                lines.Insert(0, line);
            }
            return lines.Count == 0 ? null : string.Join("\n", lines);
        }

        // ------------------------------------------------------------------ file

        private T Change<T>(Func<List<SharedNote>, T> act)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file));
            using (Lock())
            {
                var list = All();
                T res = act(list);
                SafeFile.WriteAllText(_file, JsonCodec.Serialize(new Dictionary<string, object>
                {
                    ["version"] = 1.0,
                    ["notes"] = list.Select(n => (object)new Dictionary<string, object>
                    {
                        ["id"] = n.Id, ["text"] = n.Text, ["source"] = n.Source, ["machine"] = n.Machine, ["at"] = n.At.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture),
                    }).ToList(),
                }));
                // vừa ghi trên máy này = đã xem; bỏ dấu của dòng không còn
                SaveApproved(list.Where(n => !n.Review).Select(n => n.Mark), list);
                return res;
            }
        }

        /// <summary>Hai cửa sổ AutoCAD / hai máy cùng ghi: lần lượt.</summary>
        private FileStream Lock()
        {
            for (int i = 0; ; i++)
            {
                try { return new FileStream(_file + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
                catch (Exception ex) when (i < 20 && (ex is IOException || ex is UnauthorizedAccessException) && !(ex is DirectoryNotFoundException)) { Thread.Sleep(50); }
            }
        }

        private List<SharedNote> Read()
        {
            var list = new List<SharedNote>();
            if (!File.Exists(_file)) return list;
            if (new FileInfo(_file).Length > MaxFileBytes) throw new InvalidDataException("file ghi chú chung quá 1 MB");
            var d = JsonCodec.ParseObject(File.ReadAllText(_file, Encoding.UTF8));
            if (d == null || !d.TryGetValue("notes", out var v) || !(v is List<object> rows)) throw new InvalidDataException("file ghi chú chung hỏng");
            foreach (var o in rows.OfType<Dictionary<string, object>>().Take(MaxNotes))
            {
                string S(string k) => o.TryGetValue(k, out var x) ? x as string ?? "" : "";
                string text = Clean(S("text")), id = S("id");
                if (text.Length == 0 || id.Length == 0 || id.Length > 40 || list.Any(n => n.Id == id)) continue;
                list.Add(new SharedNote
                {
                    Id = id, Text = text, Source = Clean(S("source")), Machine = Clean(S("machine")),
                    At = DateTime.TryParse(S("at"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var at) ? at : DateTime.MinValue,
                });
            }
            return list;
        }

        private HashSet<string> Approved()
        {
            try
            {
                if (File.Exists(_approvedFile) && JsonCodec.ParseObject(File.ReadAllText(_approvedFile, Encoding.UTF8)) is Dictionary<string, object> d && d.TryGetValue("seen", out var v) && v is List<object> l)
                    return new HashSet<string>(l.OfType<string>(), StringComparer.Ordinal);
            }
            catch (Exception ex) { Logger.Warn("shared notes, seen list: " + ex.Message); }   // coi như chưa xem dòng nào: phải xem lại
            return new HashSet<string>(StringComparer.Ordinal);
        }

        private void SaveApproved(IEnumerable<string> marks, List<SharedNote> now)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_approvedFile));
            var keep = new HashSet<string>(marks, StringComparer.Ordinal);
            if (now != null) keep.IntersectWith(now.Select(n => n.Mark));
            SafeFile.WriteAllText(_approvedFile, JsonCodec.Serialize(new Dictionary<string, object> { ["seen"] = keep.Cast<object>().ToList() }));
        }
    }
}
