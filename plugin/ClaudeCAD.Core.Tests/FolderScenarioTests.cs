using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>
    /// Kịch bản tổng thể "Thư mục làm việc" (19/12/2026): một dự án hai thư mục với file thật (Word, Excel có ngày, PDF có chữ,
    /// PDF scan, ảnh, bản vẽ, file bí mật), chạy đúng chuỗi tool Claude dùng, theo các mục R / T / U / V của
    /// docs/checklist-thu-that.md mà không cần AutoCAD. Phần cần AutoCAD (đọc DWG thật, xref, giao diện) nằm ở CI Windows +
    /// CLAUDECHATSELFTEST + thử thật.
    /// </summary>
    [Collection("FolderGate")]
    public class FolderScenarioTests : IDisposable
    {
        private readonly string _base, _docs, _dwgs;
        private List<string> _scope = new List<string>();
        private int _cadReads;
        private readonly FolderTools _tools;
        private readonly Dictionary<string, string> _attached = new Dictionary<string, string>();
        private readonly AttachedFileTools _attachedTools;
        private string _snapshotBefore;

        public FolderScenarioTests()
        {
            _base = FolderReaderTests.TestRoot("ccad-scn-");
            _docs = Path.Combine(_base, "TaiLieu");
            _dwgs = Path.Combine(_base, "BanVe");
            Directory.CreateDirectory(Path.Combine(_docs, "QuyChuan"));
            Directory.CreateDirectory(_dwgs);
            Docx(Path.Combine(_docs, "QuyChuan", "QCVN06.docx"),
                "Điều 3. Yêu cầu chung", "Hệ thống phòng cháy chữa cháy phải được kiểm tra định kỳ.",
                "Điều 4. Hành lang", "1. Chiều rộng hành lang thoát nạn không nhỏ hơn 1,4 m.");
            Xlsx(Path.Combine(_docs, "TienDo.xlsx"));
            Pdf(Path.Combine(_docs, "ThuyetMinh.pdf"), "Trang mot: tong quan du an", "Trang hai: he thong cap nuoc");
            Pdf(Path.Combine(_docs, "BanScan.pdf"), "", "");
            File.WriteAllBytes(Path.Combine(_docs, "phac-thao.png"), new byte[] { 0x89, 0x50, 0x4E, 0x47 });
            File.WriteAllText(Path.Combine(_docs, ".env"), "API_KEY=bi-mat");
            File.WriteAllText(Path.Combine(_docs, "chung-chi.pfx"), "x");
            File.WriteAllText(Path.Combine(_dwgs, "HaTang.dwg"), "AC1032 (giả: bộ đọc thật cần AutoCAD)");
            _snapshotBefore = Snapshot();

            _tools = new FolderTools(() => FolderSet.From(new[] { _docs, _dwgs }), path => new FolderImage { MediaType = "image/png", Base64 = "iVBO", Width = 640, Height = 480 }, () => _scope);
            _tools.CadReader = full => { _cadReads++; return Infra(); };
            _attachedTools = new AttachedFileTools(() => _attached);
        }

        public void Dispose()
        {
            FolderGate.Set(false);
            try { Directory.Delete(_base, true); } catch (IOException) { }
        }

        // ------------------------------------------------------------ file mẫu

        private static void Docx(string path, params string[] paragraphs)
        {
            using (var z = ZipFile.Open(path, ZipArchiveMode.Create))
            using (var w = new StreamWriter(z.CreateEntry("word/document.xml").Open(), new UTF8Encoding(false)))
                w.Write("<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>" +
                        string.Concat(paragraphs.Select(t => "<w:p><w:r><w:t>" + t + "</w:t></w:r></w:p>")) + "</w:body></w:document>");
        }

        private static void Xlsx(string path)
        {
            using (var z = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                void E(string n, string body) { using (var w = new StreamWriter(z.CreateEntry(n).Open(), new UTF8Encoding(false))) w.Write(body); }
                const string ns = "xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"";
                E("xl/workbook.xml", "<workbook " + ns + " xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>" +
                    "<sheet name=\"Tổng\" sheetId=\"1\" r:id=\"rId1\"/><sheet name=\"Lịch\" sheetId=\"2\" r:id=\"rId2\"/></sheets></workbook>");
                E("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Id=\"rId1\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Target=\"worksheets/sheet2.xml\"/></Relationships>");
                E("xl/styles.xml", "<styleSheet " + ns + "><cellXfs count=\"2\"><xf numFmtId=\"0\"/><xf numFmtId=\"14\"/></cellXfs></styleSheet>");
                E("xl/worksheets/sheet1.xml", "<worksheet " + ns + "><sheetData><row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>Hạng mục</t></is></c></row></sheetData></worksheet>");
                E("xl/worksheets/sheet2.xml", "<worksheet " + ns + "><sheetData>" +
                    "<row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>Đổ bê tông móng</t></is></c><c r=\"B1\" s=\"1\"><v>45000</v></c></row></sheetData></worksheet>");
            }
        }

        private static void Pdf(string path, params string[] pages)
        {
            var objs = new List<string> { "<</Type/Catalog/Pages 2 0 R>>" };
            int n = pages.Length;
            objs.Add("<</Type/Pages/Kids[" + string.Join(" ", Enumerable.Range(0, n).Select(i => (4 + i * 2) + " 0 R")) + "]/Count " + n + ">>");
            objs.Add("<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>");
            for (int i = 0; i < n; i++)
            {
                objs.Add("<</Type/Page/Parent 2 0 R/MediaBox[0 0 300 300]/Contents " + (5 + i * 2) + " 0 R/Resources<</Font<</F1 3 0 R>>>>>>");
                string s = pages[i].Length == 0 ? "0 0 10 10 re f" : "BT /F1 12 Tf 20 100 Td (" + pages[i] + ") Tj ET";
                objs.Add("<</Length " + s.Length + ">>\nstream\n" + s + "\nendstream");
            }
            var sb = new StringBuilder("%PDF-1.4\n");
            var offs = new List<int>();
            for (int i = 0; i < objs.Count; i++) { offs.Add(sb.Length); sb.Append(i + 1).Append(" 0 obj\n").Append(objs[i]).Append("\nendobj\n"); }
            int x = sb.Length;
            sb.Append("xref\n0 ").Append(objs.Count + 1).Append("\n0000000000 65535 f \n");
            foreach (var o in offs) sb.Append(o.ToString("D10")).Append(" 00000 n \n");
            sb.Append("trailer<</Size ").Append(objs.Count + 1).Append("/Root 1 0 R>>\nstartxref\n").Append(x).Append("\n%%EOF");
            File.WriteAllBytes(path, Encoding.ASCII.GetBytes(sb.ToString()));
        }

        private static CadDrawing Infra()
        {
            var d = new CadDrawing { InsUnits = 6 };
            d.Layers.Add(new CadLayer { Name = "C-ROAD-CL", Color = 1, Linetype = "CENTER" });
            d.Layers.Add(new CadLayer { Name = "C-TEXT", Color = 3 });
            d.Entities.Add(new CadEntity { Type = "POLYLINE", Layer = "C-ROAD-CL", Handle = "1A", P1 = new[] { 580000.0, 2320000.0 }, P2 = new[] { 580250.0, 2320000.0 }, Length = 250 });
            d.Entities.Add(new CadEntity { Type = "TEXT", Layer = "C-TEXT", Handle = "30", Text = "ĐƯỜNG D1", Height = 0.7, P1 = new[] { 580100.0, 2320001.0 } });
            d.Total = d.Entities.Count;
            return d;
        }

        private string Snapshot() => string.Join("|", Directory.GetFiles(_base, "*", SearchOption.AllDirectories).OrderBy(f => f)
            .Select(f => f + ":" + new FileInfo(f).Length + ":" + File.GetLastWriteTimeUtc(f).Ticks));

        private static Params P(string tool, params (string, object)[] kv)
        {
            var d = new Dictionary<string, object>();
            foreach (var (k, v) in kv) d[k] = v;
            return new Params(tool, d);
        }

        private Dictionary<string, object> Run(string tool, params (string, object)[] kv) => _tools.Run(tool, P(tool, kv));
        private static List<Dictionary<string, object>> Rows(object v) => ((List<object>)v).Cast<Dictionary<string, object>>().ToList();

        // ------------------------------------------------------------ kịch bản

        [Fact]
        public void R1_R9_T9b_GateOff_EveryFolderToolRefused_AttachedFilesStillWork()
        {
            FolderGate.Set(false);
            foreach (var t in FolderTools.Names)
                Assert.Equal("FOLDER_OFF", Assert.Throws<ToolException>(() => Run(t, ("path", "TaiLieu/TienDo.xlsx"), ("query", "be tong"))).Code);
            Assert.Equal("FOLDER_OFF", Assert.Throws<ToolException>(() => _tools.ResolveCadPath("BanVe/HaTang.dwg")).Code);

            // file đính kèm (gửi file) chạy cả khi Thư mục làm việc tắt, nhiều lượt liền
            _attached["TienDo.xlsx"] = Path.Combine(_docs, "TienDo.xlsx");
            for (int turn = 0; turn < 5; turn++)
            {
                _attachedTools.NewTurn();
                for (int i = 0; i < FileAttachments.MaxReadsPerTurn; i++)
                    Assert.Contains("Đổ bê tông móng", (string)_attachedTools.Run("attached_read", P("attached_read", ("name", "TienDo.xlsx"), ("sheet", "Lịch")))["text"]);
            }
        }

        [Fact]
        public void R3_R4_U1_ProjectOfTwoFolders_ListsBothWithKinds_HidesSecrets()
        {
            FolderGate.Set(true);
            var l = Run("folder_list");
            var files = Rows(l["files"]).ToDictionary(f => (string)f["path"], f => (string)f["kind"]);
            Assert.Equal("docx", files["TaiLieu/QuyChuan/QCVN06.docx"]);
            Assert.Equal("xlsx", files["TaiLieu/TienDo.xlsx"]);
            Assert.Equal("pdf", files["TaiLieu/ThuyetMinh.pdf"]);
            Assert.Equal("image", files["TaiLieu/phac-thao.png"]);
            Assert.Equal("cad", files["BanVe/HaTang.dwg"]);
            Assert.DoesNotContain(files.Keys, k => k.Contains(".env") || k.EndsWith(".pfx"));
            Assert.Contains("2 thư mục", (string)l["folders_note"]);
        }

        [Fact]
        public void R5_R6_U_ReadsEveryKind_ScanNotInvented_DatesAsDates()
        {
            FolderGate.Set(true);
            var word = Run("folder_read", ("path", "TaiLieu/QuyChuan/QCVN06.docx"));
            Assert.Contains("1,4 m", (string)word["text"]);
            Assert.Equal(FolderTools.DataNotice, word["data_notice"]);
            var sheet = Run("folder_read", ("path", "TaiLieu/TienDo.xlsx"), ("sheet", "Lịch"));
            Assert.Contains("Đổ bê tông móng | 15/03/2023", (string)sheet["text"]);           // ô ngày ra ngày, không ra 45000
            Assert.Equal(new List<object> { "Tổng", "Lịch" }, sheet["sheets"]);
            var page2 = Run("folder_read", ("path", "TaiLieu/ThuyetMinh.pdf"), ("page", 2.0));   // số trong JSON luôn là double
            Assert.Contains("he thong cap nuoc", (string)page2["text"]);
            Assert.DoesNotContain("tong quan", (string)page2["text"]);
            var scan = Run("folder_read", ("path", "TaiLieu/BanScan.pdf"));
            Assert.Equal(false, scan["readable"]);
            Assert.Contains("scan", (string)scan["reason"]);
            Assert.False(scan.ContainsKey("text"));
            var img = Run("folder_read", ("path", "TaiLieu/phac-thao.png"));
            Assert.Equal("iVBO", img["image_base64"]);
            var dwg = Assert.Throws<ToolException>(() => Run("folder_read", ("path", "BanVe/HaTang.dwg")));
            Assert.Contains("folder_cad_profile", dwg.Message);
            Assert.Throws<ToolException>(() => Run("folder_read", ("path", "TaiLieu/.env")));
        }

        [Fact]
        public void R7_PathEscapesAndBlockedRoots()
        {
            FolderGate.Set(true);
            foreach (var bad in new[] { "TaiLieu/../BanVe/HaTang.dwg", "../x.txt", "TaiLieu/../../x", "C:/Windows/win.ini", "/etc/passwd", "KhongCo/a.txt" })
                Assert.Throws<ToolException>(() => Run("folder_read", ("path", bad)));
            Assert.NotNull(FolderReader.CheckRoot(Path.GetPathRoot(_base)));
            Assert.Null(FolderReader.CheckRoot(_docs));
        }

        [Fact]
        public void R11_Scope_EnforcedOnListReadSearchAndCad()
        {
            FolderGate.Set(true);
            _scope = new List<string> { "TaiLieu/QuyChuan" };
            var files = Rows(Run("folder_list")["files"]).Select(f => (string)f["path"]).ToList();
            Assert.Equal(new[] { "TaiLieu/QuyChuan/QCVN06.docx" }, files.ToArray());
            Assert.Equal("OUT_OF_SCOPE", Assert.Throws<ToolException>(() => Run("folder_read", ("path", "TaiLieu/TienDo.xlsx"))).Code);
            Assert.Equal("OUT_OF_SCOPE", Assert.Throws<ToolException>(() => Run("folder_cad_profile", ("path", "BanVe/HaTang.dwg"))).Code);
            Assert.Equal("OUT_OF_SCOPE", Assert.Throws<ToolException>(() => _tools.ResolveCadPath("BanVe/HaTang.dwg")).Code);
            var hits = Rows(Run("folder_search", ("query", "be tong"))["hits"]);
            Assert.Empty(hits);                                                                 // "bê tông" chỉ có trong TienDo.xlsx (ngoài phạm vi)
            Assert.Equal(0, _cadReads);
        }

        [Fact]
        public void U2_U5_SearchWithoutAccents_FindsClauseAcrossProject()
        {
            FolderGate.Set(true);
            // lần đầu: chỉ mục chưa lập xong → tìm dự phòng, vẫn phải khớp không dấu và báo chỉ mục đang lập
            var r = Run("folder_search", ("query", "phong chay chua chay"));
            var hit = Rows(r["hits"]).First();
            if (r.ContainsKey("coverage")) Assert.Contains("không phân biệt dấu", (string)r["coverage"]);
            Assert.Equal("TaiLieu/QuyChuan/QCVN06.docx", hit["path"]);
            Assert.Equal(FolderTools.DataNotice, r["data_notice"]);
            var set = FolderSet.From(new[] { _docs, _dwgs });
            FolderIndex.For(_docs).UpdateNow();
            FolderIndex.For(_dwgs).UpdateNow();
            var res = FolderSearch.Run(set, new Abbreviations().Expand("hanh lang thoat nan"));
            var clause = res.Hits.Single();
            Assert.Equal("Điều 4 khoản 1", clause.Label);
            Assert.Equal("TaiLieu/QuyChuan/QCVN06.docx", clause.VPath);
            Assert.Contains(FolderIndex.For(_dwgs).Snapshot(), f => f.Path == "HaTang.dwg" && f.Status == "skip");   // bản vẽ không lập chỉ mục chữ
        }

        [Theory]
        [InlineData("Hệ thống phòng cháy chữa cháy", "phong chay chua chay", 9)]
        [InlineData("ĐƯỜNG D1 rộng 7 m", "duong d1", 0)]
        [InlineData("Đường ống cấp nước", "ĐUONG ONG", 0)]
        [InlineData("abc", "xyz", -1)]
        public void LooseSearch_IgnoresCaseAndVietnameseMarks_KeepsPositions(string text, string q, int at) =>
            Assert.Equal(at, FolderReader.IndexOfLoose(text, q, 0));

        [Fact]
        public void V_BaseDrawing_ProfileStandardAttachPath_AndRulesFromIt()
        {
            FolderGate.Set(true);
            var prof = Run("folder_cad_profile", ("path", "BanVe/HaTang.dwg"));
            Assert.Equal("m", prof["units"]);
            BaseStandardProposal shown = null;
            _tools.StandardProposed += p => shown = p;
            var std = Run("folder_cad_standard", ("path", "BanVe/HaTang.dwg"), ("scale", 200.0),
                ("layers", new List<object> { new Dictionary<string, object> { ["name"] = "C-ROAD-CL", ["purpose"] = "tim đường" } }),
                ("texts", new List<object> { new Dictionary<string, object> { ["height"] = 0.7, ["purpose"] = "Tên đường" } }));
            Assert.NotNull(shown);
            Assert.Contains("CHƯA áp dụng", (string)std["status"]);
            Assert.Equal(1, _cadReads);                                                         // hồ sơ + đề xuất: đọc bản vẽ một lần
            Assert.Equal(Path.Combine(_dwgs, "HaTang.dwg"), _tools.ResolveCadPath("BanVe/HaTang.dwg"));

            // chuẩn dự án đọc lại được; quy tắc cỡ chữ bắt được chữ sai cỡ trên bản vẽ mới
            var parsed = DrawingStandard.Parse(shown.Markdown, ProjectStandard.SourceName, new List<string>());
            Assert.Equal(3.5, parsed.Texts.Single().PaperMm);
            var rule = ProjectStandard.ToRules(shown).Single();
            var shapes = new List<VShape>
            {
                new VShape { Handle = "A1", Type = "TEXT", Layer = "C-TEXT", TextHeight = 700, Text = "đúng", Pts = { new[] { 0.0, 0.0 } }, Min = new[] { 0.0, 0.0 }, Max = new[] { 10.0, 1.0 }, OfTurn = true },
                new VShape { Handle = "A2", Type = "TEXT", Layer = "C-TEXT", TextHeight = 500, Text = "sai", Pts = { new[] { 0.0, 5.0 } }, Min = new[] { 0.0, 5.0 }, Max = new[] { 10.0, 6.0 }, OfTurn = true },
            };
            var rep = RuleCheck.Run(shapes, new[] { rule }, 1, 200);
            Assert.Equal("A2", rep.Violations.Single().Handles.Single());                       // 500 / 200 = 2,5 mm ≠ 3,5 mm
        }

        [Fact]
        public void TurnLimit_SharedAcrossAllFolderTools_ResetEachTurn()
        {
            FolderGate.Set(true);
            for (int i = 0; i < FolderTools.MaxCallsPerTurn; i++)
            {
                if (i % 3 == 0) Run("folder_list");
                else if (i % 3 == 1) Run("folder_read", ("path", "TaiLieu/TienDo.xlsx"));
                else _tools.ResolveCadPath("BanVe/HaTang.dwg");
            }
            Assert.Throws<ToolException>(() => Run("folder_cad_profile", ("path", "BanVe/HaTang.dwg")));
            _tools.NewTurn();
            Run("folder_list");
        }

        [Fact]
        public void R10_V7_V18_NothingInTheProjectIsEverWritten()
        {
            FolderGate.Set(true);
            Run("folder_list");
            foreach (var p in new[] { "TaiLieu/QuyChuan/QCVN06.docx", "TaiLieu/TienDo.xlsx", "TaiLieu/ThuyetMinh.pdf", "TaiLieu/BanScan.pdf", "TaiLieu/phac-thao.png" })
                Run("folder_read", ("path", p));
            Run("folder_search", ("query", "hanh lang"));
            Run("folder_cad_profile", ("path", "BanVe/HaTang.dwg"));
            Run("folder_cad_entities", ("path", "BanVe/HaTang.dwg"), ("layers", new List<object> { "C-ROAD-CL" }));
            _tools.ResolveCadPath("BanVe/HaTang.dwg");
            Assert.Equal(_snapshotBefore, Snapshot());
        }

        [Fact]
        public void R13_OldChatFolderBecomesSingleFolderProject_Once()
        {
            var store = new ProjectStore(Path.Combine(_base, "projects-store"));
            var a = store.ForSingleFolder(_docs);
            var b = store.ForSingleFolder(_docs);
            Assert.Equal(a.Id, b.Id);
            Assert.Equal("TaiLieu", a.Name);
            Assert.Equal(new[] { _docs }, a.Folders.ToArray());
            var t = ChatTranscript.FromJson("{\"version\":1,\"drawing_key\":\"k\",\"work_folder\":" + JsonCodec.Serialize(_docs) + ",\"work_scope\":[\"QuyChuan\"]}");
            Assert.Equal(_docs, t.WorkFolder);
            Assert.Equal(new[] { "QuyChuan" }, t.WorkScope.ToArray());
        }

        [Fact]
        public void DeletingAProject_KeepsFilesAndRuleFolder_DropsOnlyItsOwnData()
        {
            var store = new ProjectStore(Path.Combine(_base, "projects-store"));
            var a = store.Create("A", new[] { _docs, _dwgs });
            var b = store.Create("B", new[] { _dwgs + Path.DirectorySeparatorChar });
            var rules = ProjectRules.Of(store, a);
            var set = new RuleSet { Id = RuleLogic.NewId(), Name = "PCCC" };
            set.Rules.Add(new Rule { Id = "r", Object = "hành lang", Param = "chiều rộng", Op = ">=", Value = 1.4, Unit = "m" });
            rules.SaveBackup(set, "MAY", DateTime.UtcNow);
            Assert.Equal("PCCC", Assert.Single(rules.NotInFolder()).Name);   // chưa ghi sang thư mục: popup phải cảnh báo
            Directory.CreateDirectory(rules.WriteFolder);
            File.WriteAllText(ProjectRules.DataFile(rules.WriteFolder, "PCCC"), JsonCodec.Serialize(set.ToJson()));
            Assert.Empty(rules.NotInFolder());
            var before = Directory.GetFiles(_base, "*", SearchOption.AllDirectories).Where(f => !f.StartsWith(store.Directory)).OrderBy(f => f).ToList();

            Assert.Equal(new[] { _docs }, store.OnlyIn(a));                  // thư mục dự án B còn dùng: giữ chỉ mục
            store.Delete(a.Id);
            Assert.Null(store.Get(a.Id));
            Assert.Equal("B", Assert.Single(store.All()).Name);
            Assert.False(Directory.Exists(store.ProjectDir(a.Id)));
            Assert.Equal(before, Directory.GetFiles(_base, "*", SearchOption.AllDirectories).Where(f => !f.StartsWith(store.Directory)).OrderBy(f => f).ToList());
            store.Delete(a.Id);                                              // xóa lần nữa: không lỗi
        }

        [Fact]
        public void ChatOfADeletedProject_OpensWithoutIt_HistoryStays()
        {
            var store = new ProjectStore(Path.Combine(_base, "projects-store"));
            var p = store.Create("A", new[] { _docs });
            var t = new ChatTranscript { DrawingKey = "k", ProjectId = p.Id, RulesOff = { "r1" }, WorkScope = new List<string> { "x" }, Skills = new List<string> { "ve-mep" } };
            t.Entries.Add(new ChatEntry { Role = "user", Text = "vẽ" });
            string saved = t.ToJson();
            store.Delete(p.Id);
            var back = ChatTranscript.FromJson(saved);
            Assert.Null(store.Get(back.ProjectId));                          // chưa gắn dự án, không ném lỗi
            back.DetachProject();
            Assert.Null(back.ProjectId);
            Assert.Null(back.WorkScope);
            Assert.Empty(back.RulesOff);
            Assert.Equal(("vẽ", "ve-mep"), (back.Entries.Single().Text, back.Skills.Single()));
        }

        [Fact]
        public void ForgottenIndex_IsDeletedFromDisk_AndNotWrittenBack()
        {
            var x = FolderIndex.For(_docs);
            x.UpdateNow();
            Assert.True(File.Exists(x.StoreFile));
            FolderIndex.Forget(_docs);
            Assert.False(File.Exists(x.StoreFile));
            Assert.Null(FolderIndex.Peek(_docs));
            File.WriteAllText(Path.Combine(_docs, "moi.txt"), "chữ mới");
            x.UpdateNow();                                                   // lượt cập nhật còn dở của chỉ mục cũ
            Assert.False(File.Exists(x.StoreFile));
            FolderIndex.For(_docs).UpdateNow();                              // gắn lại thư mục sau này: lập chỉ mục lại bình thường
            Assert.True(File.Exists(x.StoreFile));
        }

        [Fact]
        public void Review1_HiddenAndDotFoldersAreUnreadableByTypedPath()
        {
            FolderGate.Set(true);
            Directory.CreateDirectory(Path.Combine(_docs, ".vscode"));
            File.WriteAllText(Path.Combine(_docs, ".vscode", "settings.json"), "{\"token\": \"x\"}");
            Directory.CreateDirectory(Path.Combine(_docs, ".git", "sub"));
            File.WriteAllText(Path.Combine(_docs, ".git", "sub", "a.txt"), "x");
            Assert.Throws<ToolException>(() => Run("folder_read", ("path", "TaiLieu/.vscode/settings.json")));
            Assert.Throws<ToolException>(() => Run("folder_read", ("path", "TaiLieu/.git/sub/a.txt")));
            Assert.Throws<ToolException>(() => Run("folder_list", ("sub", "TaiLieu/.git")));
            Assert.DoesNotContain(Rows(Run("folder_list")["files"]), f => ((string)f["path"]).Contains("/."));
        }

        [Fact]
        public void Review5_TrialBuildGateStaysOn_AndAThrowingListenerDoesNotBreakIt()
        {
            int calls = 0;
            Action bad = () => throw new InvalidOperationException("ui");
            Action good = () => calls++;
            FolderGate.Changed += bad;
            FolderGate.Changed += good;
            try
            {
                FolderGate.Set(true);
                Assert.True(FolderGate.Enabled);
                Assert.Equal(1, calls);                                                         // người nghe thứ hai vẫn được gọi
            }
            finally { FolderGate.Changed -= bad; FolderGate.Changed -= good; }
            Assert.False(FolderGate.ForcedOn);                                                  // ForceOn chỉ trong bộ cài thử (không gọi trong test: tĩnh, ảnh hưởng test khác)
        }

        [Fact]
        public void Review6_AttachRefusesDxf()
        {
            FolderGate.Set(true);
            File.WriteAllText(Path.Combine(_dwgs, "Cu.dxf"), "0\nSECTION");
            var ex = Assert.Throws<ToolException>(() => _tools.ResolveCadPath("BanVe/Cu.dxf"));
            Assert.Contains(".dwg", ex.Message);
        }

        [Fact]
        public void Review3_ScopeKeyIsSavedWithTheChat()
        {
            var t = new ChatTranscript { DrawingKey = "k", ProjectId = "p1", WorkScope = new List<string> { "TaiLieu/QuyChuan" }, WorkScopeKey = "a\nb" };
            var back = ChatTranscript.FromJson(t.ToJson());
            Assert.Equal("a\nb", back.WorkScopeKey);
            Assert.Null(ChatTranscript.FromJson(new ChatTranscript { DrawingKey = "k" }.ToJson()).WorkScopeKey);
        }
    
        // ------------------------------------------------------------ FB-5: mục lục + bộ quy tắc từ chat

        [Fact]
        public void FB5_Outline_OfOneFileAndOfTheProject()
        {
            FolderGate.Set(true);
            var r = Run("folder_outline", ("path", "TaiLieu/QuyChuan/QCVN06.docx"));
            Assert.Equal(2, r["entries"]);
            string toc = (string)r["outline"];
            Assert.Contains("Điều 3 — Yêu cầu chung", toc);
            Assert.Contains("Điều 4 — Hành lang", toc);
            Assert.DoesNotContain("khoản", toc);                                   // khoản không vào mục lục
            Assert.Equal(FolderTools.DataNotice, r["data_notice"]);
            // file không có tiêu đề: báo rõ, gợi ý folder_read
            var pdf = Run("folder_outline", ("path", "TaiLieu/ThuyetMinh.pdf"));
            Assert.Equal(0, pdf["entries"]);
            Assert.Contains("folder_read", (string)pdf["note"]);
            // phạm vi tick vẫn áp dụng
            _scope = new List<string> { "TaiLieu/ThuyetMinh.pdf" };
            Assert.Equal("OUT_OF_SCOPE", Assert.Throws<ToolException>(() => Run("folder_outline", ("path", "TaiLieu/QuyChuan/QCVN06.docx"))).Code);
            _scope = new List<string>();
            // cả dự án: chỉ các file đã lập chỉ mục
            foreach (var root in new[] { _docs, _dwgs }) FolderIndex.For(root).UpdateNow();
            var all = Run("folder_outline");
            var files = (List<object>)all["files"];
            Assert.Contains(files.Cast<Dictionary<string, object>>(), f => (string)f["path"] == "TaiLieu/QuyChuan/QCVN06.docx");
        }

        [Fact]
        public void FB5_ProposeRuleSet_ChecksRowsAndQuotesThenOpensTheReview()
        {
            FolderGate.Set(true);
            string name = null; List<Rule> got = null;
            _tools.RuleSetProposed += (n, rules) => { name = n; got = rules; };
            object Row(string obj, double v, string path, string text) => new Dictionary<string, object>
            {
                ["object"] = obj, ["param"] = "chiều rộng", ["op"] = ">=", ["value"] = v, ["unit"] = "m", ["kind"] = "measure",
                ["path"] = path, ["where"] = "Điều 4", ["text"] = text,
            };
            var r = Run("propose_rule_set", ("name", "PCCC tầng hầm"), ("rules", new List<object>
            {
                Row("hành lang thoát nạn", 1.4, "TaiLieu/QuyChuan/QCVN06.docx", "Chiều rộng hành lang thoát nạn không nhỏ hơn 1,4 m"),
                Row("cầu thang bộ", 1.2, "TaiLieu/QuyChuan/QCVN06.docx", "Chiều rộng vế thang bộ thoát nạn không nhỏ hơn 1,2 m"),   // bịa
                Row("cửa", 0.8, "Khac/khong-co.docx", "x"),                                                                              // ngoài dự án
            }));
            Assert.Equal("PCCC tầng hầm", name);
            Assert.Equal(2, got.Count);
            Assert.Null(got[0].Conflict);
            Assert.Equal("TaiLieu/QuyChuan/QCVN06.docx", got[0].SourcePath);
            Assert.Equal("TaiLieu/QuyChuan/QCVN06.docx · Điều 4", got[0].Source);
            Assert.Contains("không thấy câu này trong file nguồn", got[1].Conflict);
            Assert.Equal(2, r["rules"]);
            Assert.Contains("CHƯA lưu", (string)r["status"]);
            Assert.Single((List<object>)r["unverified"]);
            Assert.Single((List<object>)r["dropped"]);
            // tối đa 2 lần mỗi lượt
            Run("propose_rule_set", ("rules", new List<object> { Row("a", 1, "TaiLieu/QuyChuan/QCVN06.docx", "Chiều rộng hành lang") }));
            Assert.Throws<ToolException>(() => Run("propose_rule_set", ("rules", new List<object> { Row("a", 1, "TaiLieu/QuyChuan/QCVN06.docx", "x") })));
            _tools.NewTurn();
            Run("propose_rule_set", ("rules", new List<object> { Row("a", 1, "TaiLieu/QuyChuan/QCVN06.docx", "Chiều rộng hành lang") }));
        }

        [Fact]
        public void FB6_ConfirmDeviation_ShowsTheCardOrSaysWhyNot()
        {
            FolderGate.Set(true);
            List<RequestConflict> asked = null; string refuse = null;
            _tools.DeviationAsked = items => { asked = items; return refuse; };
            object Item(string requested) => new Dictionary<string, object>
            {
                ["object"] = "hành lang", ["param"] = "chiều rộng", ["requested"] = requested, ["required"] = "≥ 1,4 m", ["source"] = "PCCC [hệ thống]\nĐiều 3",
            };
            for (int i = 0; i < FolderTools.MaxCallsPerTurn; i++) Run("folder_list");     // hết lượt đọc vẫn hỏi được
            var r = Run("confirm_rule_deviation", ("items", new List<object> { Item("1,2 m"), Item("") }));
            var c = Assert.Single(asked);                                                 // dòng thiếu yêu cầu bị bỏ
            Assert.Equal("rule", c.Kind);
            Assert.Equal("PCCC (hệ thống) Điều 3", c.Source);                             // chữ đã làm sạch
            Assert.Contains("CHƯA vẽ", (string)r["status"]);
            Assert.Throws<ToolException>(() => Run("confirm_rule_deviation", ("items", new List<object>())));
            refuse = "đã chọn rồi";
            Assert.Contains("đã chọn rồi", Assert.Throws<ToolException>(() => Run("confirm_rule_deviation", ("items", new List<object> { Item("1,2 m") }))).Message);
            // FB-24: đang Tự động làm thì không hiện thẻ; không tự quyết (null) thì hỏi như trên
            asked = null; refuse = null;
            string decided = "vẽ tiếp";
            _tools.DeviationDecided = items => decided;
            Assert.Equal("vẽ tiếp", Run("confirm_rule_deviation", ("items", new List<object> { Item("1,2 m") }))["status"]);
            Assert.Null(asked);
            decided = null;
            Run("confirm_rule_deviation", ("items", new List<object> { Item("1,2 m") }));
            Assert.Single(asked);
        }
    }
}
