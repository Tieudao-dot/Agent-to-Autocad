using System;
using System.Collections.Generic;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Phạm vi đọc trong "Thư mục làm việc": khách tick thư mục con / từng file cho đoạn chat. Danh sách rỗng = cả thư mục.
    /// Mỗi mục là đường dẫn tương đối dùng "/": một thư mục (gồm mọi thứ bên trong) hoặc một file. Plugin chặn đọc ngoài phạm vi.
    /// </summary>
    public static class FolderScope
    {
        public const int MaxItems = 300;

        private static StringComparison Cmp => System.IO.Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        public static string Norm(string p) => (p ?? "").Trim().Replace('\\', '/').Trim('/');

        /// <summary>Bỏ mục rỗng, tuyệt đối, có ".."; bỏ trùng và mục đã nằm trong thư mục khác của danh sách.</summary>
        public static List<string> Clean(IEnumerable<string> items)
        {
            var list = new List<string>();
            foreach (var raw in items ?? Enumerable.Empty<string>())
            {
                var n = Norm(raw);
                if (n.Length == 0 || n.Contains(":") || n.Split('/').Any(s => s == ".." || s == ".")) continue;
                if (!list.Any(x => string.Equals(x, n, Cmp))) list.Add(n);
            }
            return list.Where(x => !list.Any(y => !ReferenceEquals(x, y) && Inside(x, y))).Take(MaxItems).ToList();
        }

        private static bool Inside(string path, string dir) => path.StartsWith(dir + "/", Cmp);

        /// <summary>File này (đường dẫn tương đối) có trong phạm vi không. Phạm vi rỗng / null = cả thư mục.</summary>
        public static bool Allows(IReadOnlyCollection<string> scope, string rel)
        {
            if (scope == null || scope.Count == 0) return true;
            var n = Norm(rel);
            return scope.Any(s => { var x = Norm(s); return string.Equals(n, x, Cmp) || Inside(n, x); });
        }

        /// <summary>
        /// File đã tick → phạm vi gọn: thư mục nào có đủ mọi file thì ghi thư mục; tick hết = danh sách rỗng (cả thư mục).
        /// </summary>
        public static List<string> Compact(IEnumerable<string> checkedFiles, IEnumerable<string> allFiles)
        {
            var all = allFiles.Select(Norm).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var picked = new HashSet<string>(checkedFiles.Select(Norm).Where(x => all.Contains(x, StringComparer.OrdinalIgnoreCase)), StringComparer.OrdinalIgnoreCase);
            if (picked.Count == 0 || picked.Count == all.Count) return new List<string>();
            var result = new List<string>();
            Walk("", all, picked, result);
            return result;
        }

        private static void Walk(string dir, List<string> all, HashSet<string> picked, List<string> result)
        {
            var under = all.Where(f => dir.Length == 0 || f.StartsWith(dir + "/", StringComparison.OrdinalIgnoreCase)).ToList();
            if (dir.Length > 0 && under.Count > 0 && under.All(picked.Contains)) { result.Add(dir); return; }
            string prefix = dir.Length == 0 ? "" : dir + "/";
            foreach (var f in under.Where(f => f.IndexOf('/', prefix.Length) < 0 && picked.Contains(f))) result.Add(f);
            foreach (var sub in under.Where(f => f.IndexOf('/', prefix.Length) >= 0)
                         .Select(f => f.Substring(0, f.IndexOf('/', prefix.Length)))
                         .Distinct(StringComparer.OrdinalIgnoreCase))
                Walk(sub, all, picked, result);
        }

        /// <summary>Số file trong phạm vi.</summary>
        public static int Count(IReadOnlyCollection<string> scope, IEnumerable<string> files) => files.Count(f => Allows(scope, f));

        /// <summary>Mô tả ngắn cho Claude / chip: "KetCau/, ThuyetMinh.docx".</summary>
        public static string Describe(IReadOnlyCollection<string> scope, Func<string, bool> isFolder)
        {
            if (scope == null || scope.Count == 0) return "cả thư mục";
            var parts = scope.Take(6).Select(s => isFolder != null && isFolder(s) ? s + "/" : s).ToList();
            return string.Join(", ", parts) + (scope.Count > 6 ? $" (+{scope.Count - 6})" : "");
        }
    }
}
