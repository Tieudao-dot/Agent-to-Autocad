using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;
using ClaudeCAD.Plugin.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin
{
    /// <summary>
    /// CLAUDECHATSELFTEST: exercises, inside the real AutoCAD, the parts that cannot be tested on CI
    /// (off-screen picture, undo group, database events, snapshot, version copy, read-only tab,
    /// layer / name lists, assistant connection, AutoCAD's palette theme, status bar icon, compact mode,
    /// the right build for this AutoCAD) on a NEW temporary drawing — the user's drawings are not touched,
    /// and the last step checks exactly that. Writes a ✓/✗ report to the log folder and opens it.
    /// Every step is isolated: one that fails (or throws) never stops the ones after it.
    /// </summary>
    public static class SelfTest
    {
        private sealed class Step
        {
            public string Name;
            public bool Ok;
            /// <summary>Không chạy được trên máy này (vd. tính năng đang tắt): không tính là lỗi, báo cáo ghi "–".</summary>
            public bool Skipped;
            public string Detail;
            public long Ms;
        }

        public static string Run()
        {
            var steps = new List<Step>();
            var dm = AcApp.DocumentManager;
            var original = dm.MdiActiveDocument;
            CleanOldRuns();
            var dir = Path.Combine(Path.GetTempPath(), "ClaudeCAD-selftest-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
            Directory.CreateDirectory(dir);
            var dwg = Path.Combine(dir, "selftest.dwg");
            Document doc = null;
            Document versionDoc = null;
            var handles = new List<string>();

            // what the user's drawing looks like before anything happens (compared again at the very end)
            DrawingState before = null;
            try { before = DrawingState.Of(original); } catch (Exception ex) { Logger.Warn("selftest: drawing state not read: " + ex.Message); }

            // a step whose verdict (✓ / ✗ + why) comes from a rule instead of an exception
            void Check(string name, Func<SelfTestRules.Verdict> check)
            {
                var sw = Stopwatch.StartNew();
                var st = new Step { Name = name };
                try
                {
                    var v = check();
                    st.Ok = v.Ok;
                    st.Skipped = !v.Ok && SelfTestRules.IsNotRun(v.Detail);
                    st.Detail = v.Detail;
                }
                catch (Exception ex)
                {
                    st.Ok = false;
                    st.Detail = ErrorText.Reason(ex) + " [" + ex.GetType().Name + "]";
                    Logger.Error("selftest: " + name, ex);
                }
                st.Ms = sw.ElapsedMilliseconds;
                steps.Add(st);
            }

            // steps taken from the controller: a throw there must not lose the steps already done
            void Collect(string what, Func<List<(string name, bool ok, string detail)>> source)
            {
                try
                {
                    foreach (var (name, ok, detail) in source())
                        steps.Add(new Step { Name = name, Ok = ok, Skipped = !ok && SelfTestRules.IsNotRun(detail), Detail = detail });
                }
                catch (Exception ex)
                {
                    Logger.Error("selftest: " + what, ex);
                    steps.Add(new Step { Name = what, Ok = false, Detail = ErrorText.Reason(ex) + " [" + ex.GetType().Name + "]" });
                }
            }

            void Do(string name, Func<string> action)
            {
                var sw = Stopwatch.StartNew();
                var st = new Step { Name = name };
                try
                {
                    st.Detail = action() ?? "";
                    st.Ok = true;
                }
                catch (Exception ex)
                {
                    st.Ok = false;
                    st.Detail = ErrorText.Reason(ex) + " [" + ex.GetType().Name + "]";
                    Logger.Error("selftest: " + name, ex);
                }
                st.Ms = sw.ElapsedMilliseconds;
                steps.Add(st);
            }

            // "Thư mục làm việc" (feedback 0.9.18): đọc, chặn, phạm vi, tìm kiếm, bộ quy tắc, rà soát, một luồng trọn vẹn — trên một dự án
            // mẫu dựng trong thư mục người dùng (không dùng %TEMP%: vùng đó bị chặn làm thư mục làm việc). Không đụng dự án thật, không bật / tắt cổng.
            void FolderChecks()
            {
                try
                {
                    foreach (var f in FolderSelfTest.Run(new FolderSelfTest.Options()))
                        steps.Add(new Step { Name = "Thư mục làm việc · " + f.Group + " · " + f.Name, Ok = f.Ok, Skipped = f.Skipped, Detail = f.Detail, Ms = f.Ms });
                }
                catch (Exception ex)
                {
                    Logger.Error("selftest: Thư mục làm việc", ex);
                    steps.Add(new Step { Name = "Thư mục làm việc", Ok = false, Detail = ErrorText.Reason(ex) + " [" + ex.GetType().Name + "]" });
                }
            }

            Do("Phiên bản AutoCAD / plugin", () => DrawingService.BuildInfo);

            Do("Tạo bản vẽ thử (không đụng bản vẽ của cậu)", () =>
            {
                try { doc = DocumentCollectionExtension.Add(dm, "acadiso.dwt"); }
                catch { doc = DocumentCollectionExtension.Add(dm, "acad.dwt"); }
                dm.MdiActiveDocument = doc;
                return Path.GetFileName(doc.Name);
            });
            if (doc == null)
            {
                // no test drawing: the checks that need none still run
                FolderChecks();
                UiChecks(Check, Collect);
                return Report(steps, dir);
            }

            Do("Vẽ bằng API (khóa bản vẽ + transaction)", () =>
            {
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var db = doc.Database;
                    var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
                    var layer = new LayerTableRecord { Name = "CC-SELFTEST" };
                    lt.Add(layer);
                    tr.AddNewlyCreatedDBObject(layer, true);
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    var ents = new Entity[]
                    {
                        new Line(new Point3d(0, 0, 0), new Point3d(4000, 0, 0)) { Layer = "CC-SELFTEST" },
                        new Circle(new Point3d(2000, 1500, 0), Vector3d.ZAxis, 500) { Layer = "CC-SELFTEST" },
                        new DBText { Position = new Point3d(0, 2500, 0), Height = 250, TextString = "ClaudeCAD tự kiểm tra", Layer = "CC-SELFTEST" },
                    };
                    foreach (var e in ents)
                    {
                        ms.AppendEntity(e);
                        tr.AddNewlyCreatedDBObject(e, true);
                        handles.Add(e.Handle.ToString());
                    }
                    tr.Commit();
                }
                return $"3 đối tượng: {string.Join(", ", handles)}";
            });

            Do("Lưu bản vẽ thử", () =>
            {
                using (doc.LockDocument()) doc.Database.SaveAs(dwg, DwgVersion.Current);
                return dwg;
            });

            // "Bản vẽ gốc": đọc lại bản vẽ thử vừa lưu bằng đúng đường của folder_cad_profile (database phụ, chỉ đọc)
            Check("Đọc bản vẽ gốc (DWG trong thư mục dự án, chỉ đọc)", () =>
            {
                if (!File.Exists(dwg)) return new SelfTestRules.Verdict(false, "chưa có bản vẽ thử để đọc");
                long before = new FileInfo(dwg).LastWriteTimeUtc.Ticks;
                var cad = FolderCadTools.ReadCad(dwg);
                var profile = CadProfile.Build(cad);
                bool unchanged = new FileInfo(dwg).LastWriteTimeUtc.Ticks == before;
                var lines = cad.Entities.FindAll(e => e.Layer == "CC-SELFTEST");
                bool ok = lines.Count == 3
                          && lines.Exists(e => e.Type == "LINE" && Math.Abs(e.Length - 4000) < 1e-6)
                          && lines.Exists(e => e.Type == "CIRCLE" && Math.Abs(e.Radius - 500) < 1e-6)
                          && lines.Exists(e => e.Type == "TEXT" && e.Text == "ClaudeCAD tự kiểm tra")
                          && cad.Layers.Exists(l => l.Name == "CC-SELFTEST") && unchanged;
                string detail = $"{cad.Total} đối tượng, {cad.Layers.Count} layer, đơn vị {profile["units"]}" + (unchanged ? ", file không đổi" : ", FILE BỊ ĐỔI");
                return new SelfTestRules.Verdict(ok, ok ? detail : "đọc sai: " + detail);
            });

            // FB-3: bộ quy tắc dự án — lưu / đọc lại, kiểm một hành lang mẫu theo quy tắc, xuất bản xem .docx / .pdf / .md rồi đọc lại
            Check("Bộ quy tắc: lưu, kiểm hành lang mẫu, xuất file .docx / .pdf / .md", () =>
            {
                string proj = Path.Combine(dir, "du-an-thu");
                var set = new RuleSet { Id = RuleLogic.NewId(), Name = "Quy tắc tự kiểm" };
                var rule = new Rule { Id = RuleLogic.NewId(), Object = "hành lang thoát nạn", Param = "chiều rộng", Op = ">=", Value = 1.4, Unit = "m", Source = "tự kiểm" };
                rule.Layers.Add("A-WALL");
                set.Rules.Add(rule);
                var store = new RuleStore(proj);
                store.Save(set);
                bool stored = store.Get(set.Id)?.Rules.Count == 1;
                VShape L(string h, double y) => new VShape { Handle = h, Layer = "A-WALL", Type = "LINE", Pts = { new[] { 0.0, y }, new[] { 10000.0, y } }, Min = new[] { 0.0, y }, Max = new[] { 10000.0, y } };
                var rep = RuleCheck.Run(new[] { L("1", 0), L("2", 200), L("3", 1400), L("4", 1600) }, set.Rules);
                bool caught = rep.Violations.Count == 1 && Math.Abs(rep.Violations[0].Measured - 1200) < 1;
                string folder = Path.Combine(proj, RuleExport.FolderName);
                var res = RuleExport.Write(folder, set, "Dự án thử", DateTime.Now, RuleExport.FindFont());
                string docx = RuleExport.FileOf(folder, res.BaseName, ".docx"), pdf = RuleExport.FileOf(folder, res.BaseName, ".pdf");
                bool docOk = docx != null && FolderReader.ReadFile(docx).Text.Contains("hành lang thoát nạn");
                bool pdfOk = pdf != null && FolderReader.ReadFile(pdf).Text.Contains("thoát");
                bool ok = stored && caught && docOk && pdfOk && RuleExport.FileOf(folder, res.BaseName, ".md") != null;
                string detail = $"lưu {(stored ? "được" : "LỖI")}, hành lang 1,2 m < 1,4 m {(caught ? "bị bắt" : "KHÔNG bị bắt")}, " +
                                $".docx {(docOk ? "đọc lại đúng" : "LỖI")}, .pdf {(pdfOk ? "đọc lại đúng tiếng Việt" : "LỖI" + (res.Note != null ? " (" + res.Note + ")" : ""))}";
                return new SelfTestRules.Verdict(ok, detail);
            });

            // "Bản vẽ gốc" G3: nền đơn vị mét gắn vào bản vẽ thử (mm) → tỷ lệ 1000; bắt điểm vào đường trong nền ra đúng tọa độ mm
            Check("Gắn bản vẽ gốc làm nền + bắt điểm trong nền (xref, đổi mét → mm)", () =>
            {
                string basePath = Path.Combine(dir, "nen-thu.dwg");
                using (var bdb = new Database(true, true))
                {
                    bdb.Insunits = UnitsValue.Meters;
                    using (var tr = bdb.TransactionManager.StartTransaction())
                    {
                        var bms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(bdb), OpenMode.ForWrite);
                        var ln = new Line(new Point3d(10, 20, 0), new Point3d(110, 20, 0));
                        bms.AppendEntity(ln);
                        tr.AddNewlyCreatedDBObject(ln, true);
                        tr.Commit();
                    }
                    bdb.SaveAs(basePath, DwgVersion.Current);
                }
                long baseTicks = new FileInfo(basePath).LastWriteTimeUtc.Ticks;
                VShape shape;
                double scale;
                ObjectId xid;
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var db = doc.Database;
                    xid = db.OverlayXref(basePath, "NEN-THU");
                    var xbtr = (BlockTableRecord)tr.GetObject(xid, OpenMode.ForRead);
                    int ins = 0;
                    try { ins = (int)xbtr.GetXrefDatabase(false).Insunits; } catch (Exception) { }
                    scale = BaseRef.UnitScale(ins, (int)db.Insunits, out _);
                    var br = new BlockReference(Point3d.Origin, xid) { ScaleFactors = new Scale3d(scale) };
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    ms.AppendEntity(br);
                    tr.AddNewlyCreatedDBObject(br, true);
                    tr.Commit();   // ghi xong mới đọc bên trong nền (như lệnh bắt điểm của lượt sau)
                }
                using (doc.LockDocument())
                {
                    var db = doc.Database;
                    string problem = null;
                    shape = null;
                    using (var tr = doc.TransactionManager.StartTransaction())
                    {
                        var xbtr = (BlockTableRecord)tr.GetObject(xid, OpenMode.ForRead);
                        // FB-30: gắn lại cùng file phải nhận ra nền này (bản vẽ thử chưa lưu qua AutoCAD, như bản vẽ mới của người dùng)
                        if (DrawingService.AttachedAs(tr, doc, db, basePath)?.Name != "NEN-THU")
                            problem = $"không nhận ra nền đã gắn (nạp từ {DrawingService.XrefFile(xbtr) ?? "?"}, ghi {xbtr.PathName})";
                        string lineHandle = null;
                        foreach (ObjectId id in xbtr) if (tr.GetObject(id, OpenMode.ForRead) is Line) { lineHandle = id.Handle.ToString(); break; }
                        if (lineHandle == null) problem = $"nền gắn vào nhưng không thấy đường bên trong (đã nạp: {!xbtr.IsUnloaded && xbtr.IsResolved})";
                        else shape = DrawingService.BaseShape(tr, db, BaseRef.Make("NEN-THU", lineHandle), "selftest");
                        tr.Commit();
                    }
                    db.DetachXref(xid);   // không giữ nền trong bản vẽ thử
                    if (problem != null) return new SelfTestRules.Verdict(false, problem);
                }
                var a = shape.Pts[0];
                var b = shape.Pts[shape.Pts.Count - 1];
                bool ok = Math.Abs(scale - 1000) < 1e-9 && Math.Abs(a[0] - 10000) < 1e-6 && Math.Abs(a[1] - 20000) < 1e-6 && Math.Abs(b[0] - 110000) < 1e-6
                          && new FileInfo(basePath).LastWriteTimeUtc.Ticks == baseTicks;
                string detail = $"tỷ lệ {scale}, đường trong nền ({a[0]:0}, {a[1]:0}) → ({b[0]:0}, {b[1]:0}) mm";
                return new SelfTestRules.Verdict(ok, ok ? detail + ", file nền không đổi" : "sai: " + detail);
            });

            Check("Tô hatch: chữ nhật, polyline, đường tròn, theo điểm; bản vẽ mm và inch (FB-26)", () =>
            {
                var (ok, all, failed) = DrawingService.HatchSelfTest(doc);
                return new SelfTestRules.Verdict(ok == all, $"{ok}/{all} cách tô được" + (failed.Length > 0 ? " · lỗi: " + failed : ""));
            });

            Do("Nhóm hoàn tác theo lượt (StartUndoMark / EndUndoMark)", () =>
            {
                var undo = new UndoScope();
                undo.EnsureStarted(doc);
                bool opened = undo.IsOpen;
                undo.End();
                if (!opened) throw new InvalidOperationException("không mở được nhóm hoàn tác (lượt chat sẽ cần nhiều lệnh U)");
                return "mở và đóng được";
            });

            Do("Sự kiện bản vẽ (ghi nhận sửa tay)", () =>
            {
                var key = DrawingHistory.KeyOf(doc) ?? ChatTranscript.KeyFor(dwg);
                DrawingHistory.Instance.Watch(doc);
                DrawingHistory.Instance.TakeManualChanges(doc, key, dwg, false, out _); // reset
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var id = Acad.IdFromHandle(doc.Database, handles[0]);
                    var line = (Line)tr.GetObject(id, OpenMode.ForWrite);
                    line.EndPoint = new Point3d(5000, 0, 0);
                    tr.Commit();
                }
                var report = DrawingHistory.Instance.TakeManualChanges(doc, key, dwg, true, out var shortText);
                if (report == null) throw new InvalidOperationException("sửa một đường thẳng nhưng không ghi nhận được");
                return shortText + " — " + report["text"];
            });

            Do("Biên bản (snapshot) sau lượt", () =>
            {
                var key = DrawingHistory.KeyOf(doc) ?? ChatTranscript.KeyFor(dwg);
                var sw = Stopwatch.StartNew();
                DrawingHistory.Instance.AfterTurn(doc, key, dwg);
                var file = DrawingHistory.LocalFile(key);
                if (!File.Exists(file)) throw new FileNotFoundException("không thấy file biên bản", file);
                var snap = DrawingSnapshot.FromBytes(File.ReadAllBytes(file));
                long bytes = new FileInfo(file).Length;       // đọc trước: Reset xóa file
                DrawingHistory.Instance.Reset(doc, key, dwg); // do not leave the test snapshot behind
                return $"{snap.Entries.Count} đối tượng, {bytes / 1024.0:0.0} KB trước khi xóa, {sw.ElapsedMilliseconds} ms";
            });

            // FB-10: đúng cảnh làm ra 137 đối tượng "sửa tay": tạo trang có hình, xóa trang, ghi biên bản
            Check("Xóa trang in rồi ghi biên bản: không sót đối tượng của trang đã xóa (FB-10)", () =>
            {
                var key = DrawingHistory.KeyOf(doc) ?? ChatTranscript.KeyFor(dwg);
                const string sheetName = "CC-SELFTEST-XOA";
                var lm = LayoutManager.Current;
                try
                {
                    DrawingHistory.Instance.AfterTurn(doc, key, dwg);
                    using (doc.LockDocument())
                    {
                        lm.CreateLayout(sheetName);
                        using (var tr = doc.TransactionManager.StartTransaction())
                        {
                            var lo = (Layout)tr.GetObject(lm.GetLayoutId(sheetName), OpenMode.ForRead);
                            var sheet = (BlockTableRecord)tr.GetObject(lo.BlockTableRecordId, OpenMode.ForWrite);
                            foreach (var e in new Entity[] { new Line(Point3d.Origin, new Point3d(400, 0, 0)), new DBText { Height = 5, TextString = "Tên trang", Position = new Point3d(10, 10, 0) }, new Circle(new Point3d(50, 50, 0), Vector3d.ZAxis, 10) })
                            {
                                sheet.AppendEntity(e);
                                tr.AddNewlyCreatedDBObject(e, true);
                            }
                            tr.Commit();
                        }
                    }
                    DrawingHistory.Instance.AfterTurn(doc, key, dwg);
                    int with = DrawingSnapshot.FromBytes(File.ReadAllBytes(DrawingHistory.LocalFile(key))).Entries.Count;
                    using (doc.LockDocument()) lm.DeleteLayout(sheetName);
                    DrawingHistory.Instance.AfterTurn(doc, key, dwg);
                    var kept = DrawingSnapshot.FromBytes(File.ReadAllBytes(DrawingHistory.LocalFile(key)));
                    var now = DrawingHistory.Build(doc.Database, key, null);
                    var diff = SnapshotDiff.Compare(kept, now);
                    return new SelfTestRules.Verdict(diff.IsEmpty && with == kept.Entries.Count + 3,
                        $"có trang: {with} đối tượng, xóa trang: {kept.Entries.Count}, bản vẽ có {now.Entries.Count}" + (diff.IsEmpty ? "" : $"; lệch {diff.Items.Count} ({diff.Breakdown(kept, now)})"));
                }
                finally
                {
                    using (doc.LockDocument()) if (lm.LayoutExists(sheetName)) lm.DeleteLayout(sheetName);
                    DrawingHistory.Instance.Reset(doc, key, dwg);
                }
            });

            Do("Chụp ảnh bản vẽ ẩn (capture_view)", () =>
            {
                var r = Capture.Render(doc, new Point3d(-500, -500, 0), new Point3d(5500, 3500, 0), 800, "window");
                if (r.Png == null || r.Png.Length < 500) throw new InvalidOperationException("ảnh rỗng");
                File.WriteAllBytes(Path.Combine(dir, "capture.png"), r.Png);
                return $"{r.Width}×{r.Height}, {r.Png.Length / 1024.0:0.0} KB (ảnh: dòng «Ảnh chụp thử» bên dưới, hoặc capture.png trong thư mục thử)";
            });

            Check("Tờ mới có khung nhìn hiện hình (FB-1), chụp trang giấy (FB-2)", () =>
            {
                string before = LayoutManager.Current.CurrentLayout;
                var (ok, detail, png) = DrawingService.SheetSelfTest(doc, "CC-SELFTEST-TO");
                if (png != null) File.WriteAllBytes(Path.Combine(dir, "sheet.png"), png);
                bool back = LayoutManager.Current.CurrentLayout == before;
                return new SelfTestRules.Verdict(ok && back, detail + (back ? "" : $"; tab đang mở bị đổi thành '{LayoutManager.Current.CurrentLayout}'") + " (ảnh: sheet.png trong thư mục thử)");
            });

            Do("Danh sách layer / tên cho @", () =>
            {
                var rows = Interaction.LayerRows(doc);
                var names = Interaction.DrawingNames(doc);
                var test = rows.FirstOrDefault(r => r.Name == "CC-SELFTEST");
                if (test == null || test.Count != 3) throw new InvalidOperationException($"layer CC-SELFTEST đếm {(test == null ? "không thấy" : test.Count.ToString())}, cần 3");
                return $"{rows.Count} layer, {names.Count} tên";
            });

            string versionFile = Path.Combine(dir, "version-copy.dwg");
            Do("Bản sao phiên bản (Wblock + SaveAs)", () =>
            {
                using (doc.LockDocument())
                using (var copy = doc.Database.Wblock())
                    copy.SaveAs(versionFile, DwgVersion.Current);
                return $"{new FileInfo(versionFile).Length / 1024.0:0.0} KB";
            });

            Do("Mở phiên bản trong tab chỉ xem rồi đóng", () =>
            {
                versionDoc = DocumentCollectionExtension.Open(dm, versionFile, true);
                bool readOnly = versionDoc.IsReadOnly;
                DocumentExtension.CloseAndDiscard(versionDoc);
                versionDoc = null;
                dm.MdiActiveDocument = doc;
                return readOnly ? "mở chỉ xem, đóng được" : "mở được nhưng không ở chế độ chỉ xem";
            });

            Do("Đọc đối tượng trong block lồng nhau và trên trang in (kiểm theo bộ quy tắc)", () =>
            {
                using (doc.LockDocument())
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    var bt = (BlockTable)tr.GetObject(doc.Database.BlockTableId, OpenMode.ForWrite);
                    ObjectId Def(string name, Point3d origin, Entity inside)
                    {
                        var b = new BlockTableRecord { Name = name, Origin = origin };
                        var id = bt.Add(b);
                        tr.AddNewlyCreatedDBObject(b, true);
                        b.AppendEntity(inside);
                        tr.AddNewlyCreatedDBObject(inside, true);
                        return id;
                    }
                    // gốc block không ở 0,0; chèn tỷ lệ 2 trong block khác; block ngoài xoay 90 độ
                    var inner = Def("CC-ST-TRONG", new Point3d(50, 0, 0), new Circle(new Point3d(50, 0, 0), Vector3d.ZAxis, 100));
                    var outer = Def("CC-ST-NGOAI", Point3d.Origin, new BlockReference(new Point3d(1000, 0, 0), inner) { ScaleFactors = new Scale3d(2) });
                    void Put(ObjectId owner, Entity e) { ((BlockTableRecord)tr.GetObject(owner, OpenMode.ForWrite)).AppendEntity(e); tr.AddNewlyCreatedDBObject(e, true); }
                    Put(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), new BlockReference(new Point3d(10000, 0, 0), outer) { Rotation = Math.PI / 2 });
                    Put(SymbolUtilityServices.GetBlockPaperSpaceId(doc.Database), new DBText { Position = new Point3d(10, 10, 0), Height = 2.5, TextString = "CC-ST-TRANG" });
                    tr.Commit();
                }
                var read = DrawingReader.Read(doc, null, 1000);
                if (read.Error != null) throw new InvalidOperationException(read.Error);
                var c = read.Shapes.FirstOrDefault(s => s.Type == "CIRCLE" && s.Parent != null) ?? throw new InvalidOperationException("không thấy hình tròn trong block lồng nhau");
                if (Math.Abs(c.Center[0] - 10000) > 0.01 || Math.Abs(c.Center[1] - 1000) > 0.01 || Math.Abs(c.Radius - 200) > 0.01)
                    throw new InvalidOperationException($"hình tròn trong block ở ({c.Center[0]:0.##}, {c.Center[1]:0.##}) bán kính {c.Radius:0.##}, cần (10000, 1000) bán kính 200");
                var t = read.Shapes.FirstOrDefault(s => s.Text == "CC-ST-TRANG" && s.Layout != null) ?? throw new InvalidOperationException("không thấy chữ trên trang in");
                return $"{read.Shapes.Count} đối tượng, hình tròn {c.Place}, chữ trên layout {t.Layout}";
            });

            // FB-10: 137 đối tượng bị báo "sửa tay" sau khi mở lại file. Bài này cho câu trả lời trên AutoCAD thật: không sửa gì thì phải là 0,
            // và nói luôn khung bao của bao nhiêu đối tượng bị tính lại khác đi khi mở (thứ bản 0.9.18 đem so)
            Check("Lưu, mở lại không sửa gì → 0 đối tượng \"sửa tay\" (FB-10)", () =>
            {
                using (doc.LockDocument()) AddRoundTripObjects(doc);
                var before = DrawingHistory.Build(doc.Database, "selftest", null);
                var boxes = DrawingHistory.ExtentsOf(doc.Database);
                string file = Path.Combine(dir, "mo-lai.dwg");
                using (doc.LockDocument())
                using (var copy = doc.Database.Wblock()) { }   // như lúc chụp phiên bản: không được làm đổi bản vẽ
                using (doc.LockDocument()) doc.Database.SaveAs(file, DwgVersion.Current);
                before = DrawingSnapshot.FromBytes(before.ToBytes());   // qua file biên bản như thật
                versionDoc = DocumentCollectionExtension.Open(dm, file, true);
                SnapshotDiff diff;
                DrawingSnapshot now;
                Dictionary<string, (string type, string box)> reopened;
                try
                {
                    now = DrawingHistory.Build(versionDoc.Database, "selftest", null);
                    reopened = DrawingHistory.ExtentsOf(versionDoc.Database);
                    diff = SnapshotDiff.Compare(before, now);
                }
                finally
                {
                    DocumentExtension.CloseAndDiscard(versionDoc);
                    versionDoc = null;
                    dm.MdiActiveDocument = doc;
                }
                var moved = boxes.Where(b => reopened.TryGetValue(b.Key, out var x) && x.box != b.Value.box).GroupBy(b => b.Value.type).Select(g => g.Key + " " + g.Count()).ToList();
                string detail = $"{before.Entries.Count} đối tượng, báo sửa tay {diff.Items.Count}" + (diff.Items.Count > 0 ? " (" + diff.Breakdown(before, now) + ")" : "")
                                + $" · khung bao khác sau khi mở lại: {(moved.Count == 0 ? "không có" : string.Join(", ", moved))}";
                return new SelfTestRules.Verdict(before.Entries.Count > 10 && diff.IsEmpty, detail);
            });

            Do("Phím tắt Ctrl+Shift+Space", () => PluginApp.HotkeyEnabled ? "đã bật (thử bấm sau khi test xong)" : "đang tắt trong ⚙");

            FolderChecks();
            UiChecks(Check, Collect);

            // clean up: close the test drawing, back to the user's drawing
            try { if (versionDoc != null && !versionDoc.IsDisposed) DocumentExtension.CloseAndDiscard(versionDoc); } catch { }
            try { if (doc != null && !doc.IsDisposed) DocumentExtension.CloseAndDiscard(doc); } catch (Exception ex) { Logger.Warn("selftest: close failed: " + ex.Message); }
            try { if (original != null && !original.IsDisposed) dm.MdiActiveDocument = original; } catch { }

            if (before != null)
            {
                var testDoc = doc;
                Check("Bản vẽ của cậu không bị đụng tới", () =>
                {
                    if (testDoc != null && !testDoc.IsDisposed)
                        return new SelfTestRules.Verdict(false, "bản vẽ tạm chưa đóng được — đóng tab đó, chọn không lưu");
                    if ((original == null || original.IsDisposed) && before.Count == 0 && before.Dbmod == 0)
                        return new SelfTestRules.Verdict(true, "bản vẽ trống chưa đụng tới: AutoCAD tự đóng khi mở bản vẽ khác, không mất gì");
                    if (original == null || original.IsDisposed)
                        return new SelfTestRules.Verdict(false, "bản vẽ đang mở lúc bắt đầu đã bị đóng trong lúc kiểm tra");
                    var after = DrawingState.Of(original);
                    var created = NewObjects(original.Database, before.Seed, after.Seed, out var variables);
                    var v = SelfTestRules.CheckUntouched(before.Name, before.Handseed, after.Handseed, before.Count, after.Count, before.Dbmod, after.Dbmod,
                        created, variables);
                    // lỗi thật vẫn là lỗi: chỉ nhắc chạy lại, vì lúc mới mở AutoCAD còn tự tạo đối tượng
                    if (!v.Ok && SelfTestRules.StillStarting(Uptime())) v.Detail += " — AutoCAD vừa mở, chạy lại sau một phút để chắc";
                    return v;
                });
            }
            return Report(steps, dir);
        }

        /// <summary>
        /// The checks that need no drawing: the right build for this AutoCAD, AutoCAD's palette theme, the
        /// status bar icon, then what the controller knows (styles, compact mode, queue, skills, connection).
        /// </summary>
        private static void UiChecks(Action<string, Func<SelfTestRules.Verdict>> check,
            Action<string, Func<List<(string name, bool ok, string detail)>>> collect)
        {
            check("Bản plugin đúng với đời AutoCAD", () =>
            {
                var asm = typeof(SelfTest).Assembly;
                string framework = asm.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;
                string path = "";
                try { path = asm.Location; } catch { }
                var acad = AcApp.Version;
                return SelfTestRules.CheckBuild(acad.Major, acad.Minor, framework, Environment.Version.Major, path);
            });

            void Settled(string name, Func<SelfTestRules.Verdict> verdict) => check(name, () => SelfTestRules.WhenSettled(verdict(), Uptime()));

            Settled("Theme palette của AutoCAD (màu + font cho khung chat)", () =>
            {
                var info = AcadTheme.Read();
                bool variableDark = Theme.AutoCadIsDark();
                if (info == null)
                    return SelfTestRules.CheckTheme(false, null, variableDark, 0, AcadTheme.ColorCount, null, 0, 0, AcadTheme.IsSubscribed);
                double contrast = 0;
                if (info.Brushes.TryGetValue(Theme.Fg, out var fg) && info.Brushes.TryGetValue(Theme.PanelBg, out var bg)
                    && fg is System.Windows.Media.SolidColorBrush f && bg is System.Windows.Media.SolidColorBrush b)
                    contrast = SelfTestRules.Contrast(f.Color.R, f.Color.G, f.Color.B, b.Color.R, b.Color.G, b.Color.B);
                return SelfTestRules.CheckTheme(true, info.IsDark, variableDark, info.Brushes.Count, AcadTheme.ColorCount,
                    info.Font?.Source, info.FontSize, contrast, AcadTheme.IsSubscribed);
            });

            Settled("Icon ClaudeCAD trên thanh trạng thái", StatusTray.SelfCheck);

            collect("Kiểm tra khung chat", () => PluginApp.Controller.UiSelfChecks());
            collect("Kiểm tra kết nối", () => PluginApp.Controller.Diagnostics());
        }

        /// <summary>Chữ (canh giữa, canh phải), kích thước, bảng, chữ trên trang chưa mở…: những thứ AutoCAD tính lại khi mở file.</summary>
        private static void AddRoundTripObjects(Document doc)
        {
            var db = doc.Database;
            using (var tr = doc.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                void Put(BlockTableRecord space, Entity e) { e.SetDatabaseDefaults(db); space.AppendEntity(e); tr.AddNewlyCreatedDBObject(e, true); }
                foreach (var j in new[] { AttachmentPoint.BaseLeft, AttachmentPoint.MiddleCenter, AttachmentPoint.BaseRight })
                {
                    var t = new DBText { Height = 250, TextString = "Phòng khách " + j };
                    Put(ms, t);
                    t.Justify = j;
                    if (j == AttachmentPoint.BaseLeft) t.Position = new Point3d(30000, 0, 0); else t.AlignmentPoint = new Point3d(30000, 1000 * (int)j, 0);
                    t.AdjustAlignment(db);
                }
                Put(ms, new MText { Location = new Point3d(30000, 9000, 0), TextHeight = 200, Width = 3000, Contents = "Ghi chú nhiều dòng\\P{\\fArial;dòng hai: 1,4 m}" });
                Put(ms, new RotatedDimension(0, new Point3d(30000, 12000, 0), new Point3d(33333.335, 12000, 0), new Point3d(31000, 12800, 0), "", db.Dimstyle));
                Put(ms, new AlignedDimension(new Point3d(30000, 14000, 0), new Point3d(33000, 15000, 0), new Point3d(31000, 15500, 0), "", db.Dimstyle));
                Put(ms, new RadialDimension(new Point3d(36000, 14000, 0), new Point3d(36500, 14000, 0), 300, "", db.Dimstyle));
                Put(ms, Acad.MakePolyline(new List<double[]> { new[] { 30000.0, 17000 }, new[] { 31000.125, 17000 }, new[] { 31000.125, 18000.005 } }, true));
                var table = new Table { TableStyle = db.Tablestyle, Position = new Point3d(36000, 9000, 0) };
                table.SetSize(3, 2);
                Put(ms, table);
                for (int r = 0; r < 3; r++) for (int c = 0; c < 2; c++) table.Cells[r, c].TextString = $"Ô {r + 1}.{c + 1}";
                table.GenerateLayout();
                // mọi trang giấy, kể cả trang chưa mở lần nào
                foreach (DBDictionaryEntry e in (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead))
                {
                    var lo = (Layout)tr.GetObject(e.Value, OpenMode.ForRead);
                    if (lo.ModelType) continue;
                    var sheet = (BlockTableRecord)tr.GetObject(lo.BlockTableRecordId, OpenMode.ForWrite);
                    var t = new DBText { Height = 5, TextString = "Tên trang " + lo.LayoutName };
                    Put(sheet, t);
                    t.Justify = AttachmentPoint.MiddleCenter;
                    t.AlignmentPoint = new Point3d(100, 20, 0);
                    t.AdjustAlignment(db);
                    Put(sheet, new RotatedDimension(0, new Point3d(20, 50, 0), new Point3d(120, 50, 0), new Point3d(60, 60, 0), "", db.Dimstyle));
                }
                tr.Commit();
            }
        }

        /// <summary>FB-9: handle mới trong bản vẽ của người dùng thuộc về cái gì. null = không tra được.</summary>
        private static List<string> NewObjects(Database db, long from, long to, out List<string> variables)
        {
            variables = new List<string>();
            try
            {
                var res = new List<string>();
                if (to <= from) return res;
                if (to - from > 1000) return null;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
                    var vars = nod.Contains("AcDbVariableDictionary") ? nod.GetAt("AcDbVariableDictionary") : ObjectId.Null;
                    for (long h = from; h < to; h++)
                    {
                        if (!db.TryGetObjectId(new Handle(h), out var id) || id.IsNull || id.IsErased) continue;
                        var o = tr.GetObject(id, OpenMode.ForRead);
                        if (o.GetRXClass().Name == "AcDbDictionaryVar" && !vars.IsNull && o.OwnerId == vars)
                        {
                            variables.Add(((DBDictionary)tr.GetObject(vars, OpenMode.ForRead)).NameAt(id));
                            continue;
                        }
                        string name = o is SymbolTableRecord rec ? " \"" + rec.Name + "\"" : "";
                        string owner = o.OwnerId.IsNull ? "" : " trong " + tr.GetObject(o.OwnerId, OpenMode.ForRead).GetRXClass().Name;
                        res.Add($"{h:X} {o.GetRXClass().Name}{name}{owner}");
                    }
                    tr.Commit();
                }
                return res;
            }
            catch (Exception ex) { Logger.Warn("selftest: new handles not read: " + ex.Message); return null; }
        }

        /// <summary>What must not change in the user's drawing while the test runs on another one.</summary>
        private sealed class DrawingState
        {
            public string Name;
            public string Handseed;
            public long Seed;
            public long Count = -1;
            public int Dbmod = -1;

            public static DrawingState Of(Document d)
            {
                if (d == null || d.IsDisposed) return null;
                var db = d.Database;
                var s = new DrawingState { Name = d.Name, Handseed = db.Handseed.ToString(), Seed = db.Handseed.Value };
                try
                {
                    // ids only, nothing is opened for write: model space and every layout
                    long n = 0;
                    using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                    {
                        var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                        foreach (ObjectId id in bt)
                        {
                            var btr = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                            if (!btr.IsLayout) continue;
                            foreach (ObjectId _ in btr) n++;
                        }
                        tr.Commit();
                    }
                    s.Count = n;
                }
                catch (Exception ex) { Logger.Warn("selftest: objects not counted: " + ex.Message); }
                try
                {
                    // DBMOD belongs to the active drawing: only readable while this one is in front
                    if (AcApp.DocumentManager.MdiActiveDocument == d) s.Dbmod = Convert.ToInt32(AcApp.GetSystemVariable("DBMOD"), CultureInfo.InvariantCulture);
                }
                catch { }
                return s;
            }
        }

        /// <summary>Số giây từ lúc AutoCAD mở; không đọc được thì coi như đã lâu.</summary>
        private static double Uptime()
        {
            try { return (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalSeconds; }
            catch { return double.MaxValue; }
        }

        /// <summary>Test folders of earlier runs (kept when something failed) older than a week.</summary>
        private static void CleanOldRuns()
        {
            try
            {
                foreach (var d in Directory.GetDirectories(Path.GetTempPath(), "ClaudeCAD-selftest-*"))
                    if (DateTime.Now - Directory.GetLastWriteTime(d) > TimeSpan.FromDays(7))
                        try { Directory.Delete(d, true); } catch { }
            }
            catch { }
        }

        private static string Report(List<Step> steps, string dir)
        {
            var sb = new StringBuilder();
            sb.AppendLine("ClaudeCAD — tự kiểm tra " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
            sb.AppendLine(new string('=', 60));
            foreach (var s in steps)
                sb.AppendLine($"{(s.Skipped ? "–" : s.Ok ? "✓" : "✗")} {s.Name}{(s.Ms > 0 ? $" ({s.Ms} ms)" : "")}: {s.Detail}");
            int bad = steps.Count(s => !s.Ok && !s.Skipped), skipped = steps.Count(s => s.Skipped);
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            sb.AppendLine(new string('=', 60));
            sb.AppendLine(bad == 0 ? "Tất cả đều đạt." : $"{bad} mục chưa đạt — gửi file này (và log CLAUDECHATLOG) cho người phát triển.");
            if (skipped > 0) sb.AppendLine($"{skipped} mục không chạy được trên máy này (dòng có dấu –, lý do ghi ở cuối dòng).");
            if (bad == 0)
            {
                // nothing to investigate: keep only the picture (next to the report), drop the test drawings
                try
                {
                    var png = Path.Combine(dir, "capture.png");
                    if (File.Exists(png))
                    {
                        Directory.CreateDirectory(Logger.LogDirectory);
                        var keep = Path.Combine(Logger.LogDirectory, "selftest-" + stamp + ".png");
                        File.Copy(png, keep, true);
                        sb.AppendLine("Ảnh chụp thử: " + keep);
                    }
                    Directory.Delete(dir, true);
                }
                catch (Exception ex) { Logger.Warn("selftest folder not removed: " + ex.Message); sb.AppendLine("Thư mục thử: " + dir); }
            }
            else sb.AppendLine("Thư mục thử (giữ lại để kiểm tra): " + dir);
            var file = Path.Combine(Logger.LogDirectory, "selftest-" + stamp + ".txt");
            try
            {
                Directory.CreateDirectory(Logger.LogDirectory);
                File.WriteAllText(file, sb.ToString(), new UTF8Encoding(true));
                Process.Start("notepad.exe", "\"" + file + "\"");
            }
            catch (Exception ex) { Logger.Warn("selftest report not written: " + ex.Message); }
            return $"{steps.Count - bad - skipped}/{steps.Count} mục đạt" + (skipped > 0 ? $", {skipped} mục không chạy" : "") + $". Báo cáo: {file}";
        }
    }
}
