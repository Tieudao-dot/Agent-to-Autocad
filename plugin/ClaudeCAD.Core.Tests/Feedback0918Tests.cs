using System;
using System.IO;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>Feedback on 0.9.18: blank sheets (FB-1), pictures of a sheet and of a base drawing (FB-2, FB-5), palette (FB-4, FB-5).</summary>
    public class Feedback0918Tests
    {
        private static SheetViewport Paper(int number = -1) => new SheetViewport
            { CenterX = 210, CenterY = 148.5, Width = 462, Height = 326.7, ViewCenterX = 210, ViewCenterY = 148.5, ViewHeight = 326.7, On = true, Number = number };

        private static SheetViewport Model(bool on = true, double scale = 100) => new SheetViewport
            { CenterX = 200, CenterY = 150, Width = 300, Height = 230, ViewCenterX = 6000, ViewCenterY = 4500, ViewHeight = 230 * scale, On = on, Number = -1 };

        [Fact]
        public void A_sheet_whose_first_viewport_looks_at_the_model_is_the_blank_one()
        {
            Assert.Equal(SheetRules.NoPaperView, SheetRules.Judge(new[] { Model() }));
            Assert.Equal(SheetRules.NoPaperView, SheetRules.Judge(new[] { Model(), Model() }));
            Assert.Equal(SheetRules.Ok, SheetRules.Judge(new[] { Paper(), Model() }));
            Assert.Equal(SheetRules.Ok, SheetRules.Judge(new[] { Paper() }));
            Assert.Equal(SheetRules.Unopened, SheetRules.Judge(new SheetViewport[0]));
            Assert.Contains("repair_layouts", SheetRules.Explain(SheetRules.NoPaperView));
            Assert.Null(SheetRules.Explain(SheetRules.Ok));
            Assert.Null(SheetRules.Explain(SheetRules.Unopened));
        }

        [Fact]
        public void Viewports_are_counted_without_the_paper_view_only_when_there_is_one()
        {
            Assert.Equal(0, SheetRules.ModelViewports(new SheetViewport[0]));
            Assert.Equal(0, SheetRules.ModelViewports(new[] { Paper() }));
            Assert.Equal(1, SheetRules.ModelViewports(new[] { Paper(), Model() }));
            Assert.Equal(1, SheetRules.ModelViewports(new[] { Model() })); // 0.9.18 answered 0
        }

        [Fact]
        public void A_switched_off_viewport_is_reported_the_paper_view_is_not()
        {
            Assert.Equal(SheetRules.ViewportOff, SheetRules.Judge(new[] { Paper(), Model(), Model(on: false) }));
            var off = Paper();
            off.On = false;
            Assert.Equal(SheetRules.Ok, SheetRules.Judge(new[] { off, Model() }));
        }

        [Fact]
        public void A_tab_that_opens_far_from_the_paper_is_reported()
        {
            var paper = new Box2(0, 0, 420, 297);
            Assert.Equal(SheetRules.Ok, SheetRules.Judge(new[] { Paper(), Model() }, paper));
            var away = Paper();                                              // zoom_extents of 0.9.18: the extents of the model
            away.ViewCenterX = 25000;
            away.ViewCenterY = 18000;
            away.ViewHeight = 20011.7;
            Assert.Equal(SheetRules.ViewAway, SheetRules.Judge(new[] { away, Model() }, paper));
            Assert.Equal(SheetRules.ViewportOff, SheetRules.Judge(new[] { away, Model(on: false) }, paper));
            Assert.Equal(SheetRules.Ok, SheetRules.Judge(new[] { away, Model() }));          // paper size not known
            away.ViewCenterX = away.ViewCenterY = 0;                         // the paper is in it, as a dot
            Assert.Equal(SheetRules.ViewAway, SheetRules.Judge(new[] { away }, paper));
            away.Number = 1;                                                 // the user is looking at it right now
            Assert.Equal(SheetRules.Ok, SheetRules.Judge(new[] { away }, paper));
            var close = Paper();                                             // zoomed in on the title block
            close.ViewHeight = 41.3;
            close.ViewCenterX = 380;
            close.ViewCenterY = 20;
            Assert.Equal(SheetRules.Ok, SheetRules.Judge(new[] { close, Model() }, paper));
            Assert.Contains("repair_layouts", SheetRules.Explain(SheetRules.ViewAway));
        }

        [Fact]
        public void The_page_comes_out_as_asked()
        {
            Assert.False(SheetRules.TurnFor(420, 297, 420, 297));            // landscape asked, landscape media: not turned (0.9.18 kept 90 degrees)
            Assert.True(SheetRules.TurnFor(420, 297, 297, 420));             // only the portrait media found
            Assert.False(SheetRules.TurnFor(297, 420, 297, 420));
            Assert.True(SheetRules.TurnFor(297, 420, 420, 297));
            Assert.False(SheetRules.TurnFor(300, 300, 420, 297));
        }

        [Fact]
        public void The_pdf_page_lies_as_the_tab_does()
        {
            (double, double) a3 = (420, 297), up = (297, 420);
            Assert.Equal(a3, SheetRules.PageFor(a3, null, null, a3));
            Assert.Equal(up, SheetRules.PageFor(up, null, null, a3));
            Assert.Equal(a3, SheetRules.PageFor(a3, null, true, a3));          // landscape asked of a landscape sheet: nothing to turn
            Assert.Equal(up, SheetRules.PageFor(a3, null, false, a3));
            Assert.Equal(up, SheetRules.PageFor(up, a3, null, a3));            // the media is named the wide way, the sheet is upright
            Assert.Equal((841, 594), SheetRules.PageFor(a3, (841, 594), null, a3));
            Assert.Equal(a3, SheetRules.PageFor(null, null, null, a3));        // model space
            Assert.Equal(up, SheetRules.PageFor(null, up, null, a3));
            Assert.Equal(a3, SheetRules.PageFor(null, up, true, a3));
        }

        [Fact]
        public void The_paper_is_turned_with_its_margins()
        {
            Box2 P(int turn) => SheetRules.Paper(420, 297, 5, 6, 7, 8, turn); // left, bottom, right, top
            void Is(Box2 b, double x0, double y0, double x1, double y1) => Assert.Equal((x0, y0, x1, y1), (b.MinX, b.MinY, b.MaxX, b.MaxY));
            Is(P(0), -5, -6, 415, 291);
            Is(P(90), -6, -7, 291, 413);
            Is(P(180), -7, -8, 413, 289);
            Is(P(270), -8, -5, 289, 415);
            // a sheet without a printer: margins 7.5 / 20; the plot origin brings the corner of the paper to (0,0)
            Is(SheetRules.Paper(420, 297, 7.5, 20, 7.5, 20, 0), -7.5, -20, 412.5, 277);
            Is(SheetRules.Paper(420, 297, 7.5, 20, 7.5, 20, 0, -7.5, -20), 0, 0, 420, 297);
        }

        [Fact]
        public void The_paper_is_where_autocad_says_it_is()
        {
            // read from the owner's drawing in AutoCAD 2024: a sheet made by 0.9.18, turned 90 degrees, LIMMIN -20,-7.5 LIMMAX 277,412.5
            var limits = new Box2(-20, -7.5, 277, 412.5);
            Assert.True(SheetRules.LimitsAgree(SheetRules.Paper(420, 297, 7.5, 20, 7.5, 20, 90), limits));
            Assert.False(SheetRules.LimitsAgree(SheetRules.Paper(420, 297, 7.5, 20, 7.5, 20, 0, -7.5, -20), limits));
            Assert.Null(SheetRules.LimitsAgree(SheetRules.Paper(420, 297, 7.5, 20, 7.5, 20, 0, -7.5, -20), new Box2(0, 0, 12, 9)));   // sheet just made
        }

        [Fact]
        public void A_frame_wider_than_the_page_is_reported()
        {
            var portrait = new Box2(0, 0, 297, 420);                         // the file of 24/12: page 297 x 420, frame 400 x 277
            var frame = new Box2(10, 10, 410, 287);
            Assert.Equal(SheetRules.TurnPaper, SheetRules.Fit(portrait, frame));
            Assert.Equal(SheetRules.Ok, SheetRules.Fit(new Box2(0, 0, 420, 297), frame));
            Assert.Equal(SheetRules.Ok, SheetRules.Fit(new Box2(0, 0, 420, 297), new Box2(0, 0, 420, 297)));
            Assert.Equal(SheetRules.Ok, SheetRules.Fit(new Box2(-5, -5, 415, 292), new Box2(-6, -6, 416, 293)));   // a frame on the edge of the paper
            // the real sheets of 24/12, without a printer: turned, then still a margin off
            Assert.Equal(SheetRules.TurnPaper, SheetRules.Fit(SheetRules.Paper(420, 297, 7.5, 20, 7.5, 20, 90), frame));
            Assert.Equal(SheetRules.ShiftPaper, SheetRules.Fit(SheetRules.Paper(420, 297, 7.5, 20, 7.5, 20, 0), frame));
            Assert.Equal(SheetRules.Ok, SheetRules.Fit(SheetRules.Paper(420, 297, 7.5, 20, 7.5, 20, 0, -7.5, -20), frame));
            Assert.Contains("fix_paper", SheetRules.Explain(SheetRules.ShiftPaper));
            Assert.Equal(SheetRules.OffPaper, SheetRules.Fit(new Box2(0, 0, 420, 297), new Box2(10, 10, 600, 287)));
            Assert.Equal(SheetRules.OffPaper, SheetRules.Fit(portrait, new Box2(-80, 10, 320, 287)));               // turning does not help
            Assert.Contains("Ask the user", SheetRules.Explain(SheetRules.TurnPaper));
            Assert.NotNull(SheetRules.Explain(SheetRules.OffPaper));
        }

        [Fact]
        public void The_paper_view_is_recognised()
        {
            Assert.True(SheetRules.IsPaperView(Paper()));
            Assert.False(SheetRules.IsPaperView(Model()));
            Assert.False(SheetRules.IsPaperView(Model(scale: 50)));
            var onScreen = Model();
            onScreen.Number = 1;                                             // the sheet on screen says so itself
            Assert.True(SheetRules.IsPaperView(onScreen));
            // the user zoomed or panned in the sheet, or zoom_extents of 0.9.18 threw its view to the model: still the paper view
            var zoomed = Paper();
            zoomed.ViewHeight *= 0.3713;
            zoomed.ViewCenterX = 40;
            Assert.True(SheetRules.IsPaperView(zoomed));
            zoomed.ViewHeight = zoomed.Height * 137.62;
            zoomed.ViewCenterX = 25000;
            Assert.True(SheetRules.IsPaperView(zoomed));
            Assert.True(SheetRules.IsPaperView(new SheetViewport()));        // nothing known: not reported as blank
        }

        [Fact]
        public void Only_what_can_be_seen_is_drawn()
        {
            var window = new Box2(0, 0, 10000, 7000);
            Assert.True(CaptureRules.Visible(new Box2(100, 100, 900, 100), window, 10));        // a horizontal line has no height
            Assert.True(CaptureRules.Visible(new Box2(-50000, 50, 50000, 60), window, 10));     // crosses the window
            Assert.False(CaptureRules.Visible(new Box2(10001, 0, 12000, 500), window, 10));     // beside it
            Assert.False(CaptureRules.Visible(new Box2(100, 100, 104, 104), window, 10));       // under half a pixel
            Assert.True(CaptureRules.Visible(new Box2(100, 100, 104, 104), window, 1));         // the same object, closer
        }

        [Fact]
        public void Picture_size_and_viewport_place_on_the_sheet()
        {
            CaptureRules.PixelSize(420, 297, 1024, out var pw, out var ph);
            Assert.Equal((1024, 724), (pw, ph));
            CaptureRules.PixelSize(100, 100000, 1024, out pw, out ph);
            Assert.Equal((64, 1024), (pw, ph));

            var sheet = new Box2(0, 0, 400, 200);
            Assert.True(CaptureRules.PixelRect(new Box2(100, 50, 300, 150), sheet, 800, 400, out var x, out var y, out var w, out var h));
            Assert.Equal((200, 100, 400, 200), (x, y, w, h));
            Assert.True(CaptureRules.PixelRect(new Box2(0, 150, 100, 200), sheet, 800, 400, out x, out y, out w, out h));
            Assert.Equal((0, 0), (x, y));                                                       // top left of the sheet = top left of the picture
            Assert.False(CaptureRules.PixelRect(new Box2(500, 0, 600, 100), sheet, 800, 400, out _, out _, out _, out _));
        }

        [Fact]
        public void The_sheet_window_is_the_paper_unless_objects_sit_just_outside()
        {
            var paper = new Box2(0, 0, 420, 297);
            var w = CaptureRules.SheetWindow(paper, new Box2(10, 10, 410, 287), out var outside);
            Assert.False(outside);
            Assert.InRange(w.Width, 420, 440);
            w = CaptureRules.SheetWindow(paper, new Box2(10, 10, 600, 287), out outside);
            Assert.True(outside);
            Assert.InRange(w.Width, 600, 630);
            w = CaptureRules.SheetWindow(paper, new Box2(10, 10, 90000, 287), out outside);      // one object far away
            Assert.True(outside);
            Assert.InRange(w.Width, 420, 440);
            w = CaptureRules.SheetWindow(null, null, out outside);
            Assert.True(w.Width > 0 && w.Height > 0);
        }

        [Fact]
        public void Long_or_slow_answers_are_redrawn_less_often()
        {
            Assert.Equal(150, RenderPace.NextMs(0, 0));
            Assert.Equal(150, RenderPace.NextMs(500, 5));
            Assert.Equal(400, RenderPace.NextMs(500, 50));
            Assert.True(RenderPace.NextMs(8000, 1) > RenderPace.NextMs(3000, 1));
            Assert.Equal(RenderPace.SlowMs, RenderPace.NextMs(500, 5000));
            Assert.Equal(150, RenderPace.NextMs(500, double.NaN));
        }

        [Fact]
        public void The_palette_state_is_kept_between_two_starts()
        {
            var dir = Path.Combine(Path.GetTempPath(), "claudecad-palette-" + Guid.NewGuid().ToString("N"));
            var file = Path.Combine(dir, "palette.open");
            try
            {
                Assert.False(PaletteMemory.WasOpen(file));
                PaletteMemory.Set(false, file);          // nothing there yet: no error
                PaletteMemory.Set(true, file);
                PaletteMemory.Set(true, file);
                Assert.True(PaletteMemory.WasOpen(file));
                PaletteMemory.Set(false, file);
                Assert.False(PaletteMemory.WasOpen(file));
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

            Assert.True(PaletteMemory.ShouldReopen(true, true, false));
            Assert.False(PaletteMemory.ShouldReopen(false, true, false));
            Assert.False(PaletteMemory.ShouldReopen(true, false, false));
            Assert.False(PaletteMemory.ShouldReopen(true, true, true));
        }

        [Fact]
        public void The_reopen_setting_is_on_by_default_and_saved()
        {
            Assert.True(PaletteSettings.FromJson("{}").ReopenPalette);
            var s = new PaletteSettings { ReopenPalette = false };
            Assert.False(s.Clone().ReopenPalette);
        }
    }
}
