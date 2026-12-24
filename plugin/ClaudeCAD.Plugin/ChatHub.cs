using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Autodesk.AutoCAD.ApplicationServices;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.Sidecar;
using ClaudeCAD.Plugin.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin
{
    /// <summary>
    /// Mỗi bản vẽ một bộ điều khiển (docs/spec-lam-viec-song-song.md, đợt 2–3): khung chat, phiên trợ lý, lượt, hoàn tác riêng, gắn chặt với đúng bản vẽ đó
    /// nên chuyển sang bản vẽ khác thì lượt vẫn chạy tiếp. Chỉ bật ở bộ cài thử (FolderTrialOn); tắt thì một bộ điều khiển đi theo bản vẽ đứng trước như cũ.
    /// Mọi thứ ở đây chạy trên luồng chính của AutoCAD.
    /// </summary>
    public sealed class ChatHub : IDisposable
    {
        private static readonly TimeSpan SleepAfter = TimeSpan.FromMinutes(10);

        public readonly ChatPalette Palette = new ChatPalette();
        public readonly PaletteSettings Settings = PaletteSettings.Load();
        public readonly bool PerFile;
        /// <summary>CLAUDECHATSELFTEST đang mở / đóng bản vẽ tạm: không tạo khung chat cho chúng.</summary>
        public static bool Suspended;

        private readonly Dictionary<Document, ChatController> _byDoc = new Dictionary<Document, ChatController>();
        private ChatController _none;      // PerFile: chưa mở bản vẽ nào; không PerFile: bộ điều khiển duy nhất
        private ChatController _front;
        private bool _shown;
        private System.Threading.Timer _sleep;

        public ChatHub()
        {
#if FOLDER_TRIAL_ON
            FolderGate.ForceOn();
#endif
            PerFile = FolderGate.ForcedOn;
            // AcadTheme chỉ giữ một nơi nghe: báo cho mọi khung chat. COLORTHEME vẫn lo các bản AutoCAD không có thông báo này.
            AcadTheme.Subscribe(() => Quiet("acad theme", () => { foreach (var c in All) c.OnAcadThemeChanged(); }));
            if (!PerFile) return;
            Logger.Info("one chat per drawing: on");
            var dm = AcApp.DocumentManager;
            dm.DocumentToBeDestroyed += OnToBeDestroyed;
            dm.DocumentActivated += OnActivated;
            AcApp.BeginQuit += OnBeginQuit;
            AcApp.BeginCloseAll += OnBeginCloseAll;
            AcApp.QuitAborted += OnQuitAborted;
            _sleep = new System.Threading.Timer(_ => MainThread.Post(() => Quiet("idle assistants", SleepIdle)), null, SleepAfter, TimeSpan.FromMinutes(2));
        }

        private static void Quiet(string what, Action a)
        {
            try { a(); }
            catch (Exception ex) { Logger.Error("chat hub: " + what, ex); }
        }

        public IEnumerable<ChatController> All => _byDoc.Values.Concat(_none == null ? Enumerable.Empty<ChatController>() : new[] { _none }).Distinct().ToList();

        /// <summary>Bộ điều khiển đang hiện trên khung chat (tạo khi cần).</summary>
        public ChatController Front
        {
            get
            {
                if (_front == null) SetFront(PerFile ? For(AcApp.DocumentManager.MdiActiveDocument) : _none = new ChatController(this, null, 0));
                return _front;
            }
        }

        public ChatController FrontOrNull => _front;
        /// <summary>AutoCAD đang thoát.</summary>
        public bool Closing { get; private set; }
        public bool IsFront(ChatController c) => _front == c;

        private ChatController For(Document doc)
        {
            if (doc == null) return _none ?? _byDoc.Values.FirstOrDefault() ?? (_none = new ChatController(this, null, FreeSlot()));
            if (_byDoc.TryGetValue(doc, out var c)) return c;
            var viewing = All.FirstOrDefault(x => x.ShowsVersion(doc));   // phiên bản cũ mở từ khung chat: thuộc về bản vẽ gốc
            if (viewing != null) return viewing;
            if (_none != null && _none.Adopt(doc)) { c = _none; _none = null; }   // khung chat mở lúc chưa có bản vẽ
            else c = new ChatController(this, doc, FreeSlot());
            _byDoc[doc] = c;
            try { doc.BeginDocumentClose += OnBeginClose; } catch (Exception ex) { Logger.Warn("close event: " + ex.Message); }
            return c;
        }

        /// <summary>Số nhỏ nhất chưa dùng: tên pipe và thư mục skill riêng của từng trợ lý.</summary>
        private int FreeSlot() => Enumerable.Range(0, int.MaxValue).First(i => All.All(c => c.Slot != i));

        private void SetFront(ChatController c)
        {
            _front = c;
            Palette.SetControl(c.Control);
        }

        /// <summary>Mở khung chat ở bản vẽ đang đứng trước.</summary>
        public ChatController Show()
        {
            if (PerFile) SetFront(For(AcApp.DocumentManager.MdiActiveDocument));
            var c = Front;
            _shown = true;
            Palette.Show();
            c.Start();
            if (PerFile) Quiet("front", c.OnFront);
            RefreshFiles();
            return c;
        }

        // ------------------------------------------------------------------ bản vẽ

        private void OnActivated(object sender, DocumentCollectionEventArgs e) => Quiet("drawing activated", () =>
        {
            if (!_shown || Suspended || e.Document == null) return;
            var c = For(e.Document);
            SetFront(c);
            if (!Palette.Visible && !c.Started) return;   // khung chat đang đóng: chưa chạy trợ lý cho từng bản vẽ mở ra
            c.Start();
            c.OnFront();
            RefreshFiles();
        });

        private void OnToBeDestroyed(object sender, DocumentCollectionEventArgs e) => Quiet("drawing closing", () =>
        {
            var doc = e.Document;
            if (doc == null) return;
            foreach (var x in All) x.OnClosing(doc);
            if (!_byDoc.TryGetValue(doc, out var c)) return;
            _byDoc.Remove(doc);
            try { doc.BeginDocumentClose -= OnBeginClose; } catch (Exception) { }
            if (_front == c)
            {
                // khung chat không trỏ vào bộ điều khiển đã đóng; bản vẽ kế được kích hoạt thì đổi tiếp
                _front = null;
                MainThread.Post(() => Quiet("next chat", () =>
                {
                    if (Closing || !_shown || _front != null) return;
                    var next = For(AcApp.DocumentManager.MdiActiveDocument);
                    SetFront(next);
                    next.Start();
                    next.OnFront();
                    RefreshFiles();
                }));
            }
            c.Dispose();
            TurnEnded(null);
        });

        /// <summary>Đóng file đang chạy hoặc còn tin chờ: hỏi trước.</summary>
        private void OnBeginClose(object sender, DocumentBeginCloseEventArgs e) => Quiet("begin close", () =>
        {
            if (!(sender is Document doc) || !_byDoc.TryGetValue(doc, out var c) || DateTime.UtcNow < _closeAllOk) return;
            string why = c.CloseWarning;
            if (why == null) return;
            var r = System.Windows.Forms.MessageBox.Show($"{NameOf(doc)}: {why}\n\nDừng lại và đóng bản vẽ?", "ClaudeCAD", System.Windows.Forms.MessageBoxButtons.YesNo,
                System.Windows.Forms.MessageBoxIcon.Warning, System.Windows.Forms.MessageBoxDefaultButton.Button2);
            if (r != System.Windows.Forms.DialogResult.Yes) e.Veto();
        });

        private DateTime _closeAllOk;   // vừa đồng ý thoát / đóng hết: không hỏi lại từng file

        private void OnBeginQuit(object sender, BeginQuitEventArgs e) => Quiet("begin quit", () => { if (!CloseAllOk("thoát AutoCAD")) e.IsVetoed = true; });
        private void OnBeginCloseAll(object sender, BeginCloseAllEventArgs e) => Quiet("begin close all", () => { if (!CloseAllOk("đóng hết bản vẽ")) e.IsVetoed = true; });
        private void OnQuitAborted(object sender, EventArgs e) => _closeAllOk = default(DateTime);

        /// <summary>Thoát AutoCAD / CLOSEALL khi còn file đang làm: hỏi một lần cho mọi file.</summary>
        private bool CloseAllOk(string what)
        {
            if (DateTime.UtcNow < _closeAllOk) return true;
            var busy = All.Where(c => c.Home != null && c.CloseWarning != null).Select(c => $"• {NameOf(c.Home)}: {c.CloseWarning}").ToList();
            if (busy.Count == 0) return true;
            var r = System.Windows.Forms.MessageBox.Show(string.Join("\n", busy) + $"\n\nDừng lại và {what}?", "ClaudeCAD", System.Windows.Forms.MessageBoxButtons.YesNo,
                System.Windows.Forms.MessageBoxIcon.Warning, System.Windows.Forms.MessageBoxDefaultButton.Button2);
            if (r != System.Windows.Forms.DialogResult.Yes) return false;
            _closeAllOk = DateTime.UtcNow.AddMinutes(2);   // đủ để trả lời các câu hỏi lưu file của AutoCAD
            return true;
        }

        public static string NameOf(Document d)
        {
            try { return d == null ? "" : Path.GetFileName(d.Name); } catch { return ""; }
        }

        /// <summary>Đưa bản vẽ của bộ điều khiển này ra trước rồi làm tiếp.</summary>
        public void BringToFront(ChatController c, Action then = null) => MainThread.Post(() => Quiet("bring to front", () =>
        {
            var doc = c.Home;
            if (doc == null || doc.IsDisposed) return;
            if (AcApp.DocumentManager.MdiActiveDocument != doc) AcApp.DocumentManager.MdiActiveDocument = doc;
            if (then != null) MainThread.Post(then);
        }));

        /// <summary>Mọi luồng của mọi bản vẽ đang có khung chat.</summary>
        public List<(ChatController owner, ChatTranscript tab)> AllTabs() => All.SelectMany(c => c.OpenTabs.Select(t => (c, t))).ToList();

        /// <summary>Tin nhắc tên một bản vẽ đang mở mà chưa có khung chat: nạp đoạn chat của nó để nhận được tin.</summary>
        public void LoadNamed(string text)
        {
            if (!PerFile || string.IsNullOrEmpty(text)) return;
            string t = TextMatch.Fold(text);
            foreach (Document d in AcApp.DocumentManager)
            {
                string name = TextMatch.Fold(Path.GetFileNameWithoutExtension(NameOf(d)));
                if (name.Length < 2 || !t.Contains(name) || _byDoc.ContainsKey(d) || All.Any(c => c.ShowsVersion(d))) continue;
                Quiet("load named drawing", () => For(d).Start(assistant: false));
            }
        }

        public (ChatController owner, ChatTranscript tab) FindTab(string id) => AllTabs().FirstOrDefault(x => x.tab.TabId == id);

        public bool IsOpenKey(string key) => All.Any(c => c.OwnsKey(key));

        // ------------------------------------------------------------------ chỗ chạy

        public int Running(ChatController except = null) => All.Count(c => c != except && c.HoldsSlot);

        public bool CanStart(ChatController c) => !PerFile
            || FileSlots.CanStart(Running(c), All.Where(x => x != c && x.WantsTurn).Select(x => x.WaitingSince.Value), c.WaitingSince ?? DateTime.UtcNow);

        /// <summary>Một file vừa hết lượt: nhường chỗ cho file chờ lâu nhất.</summary>
        public void TurnEnded(ChatController c)
        {
            if (!PerFile) return;
            foreach (var x in All.Where(x => x != c && x.WaitingSince.HasValue).OrderBy(x => x.WaitingSince.Value)) x.WakeQueue();
            StateChanged();
        }

        // ------------------------------------------------------------------ báo cho người dùng

        private bool _refreshPosted;

        /// <summary>Trạng thái của một file đổi (chạy, xong, chờ): cập nhật dải các file khác. Luồng nào gọi cũng được.</summary>
        public void StateChanged()
        {
            if (!PerFile || _refreshPosted) return;
            _refreshPosted = true;
            MainThread.Post(() => { _refreshPosted = false; Quiet("files strip", RefreshFiles); });
        }

        private void RefreshFiles()
        {
            if (!PerFile || _front == null) return;
            var all = All.ToList();
            foreach (var c in all)
            {
                c.Control.PopupFile = all.Count > 1 && c.Home != null ? NameOf(c.Home) : null;
                if (c.Home != null && !c.Home.IsDisposed) FileTabMark.Set(c.Home, c.FileState.mark);
            }
            _front.Control.SetFiles(all.Where(c => c != _front && c.Home != null).Select(c =>
            {
                var state = c.FileState;
                return state.mark == null ? null : new FileChip { Name = NameOf(c.Home), Mark = state.mark, Text = state.text, Urgent = state.urgent, Open = () => BringToFront(c) };
            }).Where(x => x != null).ToList(), Board);
        }

        /// <summary>Bảng mọi file và luồng đang có việc, file đứng trước ở trên cùng.</summary>
        private List<FileBoard> Board() => All.Where(c => c.Home != null).OrderBy(c => c == _front ? 0 : 1).Select(c => new FileBoard
        {
            Name = NameOf(c.Home) + (c == _front ? " (đang mở)" : ""),
            Usage = c.UsageText,
            Rows = c.Work().Select(w => (w.text, w.urgent, (Action)(() => BringToFront(c, () => c.OpenTabFromBoard(w.tab))))).ToList(),
        }).Where(f => f.Rows.Count > 0).ToList();

        /// <summary>File này đứng thứ mấy trong các file đang chờ chỗ chạy.</summary>
        public int Place(ChatController c) => 1 + All.Count(x => x != c && x.WantsTurn && x.WaitingSince < c.WaitingSince);

        private readonly Dictionary<ChatController, (StatusTray.State state, string detail)> _tray = new Dictionary<ChatController, (StatusTray.State, string)>();
        private readonly object _trayGate = new object();

        /// <summary>Icon thanh trạng thái gộp mọi file: có file cần người dùng thì báo file đó, không thì có file nào chạy thì báo đang chạy.</summary>
        public void Tray(ChatController c, StatusTray.State state, string detail = null)
        {
            if (!PerFile) { StatusTray.Set(state, detail); return; }
            (StatusTray.State state, string detail) shown;
            lock (_trayGate)
            {
                _tray[c] = (state, detail);
                var ask = _tray.FirstOrDefault(x => x.Value.state == StatusTray.State.Attention);
                var run = _tray.FirstOrDefault(x => x.Value.state == StatusTray.State.Busy);
                shown = ask.Key != null ? (StatusTray.State.Attention, (ask.Key.Home != null ? NameOf(ask.Key.Home) + ": " : "") + ask.Value.detail)
                    : run.Key != null ? run.Value
                    : _front != null && _tray.TryGetValue(_front, out var f) ? f : (state, detail);
            }
            StatusTray.Set(shown.state, shown.detail);
        }

        // ------------------------------------------------------------------ dùng chung

        /// <summary>Cài đặt vừa đổi ở một khung chat: các khung khác dùng theo.</summary>
        public void SettingsChanged(ChatController from) { foreach (var c in All) if (c != from) c.AdoptSettings(); }

        public void ProjectChanged(ChatController from, string projectId, string what)
        {
            if (projectId == null) return;
            foreach (var c in All) if (c != from) c.OnProjectChanged(projectId, what, NameOf(from.Home));
        }

        public void DrawingSaved(ChatController from, string file) { foreach (var c in All) if (c != from) Quiet("xref saved", () => c.OnDrawingSaved(file)); }

        /// <summary>Quyền dùng máy này vừa đổi (chủ plugin duyệt / khóa, hết hạn).</summary>
        public void AccessChanged(ChatController from) { foreach (var c in All) if (c != from) c.AdoptAccess(); }

        /// <summary>Đăng nhập / API key đổi: trợ lý của các file khác khởi động lại, file đang chạy thì khi hết lượt.</summary>
        public void RestartOthers(ChatController from) { foreach (var c in All) if (c != from) c.RestartWhenIdle(); }

        /// <summary>File không mở ra trước, không có việc: tắt trợ lý cho nhẹ máy; mở lại thì tự chạy, vẫn nhớ hội thoại.</summary>
        private void SleepIdle() { foreach (var c in All) if (c != _front) c.SleepIfIdle(SleepAfter); }

        public void Forget(ChatController c) { lock (_trayGate) _tray.Remove(c); }

        public void Dispose()
        {
            Closing = true;
            if (PerFile)
            {
                var dm = AcApp.DocumentManager;
                try { dm.DocumentToBeDestroyed -= OnToBeDestroyed; dm.DocumentActivated -= OnActivated; AcApp.BeginQuit -= OnBeginQuit; AcApp.BeginCloseAll -= OnBeginCloseAll; AcApp.QuitAborted -= OnQuitAborted; } catch (Exception) { }
            }
            _sleep?.Dispose();
            foreach (var c in All) Quiet("dispose", c.Dispose);
            _byDoc.Clear();
            _none = _front = null;
            ChatController.DisposeShared();
        }
    }
}
