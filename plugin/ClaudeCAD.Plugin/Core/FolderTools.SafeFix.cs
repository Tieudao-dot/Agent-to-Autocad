using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    // folder_edit plan với fix_safe: dọn lỗi vẽ ở nhiều file đang đóng. Chỉ ba việc không làm đổi hình: xóa nét trùng hoàn toàn, xóa nét dài gần 0,
    // đóng polyline mà điểm cuối đã nằm đúng điểm đầu. Nét hở, nét thừa, sai layer… phải có người quyết nên không đụng tới.
    public sealed partial class FolderTools
    {
        private static readonly HashSet<string> SafeTypes = new HashSet<string>(StringComparer.Ordinal) { "LINE", "POLY", "ARC", "CIRCLE" };

        private sealed class SafeJob
        {
            public string Key;
            public List<string> Files;
            public int Next;
            public List<FileEdit> Items = new List<FileEdit>();
            public List<string> Skipped = new List<string>();
        }
        private SafeJob _safeJob;

        /// <summary>false = còn file chưa soát, gọi lại.</summary>
        private bool PlanSafe(FolderSet set, ShopStore store, Params p, EditPlan plan, IReadOnlyList<string> scope, List<string> skipped, out int left)
        {
            if (ShapeReader == null) throw ToolException.Invalid("Máy này chưa đọc được hình của file đang đóng.");
            if (p.Has("changes") || p.Has("set_all") || p.Has("new_files")) throw ToolException.Invalid("folder_edit: fix_safe phải là một kế hoạch riêng, không đi cùng changes / set_all / new_files.");
            var data = store.Load();
            var want = p.Strings("fix_safe", 1);
            var sheets = want.Count == 1 && want[0].Equals("all", StringComparison.OrdinalIgnoreCase) ? data.Ordered().ToList() : Pick(data, want);
            var files = sheets.Where(s => !s.Planned).Select(s => s.File).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (files.Count == 0) throw ToolException.Invalid("folder_edit: không có tờ nào đã vẽ. Gọi folder_sheets scan trước.");
            string key = string.Join("|", files);
            if (_safeJob?.Key != key) _safeJob = new SafeJob { Key = key, Files = files };
            var job = _safeJob;
            var open = OpenFiles?.Invoke() ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var sw = Stopwatch.StartNew();
            while (job.Next < files.Count && sw.Elapsed.TotalSeconds < ScanSeconds)
            {
                string file = files[job.Next++];
                var e = Begin(set, file, scope, open, job.Skipped);
                if (e == null) continue;
                try
                {
                    var sh = ShapeReader(e.Full);
                    if (sh.Incomplete != null) job.Skipped.Add($"{file}: chưa đọc hết hình ({sh.Incomplete}), chỉ dọn phần đã đọc");
                    if (!FindSafe(sh, e)) job.Skipped.Add($"{file}: quá nhiều đối tượng, mới soát được một phần; dọn xong thì soát lại");
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException)) { job.Skipped.Add(file + ": " + ErrorText.Reason(ex)); continue; }
                if (e.Erase.Count + e.Close.Count > 0) job.Items.Add(e);
            }
            left = files.Count - job.Next;
            if (left > 0) return false;
            _safeJob = null;
            plan.Items.AddRange(job.Items);
            skipped.AddRange(job.Skipped);
            return true;
        }

        /// <summary>Ghi vào e những chỗ sửa được chắc chắn. false = hết giờ, chưa soát hết.</summary>
        internal static bool FindSafe(FileShapes sh, FileEdit e)
        {
            var direct = sh.Shapes.Where(s => s.Parent == null && !s.XrefInsert && s.Handle != null && SafeTypes.Contains(s.Type)).ToList();
            var by = new Dictionary<string, VShape>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in direct) by[s.Handle] = s;
            var clock = Stopwatch.StartNew();
            bool all = true;
            int twin = 0, zero = 0;
            foreach (var g in direct.GroupBy(s => s.Layout))
            {
                double mm = g.Key == null && sh.MmPerUnit > 0 ? sh.MmPerUnit : 1;
                var o = new VOptions { Gap = VerifyRules.DefaultGap / mm, Tol = VerifyRules.DefaultTol / mm, MaxIssues = 1000 };
                var rep = CheckTiles(g.ToList(), o, clock, out bool done);
                if (!done || rep.Omitted.Count > 0) all = false;
                foreach (var i in rep.Issues.Where(i => i.Fix != null))
                {
                    if (i.Code == "ZERO_LEN" && !e.Erase.ContainsKey(i.Fix.Handle)) { e.Erase[i.Fix.Handle] = ""; zero++; }
                    else if (i.Code == "DUPLICATE" && i.Handles.Count == 2 && !e.Erase.ContainsKey(i.Handles[0]) && !Leads(e.Erase, i.Handles[1], i.Handles[0])) { e.Erase[i.Handles[0]] = i.Handles[1]; twin++; }
                    else if (i.Code == "OPEN_POLY" && by.TryGetValue(i.Fix.Handle, out var s) && Gap(s) <= o.Tol && !e.Close.Contains(s.Handle)) e.Close.Add(s.Handle);
                }
            }
            e.Close.RemoveAll(h => e.Erase.ContainsKey(h));
            e.Text = string.Join(", ", new[] { twin > 0 ? $"xóa {twin} nét trùng" : null, zero > 0 ? $"xóa {zero} nét dài gần 0" : null, e.Close.Count > 0 ? $"đóng {e.Close.Count} polyline đã khép" : null }.Where(x => x != null));
            return all;
        }

        /// <summary>Bản giữ lại (đi hết chuỗi trùng) có phải chính nét sắp xóa không: xóa thì mất luôn hình.</summary>
        private static bool Leads(Dictionary<string, string> erase, string from, string to)
        {
            for (int n = 0; n <= erase.Count; n++)
            {
                if (from.Equals(to, StringComparison.OrdinalIgnoreCase)) return true;
                if (!erase.TryGetValue(from, out from)) return false;
                if (from.Length == 0) return true;   // bản giữ lại cũng bị xóa
            }
            return true;
        }

        private static double Gap(VShape s)
        {
            double[] a = s.Pts[0], b = s.Pts[s.Pts.Count - 1];
            return Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]));
        }
    }
}
