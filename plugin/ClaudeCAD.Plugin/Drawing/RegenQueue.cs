using System;
using System.Diagnostics;
using System.Windows.Forms;
using Autodesk.AutoCAD.ApplicationServices;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>
    /// One REGEN for several changes in a row (FB-5, 0.9.18). Freezing five layers used to regenerate the whole drawing five times,
    /// and AutoCAD does not react during a regen. Now it runs once, when no request came for a moment (at most
    /// <see cref="MaxWaitMs"/> after the first one), and not in the middle of a command of the user. Main thread only.
    /// </summary>
    internal static class RegenQueue
    {
        private const int QuietMs = 400;
        private const int MaxWaitMs = 2000;
        private const int GiveUpMs = 60000;

        private static Timer _timer;
        private static Document _doc;
        private static readonly Stopwatch Since = new Stopwatch();

        public static void Request(Document doc)
        {
            if (_doc != null && _doc != doc) RunNow();
            if (_doc == null) Since.Restart();
            _doc = doc;
            if (_timer == null)
            {
                _timer = new Timer();
                _timer.Tick += (s, e) => OnTick();
            }
            _timer.Stop();
            _timer.Interval = (int)Math.Max(1, Math.Min(QuietMs, MaxWaitMs - Since.ElapsedMilliseconds));
            _timer.Start();
        }

        private static void OnTick()
        {
            try
            {
                if (_doc != null && !_doc.IsDisposed && !_doc.Editor.IsQuiescent && Since.ElapsedMilliseconds < GiveUpMs)
                {
                    _timer.Interval = QuietMs;   // the user is in a command: after it
                    return;
                }
            }
            catch (Exception ex) { Logger.Warn("regen: drawing state unreadable: " + ex.Message); }
            RunNow();
        }

        private static void RunNow()
        {
            _timer?.Stop();
            var doc = _doc;
            _doc = null;
            if (doc == null || doc.IsDisposed) return;
            try
            {
                var sw = Stopwatch.StartNew();
                MainThread.RunInAppContext(() => { using (doc.LockDocument()) doc.Editor.Regen(); });
                Logger.Info($"regen in {sw.ElapsedMilliseconds} ms");
            }
            catch (Exception ex) { Logger.Warn("regen failed: " + ex.Message); }
        }

        /// <summary>AutoCAD is closing: nothing runs any more.</summary>
        public static void Stop()
        {
            _doc = null;
            _timer?.Dispose();
            _timer = null;
        }
    }
}
