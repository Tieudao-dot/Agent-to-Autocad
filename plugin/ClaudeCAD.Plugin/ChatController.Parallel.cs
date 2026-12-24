using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.Sidecar;
using ClaudeCAD.Plugin.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: hàng chờ giữa các tab của một bản vẽ (docs/spec-lam-viec-song-song.md, đợt 1).
    // _transcript luôn là tab đang làm (gắn với lượt và phiên AI); _peek là tab người dùng đang xem khi khác tab đó. Lúc rảnh hai tab là một.
    public sealed partial class ChatController
    {
        /// <summary>Việc đang chờ của một tab: một tin, hoặc câu trả lời vừa bấm trên popup.</summary>
        private sealed class WaitingItem
        {
            public ComposedMessage Message;
            public Action Run, Drop;
            /// <summary>Chữ hiện ở dòng đang chờ khi không phải tin (trống = câu trả lời popup).</summary>
            public string Text;
        }

        /// <summary>Việc dở của một tab, giữ lại khi tab khác chạy xen vào.</summary>
        private sealed class TabState
        {
            public RuleFix Proposed;
            public bool Discuss;
            public AutoDecisions Decisions;
            public bool DecisionsKept, DecisionsShown;
        }

        private static readonly TimeSpan FinishTimeout = TimeSpan.FromSeconds(60);
        private const string UndoLostText = "Không hoàn tác được: luồng khác đã sửa bản vẽ sau lượt này. Hoàn tác lượt mới nhất trước, hoặc dùng lệnh U của AutoCAD.";

        private readonly TabQueue<WaitingItem> _waiting = new TabQueue<WaitingItem>();
        private readonly Dictionary<ChatTranscript, TabState> _tabStates = new Dictionary<ChatTranscript, TabState>();
        /// <summary>Tin chưa gửi được của tab không đang xem: trả vào ô nhập khi mở tab đó.</summary>
        private readonly Dictionary<ChatTranscript, ComposedMessage> _returned = new Dictionary<ChatTranscript, ComposedMessage>();
        /// <summary>Tab có lượt vẽ cuối đã bị tab khác vẽ đè lên: nút hoàn tác tắt kèm lý do.</summary>
        private readonly HashSet<ChatTranscript> _undoLost = new HashSet<ChatTranscript>();
        private ChatTranscript _peek;
        private ChatTranscript _undoBefore;   // tab khác đang giữ nút hoàn tác lúc lượt này bắt đầu
        private long _queuedAt;               // thứ tự gửi của _queued
        private int _finishTurn = -1;         // lượt đang được kiểm sau khi vẽ, chưa báo xong
        private bool _queuePauseTold;

        private static bool Parallel => FolderGate.Enabled;
        private ChatTranscript View => _peek ?? _transcript;
        private bool Finishing => _finishTurn == _turnSeq;
        private bool EngineHeld => _busy || _macroRunning || _compacting || _afterUndo != null || _review != null || _posted > 0 || Finishing;
        private string UndoLost(ChatTranscript t) => _undoLost.Contains(t) ? UndoLostText : null;

        private void InitParallel(ChatControl ui)
        {
            ui.AnswerLater = (tab, run, drop) => Guard("answer later", () =>
            {
                if (TabOf(tab) == null) return;
                _waiting.Add(tab, new WaitingItem { Run = run, Drop = drop });
                WaitingChanged();
                Drain(true);
            });
            ui.SendNowRequested += () => Guard("send now", SendNow);
            ui.AskEnded += _ => _hub.StateChanged();
            ui.AskEnded += tab => MainThread.Post(() => Guard("ask ended", () =>
            {
                var x = TabOf(tab);
                if (x == null || Ui.HasAsk(tab)) return;
                x.Waiting = null;   // đã trả lời hoặc bỏ qua
                if (_waiting.Any) Drain();
            }));
        }

        // ------------------------------------------------------------------ xem tab khác lúc đang chạy

        private void SwitchView(ChatTranscript x)
        {
            if (x == View) return;
            _peek = x == _transcript ? null : x;
            ShowView();
        }

        private void ShowView()
        {
            if (_peek == null) Ui.EndPeek(); else Ui.ShowPeek(_peek, UndoLost(_peek));
            WaitingChanged();
            GiveBack();
        }

        /// <summary>Hết việc: tab đang xem thành tab đang làm như bình thường.</summary>
        private void Settle()
        {
            if (_peek == null || _autoRetryOn) return;   // đang chờ hết hạn mức để tự gửi lại: chưa rời tab đó
            if (!_transcript.Tabs.Contains(_peek)) { _peek = null; ShowView(); return; }
            OpenTab(_peek, true);
        }

        // ------------------------------------------------------------------ hàng chờ

        /// <summary>Tin cho tab khác tab đang làm: xếp hàng. false = tin của tab đang làm, gửi như thường.</summary>
        private bool RouteToTab(ComposedMessage m)
        {
            if (_transcript == null) return false;
            var x = m.TabId == null ? View : TabOf(m.TabId);
            if (x == null)
            {
                Ui.SetInputText(m.Text);
                Ui.ShowToast("Đoạn chat của tin này không còn mở. Tin nằm lại trong ô nhập, chưa gửi.", ChatControl.ToastKind.Info, 6);
                return true;
            }
            m.TabId = x.TabId;
            if (x == _transcript) return false;
            KeepSelection(m);
            var last = _waiting.Of(x.TabId).LastOrDefault();
            if (last?.Message != null && last.Message.From == null && m.From == null) MergeQueued(last.Message, m);
            else _waiting.Add(x.TabId, new WaitingItem { Message = m });
            WaitingChanged();
            Drain(true);
            return true;
        }

        /// <summary>Tab đang làm đã rảnh: chạy việc chờ kế tiếp theo thứ tự gửi; hết việc thì tab đang xem thành tab đang làm.</summary>
        /// <param name="byUser">người dùng vừa gửi: chạy cả khi lượt trước hết hạn mức.</param>
        private void Drain(bool byUser = false) => MainThread.Post(() => Guard("tab queue", () => DrainNow(byUser)));

        private void DrainNow(bool byUser)
        {
            if (_transcript == null || EngineHeld) return;
            if (_slotGranted) { _slotGranted = false; _hub.TurnEnded(this); }   // việc vừa rồi không mở lượt: nhả chỗ cho file khác
            if (!_waiting.Any) { _queuePauseTold = false; Settle(); return; }
            if (!_hub.PerFile && (_transcriptDoc == null || AcApp.DocumentManager.MdiActiveDocument != _transcriptDoc)) return;   // đang xem phiên bản cũ
            string pause = !_ipc.IsConnected || DateTime.UtcNow < _restartingUntil ? "chưa kết nối được với trợ lý"
                : !Activation.IsAllowed ? "máy chưa được phép dùng"
                : !byUser && _limitHitTurn == _turnSeq ? "hết hạn mức tài khoản" : null;
            if (pause != null)
            {
                if (!_ipc.IsConnected && Activation.IsAllowed) _sidecar.EnsureStarted();
                if (!_queuePauseTold || byUser) Ui.ShowToast($"Tin ở luồng đang chờ tạm dừng: {pause}. Tin vẫn giữ trong hàng.", ChatControl.ToastKind.Warning, 6);
                _queuePauseTold = true;
                return;
            }
            if (ViewingVersion) return;   // đang xem phiên bản cũ của bản vẽ này: về bản hiện tại thì chạy tiếp
            _queuePauseTold = false;
            if (!SlotFree) { WaitingChanged(); return; }   // đủ 3 file đang chạy: có chỗ thì ChatHub gọi lại
            if (_queued != null)
            {
                _waiting.Add(_transcript.TabId, new WaitingItem { Message = _queued }, _queuedAt);
                _queued = null;
            }
            // tin chuyển không được thay câu trả lời của người dùng: chờ luồng nhận hết câu hỏi
            if (!_waiting.TryNext(out var tab, out var item, HeldItem)) { Settle(); return; }
            var x = TabOf(tab);
            if (x == null) { Drain(byUser); return; }
            _slotGranted = true;
            if (x != _transcript) OpenTab(x, true);
            if (item.Message != null) SendComposed(item.Message);
            else { x.Waiting = null; item.Run(); }
            _waitingSince = null;
            WaitingChanged();
            Drain();   // việc vừa rồi không mở lượt nào (vd. "Giữ nguyên"): sang việc kế; đang chạy thì lệnh này không làm gì
        }

        private bool HeldItem(string tab, WaitingItem i) => i.Message?.From != null && Unanswered(tab);

        private bool Unanswered(string tab) => Ui.HasAsk(tab) || !string.IsNullOrEmpty(TabOf(tab)?.Waiting) || _waiting.Of(tab).Any(i => i.Run != null);

        /// <summary>Dòng "đang chờ" trên ô nhập và dấu trên thanh tab theo tab đang xem.</summary>
        private void WaitingChanged()
        {
            ShowTabs();
            _hub.StateChanged();
            var v = View;
            if (v == null) return;
            var lines = _waiting.Of(v.TabId).Select(i => i.Message == null ? i.Text ?? "câu trả lời của cậu" : (i.Message.From != null ? "✉ từ " + i.Message.From + ": " : "") + i.Message.Text).ToList();
            string full = _hub.PerFile && !EngineHeld && !SlotFree ? $"Đang chờ · đủ {FileSlots.Max} file đang chạy" : null;
            if (v == _transcript)
            {
                if (_queued != null) lines.Add(_queued.Text);
                Ui.SetQueued(lines.Count == 0 ? null : string.Join("\n", lines), full, CanSendNow);
                return;
            }
            var ahead = new List<ChatTranscript>();
            if (EngineHeld) ahead.Add(_transcript);
            ahead.AddRange(_waiting.Ahead(v.TabId).Select(TabOf).Where(x => x != null));
            Ui.SetQueued(lines.Count == 0 ? null : string.Join("\n", lines), full ?? TabQueueText.After(ahead.Select(x => x.Number)));
        }

        /// <summary>Nút "Bỏ" ở dòng đang chờ: bỏ việc chờ của tab đang xem; chữ quay lại ô nhập, câu hỏi hiện lại.</summary>
        private void DropWaiting()
        {
            var v = View;
            var gone = v == null ? new List<WaitingItem>() : _waiting.Remove(v.TabId);
            if (v == _transcript) ReturnQueuedToInput();
            foreach (var i in gone.Where(x => x.Message?.From != null))
                v.Entries.Add(new ChatEntry { Role = "note", Text = $"✉ Tin từ {i.Message.From} đã bỏ, không chạy:\n{i.Message.Text}" });
            gone.RemoveAll(x => x.Message?.From != null);
            var text = string.Join("\n", gone.Where(i => i.Message != null).Select(i => i.Message.Text).Where(s => !string.IsNullOrWhiteSpace(s)));
            if (text.Length > 0) Ui.SetInputText(text);
            var files = gone.Where(i => i.Message != null).SelectMany(i => i.Message.Files).Select(f => f.Path).ToList();
            if (files.Count > 0) Ui.AttachFiles(files);
            foreach (var i in gone) i.Drop?.Invoke();
            WaitingChanged();
        }

        /// <summary>Trả tin của tab đang xem (chưa gửi được lúc xem tab khác) vào ô nhập, nếu ô đang trống.</summary>
        private void GiveBack()
        {
            var v = View;
            if (v == null || !_returned.TryGetValue(v, out var m) || !Ui.InputEmpty) return;
            _returned.Remove(v);
            Ui.SetInputText(m.Text);
            if (m.Files.Count > 0) Ui.AttachFiles(m.Files.Select(f => f.Path).ToList());
        }

        /// <summary>Rời hẳn bản vẽ: việc còn chờ không chạy nữa, chữ đã gõ ghi lại vào đúng đoạn chat.</summary>
        private void AbandonWaiting()
        {
            _peek = null;
            _finishTurn = -1;
            var texts = _waiting.Clear().Select(x => (chat: TabOf(x.tab), Text: x.item.Message?.Text ?? x.item.Text))
                .Concat(_returned.Select(r => (chat: r.Key, r.Value.Text))).Where(x => x.chat != null && !string.IsNullOrWhiteSpace(x.Text)).ToList();
            foreach (var (chat, text) in texts) chat.Entries.Add(new ChatEntry { Role = "note", Text = "Tin chưa gửi (cậu rời bản vẽ khi tin còn chờ):\n" + text });
            if (texts.Count > 0) Ui.ShowToast($"{texts.Count} tin đang chờ chưa gửi vì cậu rời bản vẽ. Nội dung ghi lại trong đoạn chat của từng tin.", ChatControl.ToastKind.Warning, 8);
            _returned.Clear();
            _tabStates.Clear();
            _namedTabs.Clear();
            _undoLost.Clear();
            _undoBefore = null;
        }

        // ------------------------------------------------------------------ kiểm sau lượt

        /// <summary>Lượt vừa vẽ đang được kiểm: tab khác chờ kiểm xong để kết quả không bị bỏ.</summary>
        private void BeginFinish()
        {
            int turn = _finishTurn = _turnSeq;
            Task.Delay(FinishTimeout).ContinueWith(_ => Ui.Enqueue(() => { if (_finishTurn == turn) EndFinish(); }));
        }

        private void EndFinish()
        {
            if (_finishTurn < 0) return;
            _finishTurn = -1;
            Drain();
        }

        // ------------------------------------------------------------------ việc dở của từng tab

        private void StashTab(ChatTranscript t)
        {
            bool mine = ReferenceEquals(_decisionsOf, t);
            _tabStates[t] = new TabState { Proposed = _fixProposed, Discuss = _fixDiscuss, Decisions = mine ? _decisions : null, DecisionsKept = _decisionsKept, DecisionsShown = _decisionsShown };
        }

        private void RestoreTab(ChatTranscript t)
        {
            _tabStates.TryGetValue(t, out var s);
            _tabStates.Remove(t);
            _fixProposed = s?.Proposed;
            _fixDiscuss = s?.Discuss == true;
            _decisions = s?.Decisions ?? new AutoDecisions();
            _decisionsOf = t;
            _decisionsKept = s?.Decisions != null && s.DecisionsKept;
            _decisionsShown = s?.Decisions == null || s.DecisionsShown;
        }

        /// <summary>Tab đã đóng: bỏ mọi thứ còn nhớ về nó.</summary>
        private void ForgetTab(ChatTranscript x)
        {
            _waiting.Remove(x.TabId);
            _returned.Remove(x);
            _tabStates.Remove(x);
            _namedTabs.Remove(x);
            _undoLost.Remove(x);
            _pendingDeviations.RemoveAll(p => p.Transcript == x);
            if (_undoBefore == x) _undoBefore = null;
            Ui.EndAsksOf(x.TabId);
        }

        /// <summary>Có thay đổi ngoài lượt chat: nút hoàn tác của mọi tab không còn đúng.</summary>
        private void DropUndo()
        {
            if (!_undoAvailable && _undoHeld == null) return;
            _undoAvailable = false;
            _undoHeld = null;
            Ui.SetUndoAvailable(false);
        }
    }
}
