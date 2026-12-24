using System;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin
{
    // ChatController, part: rà soát thư mục tự đọc tiếp nhiều lượt tới hết file (FB-18, docs/spec-ra-soat-tu-doc-tiep.md).
    public sealed partial class ChatController
    {
        private ReviewRun _review;           // đợt đang chạy (luồng giao diện)
        private int _reviewGen;              // đoạn chat của đợt đó
        private bool _reviewCompacted;       // đã nén trước lượt kế này rồi
        private Action _afterCompact;

        private void InitReview(ChatControl ui)
        {
            ui.ReviewStopRequested += () => Guard("review stop", StopReviewNow);
            _folderTools.ReviewStepped += s => Ui.Enqueue(() => Guard("review progress", () => { if (_busy) ShowReview(Run(), s); }));
        }

        private ReviewRun Run()
        {
            if (_review == null || _reviewGen != _chatGen) { _review = new ReviewRun(); _reviewGen = _chatGen; }
            return _review;
        }

        private void ShowReview(ReviewRun run, ReviewStatus s) =>
            Ui.SetReviewProgress(s.Pending == 0 && run.Turn == 1 ? null : run.ProgressText(s), s.Total == 0 ? 1 : (s.Total - s.Pending) / (double)s.Total, run.Estimate(s));

        /// <summary>Người dùng gửi tin mới: đợt cũ hết; "đọc tiếp" mở đợt mới, sổ vẫn nhớ file đã đọc.</summary>
        private void ForgetReview()
        {
            if (_review == null) return;
            _review = null;
            Ui.SetReviewProgress(null, 0, null);
        }

        /// <summary>
        /// Hết một lượt. problem = vì sao lượt không trọn (null = trọn). Trả true khi plugin tự chạy lượt kế: lượt vừa rồi chưa phải là
        /// kết quả nên không báo xong. finished = đợt nhiều lượt vừa đọc hết sổ.
        /// </summary>
        private bool ReviewGoesOn(string problem, out ReviewStatus finished)
        {
            finished = null;
            var s = _folderTools?.ReviewedThisTurn();
            if (s == null) { ForgetReview(); return false; }
            var run = Run();
            switch (run.AfterTurn(s, problem))
            {
                case ReviewRun.Next.Continue:
                    ShowReview(run, s);
                    _reviewCompacted = false;
                    return true;
                case ReviewRun.Next.Finish:
                    if (run.Turn > 1 && problem == null) finished = s;
                    break;
                default:
                    Logger.Info($"folder review stopped at turn {run.Turn}: {s.Pending} file(s) left");
                    _folderTools.ReportReview(run.StopReason);
                    break;
            }
            ForgetReview();
            return false;
        }

        /// <summary>Lượt kế của đợt rà soát: hội thoại dài thì nén trước, rồi gửi tin tự động.</summary>
        private void ContinueReview()
        {
            var run = _review;
            if (run == null) return;
            if (_reviewGen != _chatGen) { ForgetReview(); return; }
            if (_busy || _compacting) return;   // người dùng vừa gửi tin khác
            string stop = run.StopAsked ? "cậu bấm Dừng" : !_ipc.IsConnected ? "mất kết nối với trợ lý" : AcApp.DocumentManager.MdiActiveDocument != _transcriptDoc ? "cậu đã chuyển sang bản vẽ khác" : null;
            if (stop == null && !_reviewCompacted && _transcript != null && (_transcript.ContextTokens > ReviewRun.CompactAt || _transcript.ImageTotal >= ReviewRun.CompactAtImages))
            {
                _reviewCompacted = true;        // nén lỗi thì vẫn đọc tiếp, không nén lại mãi
                _afterCompact = ContinueReview;
                CompactNow();
                if (_compacting) return;
                _afterCompact = null;
            }
            var s = _folderTools.ReviewStatusNow();
            if (stop == null && s != null)
            {
                Send(new ComposedMessage { Text = run.Message(s), Auto = true }, false);
                if (_busy) return;
                stop = "không gửi được lượt kế";
            }
            _folderTools.ReportReview(stop);
            ForgetReview();
            Drain();
        }

        private void StopReviewNow()
        {
            if (_review == null) return;
            _review.StopAsked = true;
            if (_busy) Cancel();
            else if (!_compacting) ContinueReview();   // giữa hai lượt
        }
    }
}
