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
    /// <summary>
    /// Wires the palette, the IPC server, the sidecar supervisor, the tool
    /// dispatcher and the per-turn undo group together, plus the palette features:
    /// per-drawing history, attachments, context, activity log, result zoom,
    /// undo / edit / retry, confirmation cards, usage, notifications and theme.
    /// One instance per AutoCAD session.
    /// </summary>
    public sealed partial class ChatController : ITurnHost, IDisposable
    {
        private static readonly TimeSpan CancelGrace = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan NotifyAfter = TimeSpan.FromSeconds(8);

        private ChatPalette _palette => _hub.Palette;
        private readonly IpcServer _ipc;
        private readonly SidecarManager _sidecar;
        private readonly ToolDispatcher _dispatcher;
        private readonly object _gate = new object();
        private readonly ChatStore _store = new ChatStore(ChatStore.DefaultDirectory);
        private PaletteSettings _settings => _hub.Settings;
        private readonly HashSet<Document> _watchedDocs = new HashSet<Document>();
        private SkillStore _skillStore;
        private FileSystemWatcher _skillWatcher;
        private System.Threading.Timer _skillDebounce;

        private bool _started;
        private volatile bool _busy;
        private int _turnSeq;
        private Document _turnDoc;
        private string _turnInvalidReason;
        private DateTime _turnStarted;

        // per-drawing transcript (feature 17)
        private ChatTranscript _transcript;
        private Document _transcriptDoc;
        private bool _pendingSwitch;

        // current turn
        private ChatEntry _assistant;
        private StringBuilder _assistantText = new StringBuilder();
        private bool _textBreak;
        private readonly HashSet<string> _turnHandles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, object> _lastPayload;   // retry (feature 13)
        private ChatEntry _lastUserEntry;
        private string _lastError;

        // drawing interaction
        private PickedSelection _selection;                 // feature 1
        private bool _undoAvailable;                        // feature 5
        private bool _editing;                              // feature 20
        private ComposedMessage _afterUndo;
        private bool _foreignChangeDuringTurn;              // user ran commands while Claude worked
        private int _chatGen;                               // bumped by NewChat / drawing switch
        private (string id, bool yes)? _pendingConfirm;     // feature 11

        // v0.6: macros, change summary, suggestions, plans
        private readonly MacroRecorder _recorder = new MacroRecorder();
        private readonly ChangeTracker _changes = new ChangeTracker();
        /// <summary>Last verify_drawing of the running turn ("Tự kiểm" card), null = none.</summary>
        private SelfCheckSummary _selfCheck;
        /// <summary>Standard of the chat's skills for the running turn, and the layers the user chose for it.</summary>
        private DrawingStandard _turnStandard;
        /// <summary>The same without the values the user confirmed in the chat (set_chat_standard).</summary>
        private DrawingStandard _turnSkillStandard;
        private List<string> _turnLayers = new List<string>();
        private readonly System.Runtime.CompilerServices.ConditionalWeakTable<ChatEntry, List<MacroCall>> _turnMacros =
            new System.Runtime.CompilerServices.ConditionalWeakTable<ChatEntry, List<MacroCall>>();
        private MacroStore _macroStore;
        private Autodesk.AutoCAD.DatabaseServices.Database _turnDb;
        private bool _macroRunning;
        private volatile bool _macroCancel;
        private readonly List<string> _turnSuggestions = new List<string>();
        private (string id, string kind)? _pendingPlan;

        // v0.9.2: usage limit + toasts
        private string _rateStatus = "";
        private double _rateUtil = -1;
        private string _rateKind = "";
        private DateTime? _rateResetsAt;
        private string _rateWarnedKey;
        private int _limitCardTurn = -1;
        private System.Threading.Timer _autoRetryTimer;
        private bool _autoRetryOn;
        private bool _wasDisconnected;

        // v0.7: manual edits, snapshot, version history
        private DrawingHistory History => DrawingHistory.Instance;
        private Document _turnStartDoc;
        private string _turnLabel = "";
        private bool _versionChecked;
        private readonly Dictionary<Document, (Document original, VersionInfo info)> _versionDocs = new Dictionary<Document, (Document, VersionInfo)>();
        private (Document original, VersionInfo info)? _openingVersion;

        // usage (feature 14)
        private string _usageText = "";

        public UndoScope Undo { get; } = new UndoScope();
        private string _readyInfo = "";

        /// <summary>CLAUDECHATSELFTEST: state of the palette, the assistant process and the paths.</summary>
        public List<(string name, bool ok, string detail)> Diagnostics()
        {
            var list = new List<(string, bool, string)>
            {
                ("Kích hoạt (key + trạng thái thiết bị)", Activation.IsAllowed, Activation.StatusText),
                ("Khung chat đã mở trong phiên này", _started, _started ? "có" : "chưa (gõ CLAUDECHAT để khởi động trợ lý)"),
                ("Tiến trình trợ lý (Node)", _sidecar.State == SidecarState.Running, _sidecar.State.ToString()),
                ("Kết nối plugin ↔ trợ lý (named pipe)", _ipc.IsConnected, _ipc.IsConnected ? _ipc.PipeName : "chưa kết nối"),
                ("Phiên Claude (model · đăng nhập)", _readyInfo.Contains("·"), string.IsNullOrEmpty(_readyInfo) ? "chưa có — gửi một tin nhắn thử" : _readyInfo),
                ("node.exe", PluginPaths.NodeExecutable != null, PluginPaths.NodeExecutable ?? "không tìm thấy Node.js 18+"),
                ("Thư mục trợ lý (agent)", PluginPaths.AgentEntry != null, PluginPaths.AgentEntry ?? "không thấy agent\\dist\\index.js"),
                ("Thư mục skill", _skillStore != null || PluginPaths.SkillsDirectory != null, _skillStore?.Root ?? PluginPaths.SkillsDirectory ?? "không thấy"),
            };
            return list;
        }
        public ToolDispatcher Dispatcher => _dispatcher;
        public bool Busy => _busy;

        private static int _pipes;

        internal ChatController(ChatHub hub, Document home, int slot)
        {
            _hub = hub;
            Home = home;
            Slot = slot;
            int n = _pipes++;   // tên pipe không dùng lại: pipe của bản vẽ vừa đóng có thể chưa tắt hẳn
            _ipc = new IpcServer(IpcServer.DefaultPipeName() + (n == 0 ? "" : "-" + n));
            _sidecar = new SidecarManager(_ipc.PipeName, slot);
            _dispatcher = new ToolDispatcher(this);
            DrawingService.RegisterAll(_dispatcher, this);

            _ipc.MessageReceived += OnMessage;
            _ipc.Connected += OnConnected;
            _ipc.Disconnected += OnDisconnected;
            _sidecar.StateChanged += OnSidecarState;

            var ui = _ui;
            ui.SendRequested += m => Guard("send", () => SendComposed(m));
            ui.StopRequested += () => Guard("stop", Cancel);
            ui.QueueCancelRequested += () => Guard("queue", DropWaiting);
            ui.NewChatRequested += () => Guard("new chat", NewChat);
            WindowTools.WorkArea = AcadWorkArea;
            InitTabs(ui); // FB-17 (ChatController.Tabs.cs)
            InitParallel(ui); // hàng chờ giữa các tab (ChatController.Parallel.cs)
            ui.PickSelectionRequested += () => Guard("pick", () => MainThread.Post(() => Interaction.Start(Interaction.PickCommand)));
            ui.PickPointRequested += () => Guard("point", () => MainThread.Post(() => Interaction.Start(Interaction.PointCommand)));
            ui.ZoomRequested += h => Guard("zoom", () => Zoom(h));
            ui.UndoTurnRequested += () => Guard("undo", UndoTurn);
            ui.EditLastRequested += () => Guard("edit", EditLast);
            ui.RetryRequested += () => Guard("retry", Retry);
            ui.CompactRequested += () => Guard("compact", CompactNow);
            ui.ConfirmAnswered += (id, yes) => Guard("confirm", () => AnswerConfirm(id, yes));
            ui.ExportRequested += () => Guard("export", () => MainThread.Post(Export));
            ui.SettingsChanged += s => Guard("settings", () => OnSettingsChanged(s));
            ui.AddSkillRequested += () => Guard("add skill", () => MainThread.Post(AddSkill));
            ui.SkillToggled += (n, on) => Guard("toggle skill", () => ToggleSkill(n, on));
            ui.SkillEditRequested += (n, mode) => Guard("edit skill", () => EditSkill(n, mode));
            ui.CaptureScreenRequested += () => Guard("capture", () => MainThread.Post(CaptureScreen));
            InitFolder(ui); // "Thư mục làm việc" (ChatController.Folder.cs)
            ui.ReadOnlyToggled += on => Guard("read-only", () => SetReadOnly(on));
            ui.NotesRequested += () => Guard("notes", OpenNotes);
            ui.NotesSaved += (f, d) => Guard("notes", () => SaveNotes(f, d));
            ui.MacroSaveRequested += (e, n) => Guard("save macro", () => MainThread.Post(() => SaveMacro(e, n)));
            ui.MacroRunRequested += (n, at) => Guard("run macro", () => MainThread.Post(() => RunMacro(n, at)));
            ui.MacroDeleteRequested += n => Guard("delete macro", () => MainThread.Post(() => DeleteMacro(n)));
            ui.OpenMacrosFolderRequested += () => Guard("macros folder", OpenMacrosFolder);
            ui.TemplateSaveRequested += (t, x) => Guard("save template", () => SaveTemplate(t, x));
            ui.SkillDraftOpenRequested += f => Guard("open draft", () => OpenFile(f));
            ui.SkillDraftAddRequested += f => Guard("add draft", () => MainThread.Post(() => ImportSkillFiles(new[] { f })));
            ui.PlanAnswered += (id, kind) => Guard("plan", () => AnswerPlan(id, kind));
            ui.MentionSource = () => Interaction.DrawingNames(ActiveDoc);
            ui.LayerSource = () => Interaction.LayerRows(ActiveDoc);
            ui.VersionOpenRequested += id => Guard("open version", () => MainThread.Post(() => OpenVersion(id)));
            ui.VersionCloseRequested += () => Guard("close version", () => MainThread.Post(CloseVersions));
            ui.OpenVersionsFolderRequested += () => Guard("versions folder", OpenVersionsFolder);
            ui.LoginRequested += () => Guard("login", Login);
            ui.SelfTestRequested += () => Guard("self-test", () => MainThread.Post(() => AcApp.DocumentManager.MdiActiveDocument?.SendStringToExecute("_CLAUDECHATSELFTEST ", true, false, false)));
            ui.WelcomeRequested += () => Guard("welcome", ShowWelcome);
            ui.SettingsOpened += () => Guard("account status", RefreshAccountStatus);
            ui.SwitchAccountRequested += () => Guard("switch account", SwitchAccount);
            ui.LogoutRequested += () => Guard("logout", Logout);
            ui.ApiKeySaveRequested += k => Guard("api key", () => SaveApiKey(k));
            ui.ApiKeyClearRequested += () => Guard("api key", ClearApiKey);
            ui.ReportRequested += () => Guard("report", ReportBug);
            ui.LimitAutoRetryToggled += on => Guard("auto retry", () => SetAutoRetry(on));
            ui.ActivationRequestRequested += () => Guard("activation request", RequestActivation);
            ui.ActivationKeySubmitted += k => Guard("activation", () => SubmitActivation(k));
            ui.ActivationCheckRequested += () => Guard("activation check", () => CheckDeviceStatus(manual: true));
            ui.CheckUpdatesRequested += () => Guard("check updates", CheckUpdatesFromMenu);
            ui.ApiKeyMask = () => ApiKeyStore.HasKey ? ApiKeyStore.Mask(ApiKeyStore.Load()) : null;

            Interaction.SelectionPicked += OnSelectionPicked;
            Interaction.ImpliedSelectionChanged += OnImpliedSelection;
            Interaction.PointsPicked += OnPointsPicked;

            if (!_hub.PerFile)   // mỗi file một bộ điều khiển: ChatHub gọi thẳng
            {
                var dm = AcApp.DocumentManager;
                dm.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
                dm.DocumentActivated += OnDocumentActivated;
                dm.DocumentCreated += OnDocumentCreated;
            }
            DrawingHistory.Instance.ObjectChanged += OnDbChanged; // one subscription to the database events for the whole plugin
            AcApp.SystemVariableChanged += OnSystemVariableChanged;
        }

        internal void OnAcadThemeChanged()
        {
            if (_disposed) return;
            Ui.Dispatcher.BeginInvoke((Action)(() => Quiet("acad theme", ApplyTheme)));
        }

        private ChatControl Ui => _ui;

        // ================================================================= palette lifecycle

        /// <summary>CLAUDECHAT: show the palette, start IPC + sidecar the first time.</summary>
        public void ShowPalette() => _hub.Show();

        /// <summary>Lần đầu khung chat này hiện ra: nạp đoạn chat, chạy trợ lý.</summary>
        /// <param name="assistant">false: chỉ nạp đoạn chat (để nhận tin từ file khác), trợ lý chạy khi có việc.</param>
        internal void Start(bool assistant = true)
        {
            if (!_started)
            {
                _started = true;
                Ui.ApplySettings(_settings);
                ApplyTheme();
                Ui.SetTemplates(QuickTemplates.LoadAll(PluginPaths.TemplatesFile, QuickTemplates.UserFile));
                InitSkills();
                _macroStore = new MacroStore(MacrosRoot);
                Ui.SetMacros(_macroStore.List());
                InitDrawingKeys();
                if (_hub.PerFile) WatchDoc(Home); else foreach (Document d in AcApp.DocumentManager) WatchDoc(d);
                LoadTranscriptFor(ActiveDoc);
                _ipc.Start();
                // v0.9.9: what the chat shows about versions follows the owner's "Kiểu thông báo" for this machine
                Activation.NoticeReceived -= OnNoticeReceived;
                Activation.NoticeReceived += OnNoticeReceived;
                if (!_updateChecked)
                {
                    _updateChecked = true;
                    UpdateService.CheckInBackground(m => Ui.Enqueue(() => (_hub.FrontOrNull ?? this).OnUpdateFound(m))); // phase 3: daily update check
                }
                Ui.Enqueue(RefreshNotices); // the kept notice / newest release: the card is back at every AutoCAD start
                // v0.9.12: the owner's "Thời hạn" — warnings ahead, a lock right on time (also without network)
                Activation.TermReceived -= OnTermReceived;
                Activation.TermReceived += OnTermReceived;
                ScheduleTermLock();
                Ui.Enqueue(RefreshTermWarning);
            }
            if (!assistant) { _uiAllowed = Activation.IsAllowed; return; }
            // no Node / Claude Code process on a machine without a licence (or one the owner locked): it would run for nothing
            if (!Activation.IsActivated) ShowActivationCard();
            else if (Activation.DeviceAllowed) _sidecar.EnsureStarted();
            else ShowLockedCard();
            _uiAllowed = Activation.IsAllowed;
            // the owner's Active/Disabled decision: checked now and every hour — also on a machine still waiting
            // for approval, so a machine the owner set Active unlocks by itself at the next AutoCAD start
            StartDeviceWatch();
        }

        /// <summary>CLAUDECHATUPDATE: check now and stage the update if there is one.</summary>
        public void RunUpdate()
        {
            ShowPalette();
            Ui.AddNote("Đang kiểm tra cập nhật...");
            UpdateService.DownloadAndStageAsync().ContinueWith(t =>
            {
                if (t.Exception != null)
                {
                    Logger.Error("update failed", t.Exception.GetBaseException());
                    Ui.AddNote("Cập nhật thất bại: " + ErrorText.Reason(t.Exception), true);
                }
                else Ui.AddNote(t.Result);
            });
        }

        /// <summary>CC / Ctrl+Shift+Space: show the palette and put the caret in the input box.</summary>
        public void FocusInput()
        {
            ShowPalette();
            _palette.FocusInput();
        }

        public void RestartSidecar()
        {
            ShowPalette();
            RestartSidecarQuietly();
        }

        private void WatchDoc(Document d)
        {
            if (d == null || !_watchedDocs.Add(d)) return;
            Interaction.Watch(d);
            WatchKey(d);
            d.CommandEnded += OnCommandEnded;
            d.CommandCancelled += OnCommandEnded;
            d.CommandFailed += OnCommandEnded;
            DrawingHistory.Instance.Watch(d); // database events come from DrawingHistory.ObjectChanged
        }

        /// <summary>Any drawing change outside a chat turn (Properties palette, grips...) makes "Hoàn tác lượt này" unsafe.</summary>
        private void OnDbChanged(Autodesk.AutoCAD.DatabaseServices.Database db, Autodesk.AutoCAD.DatabaseServices.DBObject obj, string kind, bool erased) =>
            Quiet("database event", () => OnDbChangedCore(db, obj, kind, erased));

        private void OnDbChangedCore(Autodesk.AutoCAD.DatabaseServices.Database db, Autodesk.AutoCAD.DatabaseServices.DBObject obj, string kind, bool erased)
        {
            if (_hub.PerFile && (Home == null || Home.IsDisposed || !ReferenceEquals(db, Home.Database))) return;
            _changedSinceCheck = true;
            if (_busy)
            {
                // "Thêm · Sửa · Xóa" card of the turn: entities of the turn's drawing only
                if (!(obj is Autodesk.AutoCAD.DatabaseServices.Entity) || !ReferenceEquals(db, _turnDb)) return;
                string h;
                try { h = obj.Handle.ToString(); } catch { return; }
                if (kind == "added") _changes.Appended(h);
                else if (kind == "modified") _changes.Modified(h);
                else _changes.Erased(h, erased);
                return;
            }
            _undos.Reset();
            DropUndo();
        }

        // ================================================================= helpers

        // AutoCAD events (drawing switched / closed, command ended, object changed, variable changed, selection):
        // an exception escaping into AutoCAD's native caller shows "Fatal error" and closes AutoCAD. Logged only
        // (no note: some of them fire hundreds of times per command).
        private void Quiet(string what, Action a)
        {
            try { a(); }
            catch (Exception ex) { Logger.Error("AutoCAD event handler failed: " + what, ex); }
        }

        private void OnDocumentCreated(object sender, DocumentCollectionEventArgs e) => Quiet("drawing created", () => WatchDoc(e.Document));
        private void OnSelectionPicked(PickedSelection sel) => Quiet("selection", () => { if (!_hub.IsFront(this)) return; _selection = sel; Ui.SetSelectionChip(sel, true); _palette.FocusInput(); });
        private void OnImpliedSelection(PickedSelection sel) => Quiet("implied selection", () => { if (!_busy && _hub.IsFront(this)) { _selection = sel; Ui.SetSelectionChip(sel, false); } });
        private void OnPointsPicked(List<Autodesk.AutoCAD.Geometry.Point3d> pts) => Quiet("points", () => { if (!_hub.IsFront(this)) return; Ui.InsertAtCaret(Interaction.FormatPoints(pts)); _palette.FocusInput(); });

        private void Guard(string what, Action a)
        {
            try
            {
                a();
            }
            catch (Exception ex)
            {
                Logger.Error("palette action failed: " + what, ex);
                try { Ui.AddNote($"Lỗi nội bộ: {ErrorText.Reason(ex)}. Xem log bằng lệnh CLAUDECHATLOG.", true); } catch { }
            }
        }

        /// <summary>Vùng làm việc của màn hình đang chứa cửa sổ AutoCAD, đổi từ điểm ảnh sang đơn vị WPF.</summary>
        private System.Windows.Rect AcadWorkArea()
        {
            var a = System.Windows.Forms.Screen.FromHandle(AcApp.MainWindow.Handle).WorkingArea;
            var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(Ui);
            return new System.Windows.Rect(a.X / dpi.DpiScaleX, a.Y / dpi.DpiScaleY, a.Width / dpi.DpiScaleX, a.Height / dpi.DpiScaleY);
        }

        private static string SafeDocName(Document d)
        {
            try { return d == null ? "" : Path.GetFileName(d.Name); } catch { return ""; }
        }

        public void Dispose()
        {
            try
            {
                SaveTranscript();
                _settings.Save();
                DisposeFolder();
                FailFrontWait("Khung chat đã đóng.");
                _hub.Forget(this);
                if (_hub.PerFile) Ui.Shut();
                else
                {
                    var dm = AcApp.DocumentManager;
                    dm.DocumentToBeDestroyed -= OnDocumentToBeDestroyed;
                    dm.DocumentActivated -= OnDocumentActivated;
                    dm.DocumentCreated -= OnDocumentCreated;
                }
                AcApp.SystemVariableChanged -= OnSystemVariableChanged;
                Interaction.SelectionPicked -= OnSelectionPicked;
                Interaction.ImpliedSelectionChanged -= OnImpliedSelection;
                Interaction.PointsPicked -= OnPointsPicked;
                foreach (var d in _watchedDocs.ToList())
                {
                    try { d.CommandEnded -= OnCommandEnded; d.CommandCancelled -= OnCommandEnded; d.CommandFailed -= OnCommandEnded; } catch { }
                    Interaction.Unwatch(d);
                    UnwatchKey(d);
                }
                DrawingHistory.Instance.ObjectChanged -= OnDbChanged;
                _skillWatcher?.Dispose();
                foreach (var e in _edits.Values) { try { e.watcher.Dispose(); } catch { } }
                _edits.Clear();
                Activation.SkillsPushed -= OnSkillsPushed;
                Activation.NoticeReceived -= OnNoticeReceived;
                lock (_skillDebounceLock)
                {
                    _disposed = true;
                    _skillDebounce?.Dispose();
                    _skillDebounce = null;
                }
                _autoRetryTimer?.Dispose();
                Activation.TermReceived -= OnTermReceived;
            }
            catch { }
            // đóng một bản vẽ: tắt tiến trình có thể mất vài giây, không để AutoCAD đứng chờ
            if (_hub.PerFile && !_hub.Closing) Task.Run(() => { _sidecar.Dispose(); _ipc.Dispose(); });
            else { _sidecar.Dispose(); _ipc.Dispose(); }
        }

        private static bool _updateChecked;

        internal static void DisposeShared()
        {
            try
            {
                AcadTheme.Unsubscribe();
                Notifier.Dispose();
                _deviceTimer?.Dispose();
                _termTimer?.Dispose();
                _deviceTimer = _termTimer = null;
            }
            catch (Exception) { }
        }
    }
}
