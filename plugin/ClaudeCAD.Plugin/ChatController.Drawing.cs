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
    // ChatController, part: drawing interaction, look / read-only / notes, change summary, version history, export.
    public sealed partial class ChatController
    {
        // ================================================================= drawing interaction (3, 4, 5)

        private void Zoom(List<string> handles)
        {
            if (handles == null || handles.Count == 0) return;
            if (!InFront) { _hub.BringToFront(this, () => Zoom(handles)); return; }   // popup của file nằm sau
            MainThread.Post(() =>
            {
                int n = Interaction.ZoomAndHighlight(handles.Where(h => !_places.ContainsKey(h)).Select(NestedShapes.Top), 4, handles.Where(_places.ContainsKey).Select(h => _places[h]).ToList());
                if (n == 0) Ui.SetToolStatus("Các đối tượng này không còn trong bản vẽ đang mở.");
            });
        }

        private void UndoTurn()
        {
            // nút ở popup làm xong còn dùng được khi đã sang tab khác, miễn lượt đó vẫn là thay đổi cuối của bản vẽ
            var held = _undoAvailable ? _transcript : _undos.Turns > 0 ? _undoHeld : null;
            if (_busy || held == null) return;
            if (!InFront) { _hub.BringToFront(this, () => Guard("undo", UndoTurn)); return; }
            _undoAvailable = false;
            _undoHeld = null;
            Ui.SetUndoAvailable(false);
            MainThread.Post(() =>
            {
                int steps = _undos.StepsFor(1);
                var refused = Interaction.UndoOnce(steps);
                if (refused == null) _undosRunning = steps;
                if (refused == null) Ui.AddNote("Đã hoàn tác lượt vừa rồi (một lệnh U).");
                else
                {
                    if (held == _transcript) { _undoAvailable = true; Ui.SetUndoAvailable(true); }
                    else { _undoHeld = held; Ui.SetDoneUndo(true); }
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
                _undos.Undone();
                if (--_undosRunning > 0) return;   // lượt có đánh dấu vi phạm: còn một lệnh U nữa
                _undosRunning = 0;
                var p = System.Threading.Interlocked.Exchange(ref _afterUndo, null);
                if (p != null) { Send(p, true); return; }
            }
            if (_busy)
            {
                // a command run while Claude works lands inside the turn's undo group
                _foreignChangeDuringTurn = true;
                return;
            }
            if (!name.Equals("U", StringComparison.OrdinalIgnoreCase)) _undos.Reset(); // a manual command is on top of the stack now
            RulesAfterCommand(name);
            DropUndo(); // any other command (or the user's own U) makes "Hoàn tác lượt này" unsafe
        }

        // ================================================================= v0.6: look at the drawing, read-only, notes

        /// <summary>"Chụp": the current view as an image attachment of the next message.</summary>
        private void CaptureScreen()
        {
            var doc = ActiveDoc;
            if (doc == null) { Ui.SetToolStatus("Không có bản vẽ nào đang mở."); return; }
            try
            {
                var r = Capture.Render(doc, null, null, 1280, null);
                Ui.AddImagePng(r.Png);
            }
            catch (Exception ex)
            {
                Logger.Error("capture failed", ex);
                Ui.AddNote("Không chụp được bản vẽ: " + ErrorText.Reason(ex), true);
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
                ? $"🔒 Đã bật Chỉ xem cho {name}: CAD chỉ đọc, đo, hỏi đáp — mọi lệnh sửa bản vẽ đều bị chặn."
                : $"🔓 Đã tắt Chỉ xem: CAD được sửa {name}.");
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
                    Ui.AddErrorCard($"Không ghi được ghi chú dự án cạnh bản vẽ ({ProjectNotes.FolderFile(path)}): {ErrorText.Reason(ex)}. Ghi chú riêng bản vẽ vẫn được lưu.", false);
                }
            }
            if (_transcript != null)
            {
                _transcript.Notes = ProjectNotes.Clip(drawingText);
                SaveTranscript();
            }
            UpdateNotesIndicator();
            Ui.ShowToast("Đã lưu ghi chú — CAD nhận kèm từ tin nhắn tiếp theo.", ChatControl.ToastKind.Success);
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
                Ui.AddErrorCard("Không mở được phiên bản: " + ErrorText.Reason(ex), false);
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
            var chat = View;   // đoạn đang xem
            if (chat == null || chat.Entries.Count == 0) { Ui.SetToolStatus("Chưa có gì để xuất."); return; }
            var name = Path.GetFileNameWithoutExtension(string.IsNullOrEmpty(chat.DrawingName) ? "ClaudeCAD" : chat.DrawingName);
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Xuất cuộc chat",
                FileName = name + "-chat.md",
                Filter = "Markdown (*.md)|*.md|Văn bản (*.txt)|*.txt",
                InitialDirectory = SafeDir(_transcriptDoc),
            };
            if (dlg.ShowDialog() != true) return;
            File.WriteAllText(dlg.FileName, chat.ToMarkdown(), new UTF8Encoding(false));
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
    }
}
