using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.Sidecar;
using ClaudeCAD.Plugin.UI;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: "Thư mục làm việc" — dự án (nhiều thư mục) gắn theo đoạn chat, cổng FolderGate, ba tool chỉ đọc,
    // chỉ mục + tìm theo từ khóa (docs/ke-hoach-tim-kiem-bo-quy-tac.md). Chỉ đọc: không có đường nào ghi, sửa, xóa file
    // trong thư mục của khách.
    public sealed partial class ChatController
    {
        private FolderTools _folderTools;
        private readonly ProjectStore _projects = new ProjectStore(ProjectStore.DefaultDirectory);
        private FolderSearchWindow _searchWindow;
        private string _searchProject;

        public const string FolderNotice =
            "📁 Nội dung các file CAD đọc trong thư mục này sẽ được gửi tới Claude để trả lời. CAD chỉ đọc, không sửa, không xóa file. " +
            "File ẩn, file chứa khóa / mật khẩu (.env, .pem, .key, .pfx…) và file trên 20 MB không được đọc. " +
            "Ô 🔍 Tìm trong dự án dò trên máy, không gửi gì cho CAD cho tới khi cậu tích đoạn và bấm Gửi.";

        public static string AbbreviationsFile =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClaudeCAD", "viet-tat.txt");

        /// <summary>Gọi một lần trong constructor.</summary>
        private void InitFolder(ChatControl ui)
        {
            _folderTools = new FolderTools(() => FolderGate.Enabled ? CurrentFolders() : null, EncodeFolderImage, ScopeOfChat);
            // "Bản vẽ gốc": .dwg / .dxf trong dự án đọc chỉ đọc ở database phụ, trên luồng chính AutoCAD
            _folderTools.CadReader = FolderCadTools.ReadCad;
            _folderTools.SheetReader = FolderCadTools.ReadSheetsOnly;
            _folderTools.OpenFiles = FolderCadTools.OpenFiles;
            _folderTools.Shop = ShopOfChat;
            _folderTools.ProjectSheet = () => LoadProjectStandard()?.Sheet;
            _folderTools.SheetEditor = SheetFileEditor.Edit;
            _folderTools.SheetPlotter = SheetPlotter.Plot;
            _folderTools.QuantityReader = (full, nested, hidden) => FolderCadTools.OnMain(() => DrawingService.ReadQuantities(full, nested, hidden));
            _folderTools.ShapeReader = full => FolderCadTools.OnMain(() => DrawingReader.ReadFile(full, MaxCheckEntities));
            _folderTools.AttachmentReader = full => FolderCadTools.OnMain(() => DrawingReader.ReadAttachments(full));
            _folderTools.Unsaved = full => FolderCadTools.OnMain(() => FolderCadTools.Unsaved(full));
            _folderTools.BoardReady = md => Ui.ShowShopBoard(md);
            ui.ShopBoardRequested += () => Guard("board", ShowBoard);
            _folderTools.StaleReader = full => FolderCadTools.OnMain(() => DrawingReader.ReadStale(full));
            _folderTools.TableReady = t => FolderCadTools.OnMain(() => { DrawingService.SetLastTable(t); return true; });
            _folderTools.RuleSetOfChat = () => FolderCadTools.OnMain(RulesToCheck);
            _folderTools.CheckStandard = () => TurnStandardWithProject(_turnSkillOnlyStandard ?? LoadStandard(ChatSkills()));
            _folderTools.EditRefusal = () => ReadOnly ? ReadOnlyReason ?? ToolDispatcher.ReadOnlyMessage : null;
            DrawingService.Shop = ShopOfChat;
            DrawingService.ProjectSheet = _folderTools.ProjectSheet;
            DrawingService.ProjectPath = VirtualPath;
            InitBaseDrawing(ui); // chuẩn từ bản vẽ gốc (ChatController.BaseDrawing.cs)
            DrawingService.BasePathResolver = _folderTools.ResolveCadPath; // G3: gắn bản vẽ gốc làm nền
            FolderTools.AbbreviationsProvider = () => Abbreviations.Load(AbbreviationsFile);
            try
            {
                // thư mục plugin (và thư mục bundle chứa nó) không được chọn làm thư mục làm việc
                string dll = PluginPaths.DllDirectory;
                if (!string.IsNullOrEmpty(dll))
                {
                    FolderReader.ExtraBlocked.Add(dll);
                    var parent = Path.GetDirectoryName(dll);
                    if (!string.IsNullOrEmpty(parent) && parent.EndsWith(".bundle", StringComparison.OrdinalIgnoreCase)) FolderReader.ExtraBlocked.Add(parent);
                    var contents = PluginPaths.ContentsDirectory;
                    if (!string.IsNullOrEmpty(contents)) FolderReader.ExtraBlocked.Add(contents);
                }
            }
            catch (Exception ex) { Logger.Warn("folder: blocked list: " + ex.Message); }
            ui.FolderChosen += path => Guard("folder", () => OnFolderChosen(path));
            ui.FolderRemoveRequested += () => Guard("folder", RemoveWorkFolder);
            ui.FolderPickerRequested += () => Guard("folder", OpenFolderPicker);
            ui.FolderScopeChosen += files => Guard("folder", () => OnFolderScopeChosen(files));
            ui.FolderMenuRequested += () => Guard("folder", ShowProjectMenu);
            ui.ProjectChosen += id => Guard("folder", () => AttachProject(id));
            ui.ProjectCreateRequested += name => Guard("folder", () => CreateProject(name));
            ui.ProjectDeleteRequested += id => Guard("folder", () => AskDeleteProject(id));
            ui.ProjectRenameRequested += name => Guard("folder", () => RenameProject(name));
            ui.ProjectFolderRemoveRequested += path => Guard("folder", () => RemoveProjectFolder(path));
            ui.SearchRequested += () => Guard("folder", OpenSearch);
            ui.AbbreviationsRequested += () => Guard("folder", EditAbbreviations);
            FolderGate.Changed += OnFolderGateChanged;
            UI.MarkdownView.CommentClicked = no => Guard("comment", () => MainThread.Post(() => Guard("comment", () => OpenComment(no))));
            InitRules(ui);
            InitDeviation(ui);
#if FOLDER_TRIAL_ON
            // chỉ bộ cài thử dựng với -p:FolderTrialOn=true (ClaudeCAD.Plugin.csproj); mặc định cổng do công tắc Sheet bật
            Logger.Info("folder feature: trial build, gate on");
            FolderGate.ForceOn();
#endif
        }

        /// <summary>Ảnh trong thư mục → cùng cách thu nhỏ / nén như ảnh đính kèm (cạnh dài ≤ 1568 px, PNG hoặc JPEG ≤ 3,5 MB).</summary>
        private static FolderImage EncodeFolderImage(string path)
        {
            var a = ImageAttachment.FromFile(path);
            return new FolderImage { MediaType = a.MediaType, Base64 = a.Base64, Width = a.Width, Height = a.Height };
        }

        /// <summary>Menu 📁 → Tình trạng các tờ: chỉ đọc danh sách, không tốn lượt Claude.</summary>
        private void ShowBoard()
        {
            var store = ShopOfChat();
            if (store == null) { Ui.SetToolStatus("Đoạn chat này chưa gắn dự án."); return; }
            System.Threading.Tasks.Task.Run(() => Guard("board", () => Ui.ShowShopBoard(ShopBoard.Markdown(store.Load()))));   // thư mục mạng chậm không làm đứng AutoCAD
        }

        /// <summary>Bấm liên kết góp ý trong khung chat: file của tờ đang mở ở tab khác thì chuyển sang tab đó.</summary>
        private void OpenComment(int no)
        {
            var docs = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager;
            var doc = docs.MdiActiveDocument;
            if (doc == null) return;
            try
            {
                var data = ShopOfChat()?.Load();
                string file = data == null ? null : ShopComments.All(data).FirstOrDefault(c => c.No == no)?.Sheet(data)?.File;
                if (file != null && !_busy && !file.Equals(VirtualPath(doc.Name), StringComparison.OrdinalIgnoreCase))
                    foreach (Autodesk.AutoCAD.ApplicationServices.Document d in docs)
                        if (file.Equals(VirtualPath(d.Name), StringComparison.OrdinalIgnoreCase)) { docs.MdiActiveDocument = doc = d; break; }
                DrawingService.GoToComment(doc, no);
            }
            catch (ToolException ex) { Ui.SetToolStatus(ex.Message); }
        }

        private void DisposeFolder()
        {
            FolderGate.Changed -= OnFolderGateChanged;
            try { _searchWindow?.Close(); } catch (Exception) { }
        }

        /// <summary>
        /// "Dấu" của danh sách thư mục dự án lúc khách tick phạm vi. Phạm vi lưu theo tên hiện (đường dẫn ảo) nên khi dự án thêm / bỏ /
        /// đổi thư mục ở đoạn chat khác, cùng tên có thể trỏ sang thư mục khác: lệch dấu thì không dùng phạm vi cũ nữa.
        /// </summary>
        private static string ScopeKey(WorkProject p) =>
            p == null ? "" : string.Join("\n", p.Folders.Select(f => f.TrimEnd('\\', '/').ToLowerInvariant()));

        public const string StaleScope = "(phạm vi tick cũ không còn khớp vì dự án đã đổi thư mục — nhờ khách bấm chip 📁 tick lại)";

        /// <summary>Phạm vi tick của đoạn chat; dự án đã đổi thư mục kể từ lúc tick → không cho đọc gì (không tự nới ra cả dự án).</summary>
        private IReadOnlyList<string> ScopeOfChat()
        {
            var t = _transcript;
            var scope = t?.WorkScope;
            if (scope == null || scope.Count == 0) return scope;
            var p = string.IsNullOrEmpty(t.ProjectId) ? null : _projects.Get(t.ProjectId);
            string now = ScopeKey(p);
            bool same = t.WorkScopeKey == null ? p != null && p.Folders.Count == 1 : t.WorkScopeKey == now;
            if (same) return scope;
            Logger.Info("folder scope: project folders changed since the scope was ticked; nothing readable until it is ticked again");
            return new List<string> { StaleScope };
        }

        /// <summary>Cổng đổi (thread Bảo mật gọi FolderGate.Set, từ luồng nền): xử lý trên luồng giao diện, không chạm _transcript từ luồng khác.</summary>
        private void OnFolderGateChanged() => Ui.Enqueue(OnFolderGateChangedCore);

        private void OnFolderGateChangedCore()
        {
            Logger.Info("folder feature " + (FolderGate.Enabled ? "on" : "off"));
            if (!FolderGate.Enabled)
            {
                // cổng tắt: đóng cửa sổ tìm / bảng duyệt, dừng theo dõi thư mục; các hook từ chối nếu còn gọi tới
                FolderIndex.StopAll();
                Ui.Enqueue(() =>
                {
                    try { _searchWindow?.Close(); } catch (Exception) { }
                    try { _ruleWindow?.Close(); } catch (Exception) { }
                });
            }
            ShowWorkFolder();
        }

        // ------------------------------------------------------------------ dự án của đoạn chat

        /// <summary>Đoạn chat cũ (trước 19/12) chỉ có một thư mục: chuyển thành dự án một thư mục (gọi được cả khi tính năng tắt).</summary>
        private void MigrateLegacyFolder()
        {
            if (_transcript == null || !string.IsNullOrEmpty(_transcript.ProjectId) || string.IsNullOrEmpty(_transcript.WorkFolder)) return;
            try
            {
                var p = _projects.ForSingleFolder(_transcript.WorkFolder);
                _transcript.ProjectId = p.Id;
                _transcript.WorkScopeKey = _transcript.WorkScope != null && _transcript.WorkScope.Count > 0 ? ScopeKey(p) : null;
                _transcript.WorkFolder = null;
                SaveTranscript();
                Logger.Info("folder: old chat folder moved into a project");
            }
            catch (Exception ex) { Logger.Warn("folder: migrate: " + ex.Message); }
        }

        /// <summary>Dự án của đoạn chat (đoạn chat cũ chỉ có một thư mục: chuyển thành dự án một thư mục).</summary>
        private WorkProject CurrentProject()
        {
            if (_transcript == null) return null;
            // chuyển đoạn chat cũ (một thư mục) thành dự án chỉ ở MigrateLegacyFolder: lúc mở đoạn chat / đoạn chat mới, trên luồng
            // giao diện. Hàm này còn được gọi từ luồng nền (tool thư mục, thẻ đề xuất) nên chỉ đọc, không ghi _transcript.
            return string.IsNullOrEmpty(_transcript.ProjectId) ? null : _projects.Get(_transcript.ProjectId);
        }

        /// <summary>Dữ liệu shop (danh sách tờ, chỗ để Excel / PDF) của dự án đang gắn; null = chưa có dự án hoặc tính năng tắt.</summary>
        private ShopStore ShopOfChat()
        {
            var p = FolderGate.Enabled ? CurrentProject() : null;
            return p == null ? null : new ShopStore(_projects.ProjectDir(p.Id), p.Folders);
        }

        /// <summary>Đường dẫn đầy đủ → đường dẫn trong dự án; null = file không thuộc dự án của đoạn chat.</summary>
        private string VirtualPath(string full)
        {
            var set = FolderGate.Enabled ? CurrentFolders() : null;
            if (set == null || string.IsNullOrEmpty(full) || !Path.IsPathRooted(full)) return null;
            foreach (var r in set.Roots)
            {
                string root = r.Full.TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
                if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return set.Join(r, full.Substring(root.Length).Replace('\\', '/'));
            }
            return null;
        }

        /// <summary>Các thư mục của dự án đoạn chat đang mở (null = chưa có / không thư mục nào đọc được).</summary>
        private FolderSet CurrentFolders() => FoldersOf(CurrentProject());

        /// <summary>
        /// Mọi thư mục của dự án (cả thư mục đang hỏng) để tên nhánh không đổi khi một thư mục mất kết nối; thư mục hỏng bị bỏ
        /// qua khi liệt kê / tìm. null = không thư mục nào đọc được.
        /// </summary>
        private static FolderSet FoldersOf(WorkProject p)
        {
            if (p == null || p.Folders.Count == 0) return null;
            if (!p.Folders.Any(f => FolderReader.CheckRoot(f) == null)) return null;
            return FolderSet.From(p.Folders);
        }

        /// <summary>Nút 📁 và chip theo cổng + dự án của đoạn chat đang mở (gọi khi đổi đoạn chat / bản vẽ).</summary>
        private void ShowWorkFolder()
        {
            bool on = FolderGate.Enabled;
            Ui.SetFolderFeature(on);
            var project = on ? CurrentProject() : null;
            ShowRuleBar(on ? project : null);
            // cửa sổ tìm thuộc dự án lúc mở: đoạn chat đổi sang dự án khác (hay bỏ dự án) thì đóng
            if (_searchWindow != null && project?.Id != _searchProject) Ui.Enqueue(() => { try { _searchWindow?.Close(); } catch (Exception) { } });
            if (project == null) { Ui.SetWorkFolder(null, 0); return; }
            var scope = _transcript?.WorkScope;
            var transcript = _transcript;
            Task.Run(() =>
            {
                var set = FoldersOf(project) ?? new FolderSet();
                var files = ListFiles(set);
                int inScope = scope == null || scope.Count == 0 ? -1 : FolderScope.Count(scope, files);
                // việc chậm của đoạn chat trước không ghi đè chip của đoạn chat đang mở
                if (!ReferenceEquals(transcript, _transcript) || _transcript?.ProjectId != project.Id) return;
                Ui.SetWorkFolder(project.Name, files.Count, inScope, Math.Max(1, project.Folders.Count));
                foreach (var r in set.Roots.Where(r => FolderReader.CheckRoot(r.Full) == null)) StartIndex(r.Full);
            });
        }

        private void StartIndex(string root)
        {
            var idx = FolderIndex.For(root);
            idx.Changed -= OnIndexChanged;
            idx.Changed += OnIndexChanged;
            idx.Start();
        }

        private void OnIndexChanged() => _searchWindow?.IndexChanged();

        private static List<string> ListFiles(FolderSet set)
        {
            if (set == null || set.IsEmpty) return new List<string>();
            try { return set.List().Files.Select(f => f.Path).ToList(); }
            catch (Exception) { return new List<string>(); }
        }

        private bool BusyRefused(string what)
        {
            if (!_busy) return false;
            Ui.ShowToast("CAD đang làm, chờ xong lượt rồi " + what + ".", ChatControl.ToastKind.Info);
            return true;
        }

        private void ShowProjectMenu()
        {
            if (!FolderGate.Enabled || _transcript == null) return;
            var items = _projects.All().Select(p => new ChatControl.ProjectItem { Id = p.Id, Name = p.Name, Folders = p.Folders.ToList() }).ToList();
            Ui.ShowProjectMenu(items, CurrentProject()?.Id);
        }

        private void AttachProject(string id)
        {
            if (!FolderGate.Enabled || _transcript == null || BusyRefused("đổi dự án")) return;
            var p = _projects.Get(id);
            if (p == null) return;
            _transcript.ProjectId = p.Id;
            _transcript.WorkFolder = null;
            _transcript.WorkScope = null;
            _transcript.RulesOff.Clear(); _transcript.RuleChoices.Clear(); _transcript.AutoMaps.Clear();   // FB-19: mọi bộ đã duyệt của dự án tự bật
            SaveTranscript();
            Logger.Info("folder: project attached (" + p.Folders.Count + " folder(s))");
            ShowFolderNoticeOnce();
            ShowWorkFolder();
            AnnounceProjectRules(p);
        }

        private void CreateProject(string name)
        {
            if (!FolderGate.Enabled || _transcript == null || BusyRefused("tạo dự án")) return;
            var p = _projects.Create(name);
            _transcript.ProjectId = p.Id;
            _transcript.WorkFolder = null;
            _transcript.WorkScope = null;
            _transcript.RulesOff.Clear(); _transcript.RuleChoices.Clear(); _transcript.AutoMaps.Clear();
            SaveTranscript();
            ShowWorkFolder();
            Ui.ShowToast("Đã tạo dự án \"" + p.Name + "\". Chọn thư mục tài liệu đầu tiên.", ChatControl.ToastKind.Success);
            Ui.BrowseFolderForProject();
        }

        private void RenameProject(string name)
        {
            var p = CurrentProject();
            if (p == null) return;
            p.Name = ProjectStore.CleanName(name);
            _projects.Save(p);
            ShowWorkFolder();
        }

        private void RemoveProjectFolder(string full)
        {
            var p = CurrentProject();
            if (p == null || BusyRefused("bỏ thư mục")) return;
            p.Folders.RemoveAll(f => string.Equals(f, full, StringComparison.OrdinalIgnoreCase));
            _projects.Save(p);
            _transcript.WorkScope = null;   // đường dẫn ảo đổi khi số thư mục đổi
            SaveTranscript();
            FolderIndex.Peek(full)?.StopWatching();
            ShowWorkFolder();
        }

        /// <summary>Bấm chip 📁: liệt kê file (ngoài luồng chính) rồi mở bảng tick.</summary>
        private void OpenFolderPicker()
        {
            if (!FolderGate.Enabled) return;
            var project = CurrentProject();
            if (project == null || BusyRefused("đổi phạm vi")) return;
            var scope = _transcript.WorkScope ?? new List<string>();
            Task.Run(() =>
            {
                var set = CurrentFolders();
                if (set == null) { Ui.ShowToast("Không đọc được thư mục nào của dự án (thư mục bị xóa / đổi tên?).", ChatControl.ToastKind.Warning, 6); return; }
                Ui.ShowFolderPicker(project.Name, ListFiles(set), scope);
            });
        }

        private void OnFolderScopeChosen(List<string> files)
        {
            if (_transcript == null || !FolderGate.Enabled || BusyRefused("đổi phạm vi")) return;
            string pid = _transcript.ProjectId;
            Task.Run(() =>
            {
                var scope = FolderScope.Compact(files ?? new List<string>(), ListFiles(CurrentFolders()));
                Ui.Enqueue(() =>
                {
                    if (_transcript?.ProjectId != pid) return;   // đoạn chat / dự án đã đổi trong lúc chờ
                    _transcript.WorkScope = scope.Count > 0 ? scope : null;
                    _transcript.WorkScopeKey = scope.Count > 0 ? ScopeKey(CurrentProject()) : null;
                    SaveTranscript();
                    Logger.Info("folder scope: " + (scope.Count == 0 ? "whole project" : scope.Count + " item(s)"));
                    ShowWorkFolder();
                });
            });
        }

        /// <summary>Thư mục khách chọn: thêm vào dự án của đoạn chat (chưa có dự án thì tạo dự án tên = tên thư mục).</summary>
        private void OnFolderChosen(string path)
        {
            if (!FolderGate.Enabled || _transcript == null || BusyRefused("đổi thư mục")) return;
            string why = FolderReader.CheckRoot(path);
            if (why != null) { Ui.ShowToast("Không dùng được thư mục này: " + why + ".", ChatControl.ToastKind.Warning, 6); return; }
            string full = Path.GetFullPath(path);
            var p = CurrentProject();
            if (p == null)
            {
                p = _projects.Create(Path.GetFileName(full.TrimEnd('\\', '/')), new[] { full });
                _transcript.ProjectId = p.Id;
                _transcript.RulesOff.Clear(); _transcript.RuleChoices.Clear(); _transcript.AutoMaps.Clear();
            }
            else if (!ProjectStore.AddFolder(p, full))
            {
                Ui.ShowToast(p.Folders.Count >= WorkProject.MaxFolders ? $"Dự án đã có {WorkProject.MaxFolders} thư mục (tối đa)." : "Thư mục này đã có trong dự án.", ChatControl.ToastKind.Info);
                return;
            }
            else _projects.Save(p);
            _transcript.WorkFolder = null;
            _transcript.WorkScope = null; // thêm thư mục: đọc lại cả dự án
            SaveTranscript();
            Logger.Info("folder attached: project has " + p.Folders.Count + " folder(s)");
            ShowFolderNoticeOnce();
            ShowWorkFolder();
            AnnounceProjectRules(p);   // thư mục mới có sẵn "Quy tắc ClaudeCAD": tự bật, trừ bộ chưa duyệt (FB-19)
        }

        private void ShowFolderNoticeOnce()
        {
            if (_settings.FolderNoticeShown) return;
            _settings.FolderNoticeShown = true;
            _settings.Save();
            Ui.AddNote(FolderNotice);
        }

        /// <summary>✕ trên chip: bỏ dự án khỏi đoạn chat (dự án và chỉ mục vẫn giữ để dùng lại).</summary>
        private void RemoveWorkFolder()
        {
            if (_transcript == null || (_transcript.WorkFolder == null && _transcript.ProjectId == null) || BusyRefused("bỏ dự án")) return;
            _transcript.DetachProject();
            SaveTranscript();
            ShowWorkFolder();
        }

        /// <summary>"Xóa dự án…": đếm bộ quy tắc ở luồng nền (thư mục có thể trên ổ mạng) rồi hỏi lại.</summary>
        private void AskDeleteProject(string id)
        {
            if (!FolderGate.Enabled || BusyRefused("xóa dự án")) return;
            var p = _projects.Get(id);
            if (p == null) { Ui.ShowToast("Dự án này không còn.", ChatControl.ToastKind.Info); return; }
            Task.Run(() =>
            {
                int rules = 0;
                var onlyHere = new List<string>();
                try
                {
                    var store = Rules(p);
                    rules = store.All().Count;
                    // bộ chưa có (hoặc mới hơn bản) trong thư mục dự án: xóa dự án là mất
                    onlyHere = (store.WriteFolder == null ? store.All() : store.NotInFolder()).Select(s => s.Name).ToList();
                }
                catch (Exception ex) { Logger.Warn("project delete: rules not counted: " + ex.Message); }
                Ui.AskDeleteProject(p.Name, p.Folders.Count, rules, onlyHere, () => Guard("folder", () => DeleteProject(id)));
            });
        }

        private void DeleteProject(string id)
        {
            if (!FolderGate.Enabled || BusyRefused("xóa dự án")) return;
            var p = _projects.Get(id);
            if (p == null) return;
            var free = _projects.OnlyIn(p);
            try { _projects.Delete(id); }
            catch (Exception ex) { Ui.ShowToast("Chưa xóa được dự án: " + ErrorText.Reason(ex), ChatControl.ToastKind.Error, 8); return; }
            // các bản vẽ khác đang trỏ tới dự án này: không tìm thấy dự án thì tự coi như chưa gắn (CurrentProject)
            bool here = _transcript?.ProjectId == id;
            if (_transcript != null && _transcript.Tabs.Any(x => x.ProjectId == id))
            {
                foreach (var x in _transcript.Tabs.Where(x => x.ProjectId == id)) x.DetachProject();
                SaveTranscript();
            }
            if (here)
            {
                try { _ruleWindow?.Close(); } catch (Exception) { }
                ShowWorkFolder();
            }
            Task.Run(() => { foreach (var f in free) FolderIndex.Forget(f); });
            Logger.Info("folder: project deleted (" + p.Folders.Count + " folder(s), files untouched)");
            Ui.ShowToast($"Đã xóa dự án \"{p.Name}\". File tài liệu trên máy vẫn giữ nguyên.", ChatControl.ToastKind.Success, 6);
        }

        /// <summary>Phần "folder" của user_message: chỉ khi cổng bật và đoạn chat có dự án dùng được.</summary>
        private void AddFolderToPayload(Dictionary<string, object> payload)
        {
            _folderTools?.NewTurn();
            _wroteFiles = false;
            // file đính kèm chạy cả khi Thư mục làm việc tắt: phải đếm lại lượt TRƯỚC lệnh thoát sớm theo cổng
            _attachedTools?.NewTurn();
            if (!FolderGate.Enabled) return;
            var set = CurrentFolders();
            if (set == null) return;
            payload["folder"] = new Dictionary<string, object> { ["name"] = set.Describe() };
        }

        /// <summary>Ba tool thư mục: ngoài luồng chính AutoCAD (đọc file lớn không làm treo AutoCAD).</summary>
        private Task<Dictionary<string, object>> HandleFolderToolAsync(Dictionary<string, object> msg)
        {
            string id = msg.TryGetValue("id", out var idv) ? idv as string : null;
            string tool = msg.TryGetValue("tool", out var tv) ? tv as string : null;
            return Task.Run(() =>
            {
                try
                {
                    var p = new Params(tool, msg.TryGetValue("params", out var pv) ? pv as Dictionary<string, object> : null);
                    return ToolDispatcher.Ok(id, _folderTools.Run(tool, p));
                }
                catch (Exception ex)
                {
                    Logger.Info($"tool {tool} refused / failed: {(ex is ToolException te ? te.Code : ex.GetType().Name)}");
                    return ToolDispatcher.ErrorEnvelope(id, tool, ex);
                }
            });
        }

        // ---------------------------------------------------------------- file đính kèm (Word / Excel / PDF / chữ)

        private AttachedFileTools _attachedTools;

        /// <summary>Phần "files" của attachments: file ngắn nhúng chữ, file dài chỉ gửi tên / số trang; ghi nhớ file để tool đọc từng phần.</summary>
        private void AddFilesToPayload(Dictionary<string, object> attachments, ComposedMessage m)
        {
            var reg = _transcript?.AttachedFiles;
            foreach (var f in m.Files)
            {
                // a name already used by another file of this chat would let attached_read open the wrong one
                if (reg != null && reg.TryGetValue(f.Name, out var old) && !string.Equals(old, f.Path, StringComparison.OrdinalIgnoreCase))
                    f.Name = FileAttachments.UniqueName(f.Name, n => reg.ContainsKey(n));
                if (reg != null) reg[f.Name] = f.Path;
                Logger.Info($"attach file: {f.Name} ({f.Kind}, {(f.Bytes + 1023) / 1024} KB, {(f.Mode == AttachedMode.Inline ? "inline" : "tool")})");
            }
            attachments["files"] = m.Files.Select(f => (object)f.ToPayload()).ToList();
        }

        private AttachedFileTools AttachedTools()
        {
            if (_attachedTools == null) _attachedTools = new AttachedFileTools(() => _transcript?.AttachedFiles);
            return _attachedTools;
        }

        /// <summary>Tool attached_read: ngoài luồng chính AutoCAD, chỉ đọc đúng file đã đính kèm trong đoạn chat này.</summary>
        private Task<Dictionary<string, object>> HandleAttachedToolAsync(Dictionary<string, object> msg)
        {
            string id = msg.TryGetValue("id", out var idv) ? idv as string : null;
            string tool = msg.TryGetValue("tool", out var tv) ? tv as string : null;
            var tools = AttachedTools();
            return Task.Run(() =>
            {
                try
                {
                    var p = new Params(tool, msg.TryGetValue("params", out var pv) ? pv as Dictionary<string, object> : null);
                    return ToolDispatcher.Ok(id, tools.Run(tool, p));
                }
                catch (Exception ex)
                {
                    Logger.Info($"tool {tool} refused / failed: {(ex is ToolException te ? te.Code : ex.GetType().Name)}");
                    return ToolDispatcher.ErrorEnvelope(id, tool, ex);
                }
            });
        }

        // ------------------------------------------------------------------ tìm theo từ khóa

        private void OpenSearch()
        {
            if (!FolderGate.Enabled) return;
            var p = CurrentProject();
            if (p == null) { Ui.ShowToast("Gắn dự án (nút 📁) trước khi tìm.", ChatControl.ToastKind.Info); return; }
            if (_searchWindow != null && _searchProject == p.Id) { _searchWindow.Activate(); return; }
            try { _searchWindow?.Close(); } catch (Exception) { }
            var set = CurrentFolders();
            if (set != null) foreach (var r in set.Roots.Where(r => FolderReader.CheckRoot(r.Full) == null)) StartIndex(r.Full);
            // mọi hook gắn với dự án + đoạn chat lúc mở cửa sổ (đổi đoạn chat / dự án thì cửa sổ đóng, xem ShowWorkFolder)
            string pid = p.Id;
            var chat = _transcript;
            Func<FolderSet> folders = () => FolderGate.Enabled ? FoldersOf(_projects.Get(pid)) : null;
            var hooks = new FolderSearchWindow.Hooks
            {
                Search = (q, variants) =>
                {
                    var s = folders();
                    if (s == null) return new FolderSearch.Result();
                    var scope = chat?.ProjectId == pid ? chat.WorkScope : null;
                    var res = FolderSearch.Run(s, variants, f => FolderScope.Allows(scope, f));
                    res.Keywords = KeywordSearch.Run(s, variants, f => FolderScope.Allows(scope, f));
                    return res;
                },
                Expand = q => Abbreviations.Load(AbbreviationsFile).Expand(q),
                Status = () => FolderGate.Enabled ? IndexStatus(folders()) : "Tính năng Thư mục làm việc đang tắt.",
                Open = h => OpenHit(h, folders()),
                OpenFolder = h => OpenHitFolder(h, folders()),
                EditAbbreviations = _ => EditAbbreviations(),
                SendToChat = SendHitsToChat,
                Meanings = SuggestMeaningsAsync,
                CreateRules = hits => ProposeRules(pid, hits),
                // FB-5 A3: mục lục (từ chỉ mục; file chưa lập chỉ mục thì đọc ngay), trong phạm vi tick của đoạn chat
                Outline = vpath =>
                {
                    var s = folders();
                    if (s == null) return new List<OutlineEntry>();
                    var scope = chat?.ProjectId == pid ? chat.WorkScope : null;
                    if (!FolderScope.Allows(FolderScope.Clean(scope), vpath)) throw new InvalidOperationException("file nằm ngoài phạm vi đã chọn cho đoạn chat");
                    return DocOutline.Build(DocOutline.FileOf(s, vpath));
                },
                Files = () =>
                {
                    var s = folders();
                    var list = new List<string>();
                    if (s == null) return list;
                    var scope = FolderScope.Clean(chat?.ProjectId == pid ? chat.WorkScope : null);
                    foreach (var root in s.Roots)
                    {
                        var idx = FolderIndex.Peek(root.Full);
                        if (idx == null) continue;
                        foreach (var f in idx.Snapshot().Where(x => x.Status == "ok" && x.Kind != "xlsx").OrderBy(x => x.Path, StringComparer.OrdinalIgnoreCase))
                        {
                            string v = s.Join(root, f.Path);
                            if (FolderScope.Allows(scope, v)) list.Add(v);
                        }
                    }
                    return list;
                },
            };
            var w = new FolderSearchWindow(p.Name, hooks, Ui.Resources);
            _searchWindow = w;
            _searchProject = p.Id;
            w.Closed += (s, e) => { if (ReferenceEquals(_searchWindow, w)) { _searchWindow = null; _searchProject = null; } };
            ShowModeless(w);
        }

        /// <summary>
        /// Cửa sổ không chặn trong AutoCAD: Application.ShowModelessWindow gắn chủ là cửa sổ AutoCAD (không tụt ra sau, nhận
        /// phím gõ). Ngoài AutoCAD (test) thì Show thường.
        /// </summary>
        private static void ShowModeless(System.Windows.Window w)
        {
            try
            {
                // AutoCAD tự nhớ rồi áp lại kích thước cũ theo loại cửa sổ: các cửa sổ tự nhớ lấy thì tắt phần đó (popup phải theo nội dung, FB-23)
                bool own = w is AskWindow || w is CardWindow || w is RuleReviewWindow;
                if (own) Autodesk.AutoCAD.ApplicationServices.Application.ShowModelessWindow(Autodesk.AutoCAD.ApplicationServices.Application.MainWindow.Handle, w, false);
                else Autodesk.AutoCAD.ApplicationServices.Application.ShowModelessWindow(w);
            }
            catch (Exception ex) { Logger.Warn("modeless window: " + ex.Message); w.Show(); }
        }

        private static string IndexStatus(FolderSet set)
        {
            if (set == null) return "Dự án chưa có thư mục đọc được.";
            int total = 0, done = 0, scan = 0, err = 0, cut = 0, broken = 0;
            bool busy = false, truncated = false;
            foreach (var r in set.Roots)
            {
                if (FolderReader.CheckRoot(r.Full) != null) { broken++; continue; }
                var idx = FolderIndex.Peek(r.Full);
                if (idx == null) continue;
                total += idx.Total; done += idx.Done; busy |= idx.Busy; truncated |= idx.ListingTruncated;
                foreach (var f in idx.Snapshot()) { if (f.Status == "scan") scan++; else if (f.Status == "error") err++; if (f.Cut) cut++; }
            }
            var sb = new StringBuilder();
            sb.Append(set.Roots.Count).Append(" thư mục · ");
            sb.Append(done < total || busy ? $"đang đọc {done}/{total} file (tìm được trên phần đã đọc)" : $"đã đọc {total} file");
            if (truncated) sb.Append($" · CHỈ đọc {FolderReader.MaxFiles} file đầu / {FolderReader.MaxDepth} cấp mỗi thư mục, còn file chưa đọc");
            if (cut > 0) sb.Append($" · {cut} file quá dài chỉ đọc phần đầu");
            if (broken > 0) sb.Append($" · {broken} thư mục không mở được");
            if (scan > 0) sb.Append($" · {scan} PDF scan chưa tìm được");
            if (err > 0) sb.Append($" · {err} file lỗi");
            sb.Append(" · tìm trên máy, không tốn lượt CAD");
            return sb.ToString();
        }

        /// <summary>Mở file bằng chương trình mặc định + chép cụm đã khớp để Ctrl+F, Ctrl+V (câu c đã chốt).</summary>
        private void OpenHit(SearchHit h, FolderSet set)
        {
            if (!FolderGate.Enabled) return;
            string full;
            try { full = set?.FullPath(h.VPath); }
            catch (FolderException ex) { Ui.ShowToast(ErrorText.Reason(ex), ChatControl.ToastKind.Warning); return; }
            if (full == null || !File.Exists(full)) { Ui.ShowToast("Không còn file này trong thư mục.", ChatControl.ToastKind.Warning); return; }
            string find = !string.IsNullOrWhiteSpace(h.Matched) ? h.Matched : h.Title;
            try { if (!string.IsNullOrWhiteSpace(find)) System.Windows.Clipboard.SetText(find); } catch (Exception) { }
            try { Process.Start(new ProcessStartInfo(full) { UseShellExecute = true }); }
            catch (Exception ex) { Ui.ShowToast("Không mở được file: " + ErrorText.Reason(ex), ChatControl.ToastKind.Warning); return; }
            Ui.ShowToast($"Đã mở {h.File} — {h.Where}. Đã chép \"{Trim(find, 40)}\": bấm Ctrl+F rồi Ctrl+V để tới đúng chỗ.", ChatControl.ToastKind.Info, 8);
        }

        private void OpenHitFolder(SearchHit h, FolderSet set)
        {
            if (!FolderGate.Enabled) return;
            try
            {
                string full = set?.FullPath(h.VPath);
                if (full == null) return;
                Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + full + "\"") { UseShellExecute = true });
            }
            catch (Exception ex) { Ui.ShowToast("Không mở được thư mục: " + ErrorText.Reason(ex), ChatControl.ToastKind.Warning); }
        }

        private void EditAbbreviations()
        {
            try
            {
                string f = AbbreviationsFile;
                Directory.CreateDirectory(Path.GetDirectoryName(f));
                if (!File.Exists(f)) File.WriteAllText(f, Abbreviations.Template, new UTF8Encoding(true));
                Process.Start(new ProcessStartInfo("notepad.exe", "\"" + f + "\"") { UseShellExecute = true });
            }
            catch (Exception ex) { Ui.ShowToast("Không mở được từ điển viết tắt: " + ErrorText.Reason(ex), ChatControl.ToastKind.Warning); }
        }

        /// <summary>Đoạn đã tích → chèn vào ô nhập (cậu thấy đúng chữ sẽ gửi, gõ thêm câu hỏi rồi bấm gửi).</summary>
        private void SendHitsToChat(List<SearchHit> hits)
        {
            Ui.InsertAtCaret(FolderSearch.FormatExcerpts(hits));
            Ui.ShowToast($"Đã chèn {Math.Min(hits.Count, FolderSearch.MaxSendHits)} đoạn vào ô nhập. Gõ câu hỏi rồi gửi.", ChatControl.ToastKind.Success);
        }

        private static string Trim(string s, int n) => string.IsNullOrEmpty(s) ? "" : s.Length > n ? s.Substring(0, n) + "…" : s;
    }
}
