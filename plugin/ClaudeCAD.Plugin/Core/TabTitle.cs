using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Dấu trạng thái đứng trước tên file trên thẻ bản vẽ của AutoCAD: "⏳ Mong.dwg".</summary>
    public static class TabTitle
    {
        private static readonly string[] Marks = { "🔔", "⏳", "⏸", "◷" };

        /// <summary>Tên thẻ không có dấu của plugin (phần AutoCAD tự thêm, vd. "*", giữ nguyên).</summary>
        public static string Strip(string title)
        {
            string t = title ?? "";
            for (string m; (m = Marks.FirstOrDefault(x => t.StartsWith(x + " ", System.StringComparison.Ordinal))) != null;) t = t.Substring(m.Length + 1);
            return t;
        }

        /// <summary>mark = null: bỏ dấu.</summary>
        public static string With(string title, string mark) => mark == null ? Strip(title) : mark + " " + Strip(title);
    }
}
