using System;
using System.Collections.Generic;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>What matters of a VIEWPORT object to tell the sheet's own view from a view of the model.</summary>
    public struct SheetViewport
    {
        public string Handle;
        public double CenterX, CenterY, Width, Height;
        public double ViewCenterX, ViewCenterY, ViewHeight;
        public bool On;
        /// <summary>Viewport.Number: 1 = the sheet's own view of the sheet on screen, -1 = the sheet is not on screen.</summary>
        public int Number;
    }

    /// <summary>
    /// FB-1 (0.9.18), tờ layout trắng. AutoCAD takes the FIRST viewport of a sheet as the view of the paper itself. A sheet made
    /// by code has none until it is opened once, so the first model viewport added to it took that place and the sheet
    /// showed nothing. Also, a viewport added to a sheet that is not on screen can stay switched off (an empty frame).
    /// No AutoCAD types here: the rules are tested without AutoCAD.
    /// </summary>
    public static class SheetRules
    {
        public const string Ok = "ok";
        /// <summary>No viewport at all: normal for a sheet nobody opened yet, the paper view must be made before adding one.</summary>
        public const string Unopened = "unopened";
        /// <summary>The first viewport looks at the model: AutoCAD uses it as the paper view, its picture is lost.</summary>
        public const string NoPaperView = "no_paper_view";
        /// <summary>One or more model viewports are switched off.</summary>
        public const string ViewportOff = "viewport_off";
        /// <summary>The tab opens zoomed to a place far from the paper.</summary>
        public const string ViewAway = "view_away";

        /// <summary>Scales a drawing is plotted at. A paper view the user zoomed in has any ratio, practically never one of these.</summary>
        private static readonly double[] Scales = { 2, 2.5, 4, 5, 10, 15, 20, 25, 30, 40, 50, 60, 75, 80, 100, 125, 150, 200, 250, 300, 400, 500, 600, 750, 800, 1000, 1250, 1500, 2000, 2500, 5000, 10000 };

        /// <summary>
        /// Is the first viewport of a sheet its paper view? Taken for one unless it is surely a view of the model: set to a drawing
        /// scale exactly, as add_viewport does. A wrong "blank sheet" would send Claude to repair a sheet that is fine, so in
        /// doubt the sheet counts as fine.
        /// </summary>
        public static bool IsPaperView(SheetViewport v)
        {
            if (v.Number == 1) return true;
            if (v.Height <= 0 || v.ViewHeight <= 0) return true;
            double ratio = v.ViewHeight / v.Height;
            return !Scales.Any(s => Math.Abs(ratio / s - 1) < 1e-6);
        }

        /// <summary>
        /// Does the paper view look past the paper? The tab then opens blank although everything is on the sheet (zoom_extents of
        /// 0.9.18 did it). Not for the sheet on screen: its view is the user's business and may not be stored yet.
        /// </summary>
        public static bool LooksAway(SheetViewport paperView, Box2 paper)
        {
            if (paperView.Number == 1 || paperView.Height <= 0 || paperView.ViewHeight <= 0 || paper.Height <= 0) return false;
            double h = paperView.ViewHeight / 2, w = h * paperView.Width / paperView.Height;
            var seen = new Box2(paperView.ViewCenterX - w, paperView.ViewCenterY - h, paperView.ViewCenterX + w, paperView.ViewCenterY + h);
            return !seen.Touches(paper) || seen.Height > 20 * Math.Max(paper.Height, paper.Width);
        }

        /// <summary>Viewports in the order the sheet holds them; paper = the paper in sheet units, null = not known.</summary>
        public static string Judge(IReadOnlyList<SheetViewport> viewports, Box2? paper = null)
        {
            if (viewports == null || viewports.Count == 0) return Unopened;
            if (!IsPaperView(viewports[0])) return NoPaperView;
            if (viewports.Skip(1).Any(v => !v.On)) return ViewportOff;
            return paper.HasValue && LooksAway(viewports[0], paper.Value) ? ViewAway : Ok;
        }

        /// <summary>Views of the model on the sheet: all but the paper view.</summary>
        public static int ModelViewports(IReadOnlyList<SheetViewport> viewports)
        {
            if (viewports == null || viewports.Count == 0) return 0;
            return viewports.Count - (IsPaperView(viewports[0]) ? 1 : 0);
        }

        // ------------------------------------------------------------------ the paper and what is drawn on it

        /// <summary>
        /// The paper in sheet units; (0,0) of a sheet is the corner of its printable area, moved by the plot origin (originX, originY).
        /// mediaW / mediaH and the margins are those of the media, before the page is turned; turn = 0, 90, 180 or 270 degrees
        /// counterclockwise (PlotRotation).
        /// </summary>
        public static Box2 Paper(double mediaW, double mediaH, double left, double bottom, double right, double top, int turn, double originX = 0, double originY = 0)
        {
            Box2 At(double x, double y, double w, double h) => new Box2(-x - originX, -y - originY, w - x - originX, h - y - originY);
            switch (turn)
            {
                case 90: return At(bottom, right, mediaH, mediaW);
                case 180: return At(right, top, mediaW, mediaH);
                case 270: return At(top, left, mediaH, mediaW);
                default: return At(left, bottom, mediaW, mediaH);
            }
        }

        /// <summary>
        /// AutoCAD's own LIMMIN / LIMMAX of a sheet against <see cref="Paper"/>. null = AutoCAD has not worked them out yet: a sheet
        /// just made keeps those of its template (0,0 to 12,9 of an inch one) for a while.
        /// </summary>
        public static bool? LimitsAgree(Box2 paper, Box2 limits)
        {
            bool Near(double a, double b) => Math.Abs(a - b) < 1;
            bool sameSize = Near(paper.Width, limits.Width) && Near(paper.Height, limits.Height);
            bool turned = Near(paper.Width, limits.Height) && Near(paper.Height, limits.Width);
            if (!sameSize && !turned) return null;
            return sameSize && Near(paper.MinX, limits.MinX) && Near(paper.MinY, limits.MinY);
        }

        /// <summary>The margins of the media (left, bottom, right, top) as they lie on the turned page (see <see cref="Paper"/>).</summary>
        public static (double left, double bottom, double right, double top) TurnedMargins(double left, double bottom, double right, double top, int turn)
        {
            switch (turn)
            {
                case 90: return (bottom, right, top, left);
                case 180: return (right, top, left, bottom);
                case 270: return (top, left, bottom, right);
                default: return (left, bottom, right, top);
            }
        }

        /// <summary>
        /// The page to print on. The tab decides how it lies (a sheet that is wide on screen prints wide) unless the user says so;
        /// without a tab (model space) the media does. 0.9.18 turned a page that was wide already.
        /// </summary>
        public static (double w, double h) PageFor((double w, double h)? tab, (double w, double h)? media, bool? landscape, (double w, double h) otherwise)
        {
            var size = media ?? tab ?? otherwise;
            bool wide = landscape ?? (tab.HasValue && tab.Value.w != tab.Value.h ? tab.Value.w > tab.Value.h : size.w > size.h);
            return size.w != size.h && size.w > size.h != wide ? (size.h, size.w) : size;
        }

        /// <summary>
        /// Must the page be turned so it comes out as asked? "A3 (420 x 297)" means a landscape sheet, whether the media found is
        /// 420 x 297 or 297 x 420. 0.9.18 kept the turn of the template: a landscape A3 became a portrait page.
        /// </summary>
        public static bool TurnFor(double wantedW, double wantedH, double mediaW, double mediaH) => (wantedW > wantedH) != (mediaW > mediaH) && wantedW != wantedH;

        /// <summary>Something on the sheet lies beyond the paper.</summary>
        public const string OffPaper = "off_paper";
        /// <summary>What is on the sheet does not fit the page, but it would if the page were turned.</summary>
        public const string TurnPaper = "turn_paper";

        /// <summary>
        /// What is on the sheet was drawn from the corner of the paper, but the paper starts a margin further: a sheet without a
        /// printer has margins of 7.5 / 20 mm, so a frame at (10,10) of an A3 stuck out at the top.
        /// </summary>
        public const string ShiftPaper = "shift_paper";

        /// <summary>objects = the box around everything on the sheet, viewports included. A tolerance of half a percent of the page.</summary>
        public static string Fit(Box2 paper, Box2 objects)
        {
            double w = paper.Width, h = paper.Height, t = 0.005 * Math.Max(w, h);
            bool In(double x, double y, double width, double height) =>
                objects.MinX >= x - t && objects.MinY >= y - t && objects.MaxX <= x + width + t && objects.MaxY <= y + height + t;
            if (In(paper.MinX, paper.MinY, w, h)) return Ok;
            if (In(0, 0, w, h)) return ShiftPaper;
            return In(0, 0, h, w) || In(paper.MinX, paper.MinY, h, w) ? TurnPaper : OffPaper;
        }

        /// <summary>For Claude: what is wrong with the sheet and what to do; null when nothing is.</summary>
        public static string Explain(string verdict)
        {
            switch (verdict)
            {
                case NoPaperView:
                    return "The sheet has no paper view, so AutoCAD shows it blank. Call repair_layouts for it, then look with capture_view {\"layout\": name}.";
                case ViewportOff:
                    return "A viewport of the sheet is switched off and shows an empty frame. If the user did not switch it off, call repair_layouts for it.";
                case ViewAway:
                    return "The tab of the sheet opens zoomed to a place far from the paper and looks blank, although the sheet itself is fine. repair_layouts puts the view back.";
                case TurnPaper:
                    return "The page is turned the wrong way: what is drawn on the sheet sticks out, and would fit the turned page. Ask the user, then repair_layouts with \"fix_paper\": true (it changes the page setup of the sheet).";
                case ShiftPaper:
                    return "The paper lies a margin away from what is drawn on the sheet, so one side sticks out. Ask the user, then repair_layouts with \"fix_paper\": true (it changes the plot offset of the sheet, not the drawing).";
                case OffPaper:
                    return "Part of what is on the sheet lies outside the paper and will not print. On a sheet this chat made: move or resize it to fit paper_min / paper_max. On the user's own sheet it may be meant (notes beside the paper): mention it only when it matters.";
                default:
                    return null;
            }
        }
    }
}
