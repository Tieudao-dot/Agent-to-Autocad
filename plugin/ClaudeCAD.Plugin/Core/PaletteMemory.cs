using System;
using System.IO;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// FB-4 (0.9.18): was the chat palette open when AutoCAD was last used? Kept as a small file next to settings.json, apart from
    /// it: the state changes while another AutoCAD window may be saving the settings. A crash leaves it as it was.
    /// </summary>
    public static class PaletteMemory
    {
        public static string DefaultPath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudeCAD", "palette.open");

        public static bool WasOpen(string path = null)
        {
            try { return File.Exists(path ?? DefaultPath); }
            catch (Exception) { return false; }
        }

        /// <summary>Never throws: at worst the palette is not reopened next time.</summary>
        public static void Set(bool open, string path = null)
        {
            path = path ?? DefaultPath;
            try
            {
                if (open == File.Exists(path)) return;
                if (!open) { File.Delete(path); return; }
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, "");
            }
            catch (Exception ex) { Logger.Warn("palette state not kept: " + ex.Message); }
        }

        /// <summary>
        /// Open the palette by itself at AutoCAD start? Not on the first start after installing (the welcome card does it), not when
        /// the user switched it off in ⚙.
        /// </summary>
        public static bool ShouldReopen(bool setting, bool wasOpen, bool firstStart) => setting && wasOpen && !firstStart;
    }
}
