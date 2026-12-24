using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;

namespace ClaudeCAD.Plugin.UI
{
    /// <summary>What the user is about to send.</summary>
    public sealed class ComposedMessage
    {
        public string Text;
        public List<ImageAttachment> Images = new List<ImageAttachment>();
        /// <summary>File Word / Excel / PDF / chữ đính kèm (đã kiểm, đã quyết nhúng hay đọc từng phần).</summary>
        public List<AttachedFile> Files = new List<AttachedFile>();
        public bool IncludeSelection;
        /// <summary>Đoạn chat (tab) nhận tin; null = tab đang xem.</summary>
        public string TabId;
        /// <summary>Đối tượng đang chọn lúc bấm Gửi: tin xếp hàng phải mang theo, tới lượt chạy thì vùng chọn đã khác.</summary>
        public PickedSelection Selection;
        /// <summary>Câu trả lời của popup hỏi.</summary>
        public bool Answers;
        /// <summary>Tin chuyển từ luồng khác (tên luồng gửi); null = người dùng tự gõ.</summary>
        public string From;
        /// <summary>Plugin tự gửi (rà soát đọc tiếp): không vào lịch sử ô nhập.</summary>
        public bool Auto;
        /// <summary>Layers unticked under the selection chip: their objects are not sent.</summary>
        public List<string> ExcludedLayers = new List<string>();
        /// <summary>Layers chosen in the layer picker ("Layer: A-WALL, A-DOOR").</summary>
        public List<string> Layers = new List<string>();
        public Dictionary<string, int> LayerCounts = new Dictionary<string, int>();
    }

    /// <summary>
    /// WPF chat surface hosted in the ClaudeCAD PaletteSet (code-only, no XAML).
    /// All public methods are thread-safe (they marshal to the Dispatcher).
    /// </summary>
    public sealed partial class ChatControl : UserControl
    {
        // ------------------------------------------------------------ events (UI → controller)
        public event Action<ComposedMessage> SendRequested;
        /// <summary>"Bỏ" on the queued-message row: the message typed while Claude was working is dropped.</summary>
        public event Action QueueCancelRequested;
        /// <summary>"Gửi ngay" ở dòng đang chờ.</summary>
        public event Action SendNowRequested;
        /// <summary>The palette went compact (true) or back to full (false): the host resizes the palette set.</summary>
        public event Action<bool> CompactChanged;
        public event Action StopRequested;
        public event Action NewChatRequested;
        public event Action PickSelectionRequested;
        public event Action PickPointRequested;
        public event Action ExportRequested;
        public event Action UndoTurnRequested;
        public event Action EditLastRequested;
        public event Action RetryRequested;
        /// <summary>"Nén ngay" on the long-conversation card.</summary>
        public event Action CompactRequested;
        public event Action<List<string>> ZoomRequested;
        public event Action<string, bool> ConfirmAnswered;
        public event Action<PaletteSettings> SettingsChanged;
        // skills (+ Add skill / Skill list)
        public event Action AddSkillRequested;
        /// <summary>"+" (true) / "−" (false): use the skill in the current chat or not; the library keeps it.</summary>
        public event Action<string, bool> SkillToggled;
        /// <summary>"Sửa" (mode null = the way chosen last time) or "▾ ▸ …" (v0.9.8: app / openwith / word).</summary>
        public event Action<string, string> SkillEditRequested;
        /// <summary>Microsoft Word is installed (the "Mở bằng Word" item is greyed out otherwise).</summary>
        public bool WordAvailable { get; set; } = true;
        /// <summary>The way "Sửa" opens a skill, shown with a ✓ in the ▾ menu.</summary>
        public string SkillEditMode { get; set; } = "app";
        /// <summary>Skills whose content is unfolded in the list (⌄, v0.9.8): kept across refreshes.</summary>
        private readonly HashSet<string> _expandedSkills = new HashSet<string>(StringComparer.Ordinal);
        public const int SkillPreviewHeight = 260;
        // v0.6: look at the drawing, read-only, project notes, macros, templates, skill drafts, plans
        public event Action CaptureScreenRequested;
        public event Action<string> FolderChosen;          // "Thư mục làm việc": đường dẫn khách chọn
        public event Action FolderRemoveRequested;
        public event Action<bool> ReadOnlyToggled;
        public event Action NotesRequested;
        public event Action<string, string> NotesSaved;            // project-folder notes, drawing notes
        public event Action<ChatEntry, string> MacroSaveRequested;  // turn, name
        public event Action<string, bool> MacroRunRequested;        // name, at a picked point
        public event Action<string> MacroDeleteRequested;
        public event Action OpenMacrosFolderRequested;
        public event Action<string, string> TemplateSaveRequested;  // title, text
        public event Action<string> SkillDraftOpenRequested;        // SKILL.md of the draft
        public event Action<string> SkillDraftAddRequested;
        public event Action<string, string> PlanAnswered;           // id, go | edit | cancel
        // v0.7: version history
        public event Action<string> VersionOpenRequested;           // version id
        public event Action VersionCloseRequested;
        public event Action OpenVersionsFolderRequested;
        // v0.9.1: setup
        public event Action LoginRequested;
        public event Action SelfTestRequested;
        public event Action WelcomeRequested;
        /// <summary>⚙ ▸ Trợ giúp ▸ ⟳ Kiểm tra cập nhật (v0.9.14).</summary>
        public event Action CheckUpdatesRequested;
        // v0.9.2: account + bug report
        public event Action SettingsOpened;
        public event Action SwitchAccountRequested;
        public event Action LogoutRequested;
        public event Action<string> ApiKeySaveRequested;
        public event Action ApiKeyClearRequested;
        public event Action ReportRequested;
        /// <summary>Usage limit card: true = send the request again automatically when the limit resets.</summary>
        public event Action<bool> LimitAutoRetryToggled;
        // v0.9.4: activation
        public event Action ActivationRequestRequested;
        public event Action<string> ActivationKeySubmitted;
        public event Action ActivationCheckRequested; // "Kiểm tra lại": ask the owner's device list again
        /// <summary>"sk-ant-…AbCd" of the saved key, or null (shown in the API key editor).</summary>
        public Func<string> ApiKeyMask;
        /// <summary>Layer / block / style names of the active drawing for "@" (called on the UI thread).</summary>
        public Func<List<MentionItem>> MentionSource;
        /// <summary>Layers of the active drawing with object counts for the layer picker (UI thread).</summary>
        public Func<List<LayerRow>> LayerSource;

