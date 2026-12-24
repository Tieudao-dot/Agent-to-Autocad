using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using Autodesk.AutoCAD.Runtime;
using ClaudeCAD.Plugin.Core;
using Exception = System.Exception;
using Viewport = Autodesk.AutoCAD.DatabaseServices.Viewport;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>
    /// While one off-screen picture is drawn, leaves out what it cannot show: objects outside the window or smaller than a pixel,
    /// layers hidden in a viewport, and - what cost 9-13 s per picture in 0.9.18 - the rest of an attached base drawing. An xref
    /// is one object for AutoCAD, drawn whole or not at all; here its contents are drawn one by one, only those in the window.
    /// After the time limit nothing more is drawn. Lives for one picture on the main thread; nothing in the drawing changes and
    /// the user's own view is not redrawn meanwhile.
    /// </summary>
    internal sealed class VisibleOnly : DrawableOverrule
    {
        private const int MaxDepth = 4;

        private readonly Transaction _tr;
        private readonly Box2 _window;
        private readonly double _unitsPerPixel;
        private readonly int _limitMs;
        private readonly Stopwatch _clock = new Stopwatch();
        private readonly HashSet<ObjectId> _skip = new HashSet<ObjectId>();
        private readonly HashSet<ObjectId> _xrefs = new HashSet<ObjectId>();
        private readonly HashSet<ObjectId> _hiddenLayers;
        private readonly Dictionary<ObjectId, bool> _isXref = new Dictionary<ObjectId, bool>();
        private HashSet<string> _hiddenNames;
        private bool _overrulingBefore;

        /// <summary>Objects of the space itself left in the picture (the contents of xrefs not counted).</summary>
        public int Shown { get; private set; }
        public int DrawnInXrefs { get; private set; }
        /// <summary>The time limit was reached: the picture lacks objects it should show.</summary>
        public bool Cut { get; private set; }

        /// <summary>Not worth the detour for a small drawing without a base: AutoCAD draws the space as always.</summary>
        public bool Needed => _xrefs.Count > 0 || _hiddenLayers.Count > 0 || _skip.Count > 300;

        public VisibleOnly(Transaction tr, BlockTableRecord space, Box2 window, double unitsPerPixel, int limitMs, IEnumerable<ObjectId> hiddenLayers)
        {
            _tr = tr;
            _window = window;
            _unitsPerPixel = unitsPerPixel;
            _limitMs = limitMs;
            _hiddenLayers = new HashSet<ObjectId>(hiddenLayers ?? Enumerable.Empty<ObjectId>());
            var sw = Stopwatch.StartNew();
            foreach (ObjectId id in space)
            {
                if (!(tr.GetObject(id, OpenMode.ForRead) is Entity e)) continue;
                if (e is Viewport) { _skip.Add(id); continue; }   // the sheet picture draws them itself
                if (e is BlockReference br && Expandable(br)) { _xrefs.Add(id); continue; }
                // a huge drawing: what is not looked at yet is simply drawn
                if (sw.ElapsedMilliseconds < limitMs / 2)
                {
                    var x = EntityInfo.Extents(e);
                    if (x.HasValue && !CaptureRules.Visible(Flat(x.Value), window, unitsPerPixel)) { _skip.Add(id); continue; }
                }
                Shown++;
            }
        }

        internal static Box2 Flat(Extents3d x) => new Box2(x.MinPoint.X, x.MinPoint.Y, x.MaxPoint.X, x.MaxPoint.Y);

        /// <summary>A loaded xref whose contents can be drawn one by one. A clipped one (XCLIP) is left to AutoCAD.</summary>
        private bool Expandable(BlockReference br)
        {
            if (!_isXref.TryGetValue(br.BlockTableRecord, out bool xref))
            {
                var btr = (BlockTableRecord)_tr.GetObject(br.BlockTableRecord, OpenMode.ForRead);
                xref = (btr.IsFromExternalReference || btr.IsFromOverlayReference) && !btr.IsUnloaded && btr.IsResolved;
                _isXref[br.BlockTableRecord] = xref;
            }
            if (!xref) return false;
            if (br.ExtensionDictionary.IsNull) return true;
            return !((DBDictionary)_tr.GetObject(br.ExtensionDictionary, OpenMode.ForRead)).Contains("ACAD_FILTER");
        }

        public void Start()
        {
            _clock.Restart();
            SetCustomFilter();
            AddOverrule(GetClass(typeof(Entity)), this, false);
            _overrulingBefore = Overruling;
            Overruling = true;
        }

        public void Stop()
        {
            try { Overruling = _overrulingBefore; }
            finally { RemoveOverrule(GetClass(typeof(Entity)), this); }
        }

        private bool TimeUp()
        {
            if (_clock.ElapsedMilliseconds < _limitMs) return false;
            Cut = true;
            return true;
        }

        // AutoCAD calls the two methods below while it draws: an exception must never leave them

        public override bool IsApplicable(RXObject subject)
        {
            try
            {
                if (!(subject is Entity e) || e.ObjectId.IsNull) return false;
                return _skip.Contains(e.ObjectId) || _xrefs.Contains(e.ObjectId)
                    || (_hiddenLayers.Count > 0 && _hiddenLayers.Contains(e.LayerId))
                    || _clock.ElapsedMilliseconds >= _limitMs;
            }
            catch (Exception) { return false; }
        }

        /// <summary>true = drawn completely: AutoCAD adds nothing of its own.</summary>
        public override bool WorldDraw(Drawable drawable, WorldDraw wd)
        {
            try
            {
                var e = (Entity)drawable;
                if (_xrefs.Contains(e.ObjectId))
                {
                    if (!(_hiddenLayers.Count > 0 && _hiddenLayers.Contains(e.LayerId)) && !LayerHidden(e, null)) DrawContents((BlockReference)e, wd, _window, _unitsPerPixel, 1);
                }
                else if (!_skip.Contains(e.ObjectId) && !_hiddenLayers.Contains(e.LayerId)) TimeUp();
            }
            catch (Exception ex) { Logger.Warn("capture: xref not drawn: " + ex.Message); }
            return true;
        }

        private void DrawContents(BlockReference br, WorldDraw wd, Box2 window, double unitsPerPixel, int depth)
        {
            var btr = (BlockTableRecord)_tr.GetObject(br.BlockTableRecord, OpenMode.ForRead);
            var m = br.BlockTransform;
            double scale = Vector3d.XAxis.TransformBy(m).Length;
            if (scale <= 0) return;
            var inside = Transform(window, m.Inverse());
            unitsPerPixel /= scale;
            wd.Geometry.PushModelTransform(m);
            try
            {
                foreach (var id in InDrawOrder(btr))
                {
                    if (TimeUp()) return;
                    try
                    {
                        if (id.IsErased || !(_tr.GetObject(id, OpenMode.ForRead) is Entity e) || !e.Visible || LayerHidden(e, btr.Name)) continue;
                        if (e is AttributeDefinition) continue;
                        if (e is BlockReference nested && Expandable(nested))
                        {
                            if (depth < MaxDepth) DrawContents(nested, wd, inside, unitsPerPixel, depth + 1);
                            continue;
                        }
                        var x = EntityInfo.Extents(e);
                        if (x.HasValue && !CaptureRules.Visible(Flat(x.Value), inside, unitsPerPixel)) continue;
                        wd.Geometry.Draw(e);
                        DrawnInXrefs++;
                    }
                    catch (Exception) { }   // one odd object does not spoil the rest of the base
                }
            }
            finally { wd.Geometry.PopModelTransform(); }
        }

        private IEnumerable<ObjectId> InDrawOrder(BlockTableRecord btr)
        {
            try
            {
                if (!btr.DrawOrderTableId.IsNull)
                    return ((DrawOrderTable)_tr.GetObject(btr.DrawOrderTableId, OpenMode.ForRead)).GetFullDrawOrder(0).Cast<ObjectId>();
            }
            catch (Exception) { }
            return btr.Cast<ObjectId>();
        }

        /// <summary>Off or frozen, in the drawing or in this viewport. The layers of an xref are "FILE|LAYER" in the drawing.</summary>
        private bool LayerHidden(Entity e, string xref)
        {
            if (_hiddenNames == null)
            {
                _hiddenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var lt = (LayerTable)_tr.GetObject(e.Database.LayerTableId, OpenMode.ForRead);
                foreach (ObjectId id in lt)
                {
                    var l = (LayerTableRecord)_tr.GetObject(id, OpenMode.ForRead);
                    if (l.IsOff || l.IsFrozen || _hiddenLayers.Contains(id)) _hiddenNames.Add(l.Name);
                }
            }
            if (_hiddenNames.Count == 0) return false;
            string name = e.Layer;
            return _hiddenNames.Contains(name) || (xref != null && _hiddenNames.Contains(xref + "|" + name));
        }

        /// <summary>Box around a rectangle after a transformation.</summary>
        internal static Box2 Transform(Box2 b, Matrix3d m)
        {
            var c = new[] { new Point3d(b.MinX, b.MinY, 0), new Point3d(b.MaxX, b.MinY, 0), new Point3d(b.MaxX, b.MaxY, 0), new Point3d(b.MinX, b.MaxY, 0) }
                .Select(p => p.TransformBy(m)).ToList();
            return new Box2(c.Min(p => p.X), c.Min(p => p.Y), c.Max(p => p.X), c.Max(p => p.Y));
        }
    }
}
