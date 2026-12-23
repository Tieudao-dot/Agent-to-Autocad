using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.UI;

namespace ClaudeCAD.Plugin
{
    /// <summary>
    /// Bộ điều khiển – nén hội thoại ("Nén ngay", docs/ke-hoach-giam-token-dot-4.md §8). After a turn the sidecar
    /// reports the conversation size; above CompactAdvice.Threshold a card offers to compact, once per crossing.
    /// The button sends "compact" (the SDK's /compact, never shown as a user message); input is locked meanwhile.
    /// </summary>
    public sealed partial class ChatController
    {
        private readonly CompactAdvice _compactAdvice = new CompactAdvice();
        private bool _compacting;
        private int _compactGen;
        private static readonly TimeSpan CompactTimeout = TimeSpan.FromMinutes(5);

        /// <summary>turn_end's context_tokens: saved with the chat, then (after the turn's UI work) maybe the card.</summary>
        private void NoteContextSize(object value)
        {
            if (!(value is double d) || d <= 0 || d > 1e10 || _transcript == null) return;
            _transcript.ContextTokens = (long)d;
            int gen = _chatGen;
            Ui.Enqueue(() =>
            {
                if (gen != _chatGen) return;
                SaveTranscript();
                MaybeOfferCompact();
            });
        }

        private void MaybeOfferCompact()
        {
            var t = _transcript;
            if (t == null || _compacting || _review != null) return;   // đang rà soát: plugin tự nén khi cần
            bool running;
            lock (_gate) running = _busy;
            if (_compactAdvice.OnSize(t.ContextTokens, running)) Ui.AddCompactCard(CompactAdvice.OfferText(t.ContextTokens));
        }

        /// <summary>A chat is shown (opened, switched to, new): its earlier card is gone; offer again if still long.</summary>
        private void OnChatShown()
        {
            _compactAdvice.Reset();
            int gen = _chatGen;
            Ui.Enqueue(() => { if (gen == _chatGen) MaybeOfferCompact(); });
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
            var after = _afterCompact;
            _afterCompact = null;
            if (after != null) Ui.Enqueue(() => Guard("after compact", after));
            if (_compactGen != _chatGen) return; // another chat is shown now: nothing to report there
            string note;
            if (ok && post.HasValue)
            {
                note = CompactAdvice.DoneText(pre, post.Value);
                if (_transcript != null) { _transcript.ContextTokens = post.Value; _transcript.ImageTotal = 0; } // the summary keeps no pictures
                Ui.SetChatImageCount(0);
                _compactAdvice.OnSize(post.Value, false);
                Ui.RemoveCompactCard();
                Ui.AddNote("✓ " + note);
            }
            else
            {
                note = CompactAdvice.FailText(error);
                Ui.AddNote(note, true);
            }
            _transcript?.Entries.Add(new ChatEntry { Role = "note", Text = note });
            SaveTranscript();
        }
    }
}
