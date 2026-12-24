using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using ClaudeCAD.Plugin.Core;
using AcException = Autodesk.AutoCAD.Runtime.Exception;
using AcErrorStatus = Autodesk.AutoCAD.Runtime.ErrorStatus;

namespace ClaudeCAD.Plugin.Drawing
{
    public delegate object ToolHandler(ToolContext ctx, Params p);

    public sealed class ToolDef
    {
        public string Name { get; }
        /// <summary>Writes need DocumentLock + undo group; reads run lock-free.</summary>
        public bool Writes { get; }
        public ToolHandler Handler { get; }
        /// <summary>Handlers that drive AutoCAD outside a transaction (zoom, save, undo...).</summary>
        public bool NoTransaction { get; }
        /// <summary>Not allowed inside batch_execute.</summary>
        public bool BatchForbidden { get; }
        /// <summary>Runs without a document or turn (diagnostics); the handler receives ctx = null.</summary>
        public bool NoDocument { get; }

        public ToolDef(string name, bool writes, ToolHandler handler, bool noTransaction = false, bool batchForbidden = false, bool noDocument = false)
        {
            Name = name;
            Writes = writes;
            Handler = handler;
            NoTransaction = noTransaction || noDocument;
            BatchForbidden = batchForbidden || noTransaction || noDocument;
            NoDocument = noDocument;
        }
    }

    /// <summary>Supplied by the chat controller: which drawing the current turn works on.</summary>
    public interface ITurnHost
    {
        /// <summary>Returns the drawing of the current turn or throws ToolException (ACAD_ERROR).</summary>
        Document ResolveDocument();
        /// <summary>The turn's drawing is the one in front (always true unless every drawing has its own chat).</summary>
        bool InFront { get; }
        /// <summary>Waits until the turn's drawing is in front (the user is told); throws when the turn ends first. Any thread.</summary>
        Task WaitForFront(string callId, string tool);
        /// <summary>The screen of the drawing behind is refreshed when it comes to the front.</summary>
        void RefreshLater();
        UndoScope Undo { get; }
        /// <summary>"Chỉ xem" is on for the drawing of the turn: every write is refused.</summary>
        bool ReadOnly { get; }
        /// <summary>A successful drawing call of the turn (for "Lưu thành macro").</summary>
        void RecordCall(string tool, Dictionary<string, object> parameters, object result);
        /// <summary>Right before the first change of the turn (version history copy).</summary>
        void BeforeWrite(Document doc);
        /// <summary>Entities of the turn's drawing the turn added / changed so far: handle → "added" | "modified".</summary>
        IReadOnlyDictionary<string, string> TurnChanges();
        /// <summary>Result of verify_drawing, for the "Tự kiểm" card of the turn.</summary>
        void RecordSelfCheck(SelfCheckSummary summary);
        /// <summary>Standard of the skills of the turn's chat (layer table, text heights, gap); null = none.</summary>
        DrawingStandard Standard { get; }
        /// <summary>Print scale denominator (100 for 1:100): the palette's box, else the one confirmed in the chat; null = not chosen.</summary>
        double? PrintScale { get; }
        /// <summary>The palette's Tỷ lệ box has a scale (it wins over a scale confirmed in the chat).</summary>
        bool PaletteScaleSet { get; }
        /// <summary>Standard of the chat's skills without the values confirmed in the chat; null = none.</summary>
        DrawingStandard SkillStandard { get; }
        /// <summary>Values the user confirmed in this chat over the skill's tables (set_chat_standard); null = none.</summary>
        StandardOverrides ChatOverrides { get; }
        /// <summary>Saves the chat's confirmed values (null = none) and applies them to Standard / PrintScale at once.</summary>
        void SetChatOverrides(StandardOverrides overrides);
        /// <summary>A message of this chat (or the Layer button, or the project notes) names this layer.</summary>
        bool UserNamedLayerInChat(string layer);
        /// <summary>The user asked for this layer by name in the turn's message, or picked it with the Layer button.</summary>
        bool UserAllowsLayer(string layer);
        /// <summary>Previous chat turns that one U each undoes safely (no manual change in between).</summary>
        int UndoableTurns { get; }
        /// <summary>U commands needed for the last n turns (marks of rule violations are an extra step).</summary>
        int UndoSteps(int turns);
        /// <summary>The user asked for a print / PDF in this turn (their message, or a card they agreed to).</summary>
        bool PrintAsked { get; }
        /// <summary>Why writes are refused when it is not "Chỉ xem"; null = the usual message.</summary>
        string ReadOnlyReason { get; }
    }

