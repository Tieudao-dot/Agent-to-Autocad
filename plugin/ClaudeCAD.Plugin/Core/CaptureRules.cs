using System;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Axis-aligned rectangle in drawing units.</summary>
    public struct Box2
    {
        public double MinX, MinY, MaxX, MaxY;

        public Box2(double minX, double minY, double maxX, double maxY)
        {
            MinX = Math.Min(minX, maxX);
            MinY = Math.Min(minY, maxY);
            MaxX = Math.Max(minX, maxX);
            MaxY = Math.Max(minY, maxY);
        }

        public double Width => MaxX - MinX;
        public double Height => MaxY - MinY;
        public bool Touches(Box2 o) => MinX <= o.MaxX && MaxX >= o.MinX && MinY <= o.MaxY && MaxY >= o.MinY;
    }

    /// <summary>
    /// FB-5 (0.9.18): capture_view held AutoCAD for 9-13 s once a base drawing was attached, because every picture drew the whole
    /// base again. Only what can be seen is drawn now, within a time limit. Pure decisions, tested without AutoCAD.
    /// </summary>
    public static class CaptureRules
    {
        /// <summary>Time a picture may spend drawing before it is taken with what is there.</summary>
        public const int MaxDrawMs = 4000;
        /// <summary>Smaller than this many pixels in both directions: a dot at most, not worth drawing.</summary>
        public const double MinPixels = 0.6;

        /// <summary>Can this object be seen in a picture of the window? unitsPerPixel: drawing units per pixel.</summary>
        public static bool Visible(Box2 box, Box2 window, double unitsPerPixel) =>
            box.Touches(window) && (box.Width >= MinPixels * unitsPerPixel || box.Height >= MinPixels * unitsPerPixel);

        /// <summary>Picture size in pixels: the long side as asked, the other one in proportion.</summary>
        public static void PixelSize(double w, double h, int longSide, out int pw, out int ph)
        {
            if (w >= h) { pw = longSide; ph = Math.Max(64, (int)Math.Round(longSide * h / w)); }
            else { ph = longSide; pw = Math.Max(64, (int)Math.Round(longSide * w / h)); }
        }

        /// <summary>
        /// Where a rectangle of the sheet lands in the picture of the window (pixels, y down). False when it is outside or
        /// smaller than 2 pixels.
        /// </summary>
        public static bool PixelRect(Box2 rect, Box2 window, int pw, int ph, out int x, out int y, out int w, out int h)
        {
            double sx = pw / window.Width, sy = ph / window.Height;
            x = (int)Math.Round((rect.MinX - window.MinX) * sx);
            y = (int)Math.Round((window.MaxY - rect.MaxY) * sy);
            w = (int)Math.Round(rect.Width * sx);
            h = (int)Math.Round(rect.Height * sy);
            return rect.Touches(window) && w >= 2 && h >= 2;
        }

        /// <summary>
        /// Window of a sheet picture: the paper, grown to objects just outside it. Objects far away would shrink the sheet to a
        /// stamp: then the paper alone, and outside = true.
        /// </summary>
        public static Box2 SheetWindow(Box2? paper, Box2? objects, out bool outside)
        {
            outside = false;
            if (!paper.HasValue || paper.Value.Width <= 0 || paper.Value.Height <= 0) return Grow(objects ?? new Box2(0, 0, 420, 297), 0.02);
            var p = paper.Value;
            if (!objects.HasValue) return Grow(p, 0.02);
            var o = objects.Value;
            var all = new Box2(Math.Min(p.MinX, o.MinX), Math.Min(p.MinY, o.MinY), Math.Max(p.MaxX, o.MaxX), Math.Max(p.MaxY, o.MaxY));
            outside = all.Width > 1.05 * p.Width || all.Height > 1.05 * p.Height;
            return Grow(all.Width <= 2 * p.Width && all.Height <= 2 * p.Height ? all : p, 0.02);
        }

        private static Box2 Grow(Box2 b, double f)
        {
            double m = f * Math.Max(Math.Max(b.Width, b.Height), 1);
            return new Box2(b.MinX - m, b.MinY - m, b.MaxX + m, b.MaxY + m);
        }
    }
}
