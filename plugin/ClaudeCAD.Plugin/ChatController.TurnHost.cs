using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Autodesk.AutoCAD.ApplicationServices;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.Ipc;
using ClaudeCAD.Plugin.Sidecar;
using ClaudeCAD.Plugin.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: ITurnHost (the tool dispatcher's view of the turn) and document events.
    public sealed partial class ChatController
    {
        // ================================================================= ITurnHost

        public Document ResolveDocument()
        {
            lock (_gate)
            {
                if (!_busy)
                    throw new FatalToolException("Lượt này đã kết thúc (đã dừng, quá giờ hoặc mất kết nối). Không làm tiếp; chờ tin nhắn sau của người dùng.");
                if (_turnInvalidReason != null) throw new FatalToolException(_turnInvalidReason);
                var active = ActiveDoc;
                if (_turnDoc == null) _turnDoc = active;
                if (_turnDoc == null || _turnDoc.IsDisposed)
                    throw new FatalToolException("AutoCAD chưa mở bản vẽ nào. Dừng lại, nhờ người dùng mở hoặc tạo bản vẽ.");
                if (active != _turnDoc)
                    throw new FatalToolException("Người dùng đã chuyển sang bản vẽ khác trong lượt này. Dừng ngay và báo người dùng; không thử lại.");
                if (_folderTools != null) DrawingService.BasePathResolver = _folderTools.ResolveCadPath;   // chung cho mọi file: luôn là dự án của lượt này
                return _turnDoc;
            }
        }

        /// <summary>"Chỉ xem" of the drawing whose chat is shown (the turn's drawing).</summary>
        public bool ReadOnly => _transcript?.ReadOnly == true || ReadOnlyReason != null;

        /// <summary>Lượt nêu cách sửa vi phạm (FB-15): người dùng chưa đồng ý nên chưa được sửa gì.</summary>
        public string ReadOnlyReason => !_macroRunning && _transcript?.ReadOnly != true && _fixTurn?.Lock == true
            ? "the user has not approved how to fix the rule violations yet. Do not change the drawing in this turn: call propose_plan with the fix of each violation, then end your turn."
            : null;

        /// <summary>FB-16: tin của lượt yêu cầu in / xuất PDF, hoặc thẻ người dùng vừa đồng ý nói rõ là in. Macro: người dùng tự bấm chạy.</summary>
        public bool PrintAsked => _macroRunning || PrintIntent.Asked(TurnWords) || PrintIntent.Asked(_turnAgreed) || _turnAgreedTool == "plot_pdf";

        private string _turnAgreed = "", _agreedNext;    // nội dung thẻ xác nhận / kế hoạch vừa được đồng ý
        private readonly Dictionary<string, string> _cardTexts = new Dictionary<string, string>();
        /// <summary>Thẻ hỏi về một công cụ in / lưu: công cụ nào (FB-24, OutputGate).</summary>
        private readonly Dictionary<string, string> _cardTools = new Dictionary<string, string>();
        private string _turnAgreedTool, _agreedToolNext;

        /// <summary>Chỉ gọi khi người dùng bấm đồng ý trên thẻ id.</summary>
        private void Agreed(string id) { lock (_gate) { _agreedNext = _cardTexts.TryGetValue(id ?? "", out var t) ? t : null; _agreedToolNext = _cardTools.TryGetValue(id ?? "", out var tool) ? tool : null; } }

        public void RecordCall(string tool, Dictionary<string, object> parameters, object result) => _recorder.Record(tool, parameters, result);

        public IReadOnlyDictionary<string, string> TurnChanges()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (kind, h) in _changes.Snapshot())
                if (kind != "erased") d[h] = kind;
            return d;
        }

        public void RecordSelfCheck(SelfCheckSummary summary) => _selfCheck = summary;

        public int UndoableTurns => _undos.Turns;

        public int UndoSteps(int turns) => _undos.StepsFor(turns);

        /// <summary>A macro replays what the user saved: no standard is enforced on it.</summary>
        public DrawingStandard Standard => _macroRunning ? null : _turnStandard;

        /// <summary>The palette's Tỷ lệ box; when it is empty, the scale the user confirmed in the chat.</summary>
        public double? PrintScale => DrawingStandard.ScaleDenominator(PaletteScale) ?? DrawingStandard.ScaleDenominator(_transcript?.Confirmed?.Scale);

        public bool PaletteScaleSet => DrawingStandard.ScaleDenominator(PaletteScale) != null;

        /// <summary>Ô Tỷ lệ dùng chung mọi file: lượt đang chạy giữ tỉ lệ lúc bắt đầu.</summary>
        private string PaletteScale => _busy ? _turnScale : _settings.Scale;
        private string _turnScale;

        public DrawingStandard SkillStandard => _macroRunning ? null : _turnSkillStandard;

        public StandardOverrides ChatOverrides => _transcript?.Confirmed;

        public void SetChatOverrides(StandardOverrides overrides)
        {
            var t = _transcript ?? throw ToolException.Invalid("set_chat_standard: bản vẽ này chưa mở đoạn chat nào.");
            t.Confirmed = overrides == null || overrides.IsEmpty ? null : overrides;
            ApplyChatStandard();
            SaveTranscript();
        }

        /// <summary>A message of this chat names the layer, the Layer button picked it, or the project notes name it.</summary>
        public bool UserNamedLayerInChat(string layer)
        {
            if (string.IsNullOrEmpty(layer)) return false;
            if (UserAllowsLayer(layer)) return true;
            var t = _transcript;
            if (t != null)
                foreach (var e in t.Entries.Where(x => x.Role == "user" && x.From == null))
                    if (e.Layers.Any(l => string.Equals(l, layer, StringComparison.OrdinalIgnoreCase)) || DrawingStandard.TextNamesLayer(e.Text, layer)) return true;
            try { return DrawingStandard.TextNamesLayer(NotesFor(_transcriptDoc), layer); }
            catch (Exception ex) { Logger.Warn("notes not read: " + ex.Message); return false; }
        }

        public bool UserAllowsLayer(string layer) =>
            !string.IsNullOrEmpty(layer) &&
            (_turnLayers.Any(l => string.Equals(l, layer, StringComparison.OrdinalIgnoreCase)) || DrawingStandard.TextNamesLayer(TurnWords, layer));

        /// <summary>The machine-readable tables of the chat's skills (layer B); a broken file only loses its standard.</summary>
        private DrawingStandard LoadStandard(List<string> skills)
        {
            if (_skillStore == null || skills == null || skills.Count == 0) return null;
            var list = new List<DrawingStandard>();
            foreach (var name in skills)
            {
                try
                {
                    var file = _skillStore.SkillFile(name);
                    if (System.IO.File.Exists(file)) list.Add(DrawingStandard.Parse(System.IO.File.ReadAllText(file, Encoding.UTF8), name));
                }
                catch (Exception ex) { Logger.Warn($"standard of skill {name} not read: {ex.Message}"); }
            }
            var std = DrawingStandard.Merge(list);
            return std.IsEmpty ? null : std;
        }

        /// <summary>First change of a chat turn: keep a copy of the drawing as it was (every 30 min max).</summary>
        public void BeforeWrite(Document doc)
        {
            var check = _selfCheck;
            if (check != null) check.Stale = true; // changed again after the last self-check (a new check replaces it)
            if (_versionChecked || !_settings.Versions || doc == null) return;
            _versionChecked = true;
            try
            {
                var v = History.MaybeSaveVersion(doc, KeyFor(doc), _turnLabel);
                if (v != null)
                {
                    Ui.ShowToast($"Đã lưu phiên bản {v.Time:HH:mm} trước khi sửa — xem bằng nút Phiên bản.", ChatControl.ToastKind.Success);
                    if (doc == _transcriptDoc) RefreshVersions();
                }
            }
            catch (Exception ex)
            {
                Logger.Error("version copy failed", ex);
                Ui.ShowToast("Không lưu được phiên bản trước khi sửa: " + ErrorText.Reason(ex), ChatControl.ToastKind.Warning, 8); // the status line is cleared when the turn ends
            }
        }

        // ================================================================= document events

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e) => Quiet("drawing closing", () => OnDocumentToBeDestroyedCore(e.Document));

        private void OnDocumentToBeDestroyedCore(Document doc)
        {
            bool cancel = false;
            lock (_gate)
            {
                if (_busy && doc == _turnDoc)
                {
                    _turnInvalidReason = "The drawing was closed during this turn. Stop now and tell the user.";
                    cancel = true;
                }
            }
            Undo.Abandon(doc);
            Interaction.Unwatch(doc);
            if (_versionDocs.Remove(doc) && _versionDocs.Count == 0) Ui.HideVersionBanner();
            _watchedDocs.Remove(doc);
            FollowDrawing(doc, true);   // lưu ngay lúc đóng: chuyển lịch sử sang tên mới trước khi bản vẽ biến mất
            UnwatchKey(doc);
            if (doc == _transcriptDoc) { AbandonWaiting(); SaveTranscript(); _transcriptDoc = null; }
            if (cancel)
            {
                _ipc.Send(new Dictionary<string, object> { ["type"] = "cancel" });
                Ui.AddNote("Bản vẽ bị đóng giữa lượt — đã dừng.", true);
            }
        }

        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e) => Quiet("drawing activated", () => OnDocumentActivatedCore(sender, e.Document));

        private void OnDocumentActivatedCore(object sender, Document doc)
        {
            // an old version opened from the palette: no chat of its own
            if (_openingVersion.HasValue && doc != null && !_versionDocs.ContainsKey(doc) && doc != _transcriptDoc)
            {
                _versionDocs[doc] = _openingVersion.Value;
                _openingVersion = null;
            }
            bool isVersion = doc != null && _versionDocs.ContainsKey(doc);
            if (isVersion) { var vd = _versionDocs[doc]; Ui.ShowVersionBanner(VersionBannerText(vd.original, vd.info)); }
            else if (_versionDocs.Count > 0) Ui.HideVersionBanner();
            bool cancel = false;
            lock (_gate)
            {
                if (!_hub.PerFile && _busy && _turnDoc != null && doc != _turnDoc && _turnInvalidReason == null)
                {
                    _turnInvalidReason = "The user switched to another drawing during this turn. Stop now and tell the user; do not retry.";
                    cancel = true;
                }
            }
            if (cancel)
            {
                _ipc.Send(new Dictionary<string, object> { ["type"] = "cancel" });
                Ui.AddNote("Cậu đã chuyển sang bản vẽ khác giữa lượt — đã dừng lượt để an toàn.", true);
                _pendingSwitch = true;
                return;
            }
            if (!isVersion && doc == _transcriptDoc) Drain();   // vừa đóng tab phiên bản cũ: chạy tiếp việc đang chờ
            if (isVersion || !_started || doc == _transcriptDoc) return; // a version tab has no chat of its own
            if (_hub.PerFile) return;   // bản vẽ khác có khung chat riêng
            if (_busy) { _pendingSwitch = true; return; }
            WatchDoc(doc);
            LoadTranscriptFor(doc);
        }
    }
}
