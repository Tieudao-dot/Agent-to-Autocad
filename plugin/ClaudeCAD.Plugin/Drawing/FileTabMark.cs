using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Windows;
using ClaudeCAD.Plugin.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>
    /// Dấu ⏳ / 🔔 trên thẻ file của AutoCAD. API chỉ cho đổi tiêu đề (DocumentWindow.Title), không cho đổi icon; tài liệu không nói rõ thẻ của bản vẽ có theo không,
    /// nên đọc lại sau khi ghi: không ăn thì thôi hẳn cho phiên này, dải trong khung chat vẫn báo đủ. Chạy trên luồng chính.
    /// </summary>
    public static class FileTabMark
    {
        private static bool _off;

        public static void Set(Document doc, string mark)
        {
            if (_off || doc == null) return;
            try { Apply(doc, mark); }
            catch (Exception ex)
            {
                _off = true;
                Logger.Warn("file tab mark not supported here: " + ex.Message);
            }
        }

        /// <summary>Như Set nhưng ném lỗi; trả về tiêu đề đọc lại.</summary>
        public static string Apply(Document doc, string mark)
        {
            var w = WindowOf(doc) ?? throw new InvalidOperationException("no document window");
            string now = w.Title ?? "", want = TabTitle.With(now, mark);
            if (now == want) return now;
            w.Title = want;
            string got = w.Title ?? "";
            if (got != want) throw new InvalidOperationException($"title not kept: \"{got}\"");
            return got;
        }

        private static DocumentWindow WindowOf(Document doc)
        {
            foreach (var o in AcApp.DocumentWindowCollection)
                if (o is DrawingDocumentWindow w && w.Document == doc) return w;
            return null;
        }
    }
}
