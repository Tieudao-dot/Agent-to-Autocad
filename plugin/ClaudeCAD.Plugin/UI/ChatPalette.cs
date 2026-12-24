using System;
using System.Drawing;
using Autodesk.AutoCAD.Windows;

namespace ClaudeCAD.Plugin.UI
{
    /// <summary>The dockable ClaudeCAD palette (opened with CLAUDECHAT).</summary>
    public sealed partial class ChatPalette
    {
        private static readonly Guid PaletteGuid = new Guid("6F1B2C9A-3D4E-4B7A-9C51-2E8F0A6D7B13");
        private const int MinWidth = 300;
        private const int FullMinHeight = 400;
        /// <summary>Toolbar row + status line + one-line input + send row, plus the palette's own title bar.</summary>
        private const int CompactHeight = 170;

        private PaletteSet _ps;
        private Size _fullSize;

        public ChatControl Control { get; } = new ChatControl();

        public ChatPalette()
        {
            Control.CompactChanged += OnCompactChanged;
        }

        /// <summary>focus: put the caret in the input box; false when the palette opens by itself (AutoCAD keeps the keyboard).</summary>
        public void Show(bool focus = true)
        {
            if (_ps == null)
            {
                _ps = new PaletteSet("ClaudeCAD", "CLAUDECHAT", PaletteGuid)
                {
                    Style = PaletteSetStyles.ShowPropertiesMenu | PaletteSetStyles.ShowAutoHideButton | PaletteSetStyles.ShowCloseButton,
                    MinimumSize = new Size(MinWidth, FullMinHeight),
                    DockEnabled = DockSides.Left | DockSides.Right,
                };
                _ps.AddVisual("Chat", Control);
                try
                {
                    // the palette's icon (rolled-up title bar, palette tabs) in both AutoCAD themes
                    _ps.DarkThemedIcon = StatusTray.GlyphIcon(true);
                    _ps.LightThemedIcon = StatusTray.GlyphIcon(false);
                }
                catch (Exception ex)
                {
                    Core.Logger.Warn("palette icon not set: " + ex.Message);
                }
                _ps.KeepFocus = true;
                _ps.Size = new Size(380, 640);
                _ps.StateChanged += OnStateChanged;
            }
            _ps.Visible = true;
            Core.PaletteMemory.Set(true);
            if (focus) Control.FocusInput();
        }

        private System.Windows.Forms.Timer _closed;

        /// <summary>
        /// Remembers that the user closed the palette, so it stays closed at the next start (FB-4). AutoCAD also hides palettes
        /// when the last drawing closes and while it exits: only a palette still hidden a moment later, with a drawing open, was
        /// closed by the user.
        /// </summary>
        private void OnStateChanged(object sender, PaletteSetStateEventArgs e)
        {
            try
            {
                if (e.NewState == StateEventIndex.Show) { _closed?.Stop(); Core.PaletteMemory.Set(true); return; }
                if (e.NewState != StateEventIndex.Hide) return;
                if (_closed == null)
                {
                    _closed = new System.Windows.Forms.Timer { Interval = 3000 };
                    _closed.Tick += (s, a) =>
                    {
                        _closed.Stop();
                        try { if (!Visible && Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument != null) Core.PaletteMemory.Set(false); }
                        catch (Exception ex) { Core.Logger.Warn("palette state unreadable: " + ex.Message); }
                    };
                }
                _closed.Stop();
                _closed.Start();
            }
            catch (Exception ex) { Core.Logger.Warn("palette state change: " + ex.Message); }
        }

        /// <summary>AutoCAD is closing: hiding the palette now says nothing about the user.</summary>
        public void StopWatching()
        {
            try
            {
                if (_ps != null) _ps.StateChanged -= OnStateChanged;
                _closed?.Dispose();
                _closed = null;
            }
            catch (Exception ex) { Core.Logger.Warn("palette watch not stopped: " + ex.Message); }
        }

        public bool Visible => _ps != null && _ps.Visible;

        /// <summary>
        /// The user can see the chat right now: the palette is open and not rolled up (auto-hide).
        /// False means a finished turn should be reported somewhere else (the status bar bubble).
        /// </summary>
        public bool InView
        {
            get
            {
                if (_ps == null) return false;
                try { return _ps.Visible && !_ps.RolledUp; }
                catch { return _ps.Visible; } // RolledUp is not readable for every docking state
            }
        }

        /// <summary>Gives the palette window the keyboard focus (after picking in the drawing).</summary>
        public void FocusInput()
        {
            try { _ps?.Activate(0); } catch { }
            Control.FocusInput();
        }

        /// <summary>
        /// Compact mode shrinks the palette where it stands. A floating palette gets a low height and its
        /// old height back on expand; a docked one keeps its column (AutoCAD owns that size) and only the
        /// content collapses.
        /// </summary>
        private void OnCompactChanged(bool compact)
        {
            if (_ps == null) return;
            try
            {
                bool floating = _ps.Dock == DockSides.None;
                if (compact)
                {
                    _fullSize = _ps.Size;
                    _ps.MinimumSize = new Size(MinWidth, CompactHeight);
                    if (floating) _ps.Size = new Size(_ps.Size.Width, CompactHeight);
                }
                else
                {
                    _ps.MinimumSize = new Size(MinWidth, FullMinHeight);
                    if (floating)
                    {
                        int height = Math.Max(FullMinHeight, _fullSize.Height > 0 ? _fullSize.Height : 640);
                        _ps.Size = new Size(_ps.Size.Width, height);
                    }
                }
            }
            catch (Exception ex)
            {
                // Sizing is cosmetic: the content already collapsed / expanded inside the control.
                Core.Logger.Warn("palette resize failed: " + ex.Message);
            }
        }
    }
}