        // ------------------------------------------------------------ layout
        private StackPanel _messages = new StackPanel { Margin = new Thickness(6) };
        private readonly ScrollViewer _scroll;
        private readonly TextBox _input;
        private readonly Button _send, _stop, _new, _export, _settingsBtn, _pickSel, _pickPt, _addImg, _addFile;
        private readonly TextBlock _connection, _usage, _toolStatus;
        private readonly ComboBox _scale;
        private readonly RowPanel _chips = new RowPanel();
        private readonly Popup _slashPopup;
        private readonly ListBox _slashList;
        private readonly Popup _settingsPopup;
        private readonly Popup _skillsPopup;
        private readonly StackPanel _skillRows = new StackPanel();
        private readonly TextBlock _skillsHeader;
        private Button _addSkill, _skillsBtn;
        private List<SkillInfo> _skills = new List<SkillInfo>();
        private HashSet<string> _chatSkills = new HashSet<string>(StringComparer.Ordinal);
        private ComboBox _model, _effort, _theme;
        private CheckBox _notify, _donePopup, _visualCheck, _planFirst, _askCareful, _suggestCheck, _hotkey, _versionsCheck, _sideSnapshot;
        private Button _versionsBtn;
        private Popup _versionsPopup;
        private readonly StackPanel _versionRows = new StackPanel();
        private Border _versionBanner;
        private TextBlock _versionBannerText;
        private List<VersionInfo> _versions = new List<VersionInfo>();
        private bool _viewingVersion;
        private TextBlock _accountStatus;
        private Category _accountCat;
        private Border _apiKeyPanel;
        private PasswordBox _apiKeyBox;
        private TextBlock _apiKeyInfo;
        private readonly StackPanel _toasts = new StackPanel { VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(12, 6, 12, 0), IsHitTestVisible = true };
        // layer scope
        private Button _layersBtn;
        // usage meter (hạn mức) row in the toolbar
        private DockPanel _usageMeter;
        // message typed while a turn was running, waiting to be sent
        // compact mode: only the toolbar row, a status line and the input stay visible
        private bool _compact;
        private Button _compactBtn;
        private Button _compactLine;
        private TextBlock _compactLineText;
        private RowPanel _ctxBar;
        private StackPanel _leftActions;
        private Grid _middle;
        private Border _bottomBorder;
        // "● Đang làm · 1 phút 12 giây · 5 thao tác" while a turn runs
        private TextBlock _busyLine;
        private DispatcherTimer _busyTimer;
        private DateTime _busySince;
        private DockPanel _queuedRow;
        private Button _sendNow;
        private TextBlock _queuedText;
        private TextBlock _usageLabel, _usageReset;
        private ColumnDefinition _usageFill, _usageRest;
        private Border _layerPanel;
        private TextBox _layerSearch;
        private StackPanel _layerList;
        private TextBlock _layerPanelInfo;
        private List<LayerRow> _layerRows = new List<LayerRow>();
        private readonly HashSet<string> _layerPicked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _layerScope = new List<string>();
        private readonly Dictionary<string, int> _layerScopeCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _excludedLayers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // v0.6
        private readonly Button _capture, _macrosBtn, _notesBtn, _folderBtn;
        private readonly ToggleButton _readOnlyBtn;
        private readonly RowPanel _suggestions = new RowPanel { Visibility = Visibility.Collapsed };
        private readonly Popup _macrosPopup, _mentionPopup;
        private readonly Border _notesPanel;
        private readonly StackPanel _macroRows = new StackPanel();
        private readonly ListBox _mentionList;
        private TextBox _notesFolder, _notesDrawing;
        private TextBlock _notesFolderLabel;
        private List<Macro> _macros = new List<Macro>();
        private List<MentionItem> _mentionCache;
        private int _mentionStart = -1;
        private bool _suppressReadOnlyEvent;
        private string _lastUserText = "";

