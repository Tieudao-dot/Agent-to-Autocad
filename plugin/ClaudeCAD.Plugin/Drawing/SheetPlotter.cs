using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.PlottingServices;
using Autodesk.AutoCAD.Publishing;
using ClaudeCAD.Plugin.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>
    /// In một tờ của bộ ra một file PDF (folder_plot). Bản vẽ đang làm: in như plot_pdf, gồm cả phần chưa lưu. File khác: lệnh Publish của AutoCAD tự mở,
    /// in rồi đóng, nên cửa sổ bản vẽ đang làm không đổi và lượt chat không bị dừng.
    /// </summary>
    public static class SheetPlotter
    {
        private const string Device = "DWG To PDF.pc3";

        public static void Plot(ShopSheet s, string full, string output) => FolderCadTools.OnMain(() => { OnMain(s, full, output); return true; });

        private static void OnMain(ShopSheet s, string full, string output)
        {
            if (PlotFactory.ProcessPlotState != ProcessPlotState.NotPlotting) throw new ToolException(ErrorCodes.AcadError, "AutoCAD đang in việc khác");
            var active = AcApp.DocumentManager.MdiActiveDocument;
            if (active != null && string.Equals(active.Name, full, StringComparison.OrdinalIgnoreCase)) { PlotActive(active, s, output); return; }
            if (s.Layout == "Model") throw ToolException.Invalid("khung tên nằm trong Model của file đang đóng: mở file đó ra rồi in");
            Publish(s, full, output);
        }

        private static void PlotActive(Document doc, ShopSheet s, string output)
        {
            var p = new Dictionary<string, object>();
            if (s.Layout == "Model")
            {
                using (var tr = doc.TransactionManager.StartOpenCloseTransaction())
                {
                    var x = ((Entity)tr.GetObject(Acad.IdFromHandle(doc.Database, s.Handle), OpenMode.ForRead)).GeometricExtents;
                    p["area"] = "window";
                    p["window_p1"] = new List<object> { x.MinPoint.X, x.MinPoint.Y };
                    p["window_p2"] = new List<object> { x.MaxPoint.X, x.MaxPoint.Y };
                    if (x.MaxPoint.X - x.MinPoint.X > x.MaxPoint.Y - x.MinPoint.Y) p["landscape"] = true;
                }
            }
            DrawingService.Plot(doc, new Params("folder_plot", p), s.Layout, output);
        }

        private static void Publish(ShopSheet s, string full, string output)
        {
            string dir = Path.GetDirectoryName(output), dsdFile = Path.Combine(Path.GetTempPath(), "ccad-" + Guid.NewGuid().ToString("N") + ".dsd");
            object background = AcApp.GetSystemVariable("BACKGROUNDPLOT");
            try
            {
                using (var entries = new DsdEntryCollection())
                using (var data = new DsdData())
                {
                    entries.Add(new DsdEntry { DwgName = full, Layout = s.Layout, Title = s.Number + "-" + s.Layout, Nps = "", NpsSourceDwg = "" });
                    data.SetDsdEntryCollection(entries);
                    data.ProjectPath = dir;
                    data.DestinationName = output;
                    data.SheetType = SheetType.MultiPdf;
                    data.NoOfCopies = 1;
                    data.IsHomogeneous = false;
                    data.LogFilePath = Path.Combine(Path.GetTempPath(), "ccad-publish.log");
                    // không có thuộc tính để tắt câu hỏi tên file: phải sửa trong file .dsd rồi đọc lại
                    data.WriteDsd(dsdFile);
                    string text = File.ReadAllText(dsdFile, Encoding.Default);
                    text = Regex.IsMatch(text, "PromptForDwfName=", RegexOptions.IgnoreCase) ? Regex.Replace(text, "PromptForDwfName=TRUE", "PromptForDwfName=FALSE", RegexOptions.IgnoreCase) : text + "\r\nPromptForDwfName=FALSE\r\n";
                    File.WriteAllText(dsdFile, text, Encoding.Default);
                    data.ReadDsd(dsdFile);
                    AcApp.SetSystemVariable("BACKGROUNDPLOT", (short)0);
                    AcApp.Publisher.PublishExecute(data, PlotConfigManager.SetCurrentConfig(Device));
                }
            }
            finally
            {
                try { AcApp.SetSystemVariable("BACKGROUNDPLOT", background); } catch (Exception) { }
                try { File.Delete(dsdFile); } catch (Exception) { }
            }
        }
    }
}