    /// <summary>
    /// Maps tool names to handlers (spec §4). Validates, marshals to the main
    /// thread, wraps each request in exactly one transaction, converts every
    /// exception into an error envelope — nothing may escape into AutoCAD.
    /// </summary>
    public sealed class ToolDispatcher
    {
        public const int MaxBatchCalls = 500;

        /// <summary>Writes still allowed in "Chỉ xem" mode (they only change the view).</summary>
        public static readonly HashSet<string> ReadOnlyAllowed = new HashSet<string>(StringComparer.Ordinal) { "zoom_extents", "zoom_window" };

        public const string ReadOnlyMessage =
            "Người dùng đang bật \"Chỉ xem\" cho bản vẽ này: chỉ được đọc, đo, xem và giải thích. " +
            "Không thử lệnh khác để sửa; báo người dùng là chưa đổi gì và có thể tắt \"Chỉ xem\" (nút 🔒 trong khung chat) nếu muốn sửa.";

        // batch calls that succeeded; recorded only when the whole batch committed (main thread only)
        private readonly List<(string tool, Dictionary<string, object> p, object result)> _pendingRecords = new List<(string, Dictionary<string, object>, object)>();

        private readonly Dictionary<string, ToolDef> _tools = new Dictionary<string, ToolDef>(StringComparer.Ordinal);
        private readonly ITurnHost _host;

        public ToolDispatcher(ITurnHost host)
        {
            _host = host;
        }

        public void Register(string name, bool writes, ToolHandler handler) =>
            _tools[name] = new ToolDef(name, writes, handler);

        public void Register(ToolDef def) => _tools[def.Name] = def;

        /// <summary>The chat turn the calls belong to (standard of its skills, print scale...).</summary>
        internal ITurnHost Host => _host;

        public bool TryGet(string name, out ToolDef def) => _tools.TryGetValue(name, out def);

        public IReadOnlyCollection<string> ToolNames => _tools.Keys.ToList();

        // -------------------------------------------------------------- entry point

        /// <summary>Handles one tool_call message and returns the response envelope. Never throws.</summary>
        public async Task<Dictionary<string, object>> HandleAsync(Dictionary<string, object> msg)
        {
            string id = msg.TryGetValue("id", out var idv) ? idv as string : null;
            string tool = msg.TryGetValue("tool", out var tv) ? tv as string : null;
            var sw = Stopwatch.StartNew();
            try
            {
                if (string.IsNullOrEmpty(id)) throw ToolException.Invalid("tool_call thiếu 'id'.");
                if (string.IsNullOrEmpty(tool)) throw ToolException.Invalid("tool_call thiếu tên 'tool'.");
                if (!_tools.TryGetValue(tool, out var def))
                    throw ToolException.Invalid($"Không có lệnh '{tool}'. Các lệnh hiện có: {string.Join(", ", _tools.Keys.OrderBy(k => k))}.");

                var paramsObj = msg.TryGetValue("params", out var pv) ? pv : null;
                if (paramsObj != null && !(paramsObj is Dictionary<string, object>))
                    throw ToolException.Invalid($"{tool}: 'params' phải là đối tượng JSON.");
                var p = new Params(tool, paramsObj as Dictionary<string, object>);

                bool front = !def.NoDocument && FrontTools.Needs(tool, p.Raw);
                object result;
                while (true)
                {
                    // the user may switch away again between the wait and the call: checked on the main thread, right before it runs
                    var (ran, r) = await MainThread.InvokeAsync(() => front && !_host.InFront ? (false, null) : (true, ExecuteOnMain(def, p))).ConfigureAwait(false);
                    if (ran) { result = r; break; }
                    await _host.WaitForFront(id, tool).ConfigureAwait(false);
                }
                Logger.Info($"tool {tool} ok in {sw.ElapsedMilliseconds} ms");
                return Ok(id, result);
            }
            catch (Exception ex)
            {
                var env = ErrorEnvelope(id, tool, ex);
                Logger.Info($"tool {tool} failed in {sw.ElapsedMilliseconds} ms: {JsonCodec.Serialize(env["error"])}");
                return env;
            }
        }