        // ------------------------------------------------------------ state
        private PaletteSettings _settings = new PaletteSettings();
        private List<QuickTemplate> _templates = new List<QuickTemplate>();
        private InputHistoryCursor _history = new InputHistoryCursor(new List<string>());
        private readonly List<ImageAttachment> _images = new List<ImageAttachment>();
        private readonly List<AttachedFile> _files = new List<AttachedFile>();
        private PickedSelection _selection;
        private bool _selectionIncluded = true;
        private bool _busy;
        private bool _suppressSettingsEvents;
        private AssistantView _current;
        private AssistantView _lastAssistant;
        private Button _lastEditButton;
        private readonly List<Button> _openConfirmButtons = new List<Button>();
        private readonly List<DispatcherTimer> _cardTimers = new List<DispatcherTimer>();

        public ChatControl()
        {
            Theme.Apply(Resources, true);
            Theme.Ref(this, BackgroundProperty, Theme.PanelBg);
            Theme.Ref(this, ForegroundProperty, Theme.Fg);
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 13;
            AllowDrop = true;
            Drop += OnDrop;
            PreviewMouseWheel += OnZoomWheel;

            var root = new DockPanel { LastChildFill = true };

            // ---- top bar: status + usage | Xuất, ⚙, New, Stop
            var top = new DockPanel { Margin = new Thickness(6, 6, 6, 2) };
            _settingsBtn = IconButton("⚙", "Cài đặt — model, mức suy nghĩ, giao diện, cỡ chữ, thông báo");
            _export = IconButton("⤓", "Xuất — lưu cuộc chat này ra file Markdown");
            _new = IconButton("⊞", NewChatTip);
            _stop = IconButton("■", "Dừng — ngắt lượt đang chạy; phần đã vẽ xong vẫn giữ (hoàn tác bằng 1 lần U)");
            _stop.IsEnabled = false;
            _compactBtn = IconButton("⌄", CompactTip(false));
            _compactBtn.Click += (s, e) => SetCompact(!_compact);
            _settingsBtn.Click += (s, e) =>
            {
                _settingsPopup.IsOpen = !_settingsPopup.IsOpen;
                if (_settingsPopup.IsOpen) SettingsOpened?.Invoke(); // refresh the account line
            };
            _export.Click += (s, e) => ExportRequested?.Invoke();
            _new.Click += (s, e) => NewChatRequested?.Invoke();
            _stop.Click += (s, e) => StopRequested?.Invoke();
            foreach (var b in new[] { _settingsBtn, _compactBtn, _new, _export, _stop }) { DockPanel.SetDock(b, Dock.Right); top.Children.Add(b); }
            var statusStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _connection = MutedText("Đang khởi động...");
            _usage = MutedText("");
            _usage.FontSize = 11;
            // FB-2: một dòng trạng thái; dòng "Lượt vừa rồi…" chuyển vào tooltip để dành chỗ cho vùng trò chuyện
            _connection.TextTrimming = TextTrimming.CharacterEllipsis;
            _connection.TextWrapping = TextWrapping.NoWrap;
            _connection.ToolTipOpening += (s, e) => _connection.ToolTip = StatusTip();
            _usage.Visibility = Visibility.Collapsed;
            statusStack.Children.Add(_connection);
            statusStack.Children.Add(_usage);
            top.Children.Add(statusStack);

            // ---- usage meter: "Hạn mức 5 giờ · 41%" + a 3 px bar + "làm mới 14:30"
            _usageMeter = new DockPanel { Margin = new Thickness(6, 0, 6, 3), Visibility = Visibility.Collapsed };
            _usageLabel = MutedText("");
            _usageLabel.FontSize = 11;
            _usageLabel.Margin = new Thickness(0, 0, 6, 0);
            DockPanel.SetDock(_usageLabel, Dock.Left);
            _usageMeter.Children.Add(_usageLabel);
            _usageReset = MutedText("");
            _usageReset.FontSize = 11;
            _usageReset.Margin = new Thickness(6, 0, 0, 0);
            DockPanel.SetDock(_usageReset, Dock.Right);
            _usageMeter.Children.Add(_usageReset);
            _usageFill = new ColumnDefinition { Width = new GridLength(0, GridUnitType.Star) };
            _usageRest = new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) };
            var bar = new Grid { Height = 3, VerticalAlignment = VerticalAlignment.Center };
            bar.ColumnDefinitions.Add(_usageFill);
            bar.ColumnDefinitions.Add(_usageRest);
            var fill = new Border();
            Theme.Ref(fill, Border.BackgroundProperty, Theme.Accent);
            bar.Children.Add(fill);
            var track = new Border { Child = bar, CornerRadius = Theme.Corner };
            Theme.Ref(track, Border.BackgroundProperty, Theme.InputBg);
            _usageMeter.Children.Add(track);

