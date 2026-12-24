using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.UI;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: trạng thái đoạn chat đi theo bản vẽ khi Save / Save As / dời file (FB-12, kế hoạch mục 22).
    public sealed partial class ChatController
    {
        /// <summary>Khóa đang dùng của từng bản vẽ mở: khác khóa hiện tại nghĩa là bản vẽ vừa được lưu sang tên khác.</summary>
        private readonly Dictionary<Document, string> _docKeys = new Dictionary<Document, string>();
        /// <summary>File .dwg vừa ghi xong của một bản vẽ chưa có tên (lưu ngay lúc đóng: doc.Name có thể chưa kịp đổi).</summary>
        private readonly Dictionary<Document, string> _firstSave = new Dictionary<Document, string>();
        private readonly Dictionary<Database, Document> _saveWatched = new Dictionary<Database, Document>();

        [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
        private static extern int WNetGetConnection(string localName, StringBuilder remoteName, ref int length);

        /// <summary>Ổ ánh xạ → \\server\share; ổ thường → null.</summary>
        private static string ShareOf(string drive)
        {
            int n = 1024;
            var sb = new StringBuilder(n);
            int rc = WNetGetConnection(drive.ToUpperInvariant(), sb, ref n);
            return rc == 0 || rc == 1201 ? sb.ToString() : null;   // 1201: ổ đã ánh xạ nhưng đang mất kết nối
        }

        private void InitDrawingKeys()
        {
            ChatKeys.DriveToShare = ShareOf;
            _store.SaveState += why => Ui.Enqueue(() =>
            {
                if (why != null) Ui.AddNote("⚠ Không ghi được lịch sử chat: " + why + ". Đoạn chat vẫn dùng được, nhưng có thể mất khi đóng AutoCAD.", true);
                else Ui.AddNote("✓ Đã ghi lại được lịch sử chat.");
            });
        }

        private void WatchKey(Document d)
        {
            _docKeys[d] = KeyFor(d);
            var db = d.Database;
            if (db == null || _saveWatched.ContainsKey(db)) return;
            _saveWatched[db] = d;
            db.SaveComplete += OnSaveComplete;
        }

        private void UnwatchKey(Document d)
        {
            _docKeys.Remove(d);
            _firstSave.Remove(d);
            foreach (var db in _saveWatched.Where(x => x.Value == d).Select(x => x.Key).ToList())
            {
                _saveWatched.Remove(db);
                try { db.SaveComplete -= OnSaveComplete; } catch (Exception) { }
            }
        }

        private void OnSaveComplete(object sender, DatabaseIOEventArgs e) => Quiet("drawing saved", () =>
        {
            if (!(sender is Database db) || !_saveWatched.TryGetValue(db, out var doc)) return;
            string file = e.FileName;
            // tự lưu của AutoCAD ghi ra .sv$: không phải tên mới
            if (!doc.IsNamedDrawing && !string.IsNullOrEmpty(file) && file.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase)) _firstSave[doc] = file;
            if (_hub.PerFile && !string.IsNullOrEmpty(file) && file.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase)) Ui.Enqueue(() => _hub.DrawingSaved(this, file));
            Ui.Enqueue(() => Quiet("drawing key", () => { if (!doc.IsDisposed) FollowDrawing(doc, false); }));   // sau khi AutoCAD đổi xong doc.Name
        });

        /// <summary>Bản vẽ đã mang tên khác: chuyển (lưu lần đầu) hoặc chép (Save As) trạng thái đoạn chat sang tên mới.</summary>
        private void FollowDrawing(Document doc, bool closing)
        {
            if (doc == null || IsVersionDoc(doc) || !_docKeys.TryGetValue(doc, out var old)) return;
            string now = KeyFor(doc), path = DrawingPathOf(doc), name = SafeDocName(doc);
            if (!ChatKeys.IsFile(now) && closing && _firstSave.TryGetValue(doc, out var saved) && File.Exists(saved))
            {
                now = ChatTranscript.KeyFor(saved); path = saved; name = Path.GetFileName(saved);
            }
            if (now == old || !ChatKeys.IsFile(now)) return;
            _docKeys[doc] = now;
            bool first = !ChatKeys.IsFile(old);
            bool live = doc == _transcriptDoc && _transcript != null && _transcript.DrawingKey == old;
            var t = _store.Rekey(live ? _transcript : null, old, now, name, path, first, out var aside);
            Logger.Info($"chat follows the drawing: {(first ? "first save" : "save as")} → {name}" + (aside != null ? " (older chat of that file set aside)" : ""));
            if (!first) Quiet("snapshot copy", () => DrawingHistory.CopySnapshot(old, now));
            if (!live || closing) return;
            if (t != null && !ReferenceEquals(t, _transcript))
            {
                // bản đang mở chưa chat gì, file đích đã có lịch sử: hiện lịch sử đó
                _transcript = null;
                LoadTranscriptFor(doc);
                return;
            }
            RefreshVersions();
            UpdateNotesIndicator();
            if (_transcript.Tabs.Any(t2 => t2.Entries.Any(x => x.Role == "user")))
                Ui.ShowToast(first ? $"Lịch sử chat đã theo sang {name}." : $"Đã chép lịch sử chat sang {name}; bản cũ vẫn giữ lịch sử của nó.", ChatControl.ToastKind.Success);
            if (aside != null)
                Ui.AddNote($"{name} trước đây đã có lịch sử chat riêng. Đoạn chat hiện tại được giữ; muốn xem lại lịch sử kia thì gõ lệnh CLAUDECHATHISTORY.");
        }

        /// <summary>Trạng thái của bản vẽ; đọc cả khóa kiểu cũ (mở qua ổ Z: trước FB-12) và đổi sang khóa mới.</summary>
        private ChatTranscript LoadChat(Document doc)
        {
            string key = KeyFor(doc), path = DrawingPathOf(doc), name = SafeDocName(doc);
            if (path != null)
            {
                string legacy = ChatKeys.Legacy(path);
                if (legacy != key && _store.Peek(key) == null && _store.Peek(legacy) != null)
                {
                    _store.Rekey(null, legacy, key, name, path, true, out _);
                    Quiet("snapshot copy", () => DrawingHistory.CopySnapshot(legacy, key));
                    Quiet("versions move", () => DrawingHistory.MoveVersions(legacy, key));
                }
            }
            var t = _store.Load(key, name);
            t.DrawingPath = path;
            if (doc != null) _docKeys[doc] = key;
            return t;
        }

        // ================================================================= tìm lại lịch sử

        private bool IsOpenKey(string key) => _hub.IsOpenKey(key);

        /// <summary>
        /// Bản vẽ chưa có lịch sử: có file cùng tên ở chỗ khác (bị dời, mở từ Zalo / email) hoặc có đoạn chat của bản chưa lưu thì HỎI,
        /// không tự gắn (hai dự án có thể cùng có "mat-bang.dwg").
        /// </summary>
        private void OfferOldChats(Document doc)
        {
            var t = _transcript;
            if (doc == null || t == null || t.HistoryAsked || t.Entries.Count > 0 || t.Tabs.Count > 1 || !ChatKeys.IsFile(t.DrawingKey)) return;
            int gen = _chatGen;
            string key = t.DrawingKey, name = t.DrawingName;
            DateTime.TryParse(_settings.OrphansSeen, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out var seen);
            Task.Run(() =>
            {
                var same = _store.Find((k, n) => k != key && !k.StartsWith(ChatKeys.UnsavedPrefix, StringComparison.Ordinal) && string.Equals(n, name, StringComparison.OrdinalIgnoreCase), 4);
                var lost = same.Count > 0 ? new List<ChatFound>() : _store.Find((k, n) => k.StartsWith(ChatKeys.UnsavedPrefix, StringComparison.Ordinal), 6).Where(x => x.Last > seen).ToList();
                if (same.Count + lost.Count == 0) return;
                Ui.Enqueue(() => Quiet("offer old chats", () =>
                {
                    if (gen != _chatGen || t != _transcript || t.Entries.Count > 0) return;
                    lost.RemoveAll(x => IsOpenKey(x.Key));
                    if (same.Count > 0) Ui.AddOldChatsCard($"Bản vẽ này chưa có lịch sử chat, nhưng có đoạn chat của {name} ở chỗ khác. Dùng lại?", same, "Bỏ qua");
                    else if (lost.Count > 0) Ui.AddOldChatsCard("Có đoạn chat của bản vẽ chưa lưu lần nào. Nếu là của bản vẽ này thì chọn để dùng lại:", lost, "Không phải của bản vẽ này");
                }));
            });
        }

        /// <summary>CLAUDECHATHISTORY: mọi đoạn chat không còn gắn với bản vẽ nào đang mở mà có thể cần tìm lại.</summary>
        public void ShowOldChats()
        {
            ShowPalette();
            var t = _transcript;
            string name = t?.DrawingName ?? "", key = t?.DrawingKey;
            Task.Run(() =>
            {
                var list = _store.Find((k, n) => k != key && (!ChatKeys.IsFile(k) || string.Equals(n, name, StringComparison.OrdinalIgnoreCase)), 20);
                Ui.Enqueue(() => Quiet("old chats", () =>
                {
                    list.RemoveAll(x => IsOpenKey(x.Key));
                    if (list.Count == 0) Ui.AddNote("Không có đoạn chat nào để tìm lại (của bản vẽ chưa lưu, của file cùng tên ở chỗ khác, hoặc bị lưu đè).");
                    else Ui.AddOldChatsCard("Các đoạn chat có thể tìm lại. Chọn để gắn vào bản vẽ đang mở:", list, "Đóng");
                }));
            });
        }

        private void SkipOldChats(bool lost)
        {
            if (lost) { _settings.OrphansSeen = DateTime.Now.ToString("o", System.Globalization.CultureInfo.InvariantCulture); _settings.Save(); }
            if (_transcript == null || _transcript.Entries.Count > 0) return;
            _transcript.HistoryAsked = true;
            SaveTranscript();
        }

        /// <summary>Dùng một đoạn chat cũ cho bản vẽ đang mở. true = đã gắn.</summary>
        private bool UseOldChat(string key)
        {
            var doc = _transcriptDoc;
            if (_busy || _compacting) { Ui.ShowToast("CAD đang làm, chờ xong lượt rồi chọn.", ChatControl.ToastKind.Info); return false; }
            if (doc == null || _transcript == null) return false;
            var old = _store.Peek(key);
            if (old == null) { Ui.ShowToast("Đoạn chat này không còn trên máy.", ChatControl.ToastKind.Warning); return false; }
            // file cũ còn nằm đó thì nó giữ lịch sử của nó; đã dời / chưa từng lưu / bị lưu đè thì chuyển hẳn
            bool oldFileStays = ChatKeys.IsFile(key) && File.Exists(old.DrawingPath ?? key);
            string now = _transcript.DrawingKey, name = _transcript.DrawingName, path = _transcript.DrawingPath;
            SaveTranscript();   // đoạn chat đang mở (nếu đã có tin) được cất riêng trong Rekey, không mất
            var t = _store.Rekey(null, key, now, name, path, !oldFileStays, out var aside);
            if (t == null || t.DrawingKey != now) { Ui.ShowToast("Chưa gắn được đoạn chat này.", ChatControl.ToastKind.Warning); return false; }
            if (ChatKeys.IsFile(key))
            {
                Quiet("snapshot copy", () => DrawingHistory.CopySnapshot(key, now));
                if (!oldFileStays) Quiet("versions move", () => DrawingHistory.MoveVersions(key, now));
            }
            _transcript = null;   // LoadTranscriptFor lưu đoạn chat đang mở trước: không được ghi bản trống lên bản vừa gắn
            LoadTranscriptFor(doc);
            Ui.ShowToast("Đã dùng lại đoạn chat cũ." + (aside != null ? " Đoạn chat vừa rồi vẫn tìm lại được bằng lệnh CLAUDECHATHISTORY." : ""), ChatControl.ToastKind.Success, 6);
            return true;
        }
    }
}