        public static Dictionary<string, object> Ok(string id, object result) => new Dictionary<string, object>
        {
            ["id"] = id,
            ["ok"] = true,
            ["result"] = result ?? new Dictionary<string, object>(),
        };

        public static Dictionary<string, object> Error(string id, string code, string message) => new Dictionary<string, object>
        {
            ["id"] = id,
            ["ok"] = false,
            ["error"] = new Dictionary<string, object> { ["code"] = code, ["message"] = message },
        };

        public static Dictionary<string, object> ErrorEnvelope(string id, string tool, Exception ex)
        {
            var (code, message) = Classify(tool, ex);
            return Error(id, code, message);
        }

        /// <summary>Exception -> (code, message Claude can act on).</summary>
        public static (string, string) Classify(string tool, Exception ex)
        {
            ex = Unwrap(ex);
            switch (ex)
            {
                case ToolException te:
                    return (te.Code, te.Message);
                case AcException ae:
                    switch (ae.ErrorStatus)
                    {
                        case AcErrorStatus.OnLockedLayer:
                            return (ErrorCodes.Locked, $"{tool}: đối tượng nằm trên layer đang khóa. Mở khóa bằng set_layer_props {{\"name\": ..., \"locked\": false}} (hỏi người dùng trước) hoặc bỏ qua.");
                        case AcErrorStatus.WasErased:
                        case AcErrorStatus.NullObjectId:
                        case AcErrorStatus.InvalidKey:
                        case AcErrorStatus.UnknownHandle:
                            return (ErrorCodes.EntityNotFound, $"{tool}: không tìm thấy đối tượng hoặc đã bị xóa. Gọi list_entities để lấy handle hiện tại.");
                        case AcErrorStatus.LockViolation:
                            return (ErrorCodes.Locked, $"{tool}: bản vẽ đang bị một lệnh khác giữ. Nhờ người dùng làm xong hoặc hủy lệnh AutoCAD đang chạy (Esc) rồi thử lại.");
                        case AcErrorStatus.NotApplicable:
                        case AcErrorStatus.InvalidInput:
                        case AcErrorStatus.DegenerateGeometry:
                            return (ErrorCodes.InvalidParams, $"{tool}: AutoCAD không nhận hình này ({ae.ErrorStatus}). Kiểm tra điểm / kích thước (trùng nhau hoặc ngoài khoảng cho phép) rồi thử lại.");
                        default:
                            Logger.Error($"{tool}: AutoCAD exception", ae);
                            return (ErrorCodes.AcadError, $"{tool}: AutoCAD báo lỗi {ae.ErrorStatus}");
                    }
                case ArgumentException ae2:
                    return (ErrorCodes.InvalidParams, $"{tool}: thông số chưa hợp lệ ({ErrorText.Reason(ae2)})");
                default:
                    Logger.Error($"{tool}: unexpected exception", ex);
                    return (ErrorCodes.AcadError, $"{tool}: lỗi trong plugin: {ErrorText.Reason(ex)}");
            }
        }

