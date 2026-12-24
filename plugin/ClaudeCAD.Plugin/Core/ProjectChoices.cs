using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Chỗ hai bộ quy tắc trái nhau thì theo bộ nào: nhớ theo dự án trên máy này, mọi file và luồng cùng dự án dùng chung (đợt 4). Mỗi lần ghi đều đọc
    /// lại rồi mới thêm, nên hai file cùng chọn không mất lựa chọn nào.
    /// </summary>
    public static class ProjectChoices
    {
        private static readonly object Gate = new object();
        private static string FileOf(string projectDir) => Path.Combine(projectDir, "chon-bo-quy-tac.json");

        public static Dictionary<string, string> Load(string projectDir)
        {
            lock (Gate)
                try
                {
                    string f = FileOf(projectDir);
                    if (File.Exists(f)) return JsonCodec.ParseObject(File.ReadAllText(f, Encoding.UTF8)).Where(kv => kv.Value is string).ToDictionary(kv => kv.Key, kv => (string)kv.Value);
                }
                catch (Exception ex) { Logger.Warn("rule choices: " + ex.Message); }   // hỏng thì hỏi lại
            return new Dictionary<string, string>();
        }

        public static void Add(string projectDir, IEnumerable<KeyValuePair<string, string>> picks)
        {
            lock (Gate)
            {
                var all = Load(projectDir);
                foreach (var p in picks) all[p.Key] = p.Value;
                Directory.CreateDirectory(projectDir);
                SafeFile.WriteAllText(FileOf(projectDir), JsonCodec.Serialize(all.ToDictionary(kv => kv.Key, kv => (object)kv.Value)));
            }
        }

        public static void Clear(string projectDir) { lock (Gate) if (File.Exists(FileOf(projectDir))) File.Delete(FileOf(projectDir)); }

        /// <summary>Lựa chọn của dự án thắng lựa chọn cũ của đoạn chat (lưu trước khi có bảng chung).</summary>
        public static Dictionary<string, string> Merge(IDictionary<string, string> chat, IDictionary<string, string> project)
        {
            var d = new Dictionary<string, string>(chat ?? new Dictionary<string, string>());
            foreach (var kv in project) d[kv.Key] = kv.Value;
            return d;
        }
    }
}
