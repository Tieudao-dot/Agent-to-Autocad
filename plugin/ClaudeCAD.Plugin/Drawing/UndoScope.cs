using System;
using Autodesk.AutoCAD.ApplicationServices;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>
    /// Groups every change made during one chat turn into a single undo group so
    /// that typing U once reverts the whole turn (spec §4, §10, acceptance #8).
    ///
    /// Mechanism: AcadDocument.StartUndoMark()/EndUndoMark() (the COM equivalent of
    /// UNDO BEGIN / UNDO END). The group is opened lazily right before the first
    /// write of the turn — never for read-only turns, otherwise an empty group would
    /// sit on top of the undo stack and the next U would "undo nothing". It is closed
    /// when the turn ends (turn_end, cancel, disconnect, error).
    /// Each tool call still uses its own DocumentLock + Transaction; AutoCAD nests
    /// those per-lock undo records inside the open group.
    /// All methods must run on the AutoCAD main thread.
    /// </summary>
    public sealed class UndoScope
    {
        private Document _doc;
        private Document _failed;     // StartUndoMark hỏng ở lượt này
        private Document _unclosed;   // EndUndoMark hỏng: thử lại lúc AutoCAD rảnh

        public bool IsOpen => _doc != null;

        /// <summary>The turn's group was just opened: what the handler changes belongs to the group.</summary>
        public event Action<Document> Started;

        /// <summary>
        /// The group could not be opened, so what this turn wrote lies loose on the undo stack: one U does not revert it. Not retried within the
        /// turn, a group opened half-way would make "Hoàn tác lượt này" revert only the second half. Cleared by End().
        /// </summary>
        public bool Ungrouped => _failed != null;

        /// <summary>The document whose group is open (null when closed).</summary>
        public Document Document => _doc;

        public void EnsureStarted(Document doc)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
            if (_doc == doc) return;
            if (_failed == doc) return;
            if (_doc != null) End(); // different drawing: close the old group first
            if (_unclosed != null) CloseLeftOpen();

            try
            {
                using (doc.LockDocument())
                {
                    dynamic acadDoc = doc.GetAcadDocument();
                    acadDoc.StartUndoMark();
                }
                _doc = doc;
                Logger.Info("Undo group opened for " + SafeName(doc));
                Started?.Invoke(doc);
            }
            catch (Exception ex)
            {
                // Not fatal: the turn still works, it just needs several U to revert.
                Logger.Error("StartUndoMark failed; turn will not be grouped", ex);
                _doc = null;
                _failed = doc;
            }
        }

        public void End()
        {
            var doc = _doc;
            _doc = _failed = null;
            if (doc == null) return;
            try { Close(doc); }
            catch (Exception ex)
            {
                // a group left open would swallow the user's own edits: the next U would then revert them together with this turn
                Logger.Error("EndUndoMark failed; retried when AutoCAD is idle", ex);
                _unclosed = doc;
                _tries = 0;
                Application.Idle -= OnIdle;
                Application.Idle += OnIdle;
            }
        }

        private int _tries;

        private void OnIdle(object sender, EventArgs e)
        {
            if (_unclosed == null || CloseLeftOpen() || ++_tries >= 200) Application.Idle -= OnIdle;
        }

        private bool CloseLeftOpen()
        {
            var doc = _unclosed;
            try { if (doc != null) Close(doc); }
            catch (Exception ex)
            {
                if (_tries == 0) Logger.Warn("undo group still open: " + ex.Message);
                return false;
            }
            _unclosed = null;
            return true;
        }

        private static void Close(Document doc)
        {
            if (doc.IsDisposed) return;
            using (doc.LockDocument())
            {
                dynamic acadDoc = doc.GetAcadDocument();
                acadDoc.EndUndoMark();
            }
            Logger.Info("Undo group closed for " + SafeName(doc));
        }

        /// <summary>Forget the group without touching the document (document is being destroyed).</summary>
        public void Abandon(Document doc)
        {
            if (_doc == doc) _doc = null;
            if (_failed == doc) _failed = null;
            if (_unclosed == doc) _unclosed = null;
        }

        private static string SafeName(Document d)
        {
            try { return d.Name; } catch { return "(document)"; }
        }
    }
}
