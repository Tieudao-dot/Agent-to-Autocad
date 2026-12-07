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

        private readonly ChatPalette _palette = new ChatPalette();
        private readonly IpcServer _ipc;
        private readonly SidecarManager _sidecar;
        private readonly ToolDispatcher _dispatcher;
        private readonly object _gate = new object();
        private readonly ChatStore _store = new ChatStore(ChatStore.DefaultDirectory);
        private readonly PaletteSettings _settings = PaletteSettings.Load();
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
        /// <summary>Chat turns at the top of the undo stack, one U each, with no manual change in between (undo_last_turn turns).</summary>
        private int _undoableTurns;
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

        public ChatController()
        {
            _ipc = new IpcServer(IpcServer.DefaultPipeName());
            _sidecar = new SidecarManager(_ipc.PipeName);
            _dispatcher = new ToolDispatcher(this);
            DrawingService.RegisterAll(_dispatcher, this);

            _ipc.MessageReceived += OnMessage;
            _ipc.Connected += OnConnected;
            _ipc.Disconnected += OnDisconnected;
            _sidecar.StateChanged += OnSidecarState;

            var ui = _palette.Control;
            ui.SendRequested += m => Guard("send", () => SendComposed(m));
            ui.StopRequested += () => Guard("stop", Cancel);
            ui.QueueCancelRequested += () => Guard("queue", ReturnQueuedToInput);
            ui.NewChatRequested += () => Guard("new chat", NewChat);
            ui.PickSelectionRequested += () => Guard("pick", () => MainThread.Post(() => Interaction.Start(Interaction.PickCommand)));
            ui.PickPointRequested += () => Guard("point", () => MainThread.Post(() => Interaction.Start(Interaction.PointCommand)));
            ui.ZoomRequested += h => Guard("zoom", () => Zoom(h));
            ui.UndoTurnRequested += () => Guard("undo", UndoTurn);
            ui.EditLastRequested += () => Guard("edit", EditLast);
            ui.RetryRequested += () => Guard("retry", Retry);
            ui.ConfirmAnswered += (id, yes) => Guard("confirm", () => AnswerConfirm(id, yes));
            ui.ExportRequested += () => Guard("export", () => MainThread.Post(Export));
            ui.SettingsChanged += s => Guard("settings", () => OnSettingsChanged(s));
            ui.AddSkillRequested += () => Guard("add skill", () => MainThread.Post(AddSkill));
            ui.SkillToggled += (n, on) => Guard("toggle skill", () => ToggleSkill(n, on));
            ui.SkillEditRequested += (n, mode) => Guard("edit skill", () => EditSkill(n, mode));
            ui.CaptureScreenRequested += () => Guard("capture", () => MainThread.Post(CaptureScreen));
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
            ui.MentionSource = () => Interaction.DrawingNames(AcApp.DocumentManager.MdiActiveDocument);
            ui.LayerSource = () => Interaction.LayerRows(AcApp.DocumentManager.MdiActiveDocument);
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

            var dm = AcApp.DocumentManager;
            dm.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
            dm.DocumentActivated += OnDocumentActivated;
            dm.DocumentCreated += OnDocumentCreated;
            DrawingHistory.Instance.ObjectChanged += OnDbChanged; // one subscription to the database events for the whole plugin
            AcApp.SystemVariableChanged += OnSystemVariableChanged;
            // AutoCAD's own theme notification; COLORTHEME above still covers the versions without it.
            AcadTheme.Subscribe(() => Quiet("acad theme", OnAcadThemeChanged));
        }

        private void OnAcadThemeChanged()
        {
            if (_disposed) return;
            Ui.Dispatcher.BeginInvoke((Action)(() => Quiet("acad theme", ApplyTheme)));
        }

        private ChatControl Ui => _palette.Control;

        // ================================================================= palette lifecycle

        /// <summary>CLAUDECHAT: show the palette, start IPC + sidecar the first time.</summary>
        public void ShowPalette()
        {
            _palette.Show();
            if (!_started)
            {
                _started = true;
                Ui.ApplySettings(_settings);
                ApplyTheme();
                Ui.SetTemplates(QuickTemplates.LoadAll(PluginPaths.TemplatesFile, QuickTemplates.UserFile));
                InitSkills();
                _macroStore = new MacroStore(MacrosRoot);
                Ui.SetMacros(_macroStore.List());
                foreach (Document d in AcApp.DocumentManager) WatchDoc(d);
                LoadTranscriptFor(AcApp.DocumentManager.MdiActiveDocument);
                _ipc.Start();
                // v0.9.9: what the chat shows about versions follows the owner's "Kiểu thông báo" for this machine
                Activation.NoticeReceived -= OnNoticeReceived;
                Activation.NoticeReceived += OnNoticeReceived;
                UpdateService.CheckInBackground(OnUpdateFound); // phase 3: daily update check
                Ui.Enqueue(RefreshNotices); // the kept notice / newest release: the card is back at every AutoCAD start
                // v0.9.12: the owner's "Thời hạn" — warnings ahead, a lock right on time (also without network)
                Activation.TermReceived -= OnTermReceived;
                Activation.TermReceived += OnTermReceived;
                ScheduleTermLock();
                Ui.Enqueue(RefreshTermWarning);
            }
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
            _palette.Show();
            Ui.AddNote("Đang kiểm tra cập nhật...");
            UpdateService.DownloadAndStageAsync().ContinueWith(t =>
            {
                if (t.Exception != null)
                {
                    Logger.Error("update failed", t.Exception.GetBaseException());
                    Ui.AddNote("Cập nhật thất bại: " + t.Exception.GetBaseException().Message, true);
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
            _undoableTurns = 0;
            if (!_undoAvailable) return;
            _undoAvailable = false;
            Ui.SetUndoAvailable(false);
        }

        // ================================================================= settings / theme (9, 14, 19)

        private void OnSettingsChanged(PaletteSettings s)
        {
            string oldModel = _settings.Model, oldEffort = _settings.Effort, oldTheme = _settings.Theme;
            _settings.Scale = s.Scale;
            _settings.Model = s.Model;
            _settings.Effort = s.Effort;
            _settings.Theme = s.Theme;
            _settings.Notify = s.Notify;
            _settings.FontSize = s.FontSize;
            _settings.VisualCheck = s.VisualCheck;
            _settings.PlanFirst = s.PlanFirst;
            _settings.Suggestions = s.Suggestions;
            _settings.Hotkey = s.Hotkey;
            PluginApp.HotkeyEnabled = s.Hotkey;
            _settings.Versions = s.Versions;
            _settings.SnapshotNextToDrawing = s.SnapshotNextToDrawing;
            History.NextToDrawing = s.SnapshotNextToDrawing;
            _settings.Save();
            if (oldModel != s.Model || oldEffort != s.Effort) SendOptions();
            if (oldTheme != s.Theme) ApplyTheme();
        }

        private void SendOptions()
        {
            // "default" = back to the sidecar's model / the model's default effort
            _ipc.Send(new Dictionary<string, object>
            {
                ["type"] = "set_options",
                ["model"] = string.IsNullOrEmpty(_settings.Model) ? "default" : _settings.Model,
                ["effort"] = string.IsNullOrEmpty(_settings.Effort) ? "default" : _settings.Effort,
            });
        }

        private void ApplyTheme()
        {
            // Colors and font come from AutoCAD's own palette theme; COLORTHEME (and our built-in set)
            // are the fallback when that API is not reachable.
            var acad = AcadTheme.Read();
            bool dark = _settings.Theme == "dark"
                || (_settings.Theme != "light" && (acad?.IsDark ?? Theme.AutoCadIsDark()));
            // AutoCAD's colors only fit the theme they came from; its font fits either way.
            var paint = acad == null || acad.IsDark == null || acad.IsDark == dark ? acad : acad.FontOnly();
            Ui.SetDark(dark, paint);
            StatusTray.OnThemeChanged();
        }

        private void OnSystemVariableChanged(object sender, Autodesk.AutoCAD.ApplicationServices.SystemVariableChangedEventArgs e) =>
            Quiet("system variable", () => OnSystemVariableChangedCore(sender, e));

        private void OnSystemVariableChangedCore(object sender, Autodesk.AutoCAD.ApplicationServices.SystemVariableChangedEventArgs e)
        {
            if (e.Name.Equals("COLORTHEME", StringComparison.OrdinalIgnoreCase) && _settings.Theme == "auto") ApplyTheme();
        }

        // ================================================================= skills (+ Add skill)

        /// <summary>Skill folder of the plugin (Contents\skills in the bundle, repo\skills in dev).</summary>
        private string SkillsRoot => PluginPaths.SkillsDirectory ?? Path.Combine(PluginPaths.DllDirectory, "skills");

        private void InitSkills()
        {
            _skillStore = new SkillStore(SkillsRoot);
            try
            {
                // after an update: newer sample skills replace the installed ones the user never edited
                string pristine = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(SkillsRoot)) ?? "", SampleSkills.PristineFolderName);
                var samples = _skillStore.RefreshSamples(pristine);
                _skillStore.PristineDir = pristine; // an edited Default skill is put back from here (its edit moves to <name>-sua)
                var cleaned = SkillEditSession.CleanWorkRoot(SkillEditRoot); // "Sửa" working copies older than 7 days
                if (cleaned > 0) Logger.Info($"old skill working copies removed: {cleaned}");
                var untouched = _skillStore.DiscardUntouchedCopies(); // "Sửa" opened and closed without a change
                if (untouched.Count > 0) Logger.Info("untouched skill copies removed: " + string.Join(", ", untouched));
                if (samples.Updated.Count > 0) Logger.Info("sample skills updated: " + string.Join(", ", samples.Updated));
                if (samples.Kept.Count > 0) Logger.Info("sample skills kept (edited by the user): " + string.Join(", ", samples.Kept));
            }
            catch (Exception ex)
            {
                Logger.Warn("sample skills not refreshed: " + ex.Message);
            }
            Ui.WordAvailable = WordInstalled();
            Ui.SkillEditMode = _settings.SkillEditMode;
            RefreshSkills();
            // v0.9.6: skills the owner assigns to this machine in the Google Sheet arrive with the status check
            Activation.Skills = _skillStore;
            Activation.SkillsPushed -= OnSkillsPushed;
            Activation.SkillsPushed += OnSkillsPushed;
            try
            {
                Directory.CreateDirectory(_skillStore.Root);
                // edits made with "Sửa" (or in Explorer) are picked up automatically
                _skillWatcher = new FileSystemWatcher(_skillStore.Root, "*.md") { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.DirectoryName };
                FileSystemEventHandler h = (s, e) => ScheduleSkillReload();
                _skillWatcher.Changed += h;
                _skillWatcher.Created += h;
                _skillWatcher.Deleted += h;
                _skillWatcher.Renamed += (s, e) => ScheduleSkillReload();
                _skillWatcher.EnableRaisingEvents = true;
            }
            catch (Exception ex)
            {
                Logger.Warn("skills watcher unavailable: " + ex.Message);
            }
        }

        private readonly object _skillDebounceLock = new object();
        private DateTime _quietSkillReloadUntil; // a pushed pack shows its own toast, not "Skill đã thay đổi"

        private void OnSkillsPushed(List<PackChange> changes)
        {
            if (changes.Count == 0) return;
            _quietSkillReloadUntil = DateTime.UtcNow.AddSeconds(10);
            var msg = SkillPackLogic.Summary(changes);
            Ui.Enqueue(() =>
            {
                if (_disposed) return;
                RefreshSkills();
                ReloadSkillsInAgent();
                if (msg == null) return;
                Ui.AddNote(msg);
                Ui.ShowToast(msg, ChatControl.ToastKind.Info, 10);
            });
        }

        /// <summary>
        /// File watcher events come on several threads at once: one timer, pushed back 1.5 s by every event,
        /// so one save = one reload (two unlocked timers both fired before: two toasts, two restarts).
        /// </summary>
        private bool _disposed;

        private void ScheduleSkillReload()
        {
            lock (_skillDebounceLock)
            {
                if (_disposed) return; // a watcher event still in flight while AutoCAD closes
                if (_skillDebounce == null)
                    _skillDebounce = new System.Threading.Timer(_ => Ui.Enqueue(() =>
                    {
                        RefreshSkills();
                        ReloadSkillsInAgent();
                        if (DateTime.UtcNow >= _quietSkillReloadUntil)
                            Ui.ShowToast("Skill đã thay đổi — Claude dùng bản mới từ tin nhắn tiếp theo.", ChatControl.ToastKind.Info);
                    }), null, System.Threading.Timeout.Infinite, System.Threading.Timeout.Infinite);
                try { _skillDebounce.Change(1500, System.Threading.Timeout.Infinite); }
                catch (ObjectDisposedException) { }
            }
        }

        private List<SkillInfo> _library = new List<SkillInfo>();

        /// <summary>Re-reads the library (skill folder) and shows it with the skills of the current chat.</summary>
        private List<SkillInfo> RefreshSkills()
        {
            _library = _skillStore?.Scan() ?? new List<SkillInfo>();
            SwitchChatToEditedCopies();
            Ui.SetSkills(_library, ChatSkills());
            return _library;
        }

        /// <summary>
        /// A Default / Admin skill the user edited lives on as a You copy (&lt;name&gt;-sua): the current chat moves from
        /// the original to the copy (never both — two standards that disagree). Other chats keep what they use.
        /// </summary>
        private void SwitchChatToEditedCopies()
        {
            var switches = _skillStore?.TakeSwitches();
            if (switches == null || switches.Count == 0 || _transcript == null) return;
            var list = ChatSkillChoice();
            var moved = new List<string>();
            foreach (var (copy, original) in switches)
            {
                if (!list.Contains(original)) continue;
                list = SkillSelection.Toggle(SkillSelection.Toggle(list, original, false), copy, true);
                moved.Add($"{original} → {copy}");
            }
            if (moved.Count == 0) return;
            RememberChatSkills(list);
            SaveTranscript();
            ReloadSkillsInAgent();
            Ui.AddNote("Đoạn chat này chuyển sang bản cậu sửa: " + string.Join(", ", moved) + " (bản gốc vẫn giữ nguyên trong thư viện).");
        }

        /// <summary>
        /// Skills of the current chat: its own list ("−" / "+"), else those of the most recent chat (first time:
        /// the skills the user had added and enabled before; never the shipped samples). Missing skills are dropped.
        /// </summary>
        private List<string> ChatSkills() => SkillSelection.ForChat(_transcript?.Skills, _settings.LastSkills, _library);

        /// <summary>
        /// The chat's choice as the user made it, before dropping skills that are missing or broken right now
        /// (a SKILL.md being edited must not fall out of the chat for good). Stored on send / − / + / import only,
        /// so a drawing without a chat of its own keeps following the most recent chat until it is used.
        /// </summary>
        private List<string> ChatSkillChoice() => SkillSelection.Choice(_transcript?.Skills, _settings.LastSkills, _library);

        /// <summary>The chat's skill list changed (or a message was sent): it is the "most recent chat" for new chats.</summary>
        private void RememberChatSkills(List<string> list)
        {
            if (_transcript != null) _transcript.Skills = list.ToList();
            if (_settings.LastSkills == null || !_settings.LastSkills.SequenceEqual(list))
            {
                _settings.LastSkills = list.ToList();
                _settings.Save();
            }
        }

        private void ReloadSkillsInAgent() => _ipc.Send(new Dictionary<string, object> { ["type"] = "reload_skills" });

        /// <summary>"+ Add skill": pick .md files (default: the plugin's skill folder), copy, register, report.</summary>
        private void AddSkill()
        {
            if (_skillStore == null) InitSkills();
            if (!_skillStore.IsWritable())
            {
                Ui.AddErrorCard($"Không ghi được vào thư mục skill của plugin ({_skillStore.Root}). Nếu cậu cài cho mọi người dùng (ProgramData), hãy cài lại cho riêng tài khoản của cậu bằng Setup.exe.", false);
                return;
            }
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Chọn file skill (.md hoặc Word .docx)",
                Filter = "Skill (*.md; *.docx)|*.md;*.docx|Skill Markdown (*.md)|*.md|Word (*.docx)|*.docx",
                Multiselect = true,
                InitialDirectory = _skillStore.Root,
            };
            if (dlg.ShowDialog() != true) return;
            ImportSkillFiles(dlg.FileNames);
        }

        /// <summary>Imports skill files (+ Add skill, or a draft Claude wrote): conflict prompt, status notes, reload.</summary>
        private void ImportSkillFiles(IEnumerable<string> files)
        {
            if (_skillStore == null) InitSkills();
            if (!_skillStore.IsWritable())
            {
                Ui.AddErrorCard($"Không ghi được vào thư mục skill của plugin ({_skillStore.Root}).", false);
                return;
            }
            if (_skillWatcher != null) _skillWatcher.EnableRaisingEvents = false; // our own copies are not "edits"
            var added = new List<string>();
            try
            {
                foreach (var file in files)
                {
                    // v0.9.8: a Word file becomes SKILL.md (DocxToMarkdown), then the same checks as a .md file
                    var ext = Path.GetExtension(file).ToLowerInvariant();
                    bool word = ext == ".docx" || ext == ".doc";
                    string wordMd = null, dropped = null;
                    if (word && !FromWord(file, out wordMd, out dropped)) continue;
                    var suggested = Path.GetFileNameWithoutExtension(file);
                    var r = word ? _skillStore.ImportText(wordMd, suggested, file, false) : _skillStore.Import(file, false);
                    if (r.Status == SkillImportStatus.Conflict)
                    {
                        var answer = System.Windows.MessageBox.Show(
                            $"Plugin đã có skill \"{r.Name}\".\n\nThay bằng nội dung của file:\n{file} ?",
                            "ClaudeCAD — skill đã tồn tại", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question);
                        if (answer != System.Windows.MessageBoxResult.Yes) { Ui.AddNote($"Giữ nguyên skill \"{r.Name}\" (không thay)."); continue; }
                        r = word ? _skillStore.ImportText(wordMd, suggested, file, true) : _skillStore.Import(file, true);
                    }
                    if (word && dropped != null && r.Status != SkillImportStatus.Invalid)
                        Ui.AddNote($"Skill \"{r.Name}\" lấy từ Word; phần bị bỏ khi chuyển: {dropped}.");
                    switch (r.Status)
                    {
                        case SkillImportStatus.Invalid:
                            Ui.AddErrorCard(r.Message + "\n\nFile skill cần bắt đầu bằng:\n---\nname: ten-skill\ndescription: Khi nào dùng skill, các từ khóa...\n---", false);
                            break;
                        default:
                            added.Add(r.Name);
                            Ui.AddNote("✓ " + r.Message + " Đã dùng trong đoạn chat này; Claude áp dụng từ tin nhắn tiếp theo (vẫn nhớ cuộc chat).");
                            if (r.Warning != null)
                                Ui.AddErrorCard($"Skill \"{r.Name}\": plugin không đọc được bảng chuẩn, nên chưa tự áp chuẩn và tự kiểm theo bảng này. {r.Warning}\n\nSửa bằng nút Sửa trong danh sách Skill (định dạng bảng: xem skill mẫu ve-kien-truc).", false);
                            break;
                    }
                }
            }
            finally
            {
                if (_skillWatcher != null) _skillWatcher.EnableRaisingEvents = true;
            }
            if (added.Count == 0) return;
            _library = _skillStore.Scan();
            // a skill added with "+ Add skill" is used in the current chat right away
            var list = ChatSkillChoice();
            foreach (var n in added) list = SkillSelection.Toggle(list, n, true);
            RememberChatSkills(list);
            SaveTranscript();
            RefreshSkills();
            ReloadSkillsInAgent();
        }

        /// <summary>
        /// A Word file → skill Markdown. Without its own frontmatter the user names and describes the skill in a
        /// dialog (Cancel = not added). False when it cannot be used (the reason is shown).
        /// </summary>
        private bool FromWord(string file, out string md, out string dropped)
        {
            md = null;
            dropped = null;
            var c = DocxToMarkdown.Convert(file);
            if (c.Error != null)
            {
                Ui.AddErrorCard($"Không thêm được \"{Path.GetFileName(file)}\": {c.Error}.", false);
                return false;
            }
            dropped = c.Dropped.Count > 0 ? string.Join("; ", c.Dropped) : null;
            if (c.HasFrontmatter) { md = c.Markdown; return true; }
            var suggestion = SkillStore.Slugify(Path.GetFileNameWithoutExtension(file));
            var dlg = new UI.SkillInfoDialog(file, suggestion, dropped);
            if (dlg.ShowDialog() != true)
            {
                Ui.AddNote($"Chưa thêm \"{Path.GetFileName(file)}\" (đã hủy).");
                return false;
            }
            md = SkillStore.WithFrontmatter(dlg.SkillName, dlg.Description, c.Markdown);
            return true;
        }

        /// <summary>"+" / "−" in the skill list: use the skill in this chat or not (the library keeps it).</summary>
        private void ToggleSkill(string name, bool use)
        {
            if (_transcript == null) { Ui.SetToolStatus("Mở một bản vẽ trước."); return; }
            var list = SkillSelection.Toggle(ChatSkillChoice(), name, use);
            RememberChatSkills(list);
            SaveTranscript();
            RefreshSkills();
            Ui.SetToolStatus(use
                ? $"Đoạn chat này dùng skill {name} từ tin nhắn tiếp theo."
                : $"Đoạn chat này không dùng skill {name} nữa (vẫn còn trong thư viện, bấm + để dùng lại).");
        }

        // ================================================================= "Sửa" a skill: app / Open with / Word (v0.9.8)

        private static string SkillEditRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudeCAD", "skill-edit");
        private readonly Dictionary<string, (SkillEditSession session, FileSystemWatcher watcher)> _edits =
            new Dictionary<string, (SkillEditSession, FileSystemWatcher)>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _editPromptOpen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static bool WordInstalled()
        {
            try { using (var k = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey("Word.Application")) return k != null; }
            catch { return false; }
        }

        private static SkillEditMode ParseEditMode(string m) =>
            m == "word" ? SkillEditMode.Word : m == "openwith" ? SkillEditMode.OpenWith : SkillEditMode.App;

        /// <summary>
        /// "Sửa" (mode null = as chosen last time) / "▾ ▸ …". A You skill in an app opens in place; anything else opens a
        /// working copy, and its saves come back through <see cref="OnSkillEditSaved"/>: You → written into the skill,
        /// Default / Admin → "Tạo skill mới từ skill gốc" (the original is never written).
        /// </summary>
        private void EditSkill(string name, string mode)
        {
            if (_skillStore == null) return;
            if (mode != null && mode != _settings.SkillEditMode)
            {
                _settings.SkillEditMode = mode;
                _settings.Save();
                Ui.SkillEditMode = mode;
                RefreshSkills();
            }
            var m = ParseEditMode(mode ?? _settings.SkillEditMode);
            if (m == SkillEditMode.Word && !WordInstalled())
            {
                Ui.SetToolStatus("Máy này chưa cài Microsoft Word — bấm ▾ ở nút Sửa để chọn cách mở khác.");
                return;
            }
            SkillEditSession session;
            try { session = SkillEditSession.Start(_skillStore, name, m, SkillEditRoot); }
            catch (Exception ex)
            {
                Ui.AddErrorCard($"Không mở được skill \"{name}\" để sửa: {ex.Message}", false);
                return;
            }
            if (!session.InPlace) WatchSkillEdit(session);
            var file = session.WorkFile;
            try
            {
                if (m == SkillEditMode.OpenWith)
                    Process.Start(new ProcessStartInfo("rundll32.exe", "shell32.dll,OpenAs_RunDLL " + file) { UseShellExecute = false });
                else if (m == SkillEditMode.Word)
                {
                    try { Process.Start(new ProcessStartInfo("winword.exe", "\"" + file + "\"") { UseShellExecute = true }); }
                    catch { Process.Start(new ProcessStartInfo(file) { UseShellExecute = true }); }
                }
                else Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
            }
            catch
            {
                if (m == SkillEditMode.Word) { Ui.AddErrorCard("Không mở được Word.", false); return; }
                Process.Start("notepad.exe", "\"" + file + "\""); // no .md editor associated
            }
            string how = m == SkillEditMode.Word ? "bằng Word" : m == SkillEditMode.OpenWith ? "bằng ứng dụng cậu chọn" : "";
            Ui.SetToolStatus(session.Target != null
                ? $"Đang mở {name} {how} — lưu file là xong, plugin tự nạp lại.".Replace("  ", " ")
                : $"Đang mở bản sao của {name} ({session.Label}) {how}. Bản gốc giữ nguyên; lưu xong plugin hỏi tên + mô tả để tạo skill mới.".Replace("  ", " "));
        }

        private void WatchSkillEdit(SkillEditSession session)
        {
            var dir = Path.GetDirectoryName(session.WorkFile);
            var fileName = Path.GetFileName(session.WorkFile);
            var w = new FileSystemWatcher(dir) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
            System.Threading.Timer debounce = null;
            void Poke(string changed)
            {
                if (!string.Equals(Path.GetFileName(changed), fileName, StringComparison.OrdinalIgnoreCase)) return;
                // Word saves through temp files and renames: wait until it is done
                if (debounce == null) debounce = new System.Threading.Timer(_ => Ui.Enqueue(() => Guard("skill edit saved", () => OnSkillEditSaved(session, 0))), null, 2000, System.Threading.Timeout.Infinite);
                else debounce.Change(2000, System.Threading.Timeout.Infinite);
            }
            w.Changed += (s, e) => Poke(e.FullPath);
            w.Created += (s, e) => Poke(e.FullPath);
            w.Renamed += (s, e) => Poke(e.FullPath);
            w.EnableRaisingEvents = true;
            _edits[session.WorkFile] = (session, w);
        }

        /// <summary>A working copy was saved: write it into the You skill, or offer "Tạo skill mới" for Default / Admin.</summary>
        private void OnSkillEditSaved(SkillEditSession session, int attempt)
        {
            if (_disposed || _skillStore == null) return;
            var r = session.Read();
            if (r.Error != null)
            {
                if (attempt < 3) // still being written (Word keeps the file busy for a moment)
                {
                    System.Threading.Tasks.Task.Delay(3000).ContinueWith(_ => Ui.Enqueue(() => Guard("skill edit saved", () => OnSkillEditSaved(session, attempt + 1))));
                    return;
                }
                Ui.AddErrorCard($"Không đọc được bản sửa của \"{session.Original}\": {r.Error}.", false);
                return;
            }
            if (!r.Changed) return;
            var extra = (r.Dropped != null ? $"\n\nPhần bị bỏ khi chuyển từ Word: {r.Dropped}." : "");
            if (session.Target != null)
            {
                if (r.Warning != null)
                {
                    var answer = System.Windows.MessageBox.Show(
                        $"Bản sửa của skill \"{session.Target}\" có lỗi:\n\n{r.Warning}\n\nPlugin không tự áp chuẩn theo phần bảng bị lỗi. Vẫn lưu?" + extra,
                        "ClaudeCAD — kiểm skill", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning);
                    if (answer != System.Windows.MessageBoxResult.Yes) { Ui.AddNote($"Chưa lưu bản sửa vào \"{session.Target}\" — sửa lại rồi lưu lần nữa."); return; }
                }
                try
                {
                    _quietSkillReloadUntil = DateTime.UtcNow.AddSeconds(10);
                    _skillStore.SaveBody(session.Target, r.Body);
                    session.Accept(r);
                }
                catch (Exception ex) { Ui.AddErrorCard($"Không lưu được vào skill \"{session.Target}\": {ex.Message}", false); return; }
                RefreshSkills();
                ReloadSkillsInAgent();
                Ui.AddNote($"✓ Đã lưu bản sửa vào skill \"{session.Target}\"; Claude dùng bản mới từ tin nhắn tiếp theo." + (r.Dropped != null ? $" Phần bị bỏ khi chuyển từ Word: {r.Dropped}." : ""));
                return;
            }
            if (!_editPromptOpen.Add(session.WorkFile)) return; // one popup at a time per working copy
            try
            {
                var notice = (r.Warning != null ? "Lưu ý: " + r.Warning + "." : null);
                if (r.Dropped != null) notice = (notice == null ? "" : notice + " ") + "Bỏ khi chuyển từ Word: " + r.Dropped + ".";
                var dlg = UI.SkillInfoDialog.ForEditedSkill(session.Original, session.Label, r.SuggestedName, r.SuggestedDescription, notice,
                    (n, d) =>
                    {
                        var why = SkillStore.CheckNewSkillInfo(n, d);
                        if (why != null) return why;
                        var slug = SkillStore.Slugify(n);
                        return _skillStore.Scan().Any(k => k.Name == slug) ? $"Thư viện đã có skill \"{slug}\": đặt tên khác." : null;
                    });
                if (dlg.ShowDialog() != true)
                {
                    Ui.AddNote($"Chưa tạo skill mới từ \"{session.Original}\". Bản sửa vẫn giữ: lưu lần nữa là plugin hỏi lại.");
                    return;
                }
                _quietSkillReloadUntil = DateTime.UtcNow.AddSeconds(10);
                var (made, error) = _skillStore.CreateEditedCopy(session.Original, dlg.SkillName, dlg.Description, r.Body);
                if (error != null) { Ui.AddErrorCard($"Chưa tạo được skill mới: {error}", false); return; }
                session.Target = made; // later saves of this copy go to the new skill
                session.Accept(r);
                RefreshSkills(); // the current chat moves from the original to the new skill
                ReloadSkillsInAgent();
                Ui.AddNote($"✓ Đã tạo skill \"{made}\" (nhãn You) từ \"{session.Original}\"; bản gốc giữ nguyên. Lưu tiếp trong cửa sổ đang mở là cập nhật vào \"{made}\".");
            }
            finally { _editPromptOpen.Remove(session.WorkFile); }
        }

        // ================================================================= per-drawing history (17)

        private static string KeyFor(Document doc)
        {
            if (doc == null) return "(none)";
            try
            {
                // unsaved drawings ("Drawing1.dwg") must not share history across AutoCAD sessions
                return doc.IsNamedDrawing
                    ? ChatTranscript.KeyFor(doc.Name)
                    : "unsaved:" + Process.GetCurrentProcess().StartTime.Ticks.ToString(CultureInfo.InvariantCulture) + ":" + doc.Name.ToLowerInvariant();
            }
            catch
            {
                return "(none)";
            }
        }

        private void LoadTranscriptFor(Document doc)
        {
            SaveTranscript();
            // the request waiting for the usage limit belongs to the drawing we leave: never resend it into another one
            if (doc != _transcriptDoc)
            {
                if (CancelAutoRetry()) Ui.ShowToast("Đã hủy tự gửi lại vì cậu chuyển sang bản vẽ khác.", ChatControl.ToastKind.Info, 6);
                _lastPayload = null;
                _lastUserEntry = null;
            }
            _activationCardShown = false; // the card (if any) went away with the old conversation
            _chatGen++;
            _pendingConfirm = null;
            _pendingPlan = null;
            _transcriptDoc = doc;
            _transcript = _store.Load(KeyFor(doc), SafeDocName(doc));
            _undoAvailable = false;
            _undoableTurns = 0;
            _selection = null;
            Ui.SetSelectionChip(null, false);
            Ui.LoadTranscript(_transcript, false);
            Ui.SetReadOnly(_transcript.ReadOnly);
            Ui.ClearSuggestions();
            Ui.CloseDrawingPanels(); // notes / layer picker belong to the previous drawing
            UpdateNotesIndicator();
            RefreshVersions();
            if (_skillStore != null) RefreshSkills(); // this drawing's chat has its own skills
            SendSwitchSession();
        }

        private void SaveTranscript()
        {
            var t = _transcript;
            if (t != null) _store.Save(t);
        }

        private void SendSwitchSession()
        {
            var m = new Dictionary<string, object> { ["type"] = "switch_session" };
            if (!string.IsNullOrEmpty(_transcript?.SessionId)) m["session_id"] = _transcript.SessionId;
            _ipc.Send(m);
        }

        // ================================================================= sending

        /// <summary>Why the status bar icon should ask for attention when the running turn ends (null = no reason).</summary>
        private string _trayAttention;

        /// <summary>
        /// End of a turn on the status bar: the state dot, and a bubble when the chat is not in view
        /// (palette closed or rolled up) — with the palette open the news is already on screen.
        /// </summary>
        private void ReportTurnOnTray(ChatEntry assistant, string errorNote, bool limitHit)
        {
            string attention = _trayAttention;
            _trayAttention = null;
            if (!string.IsNullOrEmpty(errorNote) || limitHit) attention = limitHit ? "đã hết hạn mức sử dụng" : "lượt vừa rồi bị lỗi";
            StatusTray.Set(attention != null ? StatusTray.State.Attention
                : _ipc.IsConnected ? StatusTray.State.Ready : StatusTray.State.Offline, attention);
            if (!_settings.Notify || _palette.InView) return;
            string text = attention != null
                ? "Claude " + attention + "."
                : "Claude đã xong: " + (MarkdownLite.ToPlainText(assistant?.Text ?? "").Split('\n').FirstOrDefault(l => l.Trim().Length > 0)?.Trim() ?? "xem kết quả trong khung chat.");
            if (text.Length > 140) text = text.Substring(0, 140).TrimEnd() + "…";
            StatusTray.Bubble("ClaudeCAD", text);
        }

        /// <summary>Typed while a turn was running: sent as the next message when that turn ends cleanly.</summary>
        private ComposedMessage _queued;
        /// <summary>The running turn showed a confirmation / plan card: a queued message must not answer it.</summary>
        private bool _turnAsked;

        private void QueueWhileBusy(ComposedMessage m)
        {
            if (_macroRunning)
            {
                Ui.SetInputText(m.Text);
                Ui.SetToolStatus("Đợi macro chạy xong rồi gửi.");
                return;
            }
            if (_queued == null) _queued = m;
            else
            {
                // more ideas while waiting: one message, in the order they were typed
                _queued.Text = _queued.Text + "\n" + m.Text;
                _queued.Images.AddRange(m.Images);
            }
            Ui.SetQueued(_queued.Text);
        }

        /// <summary>Gives the queued message back to the input box (stop, error, a question to answer first).</summary>
        private void ReturnQueuedToInput()
        {
            var q = _queued;
            _queued = null;
            Ui.SetQueued(null);
            if (q != null && !string.IsNullOrWhiteSpace(q.Text)) Ui.SetInputText(q.Text);
        }

        private void SendComposed(ComposedMessage m)
        {
            if (_busy) { QueueWhileBusy(m); return; }
            if (!RequireActivation()) { Ui.SetInputText(m.Text); return; }
            if (DateTime.UtcNow < _restartingUntil)
            {
                // the old assistant is being stopped: a message now would start a turn that dies with it
                Ui.SetInputText(m.Text);
                Ui.SetToolStatus("Trợ lý đang khởi động lại — đợi vài giây rồi gửi lại.");
                return;
            }
            if (IsVersionDoc(AcApp.DocumentManager.MdiActiveDocument))
            {
                Ui.SetInputText(m.Text);
                Ui.SetToolStatus("Đang xem phiên bản cũ (chỉ xem) — bấm \"Đóng — về bản hiện tại\" rồi chat.");
                return;
            }
            if (!_ipc.IsConnected)
            {
                Ui.AddErrorCard("Chưa kết nối được với trợ lý. Đợi vài giây rồi bấm Thử lại, hoặc gõ lệnh CLAUDECHATRESTART.", false);
                Ui.SetInputText(m.Text);
                _sidecar.EnsureStarted();
                return;
            }
            if (_editing)
            {
                _editing = false;
                if (_undoAvailable)
                {
                    // feature 20: undo the previous turn first, send once AutoCAD finished the U
                    var refused = Interaction.UndoOnce();
                    if (refused != null)
                    {
                        _editing = true;
                        Ui.SetInputText(m.Text);
                        Ui.SetToolStatus("Chưa hoàn tác được lượt trước: " + refused);
                        return;
                    }
                    _afterUndo = m;
                    _undoAvailable = false;
                    Ui.SetUndoAvailable(false);
                    Ui.AddNote("Đang hoàn tác lượt trước để làm lại theo yêu cầu đã sửa...");
                    Task.Delay(8000).ContinueWith(_ => MainThread.Post(() =>
                    {
                        // U never ran (AutoCAD busy / focus elsewhere): do not send as if it had
                        var p = System.Threading.Interlocked.Exchange(ref _afterUndo, null);
                        if (p == null) return;
                        _editing = true;
                        Ui.SetInputText(p.Text);
                        Ui.AddErrorCard("AutoCAD chưa chạy lệnh U để hoàn tác lượt trước. Bấm vào bản vẽ rồi gửi lại, hoặc tự gõ U trước.", false);
                    }));
                    return;
                }
            }
            Send(m, false);
        }

        /// <summary>Builds and sends the user_message (main thread).</summary>
        private void Send(ComposedMessage m, bool edited, string confirm = null, string plan = null)
        {
            if (_busy) return;
            if (!RequireActivation()) return; // retry / edit / plan answers come here without SendComposed
            MaybeRecheckDevice();
            CancelAutoRetry(); // a new request replaces the one waiting for the limit
            Document doc = AcApp.DocumentManager.MdiActiveDocument;
            if (RefuseOnVersionTab(doc, m.Text)) return;
            if (doc != _transcriptDoc) LoadTranscriptFor(doc);

            var payload = new Dictionary<string, object> { ["type"] = "user_message", ["text"] = m.Text };
            if (doc != null) payload["drawing"] = SafeDocName(doc);
            // the skills of this chat: the assistant loads exactly these (and tells Claude about "−" / "+")
            payload["skills"] = ChatSkills().Cast<object>().ToList();
            RememberChatSkills(ChatSkillChoice()); // this chat is now the most recent one
            var attachments = new Dictionary<string, object>();
            int selCount = 0;
            if (m.IncludeSelection && _selection != null && _selection.Count > 0)
            {
                // layers unticked under the selection chip are left out
                var kept = LayerSelection.Filter(_selection.Handles, _selection.HandleLayers, m.ExcludedLayers);
                var keptSet = new HashSet<string>(kept, StringComparer.OrdinalIgnoreCase);
                var keptLayers = _selection.HandleLayers.Count == _selection.Handles.Count
                    ? LayerSelection.CountByLayer(_selection.Handles.Select((h, i) => keptSet.Contains(h) ? _selection.HandleLayers[i] : null).Where(l => l != null))
                    : new Dictionary<string, int>();
                selCount = kept.Count;
                var selDict = new Dictionary<string, object>
                {
                    ["handles"] = kept.Cast<object>().ToList(),
                    ["count"] = kept.Count,
                    ["summary"] = kept.Count == _selection.Count ? _selection.Summary : $"{kept.Count} đối tượng",
                };
                if (keptLayers.Count > 0) selDict["layers"] = keptLayers.ToDictionary(kv => kv.Key, kv => (object)kv.Value);
                if (kept.Count > 0) attachments["selection"] = selDict;
            }
            if (m.Layers.Count > 0)
            {
                attachments["layers"] = new Dictionary<string, object>
                {
                    ["names"] = m.Layers.Cast<object>().ToList(),
                    ["counts"] = m.Layers.ToDictionary(l => l, l => (object)(m.LayerCounts.TryGetValue(l, out var n) ? n : 0)),
                    ["total"] = m.Layers.Sum(l => m.LayerCounts.TryGetValue(l, out var n) ? n : 0),
                };
            }
            if (m.Images.Count > 0)
                attachments["images"] = m.Images.Select(i => (object)new Dictionary<string, object> { ["media_type"] = i.MediaType, ["data"] = i.Base64 }).ToList();
            if (attachments.Count > 0) payload["attachments"] = attachments;
            var ctx = new Dictionary<string, object>();
            if (!string.IsNullOrEmpty(_settings.Scale)) ctx["scale"] = _settings.Scale;
            if (_transcript?.ReadOnly == true) ctx["read_only"] = true;
            var notes = NotesFor(doc);
            if (notes != null) ctx["notes"] = notes;
            if (!_settings.VisualCheck) ctx["visual_check"] = false;
            if (!_settings.PlanFirst) ctx["plan_first"] = false;
            if (!_settings.Suggestions) ctx["suggestions"] = false;
            Dictionary<string, object> manual = null;
            string manualShort = null;
            try
            {
                bool hasConversation = _transcript != null && _transcript.Entries.Any(x => x.Role == "assistant");
                manual = History.TakeManualChanges(doc, KeyFor(doc), DrawingPathOf(doc), hasConversation, out manualShort);
            }
            catch (Exception ex) { Logger.Warn("manual changes not collected: " + ex.Message); }
            if (manual != null) ctx["manual_changes"] = manual;
            if (ctx.Count > 0) payload["context"] = ctx;
            if (edited) payload["edited"] = true;
            if (confirm != null) payload["confirm"] = confirm;
            if (plan != null) payload["plan"] = plan;

            var entry = new ChatEntry { Role = "user", Text = m.Text, SelectionCount = selCount, ImageCount = m.Images.Count, Layers = m.Layers.ToList() };
            _lastPayload = payload;
            _lastUserEntry = entry;
            _settings.AddHistory(m.Text);
            _settings.Save();
            if (selCount > 0) { _selection = null; Ui.SetSelectionChip(null, false); }
            if (manualShort != null)
            {
                var since = (manual.TryGetValue("since", out var sv) ? sv as string : "") == "previous" ? "từ lần chat trước" : "từ lượt chat trước";
                var note = $"✎ Bản vẽ đã được sửa ngoài khung chat {since}: {manualShort} — Claude sẽ đọc lại các đối tượng này trước khi làm.";
                Ui.AddNote(note);
                _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = note });
            }
            StartTurn(doc, payload, entry);
        }

        /// <summary>An old version (read-only copy) is the active drawing: chatting there would lose the conversation.</summary>
        private bool RefuseOnVersionTab(Document doc, string text)
        {
            if (!IsVersionDoc(doc)) return false;
            if (!string.IsNullOrEmpty(text)) Ui.SetInputText(text);
            Ui.SetToolStatus("Đang xem phiên bản cũ (chỉ xem) — bấm \"Đóng — về bản hiện tại\" rồi làm tiếp.");
            return true;
        }

        private void StartTurn(Document doc, Dictionary<string, object> payload, ChatEntry userEntry, bool toAgent = true)
        {
            if (RefuseOnVersionTab(doc, null)) return;
            lock (_gate)
            {
                // two Retry() posts in one pump cycle (auto-retry timer + "Thử lại") would start the same turn twice
                if (_busy) return;
                _busy = true;
                _turnCancelled = false;
                _turnSeq++;
                if (payload != null) payload["turn_id"] = "t-" + _turnSeq.ToString(CultureInfo.InvariantCulture);
                _turnDoc = doc;
                _turnInvalidReason = null;
                _turnStarted = DateTime.UtcNow;
                _assistant = new ChatEntry { Role = "assistant", Text = "" };
                _assistantText = new StringBuilder();
                _textBreak = false;
                _turnHandles.Clear();
                _lastError = null;
                _foreignChangeDuringTurn = false;
                _turnDb = doc?.Database;
                _turnStartDoc = doc;
                _turnLabel = userEntry?.Text ?? "";
                _versionChecked = false;
                _turnSuggestions.Clear();
                _transcript?.Entries.Add(userEntry);
            }
            _recorder.Clear();
            _changes.Clear();
            _selfCheck = null;
            _turnLayers = userEntry?.Layers?.ToList() ?? new List<string>();
            _turnSkillStandard = LoadStandard(ChatSkills());
            _turnStandard = StandardOverrides.Apply(_turnSkillStandard, _transcript?.Confirmed);
            // a slow (Wblock) version copy is prepared now, before any tool call can time out waiting for it
            if (_settings.Versions && doc != null)
            {
                try { History.PrepareVersion(doc, KeyFor(doc)); }
                catch (Exception ex) { Logger.Warn("version copy not prepared: " + ex.Message); }
            }
            History.TurnDb = doc?.Database; // changes from now on are Claude's, not manual
            Ui.ClearSuggestions();
            _undoAvailable = false;
            Ui.SetUndoAvailable(false);
            SaveTranscript();
            Ui.AddUserMessage(userEntry);
            Ui.SetBusy(true);
            _turnAsked = false;
            _trayAttention = null;
            StatusTray.Set(StatusTray.State.Busy);
            Ui.SetToolStatus(toAgent ? "Claude đang suy nghĩ..." : "Đang chạy macro...");
            Ui.BeginAssistant();
            if (!toAgent) return;
            _ipc.SendAsync(payload).ContinueWith(t =>
            {
                if (t.IsFaulted) Logger.Error("send user_message failed", t.Exception?.GetBaseException());
                if (t.IsFaulted || !t.Result) EndTurn("Gửi tin nhắn thất bại: mất kết nối với trợ lý.", true);
            });
        }

        private void Retry()
        {
            if (_busy || _lastPayload == null) return;
            if (!RequireActivation()) return; // no assistant (re)start on a machine without the owner's permission
            if (AcApp.DocumentManager.MdiActiveDocument != _transcriptDoc)
            {
                // the last request was made in another drawing (or that drawing was closed)
                Ui.SetToolStatus("Yêu cầu trước thuộc bản vẽ khác — gõ lại yêu cầu cho bản vẽ này.");
                return;
            }
            var copy = new ChatEntry { Role = "user", Text = _lastUserEntry?.Text ?? "", SelectionCount = _lastUserEntry?.SelectionCount ?? 0, ImageCount = _lastUserEntry?.ImageCount ?? 0, Layers = _lastUserEntry?.Layers?.ToList() ?? new List<string>() };
            if (!_ipc.IsConnected)
            {
                Ui.AddErrorCard("Vẫn chưa kết nối được với trợ lý.", true);
                _sidecar.EnsureStarted();
                return;
            }
            MainThread.Post(() => StartTurn(AcApp.DocumentManager.MdiActiveDocument, _lastPayload, copy));
        }

        private void EditLast()
        {
            if (_busy) return;
            var last = _transcript?.Entries.LastOrDefault(e => e.Role == "user");
            if (last == null) return;
            _editing = true;
            Ui.SetInputText(last.Text);
            Ui.SetToolStatus(_undoAvailable
                ? "Đang sửa yêu cầu trước: khi gửi, lượt trước sẽ được hoàn tác rồi làm lại."
                : "Đang sửa yêu cầu trước (lượt trước không thay đổi bản vẽ hoặc không còn hoàn tác được).");
        }

        private void AnswerConfirm(string id, bool yes)
        {
            if (_busy) { _pendingConfirm = (id, yes); return; } // the card arrived before the turn ended
            MainThread.Post(() => Send(new ComposedMessage { Text = yes ? "Đồng ý" : "Không, hủy thao tác đó." }, false, yes ? "yes" : "no"));
        }

        private void Cancel()
        {
            if (!_busy) return;
            if (_macroRunning) { _macroCancel = true; Ui.SetToolStatus("Đang dừng macro..."); return; }
            int seq = _turnSeq;
            ReturnQueuedToInput(); // stopping means rethinking: do not fire the queued message on its own
            Ui.SetToolStatus("Đang dừng...");
            _ipc.Send(new Dictionary<string, object> { ["type"] = "cancel" });
            Task.Delay(CancelGrace).ContinueWith(_ =>
            {
                if (_busy && seq == _turnSeq) EndTurn("Đã dừng lượt (trợ lý không phản hồi lệnh dừng).", false);
            });
        }

        private void NewChat()
        {
            if (_busy)
            {
                _ipc.Send(new Dictionary<string, object> { ["type"] = "cancel" });
                EndTurn(null, false);
            }
            _chatGen++;
            _pendingConfirm = null;
            _pendingPlan = null;
            ReturnQueuedToInput();
            if (_macroRunning) { _macroCancel = true; _macroRunning = false; }
            CancelAutoRetry();
            _lastPayload = null; // "Thử lại" must not resend the old request into the new chat
            _lastUserEntry = null;
            _activationCardShown = false;
            try { History.Reset(_transcriptDoc, KeyFor(_transcriptDoc), DrawingPathOf(_transcriptDoc)); }
            catch (Exception ex) { Logger.Warn("snapshot reset failed: " + ex.Message); }
            if (_transcript != null)
            {
                _transcript.Entries.Clear();
                _transcript.SessionId = null;
                _transcript.Skills = null; // a new chat starts with the skills of the most recent chat (LastSkills)
                _transcript.Confirmed = null; // values confirmed in the old chat are asked again
                SaveTranscript();
                Ui.LoadTranscript(_transcript, false);
            }
            _undoAvailable = false;
            if (_sidecar.State == SidecarState.Failed) { if (Activation.IsAllowed) _sidecar.Restart(); }
            else _ipc.Send(new Dictionary<string, object> { ["type"] = "new_session" });
        }

        /// <summary>Ends the current turn: closes the undo group, saves the transcript, unlocks the UI. Thread-safe.</summary>
        private void EndTurn(string errorNote, bool canRetry, Dictionary<string, object> usage = null)
        {
            ChatEntry assistant;
            HashSet<string> handles;
            DateTime started;
            int gen;
            Autodesk.AutoCAD.DatabaseServices.Database turnDb;
            Document turnStartDoc;
            List<string> suggestions;
            SelfCheckSummary selfCheck;
            lock (_gate)
            {
                if (!_busy) return;
                _busy = false;
                selfCheck = _selfCheck;
                _selfCheck = null;
                turnDb = _turnDb;
                _turnDb = null;
                turnStartDoc = _turnStartDoc;
                _turnStartDoc = null;
                suggestions = _turnSuggestions.ToList();
                _turnSuggestions.Clear();
                assistant = _assistant;
                _assistant = null;
                handles = new HashSet<string>(_turnHandles, StringComparer.OrdinalIgnoreCase);
                started = _turnStarted;
                gen = _chatGen;
                if (assistant != null)
                {
                    assistant.Text = _assistantText.ToString().Trim();
                    assistant.Handles = handles.ToList();
                }
            }
            // same Dispatcher queue as the streamed text/tool rows → runs after them
            Ui.Enqueue(() => MainThread.RunInAppContext(() =>
            {
                bool hadGroup = Undo.IsOpen;
                bool wrote = hadGroup && !_foreignChangeDuringTurn;
                if (hadGroup) _undoableTurns = wrote ? _undoableTurns + 1 : 0;
                Undo.End();
                var macroCalls = _recorder.Take();
                var changes = BuildChangeSummary(turnDb);
                History.TurnDb = null;
                History.DiscardPendingVersion(); // prepared for a turn that did not change the drawing
                try
                {
                    // the "biên bản": what the drawing looks like after this turn
                    if (turnStartDoc != null && !turnStartDoc.IsDisposed && gen == _chatGen)
                        History.AfterTurn(turnStartDoc, KeyFor(turnStartDoc), DrawingPathOf(turnStartDoc));
                }
                catch (Exception ex) { Logger.Warn("snapshot after turn failed: " + ex.Message); }
                if (gen != _chatGen)
                {
                    // New chat / drawing switch happened meanwhile: the old reply belongs nowhere
                    lock (_gate) { _turnDoc = null; _turnInvalidReason = null; }
                    Ui.DiscardAssistant();
                    Ui.SetBusy(false);
                    ReturnQueuedToInput(); // it was written for the other chat
                    _turnAsked = false;
                    _trayAttention = null;
                    StatusTray.Set(_ipc.IsConnected ? StatusTray.State.Ready : StatusTray.State.Offline);
                    return;
                }
                lock (_gate)
                {
                    _turnDoc = null;
                    _turnInvalidReason = null;
                }
                _undoAvailable = wrote;
                bool empty = assistant == null || (assistant.Text.Length == 0 && assistant.Tools.Count == 0);
                if (!empty)
                {
                    assistant.Changes = changes;
                    assistant.SelfCheck = selfCheck;
                    bool canMacro = macroCalls != null;
                    if (canMacro) { _turnMacros.Remove(assistant); _turnMacros.Add(assistant, macroCalls); }
                    _transcript?.Entries.Add(assistant);
                    Ui.EndProgress(string.IsNullOrEmpty(errorNote) && !_turnCancelled);
                    Ui.EndAssistant(assistant, wrote, canMacro);
                }
                else Ui.DiscardAssistant();
                // an agent error without any reply (login, rate limit, crash) becomes a retry card
                if (string.IsNullOrEmpty(errorNote) && empty && !string.IsNullOrEmpty(_lastError)) errorNote = _lastError;
                // the usage limit already has its own card for this turn: no second, generic "Lượt bị lỗi" card
                bool limitHit = _limitHitTurn == _turnSeq;
                if (limitHit) errorNote = null;
                else _rearmAutoRetry = false; // the resent request went through
                if (!string.IsNullOrEmpty(errorNote))
                {
                    _transcript?.Entries.Add(new ChatEntry { Role = "error", Text = errorNote });
                    Ui.AddErrorCard(errorNote, canRetry && _lastPayload != null);
                }
                SaveTranscript();
                Ui.SetBusy(false);
                if (_settings.Suggestions && suggestions.Count > 0 && string.IsNullOrEmpty(errorNote) && !limitHit) Ui.AddSuggestions(suggestions);
                if (usage != null) ShowUsage(usage);
                if (!limitHit) MaybeNotify(assistant, errorNote, started); // a turn stopped by the limit is not "xong"
                ReportTurnOnTray(assistant, errorNote, limitHit);
                if (_pendingSwitch)
                {
                    _pendingSwitch = false;
                    var active = AcApp.DocumentManager.MdiActiveDocument;
                    if (!IsVersionDoc(active) && active != _transcriptDoc) LoadTranscriptFor(active);
                }
                bool answering = _pendingConfirm.HasValue || _pendingPlan.HasValue;
                if (_pendingConfirm.HasValue) { var c = _pendingConfirm.Value; _pendingConfirm = null; AnswerConfirm(c.id, c.yes); }
                if (_pendingPlan.HasValue) { var pp = _pendingPlan.Value; _pendingPlan = null; AnswerPlan(pp.id, pp.kind); }
                if (_queued != null && !answering)
                {
                    // Send it only after a clean turn that asked nothing: after an error, a usage limit or a
                    // "đồng ý?" card the text goes back to the input box and the user decides.
                    bool clean = string.IsNullOrEmpty(errorNote) && !limitHit && !_turnAsked;
                    if (clean)
                    {
                        var q = _queued;
                        _queued = null;
                        Ui.SetQueued(null);
                        MainThread.Post(() => SendComposed(q));
                    }
                    else ReturnQueuedToInput();
                }
                _turnAsked = false;
            }));
        }

        private void MaybeNotify(ChatEntry assistant, string error, DateTime started)
        {
            if (!_settings.Notify || DateTime.UtcNow - started < NotifyAfter || !Notifier.AutoCadInBackground()) return;
            string text = error ?? MarkdownLite.ToPlainText(assistant?.Text ?? "").Split('\n').FirstOrDefault() ?? "Đã xong.";
            Notifier.Show(error != null ? "ClaudeCAD: lượt bị lỗi" : "ClaudeCAD đã xong", string.IsNullOrWhiteSpace(text) ? "Đã xong." : text);
        }

        private void ShowUsage(Dictionary<string, object> u)
        {
            double inT = u.TryGetValue("input_tokens", out var a) && a is double x ? x : 0;
            double outT = u.TryGetValue("output_tokens", out var b) && b is double y ? y : 0;
            string cost = u.TryGetValue("session_cost_usd", out var c) && c is double z ? $" · phiên ≈ ${z.ToString("0.00", CultureInfo.InvariantCulture)}" : "";
            _usageText = $"Lượt vừa rồi: ↑{Kilo(inT)} ↓{Kilo(outT)} token{cost}";
            Ui.SetUsage(_usageText);
        }

        private static string Kilo(double n) => n >= 1000 ? (n / 1000).ToString("0.0", CultureInfo.InvariantCulture) + "k" : n.ToString("0", CultureInfo.InvariantCulture);

        // ================================================================= drawing interaction (3, 4, 5)

        private void Zoom(List<string> handles)
        {
            if (handles == null || handles.Count == 0) return;
            MainThread.Post(() =>
            {
                int n = Interaction.ZoomAndHighlight(handles);
                if (n == 0) Ui.SetToolStatus("Các đối tượng này không còn trong bản vẽ đang mở.");
            });
        }

        private void UndoTurn()
        {
            if (_busy || !_undoAvailable) return;
            _undoAvailable = false;
            Ui.SetUndoAvailable(false);
            MainThread.Post(() =>
            {
                var refused = Interaction.UndoOnce();
                if (refused == null) Ui.AddNote("Đã hoàn tác lượt vừa rồi (một lệnh U).");
                else
                {
                    _undoAvailable = true;
                    Ui.SetUndoAvailable(true);
                    Ui.SetToolStatus(refused);
                }
            });
        }

        private void OnCommandEnded(object sender, CommandEventArgs e) => Quiet("command ended", () => OnCommandEndedCore(sender, e));

        private void OnCommandEndedCore(object sender, CommandEventArgs e)
        {
            var name = e.GlobalCommandName ?? "";
            if (name.StartsWith("CLAUDECAD_", StringComparison.OrdinalIgnoreCase)) return;
            if (name.Equals("U", StringComparison.OrdinalIgnoreCase))
            {
                // every U (the button, undo_last_turn, the user's own) removes the top undo group
                if (_undoableTurns > 0) _undoableTurns--;
                var p = System.Threading.Interlocked.Exchange(ref _afterUndo, null);
                if (p != null) { Send(p, true); return; }
            }
            if (_busy)
            {
                // a command run while Claude works lands inside the turn's undo group
                _foreignChangeDuringTurn = true;
                return;
            }
            if (!name.Equals("U", StringComparison.OrdinalIgnoreCase)) _undoableTurns = 0; // a manual command is on top of the stack now
            if (_undoAvailable)
            {
                // any other command (or the user's own U) makes "Hoàn tác lượt này" unsafe
                _undoAvailable = false;
                Ui.SetUndoAvailable(false);
            }
        }

        // ================================================================= v0.6: look at the drawing, read-only, notes

        /// <summary>"Chụp": the current view as an image attachment of the next message.</summary>
        private void CaptureScreen()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) { Ui.SetToolStatus("Không có bản vẽ nào đang mở."); return; }
            try
            {
                var r = Capture.Render(doc, null, null, 1280, null);
                Ui.AddImagePng(r.Png);
            }
            catch (Exception ex)
            {
                Logger.Error("capture failed", ex);
                Ui.AddNote("Không chụp được bản vẽ: " + ex.Message, true);
            }
        }

        private void SetReadOnly(bool on)
        {
            if (_transcript == null) return;
            if (_transcript.ReadOnly == on) return;
            _transcript.ReadOnly = on;
            SaveTranscript();
            var name = string.IsNullOrEmpty(_transcript.DrawingName) ? "bản vẽ này" : _transcript.DrawingName;
            Ui.AddNote(on
                ? $"🔒 Đã bật Chỉ xem cho {name}: Claude chỉ đọc, đo, hỏi đáp — mọi lệnh sửa bản vẽ đều bị chặn."
                : $"🔓 Đã tắt Chỉ xem: Claude được sửa {name}.");
        }

        private string DrawingPathOf(Document d)
        {
            try { return d != null && d.IsNamedDrawing ? d.Name : null; } catch { return null; }
        }

        private Document _notesDoc;

        private void OpenNotes()
        {
            _notesDoc = _transcriptDoc;
            var path = DrawingPathOf(_transcriptDoc);
            Ui.ShowNotes(ProjectNotes.LoadFolder(path), _transcript?.Notes ?? "", ProjectNotes.FolderFile(path));
        }

        private void SaveNotes(string folderText, string drawingText)
        {
            if (_notesDoc != _transcriptDoc)
            {
                Ui.AddNote("Ghi chú này được mở cho bản vẽ khác — không lưu. Mở lại Ghi chú cho bản vẽ đang mở.", true);
                return;
            }
            var path = DrawingPathOf(_transcriptDoc);
            if (folderText != null && path != null)
            {
                try { ProjectNotes.SaveFolder(path, folderText); }
                catch (Exception ex)
                {
                    Ui.AddErrorCard($"Không ghi được ghi chú dự án cạnh bản vẽ ({ProjectNotes.FolderFile(path)}): {ex.Message}. Ghi chú riêng bản vẽ vẫn được lưu.", false);
                }
            }
            if (_transcript != null)
            {
                _transcript.Notes = ProjectNotes.Clip(drawingText);
                SaveTranscript();
            }
            UpdateNotesIndicator();
            Ui.ShowToast("Đã lưu ghi chú — Claude nhận kèm từ tin nhắn tiếp theo.", ChatControl.ToastKind.Success);
        }

        private string NotesFor(Document doc) =>
            ProjectNotes.Combine(ProjectNotes.LoadFolder(DrawingPathOf(doc)), doc == _transcriptDoc ? _transcript?.Notes : null);

        private void UpdateNotesIndicator() => Ui.SetNotesIndicator(NotesFor(_transcriptDoc) != null);

        // ================================================================= v0.6: change summary ("Thêm · Sửa · Xóa")

        private ChangeSummary BuildChangeSummary(Autodesk.AutoCAD.DatabaseServices.Database db)
        {
            var snap = _changes.Snapshot();
            _changes.Clear();
            if (snap.Count == 0 || db == null || db.IsDisposed) return null;
            var items = new List<(string, string, string)>();
            var layoutOwner = new Dictionary<Autodesk.AutoCAD.DatabaseServices.ObjectId, bool>();
            try
            {
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    foreach (var (kind, h) in snap)
                    {
                        try
                        {
                            var id = Acad.IdFromHandle(db, h, true);
                            if (!(tr.GetObject(id, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead, true) is Autodesk.AutoCAD.DatabaseServices.Entity ent)) continue;
                            if (!layoutOwner.TryGetValue(ent.OwnerId, out var isLayout))
                            {
                                isLayout = tr.GetObject(ent.OwnerId, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead, true) is Autodesk.AutoCAD.DatabaseServices.BlockTableRecord btr && btr.IsLayout;
                                layoutOwner[ent.OwnerId] = isLayout;
                            }
                            if (isLayout) items.Add((kind, ent.Layer, h)); // not entities inside block definitions
                        }
                        catch { /* purged or never committed */ }
                    }
                    tr.Commit();
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("change summary failed: " + ex.Message);
                return null;
            }
            var s = ChangeSummary.Build(items);
            return s.IsEmpty ? null : s;
        }

        // ================================================================= v0.6: macros

        /// <summary>%AppData%\ClaudeCAD\macros: per user, survives plugin updates.</summary>
        private static string MacrosRoot =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClaudeCAD", "macros");

        private void SaveMacro(ChatEntry entry, string name)
        {
            if (_macroStore == null) _macroStore = new MacroStore(MacrosRoot);
            if (entry == null || !_turnMacros.TryGetValue(entry, out var calls))
            {
                Ui.AddNote("Không còn dữ liệu thao tác của lượt này để lưu macro (chỉ lưu được các lượt từ khi mở khung chat).", true);
                return;
            }
            var m = new Macro
            {
                Name = name.Trim(),
                Description = UserTextBefore(entry),
                Drawing = _transcript?.DrawingName ?? "",
                Calls = calls.Select(c => new MacroCall { Tool = c.Tool, Params = (Dictionary<string, object>)MacroLogic.DeepCopy(c.Params), ResultHandles = c.ResultHandles.ToList() }).ToList(),
            };
            m.BasePoint = BasePointOf(AcApp.DocumentManager.MdiActiveDocument, MacroLogic.CreatedHandles(m));
            if (_macroStore.Exists(m.Name))
            {
                var answer = System.Windows.MessageBox.Show($"Đã có macro \"{m.Name}\". Thay bằng lượt này?", "ClaudeCAD — macro", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question);
                if (answer != System.Windows.MessageBoxResult.Yes) { Ui.SetToolStatus("Giữ nguyên macro cũ."); return; }
            }
            try { _macroStore.Save(m); }
            catch (Exception ex) { Ui.AddErrorCard("Không lưu được macro: " + ex.Message, false); return; }
            var external = MacroLogic.ExternalHandles(m);
            Ui.AddNote($"✓ Đã lưu macro \"{m.Name}\" ({MacroLogic.Describe(m)}). Bấm Macro ▸ ▶ Chạy để vẽ lại mà không cần Claude"
                + (m.BasePoint != null ? ", hoặc 📍 Tại điểm để đặt ở chỗ khác." : ".")
                + (external.Count > 0 ? $" Lưu ý: macro dùng {external.Count} đối tượng có sẵn trong bản vẽ này; ở bản vẽ khác các lệnh đó sẽ báo lỗi." : ""));
            Ui.SetMacros(_macroStore.List());
            Ui.ShowToast($"Đã lưu macro \"{m.Name}\".", ChatControl.ToastKind.Success);
        }

        private string UserTextBefore(ChatEntry entry)
        {
            var list = _transcript?.Entries;
            if (list == null) return "";
            int i = list.IndexOf(entry);
            for (int k = (i < 0 ? list.Count : i) - 1; k >= 0; k--)
                if (list[k].Role == "user") return list[k].Text ?? "";
            return "";
        }

        /// <summary>Lower-left corner of the entities among the handles (null if none is a visible entity).</summary>
        private static double[] BasePointOf(Document doc, IEnumerable<string> handles)
        {
            if (doc == null) return null;
            Autodesk.AutoCAD.DatabaseServices.Extents3d? ext = null;
            using (var tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var h in handles)
                {
                    try
                    {
                        var id = Acad.IdFromHandle(doc.Database, h);
                        if (!(tr.GetObject(id, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead) is Autodesk.AutoCAD.DatabaseServices.Entity e)) continue;
                        var x = EntityInfo.Extents(e);
                        if (!x.HasValue) continue;
                        if (ext.HasValue) { var a = ext.Value; a.AddExtents(x.Value); ext = a; } else ext = x;
                    }
                    catch { }
                }
                tr.Commit();
            }
            return ext.HasValue ? new[] { Math.Round(ext.Value.MinPoint.X, 3), Math.Round(ext.Value.MinPoint.Y, 3) } : null;
        }

        private static List<string> EntityHandlesOnly(Document doc, IEnumerable<string> handles)
        {
            var list = new List<string>();
            using (var tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var h in handles)
                {
                    try
                    {
                        var id = Acad.IdFromHandle(doc.Database, h);
                        if (tr.GetObject(id, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead) is Autodesk.AutoCAD.DatabaseServices.Entity) list.Add(h);
                    }
                    catch { }
                }
                tr.Commit();
            }
            return list;
        }

        private void RunMacro(string name, bool atPoint)
        {
            if (!RequireActivation()) return;
            MaybeRecheckDevice();
            if (_busy) { Ui.SetToolStatus("Đợi lượt hiện tại xong rồi chạy macro."); return; }
            if (_macroStore == null) _macroStore = new MacroStore(MacrosRoot);
            Macro m;
            try { m = _macroStore.Load(name); }
            catch (Exception ex) { Ui.AddErrorCard($"Không đọc được macro \"{name}\": {ex.Message}", false); return; }
            if (m == null || m.Calls.Count == 0) { Ui.AddNote($"Macro \"{name}\" không còn hoặc trống.", true); Ui.SetMacros(_macroStore.List()); return; }
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) { Ui.SetToolStatus("Không có bản vẽ nào đang mở."); return; }
            if (doc != _transcriptDoc) LoadTranscriptFor(doc);
            if (_transcript?.ReadOnly == true)
            {
                Ui.AddErrorCard("Bản vẽ này đang bật 🔒 Chỉ xem — tắt Chỉ xem rồi chạy macro.", false);
                return;
            }
            if (atPoint)
            {
                if (m.BasePoint == null) return;
                Interaction.PickOnePoint(pt => MainThread.Post(() => StartMacro(m, pt)));
                return;
            }
            StartMacro(m, null);
        }

        /// <summary>Replays a macro as one turn (one undo group) without Claude: handles created by earlier calls are remapped.</summary>
        private async void StartMacro(Macro m, Autodesk.AutoCAD.Geometry.Point3d? at)
        {
            try
            {
                if (_busy) return;
                var doc = AcApp.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                if (doc != _transcriptDoc) LoadTranscriptFor(doc);
                var entry = new ChatEntry { Role = "user", Text = $"▶ Chạy macro \"{m.Name}\"" + (at.HasValue ? " tại " + Interaction.FormatPoints(new[] { at.Value }) : "") };
                if (RefuseOnVersionTab(doc, null)) return;
                _macroRunning = true;
                _macroCancel = false;
                StartTurn(doc, null, entry, toAgent: false);
                int seq = _turnSeq;
                bool Alive() => _busy && _turnSeq == seq && !_macroCancel;
                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                int ok = 0, failed = 0, n = 0;
                string firstError = null;
                // independent calls run together as one batch_execute (one transaction, one screen update)
                var groups = MacroLogic.PlanBatches(m.Calls, t => _dispatcher.TryGet(t, out var def) && !def.BatchForbidden, ToolDispatcher.MaxBatchCalls);
                var createdByMacro = new HashSet<string>(MacroLogic.CreatedHandles(m), StringComparer.OrdinalIgnoreCase);
                foreach (var group in groups)
                {
                    if (!Alive()) break;
                    // 1: a call that uses an object an earlier (failed) call should have created is skipped,
                    // never sent with the old handle (it could hit the user's own object)
                    var runnable = new List<int>();
                    foreach (var i in group)
                    {
                        var missing = MacroLogic.Unresolved(m.Calls[i].Params, createdByMacro, map);
                        if (missing.Count == 0) { runnable.Add(i); continue; }
                        failed++;
                        if (firstError == null) firstError = $"{m.Calls[i].Tool}: bỏ qua vì đối tượng {string.Join(", ", missing)} của bước trước không vẽ được";
                        AddToolLog(new ToolLogEntry { Tool = m.Calls[i].Tool, State = "error", Error = "bỏ qua: bước tạo đối tượng trước đó bị lỗi" });
                    }
                    var g = runnable;
                    if (g.Count == 0) continue;
                    if (g.Count == 1)
                    {
                        var c = m.Calls[g[0]];
                        var resp = await RunMacroCall(c.Tool, MacroLogic.Remap(c.Params, map) as Dictionary<string, object>, ++n);
                        if (resp.ok) { ok++; MacroLogic.Learn(map, c.ResultHandles, resp.handles); }
                        else { failed++; if (firstError == null) firstError = $"{c.Tool}: {resp.error}"; }
                        continue;
                    }
                    var calls = g.Select(i => (object)new Dictionary<string, object>
                    {
                        ["tool"] = m.Calls[i].Tool,
                        ["params"] = MacroLogic.Remap(m.Calls[i].Params, map),
                    }).ToList();
                    var batch = await RunMacroBatch(calls, ++n);
                    if (batch.error != null)
                    {
                        failed += g.Count;
                        if (firstError == null) firstError = "batch_execute: " + batch.error;
                        continue;
                    }
                    for (int k = 0; k < g.Count && k < batch.results.Count; k++)
                    {
                        var c = m.Calls[g[k]];
                        var r = batch.results[k];
                        if (r.ok) { ok++; MacroLogic.Learn(map, c.ResultHandles, r.handles); }
                        else { failed++; if (firstError == null) firstError = $"{c.Tool}: {r.error}"; }
                    }
                }
                string moved = "";
                if (at.HasValue && m.BasePoint != null && ok > 0 && Alive())
                {
                    var created = MacroLogic.CreatedHandles(m).Select(h => map.TryGetValue(h, out var nh) ? nh : null).Where(h => h != null).ToList();
                    var ents = EntityHandlesOnly(doc, created);
                    if (ents.Count > 0)
                    {
                        var disp = new List<object> { at.Value.X - m.BasePoint[0], at.Value.Y - m.BasePoint[1] };
                        var mv = await RunMacroCall("move_entities", new Dictionary<string, object> { ["handles"] = ents.Cast<object>().ToList(), ["displacement"] = disp }, ++n);
                        moved = mv.ok ? ", đã dời tới " + Interaction.FormatPoints(new[] { at.Value }) : ", không dời được: " + mv.error;
                    }
                }
                var text = $"Đã chạy macro **{m.Name}**: {ok}/{m.Calls.Count} lệnh OK"
                    + (failed > 0 ? $", {failed} lỗi (lỗi đầu: {firstError})" : "")
                    + moved
                    + (_macroCancel ? " — đã dừng giữa chừng" : "")
                    + ". Không dùng Claude, không tốn token. Gõ U một lần nếu cậu muốn hoàn tác cả macro.";
                if (_busy && _turnSeq == seq)
                {
                    lock (_gate) { _assistantText.Append(text); }
                    Ui.AppendAssistant(text);
                    EndTurn(null, false);
                }
            }
            catch (Exception ex)
            {
                Logger.Error("macro replay failed", ex);
                EndTurn("Macro bị lỗi: " + ex.Message, false);
            }
            finally
            {
                _macroRunning = false;
                _macroCancel = false;
            }
        }

        /// <summary>Runs several macro calls as one batch_execute; per-call results in order (error = the whole batch failed).</summary>
        private async Task<(List<(bool ok, List<string> handles, string error)> results, string error)> RunMacroBatch(List<object> calls, int n)
        {
            AddToolLog(new ToolLogEntry { Tool = "batch_execute", State = "running" });
            var sw = Stopwatch.StartNew();
            var resp = await _dispatcher.HandleAsync(new Dictionary<string, object> { ["id"] = "macro-" + n, ["tool"] = "batch_execute", ["params"] = new Dictionary<string, object> { ["calls"] = calls } });
            var log = new ToolLogEntry { Tool = "batch_execute", Ms = sw.ElapsedMilliseconds };
            var list = new List<(bool, List<string>, string)>();
            if (!(resp.TryGetValue("ok", out var okv) && okv is bool b && b))
            {
                var err = resp.TryGetValue("error", out var ev) ? ev as Dictionary<string, object> : null;
                var msg = err != null && err.TryGetValue("message", out var mv) ? mv as string : "lỗi";
                log.State = "error";
                log.Error = msg?.Length > 300 ? msg.Substring(0, 300) : msg;
                AddToolLog(log);
                return (list, msg ?? "lỗi");
            }
            var result = resp.TryGetValue("result", out var rv) ? rv as Dictionary<string, object> : null;
            var items = result != null && result.TryGetValue("results", out var rl) ? rl as List<object> : null;
            int okCount = 0, all = 0;
            foreach (var o in items ?? new List<object>())
            {
                var d = o as Dictionary<string, object>;
                bool callOk = d != null && d.TryGetValue("ok", out var co) && co is bool cb && cb;
                var hs = callOk ? MacroLogic.ResultHandles(d.TryGetValue("result", out var cr) ? cr : null) : new List<string>();
                string error = null;
                if (!callOk && d != null && d.TryGetValue("error", out var ce) && ce is Dictionary<string, object> ced && ced.TryGetValue("message", out var cm)) error = cm as string;
                if (callOk) { okCount++; lock (_gate) foreach (var h in hs) _turnHandles.Add(h); }
                all++;
                list.Add((callOk, hs, error ?? (callOk ? null : "lỗi")));
            }
            log.State = okCount == all ? "done" : "error";
            log.Summary = $"{okCount}/{all} lệnh OK";
            if (okCount != all) log.Error = $"{all - okCount} lệnh lỗi";
            AddToolLog(log);
            return (list, null);
        }

        private async Task<(bool ok, List<string> handles, string error)> RunMacroCall(string tool, Dictionary<string, object> p, int n)
        {
            var running = new ToolLogEntry { Tool = tool, State = "running" };
            AddToolLog(running);
            var sw = Stopwatch.StartNew();
            var resp = await _dispatcher.HandleAsync(new Dictionary<string, object> { ["id"] = "macro-" + n, ["tool"] = tool, ["params"] = p ?? new Dictionary<string, object>() });
            bool ok = resp.TryGetValue("ok", out var okv) && okv is bool b && b;
            var log = new ToolLogEntry { Tool = tool, State = ok ? "done" : "error", Ms = sw.ElapsedMilliseconds };
            var handles = new List<string>();
            string error = null;
            if (ok)
            {
                handles = MacroLogic.ResultHandles(resp.TryGetValue("result", out var r) ? r : null);
                lock (_gate) foreach (var h in handles) _turnHandles.Add(h);
                if (handles.Count > 0) log.Summary = handles.Count + " đối tượng";
            }
            else
            {
                var err = resp.TryGetValue("error", out var ev) ? ev as Dictionary<string, object> : null;
                error = err != null && err.TryGetValue("message", out var mv) ? mv as string : "lỗi";
                log.Error = error?.Length > 300 ? error.Substring(0, 300) : error;
            }
            AddToolLog(log);
            return (ok, handles, error);
        }

        private void AddToolLog(ToolLogEntry entry)
        {
            lock (_gate)
            {
                var a = _assistant;
                if (a != null)
                {
                    int idx = entry.State == "running" ? -1 : a.Tools.FindIndex(x => x.State == "running" && x.Tool == entry.Tool);
                    if (idx >= 0) a.Tools[idx] = entry; else a.Tools.Add(entry);
                }
            }
            Ui.UpdateTool(entry);
        }

        private void DeleteMacro(string name)
        {
            var answer = System.Windows.MessageBox.Show($"Xóa macro \"{name}\"?", "ClaudeCAD — macro", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning);
            if (answer != System.Windows.MessageBoxResult.Yes) return;
            if (_macroStore == null) _macroStore = new MacroStore(MacrosRoot);
            _macroStore.Delete(name);
            Ui.SetMacros(_macroStore.List());
            Ui.SetToolStatus($"Đã xóa macro \"{name}\".");
        }

        private void OpenMacrosFolder()
        {
            Directory.CreateDirectory(MacrosRoot);
            Process.Start("explorer.exe", "\"" + MacrosRoot + "\"");
        }

        // ================================================================= v0.6: templates, skill drafts, plans

        private void SaveTemplate(string title, string text)
        {
            try
            {
                var shipped = QuickTemplates.LoadAll(PluginPaths.TemplatesFile, null).Select(x => x.Name);
                var t = QuickTemplates.SaveUser(QuickTemplates.UserFile, title, text, false, shipped);
                Ui.SetTemplates(QuickTemplates.LoadAll(PluginPaths.TemplatesFile, QuickTemplates.UserFile));
                Ui.ShowToast($"Đã lưu mẫu lệnh /{t.Name} — gõ / để dùng lại.", ChatControl.ToastKind.Success);
            }
            catch (Exception ex)
            {
                Ui.AddErrorCard("Không lưu được mẫu lệnh: " + ex.Message, false);
            }
        }

        private static string SkillDraftsRoot =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudeCAD", "skill-drafts");

        private void ShowSkillDraft(string name, string description, string content)
        {
            var slug = SkillStore.Slugify(name);
            if (slug.Length == 0) slug = "skill-moi";
            if (string.IsNullOrWhiteSpace(content)) { Ui.AddNote("Claude gửi bản nháp skill trống.", true); return; }
            var dir = Path.Combine(SkillDraftsRoot, slug);
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, "SKILL.md");
            File.WriteAllText(file, content.Replace("\r\n", "\n"), new UTF8Encoding(false));
            Ui.AddSkillDraftCard(slug, description, file);
            _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = $"Bản nháp skill {slug}: {file}" });
            SaveTranscript();
        }

        private static void OpenFile(string file)
        {
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) return;
            try { Process.Start(new ProcessStartInfo(file) { UseShellExecute = true }); }
            catch { Process.Start("notepad.exe", "\"" + file + "\""); }
        }

        /// <summary>Steps of each plan card (by id), and the steps report_progress refers to (the approved plan).</summary>
        private readonly Dictionary<string, List<string>> _planSteps = new Dictionary<string, List<string>>();
        private List<string> _progressSteps;
        private bool _turnCancelled;

        private void AnswerPlan(string id, string kind)
        {
            if (_busy) { _pendingPlan = (id, kind); return; } // the card arrived before the turn ended
            switch (kind)
            {
                case "go":
                    lock (_gate) _progressSteps = _planSteps.TryGetValue(id, out var approved) ? approved : null;
                    MainThread.Post(() => Send(new ComposedMessage { Text = "Làm theo kế hoạch." }, false, null, "approved"));
                    break;
                case "edit":
                    Ui.SetInputText("Sửa kế hoạch: ");
                    Ui.SetToolStatus("Gõ điều cần đổi trong kế hoạch rồi gửi — Claude lập lại kế hoạch.");
                    break;
                default:
                    Ui.AddNote("Đã bỏ kế hoạch — Claude không làm gì thêm.");
                    _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = "Người dùng bỏ kế hoạch." });
                    SaveTranscript();
                    break;
            }
        }

        // ================================================================= v0.9.1: sign-in and first start

        private bool _loginRunning;

        /// <summary>"Đăng nhập Claude": the bundled Claude Code opens the browser; afterwards the assistant restarts with the new credentials.</summary>
        private void Login()
        {
            if (_loginRunning) { Ui.SetToolStatus("Cửa sổ đăng nhập Claude đang mở — làm theo hướng dẫn trên trình duyệt."); return; }
            bool started;
            try
            {
                started = ClaudeAuth.StartLogin(status => Ui.Enqueue(() =>
                {
                    _loginRunning = false;
                    if (status.LoggedIn == true)
                    {
                        if (ApiKeyStore.HasKey)
                            Ui.AddNote("✓ Đã đăng nhập Claude, nhưng plugin vẫn dùng API key đã lưu (được ưu tiên hơn tài khoản). Muốn dùng tài khoản Claude: ⚙ ▸ Dùng API key ▸ Xóa key đã lưu.", true);
                        else if (ClaudeAuth.ApiKeyInUse)
                            Ui.AddNote("✓ Đã đăng nhập Claude, nhưng máy đang đặt biến môi trường ANTHROPIC_API_KEY (được ưu tiên hơn tài khoản). Muốn dùng tài khoản Claude: xóa biến đó trong Windows rồi mở lại AutoCAD.", true);
                        else
                            Ui.AddNote("✓ Đã đăng nhập Claude. Trợ lý khởi động lại với tài khoản này — cậu gõ yêu cầu được rồi.");
                        Ui.ShowToast("Đã đăng nhập Claude.", ChatControl.ToastKind.Success);
                        RestartSidecarQuietly();
                    }
                    else Ui.AddLoginCard("Chưa đăng nhập xong (" + status.Label + "). Bấm lại để thử lần nữa.");
                }));
            }
            catch (Exception ex)
            {
                Logger.Error("login failed to start", ex);
                started = false;
            }
            if (!started)
            {
                Ui.AddErrorCard("Không tìm thấy Claude Code đi kèm plugin (thư mục agent\\node_modules). Cài lại ClaudeCAD bằng Setup.exe, hoặc đặt biến môi trường ANTHROPIC_API_KEY.", false);
                return;
            }
            _loginRunning = true;
            Ui.AddNote("Đang mở cửa sổ đăng nhập Claude: trình duyệt sẽ mở trang đăng nhập — chọn tài khoản Pro/Max, đồng ý, rồi quay lại AutoCAD. Cửa sổ đen tự đóng khi xong.");
        }

        // ================================================================= v0.9.2: usage limit

        private static string LimitLabel(string kind) =>
            kind == "five_hour" ? "hạn mức 5 giờ" : kind != null && kind.StartsWith("seven_day") ? "hạn mức tuần" : "hạn mức sử dụng";

        /// <summary>Limit reached: one card per turn in the conversation, plus a toast.</summary>
        private int _limitHitTurn = -1;
        private bool _rearmAutoRetry;
        private int _rearmCount;

        private void ShowLimitCard(string code, int turn)
        {
            if (_limitCardTurn == turn) return; // one card per turn (agent_error + rate_limit event)
            _limitCardTurn = turn;
            if (code == "billing_error")
            {
                Ui.AddLimitCard("Tài khoản Claude hết hạn mức thanh toán", "Gói đã hết hạn hoặc thanh toán bị lỗi. Kiểm tra trên claude.ai (Settings ▸ Billing), hoặc dùng API key.", null, false, false);
                Ui.ShowToast("Tài khoản Claude gặp lỗi thanh toán / hết hạn gói.", ChatControl.ToastKind.Error, 8);
                return;
            }
            var label = LimitLabel(_rateKind);
            var when = _rateResetsAt.HasValue ? $" Được dùng lại lúc {_rateResetsAt.Value:HH:mm dd/MM}." : " Đợi một lúc rồi thử lại.";
            var detail = $"Gói Claude đã dùng hết {label}.{when} Yêu cầu vừa rồi chưa được thực hiện" +
                         (_lastPayload != null ? " — bấm \"Tự gửi lại\" để plugin gửi lại khi có hạn mức." : ".") +
                         " Muốn dùng ngay: dùng API key Anthropic (trả theo lượng dùng).";
            if (_rearmAutoRetry)
            {
                _rearmAutoRetry = false;
                // only for a real, future reset time (else it would resend every 5 s), at most 3 times in a row, and
                // only when the resent turn did nothing yet (no objects changed: resending would do the work twice)
                if (_rateResetsAt.HasValue && _rateResetsAt.Value > DateTime.Now.AddMinutes(1) && _lastPayload != null
                    && _turnHandles.Count == 0 && _rearmCount < 3)
                {
                    _rearmCount++;
                    SetAutoRetry(true);
                }
            }
            else _rearmCount = 0;
            Ui.AddLimitCard("Đã chạm giới hạn sử dụng Claude", detail, _rateResetsAt, _lastPayload != null && _rateResetsAt.HasValue, _autoRetryOn);
            Ui.ShowToast($"Hết {label}" + (_rateResetsAt.HasValue ? $" — dùng lại lúc {_rateResetsAt.Value:HH:mm}" : ""), ChatControl.ToastKind.Error, 8);
            _transcript?.Entries.Add(new ChatEntry { Role = "error", Text = $"Hết {label}.{when}" });
        }

        /// <summary>"Tự gửi lại lúc …": resend the last request about a minute after the limit resets.</summary>
        private void SetAutoRetry(bool on)
        {
            _autoRetryTimer?.Dispose();
            _autoRetryTimer = null;
            _autoRetryOn = on && _rateResetsAt.HasValue && _lastPayload != null;
            if (!_autoRetryOn)
            {
                Ui.ShowToast(on ? "Chưa biết giờ làm mới hạn mức (hoặc không còn yêu cầu để gửi lại) — gửi lại tay khi có hạn mức." : "Đã hủy tự gửi lại.", ChatControl.ToastKind.Info, 6);
                return;
            }
            var due = _rateResetsAt.Value.AddSeconds(60) - DateTime.Now;
            if (due < TimeSpan.FromSeconds(5)) due = TimeSpan.FromSeconds(5);
            _autoRetryTimer = new System.Threading.Timer(_ => Ui.Enqueue(() =>
            {
                if (!_autoRetryOn) return;
                _autoRetryOn = false;
                if (_busy || _lastPayload == null) { Ui.ShowToast("Hạn mức đã làm mới — gửi lại yêu cầu khi cậu sẵn sàng.", ChatControl.ToastKind.Info, 8); return; }
                Ui.ShowToast("Hạn mức đã được làm mới — đang gửi lại yêu cầu vừa rồi.", ChatControl.ToastKind.Success, 6);
                _rearmAutoRetry = true; // hits the (next) limit again → wait for that one too
                Retry();
            }), null, due, System.Threading.Timeout.InfiniteTimeSpan);
            Ui.ShowToast($"Sẽ tự gửi lại lúc {_rateResetsAt.Value.AddSeconds(60):HH:mm} (cứ để AutoCAD mở).", ChatControl.ToastKind.Success, 5);
        }

        /// <summary>Turns "Tự gửi lại" off; true when it was on.</summary>
        private bool CancelAutoRetry()
        {
            _autoRetryTimer?.Dispose();
            _autoRetryTimer = null;
            if (!_autoRetryOn) return false;
            _autoRetryOn = false;
            return true;
        }

        // ================================================================= v0.9.2: account, bug report

        // "claude auth status" starts a process (up to 20 s): opening ⚙ again within 30 s reuses the answer.
        // Sign-in, sign-out and API key changes clear it.
        private string _accountText;
        private DateTime _accountAt = DateTime.MinValue;
        private int _accountGen;
        private void ForgetAccountStatus() { _accountAt = DateTime.MinValue; _accountGen++; }

        private void RefreshAccountStatus()
        {
            if (_accountText != null && DateTime.UtcNow - _accountAt < TimeSpan.FromSeconds(30))
            {
                Ui.SetAccountStatus(_accountText);
                return;
            }
            Ui.SetAccountStatus("Đang kiểm tra...");
            int gen = _accountGen;
            ClaudeAuth.StatusAsync().ContinueWith(t =>
            {
                var a = t.IsFaulted ? new AuthStatus { Error = t.Exception?.GetBaseException().Message } : t.Result;
                var extra = a.Method == "api_key_saved" ? " (" + ApiKeyStore.Mask(ApiKeyStore.Load()) + ")" : "";
                var text = "Đang dùng: " + a.Label + extra + (string.IsNullOrEmpty(_readyInfo) ? "" : " · " + _readyInfo);
                if (gen != _accountGen) return; // signed in / out or key changed meanwhile: this answer is stale
                if (a.Error == null) { _accountText = text; _accountAt = DateTime.UtcNow; }
                Ui.SetAccountStatus(text);
            });
        }

        /// <summary>"Đổi tài khoản": sign out, then the normal sign-in (browser) for another account.</summary>
        private void SwitchAccount()
        {
            if (ApiKeyStore.HasKey)
            {
                Ui.AddNote("Đang dùng API key đã lưu — bấm ⚙ ▸ Dùng API key ▸ Xóa key đã lưu nếu cậu muốn dùng tài khoản Claude.", true);
                return;
            }
            Ui.AddNote("Đang đăng xuất tài khoản hiện tại...");
            ClaudeAuth.LogoutAsync().ContinueWith(t => Ui.Enqueue(() =>
            {
                if (!t.Result) Ui.AddNote("Không đăng xuất được bằng Claude Code đi kèm; vẫn mở đăng nhập — chọn tài khoản khác trên trình duyệt.", true);
                Login();
            }));
        }

        private void Logout()
        {
            ClaudeAuth.LogoutAsync().ContinueWith(t => Ui.Enqueue(() =>
            {
                if (t.Result)
                {
                    Ui.AddNote(ApiKeyStore.HasKey
                        ? "Đã đăng xuất tài khoản Claude trên máy này. Trợ lý vẫn chạy bằng API key đã lưu (⚙ ▸ Dùng API key ▸ Xóa key đã lưu để ngừng)."
                        : ClaudeAuth.ApiKeyInUse
                            ? "Đã đăng xuất tài khoản Claude trên máy này. Trợ lý vẫn chạy bằng biến môi trường ANTHROPIC_API_KEY (xóa biến đó trong Windows để ngừng)."
                            : "Đã đăng xuất tài khoản Claude trên máy này. Bấm ⚙ ▸ Đăng nhập Claude để đăng nhập lại.");
                    RestartSidecarQuietly();
                }
                else Ui.AddErrorCard("Không đăng xuất được (không thấy Claude Code đi kèm plugin hoặc lệnh bị lỗi). Xóa tay file %USERPROFILE%\\.claude\\.credentials.json nếu cần.", false);
            }));
        }

        private void SaveApiKey(string key)
        {
            try { ApiKeyStore.Save(key); }
            catch (Exception ex) { Ui.AddErrorCard("Không lưu được API key: " + ex.Message, false); return; }
            Ui.AddNote($"✓ Đã lưu API key {ApiKeyStore.Mask(key)} (mã hóa cho tài khoản Windows này). Trợ lý khởi động lại và dùng key này thay cho tài khoản Claude.");
            Ui.ShowToast("Đã lưu API key — trợ lý đang khởi động lại.", ChatControl.ToastKind.Success);
            RestartSidecarQuietly();
        }

        private void ClearApiKey()
        {
            if (!ApiKeyStore.HasKey) { Ui.SetToolStatus("Chưa có API key nào được lưu."); return; }
            ApiKeyStore.Clear();
            Ui.AddNote("Đã xóa API key đã lưu. Trợ lý khởi động lại và dùng tài khoản Claude đã đăng nhập" +
                       (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY")) ? "." : " — lưu ý: biến môi trường ANTHROPIC_API_KEY vẫn đang được đặt và vẫn được ưu tiên."));
            RestartSidecarQuietly();
        }

        /// <summary>"Gửi báo cáo lỗi": zip on the Desktop, then Explorer shows it.</summary>
        private void ReportBug()
        {
            Ui.SetToolStatus("Đang gom thông tin báo cáo lỗi...");
            ClaudeAuth.StatusAsync().ContinueWith(t =>
            {
                var auth = t.IsFaulted ? new AuthStatus { Error = t.Exception?.GetBaseException().Message } : t.Result;
                MainThread.Post(() =>
                {
                    string info;
                    try { info = DiagnosticsBundle.Info(this, auth); }
                    catch (Exception ex) { info = "Không lấy được thông tin: " + ex.Message; }
                    System.Threading.Tasks.Task.Run(() =>
                    {
                        try
                        {
                            var zip = DiagnosticsBundle.Create(info);
                            Ui.AddNote($"✓ Đã tạo báo cáo lỗi: {zip}\nGửi file này cho người hỗ trợ (Zalo, email...). File gồm thông tin máy, log 3 ngày gần đây, kết quả tự kiểm tra và log cài đặt — không có lịch sử chat, bản vẽ hay API key. Muốn kèm kết quả tự kiểm tra mới nhất: gõ CLAUDECHATSELFTEST trước rồi bấm lại.");
                            Ui.ShowToast("Đã tạo báo cáo lỗi trên Desktop.", ChatControl.ToastKind.Success, 6);
                            try { Process.Start("explorer.exe", "/select,\"" + zip + "\""); } catch { }
                        }
                        catch (Exception ex)
                        {
                            Logger.Error("bug report failed", ex);
                            Ui.AddErrorCard("Không tạo được báo cáo lỗi: " + ex.Message + ". Gõ CLAUDECHATLOG để mở thư mục log và gửi tay.", false);
                        }
                    });
                });
            });
        }

        /// <summary>
        /// The "Bắt đầu" card: node, assistant, Claude sign-in, skills — with Login / Self-test buttons.
        /// autoLogin (first AutoCAD start after installing): when this Windows user is not signed in yet, the
        /// browser sign-in opens by itself, so the user only confirms there.
        /// </summary>
        public void ShowWelcome() => ShowWelcome(false);

        public void ShowWelcome(bool autoLogin)
        {
            ShowPalette();
            if (!Activation.IsActivated) { ShowActivationCard(); return; } // sign-in comes after the key
            if (!Activation.DeviceAllowed) { ShowLockedCard(); return; } // the owner locked / has not approved this machine
            ClaudeAuth.StatusAsync().ContinueWith(t =>
            {
                var auth = t.IsFaulted ? new AuthStatus { Error = t.Exception?.GetBaseException().Message } : t.Result;
                var node = PluginPaths.NodeExecutable;
                var checks = new List<(string, bool?, string)>
                {
                    ("Node.js", node != null, node == null ? "không thấy — cài lại bằng Setup.exe" : (node.IndexOf("ClaudeCAD.bundle", StringComparison.OrdinalIgnoreCase) >= 0 ? "đi kèm plugin" : node)),
                    ("Trợ lý (sidecar)", PluginPaths.AgentEntry != null, PluginPaths.AgentEntry == null ? "không thấy thư mục agent" : "sẵn sàng"),
                    ("Kích hoạt", true, "mã máy " + Activation.MachineCode),
                    ("Tài khoản Claude", auth.LoggedIn, auth.Label),
                    ("Skill", _skillStore != null, _skillStore == null ? "" : $"{_skillStore.Scan().Count} skill trong plugin"),
                };
                Ui.AddWelcomeCard(checks, auth.LoggedIn != true);
                if (autoLogin && auth.LoggedIn == false) Ui.Enqueue(Login); // not when the state is unknown
            });
        }

        // ================================================================= v0.9.4: activation

        private bool _activationCardShown;
        private bool _activating;
        private bool _autoRequested; // the automatic request is sent once per AutoCAD session at most

        /// <summary>False (and the matching 🔒 card is shown) while this machine may not use the plugin:
        /// no valid licence, or the owner's device list says Disabled / Chờ duyệt / unreachable too long.</summary>
        private bool RequireActivation()
        {
            if (Activation.IsAllowed) return true;
            if (!Activation.IsActivated)
            {
                ShowActivationCard(force: true); // the palette reuses the live card (brings it into view)
                Ui.SetToolStatus("Cần kích hoạt ClaudeCAD trên máy này trước. " + Activation.Contact + ".");
            }
            else
            {
                if (_uiAllowed != false)
                {
                    // the term ran out between two checks: lock now (the timer / hourly check would do the same)
                    _uiAllowed = false;
                    _sidecar.Stop();
                }
                ShowLockedCard();
                Ui.SetToolStatus(Activation.BlockedMessage);
            }
            return false;
        }

        /// <summary>
        /// The activation card. The first time per day on a machine without a licence the request (machine code +
        /// device name) is emailed to the owner by itself — like the installer does — so a copied or .zip install
        /// still reaches the owner.
        /// </summary>
        private void ShowActivationCard(bool force = false)
        {
            if (_activationCardShown && !force) return;
            _activationCardShown = true;
            bool auto = !_autoRequested && Activation.ShouldAutoRequest && Activation.ServiceUrl != null;
            if (auto) _autoRequested = true;
            Ui.AddActivationCard(Activation.MachineCode, Activation.DeviceName, Activation.Contact,
                auto ? "Đang gửi yêu cầu kích hoạt cho chủ plugin..." : "Bấm \"Gửi yêu cầu kích hoạt\" để chủ plugin nhận mã máy qua email, hoặc nhắn mã máy qua Zalo.",
                canCheck: Activation.ServiceUrl != null);
            if (auto) RequestActivation();
        }

        private void RequestActivation()
        {
            Activation.RequestAsync().ContinueWith(t =>
            {
                var (ok, msg) = t.IsFaulted ? (false, "Không gửi được yêu cầu: " + t.Exception?.GetBaseException().Message) : t.Result;
                Ui.SetActivationStatus(msg, !ok);
                if (ok) Ui.ShowToast("Đã gửi yêu cầu kích hoạt", ChatControl.ToastKind.Info, 5);
            });
        }

        private void SubmitActivation(string input)
        {
            if (_activating) return;
            _activating = true;
            Activation.ActivateAsync(input).ContinueWith(t =>
            {
                _activating = false;
                var (ok, msg) = t.IsFaulted ? (false, "Kích hoạt lỗi: " + t.Exception?.GetBaseException().Message) : t.Result;
                Ui.SetActivationStatus(msg, !ok, ok);
                if (!ok) return;
                Ui.ShowToast("Đã kích hoạt ClaudeCAD", ChatControl.ToastKind.Success, 6);
                Ui.Enqueue(() =>
                {
                    StartDeviceWatch();
                    _uiAllowed = Activation.IsAllowed;
                    if (Activation.IsAllowed)
                    {
                        _sidecar.EnsureStarted(); // not started while the machine had no licence
                        ShowWelcome(autoLogin: true); // next step: Claude sign-in (opens by itself when needed)
                    }
                    else
                    {
                        ShowLockedCard();
                        CheckDeviceStatus(manual: false); // an old status.txt may hide a fresh approval
                    }
                });
            });
        }

        // ================================================================= v0.9.4: device list (Google Sheet of the owner)

        private System.Threading.Timer _deviceTimer;
        private int _deviceChecking;

        /// <summary>🔒 card for a licensed machine the owner locked / has not approved; one live card.</summary>
        private void ShowLockedCard() => Ui.AddLockedCard(Activation.BlockedMessage);

        /// <summary>
        /// Checks the owner's decision now and then every hour (plus at every AutoCAD start; ~6 hours before v0.9.9),
        /// for activated machines (lock / unlock, the owner's notice) and for machines waiting for approval (Active in
        /// the sheet → licence, no key).
        /// </summary>
        private void StartDeviceWatch()
        {
            if (Activation.ServiceUrl == null || _deviceTimer != null) return;
            _deviceTimer = new System.Threading.Timer(_ => CheckDeviceStatus(manual: false), null,
                TimeSpan.FromSeconds(2), DeviceCheckInterval);
        }

        internal static readonly TimeSpan DeviceCheckInterval = TimeSpan.FromHours(1);

        // ================================================================= v0.9.9: owner notices (device management 2)

        private string _updateCardKey = "";  // the update card of this AutoCAD session: the same one is not shown again
        private bool _legacyNotePending;     // the daily check just found a newer release (old-style note)
        private string _legacyNotes = "";

        private void OnUpdateFound(UpdateManifest m)
        {
            _legacyNotes = m.Notes ?? "";
            _legacyNotePending = true;
            Ui.Enqueue(RefreshNotices);
        }

        private void OnNoticeReceived(NoticeCheck n) => Ui.Enqueue(RefreshNotices);

        /// <summary>
        /// One update card (or the old note) and the owner's new message, from the kept notice and the newest release
        /// (NoticeLogic.Decide). Runs on the UI thread after every status check and daily update check.
        /// </summary>
        private void RefreshNotices()
        {
            if (_disposed) return;
            try
            {
                var notice = Activation.IsAllowed ? Activation.Notice : null; // a locked machine: only the 🔒 card matters
                var p = NoticeLogic.Decide(UpdateService.CurrentVersion, notice, UpdateService.KnownLatest);
                if (p.Kind == UpdatePromptKind.LegacyNote)
                {
                    if (_legacyNotePending)
                    {
                        _legacyNotePending = false;
                        var msg = p.Title + (string.IsNullOrEmpty(_legacyNotes) ? "" : "\n" + _legacyNotes);
                        Ui.AddNote(msg);
                        Ui.ShowToast(msg, ChatControl.ToastKind.Info, 10);
                    }
                }
                else
                {
                    _legacyNotePending = false;
                    if (p.Kind == UpdatePromptKind.None && p.Version.Length > 0) Logger.Info("update " + p.Version + " not shown (owner: Không báo)");
                    if (p.Key != _updateCardKey)
                    {
                        _updateCardKey = p.Key;
                        if (p.Kind == UpdatePromptKind.None) Ui.RemoveUpdateCard();
                        else if (!p.Download) ShowUpdateCard(p);
                        else
                        {
                            // "Tải về" only for an installer that exists: a version never released (typed in the sheet)
                            // would open a GitHub 404 page. Offline / unknown → the button stays.
                            var key = p.Key;
                            UpdateService.InstallerExistsAsync(NoticeLogic.DownloadUrl(p.Version)).ContinueWith(t =>
                            {
                                bool? exists = t.Status == System.Threading.Tasks.TaskStatus.RanToCompletion ? t.Result : null;
                                Ui.Enqueue(() =>
                                {
                                    if (_disposed || _updateCardKey != key) return; // a newer decision replaced this card
                                    if (exists == false) Logger.Warn("no installer on the release page for " + p.Version);
                                    ShowUpdateCard(NoticeLogic.ApplyInstallerCheck(p, exists));
                                });
                            });
                        }
                    }
                }
                if (notice != null && notice.MessageId != null && !Activation.MessageShown(notice.MessageId))
                {
                    Activation.MarkMessageShown(notice.MessageId);
                    Ui.AddOwnerMessageCard(notice.MessageText);
                    Ui.ShowToast("Tin nhắn từ chủ plugin", ChatControl.ToastKind.Info, 8);
                }
            }
            catch (Exception ex) { Logger.Warn("notices not shown: " + ex.Message); }
        }

        private void ShowUpdateCard(UpdatePrompt p)
        {
            Ui.AddUpdateCard(p.Title, p.Detail, p.Download ? NoticeLogic.DownloadUrl(p.Version) : null, p.BelowMin);
            Ui.ShowToast(p.Title, p.BelowMin ? ChatControl.ToastKind.Warning : ChatControl.ToastKind.Info, 8);
        }

        /// <summary>
        /// Asks the activation service for this machine's signed status and locks / unlocks the palette when the
        /// owner's decision changed. manual = the user pressed "Kiểm tra lại" (always report the outcome).
        /// </summary>
        private void CheckDeviceStatus(bool manual) => CheckDeviceStatusAsync(manual);

        private System.Threading.Tasks.Task<(bool ok, string msg)> _deviceCheckTask;

        /// <summary>CheckDeviceStatus that can be awaited (v0.9.14 check now); a check already running is shared.</summary>
        private System.Threading.Tasks.Task<(bool ok, string msg)> CheckDeviceStatusAsync(bool manual)
        {
            if (Activation.ServiceUrl == null) return System.Threading.Tasks.Task.FromResult((false, "plugin này không có địa chỉ máy chủ kích hoạt"));
            if (System.Threading.Interlocked.Exchange(ref _deviceChecking, 1) == 1)
                return _deviceCheckTask ?? System.Threading.Tasks.Task.FromResult((true, ""));
            _lastDeviceCheck = DateTime.UtcNow;
            // what the palette shows now (not a fresh look at the clock: a term may have run out since the last check,
            // and the palette must then lock even when this check cannot reach the service)
            bool before = _uiAllowed ?? Activation.IsAllowed;
            var task = Activation.CheckStatusAsync().ContinueWith(t =>
            {
                System.Threading.Interlocked.Exchange(ref _deviceChecking, 0);
                var (ok, msg) = t.IsFaulted
                    ? (false, "Không kiểm tra được trạng thái: " + t.Exception?.GetBaseException().Message)
                    : t.Result;
                bool after = Activation.IsAllowed;
                _uiAllowed = after;
                Ui.Enqueue(RefreshTermWarning);
                if (after == before)
                {
                    if (manual) ShowGateStatus(msg, !ok);
                    return (ok, msg);
                }
                bool expired = Activation.TermExpired || Activation.DeviceStatus.Status == "expired";
                Ui.Enqueue(() =>
                {
                    if (after)
                    {
                        Ui.RemoveLockedCard();
                        Ui.SetActivationStatus("Chủ plugin đã duyệt máy này — đã kích hoạt.", false, done: true);
                        Ui.ShowToast("ClaudeCAD đã được mở khóa", ChatControl.ToastKind.Success, 6);
                        _sidecar.EnsureStarted();
                        ShowWelcome(autoLogin: true);
                    }
                    else
                    {
                        _sidecar.Stop(); // no assistant for a machine the owner locked
                        ShowLockedCard();
                        Ui.SetToolStatus(Activation.BlockedMessage);
                        Ui.ShowToast(expired ? "ClaudeCAD đã hết thời hạn sử dụng" : "ClaudeCAD đã bị chủ plugin tạm khóa", ChatControl.ToastKind.Warning, 8);
                    }
                });
                return (ok, msg);
            });
            _deviceCheckTask = task;
            return task;
        }

        // ================================================================= v0.9.14: check_updates / ⟳ Kiểm tra cập nhật

        private DateTime? _lastCheckNow;
        private Dictionary<string, object> _lastCheckNowResult;
        private readonly object _checkNowGate = new object();

        /// <summary>
        /// Asks the owner's server (status, notice, term) and GitHub (latest.json) now, shows the update card again
        /// (also one hidden with "Để sau") and returns what Claude / the ⚙ button says (NoticeLogic.Describe): the same
        /// decision as the card. At most once a minute (NoticeLogic.CheckNowGap), then the last answer. Runs off the
        /// AutoCAD main thread: the network may take seconds.
        /// </summary>
        internal async System.Threading.Tasks.Task<Dictionary<string, object>> CheckUpdatesNowAsync()
        {
            var now = DateTime.UtcNow;
            lock (_checkNowGate)
            {
                var wait = NoticeLogic.CheckNowWait(_lastCheckNow, now);
                if (wait != null)
                {
                    var last = _lastCheckNow.Value.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                    var secs = (int)Math.Ceiling(wait.Value.TotalSeconds);
                    var r = _lastCheckNowResult != null ? new Dictionary<string, object>(_lastCheckNowResult)
                        : new Dictionary<string, object> { ["say"] = "Đang kiểm tra." };
                    r["say"] = $"Vừa kiểm tra lúc {last}, thử lại sau {secs} giây. " + r["say"];
                    r["rate_limited"] = true;
                    return r;
                }
                _lastCheckNow = now;
            }
            var device = CheckDeviceStatusAsync(manual: false);
            var latest = UpdateService.CheckNowAsync(m => _legacyNotes = m.Notes ?? "");
            var both = System.Threading.Tasks.Task.WhenAll(device, latest);
            await System.Threading.Tasks.Task.WhenAny(both, System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(20))).ConfigureAwait(false); // the tool call times out at 30 s
            var errors = new List<string>();
            if (!device.IsCompleted || device.IsFaulted || !device.Result.ok) errors.Add("không hỏi được máy chủ của chủ plugin");
            bool latestRead = latest.IsCompleted && !latest.IsFaulted && latest.Result == null;
            if (!latestRead) errors.Add(latest.IsCompleted && !latest.IsFaulted && latest.Result != null ? latest.Result : "không đọc được danh sách bản mới trên GitHub");
            var at = DateTime.Now.ToString("HH:mm dd/MM", CultureInfo.InvariantCulture);

            Dictionary<string, object> result;
            if (!Activation.IsAllowed)
                result = new Dictionary<string, object> { ["current"] = "", ["update"] = null, ["download_button"] = false, ["checked_at"] = at, ["say"] = Activation.BlockedMessage };
            else
            {
                var notice = Activation.Notice;
                var raw = NoticeLogic.Decide(UpdateService.CurrentVersion, notice, UpdateService.KnownLatest);
                var shown = raw;
                if (raw.Download)
                {
                    bool? exists = null;
                    var ie = UpdateService.InstallerExistsAsync(NoticeLogic.DownloadUrl(raw.Version));
                    if (await System.Threading.Tasks.Task.WhenAny(ie, System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(6))).ConfigureAwait(false) == ie
                        && ie.Status == System.Threading.Tasks.TaskStatus.RanToCompletion) exists = ie.Result;
                    shown = NoticeLogic.ApplyInstallerCheck(raw, exists);
                }
                bool pinned = notice != null && notice.Ok && notice.Pin != null;
                result = NoticeLogic.Describe(shown, UpdateService.CurrentVersion, latestRead, pinned, at, errors.Count == 0 ? null : string.Join("; ", errors));
                Ui.Enqueue(() => Guard("update card", () =>
                {
                    if (_disposed) return;
                    if (raw.Kind == UpdatePromptKind.LegacyNote)
                    {
                        _legacyNotePending = true; // the note again, as right after the daily check
                        RefreshNotices();
                        return;
                    }
                    _updateCardKey = raw.Key;
                    if (raw.Kind == UpdatePromptKind.None) Ui.RemoveUpdateCard();
                    else Ui.AddUpdateCard(shown.Title, shown.Detail, shown.Download ? NoticeLogic.DownloadUrl(shown.Version) : null, shown.BelowMin);
                }));
            }
            Logger.Info("check updates now: " + result["say"]);
            lock (_checkNowGate) _lastCheckNowResult = result;
            return result;
        }

        /// <summary>⚙ ⟳ "Kiểm tra cập nhật": the same check, the answer as a note in the chat.</summary>
        private async void CheckUpdatesFromMenu()
        {
            try
            {
                Ui.ShowToast("Đang kiểm tra cập nhật…", ChatControl.ToastKind.Info, 3);
                var r = await CheckUpdatesNowAsync().ConfigureAwait(false);
                Ui.AddNote("⟳ " + r["say"]);
            }
            catch (Exception ex)
            {
                Logger.Warn("check updates (menu) failed: " + ex.Message);
                Ui.AddNote("Không kiểm tra được cập nhật: " + ex.Message, true);
            }
        }

        // ================================================================= v0.9.13: the owner's decision reaches a machine in use sooner

        private DateTime _lastDeviceCheck = DateTime.MinValue;

        /// <summary>A machine in use asks again when the last check is older than this (besides the hourly check).</summary>
        internal static readonly TimeSpan RecheckWhenUsed = TimeSpan.FromMinutes(15);

        /// <summary>
        /// Before 0.9.13 a palette left open picked up "Disabled" only at the hourly check (6 hours before 0.9.9), which
        /// looked like "Disabled but still working". Now every request also starts a background check when the last
        /// one is older than RecheckWhenUsed: the request goes ahead, and a Disabled answer locks the palette (and stops
        /// the assistant) a few seconds later. No extra calls while nobody uses the machine.
        /// </summary>
        private void MaybeRecheckDevice()
        {
            if (Activation.ServiceUrl != null && DateTime.UtcNow - _lastDeviceCheck > RecheckWhenUsed) CheckDeviceStatus(manual: false);
        }

        // ================================================================= v0.9.12: usage term per machine

        private bool? _uiAllowed;                     // the palette is unlocked (true) / shows a 🔒 card (false)
        private System.Threading.Timer _termTimer;    // fires right after the term ends

        private void OnTermReceived(TermCheck t)
        {
            ScheduleTermLock();
            Ui.Enqueue(RefreshTermWarning);
        }

        /// <summary>
        /// A one-shot timer at the end of the term: the palette locks on time even if AutoCAD stays open and the
        /// network is down (the check then finds the kept term expired). Ends further than 40 days away are left to
        /// the hourly check, which reschedules this.
        /// </summary>
        private void ScheduleTermLock()
        {
            try
            {
                _termTimer?.Dispose();
                _termTimer = null;
                var t = Activation.Term;
                if (_disposed || t == null || !t.Limited) return;
                var due = t.ExpiresUtc.Value - DateTime.UtcNow + TimeSpan.FromSeconds(2);
                if (due <= TimeSpan.Zero || due > TimeSpan.FromDays(40)) return;
                _termTimer = new System.Threading.Timer(_ => CheckDeviceStatus(manual: false), null, due, System.Threading.Timeout.InfiniteTimeSpan);
            }
            catch (Exception ex) { Logger.Warn("term timer: " + ex.Message); }
        }

        /// <summary>"Còn N ngày…": one ⏳ card per step (15 / 7 / 3 / 1 days left, below the term's length), on the UI thread.</summary>
        private void RefreshTermWarning()
        {
            if (_disposed || !Activation.IsAllowed) return; // an expired / locked machine shows the 🔒 card instead
            try
            {
                var t = Activation.Term;
                var now = DateTime.UtcNow;
                var step = TermLogic.DueStep(t, now, Activation.TermShown);
                if (step == null) return;
                Activation.MarkTermShown(TermLogic.ShownKeys(t, step.Value));
                var text = TermLogic.WarningText(t, now, Activation.Contact);
                Ui.AddTermCard(text, urgent: step.Value <= 3);
                Ui.ShowToast(text, step.Value <= 3 ? ChatControl.ToastKind.Warning : ChatControl.ToastKind.Info, 10);
            }
            catch (Exception ex) { Logger.Warn("term warning not shown: " + ex.Message); }
        }

        /// <summary>The answer of a manual check, on whichever 🔒 card is live.</summary>
        private void ShowGateStatus(string msg, bool error)
        {
            if (!Activation.IsActivated) Ui.SetActivationStatus(msg, error);
            else Ui.SetLockedStatus(msg, error);
        }

        // ================================================================= v0.7: version history

        private bool IsVersionDoc(Document d) => d != null && _versionDocs.ContainsKey(d);

        private void RefreshVersions()
        {
            try
            {
                var doc = _transcriptDoc;
                Ui.SetVersions(doc == null ? new List<VersionInfo>() : History.Versions(KeyFor(doc)).List());
            }
            catch (Exception ex) { Logger.Warn("versions list failed: " + ex.Message); }
        }

        private static string VersionBannerText(Document original, VersionInfo v)
        {
            string name = "";
            try { name = Path.GetFileName(original?.Name ?? ""); } catch { }
            return $"Đang xem phiên bản lúc {v.Time:HH:mm dd/MM} của {name} — trước lượt \"{v.Label}\". Chỉ xem: sửa ở đây không ảnh hưởng bản vẽ thật.";
        }

        /// <summary>Opens a version copy read-only in its own tab; the real drawing stays as it is.</summary>
        private void OpenVersion(string id)
        {
            var original = _transcriptDoc ?? AcApp.DocumentManager.MdiActiveDocument;
            if (original == null) return;
            if (_busy) { Ui.SetToolStatus("Đợi lượt hiện tại xong rồi mở phiên bản."); return; }
            var store = History.Versions(KeyFor(original));
            var v = store.List().FirstOrDefault(x => x.Id == id);
            if (v == null) { Ui.AddNote("Phiên bản này không còn (đã bị xóa khi vượt quá 10 bản).", true); RefreshVersions(); return; }
            var file = store.FileOf(v);
            // already open → just switch to it
            foreach (var kv in _versionDocs)
                if (kv.Value.info.Id == id && !kv.Key.IsDisposed) { AcApp.DocumentManager.MdiActiveDocument = kv.Key; return; }
            _openingVersion = (original, v);
            try
            {
                var vdoc = DocumentCollectionExtension.Open(AcApp.DocumentManager, file, true);
                if (vdoc != null && !_versionDocs.ContainsKey(vdoc)) _versionDocs[vdoc] = (original, v);
                if (vdoc != null) Ui.ShowVersionBanner(VersionBannerText(original, v));
            }
            catch (Exception ex)
            {
                Logger.Error("open version failed", ex);
                Ui.AddErrorCard("Không mở được phiên bản: " + ex.Message, false);
            }
            finally
            {
                _openingVersion = null;
            }
        }

        /// <summary>"Đóng — về bản hiện tại": closes every version tab (discarding) and returns to the drawing.</summary>
        private void CloseVersions()
        {
            Document back = null;
            foreach (var kv in _versionDocs.ToList())
            {
                back = back ?? kv.Value.original;
                try { if (!kv.Key.IsDisposed) kv.Key.CloseAndDiscard(); }
                catch (Exception ex) { Logger.Warn("closing version tab failed: " + ex.Message); }
            }
            _versionDocs.Clear();
            Ui.HideVersionBanner();
            try { if (back != null && !back.IsDisposed) AcApp.DocumentManager.MdiActiveDocument = back; } catch { }
        }

        private void OpenVersionsFolder()
        {
            var doc = _transcriptDoc;
            var dir = doc == null ? DrawingHistory.VersionsRoot : History.Versions(KeyFor(doc)).Dir;
            Directory.CreateDirectory(dir);
            Process.Start("explorer.exe", "\"" + dir + "\"");
        }

        // ================================================================= export (18)

        private void Export()
        {
            if (_transcript == null || _transcript.Entries.Count == 0) { Ui.SetToolStatus("Chưa có gì để xuất."); return; }
            var name = Path.GetFileNameWithoutExtension(string.IsNullOrEmpty(_transcript.DrawingName) ? "ClaudeCAD" : _transcript.DrawingName);
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Xuất cuộc chat",
                FileName = name + "-chat.md",
                Filter = "Markdown (*.md)|*.md|Văn bản (*.txt)|*.txt",
                InitialDirectory = SafeDir(_transcriptDoc),
            };
            if (dlg.ShowDialog() != true) return;
            File.WriteAllText(dlg.FileName, _transcript.ToMarkdown(), new UTF8Encoding(false));
            Ui.SetToolStatus("Đã xuất: " + dlg.FileName);
        }

        private static string SafeDir(Document d)
        {
            try
            {
                if (d != null && d.IsNamedDrawing) return Path.GetDirectoryName(d.Name);
            }
            catch { }
            return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        }

        // ================================================================= ITurnHost

        public Document ResolveDocument()
        {
            lock (_gate)
            {
                if (!_busy)
                    throw new FatalToolException("This chat turn has already ended (stopped, timed out or disconnected). Do not continue; wait for the user's next message.");
                if (_turnInvalidReason != null) throw new FatalToolException(_turnInvalidReason);
                var active = AcApp.DocumentManager.MdiActiveDocument;
                if (_turnDoc == null) _turnDoc = active;
                if (_turnDoc == null || _turnDoc.IsDisposed)
                    throw new FatalToolException("No drawing is open in AutoCAD. Stop and ask the user to open or create a drawing.");
                if (active != _turnDoc)
                    throw new FatalToolException("The user switched to another drawing during this turn. Stop now and tell the user; do not retry.");
                return _turnDoc;
            }
        }

        /// <summary>"Chỉ xem" of the drawing whose chat is shown (the turn's drawing).</summary>
        public bool ReadOnly => _transcript?.ReadOnly == true;

        public void RecordCall(string tool, Dictionary<string, object> parameters, object result) => _recorder.Record(tool, parameters, result);

        public IReadOnlyDictionary<string, string> TurnChanges()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (kind, h) in _changes.Snapshot())
                if (kind != "erased") d[h] = kind;
            return d;
        }

        public void RecordSelfCheck(SelfCheckSummary summary) => _selfCheck = summary;

        public int UndoableTurns => _undoableTurns;

        /// <summary>A macro replays what the user saved: no standard is enforced on it.</summary>
        public DrawingStandard Standard => _macroRunning ? null : _turnStandard;

        /// <summary>The palette's Tỷ lệ box; when it is empty, the scale the user confirmed in the chat.</summary>
        public double? PrintScale => DrawingStandard.ScaleDenominator(_settings.Scale) ?? DrawingStandard.ScaleDenominator(_transcript?.Confirmed?.Scale);

        public bool PaletteScaleSet => DrawingStandard.ScaleDenominator(_settings.Scale) != null;

        public DrawingStandard SkillStandard => _macroRunning ? null : _turnSkillStandard;

        public StandardOverrides ChatOverrides => _transcript?.Confirmed;

        public void SetChatOverrides(StandardOverrides overrides)
        {
            var t = _transcript ?? throw ToolException.Invalid("set_chat_standard: no chat is open for this drawing.");
            t.Confirmed = overrides == null || overrides.IsEmpty ? null : overrides;
            _turnStandard = StandardOverrides.Apply(_turnSkillStandard, t.Confirmed);
            SaveTranscript();
        }

        /// <summary>A message of this chat names the layer, the Layer button picked it, or the project notes name it.</summary>
        public bool UserNamedLayerInChat(string layer)
        {
            if (string.IsNullOrEmpty(layer)) return false;
            if (UserAllowsLayer(layer)) return true;
            var t = _transcript;
            if (t != null)
                foreach (var e in t.Entries.Where(x => x.Role == "user"))
                    if (e.Layers.Any(l => string.Equals(l, layer, StringComparison.OrdinalIgnoreCase)) || DrawingStandard.TextNamesLayer(e.Text, layer)) return true;
            try { return DrawingStandard.TextNamesLayer(NotesFor(_transcriptDoc), layer); }
            catch (Exception ex) { Logger.Warn("notes not read: " + ex.Message); return false; }
        }

        public bool UserAllowsLayer(string layer) =>
            !string.IsNullOrEmpty(layer) &&
            (_turnLayers.Any(l => string.Equals(l, layer, StringComparison.OrdinalIgnoreCase)) || DrawingStandard.TextNamesLayer(_turnLabel, layer));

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
                Ui.ShowToast("Không lưu được phiên bản trước khi sửa: " + ex.Message, ChatControl.ToastKind.Warning, 8); // the status line is cleared when the turn ends
            }
        }

        // ================================================================= IPC events

        private void OnConnected()
        {
            _restartExpected = false;
            _restartingUntil = DateTime.MinValue;
            if (_wasDisconnected) Ui.ShowToast("Đã kết nối lại với trợ lý.", ChatControl.ToastKind.Success);
            _wasDisconnected = false;
            Ui.SetConnection("Đã kết nối, đang khởi tạo phiên...", true);
            if (!_busy) StatusTray.Set(StatusTray.State.Ready);
            // a (re)started sidecar knows nothing: restore this drawing's conversation and the chosen model
            SendSwitchSession();
            SendOptions();
        }

        private void OnMessage(Dictionary<string, object> msg)
        {
            string type = msg.TryGetValue("type", out var t) ? t as string : null;
            switch (type)
            {
                case "tool_call":
                    HandleToolCall(msg);
                    break;
                case "agent_text":
                    if (_busy)
                    {
                        var d = msg.TryGetValue("delta", out var dv) ? dv as string : "";
                        if (string.IsNullOrEmpty(d)) break;
                        string toUi;
                        lock (_gate)
                        {
                            if (!_busy) break;
                            // a new text block after a tool call starts a new paragraph
                            toUi = _textBreak && _assistantText.Length > 0 ? "\n\n" + d : d;
                            _textBreak = false;
                            _assistantText.Append(toUi);
                        }
                        Ui.AppendAssistant(toUi);
                    }
                    break;
                case "agent_text_end":
                    _textBreak = true;
                    break;
                case "tool_status":
                    HandleToolStatus(msg);
                    break;
                case "turn_end":
                    {
                        string tid = msg.TryGetValue("turn_id", out var tv0) ? tv0 as string : null;
                        if (_macroRunning) { Logger.Info("turn_end ignored: a macro is running"); break; }
                        if (tid != null && tid != "t-" + _turnSeq.ToString(CultureInfo.InvariantCulture)) { Logger.Info($"late turn_end {tid} ignored"); break; }
                        string err = msg.TryGetValue("error", out var e) ? e as string : null;
                        var usage = msg.TryGetValue("usage", out var u) ? u as Dictionary<string, object> : null;
                        bool cancelled = msg.TryGetValue("cancelled", out var c) && c is bool cb && cb;
                        _turnCancelled = cancelled;
                        if (cancelled && string.IsNullOrEmpty(err)) Ui.AddNote("Đã dừng lượt.");
                        EndTurn(string.IsNullOrEmpty(err) ? null : "Lượt bị lỗi: " + err, true, usage);
                        break;
                    }
                case "agent_error":
                    {
                        var m = msg.TryGetValue("message", out var mv) ? mv as string : "?";
                        var code = msg.TryGetValue("code", out var cv0) ? cv0 as string : null;
                        if (code == "rate_limit" || code == "billing_error")
                        {
                            _limitHitTurn = _turnSeq;
                            int turn = _turnSeq;
                            // the SDK's rate_limit event (with the reset time) often comes right after this error:
                            // wait a moment so the one card shows the time and offers "Tự gửi lại"
                            int gen = _chatGen;
                            if (code == "rate_limit") Task.Delay(700).ContinueWith(_ => Ui.Enqueue(() => { if (gen == _chatGen) ShowLimitCard(code, turn); }));
                            else Ui.Enqueue(() => { if (gen == _chatGen) ShowLimitCard(code, turn); });
                            if (_busy) _lastError = null; // the limit card replaces the generic error card
                            break;
                        }
                        if (code == "authentication_failed" || code == "oauth_org_not_allowed")
                        {
                            Ui.AddLoginCard(m); // one button instead of terminal instructions
                            _trayAttention = "chưa đăng nhập Claude";
                            if (_busy) _lastError = null;
                            break;
                        }
                        if (_busy)
                        {
                            _lastError = m; // becomes a "Thử lại" card if the turn ends without a reply
                            Ui.AddNote(m, true);
                        }
                        else Ui.AddErrorCard(m, _lastPayload != null);
                        break;
                    }
                case "confirm_request":
                    {
                        string id = msg.TryGetValue("id", out var iv) ? iv as string : "";
                        string text = msg.TryGetValue("text", out var tv) ? tv as string : "";
                        int? count = msg.TryGetValue("count", out var cv) && cv is double cd ? (int)cd : (int?)null;
                        var hs = msg.TryGetValue("handles", out var hv) && hv is List<object> hl ? hl.OfType<string>().ToList() : null;
                        _turnAsked = true;
                        Ui.AddConfirmCard(id, text, count, hs);
                        _trayAttention = "cần cậu xác nhận";
                        Ui.Enqueue(() => _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = "Xác nhận: " + text }));
                        break;
                    }
                case "session_info":
                    {
                        var sid = msg.TryGetValue("session_id", out var sv) ? sv as string : null;
                        Ui.Enqueue(() =>
                        {
                            if (_transcript != null && !string.IsNullOrEmpty(sid) && sid != _transcript.SessionId)
                            {
                                _transcript.SessionId = sid;
                                SaveTranscript();
                            }
                        });
                        break;
                    }
                case "rate_limit":
                    {
                        string status = msg.TryGetValue("status", out var st) ? st as string : "";
                        double util = msg.TryGetValue("utilization", out var uv) && uv is double ud ? ud : -1;
                        string kind = msg.TryGetValue("limit_type", out var kv) ? kv as string : "";
                        string reset = msg.TryGetValue("resets_at", out var rv) && rv is double rd
                            ? DateTimeOffset.FromUnixTimeSeconds((long)rd).LocalDateTime.ToString("HH:mm dd/MM", CultureInfo.InvariantCulture) : "";
                        string label = LimitLabel(kind);
                        // the allowance has its own row now (the meter): the token line stays short
                        // The bar only appears once there is something worth watching (half the allowance used).
                        Ui.SetUsageMeter(label, status == "allowed" && util < 0.5 ? -1 : util, reset);
                        _rateStatus = status ?? "";
                        _rateUtil = util;
                        _rateKind = kind ?? "";
                        _rateResetsAt = msg.TryGetValue("resets_at", out var rv2) && rv2 is double rd2 ? DateTimeOffset.FromUnixTimeSeconds((long)rd2).LocalDateTime : (DateTime?)null;
                        if (status == "rejected")
                        {
                            if (_busy) _limitHitTurn = _turnSeq;
                            int turn = _turnSeq;
                            int gen = _chatGen;
                            Ui.Enqueue(() => { if (gen == _chatGen) ShowLimitCard(null, turn); });
                        }
                        else if (status == "allowed_warning" || util >= 0.8)
                        {
                            // once per limit window: "sắp hết hạn mức"
                            var key = (kind ?? "") + "|" + reset;
                            if (key != _rateWarnedKey)
                            {
                                _rateWarnedKey = key;
                                Ui.ShowToast($"Sắp hết {label}: đã dùng {(util >= 0 ? $"{util * 100:0}%" : "phần lớn")}{(reset.Length > 0 ? $", làm mới lúc {reset}" : "")}. Ưu tiên việc quan trọng, hoặc chọn model nhẹ hơn trong ⚙.", ChatControl.ToastKind.Warning, 9);
                            }
                        }
                        break;
                    }
                case "options":
                    {
                        var model = msg.TryGetValue("model", out var mv) ? mv as string : null;
                        if (!string.IsNullOrEmpty(model)) Ui.SetConnection("Đã kết nối · " + PaletteSettings.ModelLabel(model), true);
                        break;
                    }
                case "ready":
                    {
                        string info = msg.TryGetValue("info", out var i) ? i as string : null;
                        if (!string.IsNullOrEmpty(info)) _readyInfo = info;
                        Ui.SetConnection("Đã kết nối" + (string.IsNullOrEmpty(info) ? "" : " · " + info), true);
                        break;
                    }
                case "skills_reloaded":
                    {
                        var names = msg.TryGetValue("skills", out var sk) && sk is List<object> sl ? sl.OfType<string>().ToList() : new List<string>();
                        Logger.Info("sidecar skills: " + string.Join(", ", names));
                        Ui.SetToolStatus($"Claude sẽ dùng {names.Count} skill: {string.Join(", ", names)}");
                        break;
                    }
                case "session_reset":
                    Ui.SetConnection("Đã kết nối · phiên mới", true);
                    break;
                case "suggestions":
                    {
                        var items = msg.TryGetValue("items", out var iv) && iv is List<object> il ? il.OfType<string>().ToList() : new List<string>();
                        string source = msg.TryGetValue("source", out var sv) ? sv as string : "tool";
                        if (!_settings.Suggestions || items.Count == 0) break;
                        lock (_gate)
                        {
                            if (_busy)
                            {
                                // shown when the turn ends; a late SDK prediction of an older turn is dropped
                                if (source != "sdk") _turnSuggestions.AddRange(items);
                                break;
                            }
                        }
                        Ui.AddSuggestions(items);
                        break;
                    }
                case "plan_request":
                    {
                        string id = msg.TryGetValue("id", out var iv) ? iv as string : "";
                        string summary = msg.TryGetValue("summary", out var sv) ? sv as string : "";
                        var steps = msg.TryGetValue("steps", out var stv) && stv is List<object> sl ? sl.OfType<string>().ToList() : new List<string>();
                        _turnAsked = true;
                        lock (_gate) _planSteps[id] = steps;
                        Ui.AddPlanCard(id, summary, steps);
                        _trayAttention = "có kế hoạch chờ cậu duyệt";
                        Ui.Enqueue(() => _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = "Kế hoạch: " + summary + (steps.Count > 0 ? "\n" + string.Join("\n", steps.Select((x, i) => $"{i + 1}. {x}")) : "") }));
                        break;
                    }
                case "progress":
                    {
                        // report_progress: the step Claude starts now; the steps are those of the approved plan unless sent
                        int step = msg.TryGetValue("step", out var stv) ? Convert.ToInt32(stv, CultureInfo.InvariantCulture) : 0;
                        var sent = msg.TryGetValue("steps", out var slv) && slv is List<object> sl2 ? sl2.OfType<string>().ToList() : null;
                        string note = msg.TryGetValue("note", out var nv2) ? nv2 as string : null;
                        List<string> steps;
                        lock (_gate)
                        {
                            if (!_busy) break;
                            if (sent != null && sent.Count > 0) _progressSteps = sent;
                            steps = _progressSteps;
                        }
                        if (steps != null && step > 0) Ui.SetProgress(steps, step, note);
                        break;
                    }
                case "skill_draft":
                    {
                        string name = msg.TryGetValue("name", out var nv) ? nv as string : "";
                        string description = msg.TryGetValue("description", out var dv) ? dv as string : "";
                        string content = msg.TryGetValue("content", out var cv) ? cv as string : "";
                        Ui.Enqueue(() => Guard("skill draft", () => ShowSkillDraft(name, description, content)));
                        break;
                    }
                default:
                    Logger.Warn("IPC unknown message type: " + (type ?? "(none)"));
                    break;
            }
        }

        private async void HandleToolCall(Dictionary<string, object> msg)
        {
            try
            {
                // check_updates waits for the network: off the AutoCAD main thread, outside the dispatcher (v0.9.14)
                var response = msg.TryGetValue("tool", out var tn) && tn as string == "check_updates"
                    ? ToolDispatcher.Ok(msg.TryGetValue("id", out var idv) ? idv as string : null, await CheckUpdatesNowAsync().ConfigureAwait(false))
                    : await _dispatcher.HandleAsync(msg).ConfigureAwait(false);
                await _ipc.SendAsync(response).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Logger.Error("HandleToolCall crashed", ex); // HandleAsync never throws; belt and braces
            }
        }

        private void HandleToolStatus(Dictionary<string, object> msg)
        {
            if (!_busy) return; // late status after Stop / New chat
            string tool = msg.TryGetValue("tool", out var t) ? t as string : "";
            string state = msg.TryGetValue("state", out var s) ? s as string : "";
            var entry = new ToolLogEntry
            {
                Tool = tool,
                State = state,
                Ms = msg.TryGetValue("ms", out var ms) && ms is double d ? (long)d : 0,
                Summary = msg.TryGetValue("summary", out var sm) ? sm as string : null,
                Error = msg.TryGetValue("error", out var er) ? er as string : null,
            };
            if (msg.TryGetValue("handles", out var hv) && hv is List<object> hl && state == "done")
                lock (_gate) foreach (var h in hl.OfType<string>()) _turnHandles.Add(h);
            lock (_gate)
            {
                var a = _assistant;
                if (a != null)
                {
                    int idx = state == "running" ? -1 : a.Tools.FindIndex(x => x.State == "running" && x.Tool == tool);
                    if (idx >= 0) a.Tools[idx] = entry; else a.Tools.Add(entry);
                }
            }
            Ui.UpdateTool(entry);
            string label = ToolLabels.Describe(tool);
            switch (state)
            {
                case "running": Ui.SetToolStatus("⏳ " + label + "..."); break;
                case "done": Ui.SetToolStatus("✓ " + label); break;
                case "error": Ui.SetToolStatus("⚠ " + label + " lỗi"); break;
            }
        }

        private volatile bool _restartExpected;

        /// <summary>Restart asked by the user (sign-in, API key, CLAUDECHATRESTART): no "Mất kết nối" warning for it.</summary>
        private DateTime _restartingUntil = DateTime.MinValue;

        private void RestartSidecarQuietly()
        {
            ForgetAccountStatus(); // every restart follows a sign-in / sign-out / API key change
            // no assistant on a machine without a licence, or one the owner has not allowed (it starts on activation / unlock)
            if (!Activation.IsAllowed) return;
            _restartExpected = true;
            _restartingUntil = DateTime.UtcNow.AddSeconds(20); // until the new assistant connects (OnConnected)
            // stopping the old processes waits up to a few seconds: not on AutoCAD's / the palette's thread
            Task.Run(() =>
            {
                try { _sidecar.Restart(); }
                catch (Exception ex) { Logger.Error("sidecar restart failed", ex); }
            });
        }

        private void OnDisconnected(string reason)
        {
            bool expected = _restartExpected;
            _restartExpected = false;
            if (!_wasDisconnected && !expected) Ui.ShowToast("Mất kết nối với trợ lý — đang thử kết nối lại...", ChatControl.ToastKind.Warning, 6);
            _wasDisconnected = true;
            if (_busy && !_macroRunning) EndTurn("Mất kết nối với trợ lý giữa lượt; lượt này đã dừng. Lịch sử chat vẫn giữ nguyên.", true);
            Ui.SetConnection("Mất kết nối với trợ lý...", false);
            StatusTray.Set(StatusTray.State.Offline, "mất kết nối với trợ lý");
        }

        private void OnSidecarState(SidecarState state, string message)
        {
            bool ok = state == SidecarState.Running || state == SidecarState.Starting;
            if (!_ipc.IsConnected || !ok) Ui.SetConnection(message, ok);
            if (state == SidecarState.Restarting || state == SidecarState.Failed) Ui.AddNote(message, state == SidecarState.Failed);
        }

        // ================================================================= document events

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e) => Quiet("drawing closing", () => OnDocumentToBeDestroyedCore(sender, e));

        private void OnDocumentToBeDestroyedCore(object sender, DocumentCollectionEventArgs e)
        {
            bool cancel = false;
            lock (_gate)
            {
                if (_busy && e.Document == _turnDoc)
                {
                    _turnInvalidReason = "The drawing was closed during this turn. Stop now and tell the user.";
                    cancel = true;
                }
            }
            Undo.Abandon(e.Document);
            Interaction.Unwatch(e.Document);
            if (_versionDocs.Remove(e.Document) && _versionDocs.Count == 0) Ui.HideVersionBanner();
            _watchedDocs.Remove(e.Document);
            if (e.Document == _transcriptDoc) { SaveTranscript(); _transcriptDoc = null; }
            if (cancel)
            {
                _ipc.Send(new Dictionary<string, object> { ["type"] = "cancel" });
                Ui.AddNote("Bản vẽ bị đóng giữa lượt — đã dừng.", true);
            }
        }

        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e) => Quiet("drawing activated", () => OnDocumentActivatedCore(sender, e));

        private void OnDocumentActivatedCore(object sender, DocumentCollectionEventArgs e)
        {
            // an old version opened from the palette: no chat of its own
            if (_openingVersion.HasValue && e.Document != null && !_versionDocs.ContainsKey(e.Document) && e.Document != _transcriptDoc)
            {
                _versionDocs[e.Document] = _openingVersion.Value;
                _openingVersion = null;
            }
            bool isVersion = e.Document != null && _versionDocs.ContainsKey(e.Document);
            if (isVersion) { var vd = _versionDocs[e.Document]; Ui.ShowVersionBanner(VersionBannerText(vd.original, vd.info)); }
            else if (_versionDocs.Count > 0) Ui.HideVersionBanner();
            bool cancel = false;
            lock (_gate)
            {
                if (_busy && _turnDoc != null && e.Document != _turnDoc && _turnInvalidReason == null)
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
            if (isVersion || !_started || e.Document == _transcriptDoc) return; // a version tab has no chat of its own
            if (_busy) { _pendingSwitch = true; return; }
            WatchDoc(e.Document);
            LoadTranscriptFor(e.Document);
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
        private void OnSelectionPicked(PickedSelection sel) => Quiet("selection", () => { _selection = sel; Ui.SetSelectionChip(sel, true); _palette.FocusInput(); });
        private void OnImpliedSelection(PickedSelection sel) => Quiet("implied selection", () => { if (!_busy) { _selection = sel; Ui.SetSelectionChip(sel, false); } });
        private void OnPointsPicked(List<Autodesk.AutoCAD.Geometry.Point3d> pts) => Quiet("points", () => { Ui.InsertAtCaret(Interaction.FormatPoints(pts)); _palette.FocusInput(); });

        private void Guard(string what, Action a)
        {
            try
            {
                a();
            }
            catch (Exception ex)
            {
                Logger.Error("palette action failed: " + what, ex);
                try { Ui.AddNote($"Lỗi nội bộ ({what}): {ex.Message}. Xem log bằng lệnh CLAUDECHATLOG.", true); } catch { }
            }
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
                var dm = AcApp.DocumentManager;
                dm.DocumentToBeDestroyed -= OnDocumentToBeDestroyed;
                dm.DocumentActivated -= OnDocumentActivated;
                dm.DocumentCreated -= OnDocumentCreated;
                AcApp.SystemVariableChanged -= OnSystemVariableChanged;
                AcadTheme.Unsubscribe();
                Interaction.SelectionPicked -= OnSelectionPicked;
                Interaction.ImpliedSelectionChanged -= OnImpliedSelection;
                Interaction.PointsPicked -= OnPointsPicked;
                foreach (var d in _watchedDocs.ToList())
                {
                    try { d.CommandEnded -= OnCommandEnded; d.CommandCancelled -= OnCommandEnded; d.CommandFailed -= OnCommandEnded; } catch { }
                    Interaction.Unwatch(d);
                }
                DrawingHistory.Instance.ObjectChanged -= OnDbChanged;
                Notifier.Dispose();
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
                _deviceTimer?.Dispose();
                _termTimer?.Dispose();
                Activation.TermReceived -= OnTermReceived;
            }
            catch { }
            _sidecar.Dispose();
            _ipc.Dispose();
        }
    }
}