        private static Exception Unwrap(Exception ex)
        {
            while ((ex is AggregateException || ex is System.Reflection.TargetInvocationException) && ex.InnerException != null)
                ex = ex.InnerException;
            return ex;
        }

        // -------------------------------------------------------------- main thread

        private object ExecuteOnMain(ToolDef def, Params p)
        {
            if (def.NoDocument) return def.Handler(null, p);
            var doc = _host.ResolveDocument();
            if (_host.InFront) return ExecuteOn(doc, def, p);
            // drawing behind another one: text alignment, dimension blocks and hatches are computed in the "working" database
            if (FrontTools.Needs(def.Name, p.Raw)) throw new ToolException(ErrorCodes.AcadError, $"{def.Name}: bản vẽ của lượt này không đứng trước. Thử lại lệnh này.");
            var before = HostApplicationServices.WorkingDatabase;
            HostApplicationServices.WorkingDatabase = doc.Database;
            try { return ExecuteOn(doc, def, p); }
            finally { HostApplicationServices.WorkingDatabase = before; }
        }

        private object ExecuteOn(Document doc, ToolDef def, Params p)
        {
            bool writes = def.Writes || (def.Name == "batch_execute" && BatchWrites(p)) || (def.Name == DrawingService.VerifyTool && DrawingService.VerifyWrites(p, _host));
            // undo_last_turn is registered as a read (it only queues U) but it changes the drawing
            // save_drawing writes the DWG on disk (with a path it also renames the drawing): a change too, even
            // without a path — it would store the user's unsaved manual edits while "Chỉ xem" is on
            bool changes = writes || def.Name == "undo_last_turn" || def.Name == "save_drawing";
            if (changes && _host.ReadOnly && !ReadOnlyAllowed.Contains(def.Name))
                throw new ToolException(ErrorCodes.ReadOnly, $"{def.Name}: {_host.ReadOnlyReason ?? ReadOnlyMessage}");

            // A zoom changes only the view: it neither takes the version copy nor opens the turn's undo group.
            // (Before, a zoom first opened the undo group and the version copy of the real change that followed
            // was skipped; a zoom-only turn also offered "Hoàn tác lượt này".) BeforeWrite runs once per turn.
            bool viewOnly = ReadOnlyAllowed.Contains(def.Name);
            if (writes && !viewOnly) _host.BeforeWrite(doc);
            if (def.NoTransaction)
            {
                if (writes && !viewOnly) _host.Undo.EnsureStarted(doc);
                var ctx0 = new ToolContext(doc, null, writes, this);
                p.Snap = new SnapResolver(ctx0);
                var r0 = def.Handler(ctx0, p);
                if (MacroLogic.ShouldRecord(def.Name, writes)) _host.RecordCall(def.Name, p.Raw, r0);
                return r0;
            }

            if (!writes) return RunInTransaction(doc, def, p, false);

            _host.Undo.EnsureStarted(doc);
            _pendingRecords.Clear();
            object result;
            using (doc.LockDocument())
            {
                result = RunInTransaction(doc, def, p, true);
            }
            if (def.Name == "batch_execute")
                foreach (var (t, bp, br) in _pendingRecords) _host.RecordCall(t, bp, br);
            else if (MacroLogic.ShouldRecord(def.Name, true))
                _host.RecordCall(def.Name, p.Raw, result);
            _pendingRecords.Clear();
            return result;
        }

        private object RunInTransaction(Document doc, ToolDef def, Params p, bool writable)
        {
            var tm = doc.TransactionManager;
            using (var tr = tm.StartTransaction())
            {
                var ctx = new ToolContext(doc, tr, writable, this);
                p.Snap = new SnapResolver(ctx);
                var result = def.Handler(ctx, p);
                if (writable)
                {
                    tm.QueueForGraphicsFlush();
                    tr.Commit();
                }
                else
                {
                    tr.Abort();
                }
                if (writable && !_host.InFront) _host.RefreshLater();
                else if (writable)
                {
                    try
                    {
                        if (ctx.NeedsRegen) doc.Editor.Regen();
                        doc.Editor.UpdateScreen();
                    }
                    catch (Exception ex) { Logger.Warn("screen update failed: " + ex.Message); }
                }
                return result;
            }
            // Dispose without Commit == rollback when the handler threw.
        }

