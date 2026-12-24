using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Một đoạn chat đã lưu của file khác mà người dùng có thể dùng lại (FB-12).</summary>
    public sealed class ChatFound
    {
        public string Key = "", Name = "", Path;
        public DateTime Last;
        public int Messages;
        public string FirstRequest = "";
        /// <summary>Mã nhận dạng trong DWG; null = đoạn chat cũ chưa ghi.</summary>
        public string Guid;
        /// <summary>Vì sao có thể là của bản vẽ đang mở; trống = chỉ là đoạn chat gần đây.</summary>
        public string Why = "";
        public bool Unsaved => !SetAside && !ChatKeys.IsFile(Key);
        public bool SetAside => Key.StartsWith(ChatKeys.AsidePrefix, StringComparison.Ordinal);

        /// <summary>Đoạn chat nằm ở đâu, viết cho người dùng.</summary>
        public string Where
        {
            get
            {
                if (Unsaved) return "bản vẽ chưa lưu";
                if (SetAside) return "lịch sử cũ của file bị lưu đè";
                try { return System.IO.Path.GetDirectoryName(Path ?? Key) ?? ""; } catch (Exception) { return Path ?? Key; }
            }
        }
    }

    /// <summary>
    /// Khóa của đoạn chat = đường dẫn bản vẽ (FB-12, docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md mục 22). Lưu bản vẽ sang tên mới thì trạng thái
    /// phải đi theo: lịch sử, phiên AI, skill, dự án, bộ quy tắc, ghi chú, chế độ Chỉ xem, giá trị đã chốt.
    /// </summary>
    public static class ChatKeys
    {
        public const string UnsavedPrefix = "unsaved:";
        public const string AsidePrefix = "old:";

        /// <summary>"Z:" → "\\server\share" (plugin đặt: WNetGetConnection); null = không phải ổ mạng.</summary>
        public static Func<string, string> DriveToShare;
        private static readonly Dictionary<string, string> Drives = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Cùng một file mở qua ổ ánh xạ hay \\server\share đều ra một khóa.</summary>
        public static string For(string path)
        {
            string p = Legacy(path);
            if (p.Length < 3 || p[1] != ':' || DriveToShare == null) return p;
            string drive = p.Substring(0, 2), share;
            lock (Drives)
                if (!Drives.TryGetValue(drive, out share))
                {
                    try { share = DriveToShare(drive); } catch (Exception) { share = null; }
                    Drives[drive] = share;
                }
            return string.IsNullOrEmpty(share) ? p : share.TrimEnd('\\').ToLowerInvariant() + p.Substring(2);
        }

        /// <summary>Khóa kiểu cũ (trước FB-12): đường dẫn viết thường, chưa đổi ổ mạng.</summary>
        public static string Legacy(string path) => string.IsNullOrEmpty(path) ? "(none)" : path.Trim().ToLowerInvariant();

        /// <summary>
        /// Bản vẽ đã có file trên đĩa. Mở / tạo bản vẽ bằng lệnh tự động thì AutoCAD có lúc báo "đã có tên" cho Drawing2.dwg chưa lưu: tên không có
        /// thư mục thì chưa phải là file.
        /// </summary>
        public static bool HasFile(bool named, string docName) => named && HasFolder(docName);

        private static bool HasFolder(string path) => path != null && (path.StartsWith("\\\\", StringComparison.Ordinal) || path.StartsWith("/", StringComparison.Ordinal) || (path.Length > 3 && path[1] == ':' && (path[2] == '\\' || path[2] == '/')));

        /// <summary>Khóa cũ kiểu "drawing2.dwg" (bản vẽ chưa lưu bị ghi nhầm trước 24/12/2026) không phải là file.</summary>
        public static bool IsFile(string key) => HasFolder(key) && !key.StartsWith(UnsavedPrefix, StringComparison.Ordinal) && !key.StartsWith(AsidePrefix, StringComparison.Ordinal);

        /// <summary>FINGERPRINTGUID viết hoa, bỏ ngoặc; null = trống hoặc toàn số 0.</summary>
        public static string CleanGuid(string s) => System.Guid.TryParse(s, out var g) && g != System.Guid.Empty ? g.ToString("D").ToUpperInvariant() : null;

        /// <summary>Quá số này thì mã trùng là do các file tạo từ cùng một file gốc / file mẫu, không phải bản sao.</summary>
        public const int MaxCopies = 3;

        /// <summary>
        /// Trong các đoạn chat có cùng mã với bản vẽ đang mở, cái nào đáng hỏi: file cũ không còn ở chỗ cũ (đã đổi tên) thì luôn hỏi; file cũ
        /// còn đó (bản sao) thì chỉ hỏi khi có ít file trùng mã.
        /// </summary>
        public static List<ChatFound> SameDrawing(List<ChatFound> found, Func<string, bool> exists)
        {
            var res = new List<ChatFound>();
            var copies = new List<ChatFound>();
            foreach (var f in found)
            {
                bool there;
                try { there = exists(f.Path ?? f.Key); } catch (Exception) { there = true; }
                f.Why = there ? "cùng bản vẽ gốc, file kia vẫn còn" : "cùng bản vẽ, file đã đổi tên hoặc dời chỗ";
                (there ? copies : res).Add(f);
            }
            if (copies.Count <= MaxCopies) res.AddRange(copies);
            return res;
        }

        /// <summary>
        /// Đoạn chat của bản chưa lưu (đã lọc cùng mã với bản vẽ đang mở) đáng hỏi: chưa bị bỏ qua lần trước, và ít thôi; nhiều đoạn trùng mã là
        /// do cùng một file mẫu.
        /// </summary>
        public static List<ChatFound> LostFirstSave(List<ChatFound> sameGuid, DateTime seen) =>
            sameGuid.Count > MaxCopies ? new List<ChatFound>() : sameGuid.Where(x => x.Last > seen).ToList();

        internal static void ResetDrives() { lock (Drives) Drives.Clear(); }
    }

    public sealed partial class ChatStore
    {
        private static readonly Regex HeadRx = new Regex("\"(drawing_key|drawing_name|drawing_guid)\"\\s*:\\s*(\"(?:[^\"\\\\]|\\\\.)*\")", RegexOptions.Compiled);

        /// <summary>Ghi lịch sử không được (đầy ổ, bị khóa…): lý do; null = đã ghi lại được.</summary>
        public event Action<string> SaveState;
        private bool _failing;

        private void Report(Exception ex)
        {
            bool now = ex != null;
            if (now == _failing) return;   // báo một lần, tới khi ghi lại được
            _failing = now;
            try { SaveState?.Invoke(now ? ErrorText.Reason(ex) : null); } catch (Exception e) { Logger.Warn("save state: " + e.Message); }
        }

        /// <summary>Đoạn chat đã lưu của một khóa; null = chưa có (khác <see cref="Load"/>: không tạo mới).</summary>
        public ChatTranscript Peek(string key)
        {
            try
            {
                var file = Path.Combine(_dir, ChatTranscript.FileNameFor(key));
                if (!File.Exists(file)) return null;
                var t = ChatTranscript.FromJson(File.ReadAllText(file, Encoding.UTF8));
                return t.DrawingKey == key ? t : null;
            }
            catch (Exception ex) { Logger.Warn("chat history unreadable: " + ex.Message); return null; }
        }

        /// <summary>
        /// Bản vẽ đổi tên. live = đoạn chat đang mở của bản vẽ (null = lấy bản đã lưu của oldKey). move: chuyển hẳn (lưu lần đầu, file
        /// bị dời chỗ); không thì chép và bản cũ giữ nguyên, bản mới tách phiên AI (<see cref="ChatTranscript.Fork"/>).
        /// File đích đã có lịch sử riêng: cất sang khóa "old:…" (setAside), không bao giờ ghi đè. Trả null = không có gì để chuyển.
        /// </summary>
        public ChatTranscript Rekey(ChatTranscript live, string oldKey, string newKey, string name, string path, bool move, out ChatTranscript setAside)
        {
            setAside = null;
            if (oldKey == newKey) return live;
            var t = live ?? Peek(oldKey);
            var there = Peek(newKey);
            if (t == null) return there;
            if (!t.HasContent)
            {
                if (move) Delete(oldKey);
                if (there != null && there.HasContent) return there;   // chưa chat gì: dùng lịch sử sẵn có của file đích
                lock (t) { t.DrawingKey = newKey; t.DrawingName = name; t.DrawingPath = path; }
                Save(t);
                return t;
            }
            if (there != null && there.HasContent)
            {
                there.DrawingKey = ChatKeys.AsidePrefix + DateTime.UtcNow.Ticks + ":" + newKey;
                if (!Save(there)) return live;   // không cất được lịch sử kia thì không đè lên nó
                setAside = there;
            }
            string json;
            lock (t) json = t.ToJson();
            var copy = live ?? ChatTranscript.FromJson(json);
            if (!move) Save(ChatTranscript.FromJson(json));   // bản cũ: đúng trạng thái lúc lưu sang tên mới
            lock (copy)
            {
                copy.DrawingKey = newKey; copy.DrawingName = name; copy.DrawingPath = path;
                if (!move) foreach (var tab in copy.Tabs.Where(x => !string.IsNullOrEmpty(x.SessionId))) tab.Fork = true;
            }
            if (Save(copy) && move) Delete(oldKey);
            return copy;
        }

        /// <summary>Các đoạn chat đã lưu, mới nhất trước. want nhận (khóa, tên bản vẽ); chỉ mở trọn file nào được nhận.</summary>
        public List<ChatFound> Find(Func<string, string, bool> want, int max) => Find((k, n, g) => want(k, n), max);

        /// <summary>Như trên; want nhận thêm mã nhận dạng trong DWG (null = đoạn chat cũ chưa ghi).</summary>
        public List<ChatFound> Find(Func<string, string, string, bool> want, int max)
        {
            var res = new List<ChatFound>();
            try
            {
                if (!Directory.Exists(_dir)) return res;
                foreach (var f in new DirectoryInfo(_dir).GetFiles("chat-*.json").OrderByDescending(x => x.LastWriteTimeUtc))
                {
                    try
                    {
                        if (!Head(f.FullName, out var key, out var name, out var guid) || !want(key, name, guid)) continue;
                        var t = ChatTranscript.FromJson(File.ReadAllText(f.FullName, Encoding.UTF8));
                        var said = t.Tabs.SelectMany(x => x.Entries).ToList();
                        int n = said.Count(e => e.Role == "user");
                        if (n == 0) continue;
                        string first = (said.First(e => e.Role == "user").Text ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
                        res.Add(new ChatFound { Key = t.DrawingKey, Name = t.DrawingName, Path = t.DrawingPath, Guid = t.DrawingGuid, Last = said.Max(e => e.Time), Messages = n, FirstRequest = first.Length > 80 ? first.Substring(0, 80).TrimEnd() + "…" : first });
                        if (res.Count >= max) break;
                    }
                    catch (Exception ex) { Logger.Warn("chat history skipped: " + ex.Message); }
                }
            }
            catch (Exception ex) { Logger.Warn("chat history list: " + ex.Message); }
            return res.OrderByDescending(x => x.Last).ToList();
        }

        /// <summary>
        /// Danh sách của CLAUDECHATHISTORY: những đoạn có thể là của bản vẽ đang mở đứng trước (cùng mã, cùng tên, chưa lưu, bị lưu đè), rồi các
        /// đoạn chat gần đây của mọi bản vẽ khác.
        /// </summary>
        public List<ChatFound> History(string key, string name, string guid, int likely, int recent)
        {
            bool Same(string g) => guid != null && ChatKeys.CleanGuid(g) == guid;
            bool Likely(string k, string n, string g) => !ChatKeys.IsFile(k) || Same(g) || string.Equals(n, name, StringComparison.OrdinalIgnoreCase);
            var first = Find((k, n, g) => k != key && Likely(k, n, g), likely);
            foreach (var f in first) f.Why = f.Unsaved || f.SetAside ? "" : Same(f.Guid) ? "cùng bản vẽ gốc" : "cùng tên file";
            var rest = Find((k, n, g) => k != key && !Likely(k, n, g), recent);
            return first.OrderBy(f => Same(f.Guid) && ChatKeys.IsFile(f.Key) ? 0 : 1).Concat(rest).ToList();
        }

        /// <summary>Khóa + tên nằm ngay đầu file: đọc 8 KB là đủ, không phải mở cả lịch sử.</summary>
        private static bool Head(string file, out string key, out string name, out string guid)
        {
            key = name = guid = null;
            var buf = new char[8192];
            int n;
            using (var r = new StreamReader(file, Encoding.UTF8)) n = r.ReadBlock(buf, 0, buf.Length);
            foreach (Match m in HeadRx.Matches(new string(buf, 0, n)))
            {
                string v = JsonCodec.ParseObject("{\"v\":" + m.Groups[2].Value + "}")["v"] as string;
                if (m.Groups[1].Value == "drawing_key") key = key ?? v; else if (m.Groups[1].Value == "drawing_name") name = name ?? v; else guid = guid ?? ChatKeys.CleanGuid(v);
                if (key != null && name != null && guid != null) break;
            }
            return key != null;
        }
    }
}
