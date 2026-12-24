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
                default:
                    return null;
            }
        }
    }
}