        private bool BatchWrites(Params p)
        {
            if (!(p.Get("calls") is List<object> calls)) return false;
            foreach (var c in calls)
            {
                if (c is Dictionary<string, object> d && d.TryGetValue("tool", out var t) && t is string name
                    && _tools.TryGetValue(name, out var def) && def.Writes)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Runs batch_execute calls sequentially inside the caller's (single) top
        /// transaction. Each call gets a nested transaction so a failing call is
        /// rolled back on its own and the following calls still run (spec §7.8).
        /// </summary>
        internal List<object> ExecuteBatch(ToolContext ctx, List<object> calls)
        {
            var results = new List<object>(calls.Count);
            ctx.InBatch = true;
            ctx.BatchResults = results;
            try
            {
                for (int i = 0; i < calls.Count; i++)
                {
                    string tool = null;
                    var outer = ctx.Tr;
                    try
                    {
                        if (!(calls[i] is Dictionary<string, object> call))
                            throw ToolException.Invalid($"batch_execute: calls[{i}] phải có dạng {{\"tool\": ..., \"params\": {{...}}}}.");
                        tool = call.TryGetValue("tool", out var tv) ? tv as string : null;
                        if (string.IsNullOrEmpty(tool)) throw ToolException.Invalid($"batch_execute: calls[{i}] thiếu 'tool'.");
                        if (tool == "batch_execute") throw ToolException.Invalid("batch_execute không lồng nhau được.");
                        if (!_tools.TryGetValue(tool, out var def))
                            throw ToolException.Invalid($"batch_execute: calls[{i}] không có lệnh '{tool}'.");
                        if (def.BatchForbidden)
                            throw ToolException.Invalid($"batch_execute: '{tool}' không chạy được trong đợt lệnh; gọi riêng lệnh này.");
                        if (def.Writes && !ctx.Writable) ctx.RequireWritable(tool);

                        var pobj = call.TryGetValue("params", out var pv) ? pv as Dictionary<string, object> : null;
                        var p = new Params(tool, pobj) { Snap = new SnapResolver(ctx) };

                        using (var nested = ctx.Doc.TransactionManager.StartTransaction())
                        {
                            ctx.Tr = nested;
                            ctx.ResetCache();
                            object r;
                            try
                            {
                                r = def.Handler(ctx, p);
                            }
                            finally
                            {
                                ctx.Tr = outer;
                                ctx.ResetCache();
                            }
                            nested.Commit();
                            if (MacroLogic.ShouldRecord(tool, def.Writes)) _pendingRecords.Add((tool, p.Raw, r));
                            results.Add(new Dictionary<string, object> { ["index"] = i, ["tool"] = tool, ["ok"] = true, ["result"] = r });
                        }
                    }
                    catch (Exception ex)
                    {
                        ctx.Tr = outer;
                        ctx.ResetCache();
                        var (code, message) = Classify(tool ?? "batch_execute", ex);
                        results.Add(new Dictionary<string, object>
                        {
                            ["index"] = i,
                            ["tool"] = tool,
                            ["ok"] = false,
                            ["error"] = new Dictionary<string, object> { ["code"] = code, ["message"] = message },
                        });
                        // "system" errors (lost document, out of memory) abort the whole batch
                        if (ex is FatalToolException || ex is OutOfMemoryException) throw;
                    }
                }
            }
            finally
            {
                ctx.InBatch = false;
                ctx.BatchResults = null;
            }
            return results;
        }
    }
}
