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

        public static void Plot(ShopSheet s, string full, string output, string style) => FolderCadTools.OnMain(() => { OnMain(s, full, output, style); return true; });

        private static void OnMain(ShopSheet s, string full, string output, string style)
        {
            if (PlotFactory.ProcessPlotState != ProcessPlotState.NotPlotting) throw new ToolException(ErrorCodes.AcadError, "AutoCAD đang in việc khác");
            var active = AcApp.DocumentManager.MdiActiveDocument;
            if (active != null && string.Equals(active.Name, full, StringComparison.OrdinalIgnoreCase))
            {
                Params p;
                using (var tr = active.TransactionManager.StartOpenCloseTransaction()) p = Settings(tr, active.Database, s, style);
                DrawingService.Plot(active, p, s.Layout, output);
                return;
            }
            string dir = null;
            try { Publish(s, Prepare(s, full, style, out dir) ?? full, output); }
            finally { try { if (dir != null) Directory.Delete(dir, true); } catch (Exception) { } }
        }

        /// <summary>Cách in một tờ: đúng khổ và bảng nét in của trang đó; khung tên trong Model thì in vừa đúng vùng khung.</summary>
        private static Params Settings(Transaction tr, Database db, ShopSheet s, string style)
        {
            var lo = DrawingService.FindLayout(tr, db, s.Layout);
            var p = new Dictionary<string, object>();
            string ctb = string.IsNullOrWhiteSpace(style) ? lo.CurrentStyleSheet : style;
            if (!string.IsNullOrWhiteSpace(ctb)) p["plot_style"] = ctb;
            if (s.Layout == "Model")
            {
                var br = (BlockReference)tr.GetObject(Acad.IdFromHandle(db, s.Handle), OpenMode.ForRead);
                var x = br.GeometricExtents;
                p["area"] = "window";
                p["window_p1"] = new List<object> { x.MinPoint.X, x.MinPoint.Y };
                p["window_p2"] = new List<object> { x.MaxPoint.X, x.MaxPoint.Y };
                var (w, h) = SheetScan.ModelPaper(x.MaxPoint.X - x.MinPoint.X, x.MaxPoint.Y - x.MinPoint.Y, CadProfile.Units((int)db.Insunits).mm, br.ScaleFactors.X, SheetScan.ParseScale(s.ScaleText));
                p["paper_w"] = w; p["paper_h"] = h;
                p["landscape"] = false;   // khổ giấy đã chọn đúng chiều, không xoay thêm
            }
            else
            {
                double mm = lo.PlotPaperUnits == PlotPaperUnit.Inches ? 25.4 : 1;
                p["paper_w"] = lo.PlotPaperSize.X * mm; p["paper_h"] = lo.PlotPaperSize.Y * mm;
            }
            return new Params("folder_plot", p);
        }

        /// <summary>
        /// File đang đóng mà trang chưa đặt sẵn để in ra PDF: chép ra thư mục tạm của máy, đặt cấu hình in trên bản chép rồi in bản đó. File gốc không bị ghi.
        /// null = in thẳng file gốc được.
        /// </summary>
        private static string Prepare(ShopSheet s, string full, string style, out string dir)
        {
            dir = null;
            var before = HostApplicationServices.WorkingDatabase;
            using (var db = new Database(false, true))
            {
                db.ReadDwgFile(full, FileOpenMode.OpenForReadAndAllShare, true, "");
                db.CloseInput(true);
                try
                {
                    HostApplicationServices.WorkingDatabase = db;
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        var lo = DrawingService.FindLayout(tr, db, s.Layout);
                        if (!lo.ModelType && string.IsNullOrWhiteSpace(style) && Device.Equals(lo.PlotConfigurationName, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(lo.CurrentStyleSheet)) return null;
                        using (var ps = new PlotSettings(lo.ModelType))
                        {
                            DrawingService.Configure(ps, lo, Settings(tr, db, s, style));
                            lo.UpgradeOpen();
                            lo.CopyFrom(ps);
                        }
                        AbsolutePaths(tr, db, Path.GetDirectoryName(full));
                        tr.Commit();
                    }
                    dir = Path.Combine(Path.GetTempPath(), "ccad-in-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                    Directory.CreateDirectory(dir);
                    string copy = Path.Combine(dir, Path.GetFileName(full));   // giữ tên file: khung tên có thể tự ghi tên file
                    db.SaveAs(copy, DwgVersion.Current);
                    return copy;
                }
                finally { HostApplicationServices.WorkingDatabase = before; }
            }
        }

        /// <summary>Bản chép nằm ở thư mục khác: đường dẫn tương đối của bản vẽ nền, ảnh, PDF đặt dưới phải đổi sang đầy đủ.</summary>
        private static void AbsolutePaths(Transaction tr, Database db, string home)
        {
            string Full(string path)
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path) && File.Exists(path)) return null;
                    foreach (var f in new[] { Path.Combine(home, path), Path.Combine(home, Path.GetFileName(path)) }) if (File.Exists(f)) return Path.GetFullPath(f);
                }
                catch (Exception) { }
                return null;
            }
            foreach (ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
            {
                var b = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                if (b.IsFromExternalReference && Full(b.PathName) is string f) { b.UpgradeOpen(); b.PathName = f; }
            }
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            foreach (var key in new[] { "ACAD_IMAGE_DICT", "ACAD_PDFDEFINITIONS", "ACAD_DWFDEFINITIONS", "ACAD_DGNDEFINITIONS" })
            {
                if (!nod.Contains(key) || !(tr.GetObject(nod.GetAt(key), OpenMode.ForRead) is DBDictionary d)) continue;
                foreach (DBDictionaryEntry e in d)
                {
                    var o = tr.GetObject(e.Value, OpenMode.ForRead);
                    if (o is RasterImageDef img && Full(img.SourceFileName) is string a) { img.UpgradeOpen(); img.SourceFileName = a; }
                    else if (o is UnderlayDefinition un && Full(un.SourceFileName) is string c) { un.UpgradeOpen(); un.SourceFileName = c; }
                }
            }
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