            // ---- context bar (feature 9)
            var ctxBar = new RowPanel { VerticalAlignment = VerticalAlignment.Center };
            _ctxBar = ctxBar;
            ctxBar.Children.Add(MutedText("Tỷ lệ "));
            _scale = MakeCombo(PaletteSettings.Scales.Select(s => s == "" ? "Tự động" : s).ToArray(), 76);
            _scale.ToolTip = "Tỷ lệ in: quyết định chiều cao chữ và kích thước.";
            ctxBar.Children.Add(_scale);
            _addSkill = IconButton("＋", "Add skill — thêm file .md hoặc Word .docx từ máy (chọn nhiều file được): vào thư viện và dùng luôn ở đoạn chat này");
            _addSkill.Margin = new Thickness(6, 0, 1, 0);
            _addSkill.Click += (s, e) => AddSkillRequested?.Invoke();
            ctxBar.Children.Add(_addSkill);
            _skillsBtn = IconButton("✦", "Skill — skill đang dùng ở đoạn chat này (− bỏ, + dùng) và thư viện skill đã thêm");
            _skillsBtn.Click += (s, e) => { RefreshSkillsPanel(); _skillsPopup.IsOpen = !_skillsPopup.IsOpen; };
            ctxBar.Children.Add(_skillsBtn);
            _layersBtn = IconButton("≡", "Layer — chọn layer để chat chỉnh sửa (đổi màu, nét, khóa… hoặc sửa đối tượng trên layer)");
            _layersBtn.Click += (s, e) => ToggleLayerPanel();
            ctxBar.Children.Insert(ctxBar.Children.IndexOf(_addSkill), _layersBtn);
            _macrosBtn = IconButton("▷", "Macro — chạy lại các lượt vẽ đã lưu, không cần CAD (không tốn token)");
            _macrosBtn.Click += (s, e) => { RefreshMacrosPanel(); _macrosPopup.IsOpen = !_macrosPopup.IsOpen; };
            ctxBar.Children.Add(_macrosBtn);
            _notesBtn = IconButton("✎", "Ghi chú dự án — gửi kèm mọi tin nhắn (cao độ, chiều dày tường, khung tên…)");
            _notesBtn.Click += (s, e) => NotesRequested?.Invoke();
            ctxBar.Children.Add(_notesBtn);
            _versionsBtn = IconButton("⟲", "Phiên bản — bản sao bản vẽ trước khi chat sửa (30 phút/lần, giữ 10 bản): mở ra xem, Đóng để về bản hiện tại");
            _versionsBtn.Click += (s, e) => { RefreshVersionsPanel(); _versionsPopup.IsOpen = !_versionsPopup.IsOpen; };
            ctxBar.Children.Add(_versionsBtn);
            _readOnlyBtn = new ToggleButton { Content = "🔓", ToolTip = "Chỉ xem: CAD chỉ được đọc, đo, hỏi đáp — không sửa bản vẽ này", MinWidth = 40, Margin = new Thickness(4, 0, 0, 0), Padding = new Thickness(8, 2, 8, 2) };
            _readOnlyBtn.Checked += (s, e) => { PaintReadOnly(); if (!_suppressReadOnlyEvent) ReadOnlyToggled?.Invoke(true); };
            _readOnlyBtn.Unchecked += (s, e) => { PaintReadOnly(); if (!_suppressReadOnlyEvent) ReadOnlyToggled?.Invoke(false); };
            ctxBar.Children.Add(_readOnlyBtn);
            _scale.SelectionChanged += (s, e) => OnSettingsUi();

