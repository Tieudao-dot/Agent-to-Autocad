using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.Sidecar;
using ClaudeCAD.Plugin.UI;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: nhiều đoạn chat (tab) trên một bản vẽ (FB-17, docs/spec-tab-luong-chat.md, đợt 1).
    public sealed partial class ChatController
    {
        /// <summary>Tab có lượt vừa vẽ, đang nằm trên cùng ngăn xếp hoàn tác: quay lại tab đó thì nút hoàn tác còn dùng được.</summary>
        private ChatTranscript _undoHeld;
        /// <summary>Tab người dùng chọn "Dừng lượt và xóa": xóa khi lượt đã dừng hẳn.</summary>
        private ChatTranscript _closeAfterTurn;

        private void InitTabs(ChatControl ui)
        {
            ui.TabChosen += id => Guard("chat tab", () => ChooseTab(id));
            ui.TabRenamed += (id, name) => Guard("rename tab", () => RenameTab(id, name));
            ui.TabCloseRequested += id => Guard("close tab", () => AskCloseTab(id));
        }

        private ChatTranscript TabOf(string id) => _transcript?.Tabs.FirstOrDefault(x => x.TabId == id);

        private void ShowTabs()
        {
            var t = _transcript;
            if (t == null) return;
            Ui.SetTabs(t.Tabs.Select(x => new ChatTab(x.TabId, x.Title, x.FirstRequest, x == View, x != t && !string.IsNullOrEmpty(x.Waiting), x.Topic, x == t, _waiting.Has(x.TabId))).ToList());
        }

        /// <summary>Đang có việc gắn với đoạn chat đang mở: chưa rời được (chưa hỗ trợ chạy nhiều đoạn cùng lúc).</summary>
        private bool TabHeld(string what)
        {
            string why = _busy || _macroRunning ? "CAD đang làm ở đoạn chat này. Chờ xong hoặc bấm ■ Dừng"
                : _compacting ? "Đang nén đoạn chat này. Chờ nén xong"
                : _afterUndo != null ? "Đang hoàn tác lượt trước. Chờ vài giây" : null;
            if (why == null) return false;
            Ui.ShowToast(why + " rồi " + what + ".", ChatControl.ToastKind.Info);
            return true;
        }

        /// <summary>＋ / ⊞: thêm một tab trống, các tab cũ giữ nguyên.</summary>
        private void NewChat()
        {
            if (_sidecar.State == SidecarState.Failed && Activation.IsAllowed) _sidecar.Restart();
            var t = _transcript;
            bool behind = Parallel && EngineHeld;   // CAD đang làm: tab mới mở ra xem, tin gõ ở đó xếp hàng
            if (t == null || (!behind && TabHeld("mở đoạn chat mới"))) return;
            if (View.Entries.Count == 0 && !_waiting.Has(View.TabId)) { Ui.ShowToast("Đoạn chat này đang trống, cậu gõ luôn ở đây.", ChatControl.ToastKind.Info); Ui.FocusInput(); return; }
            if (t.Tabs.Count >= ChatTranscript.MaxTabs) { Ui.ShowToast($"Mỗi bản vẽ có tối đa {ChatTranscript.MaxTabs} đoạn chat. Đóng bớt một đoạn rồi mở mới.", ChatControl.ToastKind.Warning, 6); return; }
            if (behind) { SwitchView(View.NewTab()); Ui.FocusInput(); return; }
            MigrateLegacyFolder(); // tab mới kế thừa dự án, không kế thừa thư mục kiểu cũ
            OpenTab(t.NewTab());
        }

        private void ChooseTab(string id)
        {
            var x = TabOf(id);
            if (x == null || x == View) return;
            if (_peek != null || (Parallel && EngineHeld))
            {
                SwitchView(x);
                Ui.FocusInput();
                Drain();   // tab đang làm vừa rảnh thì tab này thành tab đang làm
                return;
            }
            if (TabHeld("chuyển đoạn chat")) return;
            OpenTab(x);
        }

        /// <summary>Đưa một tab của cùng bản vẽ lên. Phần thuộc bản vẽ (đối tượng đang chọn, ghi chú, Chỉ xem, phiên bản) giữ nguyên.</summary>
        /// <param name="byQueue">plugin tự đổi tab đang làm để chạy hàng chờ: giữ tab đang xem, không cướp bàn phím.</param>
        private void OpenTab(ChatTranscript to, bool byQueue = false)
        {
            var from = _transcript;
            if (from == null || to == from) return;
            var view = byQueue ? View : to;
            _peek = view == to ? null : view;
            KeepWaiting();
            if (Parallel) { StashTab(from); RestoreTab(to); }
            if (_undoAvailable) _undoHeld = from;
            if (CancelAutoRetry()) Ui.ShowToast("Đã hủy tự gửi lại vì cậu chuyển sang đoạn chat khác.", ChatControl.ToastKind.Info, 6);
            _lastPayload = null;
            _lastUserEntry = null;
            _activationCardShown = false;
            _editing = false;   // đang sửa tin của tab kia: không được hoàn tác từ tab này
            lock (_gate) _agreedNext = _agreedToolNext = null;
            _chatGen++;
            _pendingConfirm = null;
            _pendingPlan = null;
            to.TakeDrawingState(from);
            _transcript = to;
            SaveTranscript();
            _undoAvailable = _undoHeld == to && _undos.Turns > 0;   // lệnh tay chen vào thì sổ đã trống
            Ui.LoadTranscript(to, _undoAvailable, Parallel, UndoLost(to));
            if (Parallel) Ui.SetDoneUndo(_undoHeld != null && _undos.Turns > 0);
            Ui.SetChatImageCount(to.ImageTotal);
            OnChatShown();
            Ui.ClearSuggestions();
            if (_skillStore != null) RefreshSkills();
            MigrateLegacyFolder();
            ShowWorkFolder();
            SendSwitchSession();
            if (!Ui.HasAsk(to.TabId)) RemindWaiting();
            ShowView();
            if (!byQueue) Ui.FocusInput();
        }

        private void RenameTab(string id, string name)
        {
            var x = TabOf(id);
            if (x == null) return;
            x.TabName = ChatTranscript.CleanName(name);   // để trống = quay về tên tự động
            ShowTabs();
            SaveTranscript();
        }

        /// <summary>
        /// Nhờ CAD tóm tắt tin đầu thành tên tab (FB-25), ngoài đoạn chat. Không được thì giữ tên tạm, thử lại ở hai tin kế; không báo gì.
        /// </summary>
        private void NameTab()
        {
            var x = _transcript;
            string first = x?.FirstRequest;
            if (first == null || x.NamedByCad || !string.IsNullOrEmpty(x.TabName) || x.Entries.Count(e => e.Role == "user") > 3) return;
            Task.Run(async () =>
            {
                string name = null;
                try
                {
                    var r = await AskAsync("title", first.Length > 500 ? first.Substring(0, 500) : first, null, CancellationToken.None).ConfigureAwait(false);
                    name = ChatTranscript.CadName(r.TryGetValue("items", out var it) && it is List<object> l ? l.OfType<string>().FirstOrDefault() : null);
                }
                catch (Exception ex) { Logger.Info("tab name: " + ex.Message); }
                if (name == null) return;
                MainThread.Post(() => Guard("tab name", () =>
                {
                    x.AutoName = name;
                    x.NamedByCad = true;
                    if (_transcript == null || !_transcript.Tabs.Contains(x)) return;   // đã sang bản vẽ khác, hoặc tab đã đóng
                    ShowTabs();
                    SaveTranscript();
                }));
            });
        }

        private void AskCloseTab(string id)
        {
            var x = TabOf(id);
            if (x == null) return;
            bool active = x == _transcript, running = active && _busy, queued = _waiting.Has(id) || (active && _queued != null);
            if (active && !running && TabHeld("đóng")) return;
            if (x.Entries.Count == 0 && !running && !queued) { RemoveTab(x); return; }
            Ui.AskCloseTab(x.Title, x.Entries.Count(e => e.Role == "user"), running, () => Guard("close tab", () =>
            {
                if (TabOf(id) != x) { Ui.ShowToast("Đoạn chat đó thuộc bản vẽ khác, chưa xóa gì. Quay lại bản vẽ đó rồi đóng.", ChatControl.ToastKind.Info, 6); return; }
                if (x == _transcript && _busy) { Cancel(); _closeAfterTurn = x; return; }
                if (x == _transcript && TabHeld("đóng")) return;
                RemoveTab(x);
            }), queued);
        }

        private void CloseStoppedTab()
        {
            var x = _closeAfterTurn;
            _closeAfterTurn = null;
            if (x != null) MainThread.Post(() => Guard("close tab", () => { if (x == _transcript && !TabHeld("đóng")) RemoveTab(x); }));
        }

        private void RemoveTab(ChatTranscript x)
        {
            var tabs = _transcript.Tabs;
            if (x == _transcript)
            {
                if (tabs.Count == 1 && x.Entries.Count == 0) return;   // tab trống duy nhất: không có gì để đóng
                MigrateLegacyFolder();
                OpenTab(_peek ?? x.Neighbour() ?? x.NewTab());
            }
            else if (x == _peek) SwitchView(_transcript);
            tabs.Remove(x);
            ForgetTab(x);
            if (_undoHeld == x) _undoHeld = null;
            SaveTranscript();
            WaitingChanged();
        }

        private void MarkOtherTabsStale()
        {
            if (_transcript == null) return;
            foreach (var x in _transcript.Tabs) if (x != _transcript && x.Entries.Count > 0) x.Stale = true;
        }

        /// <summary>Rời đoạn chat khi CAD đang chờ trả lời: thẻ và popup mất theo màn hình nên nhớ lại câu hỏi.</summary>
        private void KeepWaiting()
        {
            var q = Ui.WaitingQuestion;
            if (_transcript != null && q != null) _transcript.Waiting = q.Length > 500 ? q.Substring(0, 500) + "…" : q;
        }

        private void RemindWaiting()
        {
            if (!string.IsNullOrEmpty(_transcript?.Waiting)) Ui.AddNote("⏸ CAD đang chờ cậu trả lời: " + _transcript.Waiting + "\nGõ câu trả lời vào ô nhập, hoặc nhắn CAD hỏi lại.");
        }
    }
}
