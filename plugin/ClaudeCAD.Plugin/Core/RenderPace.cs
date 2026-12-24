using System;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// How often the palette redraws an answer that is still being written. It is redrawn as a whole, on the thread that also
    /// moves AutoCAD's mouse: every 150 ms is fine for a few lines, not for a long answer with tables (FB-5, 0.9.18).
    /// </summary>
    public static class RenderPace
    {
        public const int FastMs = 150;
        public const int SlowMs = 1500;

        /// <summary>Pause before the next redraw: longer for a long text, and at least 8 times what the last redraw cost.</summary>
        public static int NextMs(int textLength, double lastCostMs)
        {
            int byLength = textLength < 2000 ? FastMs : textLength < 6000 ? 300 : textLength < 15000 ? 600 : 1000;
            double byCost = double.IsNaN(lastCostMs) || lastCostMs <= 0 ? 0 : 8 * lastCostMs;
            return (int)Math.Min(SlowMs, Math.Max(byLength, byCost));
        }
    }
}
