using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>
    /// Everything a tool handler needs: the document, its database and the one
    /// open transaction of the current request. Handlers never commit or abort —
    /// the dispatcher owns the transaction.
    /// </summary>
    public sealed class ToolContext
    {
        public Document Doc { get; }
        public Database Db { get; }
        public Editor Ed { get; }
        public Transaction Tr { get; internal set; }
        public bool Writable { get; }
        public ToolDispatcher Dispatcher { get; }

        /// <summary>Standard of the chat's skills (layer B); null = no standard, nothing enforced.</summary>
        public DrawingStandard Standard => Dispatcher?.Host?.Standard;

        /// <summary>Set by handlers that changed the display; the dispatcher regens once at the end.</summary>
        public bool NeedsRegen { get; set; }

        /// <summary>Viewports added by the request; after the commit the dispatcher makes sure they are switched on (FB-1).</summary>
        internal List<(string layout, ObjectId id, Dictionary<string, object> result)> NewViewports { get; } = new List<(string, ObjectId, Dictionary<string, object>)>();

        /// <summary>True while executing inside batch_execute.</summary>
        public bool InBatch { get; internal set; }

        /// <summary>Results of the batch calls run so far (snap references "@n"), null outside a batch.</summary>
        public List<object> BatchResults { get; internal set; }

        private BlockTableRecord _modelSpace;

        public ToolContext(Document doc, Transaction tr, bool writable, ToolDispatcher dispatcher)
        {
            Doc = doc;
            Db = doc.Database;
            Ed = doc.Editor;
            Tr = tr;
            Writable = writable;
            Dispatcher = dispatcher;
        }

        public BlockTableRecord ModelSpace
        {
            get
            {
                if (_modelSpace == null || _modelSpace.IsDisposed)
                {
                    var bt = (BlockTable)Tr.GetObject(Db.BlockTableId, OpenMode.ForRead);
                    _modelSpace = (BlockTableRecord)Tr.GetObject(bt[BlockTableRecord.ModelSpace],
                        Writable ? OpenMode.ForWrite : OpenMode.ForRead);
                }
                return _modelSpace;
            }
        }

        internal void ResetCache() => _modelSpace = null;

        /// <summary>
        /// Owner block of new entities: model space, or the paper space of a named
        /// layout (phase 2: drawing title blocks / notes on layouts).
        /// </summary>
        public BlockTableRecord SpaceFor(string layout)
        {
            if (string.IsNullOrEmpty(layout) || layout.Equals("Model", StringComparison.OrdinalIgnoreCase)) return ModelSpace;
            var dict = (DBDictionary)Tr.GetObject(Db.LayoutDictionaryId, OpenMode.ForRead);
            foreach (DBDictionaryEntry e in dict)
            {
                if (!e.Key.Equals(layout, StringComparison.OrdinalIgnoreCase)) continue;
                var lo = (Layout)Tr.GetObject(e.Value, OpenMode.ForRead);
                return (BlockTableRecord)Tr.GetObject(lo.BlockTableRecordId, Writable ? OpenMode.ForWrite : OpenMode.ForRead);
            }
            throw new ToolException(ErrorCodes.InvalidParams, $"Không có layout '{layout}'. Gọi list_layouts, hoặc create_layout trước.");
        }

        public void RequireWritable(string tool)
        {
            if (!Writable) throw new ToolException(ErrorCodes.AcadError, tool + " cần quyền ghi nhưng lại được chạy ở chế độ chỉ đọc (lỗi của plugin).");
        }

        public static string HandleOf(ObjectId id) => id.Handle.ToString();
    }
}