            // The two rows above are the palette's toolbar: one strip, like a Properties category header,
            // with a thin shadow so it reads as sitting on top of the drawing.
            top.Margin = new Thickness(6, 4, 6, 2);
            var ctxRow = new HScrollRow(ctxBar) { Margin = new Thickness(6, 0, 6, 4) };
            _ctxRow = ctxRow;
            foreach (var ch in ctxBar.Children) if (ch is FrameworkElement fe) fe.VerticalAlignment = VerticalAlignment.Center;
            _compactLineText = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 11 };
            Theme.Ref(_compactLineText, TextBlock.ForegroundProperty, Theme.Fg);
            _compactLine = new Button
            {
                Content = _compactLineText,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(8, 2, 8, 3),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Visibility = Visibility.Collapsed,
                ToolTip = "Bấm để mở rộng và xem đoạn chat",
                Focusable = false,
            };
            Theme.Ref(_compactLine, BackgroundProperty, Theme.PanelBg);
            Theme.Ref(_compactLine, BorderBrushProperty, Theme.Border);
            _compactLine.Click += (s, e) => SetCompact(false);

            var toolbar = new StackPanel();
            toolbar.Children.Add(top);
            toolbar.Children.Add(_usageMeter);
            toolbar.Children.Add(ctxRow);
            toolbar.Children.Add(BuildFilesRow());   // file khác đang chạy (ChatControl.Files.cs)
            toolbar.Children.Add(BuildTabRow());
            toolbar.Children.Add(_compactLine);
            var toolbarBorder = new Border
            {
                Child = toolbar,
                CornerRadius = Theme.Corner,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Effect = Theme.Shadow(),
            };
            Theme.Ref(toolbarBorder, Border.BackgroundProperty, Theme.HeaderBg);
            Theme.Ref(toolbarBorder, Border.BorderBrushProperty, Theme.Border);
            DockPanel.SetDock(toolbarBorder, Dock.Top);
            root.Children.Add(toolbarBorder);

            // ---- banner while an old version is open (read-only tab)
            var bannerRow = new DockPanel { Margin = new Thickness(8, 5, 8, 5) };
            var closeVersion = new Button { Content = "Đóng — về bản hiện tại", ToolTip = "Đóng tab chỉ xem của bản sao và quay lại bản vẽ đang làm", Padding = new Thickness(10, 2, 10, 2), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            closeVersion.Click += (s, e) => VersionCloseRequested?.Invoke();
            DockPanel.SetDock(closeVersion, Dock.Right);
            bannerRow.Children.Add(closeVersion);
            _versionBannerText = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            Theme.Ref(_versionBannerText, TextBlock.ForegroundProperty, Theme.Fg);
            bannerRow.Children.Add(_versionBannerText);
            _versionBanner = new Border { Child = bannerRow, BorderThickness = new Thickness(1), CornerRadius = Theme.Corner, Margin = new Thickness(6, 0, 6, 4), Visibility = Visibility.Collapsed };
            Theme.Ref(_versionBanner, Border.BackgroundProperty, Theme.CardBg);
            Theme.Ref(_versionBanner, Border.BorderBrushProperty, Theme.Accent);
            DockPanel.SetDock(_versionBanner, Dock.Top);
            root.Children.Add(_versionBanner);
            // bộ quy tắc của dự án: chip 📏 trong hàng chip (ChatControl.Folder.cs; FB-2 thay cho thanh riêng ở đây)

            // ---- API key editor (inline: a password box in a popup gets no keys inside a PaletteSet)
            _apiKeyPanel = BuildApiKeyPanel();
            DockPanel.SetDock(_apiKeyPanel, Dock.Top);
            root.Children.Add(_apiKeyPanel);

            // ---- layer picker (inline: it has a search box)
            _layerPanel = BuildLayerPanel();
            DockPanel.SetDock(_layerPanel, Dock.Top);
            root.Children.Add(_layerPanel);

            // ---- project notes editor (inline: text boxes in WPF popups get no keys inside a PaletteSet)
            _notesPanel = BuildNotesPanel();
            DockPanel.SetDock(_notesPanel, Dock.Top);
            root.Children.Add(_notesPanel);

            // ---- bottom: tool status, chips, input, action buttons
            var bottom = new DockPanel { Margin = new Thickness(6, 2, 6, 6) };
            _toolStatus = MutedText("");
            _toolStatus.TextWrapping = TextWrapping.Wrap; // long hints ("Cần kích hoạt…", errors) are not cut at 300–400 px
            _toolStatus.TextTrimming = TextTrimming.None;
            _toolStatus.FontStyle = FontStyles.Italic;
            _toolStatus.Margin = new Thickness(0, 0, 0, 4);
            DockPanel.SetDock(_toolStatus, Dock.Top);
            bottom.Children.Add(_toolStatus);
            var autoLine = BuildAutoLine();   // FB-24
            DockPanel.SetDock(autoLine, Dock.Top);
            bottom.Children.Add(autoLine);

            // ---- what the running turn is doing: elapsed time + number of actions (real figures only)
            _busyLine = MutedText("");
            _busyLine.FontSize = 11;
            _busyLine.Margin = new Thickness(0, 0, 0, 3);
            _busyLine.Visibility = Visibility.Collapsed;
            _busyLine.ToolTip = "Lượt đang chạy: thời gian đã trôi qua và số thao tác CAD đã làm trên bản vẽ. Esc trong ô nhập hoặc ■ để dừng";
            DockPanel.SetDock(_busyLine, Dock.Top);
            bottom.Children.Add(_busyLine);
            _busyTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _busyTimer.Tick += (s, e) => UpdateBusyLine();

            // ---- queued message ("gửi thêm ý" while Claude works)
            _queuedRow = new DockPanel { Margin = new Thickness(0, 0, 0, 4), Visibility = Visibility.Collapsed };
            var dropQueued = SmallButton("Bỏ", "Không gửi tin đang chờ này nữa");
            dropQueued.Click += (s, e) => QueueCancelRequested?.Invoke();
            DockPanel.SetDock(dropQueued, Dock.Right);
            _queuedRow.Children.Add(dropQueued);
            _sendNow = SmallButton("Gửi ngay", "Đưa tin này vào lượt đang chạy, không chờ hết lượt");
            _sendNow.Tag = "send-now";
            _sendNow.Visibility = Visibility.Collapsed;
            _sendNow.Click += (s, e) => SendNowRequested?.Invoke();
            DockPanel.SetDock(_sendNow, Dock.Right);
            _queuedRow.Children.Add(_sendNow);
            _queuedText = MutedText("");
            _queuedText.FontSize = 11;
            _queuedRow.Children.Add(_queuedText);
            DockPanel.SetDock(_queuedRow, Dock.Top);
            bottom.Children.Add(_queuedRow);
            // FB-1 / FB-2: gợi ý bước tiếp một hàng, chip (đối tượng chọn, layer, dự án, tìm, quy tắc, ảnh, file) một hàng;
            // thiếu chỗ thì cuộn ngang (HScrollRow), không xuống dòng
            _suggestionRow = new HScrollRow(_suggestions) { Margin = new Thickness(0, 0, 0, 4) };
            DockPanel.SetDock(_suggestionRow, Dock.Top);
            bottom.Children.Add(_suggestionRow);
            _chipRow = new HScrollRow(_chips) { Margin = new Thickness(0, 0, 0, 2) };
            DockPanel.SetDock(_chipRow, Dock.Top);
            bottom.Children.Add(_chipRow);

            var actions = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
            _send = MakeButton("Gửi", "Gửi (Enter). Shift+Enter xuống dòng, / để chọn mẫu lệnh, ↑↓ gọi lại tin đã gửi");
            DockPanel.SetDock(_send, Dock.Right);
            actions.Children.Add(_send);
            var auto = BuildAutoBox();   // FB-24
            DockPanel.SetDock(auto, Dock.Right);
            actions.Children.Add(auto);
            var left = new RowPanel();
            _leftActions = left;
            // Same icon row as the toolbar (screen A1): glyph + "Tên — giải thích ngắn" tooltip.
            _pickSel = IconButton("⬚", "Chọn đối tượng — quét chọn trên bản vẽ để gửi kèm tin nhắn");
            _pickPt = IconButton("✛", "Lấy điểm — bấm điểm trên bản vẽ để chèn tọa độ vào tin nhắn (Enter để xong)");
            _addImg = IconButton("▨", "Ảnh — đính kèm ảnh phác thảo / ảnh scan (hoặc dán Ctrl+V, kéo thả vào khung chat)");
            _addFile = IconButton("📎", "File — đính kèm file Word (.docx), Excel (.xlsx), PDF có chữ, .csv / .txt / .md vào tin nhắn này (hoặc dán file đã copy, kéo thả vào khung chat)");
            _capture = IconButton("⛶", "Chụp — chụp vùng bản vẽ đang xem gửi kèm, để chỉ cho CAD \"chỗ này sai\"");
            _capture.Click += (s, e) => CaptureScreenRequested?.Invoke();
            // "Thư mục làm việc": ẩn hẳn khi tính năng tắt (FolderGate), không hiện nút bị khóa
            _folderBtn = IconButton("📁", "Thư mục — gắn thư mục tài liệu (Word, Excel, PDF có chữ, txt) cho đoạn chat này; CAD chỉ đọc, không sửa file");
            _folderBtn.Visibility = Visibility.Collapsed;
            _folderBtn.Click += (s, e) => FolderButtonClicked();
            foreach (var b in new[] { _pickSel, _pickPt, _addImg, _addFile, _capture, _folderBtn }) { b.Margin = new Thickness(0, 0, 2, 0); left.Children.Add(b); }
            actions.Children.Add(new HScrollRow(left));   // khung chat hẹp: hàng nút cuộn, không che nút Gửi
            _pickSel.Click += (s, e) => PickSelectionRequested?.Invoke();
            _pickPt.Click += (s, e) => PickPointRequested?.Invoke();
            _addImg.Click += (s, e) => BrowseImage();
            _addFile.Click += (s, e) => BrowseFile();
            _send.Click += (s, e) => SubmitInput();
            DockPanel.SetDock(actions, Dock.Bottom);
            bottom.Children.Add(actions);

            _input = new TextBox
            {
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                MinHeight = 52,
                MaxHeight = 180,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(4),
            };
            Theme.Ref(_input, BackgroundProperty, Theme.InputBg);
            Theme.Ref(_input, ForegroundProperty, Theme.Fg);
            Theme.Ref(_input, TextBoxBase.CaretBrushProperty, Theme.Fg);
            Theme.Ref(_input, BorderBrushProperty, Theme.Border);
            _input.PreviewKeyDown += OnInputKeyDown;
            _input.TextChanged += (s, e) => { UpdateSlashPopup(); UpdateMentionPopup(); };
            DataObject.AddPastingHandler(_input, OnPasting);
            bottom.Children.Add(_input);
            // Input strip: same treatment as the toolbar, shadow pointing up.
            var bottomBorder = new Border
            {
                Child = bottom,
                CornerRadius = Theme.Corner,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Effect = Theme.Shadow(-2),
            };
            Theme.Ref(bottomBorder, Border.BackgroundProperty, Theme.HeaderBg);
            Theme.Ref(bottomBorder, Border.BorderBrushProperty, Theme.Border);
            DockPanel.SetDock(bottomBorder, Dock.Bottom);
            root.Children.Add(bottomBorder);
            _bottomBorder = bottomBorder;

            // ---- slash-template popup (feature 8)
            _slashList = new ListBox { MaxHeight = 260, MinWidth = 260, BorderThickness = new Thickness(1) };
            Theme.Ref(_slashList, BackgroundProperty, Theme.InputBg);
            Theme.Ref(_slashList, ForegroundProperty, Theme.Fg);
            Theme.Ref(_slashList, BorderBrushProperty, Theme.Border);
            _slashList.MouseDoubleClick += (s, e) => AcceptTemplate();
            _slashPopup = new Popup { PlacementTarget = _input, Placement = PlacementMode.Top, StaysOpen = false, Child = _slashList, AllowsTransparency = false };

            // ---- settings popup (features 14, 15, 19)
            _settingsPopup = new Popup { PlacementTarget = _settingsBtn, Placement = PlacementMode.Bottom, StaysOpen = false, Child = BuildSettingsPanel() };

            // ---- skills popup (+ Add skill / list)
            _skillsHeader = new TextBlock { FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            Theme.Ref(_skillsHeader, TextBlock.ForegroundProperty, Theme.Fg);
            var skillsHead = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var addInPanel = SmallButton("+ Add skill", "Thêm skill từ file .md hoặc Word .docx (chọn được nhiều file): vào thư viện và dùng luôn trong đoạn chat này");
            addInPanel.Margin = new Thickness(0);
            addInPanel.Click += (s, e) => AddSkillRequested?.Invoke();
            DockPanel.SetDock(addInPanel, Dock.Right);
            skillsHead.Children.Add(addInPanel);
            skillsHead.Children.Add(_skillsHeader);
            var skillsStack = new StackPanel { Margin = new Thickness(10), Width = 340 };
            skillsStack.Children.Add(skillsHead);
            skillsStack.Children.Add(new ScrollViewer { Content = _skillRows, MaxHeight = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var skillsBorder = new Border { BorderThickness = new Thickness(1), CornerRadius = Theme.Corner, Child = skillsStack };
            Theme.Ref(skillsBorder, Border.BackgroundProperty, Theme.InputBg);
            Theme.Ref(skillsBorder, Border.BorderBrushProperty, Theme.Border);
            _skillsPopup = new Popup { PlacementTarget = _skillsBtn, Placement = PlacementMode.Bottom, StaysOpen = false, Child = skillsBorder };

            // ---- macros popup
            var macrosHead = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var macrosFolder = SmallButton("Mở thư mục", "Mở thư mục macro trong Explorer");
            macrosFolder.Margin = new Thickness(0);
            macrosFolder.Click += (s, e) => OpenMacrosFolderRequested?.Invoke();
            DockPanel.SetDock(macrosFolder, Dock.Right);
            macrosHead.Children.Add(macrosFolder);
            var macrosTitle = new TextBlock { Text = "Macro — chạy lại không cần CAD", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            Theme.Ref(macrosTitle, TextBlock.ForegroundProperty, Theme.Fg);
            macrosHead.Children.Add(macrosTitle);
            var macrosStack = new StackPanel { Margin = new Thickness(10), Width = 340 };
            macrosStack.Children.Add(macrosHead);
            macrosStack.Children.Add(new ScrollViewer { Content = _macroRows, MaxHeight = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var macrosBorder = new Border { BorderThickness = new Thickness(1), CornerRadius = Theme.Corner, Child = macrosStack };
            Theme.Ref(macrosBorder, Border.BackgroundProperty, Theme.InputBg);
            Theme.Ref(macrosBorder, Border.BorderBrushProperty, Theme.Border);
            _macrosPopup = new Popup { PlacementTarget = _macrosBtn, Placement = PlacementMode.Bottom, StaysOpen = false, Child = macrosBorder };


            // ---- versions popup
            var versionsHead = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var versionsFolder = SmallButton("Mở thư mục", "Mở thư mục chứa các bản sao trong Explorer");
            versionsFolder.Margin = new Thickness(0);
            versionsFolder.Click += (s, e) => OpenVersionsFolderRequested?.Invoke();
            DockPanel.SetDock(versionsFolder, Dock.Right);
            versionsHead.Children.Add(versionsFolder);
            var versionsTitle = new TextBlock { Text = "Phiên bản của bản vẽ này", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            Theme.Ref(versionsTitle, TextBlock.ForegroundProperty, Theme.Fg);
            versionsHead.Children.Add(versionsTitle);
            var versionsHint = MutedText("Tự lưu bản sao ngay trước khi chat sửa bản vẽ, tối đa 30 phút một lần, giữ 10 bản gần nhất. Mở ra là một tab chỉ xem.");
            versionsHint.FontSize = 11;
            versionsHint.TextWrapping = TextWrapping.Wrap;
            versionsHint.Margin = new Thickness(0, 0, 0, 6);
            var versionsStack = new StackPanel { Margin = new Thickness(10), Width = 340 };
            versionsStack.Children.Add(versionsHead);
            versionsStack.Children.Add(versionsHint);
            versionsStack.Children.Add(new ScrollViewer { Content = _versionRows, MaxHeight = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var versionsBorder = new Border { BorderThickness = new Thickness(1), CornerRadius = Theme.Corner, Child = versionsStack };
            Theme.Ref(versionsBorder, Border.BackgroundProperty, Theme.InputBg);
            Theme.Ref(versionsBorder, Border.BorderBrushProperty, Theme.Border);
            _versionsPopup = new Popup { PlacementTarget = _versionsBtn, Placement = PlacementMode.Bottom, StaysOpen = false, Child = versionsBorder };

            // ---- @ names popup
            _mentionList = new ListBox { MaxHeight = 240, MinWidth = 240, BorderThickness = new Thickness(1) };
            Theme.Ref(_mentionList, BackgroundProperty, Theme.InputBg);
            Theme.Ref(_mentionList, ForegroundProperty, Theme.Fg);
            Theme.Ref(_mentionList, BorderBrushProperty, Theme.Border);
            _mentionList.MouseDoubleClick += (s, e) => AcceptMention();
            _mentionPopup = new Popup { PlacementTarget = _input, Placement = PlacementMode.Top, StaysOpen = false, Child = _mentionList };

            // popups must be in the logical tree for the theme resources to resolve
            foreach (var pop in new[] { _slashPopup, _settingsPopup, _skillsPopup, _macrosPopup, _versionsPopup, _mentionPopup })
            {
                DockPanel.SetDock(pop, Dock.Top);
                root.Children.Add(pop);
            }

            // ---- middle: history
            _scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = _messages,
            };
            // toasts float over the conversation only (not over the context bar's buttons at narrow widths),
            // they never push the messages around
            var middle = new Grid();
            _middle = middle;
            middle.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            middle.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            _contextStrip = BuildContextStrip();   // dòng mờ "đang dùng: skill · quy tắc" (ChatControl.Layout.cs)
            middle.Children.Add(_contextStrip);
            Grid.SetRow(_scroll, 1);
            middle.Children.Add(_scroll);
            Grid.SetRowSpan(_toasts, 2);
            middle.Children.Add(_toasts);
            root.Children.Add(middle);
            Content = root;
            RefreshChips();
        }
    }
}
