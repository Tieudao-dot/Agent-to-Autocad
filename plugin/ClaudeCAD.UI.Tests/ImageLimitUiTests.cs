using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.UI;
using Xunit;

namespace ClaudeCAD.UI.Tests
{
    /// <summary>Giới hạn ảnh khung chat (15/12/2026): 10 ảnh / tin, ≤ 7 MB / ảnh, cả đoạn chat cảnh báo 60, chặn 90.</summary>
    public class ImageLimitUiTests
    {
        private static void Sta(Action a)
        {
            Exception error = null;
            var t = new Thread(() =>
            {
                try { a(); }
                catch (Exception ex) { error = ex; }
            });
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

        /// <summary>Random pixels: PNG cannot shrink them, like a photo of a sketch at full size.</summary>
        private static BitmapSource Noise(int w, int h, int seed)
        {
            var px = new byte[w * h * 4];
            new Random(seed).NextBytes(px);
            for (int i = 3; i < px.Length; i += 4) px[i] = 255;
            var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
            bmp.Freeze();
            return bmp;
        }

        private static byte[] Png(BitmapSource bmp)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
        }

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

        private static bool HasText(ChatControl c, string part) =>
            FindAll<TextBlock>(c).Any(t => (t.Text ?? "").Contains(part));

        [Fact]
        public void TenImagesAreAcceptedTheEleventhIsRefusedAndTheChipsStayInOneScrollingRow()
        {
            int images = -1, chips = -1;
            bool refused = false, inside = false;
            double chipsHeight = 0;
            Sta(() =>
            {
                var c = NewControl();
                var png = Png(Noise(320, 240, 1));
                for (int i = 0; i < 11; i++) c.AddImagePng(png);
                Pump();
                c.Measure(new Size(400, 760));
                c.Arrange(new Rect(0, 0, 400, 760));
                c.UpdateLayout();
                Pump();
                images = Field<List<ImageAttachment>>(c, "_images").Count;
                var panel = Field<StackPanel>(c, "_chips");
                var row = Field<HScrollRow>(c, "_chipRow");
                chips = panel.Children.Count;
                refused = HasText(c, "Tối đa 10 ảnh mỗi tin nhắn.");
                chipsHeight = row.ActualHeight;
                // FB-2: một hàng ngang trong palette, phần thừa cuộn ngang (có mũi tên ›), chip nào cũng hẹp hơn palette
                inside = row.ActualWidth <= 400 && row.Right.Visibility == Visibility.Visible
                    && panel.Children.OfType<FrameworkElement>().All(ch => ch.ActualWidth > 0 && ch.ActualWidth < 400);
            });
            Assert.Equal(10, images);
            Assert.Equal(10, chips);
            Assert.True(refused, "the 11th image shows the new message");
            Assert.True(inside, "the chip row stays inside the palette and scrolls (› shown), no chip wider than the palette");
            Assert.True(chipsHeight < 45, $"10 thumbnail chips stay in one row, got {chipsHeight:0} px");
        }

        [Fact]
        public void ChatWarnsAt60AndBlocksAt90WithNenNgay()
        {
            bool warned = false, accepted90 = false, blocked = false, card = false;
            Sta(() =>
            {
                var c = NewControl();
                var png = Png(Noise(64, 64, 2));
                c.SetChatImageCount(59);
                c.AddImagePng(png);                      // the 60th image of the chat: accepted + warning card
                Pump();
                warned = HasText(c, "Đoạn chat đã có 60 ảnh") && Field<Border>(c, "_compactCard") != null;

                var c2 = NewControl();
                c2.SetChatImageCount(89);
                c2.AddImagePng(png);                     // the 90th: still accepted
                Pump();
                accepted90 = Field<List<ImageAttachment>>(c2, "_images").Count == 1;
                c2.AddImagePng(png);                     // the 91st: refused, the card offers "Nén ngay"
                Pump();
                blocked = Field<List<ImageAttachment>>(c2, "_images").Count == 1 && HasText(c2, "tối đa 90");
                card = FindAll<Button>(c2).Any(b => (b.Content as string) == "Nén ngay");
            });
            Assert.True(warned, "warning at 60 with the Nén ngay card");
            Assert.True(accepted90, "the 90th image is accepted");
            Assert.True(blocked, "the 91st image is refused");
            Assert.True(card, "Nén ngay is offered");
        }

        [Fact]
        public void BigImagesAreShrunkTo1568AndCompressedBelow7Mb()
        {
            int side = 0, bytes = 0, bigBytes = 0;
            string mt = null;
            Sta(() =>
            {
                // a 4000×3000 photo is shrunk to a 1568 px long side
                var shrunk = ImageAttachment.FromBitmap(Noise(4000, 3000, 3));
                side = Math.Max(shrunk.Width, shrunk.Height);
                bigBytes = Convert.FromBase64String(shrunk.Base64).Length;
                // 1568×1568 noise (no resize, so nothing smooths it): PNG ≈ 9.8 MB > 7 MB → JPEG
                var img = ImageAttachment.FromBitmap(Noise(1568, 1568, 5));
                bytes = Convert.FromBase64String(img.Base64).Length;
                mt = img.MediaType;
            });
            Assert.Equal(1568, side);
            Assert.True(bigBytes <= ImageLimits.MaxBytesPerImage, $"{bigBytes} bytes");
            Assert.True(bytes <= ImageLimits.MaxBytesPerImage, $"{bytes} bytes");
            Assert.Equal("image/jpeg", mt);
        }

        [Fact]
        public void A5MbPngStaysPngNow()
        {
            string mt = null;
            int bytes = 0;
            Sta(() =>
            {
                // 1300×1100 noise ≈ 4.3 MB as PNG: over the old 3.5 MB limit, under the new 7 MB
                var img = ImageAttachment.FromBitmap(Noise(1300, 1100, 4));
                mt = img.MediaType;
                bytes = Convert.FromBase64String(img.Base64).Length;
            });
            Assert.True(bytes > 3_500_000 && bytes <= ImageLimits.MaxBytesPerImage, $"{bytes} bytes");
            Assert.Equal("image/png", mt);
        }
    }
}
