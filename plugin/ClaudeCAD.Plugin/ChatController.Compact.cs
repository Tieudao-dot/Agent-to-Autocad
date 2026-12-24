using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.UI;

namespace ClaudeCAD.Plugin
{
    /// <summary>
    /// Bộ điều khiển – nén hội thoại ("Nén ngay", docs/ke-hoach-giam-token-dot-4.md §8). After a turn the sidecar
    /// reports the conversation size; above CompactAdvice.Threshold the plugin compacts by itself (FB-20), no question asked.
    /// It sends "compact" (the SDK's /compact, never shown as a user message); messages typed meanwhile wait and are sent after.
    /// </summary>
    public sealed partial class ChatController
    {
        private Action _sendAfterCompact;    // câu trả lời popup bấm trong lúc nén
        private bool _compacting;
        private int _compactGen;
        private static readonly TimeSpan CompactTimeout = TimeSpan.FromMinutes(5);

        /// <summary>turn_end's context_tokens: saved with the chat, then (after the turn's UI work) compacted when too long.</summary>
        private void NoteContextSize(object value)
        {
            if (!(value is double d) || d <= 0 || d > 1e10 || _transcript == null) return;
            _transcript.ContextTokens = (long)d;
            int gen = _chatGen;
            Ui.Enqueue(() =>
            {
                if (gen != _chatGen) return;
                SaveTranscript();
                MaybeCompact();
            });
        }

        /// <summary>Lượt vừa xong mà hội thoại quá dài: tự nén, không hỏi (FB-20).</summary>
        private void MaybeCompact()
        {
            var t = _transcript;
            if (t == null || _compacting || _review != null) return;   // đang rà soát: plugin tự nén khi cần
            bool running;
            lock (_gate) running = _busy;
            if (!CompactAdvice.TooLong(t.ContextTokens, running)) return;
            if (!_ipc.IsConnected || _limitHitTurn == _turnSeq) return;   // chắc chắn hỏng: để sau lượt kế
            Logger.Info($"compacting by itself at {t.ContextTokens} tokens");
            CompactNow();
        }

        /// <summary>A long chat is opened: offer the button, do not spend tokens before the user asks for something.</summary>
        private void OnChatShown()
        {
            int gen = _chatGen;
            Ui.SetAutoDecide(AutoOn);   // FB-24
            Ui.Enqueue(() => { if (gen == _chatGen && !_compacting && _transcript != null && CompactAdvice.TooLong(_transcript.ContextTokens, _busy)) Ui.AddCompactCard(CompactAdvice.OfferText(_transcript.ContextTokens)); });
        }

        /// <summary>Images that entered the conversation (attached, capture_view, folder_read): the chat's total for the 60 / 90 limits.</summary>
        private void NoteChatImages(int n)
        {
            if (n <= 0) return;
            int gen = _chatGen;
            Ui.Enqueue(() =>
            {
                var t = _transcript;
                if (t == null || gen != _chatGen) return;
                t.ImageTotal += n;
                Ui.SetChatImageCount(t.ImageTotal);
            });
        }

        /// <summary>"Nén ngay".</summary>
        private void CompactNow()
        {
            bool running;
            lock (_gate) running = _busy;
            if (running || _compacting)
            {
                Ui.ShowToast("CAD đang làm, chờ lượt xong rồi nén.", ChatControl.ToastKind.Info);
                Ui.SetCompacting(false);
                return;
            }
            if (!_ipc.IsConnected)
            {
                Ui.ShowToast("Trợ lý chưa sẵn sàng, thử lại sau ít giây.", ChatControl.ToastKind.Info);
                Ui.SetCompacting(false);
                return;
            }
            _compacting = true;
            int gen = _compactGen = _chatGen;
            Ui.SetCompacting(true);
            _ipc.Send(new Dictionary<string, object> { ["type"] = "compact" });
            // the sidecar always answers compact_end; this only releases the palette if it died meanwhile
            Task.Delay(CompactTimeout).ContinueWith(_ => Ui.Enqueue(() =>
            {
                if (_compacting && gen == _compactGen) FinishCompact(false, null, null, "quá 5 phút chưa xong.");
            }));
        }

        /// <summary>Nén xong (hoặc lỗi): câu trả lời popup trước, rồi tin đang chờ, rồi việc plugin đang làm dở (rà soát).</summary>
        private void AfterCompact(Action send, Action after)
        {
            if (_busy || _compacting) return;
            if (send != null) { send(); return; }
            if (_queued != null && !_waiting.Any)
            {
                if (_review != null) { _folderTools.ReportReview("cậu vừa nhắn tin khác"); ForgetReview(); }
                var q = _queued;
                _queued = null;
                Ui.SetQueued(null);
                SendComposed(q);
                return;
            }
            after?.Invoke();
            Drain();
        }

        private void HandleCompactEnd(Dictionary<string, object> msg)
        {
            bool ok = msg.TryGetValue("ok", out var o) && o is bool b && b;
            long? Num(string k) => msg.TryGetValue(k, out var v) && v is double d && d >= 0 ? (long)d : (long?)null;
            string err = msg.TryGetValue("error", out var e) ? e as string : null;
            FinishCompact(ok, Num("pre_tokens"), Num("post_tokens"), err);
        }

        private void FinishCompact(bool ok, long? pre, long? post, string error)
        {
            if (!_compacting) return;
            _compacting = false;
            Ui.SetCompacting(false);
            Action after = _afterCompact, send = _sendAfterCompact;
            _afterCompact = _sendAfterCompact = null;
            if (_compactGen == _chatGen) Ui.Enqueue(() => MainThread.Post(() => Guard("after compact", () => AfterCompact(send, after))));
            else ReturnQueuedToInput();
            if (_compactGen != _chatGen) return; // another chat is shown now: nothing to report there
            string note;
            if (ok && post.HasValue)
            {
                note = CompactAdvice.DoneText(pre, post.Value);
                if (_transcript != null) { _transcript.ContextTokens = post.Value; _transcript.ImageTotal = 0; } // the summary keeps no pictures
                Ui.SetChatImageCount(0);
                Ui.RemoveCompactCard();
                Ui.AddNote("✓ " + note);
            }
            else
            {
                note = CompactAdvice.FailText(error);
                Ui.AddNote(note, true);
                // nút bấm tay để thử lại; plugin chỉ tự thử lại sau lượt kế
                if (_transcript != null && _review == null) Ui.AddCompactCard(CompactAdvice.OfferText(_transcript.ContextTokens));
            }
            _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = note });
            SaveTranscript();
        }
    }
}
