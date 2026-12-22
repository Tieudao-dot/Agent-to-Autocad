using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// FB-4 (docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md mục 12): bộ quy tắc lưu trong thư mục dự án.
    /// - Chỗ lưu chính: &lt;thư mục đầu tiên&gt;\Quy tắc ClaudeCAD\&lt;tên bộ&gt;.quytac.json (+ bản xem .docx / .pdf / .md).
    /// - Đọc: *.quytac.json trong "Quy tắc ClaudeCAD" của MỌI thư mục dự án + bản dự phòng %AppData%; trùng mã → bản sửa sau cùng.
    /// - Ghi: luôn ghi bản dự phòng trước (nhanh, trên máy), rồi ghi thư mục (có thể là ổ mạng: bên gọi chạy ở luồng nền).
    /// Plugin chỉ ghi / xóa đúng các file của bộ quy tắc trong thư mục "Quy tắc ClaudeCAD" (xem <see cref="RuleExport"/>).
    /// </summary>
    public sealed class ProjectRules
    {
        public const string DataExtension = ".quytac.json";
        public const long MaxFileBytes = 1024 * 1024;

        private readonly RuleStore _backup;
        private readonly List<string> _folders;
        private readonly string _projectName;

        /// <param name="projectDir">%AppData%\ClaudeCAD\projects\&lt;id&gt; (bản dự phòng).</param>
        /// <param name="projectFolders">các thư mục của dự án, thư mục đầu tiên là chỗ ghi.</param>
        public ProjectRules(string projectDir, IEnumerable<string> projectFolders, string projectName)
        {
            _backup = new RuleStore(projectDir);
            _folders = (projectFolders ?? Enumerable.Empty<string>()).Where(f => !string.IsNullOrWhiteSpace(f)).ToList();
            _projectName = projectName ?? "";
        }

        public static ProjectRules Of(ProjectStore store, WorkProject p) => new ProjectRules(store.ProjectDir(p.Id), p.Folders, p.Name);

        /// <summary>Thư mục quy tắc nơi ghi (thư mục đầu tiên của dự án); null khi dự án chưa có thư mục.</summary>
        public string WriteFolder => _folders.Count == 0 ? null : Path.Combine(_folders[0], RuleExport.FolderName);

        public IEnumerable<string> RuleFolders => _folders.Select(f => Path.Combine(f, RuleExport.FolderName));

        public static string DataFile(string folder, string baseName) => Path.Combine(folder, baseName + DataExtension);

        /// <summary>Các bộ trong thư mục quy tắc (file lỗi / quá lớn / mã không an toàn bị bỏ). ExportName = tên file thật.</summary>
        public static List<RuleSet> ReadFolder(string folder, List<string> problems = null)
        {
            var list = new List<RuleSet>();
            try
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return list;
                foreach (var f in Directory.GetFiles(folder, "*" + DataExtension))
                {
                    try
                    {
                        string baseName = Path.GetFileName(f);
                        baseName = baseName.Substring(0, baseName.Length - DataExtension.Length);
                        if (new FileInfo(f).Length > MaxFileBytes) { problems?.Add(Path.GetFileName(f) + ": quá 1 MB"); continue; }
                        var s = RuleSet.FromJson(JsonCodec.ParseObject(File.ReadAllText(f, Encoding.UTF8)));
                        if (s == null) { problems?.Add(Path.GetFileName(f) + ": không đọc được"); continue; }
                        s.ExportName = RuleExport.IsSafeBaseName(baseName) ? baseName : null;
                        list.Add(s);
                    }
                    catch (Exception ex) { problems?.Add(Path.GetFileName(f) + ": " + ErrorText.Reason(ex)); }
                }
            }
            catch (Exception ex) { problems?.Add(folder + ": " + ErrorText.Reason(ex)); }
            return list;
        }

        private static DateTime Stamp(RuleSet s) => s.Updated ?? DateTime.MinValue;

        /// <summary>
        /// Mọi bộ của dự án: thư mục dự án (mọi thư mục) + dự phòng; trùng mã thì bản sửa sau cùng (bằng nhau: bản trong thư mục).
        /// Bản dự phòng = bản máy này đã lưu / duyệt lần cuối. Bản lấy từ thư mục mà nội dung khác bản dự phòng (máy khác sửa,
        /// hoặc máy này chưa từng duyệt) được đánh dấu <see cref="RuleSet.ReviewReason"/>: chỉ dùng sau khi người dùng xem lại
        /// (rà code 22/12: thư mục dùng chung, người khác có quyền ghi đổi được nội dung đi vào tin gửi AI).
        /// </summary>
        public List<RuleSet> All(List<string> problems = null)
        {
            var byId = new Dictionary<string, RuleSet>(StringComparer.Ordinal);
            foreach (var folder in RuleFolders)
                foreach (var s in ReadFolder(folder, problems))
                    if (!byId.TryGetValue(s.Id, out var have) || Stamp(s) > Stamp(have)) byId[s.Id] = s;
            var backups = new Dictionary<string, RuleSet>(StringComparer.Ordinal);
            foreach (var s in _backup.All())
            {
                backups[s.Id] = s;
                if (!byId.TryGetValue(s.Id, out var have) || Stamp(s) > Stamp(have))
                {
                    if (have != null) s.ExportName = have.ExportName ?? s.ExportName;   // tên file thật trong thư mục
                    byId[s.Id] = s;
                }
            }
            foreach (var s in byId.Values)
            {
                backups.TryGetValue(s.Id, out var mine);
                if (ReferenceEquals(s, mine)) continue;
                if (mine != null && RuleSet.ContentHash(mine) == RuleSet.ContentHash(s)) continue;
                string who = string.IsNullOrEmpty(s.UpdatedBy) ? "máy khác" : "máy " + s.UpdatedBy;
                string when = s.Updated.HasValue ? " lúc " + s.Updated.Value.ToLocalTime().ToString("HH:mm dd/MM/yyyy") : "";
                s.ReviewReason = mine == null
                    ? $"Bộ quy tắc \"{s.Name}\" ({who}{when}) chưa được duyệt trên máy này — xem lại trước khi dùng."
                    : $"Bộ quy tắc \"{s.Name}\" vừa được sửa trên {who}{when} — xem lại trước khi dùng.";
            }
            return byId.Values.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        /// <summary>Người dùng đã xem lại bản trong thư mục và đồng ý dùng: chép làm bản máy này đã duyệt (không ghi vào thư mục).</summary>
        public void Approve(RuleSet s)
        {
            if (s == null) return;
            s.ReviewReason = null;
            _backup.Save(s);
        }

        public RuleSet Get(string id) => ProjectStore.IsSafeId(id) ? All().FirstOrDefault(s => s.Id == id) : null;

        /// <summary>Bản trong thư mục quy tắc nơi ghi (để biết có ai vừa sửa trước khi đè); null = chưa có.</summary>
        public RuleSet InWriteFolder(string id) => ReadFolder(WriteFolder).FirstOrDefault(s => s.Id == id);

        /// <summary>
        /// Có người (máy khác, hoặc cửa sổ khác) đã lưu bộ này sau lúc <paramref name="openedStamp"/> (giờ sửa của bản đang mở)?
        /// Trả câu hỏi để hỏi trước khi đè; null = không.
        /// </summary>
        public string ChangedSince(string id, DateTime? openedStamp)
        {
            var now = InWriteFolder(id);
            if (now?.Updated == null) return null;
            if (openedStamp.HasValue && now.Updated.Value <= openedStamp.Value.AddSeconds(1)) return null;
            string who = string.IsNullOrEmpty(now.UpdatedBy) ? "máy khác" : "máy " + now.UpdatedBy;
            return $"Bộ quy tắc \"{now.Name}\" vừa được sửa trên {who} lúc {now.Updated.Value.ToLocalTime():HH:mm dd/MM/yyyy}. Lưu sẽ đè bản đó. Tiếp tục?";
        }

        /// <summary>Bước 1 (nhanh, trên máy): đóng dấu giờ / máy rồi ghi bản dự phòng.</summary>
        public void SaveBackup(RuleSet s, string machine, DateTime utcNow)
        {
            s.Updated = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
            s.UpdatedBy = string.IsNullOrEmpty(machine) ? null : (machine.Length > 64 ? machine.Substring(0, 64) : machine);
            _backup.Save(s);
        }

        /// <summary>
        /// Bước 2 (có thể chậm: ổ mạng): ghi &lt;tên&gt;.quytac.json + 3 bản xem vào thư mục quy tắc; đổi tên thì xóa đúng 4 file tên
        /// cũ. Ghi tên file vào bản dự phòng. Lỗi IO ném ra (bên gọi báo; bản dự phòng vẫn còn).
        /// </summary>
        public RuleExport.Result SaveToFolder(RuleSet s, byte[] font)
        {
            string folder = WriteFolder ?? throw new InvalidOperationException("dự án chưa có thư mục");
            string old = s.ExportName;
            var res = RuleExport.Write(folder, s, _projectName, (s.Updated ?? DateTime.UtcNow).ToLocalTime(), font, FreeBaseName(folder, s));
            s.ExportName = res.BaseName;
            SafeFile.WriteAllText(DataFile(folder, res.BaseName), JsonCodec.Serialize(s.ToJson()));
            res.Written.Insert(0, DataFile(folder, res.BaseName));
            if (old != null && !string.Equals(old, res.BaseName, StringComparison.OrdinalIgnoreCase) && RuleExport.IsSafeBaseName(old))
            {
                string f = DataFile(folder, old);
                try { if (File.Exists(f)) { File.Delete(f); res.Removed.Add(f); } } catch (Exception) { }
            }
            try { _backup.Save(s); } catch (Exception) { }
            return res;
        }

        /// <summary>
        /// Tên file cho bộ: tên theo tên bộ, trừ khi trong thư mục đã có file cùng tên KHÔNG phải của bộ này (người dùng tự đặt,
        /// hay bộ khác) — khi đó thêm " (2)", " (3)"… để không bao giờ ghi đè file không phải của plugin / của bộ này.
        /// "Của bộ này" = tên file plugin đã ghi lần trước (ExportName) hoặc &lt;tên&gt;.quytac.json cùng mã bộ.
        /// </summary>
        public static string FreeBaseName(string folder, RuleSet s)
        {
            string want = RuleExport.BaseName(s.Name);
            for (int n = 1; n <= 50; n++)
            {
                string b = n == 1 ? want : RuleExport.BaseName((want.Length > RuleExport.MaxBaseName - 6 ? want.Substring(0, RuleExport.MaxBaseName - 6) : want) + $" ({n})");
                if (Owns(folder, b, s)) return b;
            }
            return RuleExport.BaseName(want.Substring(0, Math.Min(want.Length, 60)) + " " + s.Id);
        }

        private static bool Owns(string folder, string b, RuleSet s)
        {
            if (string.Equals(s.ExportName, b, StringComparison.OrdinalIgnoreCase)) return true;
            string data = DataFile(folder, b);
            if (File.Exists(data))
            {
                try { return RuleSet.FromJson(JsonCodec.ParseObject(File.ReadAllText(data, Encoding.UTF8)))?.Id == s.Id; }
                catch (Exception) { return false; }
            }
            return !RuleExport.Extensions.Any(ext => File.Exists(Path.Combine(folder, b + ext)));
        }

        /// <summary>Bộ chỉ có trong bản dự phòng (tạo trước FB-4, hoặc lúc thư mục không ghi được): cần ghi sang thư mục dự án.</summary>
        public List<RuleSet> NotInFolder()
        {
            if (WriteFolder == null) return new List<RuleSet>();
            var inFolders = new Dictionary<string, RuleSet>(StringComparer.Ordinal);
            foreach (var folder in RuleFolders) foreach (var s in ReadFolder(folder)) inFolders[s.Id] = s;
            return _backup.All().Where(b => !inFolders.TryGetValue(b.Id, out var f) || Stamp(b) > Stamp(f)).ToList();
        }

        /// <summary>Một dòng thông báo các bộ của dự án khi gắn dự án vào đoạn chat (không áp dụng bộ nào); null khi không có bộ nào.</summary>
        public static string Announcement(string projectName, IList<RuleSet> sets)
        {
            if (sets == null || sets.Count == 0) return null;
            string list = string.Join(", ", sets.Take(8).Select(s => $"{s.Name} ({s.Rules.Count(r => r.Enabled)} quy tắc{(s.ReviewReason != null ? ", chưa duyệt trên máy này" : "")})")) + (sets.Count > 8 ? $" và {sets.Count - 8} bộ khác" : "");
            return $"📏 Dự án \"{projectName}\" có {sets.Count} bộ quy tắc: {list}. Chưa áp dụng cho bản vẽ này — bấm chip 📏 ▸ Chọn bộ quy tắc cho bản vẽ này… để chọn.";
        }
    }
}
