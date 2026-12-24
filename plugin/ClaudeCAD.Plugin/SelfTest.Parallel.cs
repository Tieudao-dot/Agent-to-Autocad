using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;

namespace ClaudeCAD.Plugin
{
    // CLAUDECHATSELFTEST, phần làm việc song song (docs/spec-lam-viec-song-song.md mục 10): vẽ vào một bản vẽ tạm đang nằm sau một bản vẽ tạm khác.
    // Chỉ chạy ở bộ cài thử, nơi mỗi bản vẽ có một khung chat.
    public static partial class SelfTest
    {
        private static void ParallelChecks(Action<string, Func<SelfTestRules.Verdict>> check, DocumentCollection dm)
        {
            Document behind = null, front = null;
            var back = dm.MdiActiveDocument;
            var undo = new UndoScope();
            long start = 0, frontStart = 0;
            bool grouped = false;
            const int Drawn = 3;

            check("Song song: vẽ chữ, kích thước, hatch vào bản vẽ nằm sau", () =>
            {
                behind = NewDrawing(dm);
                front = NewDrawing(dm);
                dm.MdiActiveDocument = front;
                start = DrawingState.Of(behind).Count;
                frontStart = DrawingState.Of(front).Count;
                undo.EnsureStarted(behind);
                grouped = undo.IsOpen;
                string wrong = null;
                var before = HostApplicationServices.WorkingDatabase;
                HostApplicationServices.WorkingDatabase = behind.Database;
                try
                {
                    // hai lệnh riêng như một lượt thật: mỗi lệnh một lần khóa + transaction
                    using (behind.LockDocument())
                    using (var tr = behind.TransactionManager.StartTransaction())
                    {
                        var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(behind.Database), OpenMode.ForWrite);
                        var text = new DBText { Height = 250, TextString = "SONG SONG", HorizontalMode = TextHorizontalMode.TextCenter, AlignmentPoint = new Point3d(1000, 0, 0) };
                        ms.AppendEntity(text);
                        tr.AddNewlyCreatedDBObject(text, true);
                        text.AdjustAlignment(behind.Database);
                        if (!(text.Position.X < 900)) wrong = $"chữ căn giữa đặt sai chỗ (x = {text.Position.X:0.##}, phải nhỏ hơn 900)";
                        var dim = new RotatedDimension(0, Point3d.Origin, new Point3d(2000, 0, 0), new Point3d(0, 500, 0), "", behind.Database.Dimstyle);
                        ms.AppendEntity(dim);
                        tr.AddNewlyCreatedDBObject(dim, true);
                        dim.RecomputeDimensionBlock(true);
                        if (Math.Abs(dim.Measurement - 2000) > 1e-6 || dim.DimBlockId.IsNull) wrong = "kích thước chưa dựng được hình";
                        tr.Commit();
                    }
                    using (behind.LockDocument())
                    using (var tr = behind.TransactionManager.StartTransaction())
                    {
                        var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(behind.Database), OpenMode.ForWrite);
                        var hatch = new Hatch();
                        ms.AppendEntity(hatch);
                        tr.AddNewlyCreatedDBObject(hatch, true);
                        hatch.SetHatchPattern(HatchPatternType.PreDefined, "SOLID");
                        hatch.AppendLoop(HatchLoopTypes.Polyline,
                            new Point2dCollection { new Point2d(0, 1000), new Point2d(1000, 1000), new Point2d(1000, 2000), new Point2d(0, 2000), new Point2d(0, 1000) },
                            new DoubleCollection { 0, 0, 0, 0, 0 });
                        hatch.EvaluateHatch(true);
                        if (Math.Abs(hatch.Area - 1e6) > 1) wrong = $"hatch diện tích {hatch.Area:0.##}, cần 1000000";
                        tr.Commit();
                    }
                }
                finally
                {
                    HostApplicationServices.WorkingDatabase = before;
                    undo.End();
                }
                long added = DrawingState.Of(behind).Count - start, leaked = DrawingState.Of(front).Count - frontStart;
                if (leaked != 0) wrong = $"có {leaked} đối tượng rơi sang bản vẽ đứng trước";
                else if (added != Drawn) wrong = $"bản vẽ nằm sau thêm {added} đối tượng, cần {Drawn}";
                return new SelfTestRules.Verdict(wrong == null, wrong ?? $"{Drawn} đối tượng, bản vẽ đứng trước không đổi");
            });

            check("Song song: một lệnh U hoàn tác hết phần vẽ ở nền", () =>
            {
                if (behind == null || front == null) return new SelfTestRules.Verdict(false, "không có bản vẽ tạm");
                if (!grouped) return new SelfTestRules.Verdict(false, "không mở được nhóm hoàn tác ở bản vẽ nằm sau (lượt chạy nền sẽ cần nhiều lệnh U)");
                dm.MdiActiveDocument = behind;
                ((dynamic)behind.GetAcadDocument()).SendCommand("_.U ");
                return SelfTestRules.CheckOneUndo(Drawn, DrawingState.Of(behind).Count - start);
            });

            check("Song song: dấu trên thẻ file của AutoCAD", () =>
            {
                if (behind == null) return new SelfTestRules.Verdict(false, "không có bản vẽ tạm");
                string marked = FileTabMark.Apply(behind, "⏳"), plain = FileTabMark.Apply(behind, null);
                return new SelfTestRules.Verdict(plain == TabTitle.Strip(plain), $"tiêu đề đổi được: \"{marked}\" rồi trả lại \"{plain}\"");
            });

            foreach (var d in new[] { front, behind })
                try { if (d != null && !d.IsDisposed) DocumentExtension.CloseAndDiscard(d); }
                catch (Exception ex) { Logger.Warn("selftest: close failed: " + ex.Message); }
            try { if (back != null && !back.IsDisposed) dm.MdiActiveDocument = back; } catch (Exception) { }
        }

        private static Document NewDrawing(DocumentCollection dm)
        {
            try { return DocumentCollectionExtension.Add(dm, "acadiso.dwt"); }
            catch (Exception) { return DocumentCollectionExtension.Add(dm, "acad.dwt"); }
        }
    }
}
