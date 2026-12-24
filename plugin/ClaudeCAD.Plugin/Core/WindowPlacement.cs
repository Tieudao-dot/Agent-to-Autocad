using System;
using System.Collections.Generic;
using System.IO;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Vị trí, kích thước, cỡ chữ lần trước của cửa sổ lớn (FB-9), theo tên cửa sổ. %LocalAppData%\ClaudeCAD\windows.json.</summary>
    public sealed class WindowPlacement
    {
        public double Left, Top, Width, Height, Zoom = 1;
        public bool Maximized;
        /// <summary>true = kích thước do plugin tính theo nội dung (người dùng chỉ dời chỗ): lần sau tính lại, không dùng lại.</summary>
        public bool Auto;
        /// <summary>Popup 2 phần: phần câu hỏi được cao tới bao nhiêu (0 = mặc định).</summary>
        public double Split;

        public const double MinZoom = 0.7, MaxZoom = 3;
        public static double ClampZoom(double z) => double.IsNaN(z) ? 1 : Math.Max(MinZoom, Math.Min(MaxZoom, Math.Round(z, 2)));

        public static string StoreFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudeCAD", "windows.json");

        /// <summary>
        /// Đưa cửa sổ về trong màn hình (rút màn hình phụ, đổi độ phân giải): không rộng hơn vùng nhìn thấy, thanh tiêu đề
        /// luôn với tới được.
        /// </summary>
        public WindowPlacement Fit(double x, double y, double w, double h, double minW = 400, double minH = 260)
        {
            double width = Math.Max(minW, Math.Min(Width, w)), height = Math.Max(minH, Math.Min(Height, h));
            return new WindowPlacement
            {
                Width = width, Height = height, Zoom = ClampZoom(Zoom), Maximized = Maximized, Auto = Auto, Split = Split,
                Left = Math.Max(x, Math.Min(Left, x + w - width)), Top = Math.Max(y, Math.Min(Top, y + h - height)),
            };
        }

        /// <summary>Kích thước popup theo nội dung (FB-23).</summary>
        public const double NarrowWidth = 560, WideWidth = 860, ShortHeight = 460, MaxPart = 0.8;

        /// <param name="narrow">chiều cao cửa sổ cần khi rộng NarrowWidth.</param>
        /// <param name="wide">chiều cao cần khi rộng w (đo khi phải mở rộng).</param>
        /// <param name="hasTop">có phần giải thích ở trên; không có thì mở rộng cũng không đọc được thêm gì.</param>
        /// <returns>isLong = nội dung dài, cửa sổ đã mở rộng.</returns>
        public static (double width, double height, bool isLong) SizeFor(double narrow, Func<double, double> wide, bool hasTop, double screenW, double screenH, double minW = 400, double minH = 260)
        {
            double maxW = Math.Max(minW, screenW - 24), maxH = Math.Max(Math.Min(minH, screenH), screenH * MaxPart);
            bool isLong = hasTop && narrow > ShortHeight;
            double w = Math.Min(maxW, isLong ? WideWidth : NarrowWidth);
            double h = Math.Ceiling(isLong ? wide(w) : narrow);
            return (w, Math.Max(Math.Min(minH, maxH), Math.Min(maxH, h)), isLong);
        }

        public static WindowPlacement Load(string key)
        {
            try
            {
                if (!File.Exists(StoreFile)) return null;
                var all = JsonCodec.ParseObject(File.ReadAllText(StoreFile));
                if (!(all.TryGetValue(key, out var v) && v is Dictionary<string, object> d)) return null;
                double N(string k, double def) => d.TryGetValue(k, out var x) && x is double n && !double.IsNaN(n) && !double.IsInfinity(n) ? n : def;
                var p = new WindowPlacement { Left = N("x", 0), Top = N("y", 0), Width = N("w", 0), Height = N("h", 0), Zoom = ClampZoom(N("zoom", 1)), Maximized = d.TryGetValue("max", out var m) && m is bool b && b, Auto = d.TryGetValue("auto", out var au) && au is bool ab && ab, Split = N("split", 0) };
                return p.Width > 0 && p.Height > 0 ? p : null;
            }
            catch (Exception) { return null; }   // file hỏng: mở như lần đầu
        }

        public void Save(string key)
        {
            try
            {
                Dictionary<string, object> all = null;
                try { if (File.Exists(StoreFile)) all = JsonCodec.ParseObject(File.ReadAllText(StoreFile)); } catch (Exception) { }
                all = all ?? new Dictionary<string, object>();
                all[key] = new Dictionary<string, object> { ["x"] = Left, ["y"] = Top, ["w"] = Width, ["h"] = Height, ["zoom"] = Zoom, ["max"] = Maximized, ["auto"] = Auto ? (object)true : null, ["split"] = Split > 0 ? (object)Split : null };
                Directory.CreateDirectory(Path.GetDirectoryName(StoreFile));
                SafeFile.WriteAllText(StoreFile, JsonCodec.Serialize(all));
            }
            catch (Exception ex) { Logger.Warn("window placement: " + ex.Message); }
        }
    }
}
