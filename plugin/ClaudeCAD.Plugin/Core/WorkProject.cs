using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// "Dự án" (docs/ke-hoach-tim-kiem-bo-quy-tac.md, câu a/b): tên do người dùng đặt + các thư mục tài liệu. Bộ quy tắc
    /// và ánh xạ layer lưu trong thư mục của dự án. Đoạn chat chọn một dự án; nhiều bản vẽ dùng chung được.
    /// </summary>
    public sealed class WorkProject
    {
        public const int MaxFolders = 10;

        public string Id;
        public string Name;
        public readonly List<string> Folders = new List<string>();
        /// <summary>Bộ quy tắc đang bật cho dự án (null = không bật bộ nào).</summary>
        public string ActiveRuleSet;

        public Dictionary<string, object> ToJson() => new Dictionary<string, object>
        {
            ["id"] = Id,
            ["name"] = Name,
            ["folders"] = Folders.Cast<object>().ToList(),
            ["active_rule_set"] = ActiveRuleSet,
        };

        public static WorkProject FromJson(Dictionary<string, object> d)
        {
            if (d == null) return null;
            var p = new WorkProject
            {
                Id = d.TryGetValue("id", out var id) ? id as string : null,
                Name = d.TryGetValue("name", out var n) ? n as string : null,
                ActiveRuleSet = d.TryGetValue("active_rule_set", out var a) ? a as string : null,
            };
            if (string.IsNullOrWhiteSpace(p.Id) || !ProjectStore.IsSafeId(p.Id)) return null;
            if (string.IsNullOrWhiteSpace(p.Name)) p.Name = "Dự án";
            if (d.TryGetValue("folders", out var f) && f is List<object> fl)
                foreach (var x in fl.OfType<string>().Where(x => x.Trim().Length > 0).Take(MaxFolders))
                    if (!p.Folders.Any(y => string.Equals(y, x, StringComparison.OrdinalIgnoreCase))) p.Folders.Add(x);
            return p;
        }
    }

    /// <summary>Lưu dự án: %AppData%\ClaudeCAD\projects\&lt;id&gt;\project.json (thư mục cũng chứa bộ quy tắc).</summary>
    public sealed class ProjectStore
    {
        private readonly string _dir;
        private readonly object _lock = new object();

        public ProjectStore(string dir) { _dir = dir; }

        public static string DefaultDirectory =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClaudeCAD", "projects");

        public string Directory => _dir;

        public static bool IsSafeId(string id) => !string.IsNullOrEmpty(id) && id.Length <= 40 && id.All(c => char.IsLetterOrDigit(c) || c == '-');

        public string ProjectDir(string id)
        {
            if (!IsSafeId(id)) throw new ArgumentException("bad project id");
            return Path.Combine(_dir, id);
        }

        public List<WorkProject> All()
        {
            var list = new List<WorkProject>();
            lock (_lock)
            {
                try
                {
                    if (!System.IO.Directory.Exists(_dir)) return list;
                    foreach (var d in System.IO.Directory.GetDirectories(_dir))
                    {
                        var p = LoadFile(Path.Combine(d, "project.json"));
                        if (p != null) list.Add(p);
                    }
                }
                catch (Exception) { }
            }
            return list.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public WorkProject Get(string id)
        {
            if (!IsSafeId(id)) return null;
            lock (_lock) return LoadFile(Path.Combine(_dir, id, "project.json"));
        }

        private static WorkProject LoadFile(string file)
        {
            try { return File.Exists(file) ? WorkProject.FromJson(JsonCodec.ParseObject(File.ReadAllText(file, Encoding.UTF8))) : null; }
            catch (Exception) { return null; }
        }

        public void Save(WorkProject p)
        {
            lock (_lock)
            {
                string dir = ProjectDir(p.Id);
                System.IO.Directory.CreateDirectory(dir);
                SafeFile.WriteAllText(Path.Combine(dir, "project.json"), JsonCodec.Serialize(p.ToJson()));
            }
        }

        public WorkProject Create(string name, IEnumerable<string> folders = null)
        {
            var p = new WorkProject { Id = NewId(), Name = CleanName(name) };
            foreach (var f in folders ?? Enumerable.Empty<string>()) AddFolder(p, f);
            Save(p);
            return p;
        }

        public static string CleanName(string name)
        {
            var n = (name ?? "").Trim();
            if (n.Length == 0) n = "Dự án";
            return n.Length > 60 ? n.Substring(0, 60) : n;
        }

        /// <summary>Thêm thư mục (đường dẫn đầy đủ); false = đã có hoặc đủ số thư mục.</summary>
        public static bool AddFolder(WorkProject p, string full)
        {
            if (string.IsNullOrWhiteSpace(full)) return false;
            if (p.Folders.Any(x => string.Equals(x.TrimEnd('\\', '/'), full.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))) return false;
            if (p.Folders.Count >= WorkProject.MaxFolders) return false;
            p.Folders.Add(full);
            return true;
        }

        /// <summary>Đoạn chat cũ chỉ có một thư mục: dùng dự án đúng một thư mục đó nếu có, không thì tạo (tên = tên thư mục).</summary>
        private static readonly object SingleFolderLock = new object();

        public WorkProject ForSingleFolder(string full)
        {
            lock (SingleFolderLock)   // hai lần chuyển cùng lúc không tạo hai dự án cho một thư mục
            {
                var found = All().FirstOrDefault(p => p.Folders.Count == 1 && string.Equals(p.Folders[0].TrimEnd('\\', '/'), full.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase));
                return found ?? Create(Path.GetFileName(full.TrimEnd('\\', '/')), new[] { full });
            }
        }

        public void Delete(string id)
        {
            lock (_lock)
            {
                string dir = ProjectDir(id);
                if (!System.IO.Directory.Exists(dir)) return;
                // project.json trước: phần còn lại có bị khóa thì dự án vẫn ra khỏi danh sách, không thành dự án hỏng một nửa
                File.Delete(Path.Combine(dir, "project.json"));
                try { System.IO.Directory.Delete(dir, true); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Logger.Warn("project leftovers: " + ex.Message); }
            }
        }

        /// <summary>Các thư mục của dự án mà không dự án nào khác dùng (gọi trước khi xóa): chỉ mục của chúng xóa theo được.</summary>
        public List<string> OnlyIn(WorkProject p)
        {
            string N(string f) => f.TrimEnd('\\', '/');
            var others = new HashSet<string>(All().Where(x => x.Id != p.Id).SelectMany(x => x.Folders).Select(N), StringComparer.OrdinalIgnoreCase);
            return p.Folders.Where(f => !others.Contains(N(f))).ToList();
        }

        private static string NewId() => DateTime.UtcNow.ToString("yyMMddHHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
    }

    /// <summary>Ghi file an toàn: file tạm riêng (hai cửa sổ AutoCAD không giẫm nhau) rồi thay một lần (File.Replace).</summary>
    public static class SafeFile
    {
        public static void WriteAllText(string path, string text) => WriteAllBytes(path, new UTF8Encoding(false).GetBytes(text ?? ""));

        public static void WriteAllBytes(string path, byte[] data)
        {
            string tmp = path + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
            File.WriteAllBytes(tmp, data);
            try
            {
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            catch (Exception)
            {
                try { File.Delete(tmp); } catch (Exception) { }
                throw;
            }
        }
    }

    /// <summary>Một thư mục của dự án trong đường dẫn ảo: Alias = tên hiện cho Claude / người dùng.</summary>
    public sealed class FolderRoot
    {
        public string Alias;
        public string Full;
    }

    /// <summary>
    /// Các thư mục của dự án gộp thành một cây ảo. Một thư mục: đường dẫn như cũ ("KetCau/a.docx"). Nhiều thư mục: mỗi thư
    /// mục là một nhánh đầu ("Tieu chuan/QCVN06.pdf"). Tên nhánh = tên thư mục, trùng thì thêm " (2)".
    /// </summary>
    public sealed class FolderSet
    {
        public readonly List<FolderRoot> Roots = new List<FolderRoot>();
        public bool Multi => Roots.Count > 1;
        public bool IsEmpty => Roots.Count == 0;

        public static FolderSet From(IEnumerable<string> folders)
        {
            var s = new FolderSet();
            foreach (var f in folders ?? Enumerable.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(f)) continue;
                string baseName = Path.GetFileName(f.TrimEnd('\\', '/'));
                if (string.IsNullOrEmpty(baseName)) baseName = "Thu muc";
                baseName = baseName.Replace('/', '_');
                string alias = baseName;
                for (int i = 2; s.Roots.Any(r => string.Equals(r.Alias, alias, StringComparison.OrdinalIgnoreCase)); i++) alias = $"{baseName} ({i})";
                s.Roots.Add(new FolderRoot { Alias = alias, Full = f });
            }
            return s;
        }

        /// <summary>Đường dẫn ảo → (thư mục, đường dẫn tương đối trong thư mục). Ném FolderException nếu không có nhánh đó.</summary>
        public (FolderRoot root, string rel) Split(string vpath)
        {
            if (Roots.Count == 0) throw new FolderException("Đoạn chat này chưa có thư mục làm việc.");
            string p = (vpath ?? "").Trim().Replace('\\', '/').TrimStart('/');
            if (!Multi) return (Roots[0], p.Length == 0 ? "." : p);
            if (p.Length == 0 || p == ".") throw new FolderException("Dự án có nhiều thư mục: đường dẫn phải bắt đầu bằng tên thư mục (" + string.Join(", ", Roots.Select(r => r.Alias)) + ").");
            foreach (var r in Roots.OrderByDescending(r => r.Alias.Length))
            {
                if (string.Equals(p, r.Alias, StringComparison.OrdinalIgnoreCase)) return (r, ".");
                if (p.StartsWith(r.Alias + "/", StringComparison.OrdinalIgnoreCase)) return (r, p.Substring(r.Alias.Length + 1));
            }
            throw new FolderException("Không có thư mục \"" + p.Split('/')[0] + "\" trong dự án (có: " + string.Join(", ", Roots.Select(r => r.Alias)) + ").");
        }

        public string Join(FolderRoot r, string rel) => Multi ? r.Alias + "/" + rel : rel;

        public FolderRoot RootOf(string vpath)
        {
            try { return Split(vpath).root; } catch (FolderException) { return null; }
        }

        /// <summary>Liệt kê mọi thư mục (đường dẫn ảo). sub = nhánh con (ảo) tùy chọn.</summary>
        public FolderListing List(string sub = null)
        {
            var res = new FolderListing();
            if (!string.IsNullOrWhiteSpace(sub) && sub.Trim() != ".")
            {
                var (r, rel) = Split(sub);
                var l = FolderReader.List(r.Full, rel == "." ? null : rel);
                foreach (var f in l.Files) { f.Path = Join(r, f.Path); res.Files.Add(f); }
                res.Truncated = l.Truncated; res.Skipped = l.Skipped;
                AddSkips(res, r, l);
                return res;
            }
            foreach (var r in Roots)
            {
                string bad = FolderReader.CheckRoot(r.Full);
                if (bad != null) { res.Skip(r.Alias + "/", "cả thư mục không đọc được: " + bad); continue; }
                FolderListing l;
                try { l = FolderReader.List(r.Full); }
                catch (FolderException ex) { res.Skip(r.Alias + "/", "cả thư mục không đọc được: " + ex.Message.TrimEnd('.')); continue; }
                foreach (var f in l.Files) { f.Path = Join(r, f.Path); res.Files.Add(f); }
                res.Truncated |= l.Truncated;
                res.Skipped += l.Skipped;
                AddSkips(res, r, l);
            }
            return res;
        }

        private void AddSkips(FolderListing res, FolderRoot r, FolderListing l)
        {
            foreach (var s in l.SkippedItems) res.SkippedItems.Add(new FolderSkip { Path = Join(r, s.Path), Reason = s.Reason, ByRule = s.ByRule });
        }

        /// <summary>Đường dẫn đầy đủ trên đĩa của một file (đã kiểm như FolderReader.Resolve).</summary>
        public string FullPath(string vpath)
        {
            var (r, rel) = Split(vpath);
            return FolderReader.Resolve(r.Full, rel);
        }

        public string Describe() => Roots.Count == 0 ? "" : string.Join(", ", Roots.Select(r => r.Alias));
    }
}
