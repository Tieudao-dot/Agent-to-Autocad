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

        /// <summary>The paper view is always 1:1 and centred on itself; a model viewport has a scale or looks elsewhere.</summary>
        public static bool IsPaperView(SheetViewport v)
        {
            if (v.Number == 1) return true;
            if (v.Height <= 0 || v.ViewHeight <= 0) return false;
            double size = Math.Max(v.Width, v.Height);
            return Math.Abs(v.ViewHeight / v.Height - 1) < 0.01
                && Math.Abs(v.ViewCenterX - v.CenterX) < 0.01 * size
                && Math.Abs(v.ViewCenterY - v.CenterY) < 0.01 * size;
        }

        /// <summary>Viewports in the order the sheet holds them.</summary>
        public static string Judge(IReadOnlyList<SheetViewport> viewports)
        {
            if (viewports == null || viewports.Count == 0) return Unopened;
            if (!IsPaperView(viewports[0])) return NoPaperView;
            return viewports.Skip(1).Any(v => !v.On) ? ViewportOff : Ok;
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
                default:
                    return null;
            }
        }
    }
}
