using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.UI;
using Xunit;

namespace ClaudeCAD.UI.Tests
{
    /// <summary>Gửi file vào khung chat (16/12/2026): chip, giới hạn 10 file, lý do từ chối ngay khi đính, gửi kèm tin nhắn.</summary>
    public class FileAttachUiTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "ccad-attach-ui-" + Guid.NewGuid().ToString("N"));

        public FileAttachUiTests() { Directory.CreateDirectory(_dir); }
        public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

        private static void Sta(Action a)
        {
            Exception error = null;
            var t = new Thread(() => { try { a(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Exception("UI test failed: " + error.Message, error);
        }

        private static void Pump()
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }

        /// <summary>The files are read on a worker thread and added back on the UI thread: pump until the condition holds.</summary>
        private static void PumpUntil(Func<bool> done)
        {
            var end = DateTime.UtcNow.AddSeconds(15);
            while (!done() && DateTime.UtcNow < end) { Pump(); Thread.Sleep(20); }
            Pump();
        }

        private static List<T> FindAll<T>(DependencyObject root) where T : DependencyObject
        {
            var list = new List<T>();
            void Walk(object o)
            {
                if (o is T t) list.Add(t);
                if (o is DependencyObject d) foreach (var child in LogicalTreeHelper.GetChildren(d)) Walk(child);
            }
            Walk(root);
            return list;
        }

        private static T Field<T>(ChatControl c, string name) =>
            (T)typeof(ChatControl).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(c);

        private static ChatControl NewControl()
        {
            var c = new ChatControl { Width = 400, Height = 760 };
            c.ApplySettings(new PaletteSettings());
            c.LoadTranscript(new ChatTranscript { DrawingName = "Nha-pho.dwg" }, false);
            c.Measure(new Size(400, 760));
            c.Arrange(new Rect(0, 0, 400, 760));
            c.UpdateLayout();
            return c;
        }

        private static bool HasText(ChatControl c, string part) => FindAll<TextBlock>(c).Any(t => (t.Text ?? "").Contains(part));

        private string W(string name, string text) { string p = Path.Combine(_dir, name); File.WriteAllText(p, text); return p; }

        private string Long(string name) => W(name, string.Join("\n", Enumerable.Range(0, 4000).Select(i => "Dòng số " + i + " của file dài")));

        [Fact]
        public void ShortAndLongFilesBecomeChips_LongOnesSayClaudeReadsInParts()
        {
            int files = -1, chips = -1;
            bool shortChip = false, longChip = false;
            Sta(() =>
            {
                var c = NewControl();
                c.AttachFiles(new[] { W("ngan.txt", "Cọc D800"), Long("dai.txt") });
                PumpUntil(() => Field<List<AttachedFile>>(c, "_files").Count == 2);
                files = Field<List<AttachedFile>>(c, "_files").Count;
                var panel = Field<WrapPanel>(c, "_chips");
                chips = panel.Children.Count;
                var texts = FindAll<TextBlock>(panel).Select(t => t.Text ?? "").ToList();
                shortChip = texts.Any(t => t.Contains("📄 ngan.txt") && !t.Contains("từng phần"));
                longChip = texts.Any(t => t.Contains("📄 dai.txt") && t.Contains("Claude sẽ đọc từng phần"));
            });
            Assert.Equal(2, files);
            Assert.Equal(2, chips);
            Assert.True(shortChip, "short file chip has no 'từng phần'");
            Assert.True(longChip, "long file chip says Claude reads it in parts");
        }

        [Fact]
        public void TenFilesAreAcceptedTheEleventhIsRefused()
        {
            int files = -1;
            bool refused = false;
            Sta(() =>
            {
                var c = NewControl();
                c.AttachFiles(Enumerable.Range(0, 11).Select(i => W($"f{i}.txt", "nội dung " + i)).ToList());
                PumpUntil(() => HasText(c, "Tối đa 10 file mỗi tin nhắn."));
                files = Field<List<AttachedFile>>(c, "_files").Count;
                refused = HasText(c, "Tối đa 10 file mỗi tin nhắn.");
            });
            Assert.Equal(10, files);
            Assert.True(refused);
        }

        [Fact]
        public void UnsupportedFileIsRefusedRightAwayWithTheReason_NotIgnoredSilently()
        {
            bool docNote = false, dwgNote = false;
            int files = -1;
            Sta(() =>
            {
                var c = NewControl();
                c.AttachFiles(new[] { W("cu.doc", "x"), W("ban-ve.dwg", "x") });
                PumpUntil(() => HasText(c, "ban-ve.dwg") && HasText(c, "cu.doc"));
                docNote = HasText(c, "Không gửi được cu.doc") && HasText(c, ".docx");
                dwgNote = HasText(c, "Không gửi được ban-ve.dwg");
                files = Field<List<AttachedFile>>(c, "_files").Count;
            });
            Assert.True(docNote);
            Assert.True(dwgNote);
            Assert.Equal(0, files);
        }

        [Fact]
        public void SameFileTwice_SecondIsNotAdded()
        {
            int files = -1;
            Sta(() =>
            {
                var c = NewControl();
                string p = W("a.txt", "x");
                c.AttachFiles(new[] { p });
                PumpUntil(() => Field<List<AttachedFile>>(c, "_files").Count == 1);
                c.AttachFiles(new[] { p });
                PumpUntil(() => HasText(c, "đã đính kèm rồi"));
                files = Field<List<AttachedFile>>(c, "_files").Count;
            });
            Assert.Equal(1, files);
        }

        [Fact]
        public void Send_CarriesTheFilesWithTheirMode_ThenClearsTheChips()
        {
            ComposedMessage sent = null;
            int filesAfter = -1, chipsAfter = -1;
            Sta(() =>
            {
                var c = NewControl();
                c.SendRequested += m => sent = m;
                c.AttachFiles(new[] { W("ngan.txt", "Cọc D800"), Long("dai.txt") });
                PumpUntil(() => Field<List<AttachedFile>>(c, "_files").Count == 2);
                typeof(ChatControl).GetMethod("SubmitInput", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(c, null);   // empty text: files alone are enough
                Pump();
                filesAfter = Field<List<AttachedFile>>(c, "_files").Count;
                chipsAfter = Field<WrapPanel>(c, "_chips").Children.Count;
            });
            Assert.NotNull(sent);
            Assert.Equal(2, sent.Files.Count);
            Assert.Equal(AttachedMode.Inline, sent.Files.First(f => f.Name == "ngan.txt").Mode);
            Assert.Equal(AttachedMode.Tool, sent.Files.First(f => f.Name == "dai.txt").Mode);
            Assert.False(string.IsNullOrWhiteSpace(sent.Text));
            Assert.Equal(0, filesAfter);
            Assert.Equal(0, chipsAfter);
        }

        [Fact]
        public void FilesDoNotCountAsImagesOfTheChat()
        {
            int chatImages = -1;
            Sta(() =>
            {
                var c = NewControl();
                c.AttachFiles(new[] { W("a.txt", "x"), W("b.txt", "y") });
                PumpUntil(() => Field<List<AttachedFile>>(c, "_files").Count == 2);
                chatImages = (int)typeof(ChatControl).GetField("_chatImages", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(c);
            });
            Assert.Equal(0, chatImages);
        }
    }
}
