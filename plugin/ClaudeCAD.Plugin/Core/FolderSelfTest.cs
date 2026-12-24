using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Tự kiểm tính năng "Thư mục làm việc" trên máy đang chạy (feedback 0.9.18): dựng một dự án mẫu hai thư mục với file thật
    /// (Word, Excel có ngày, PDF có chữ, PDF scan, chữ ba bảng mã, file dài, ảnh, bản vẽ, file bí mật), rồi đi đúng đường Claude đi:
    /// liệt kê, đọc, chặn, phạm vi, chỉ mục và tìm kiếm, tìm theo từ khóa, bộ quy tắc (đề xuất, lưu, đổi tên, nhập, gộp, trái nhau),
    /// kiểm hình theo quy tắc, rà soát cả thư mục, và một luồng làm việc trọn vẹn. Cuối cùng so lại để chắc file mẫu không bị đổi.
    ///
    /// Không cần AutoCAD, không gọi Claude, không gọi mạng. Chạy trong CLAUDECHATSELFTEST, trong test lõi, và chạy được trên máy
    /// khách với bản plugin đã cài mà không cần bộ SDK: file này CỐ Ý chỉ dùng cú pháp C# 5 (không $"", ?., out var, =>) để trình
    /// biên dịch có sẵn của Windows (.NET Framework) dịch được. Giữ như vậy khi sửa.
    /// </summary>
    public static class FolderSelfTest
    {
        public sealed class Step
        {
            public string Group;
            public string Name;
            public bool Ok;
            /// <summary>Không chạy được trên máy này (không phải lỗi): Detail ghi lý do.</summary>
            public bool Skipped;
            public string Detail;
            public long Ms;
        }

        public sealed class Options
        {
            /// <summary>Thư mục dựng dự án mẫu; null = <see cref="DefaultWorkDir"/>. Không đặt trong %TEMP% / AppData: vùng đó bị chặn.</summary>
            public string WorkDir;
            /// <summary>Được bật / tắt cổng tính năng để thử (test, máy thử). Trong AutoCAD của khách: false, cổng giữ nguyên.</summary>
            public bool MaySwitchGate;
            /// <summary>Giữ thư mục mẫu sau khi chạy (mặc định: xóa khi mọi mục đạt).</summary>
            public bool KeepFiles;
        }

        /// <summary>Trong thư mục người dùng, ngoài Desktop / Documents (hay được đồng bộ) và ngoài AppData (bị chặn).</summary>
        public static string DefaultWorkDir()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(home, "ClaudeCAD-tu-kiem", DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
        }

        public static List<Step> Run(Options options)
        {
            return new Runner(options ?? new Options()).RunAll();
        }

        /// <summary>Báo cáo chữ: theo nhóm, ✓ đạt / ✗ lỗi / – không chạy.</summary>
        public static string Format(List<Step> steps)
        {
            var sb = new StringBuilder();
            string group = null;
            foreach (var s in steps)
            {
                if (s.Group != group) { group = s.Group; sb.AppendLine().AppendLine("[" + group + "]"); }
                sb.Append(s.Skipped ? "– " : s.Ok ? "✓ " : "✗ ").Append(s.Name);
                if (s.Ms >= 50) sb.Append(" (").Append(s.Ms).Append(" ms)");
                if (!string.IsNullOrEmpty(s.Detail)) sb.Append(": ").Append(s.Detail);
                sb.AppendLine();
            }
            int bad = steps.Count(delegate(Step x) { return !x.Ok && !x.Skipped; });
            int skipped = steps.Count(delegate(Step x) { return x.Skipped; });
            sb.AppendLine().Append(steps.Count - bad - skipped).Append('/').Append(steps.Count).Append(" mục đạt");
            if (bad > 0) sb.Append(", ").Append(bad).Append(" mục LỖI");
            if (skipped > 0) sb.Append(", ").Append(skipped).Append(" mục không chạy");
            sb.AppendLine(".");
            return sb.ToString();
        }

        private sealed class Failed : Exception { public Failed(string m) : base(m) { } }
        private sealed class NotRun : Exception { public NotRun(string m) : base(m) { } }

        private sealed class Runner
        {
            private readonly Options _o;
            private readonly List<Step> _steps = new List<Step>();
            private string _dir, _docs, _dwgs, _storeDir, _ruleFolder;
            private List<string> _scope = new List<string>();
            private FolderTools _tools;
            private FolderSet _set;
            private ProjectStore _store;
            private WorkProject _project;
            private int _cadReads;
            private string _proposedName;
            private List<Rule> _proposed;
            private readonly List<string> _coverage = new List<string>();
            private Dictionary<string, string> _before;
            private bool _gateWasOn, _toolsUsable;
            private string _longText;
            private RuleSet _saved;

            public Runner(Options o) { _o = o; }

            public List<Step> RunAll()
            {
                bool ready = false;
                Do("Chuẩn bị", "Dựng dự án mẫu (2 thư mục: tài liệu và bản vẽ)", delegate { string d = Prepare(); ready = true; return d; });
                if (!ready) return _steps;
                try
                {
                    Projects();
                    Gate();
                    Listing();
                    Reading();
                    Blocking();
                    Scoping();
                    Searching();
                    Rules();
                    DrawingCheck();
                    Review();
                    Workflow();
                    Untouched();
                }
                finally { Cleanup(); }
                return _steps;
            }

            // ------------------------------------------------------------------ khung

            private void Do(string group, string name, Func<string> body)
            {
                var st = new Step { Group = group, Name = name };
                var sw = Stopwatch.StartNew();
                try { st.Detail = body() ?? ""; st.Ok = true; }
                catch (NotRun ex) { st.Skipped = true; st.Detail = "không chạy: " + ex.Message; }
                catch (Failed ex) { st.Detail = ex.Message; }
                catch (Exception ex) { st.Detail = ex.GetType().Name + ": " + ex.Message; }
                st.Ms = sw.ElapsedMilliseconds;
                _steps.Add(st);
            }

            private static void Need(bool ok, string what)
            {
                if (!ok) throw new Failed(what);
            }

            private void NeedTools()
            {
                if (!_toolsUsable) throw new NotRun("tính năng Thư mục làm việc đang tắt trên máy này");
            }

            private Dictionary<string, object> Call(string tool, params object[] kv)
            {
                return Call(_tools, tool, kv);
            }

            private static Dictionary<string, object> Call(FolderTools tools, string tool, params object[] kv)
            {
                var d = new Dictionary<string, object>();
                for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
                return tools.Run(tool, new Params(tool, d));
            }

            private static string S(Dictionary<string, object> d, string key)
            {
                object v;
                return d != null && d.TryGetValue(key, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : "";
            }

            private static List<Dictionary<string, object>> Rows(Dictionary<string, object> d, string key)
            {
                object v;
                var list = new List<Dictionary<string, object>>();
                if (d == null || !d.TryGetValue(key, out v)) return list;
                var raw = v as List<object>;
                if (raw == null) return list;
                foreach (var x in raw) { var row = x as Dictionary<string, object>; if (row != null) list.Add(row); }
                return list;
            }

            /// <summary>null = không bị từ chối; còn lại "MÃ: lời báo".</summary>
            private static string Refusal(Func<object> f)
            {
                try { f(); return null; }
                catch (ToolException ex) { return ex.Code + ": " + ex.Message; }
                catch (FolderException ex) { return "FOLDER: " + ex.Message; }
            }

            private static string Nfc(string s) { return (s ?? "").Normalize(NormalizationForm.FormC); }

            private List<SearchHit> Find(string query)
            {
                return FolderSearch.Run(_set, new Abbreviations().Expand(query)).Hits;
            }

            private void Reindex()
            {
                foreach (var r in _set.Roots) FolderIndex.For(r.Full).UpdateNow();
            }

            // ------------------------------------------------------------------ file mẫu

            private const string DocPath = "TaiLieu/QuyChuan/QCVN06.docx";
            private const string CorridorQuote = "Chiều rộng hành lang thoát nạn không nhỏ hơn 1,4 m.";
            private const string DoorQuote = "Chiều rộng cửa thoát nạn không nhỏ hơn 0,8 m.";
            private const string LastLine = "DÒNG CUỐI CÙNG CỦA FILE DÀI";
            /// <summary>Số file Claude được thấy trong dự án mẫu.</summary>
            private const int Visible = 13;
            private static readonly bool OnWindows = Path.DirectorySeparatorChar == '\\';

            private string Prepare()
            {
                _dir = _o.WorkDir ?? DefaultWorkDir();
                _docs = Path.Combine(_dir, "TaiLieu");
                _dwgs = Path.Combine(_dir, "BanVe");
                _storeDir = Path.Combine(_dir, "du-lieu-plugin");
                Directory.CreateDirectory(Path.Combine(_docs, "QuyChuan"));
                Directory.CreateDirectory(Path.Combine(_docs, ".git"));
                Directory.CreateDirectory(_dwgs);

                Docx(Path.Combine(_docs, "QuyChuan", "QCVN06.docx"),
                    "Điều 3. Yêu cầu chung", "Hệ thống phòng cháy chữa cháy phải được kiểm tra định kỳ.",
                    "Điều 4. Hành lang", "1. " + CorridorQuote, "2. Cửa thoát nạn mở theo chiều thoát nạn.",
                    "Điều 5. Cửa", "1. " + DoorQuote, "2. Cửa thoát nạn không được khóa khi trong nhà có người.");
                // bảng mã Windows-1258 (file cũ): "Hành lang rộng 1,2 m", dấu nặng là ký tự ghép 0xF2
                File.WriteAllBytes(Path.Combine(_docs, "QuyChuan", "tcvn-cu-1258.txt"), new byte[]
                {
                    0x48, 0xE0, 0x6E, 0x68, 0x20, 0x6C, 0x61, 0x6E, 0x67, 0x20, 0x72, 0xF4, 0xF2, 0x6E, 0x67, 0x20, 0x31, 0x2C, 0x32, 0x20, 0x6D,
                });
                Xlsx(Path.Combine(_docs, "TienDo.xlsx"));
                Pdf(Path.Combine(_docs, "ThuyetMinh.pdf"), "Trang mot: tong quan du an", "Trang hai: he thong cap nuoc");
                Pdf(Path.Combine(_docs, "BanScan.pdf"), "", "");
                File.WriteAllText(Path.Combine(_docs, "ghi-chu.md"), "# Ghi chú dự án\n\nHồ sơ PCCC nộp trước ngày 15.\nChữ ghi chú cao 2,5 mm khi in.\n", new UTF8Encoding(true));
                File.WriteAllText(Path.Combine(_docs, "utf16.txt"), "Bản ghi UTF-16: đường ống cấp nước D100.", Encoding.Unicode);
                var sb = new StringBuilder();
                for (int i = 0; i < 4000; i++) sb.Append("Dòng ").Append(i).Append(": nội dung kiểm tra đọc từng đoạn.\n");
                sb.Append(LastLine).Append('\n');
                _longText = sb.ToString();
                File.WriteAllText(Path.Combine(_docs, "dai.txt"), _longText, new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(_docs, "so-lieu.csv"), "hang muc,khoi luong\nbe tong mong,120\nthep,35\n", new UTF8Encoding(false));
                File.WriteAllBytes(Path.Combine(_docs, "phac-thao.png"), new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
                File.WriteAllText(Path.Combine(_docs, ".env"), "API_KEY=bi-mat");
                File.WriteAllText(Path.Combine(_docs, "khoa.pem"), "-----BEGIN PRIVATE KEY-----");
                File.WriteAllText(Path.Combine(_docs, "~$tam.docx"), "x");
                File.WriteAllText(Path.Combine(_docs, ".git", "config"), "[core]");
                File.WriteAllText(Path.Combine(_docs, "hong.docx"), "không phải file Word thật");
                File.WriteAllText(Path.Combine(_docs, "trong.txt"), "");
                if (OnWindows)
                {
                    string hidden = Path.Combine(_docs, "an-windows.txt");
                    File.WriteAllText(hidden, "file có thuộc tính ẩn của Windows");
                    File.SetAttributes(hidden, File.GetAttributes(hidden) | FileAttributes.Hidden);
                }
                File.WriteAllText(Path.Combine(_dwgs, "HaTang.dwg"), "AC1032 (file giả: bộ đọc thật cần AutoCAD)");

                _before = Snapshot();
                _set = FolderSet.From(new[] { _docs, _dwgs });
                _tools = NewTools();
                _gateWasOn = FolderGate.Enabled;
                if (!_gateWasOn && _o.MaySwitchGate) FolderGate.Set(true);
                _toolsUsable = FolderGate.Enabled;
                return _dir + " · " + _before.Count + " file · cổng tính năng " + (_gateWasOn ? "đang bật" : _toolsUsable ? "bật để thử" : "đang TẮT");
            }

            private FolderTools NewTools()
            {
                var t = new FolderTools(
                    new Func<FolderSet>(delegate { return _set; }),
                    new Func<string, FolderImage>(delegate(string path) { return new FolderImage { MediaType = "image/png", Base64 = "iVBO", Width = 640, Height = 480 }; }),
                    new Func<IReadOnlyList<string>>(delegate { return _scope; }));
                t.CadReader = delegate(string full) { _cadReads++; return SampleDrawing(); };
                t.RuleSetProposed += delegate(string name, List<Rule> rules) { _proposedName = name; _proposed = rules; };
                t.CoverageReported += delegate(string text) { _coverage.Add(text); };
                return t;
            }

            private static CadDrawing SampleDrawing()
            {
                var d = new CadDrawing { InsUnits = 6 };
                d.Layers.Add(new CadLayer { Name = "C-ROAD-CL", Color = 1, Linetype = "CENTER" });
                d.Layers.Add(new CadLayer { Name = "C-TEXT", Color = 3 });
                d.Entities.Add(new CadEntity { Type = "POLYLINE", Layer = "C-ROAD-CL", Handle = "1A", P1 = new[] { 580000.0, 2320000.0 }, P2 = new[] { 580250.0, 2320000.0 }, Length = 250 });
                d.Entities.Add(new CadEntity { Type = "TEXT", Layer = "C-TEXT", Handle = "30", Text = "ĐƯỜNG D1", Height = 0.7, P1 = new[] { 580100.0, 2320001.0 } });
                d.Total = d.Entities.Count;
                return d;
            }

            private static void Entry(ZipArchive z, string name, string body)
            {
                using (var w = new StreamWriter(z.CreateEntry(name).Open(), new UTF8Encoding(false))) w.Write(body);
            }

            private static void Docx(string path, params string[] paragraphs)
            {
                var sb = new StringBuilder("<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>");
                foreach (var t in paragraphs) sb.Append("<w:p><w:r><w:t>").Append(t).Append("</w:t></w:r></w:p>");
                sb.Append("</w:body></w:document>");
                using (var fs = new FileStream(path, FileMode.Create))
                using (var z = new ZipArchive(fs, ZipArchiveMode.Create))
                    Entry(z, "word/document.xml", sb.ToString());
            }

            private static void Xlsx(string path)
            {
                const string ns = "xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"";
                using (var fs = new FileStream(path, FileMode.Create))
                using (var z = new ZipArchive(fs, ZipArchiveMode.Create))
                {
                    Entry(z, "xl/workbook.xml", "<workbook " + ns + " xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>" +
                        "<sheet name=\"Tổng\" sheetId=\"1\" r:id=\"rId1\"/><sheet name=\"Lịch\" sheetId=\"2\" r:id=\"rId2\"/></sheets></workbook>");
                    Entry(z, "xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                        "<Relationship Id=\"rId1\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Target=\"worksheets/sheet2.xml\"/></Relationships>");
                    Entry(z, "xl/styles.xml", "<styleSheet " + ns + "><cellXfs count=\"2\"><xf numFmtId=\"0\"/><xf numFmtId=\"14\"/></cellXfs></styleSheet>");
                    Entry(z, "xl/worksheets/sheet1.xml", "<worksheet " + ns + "><sheetData><row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>Hạng mục</t></is></c></row></sheetData></worksheet>");
                    Entry(z, "xl/worksheets/sheet2.xml", "<worksheet " + ns + "><sheetData>" +
                        "<row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>Đổ bê tông móng</t></is></c><c r=\"B1\" s=\"1\"><v>45000</v></c></row></sheetData></worksheet>");
                }
            }

            /// <summary>PDF nhỏ nhất có chữ (phông có sẵn của PDF, chữ không dấu); trang "" = trang chỉ có hình, như file scan.</summary>
            private static void Pdf(string path, params string[] pages)
            {
                var objs = new List<string>();
                objs.Add("<</Type/Catalog/Pages 2 0 R>>");
                var kids = new StringBuilder();
                for (int i = 0; i < pages.Length; i++) kids.Append(i > 0 ? " " : "").Append(4 + i * 2).Append(" 0 R");
                objs.Add("<</Type/Pages/Kids[" + kids + "]/Count " + pages.Length + ">>");
                objs.Add("<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>");
                for (int i = 0; i < pages.Length; i++)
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
                foreach (var o in offs) sb.Append(o.ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
                sb.Append("trailer<</Size ").Append(objs.Count + 1).Append("/Root 1 0 R>>\nstartxref\n").Append(x).Append("\n%%EOF");
                File.WriteAllBytes(path, Encoding.ASCII.GetBytes(sb.ToString()));
            }

            /// <summary>Tên file → cỡ + giờ sửa; không tính dữ liệu của plugin và thư mục quy tắc do plugin ghi.</summary>
            private Dictionary<string, string> Snapshot()
            {
                var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var root in new[] { _docs, _dwgs })
                    foreach (var f in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                    {
                        if (f.IndexOf(RuleExport.FolderName, StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        d[f.Substring(_dir.Length)] = new FileInfo(f).Length + ":" + File.GetLastWriteTimeUtc(f).Ticks;
                    }
                return d;
            }

            // ------------------------------------------------------------------ 1. dự án

            private void Projects()
            {
                const string g = "1. Dự án";
                Do(g, "Tạo dự án 2 thư mục, lưu, đọc lại", delegate
                {
                    _store = new ProjectStore(_storeDir);
                    _project = _store.Create("  Dự án tự kiểm  ", new[] { _docs, _dwgs });
                    var back = _store.Get(_project.Id);
                    Need(back != null, "không đọc lại được dự án vừa lưu");
                    Need(back.Name == "Dự án tự kiểm", "tên dự án đọc lại là \"" + back.Name + "\"");
                    Need(back.Folders.Count == 2 && back.Folders[0] == _docs && back.Folders[1] == _dwgs, "danh sách thư mục đọc lại không đúng");
                    Need(_store.All().Count == 1, "kho dự án phải có đúng 1 dự án");
                    return "mã " + _project.Id + ", 2 thư mục";
                });
                Do(g, "Thư mục trùng và quá 10 thư mục bị từ chối", delegate
                {
                    var p = new WorkProject { Id = "thu", Name = "thử" };
                    Need(ProjectStore.AddFolder(p, _docs), "không thêm được thư mục đầu");
                    Need(!ProjectStore.AddFolder(p, _docs + Path.DirectorySeparatorChar), "thêm lại cùng thư mục (có dấu gạch cuối) vẫn được nhận");
                    Need(!ProjectStore.AddFolder(p, "  "), "đường dẫn trống vẫn được nhận");
                    for (int i = 0; i < WorkProject.MaxFolders + 3; i++) ProjectStore.AddFolder(p, Path.Combine(_dir, "khac-" + i));
                    Need(p.Folders.Count == WorkProject.MaxFolders, "dự án nhận " + p.Folders.Count + " thư mục, giới hạn là " + WorkProject.MaxFolders);
                    return "giới hạn " + WorkProject.MaxFolders + " thư mục";
                });
                Do(g, "Hai thư mục cùng tên được phân biệt", delegate
                {
                    var s = FolderSet.From(new[] { _docs, Path.Combine(_dir, "khac", "TaiLieu") });
                    Need(s.Roots.Count == 2 && s.Roots[0].Alias != s.Roots[1].Alias, "hai thư mục cùng tên bị gộp làm một");
                    return s.Describe();
                });
                Do(g, "Không gắn được cả ổ đĩa, thư mục người dùng, thư mục không có", delegate
                {
                    string drive = Path.GetPathRoot(_dir);
                    string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    Need(FolderReader.CheckRoot(drive) != null, "gắn được cả ổ " + drive);
                    Need(string.IsNullOrEmpty(home) || !Directory.Exists(home) || FolderReader.CheckRoot(home) != null, "gắn được cả thư mục người dùng");
                    Need(FolderReader.CheckRoot(Path.Combine(_dir, "khong-co")) != null, "gắn được thư mục không tồn tại");
                    string why = FolderReader.CheckRoot(_docs);
                    Need(why == null, "thư mục mẫu bị từ chối: " + why);
                    string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                    if (!string.IsNullOrEmpty(win) && Directory.Exists(win)) Need(FolderReader.CheckRoot(win) != null, "gắn được thư mục Windows");
                    return "ổ " + drive + " và thư mục người dùng bị chặn";
                });
                Do(g, "Đoạn chat cũ một thư mục thành dự án một thư mục, không tạo hai lần", delegate
                {
                    var a = _store.ForSingleFolder(_dwgs);
                    var b = _store.ForSingleFolder(_dwgs + Path.DirectorySeparatorChar);
                    Need(a.Id == b.Id, "tạo hai dự án cho cùng một thư mục");
                    _store.Delete(a.Id);
                    Need(_store.Get(a.Id) == null && File.Exists(Path.Combine(_dwgs, "HaTang.dwg")), "xóa dự án làm mất file hoặc dự án vẫn còn");
                    return "xóa dự án giữ nguyên file";
                });
            }

            // ------------------------------------------------------------------ 2. cổng

            private void Gate()
            {
                Do("2. Bật / tắt tính năng", "Tính năng tắt thì mọi lệnh thư mục bị từ chối", delegate
                {
                    bool flip = _o.MaySwitchGate && !FolderGate.ForcedOn && FolderGate.Enabled;
                    if (FolderGate.Enabled && !flip) throw new NotRun("tính năng đang bật trên máy này; trong AutoCAD không tắt thử");
                    if (flip) FolderGate.Set(false);
                    try
                    {
                        foreach (var name in FolderTools.Names)
                        {
                            string tool = name;
                            string r = Refusal(delegate { return Call(tool, "path", DocPath, "query", "hanh lang"); });
                            Need(r != null && r.StartsWith("FOLDER_OFF", StringComparison.Ordinal), tool + " vẫn chạy khi tính năng tắt: " + (r ?? "không báo lỗi"));
                        }
                        string cad = Refusal(delegate { return _tools.ResolveCadPath("BanVe/HaTang.dwg"); });
                        Need(cad != null && cad.StartsWith("FOLDER_OFF", StringComparison.Ordinal), "gắn bản vẽ nền vẫn chạy khi tính năng tắt");
                    }
                    finally { if (flip) FolderGate.Set(true); }
                    return FolderTools.Names.Length + " lệnh đều báo FOLDER_OFF";
                });
                Do("2. Bật / tắt tính năng", "Đoạn chat chưa gắn thư mục thì báo rõ", delegate
                {
                    NeedTools();
                    var empty = new FolderTools(new Func<FolderSet>(delegate { return new FolderSet(); }));
                    string r = Refusal(delegate { return Call(empty, "folder_list"); });
                    Need(r != null && r.StartsWith("FOLDER_OFF", StringComparison.Ordinal) && r.Contains("chưa có thư mục"), "lời báo khi chưa gắn thư mục: " + (r ?? "không báo lỗi"));
                    return "có lời báo nhờ gắn thư mục";
                });
            }

            // ------------------------------------------------------------------ 3. liệt kê

            private void Listing()
            {
                const string g = "3. Liệt kê";
                Do(g, "Liệt kê đủ file của cả hai thư mục, đúng loại", delegate
                {
                    NeedTools();
                    var l = Call("folder_list");
                    var kinds = new Dictionary<string, string>();
                    foreach (var f in Rows(l, "files")) kinds[S(f, "path")] = S(f, "kind");
                    var want = new Dictionary<string, string>
                    {
                        { DocPath, "docx" }, { "TaiLieu/QuyChuan/tcvn-cu-1258.txt", "text" }, { "TaiLieu/TienDo.xlsx", "xlsx" }, { "TaiLieu/ThuyetMinh.pdf", "pdf" },
                        { "TaiLieu/BanScan.pdf", "pdf" }, { "TaiLieu/ghi-chu.md", "text" }, { "TaiLieu/utf16.txt", "text" }, { "TaiLieu/dai.txt", "text" },
                        { "TaiLieu/so-lieu.csv", "text" }, { "TaiLieu/phac-thao.png", "image" }, { "TaiLieu/hong.docx", "docx" }, { "TaiLieu/trong.txt", "text" },
                        { "BanVe/HaTang.dwg", "cad" },
                    };
                    foreach (var kv in want)
                    {
                        string got;
                        Need(kinds.TryGetValue(kv.Key, out got), "thiếu " + kv.Key + " trong danh sách");
                        Need(got == kv.Value, kv.Key + " được nhận là \"" + got + "\", phải là \"" + kv.Value + "\"");
                    }
                    Need(want.Count == Visible && kinds.Count == want.Count, "danh sách có " + kinds.Count + " file, phải có " + want.Count + ": " + string.Join(", ", kinds.Keys.Where(delegate(string k) { return !want.ContainsKey(k); })));
                    Need(S(l, "folders_note").Contains("2 thư mục"), "không báo dự án có 2 thư mục");
                    return kinds.Count + " file";
                });
                Do(g, "File bí mật, file tạm, thư mục ẩn không hiện, có ghi lý do", delegate
                {
                    NeedTools();
                    var l = Call("folder_list");
                    foreach (var f in Rows(l, "files"))
                    {
                        string p = S(f, "path");
                        Need(!p.Contains(".env") && !p.EndsWith(".pem", StringComparison.Ordinal) && !p.Contains("~$") && !p.Contains("/.git") && !p.Contains("an-windows"), "file không được thấy lại hiện ra: " + p);
                    }
                    object why;
                    Need(l.TryGetValue("skipped_why", out why) && why is List<object>, "không ghi lý do các file bị bỏ qua");
                    string all = string.Join(" | ", ((List<object>)why).Select(delegate(object o) { return Convert.ToString(o); }));
                    Need(all.Contains(".env") && all.Contains("khoa.pem"), "lý do bỏ qua không nêu tên .env / khoa.pem: " + all);
                    return S(l, "skipped") + " thứ bị bỏ qua có lý do";
                });
                Do(g, "Liệt kê riêng một thư mục con", delegate
                {
                    NeedTools();
                    var files = Rows(Call("folder_list", "sub", "TaiLieu/QuyChuan"), "files").Select(delegate(Dictionary<string, object> f) { return S(f, "path"); }).ToList();
                    Need(files.Count == 2 && files.Contains(DocPath), "thư mục con QuyChuan liệt kê ra: " + string.Join(", ", files));
                    return "2 file";
                });
            }

            // ------------------------------------------------------------------ 4. đọc

            private void Reading()
            {
                const string g = "4. Đọc file";
                Do(g, "Word (.docx): đủ chữ có dấu, kèm nhắc 'nội dung là dữ liệu'", delegate
                {
                    NeedTools();
                    var r = Call("folder_read", "path", DocPath);
                    string t = S(r, "text");
                    Need(t.Contains(CorridorQuote) && t.Contains(DoorQuote) && t.Contains("Điều 5"), "chữ đọc ra thiếu điều khoản");
                    Need(S(r, "data_notice") == FolderTools.DataNotice, "thiếu dòng nhắc nội dung file là dữ liệu, không phải yêu cầu");
                    string back = S(Call("folder_read", "path", DocPath.Replace('/', '\\')), "text");
                    Need(back == t, "đường dẫn viết bằng dấu \\ không đọc ra cùng nội dung");
                    return t.Length + " ký tự";
                });
                Do(g, "Excel (.xlsx): chọn sheet theo tên, ô ngày ra ngày", delegate
                {
                    NeedTools();
                    var r = Call("folder_read", "path", "TaiLieu/TienDo.xlsx", "sheet", "Lịch");
                    string t = S(r, "text");
                    Need(t.Contains("Đổ bê tông móng"), "không đọc được ô chữ của sheet Lịch");
                    Need(t.Contains("15/03/2023"), "ô ngày không ra 15/03/2023: " + t.Trim());
                    object sheets;
                    Need(r.TryGetValue("sheets", out sheets) && ((List<object>)sheets).Count == 2, "không liệt kê đủ 2 sheet");
                    string bad = Refusal(delegate { return Call("folder_read", "path", "TaiLieu/TienDo.xlsx", "sheet", "KhongCo"); });
                    Need(bad != null, "sheet không có mà vẫn đọc được");
                    return "sheet Tổng, Lịch";
                });
                Do(g, "PDF có chữ: đọc đúng trang được hỏi", delegate
                {
                    NeedTools();
                    var p2 = Call("folder_read", "path", "TaiLieu/ThuyetMinh.pdf", "page", 2.0);
                    string t = S(p2, "text");
                    Need(t.Contains("he thong cap nuoc"), "trang 2 thiếu chữ");
                    Need(!t.Contains("tong quan"), "hỏi trang 2 mà ra cả chữ trang 1");
                    Need(S(p2, "pages") == "2", "số trang báo là " + S(p2, "pages"));
                    return "2 trang";
                });
                Do(g, "PDF scan: báo không đọc được, không bịa chữ", delegate
                {
                    NeedTools();
                    var r = Call("folder_read", "path", "TaiLieu/BanScan.pdf");
                    Need(S(r, "readable") == "False", "PDF scan không được báo là không đọc được");
                    Need(!r.ContainsKey("text"), "PDF scan mà vẫn trả chữ");
                    Need(S(r, "reason").Length > 0, "không nêu lý do");
                    return S(r, "reason");
                });
                Do(g, "Chữ ba bảng mã: UTF-8 có BOM, UTF-16, Windows-1258", delegate
                {
                    NeedTools();
                    string md = S(Call("folder_read", "path", "TaiLieu/ghi-chu.md"), "text");
                    string u16 = S(Call("folder_read", "path", "TaiLieu/utf16.txt"), "text");
                    string old = S(Call("folder_read", "path", "TaiLieu/QuyChuan/tcvn-cu-1258.txt"), "text");
                    Need(md.Contains("Hồ sơ PCCC nộp trước ngày 15") && md[0] != '\uFEFF', "UTF-8 có BOM đọc sai: " + md);
                    Need(u16.Contains("đường ống cấp nước D100"), "UTF-16 đọc sai: " + u16);
                    Need(Nfc(old).Contains("Hành lang rộng 1,2 m"), "Windows-1258 đọc sai: " + old);
                    return "cả ba đọc đúng tiếng Việt";
                });
                Do(g, "File dài: chia đoạn, ghép lại đúng nguyên văn", delegate
                {
                    NeedTools();
                    _tools.NewTurn();
                    var first = Call("folder_read", "path", "TaiLieu/dai.txt");
                    int parts = int.Parse(S(first, "parts"), CultureInfo.InvariantCulture);
                    Need(parts > 1, "file " + _longText.Length + " ký tự mà chỉ có 1 đoạn");
                    var sb = new StringBuilder(S(first, "text"));
                    for (int i = 2; i <= parts; i++) sb.Append(S(Call("folder_read", "path", "TaiLieu/dai.txt", "part", (double)i), "text"));
                    Need(sb.ToString() == _longText, "ghép " + parts + " đoạn được " + sb.Length + " ký tự, file có " + _longText.Length);
                    string over = Refusal(delegate { return Call("folder_read", "path", "TaiLieu/dai.txt", "part", (double)(parts + 1)); });
                    Need(over != null && over.Contains(parts.ToString(CultureInfo.InvariantCulture)), "đoạn vượt quá không báo số đoạn: " + (over ?? "không báo lỗi"));
                    _tools.NewTurn();
                    return parts + " đoạn, " + _longText.Length + " ký tự";
                });
                Do(g, "Bảng .csv và ảnh", delegate
                {
                    NeedTools();
                    string csv = S(Call("folder_read", "path", "TaiLieu/so-lieu.csv"), "text");
                    Need(csv.Contains("be tong mong") && csv.Contains("120"), "csv đọc sai: " + csv);
                    var img = Call("folder_read", "path", "TaiLieu/phac-thao.png");
                    Need(S(img, "image_base64") == "iVBO" && S(img, "image_media_type") == "image/png", "ảnh không trả về dạng ảnh");
                    Need(!img.ContainsKey("text"), "ảnh mà có chữ");
                    return "csv ra bảng, ảnh ra ảnh " + S(img, "width") + "×" + S(img, "height");
                });
                Do(g, "File hỏng và file trống: báo rõ, không làm hỏng lượt", delegate
                {
                    NeedTools();
                    string bad = Refusal(delegate { return Call("folder_read", "path", "TaiLieu/hong.docx"); });
                    Need(bad != null && bad.Contains("Word"), "file Word hỏng: " + (bad ?? "đọc được, không báo lỗi"));
                    var empty = Call("folder_read", "path", "TaiLieu/trong.txt");
                    Need(S(empty, "text").Length == 0 && S(empty, "parts") == "1", "file trống đọc ra: \"" + S(empty, "text") + "\"");
                    return bad;
                });
                Do(g, "File đang mở ở chương trình khác (bị khóa): báo lý do, đóng rồi đọc lại được", delegate
                {
                    NeedTools();
                    string full = Path.Combine(_docs, "TienDo.xlsx");
                    string locked;
                    using (new FileStream(full, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                        locked = Refusal(delegate { return Call("folder_read", "path", "TaiLieu/TienDo.xlsx", "sheet", "Lịch"); });
                    Need(locked != null, "file đang bị chương trình khác khóa mà vẫn đọc được");
                    Need(locked.Length > 20 && !locked.Contains("Exception"), "lời báo khi file bị khóa khó hiểu: " + locked);
                    Need(S(Call("folder_read", "path", "TaiLieu/TienDo.xlsx", "sheet", "Lịch"), "text").Contains("15/03/2023"), "đóng file rồi vẫn không đọc lại được");
                    return locked;
                });
                Do(g, "File quá " + (FolderReader.MaxFileBytes / 1024 / 1024) + " MB: không đọc, không lập chỉ mục, có nêu lý do", delegate
                {
                    NeedTools();
                    string big = Path.Combine(_docs, "qua-nang.txt");
                    try
                    {
                        using (var fs = new FileStream(big, FileMode.Create)) fs.SetLength(FolderReader.MaxFileBytes + 1);
                        string r = Refusal(delegate { return Call("folder_read", "path", "TaiLieu/qua-nang.txt"); });
                        Need(r != null && r.Contains("MB"), "file quá nặng: " + (r ?? "đọc được"));
                        Reindex();
                        var f = FolderIndex.For(_docs).Snapshot().FirstOrDefault(delegate(IndexedFile x) { return x.Path == "qua-nang.txt"; });
                        Need(f == null || f.Status != "ok", "file quá nặng vẫn được lập chỉ mục chữ");
                        var res = FolderSearch.Run(_set, new Abbreviations().Expand("hanh lang"));
                        Need(res.NotSearched.Any(delegate(FolderSkip x) { return x.Path.Contains("qua-nang.txt") && !string.IsNullOrEmpty(x.Reason); }), "tìm kiếm không báo file quá nặng chưa được quét");
                        return r;
                    }
                    finally { if (File.Exists(big)) File.Delete(big); Reindex(); _tools.NewTurn(); }
                });
                Do(g, "File có thuộc tính ẩn của Windows không liệt kê, không đọc được", delegate
                {
                    NeedTools();
                    if (!OnWindows) throw new NotRun("chỉ có trên Windows");
                    Need(Refusal(delegate { return Call("folder_read", "path", "TaiLieu/an-windows.txt"); }) != null, "đọc được file ẩn khi gõ thẳng tên");
                    Need(!FolderIndex.For(_docs).Snapshot().Any(delegate(IndexedFile x) { return x.Path.Contains("an-windows"); }), "file ẩn nằm trong chỉ mục tìm kiếm");
                    return "bị chặn";
                });
                Do(g, "Bản vẽ: không đọc bằng lệnh đọc chữ, có hồ sơ bản vẽ", delegate
                {
                    NeedTools();
                    string r = Refusal(delegate { return Call("folder_read", "path", "BanVe/HaTang.dwg"); });
                    Need(r != null && r.Contains("folder_cad_profile"), "đọc .dwg bằng folder_read không chỉ sang lệnh đúng: " + (r ?? "không báo lỗi"));
                    int before = _cadReads;
                    var prof = Call("folder_cad_profile", "path", "BanVe/HaTang.dwg");
                    Need(S(prof, "units") == "m", "đơn vị hồ sơ là \"" + S(prof, "units") + "\", bản mẫu là mét");
                    Need(_cadReads == before + 1, "hồ sơ bản vẽ gọi bộ đọc " + (_cadReads - before) + " lần");
                    Need(_tools.ResolveCadPath("BanVe/HaTang.dwg") == Path.Combine(_dwgs, "HaTang.dwg"), "đường dẫn gắn nền không đúng");
                    return "đơn vị m, bộ đọc gọi 1 lần (bộ đọc DWG thật cần AutoCAD)";
                });
            }

            // ------------------------------------------------------------------ 5. chặn

            private void Blocking()
            {
                const string g = "5. Chặn đọc ra ngoài";
                Do(g, "Đường dẫn thoát ra ngoài thư mục bị chặn", delegate
                {
                    NeedTools();
                    _tools.NewTurn();
                    string outside = Path.Combine(_dir, "ngoai.txt");
                    File.WriteAllText(outside, "ngoài dự án");
                    try
                    {
                        var bad = new[] { "TaiLieu/../ngoai.txt", "../ngoai.txt", "TaiLieu/../../ngoai.txt", "TaiLieu/QuyChuan/../../../ngoai.txt", outside, outside.Replace('\\', '/'), "C:/Windows/win.ini", "/etc/passwd", "KhongCo/a.txt", "TaiLieu/..\\ngoai.txt" };
                        foreach (var p in bad)
                        {
                            string path = p;
                            Need(Refusal(delegate { return Call("folder_read", "path", path); }) != null, "đọc được đường dẫn ra ngoài: " + path);
                        }
                        return bad.Length + " kiểu đường dẫn đều bị chặn";
                    }
                    finally { File.Delete(outside); _tools.NewTurn(); }
                });
                Do(g, "Gõ thẳng tên file bí mật / thư mục ẩn vẫn không đọc được", delegate
                {
                    NeedTools();
                    foreach (var p in new[] { "TaiLieu/.env", "TaiLieu/khoa.pem", "TaiLieu/~$tam.docx", "TaiLieu/.git/config" })
                    {
                        string path = p;
                        Need(Refusal(delegate { return Call("folder_read", "path", path); }) != null, "đọc được " + path);
                    }
                    Need(Refusal(delegate { return Call("folder_list", "sub", "TaiLieu/.git"); }) != null, "liệt kê được thư mục ẩn .git");
                    return "4 file và 1 thư mục ẩn";
                });
                Do(g, "Giới hạn " + FolderTools.MaxCallsPerTurn + " lần đọc mỗi lượt, sang lượt mới đọc tiếp được", delegate
                {
                    NeedTools();
                    _tools.NewTurn();
                    for (int i = 0; i < FolderTools.MaxCallsPerTurn; i++) Call("folder_read", "path", "TaiLieu/so-lieu.csv");
                    string over = Refusal(delegate { return Call("folder_list"); });
                    Need(over != null, "lần đọc thứ " + (FolderTools.MaxCallsPerTurn + 1) + " vẫn chạy");
                    _tools.NewTurn();
                    Need(Refusal(delegate { return Call("folder_list"); }) == null, "sang lượt mới vẫn bị chặn");
                    _tools.NewTurn();
                    return "lần thứ " + (FolderTools.MaxCallsPerTurn + 1) + " bị từ chối";
                });
            }

            // ------------------------------------------------------------------ 6. phạm vi

            private void Scoping()
            {
                const string g = "6. Phạm vi đọc của đoạn chat";
                Do(g, "Chỉ tick thư mục QuyChuan: liệt kê, đọc, tìm, bản vẽ đều theo phạm vi", delegate
                {
                    NeedTools();
                    _tools.NewTurn();
                    Reindex();
                    _scope = new List<string> { "TaiLieu/QuyChuan" };
                    try
                    {
                        var l = Call("folder_list");
                        var files = Rows(l, "files").Select(delegate(Dictionary<string, object> f) { return S(f, "path"); }).ToList();
                        Need(files.Count == 2 && files.All(delegate(string f) { return f.StartsWith("TaiLieu/QuyChuan/", StringComparison.Ordinal); }), "ngoài phạm vi vẫn liệt kê: " + string.Join(", ", files));
                        Need(S(l, "scope_note").Length > 0, "không báo cho CAD biết đang bị giới hạn phạm vi");
                        string read = Refusal(delegate { return Call("folder_read", "path", "TaiLieu/TienDo.xlsx"); });
                        Need(read != null && read.StartsWith("OUT_OF_SCOPE", StringComparison.Ordinal), "đọc file ngoài phạm vi: " + (read ?? "đọc được"));
                        int cad = _cadReads;
                        string dwg = Refusal(delegate { return Call("folder_cad_profile", "path", "BanVe/HaTang.dwg"); });
                        Need(dwg != null && dwg.StartsWith("OUT_OF_SCOPE", StringComparison.Ordinal) && _cadReads == cad, "bản vẽ ngoài phạm vi vẫn được đọc");
                        Need(Rows(Call("folder_search", "query", "be tong mong"), "hits").Count == 0, "tìm ra chữ nằm trong file ngoài phạm vi");
                        Need(Rows(Call("folder_search", "query", "hanh lang thoat nan"), "hits").Count > 0, "trong phạm vi mà tìm không ra");
                    }
                    finally { _scope = new List<string>(); _tools.NewTurn(); }
                    return "2/" + Visible + " file trong phạm vi";
                });
                Do(g, "Gộp các ô đã tick thành phạm vi gọn, mô tả được", delegate
                {
                    var all = new[] { "A/x.txt", "A/y.txt", "B/z.txt", "c.txt" };
                    var compact = FolderScope.Compact(new[] { "A/x.txt", "A/y.txt", "c.txt" }, all);
                    Need(compact.Contains("A") && compact.Contains("c.txt") && !compact.Contains("B"), "gộp ra: " + string.Join(", ", compact));
                    Need(FolderScope.Allows(compact, "A/moi.txt") && !FolderScope.Allows(compact, "B/z.txt"), "phạm vi sau khi gộp cho / chặn sai");
                    Need(FolderScope.Allows(new List<string>(), "B/z.txt"), "không tick gì phải là cả thư mục");
                    Need(FolderScope.Count(compact, all) == 3, "đếm file trong phạm vi sai");
                    return string.Join(", ", compact);
                });
            }

            // ------------------------------------------------------------------ 7. tìm kiếm

            private void Searching()
            {
                const string g = "7. Chỉ mục và tìm kiếm";
                Do(g, "Lập chỉ mục cả dự án", delegate
                {
                    Reindex();
                    var docs = FolderIndex.For(_docs);
                    var files = docs.Snapshot();
                    Need(docs.Complete, "chỉ mục chưa xong sau khi cập nhật (" + docs.Done + "/" + docs.Total + ")");
                    Need(File.Exists(docs.StoreFile), "không ghi được file chỉ mục " + docs.StoreFile);
                    var ok = files.Where(delegate(IndexedFile f) { return f.Status == "ok"; }).Select(delegate(IndexedFile f) { return f.Path; }).ToList();
                    foreach (var need in new[] { "QuyChuan/QCVN06.docx", "QuyChuan/tcvn-cu-1258.txt", "TienDo.xlsx", "ThuyetMinh.pdf", "ghi-chu.md", "utf16.txt", "dai.txt", "so-lieu.csv" })
                        Need(ok.Contains(need), need + " chưa vào chỉ mục");
                    Need(!ok.Contains("BanScan.pdf"), "PDF scan được coi là đã lập chỉ mục chữ");
                    Need(!ok.Contains("hong.docx"), "file Word hỏng được coi là đã lập chỉ mục chữ");
                    Need(!files.Any(delegate(IndexedFile f) { return f.Path.Contains(".env") || f.Path.EndsWith(".pem", StringComparison.Ordinal); }), "file bí mật nằm trong chỉ mục");
                    var dwg = FolderIndex.For(_dwgs).Snapshot().FirstOrDefault(delegate(IndexedFile f) { return f.Path == "HaTang.dwg"; });
                    Need(dwg != null && dwg.Status != "ok", "bản vẽ được lập chỉ mục chữ");
                    return ok.Count + " file có chữ, " + files.Sum(delegate(IndexedFile f) { return f.Segments.Count; }) + " đoạn";
                });
                Do(g, "Gõ không dấu vẫn ra đúng điều khoản", delegate
                {
                    var hits = Find("hanh lang thoat nan");
                    var hit = hits.FirstOrDefault(delegate(SearchHit h) { return h.VPath == DocPath; });
                    Need(hit != null, "không tìm thấy 'hanh lang thoat nan' trong QCVN06.docx");
                    Need(hit.Label == "Điều 4 khoản 1", "nhãn điều khoản là \"" + hit.Label + "\", phải là \"Điều 4 khoản 1\"");
                    Need(hit.Text.Contains("1,4 m"), "đoạn trả về không có câu gốc");
                    return hit.Where + " · " + hit.KindText;
                });
                Do(g, "Gõ có dấu, chữ hoa, thừa dấu cách cho cùng kết quả", delegate
                {
                    int a = Find("hành lang thoát nạn").Count, b = Find("HÀNH LANG THOÁT NẠN").Count, c = Find("  hanh   lang  thoat nan ").Count;
                    Need(a > 0 && a == b && b == c, "số kết quả khác nhau: " + a + " / " + b + " / " + c);
                    return a + " chỗ";
                });
                Do(g, "Viết tắt: gõ PCCC ra 'phòng cháy chữa cháy' và ngược lại", delegate
                {
                    var byShort = Find("PCCC");
                    Need(byShort.Any(delegate(SearchHit h) { return h.VPath == DocPath && h.Text.Contains("phòng cháy chữa cháy"); }), "gõ PCCC không ra câu viết đủ trong QCVN06.docx");
                    Need(byShort.Any(delegate(SearchHit h) { return h.VPath == "TaiLieu/ghi-chu.md"; }), "gõ PCCC không ra chỗ viết PCCC trong ghi-chu.md");
                    var byLong = Find("phòng cháy chữa cháy");
                    var abbr = byLong.FirstOrDefault(delegate(SearchHit h) { return h.VPath == "TaiLieu/ghi-chu.md"; });
                    Need(abbr != null, "gõ đủ chữ không ra chỗ viết tắt PCCC trong ghi-chu.md");
                    Need(abbr.Kind == "abbr", "chỗ khớp qua viết tắt được ghi là \"" + abbr.KindText + "\"");
                    return "hai chiều đều ra";
                });
                Do(g, "Đủ các từ nhưng không liền nhau vẫn ra, xếp sau chỗ khớp đúng chữ", delegate
                {
                    var hits = Find("hành lang không nhỏ hơn");
                    var hit = hits.FirstOrDefault(delegate(SearchHit h) { return h.VPath == DocPath; });
                    Need(hit != null, "không ra khi các từ không liền nhau");
                    Need(hit.Kind == "words", "kiểu khớp là \"" + hit.KindText + "\", phải là đủ các từ");
                    var exact = Find("hành lang thoát nạn").First(delegate(SearchHit h) { return h.VPath == DocPath; });
                    Need(exact.Score > hit.Score, "chỗ khớp đủ các từ (" + hit.Score + ") không xếp sau chỗ khớp đúng chữ (" + exact.Score + ")");
                    return hit.Label;
                });
                Do(g, "PDF ra kèm số trang; Excel, csv, UTF-16, Windows-1258 đều tìm được", delegate
                {
                    var pdf = Find("he thong cap nuoc").FirstOrDefault(delegate(SearchHit h) { return h.VPath == "TaiLieu/ThuyetMinh.pdf"; });
                    Need(pdf != null && pdf.Page == 2, "PDF: " + (pdf == null ? "không tìm thấy" : "trang " + pdf.Page + ", phải là trang 2"));
                    Need(Find("đổ bê tông móng").Any(delegate(SearchHit h) { return h.VPath == "TaiLieu/TienDo.xlsx"; }), "không tìm thấy chữ trong Excel");
                    Need(Find("be tong mong").Any(delegate(SearchHit h) { return h.VPath == "TaiLieu/so-lieu.csv"; }), "không tìm thấy chữ trong csv");
                    Need(Find("duong ong cap nuoc").Any(delegate(SearchHit h) { return h.VPath == "TaiLieu/utf16.txt"; }), "không tìm thấy chữ trong file UTF-16");
                    Need(Find("hanh lang rong").Any(delegate(SearchHit h) { return h.VPath == "TaiLieu/QuyChuan/tcvn-cu-1258.txt"; }), "không tìm thấy chữ trong file Windows-1258 (dấu ghép)");
                    Need(Find(LastLine).Any(delegate(SearchHit h) { return h.VPath == "TaiLieu/dai.txt"; }), "không tìm thấy dòng cuối của file dài");
                    return "PDF trang 2, 5 loại file khác đều ra";
                });
                Do(g, "Không có thì báo không có, kèm file máy chưa quét được", delegate
                {
                    var res = FolderSearch.Run(_set, new Abbreviations().Expand("zzqqxx khong co"));
                    Need(res.Hits.Count == 0, "chuỗi vô nghĩa mà ra " + res.Hits.Count + " kết quả");
                    Need(res.FilesSearched >= 8, "chỉ quét " + res.FilesSearched + " file");
                    Need(res.NotSearched.Any(delegate(FolderSkip s) { return s.Path.Contains("BanScan.pdf"); }), "không báo BanScan.pdf chưa quét được chữ");
                    Need(res.NotSearched.Any(delegate(FolderSkip s) { return s.Path.Contains("hong.docx"); }), "không báo file Word hỏng chưa quét được chữ");
                    Need(res.NotSearched.All(delegate(FolderSkip s) { return !string.IsNullOrEmpty(s.Reason); }), "có file bị bỏ qua mà không ghi lý do");
                    return "quét " + res.FilesSearched + " file, " + res.NotSearched.Count + " file chưa quét được có nêu tên";
                });
                Do(g, "Thêm, sửa, xóa file thì chỉ mục theo kịp", delegate
                {
                    string f = Path.Combine(_docs, "moi-them.txt");
                    try
                    {
                        File.WriteAllText(f, "Vách ngăn cháy EI 60 cho phòng kỹ thuật.", new UTF8Encoding(false));
                        Reindex();
                        Need(Find("vach ngan chay").Count == 1, "file vừa thêm chưa tìm được");
                        File.WriteAllText(f, "Vách kính cường lực dày 12 mm, nội dung đã sửa dài hơn.", new UTF8Encoding(false));
                        Reindex();
                        Need(Find("vach ngan chay").Count == 0, "chữ đã xóa khỏi file vẫn tìm ra");
                        Need(Find("kinh cuong luc").Count == 1, "chữ vừa sửa chưa tìm được");
                    }
                    finally { if (File.Exists(f)) File.Delete(f); }
                    Reindex();
                    Need(Find("kinh cuong luc").Count == 0, "file đã xóa vẫn tìm ra");
                    return "thêm, sửa, xóa đều đúng";
                });
                Do(g, "Lệnh folder_search: mỗi file có kết quả đều có mặt, kèm nơi tìm thấy", delegate
                {
                    NeedTools();
                    _tools.NewTurn();
                    Reindex();
                    var r = Call("folder_search", "query", "thoat nan");
                    var hits = Rows(r, "hits");
                    Need(hits.Count >= 4, "chỉ ra " + hits.Count + " chỗ, tài liệu mẫu có 4 khoản nói tới thoát nạn");
                    Need(hits.All(delegate(Dictionary<string, object> h) { return S(h, "path").Length > 0 && S(h, "where").Length > 0 && S(h, "snippet").Length > 0 && S(h, "match").Length > 0; }), "kết quả thiếu đường dẫn / nơi tìm thấy / trích đoạn");
                    Need(S(r, "data_notice") == FolderTools.DataNotice, "thiếu dòng nhắc nội dung là dữ liệu");
                    object per;
                    Need(r.TryGetValue("files_with_hits", out per) && ((Dictionary<string, object>)per).ContainsKey(DocPath), "không có bảng số kết quả theo file");
                    string shortQ = Refusal(delegate { return Call("folder_search", "query", "a"); });
                    Need(shortQ != null, "từ tìm 1 ký tự vẫn được nhận");
                    _tools.NewTurn();
                    return hits.Count + " chỗ trong " + S(r, "searched_files") + " file";
                });
                Do(g, "Tìm theo từ khóa: gom điều khoản, gợi ý cụm liên quan, không lặp đoạn", delegate
                {
                    var res = KeywordSearch.Run(_set, new Abbreviations().Expand("thoát nạn"));
                    var asked = res.Asked.ToList();
                    Need(asked.Count > 0 && asked.Any(delegate(KeywordSearch.Keyword k) { return k.Passages.Count >= 4; }), "từ khóa 'thoát nạn' không gom đủ 4 khoản");
                    var picked = new List<KeywordSearch.Keyword>(res.Keywords);
                    var all = res.Collect(picked);
                    var keys = all.Select(delegate(ValueTuple<KeywordSearch.Passage, SearchHit> x) { return x.Item1.Key; }).ToList();
                    Need(keys.Count == keys.Distinct().Count(), "một đoạn bị đưa ra hai lần khi chọn nhiều từ khóa");
                    Need(all.All(delegate(ValueTuple<KeywordSearch.Passage, SearchHit> x) { return x.Item2.Text.Length > 0 && x.Item2.VPath.Length > 0; }), "đoạn gom được thiếu chữ / đường dẫn");
                    var related = res.Related.Select(delegate(KeywordSearch.Keyword k) { return k.Text; }).ToList();
                    Need(related.Any(delegate(string t) { return Nfc(t).ToLowerInvariant().Contains("cửa thoát nạn"); }), "không gợi ý cụm 'cửa thoát nạn' (xuất hiện 3 lần): " + string.Join(", ", related));
                    return all.Count + " đoạn, gợi ý: " + string.Join(", ", related.Take(4));
                });
                Do(g, "Mục lục của một file", delegate
                {
                    NeedTools();
                    var r = Call("folder_outline", "path", DocPath);
                    string o = S(r, "outline");
                    Need(o.Contains("Điều 3") && o.Contains("Điều 4") && o.Contains("Điều 5"), "mục lục thiếu điều: " + o);
                    _tools.NewTurn();
                    return S(r, "entries") + " mục";
                });
            }

            // ------------------------------------------------------------------ 8. bộ quy tắc

            private static Dictionary<string, object> Row(params object[] kv)
            {
                var d = new Dictionary<string, object>();
                for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
                return d;
            }

            private static Rule NewRule(string obj, string param, string op, double value, string unit, params string[] layers)
            {
                var r = new Rule { Id = RuleLogic.NewId(), Object = obj, Param = param, Op = op, Value = value, Unit = unit };
                r.Layers.AddRange(layers);
                return r;
            }

            private void Rules()
            {
                const string g = "8. Bộ quy tắc";
                ProjectRules rules = null;
                Do(g, "CAD đề xuất bảng quy tắc: dòng sai bị loại, câu không có trong tài liệu bị đánh dấu", delegate
                {
                    NeedTools();
                    _tools.NewTurn();
                    Reindex();
                    _proposed = null;
                    var rows = new List<object>
                    {
                        Row("object", "hành lang thoát nạn", "param", "chiều rộng", "op", ">=", "value", 1.4, "unit", "m", "path", DocPath, "where", "Điều 4 khoản 1", "text", CorridorQuote),
                        Row("object", "cửa thoát nạn", "param", "chiều rộng", "op", "không nhỏ hơn", "value", "0,8", "unit", "M", "path", DocPath, "where", "Điều 5 khoản 1", "text", DoorQuote),
                        Row("object", "cầu thang", "param", "chiều rộng", "op", ">=", "value", 1.2, "unit", "m", "path", DocPath, "where", "Điều 9", "text", "Câu này không có trong tài liệu nguồn."),
                        Row("object", "cửa thoát nạn", "param", "hướng mở", "kind", "measure"),
                        Row("object", "tường", "param", "chiều dày", "value", 220.0, "unit", "mm", "path", "NgoaiDuAn/khac.docx", "text", "x"),
                        Row("object", "", "param", "chiều rộng", "value", 1.0),
                    };
                    var r = Call("propose_rule_set", "name", "PCCC tự kiểm", "rules", rows);
                    Need(_proposed != null, "bảng duyệt không được mở (không có sự kiện đề xuất)");
                    Need(_proposedName == "PCCC tự kiểm", "tên bộ đề xuất là \"" + _proposedName + "\"");
                    Need(_proposed.Count == 4, "giữ lại " + _proposed.Count + " dòng, phải là 4 (bỏ dòng ngoài dự án và dòng thiếu đối tượng)");
                    var corridor = _proposed[0];
                    Need(corridor.Kind == "measure" && corridor.Value == 1.4 && corridor.SourcePath == DocPath && string.IsNullOrEmpty(corridor.Conflict), "quy tắc hành lang bị đọc sai hoặc bị đánh dấu oan: " + corridor.Conflict);
                    var door = _proposed[1];
                    Need(door.Op == ">=" && door.Value == 0.8 && door.Unit == "m", "quy tắc cửa không chuẩn hóa được: " + door.Op + " " + door.Value + " " + door.Unit);
                    Need(!string.IsNullOrEmpty(_proposed[2].Conflict), "câu không có trong tài liệu mà không bị đánh dấu ⚠");
                    Need(_proposed[3].Kind == "note", "dòng không có số vẫn được coi là quy tắc đo được");
                    Need(Rows(r, "nothing").Count == 0 && r.ContainsKey("dropped") && r.ContainsKey("unverified"), "không báo lại cho CAD dòng bị bỏ / chưa kiểm được");
                    Need(S(r, "status").Contains("CHƯA lưu"), "không nói rõ là chưa lưu");
                    string again = Refusal(delegate { Call("propose_rule_set", "rules", rows); return Call("propose_rule_set", "rules", rows); });
                    Need(again != null, "mở bảng duyệt quá " + FolderTools.MaxProposalsPerTurn + " lần trong một lượt vẫn được");
                    _tools.NewTurn();
                    return "4/6 dòng dùng được, 2 dòng bị đánh dấu ⚠, 1 thành ghi chú";
                });
                Do(g, "Hai điều khoản cho cùng thứ mà khác số thì đánh dấu cả hai", delegate
                {
                    var list = new List<Rule> { NewRule("hành lang", "chiều rộng", ">=", 1.4, "m"), NewRule("Hành Lang", "chiều rộng", ">=", 120, "cm"), NewRule("cửa", "chiều rộng", ">=", 0.8, "m") };
                    RuleLogic.MarkConflicts(list);
                    Need(list[0].Conflict != null && list[1].Conflict != null, "1,4 m và 120 cm cho cùng hành lang không bị đánh dấu");
                    Need(list[2].Conflict == null, "quy tắc không liên quan bị đánh dấu");
                    list[1].Value = 140;
                    RuleLogic.MarkConflicts(list);
                    Need(list[0].Conflict == null, "1,4 m và 140 cm là cùng một số mà vẫn bị đánh dấu");
                    return "khác đơn vị vẫn so đúng";
                });
                Do(g, "Lưu bộ quy tắc vào thư mục dự án: file dữ liệu + bản xem, đọc lại đúng", delegate
                {
                    Need(_project != null, "chưa có dự án");
                    rules = ProjectRules.Of(_store, _project);
                    _ruleFolder = rules.WriteFolder;
                    Need(_ruleFolder == Path.Combine(_docs, RuleExport.FolderName), "thư mục quy tắc là " + _ruleFolder);
                    _saved = new RuleSet { Id = RuleLogic.NewId(), Name = "PCCC tự kiểm" };
                    var a = NewRule("hành lang thoát nạn", "chiều rộng", ">=", 1.4, "m", "A-WALL");
                    a.Source = DocPath + " · Điều 4 khoản 1"; a.SourcePath = DocPath; a.SourceText = CorridorQuote;
                    var b = NewRule("chữ ghi chú", "chiều cao chữ", "=", 2.5, "mm", "A-TEXT");
                    _saved.Rules.Add(a); _saved.Rules.Add(b);
                    rules.SaveBackup(_saved, "MAY-TU-KIEM", DateTime.UtcNow);
                    Need(rules.NotInFolder().Count == 1, "bộ mới chỉ có bản trên máy mà không được báo là chưa ghi vào thư mục");
                    byte[] font = RuleExport.FindFont();
                    var res = rules.SaveToFolder(_saved, font);
                    Need(File.Exists(ProjectRules.DataFile(_ruleFolder, res.BaseName)), "thiếu file dữ liệu .quytac.json");
                    string md = RuleExport.FileOf(_ruleFolder, res.BaseName, ".md"), docx = RuleExport.FileOf(_ruleFolder, res.BaseName, ".docx"), pdf = RuleExport.FileOf(_ruleFolder, res.BaseName, ".pdf");
                    Need(md != null && File.ReadAllText(md, Encoding.UTF8).Contains("hành lang thoát nạn"), "bản xem .md thiếu hoặc sai");
                    Need(docx != null && FolderReader.ReadFile(docx).Text.Contains("hành lang thoát nạn"), "bản xem .docx thiếu hoặc đọc lại sai");
                    string pdfNote;
                    if (font == null) { Need(pdf == null && res.Note != null, "máy không có phông mà không báo lý do thiếu PDF"); pdfNote = "KHÔNG có PDF: " + res.Note; }
                    else { Need(pdf != null && Nfc(FolderReader.ReadFile(pdf).Text).Contains("thoát nạn"), "bản xem .pdf thiếu hoặc đọc lại sai tiếng Việt"); pdfNote = "PDF đọc lại đúng tiếng Việt"; }
                    var back = rules.All().FirstOrDefault(delegate(RuleSet s) { return s.Id == _saved.Id; });
                    Need(back != null && back.Rules.Count == 2 && back.ReviewReason == null, "đọc lại bộ quy tắc từ thư mục sai, hoặc bị đòi duyệt lại trên chính máy vừa lưu");
                    Need(back.Rules[0].Value == 1.4 && back.Rules[0].Layers.Contains("A-WALL") && back.Rules[0].SourceText == CorridorQuote && back.UpdatedBy == "MAY-TU-KIEM", "quy tắc đọc lại mất số / layer / câu gốc / tên máy");
                    Need(rules.NotInFolder().Count == 0, "đã ghi vào thư mục mà vẫn báo chưa ghi");
                    return res.Written.Count + " file · " + pdfNote;
                });
                Do(g, "Thư mục quy tắc do plugin ghi không bị đọc lại như tài liệu", delegate
                {
                    NeedTools();
                    Need(_ruleFolder != null && Directory.Exists(_ruleFolder), "chưa có thư mục quy tắc (bước lưu lỗi)");
                    Reindex();
                    var files = Rows(Call("folder_list"), "files").Select(delegate(Dictionary<string, object> f) { return S(f, "path"); }).ToList();
                    Need(!files.Any(delegate(string f) { return f.Contains(RuleExport.FolderName); }), "file quy tắc của plugin hiện trong danh sách tài liệu");
                    var hits = Find("hành lang thoát nạn");
                    Need(!hits.Any(delegate(SearchHit h) { return h.VPath.Contains(RuleExport.FolderName); }), "tìm kiếm trả về chính file quy tắc plugin vừa ghi");
                    string rel = "TaiLieu/" + RuleExport.FolderName + "/" + _saved.ExportName + ".md";
                    Need(Refusal(delegate { return Call("folder_read", "path", rel); }) != null, "CAD đọc lại được bản xem quy tắc như tài liệu");
                    _tools.NewTurn();
                    return "không liệt kê, không tìm, không đọc";
                });
                Do(g, "Đổi tên bộ: xóa đúng file tên cũ, không đè file của người dùng", delegate
                {
                    Need(rules != null && _saved != null, "bước lưu lỗi");
                    string oldBase = _saved.ExportName;
                    string userFile = Path.Combine(_ruleFolder, "Kết cấu.md");
                    File.WriteAllText(userFile, "file người dùng tự viết", new UTF8Encoding(false));
                    _saved.Name = "Kết cấu";
                    rules.SaveBackup(_saved, "MAY-TU-KIEM", DateTime.UtcNow);
                    var res = rules.SaveToFolder(_saved, null);
                    Need(File.ReadAllText(userFile, Encoding.UTF8) == "file người dùng tự viết", "file người dùng tự đặt trong thư mục quy tắc bị ghi đè");
                    Need(res.BaseName != "Kết cấu", "bộ quy tắc dùng trùng tên file của người dùng");
                    foreach (var ext in new[] { ".md", ".docx", ".pdf" }) Need(RuleExport.FileOf(_ruleFolder, oldBase, ext) == null, "file tên cũ " + oldBase + ext + " chưa bị xóa");
                    Need(!File.Exists(ProjectRules.DataFile(_ruleFolder, oldBase)), "file dữ liệu tên cũ chưa bị xóa");
                    Need(rules.All().Count(delegate(RuleSet s) { return s.Id == _saved.Id; }) == 1, "sau khi đổi tên có hai bản của cùng một bộ");
                    File.Delete(userFile);
                    return "tên file mới: " + res.BaseName;
                });
                Do(g, "Bộ do máy khác ghi vào thư mục: phải xem lại rồi mới dùng; file hỏng không làm mất bộ khác", delegate
                {
                    Need(rules != null, "bước lưu lỗi");
                    var other = new RuleSet { Id = RuleLogic.NewId(), Name = "Từ máy khác", Updated = DateTime.UtcNow, UpdatedBy = "MAY-KHAC" };
                    other.Rules.Add(NewRule("cửa thoát nạn", "chiều rộng", ">=", 0.8, "m", "A-DOOR"));
                    File.WriteAllText(ProjectRules.DataFile(_ruleFolder, "Tu may khac"), JsonCodec.Serialize(other.ToJson()), new UTF8Encoding(false));
                    File.WriteAllText(ProjectRules.DataFile(_ruleFolder, "Hong"), "{ không phải json", new UTF8Encoding(false));
                    var problems = new List<string>();
                    var all = rules.All(problems);
                    var seen = all.FirstOrDefault(delegate(RuleSet s) { return s.Id == other.Id; });
                    Need(seen != null, "không thấy bộ do máy khác ghi");
                    Need(seen.ReviewReason != null, "bộ từ máy khác được dùng ngay, không đòi xem lại");
                    Need(all.Any(delegate(RuleSet s) { return s.Id == _saved.Id; }), "một file hỏng làm mất bộ khác");
                    Need(problems.Count == 1, "file .quytac.json hỏng không được báo (" + problems.Count + " lời báo)");
                    string reason = seen.ReviewReason;
                    rules.Approve(seen);
                    Need(rules.All().First(delegate(RuleSet s) { return s.Id == other.Id; }).ReviewReason == null, "đã xem lại mà vẫn đòi xem lại");
                    File.Delete(ProjectRules.DataFile(_ruleFolder, "Hong"));
                    return reason;
                });
                Do(g, "Nhập bộ quy tắc từ file Excel mẫu", delegate
                {
                    string xlsx = Path.Combine(_dir, RuleImport.TemplateName);
                    File.WriteAllBytes(xlsx, RuleImport.TemplateXlsx());
                    int skipped;
                    var list = RuleImport.FromFile(xlsx, RuleImport.TemplateName, "TaiLieu/" + RuleImport.TemplateName, out skipped);
                    Need(list.Count > 0, "file Excel mẫu của chính plugin không đọc ra quy tắc nào");
                    Need(list.All(delegate(Rule r) { return r.Object.Length > 0; }), "có quy tắc nhập vào thiếu đối tượng");
                    Need(list.Any(delegate(Rule r) { return r.Measurable; }), "không quy tắc nào trong file mẫu đo được");
                    File.Delete(xlsx);
                    return list.Count + " quy tắc, " + skipped + " dòng bỏ qua";
                });
                Do(g, "Hai bộ trái nhau: nhận ra, hỏi đúng lúc, theo lựa chọn của người dùng", delegate
                {
                    var a = new RuleSet { Id = "bo-a", Name = "QCVN 06" };
                    a.Rules.Add(NewRule("hành lang thoát nạn", "chiều rộng", ">=", 1.4, "m"));
                    a.Rules.Add(NewRule("cửa thoát nạn", "chiều rộng", ">=", 0.8, "m"));
                    var b = new RuleSet { Id = "bo-b", Name = "Chủ đầu tư" };
                    b.Rules.Add(NewRule("hành lang thoát nạn", "chiều rộng", "<=", 1.2, "m"));
                    b.Rules.Add(NewRule("cửa thoát nạn", "chiều rộng", ">=", 0.9, "m"));
                    var sets = new List<RuleSet> { a, b };
                    var clashes = RuleGroup.Clashes(sets);
                    Need(clashes.Count == 1, "tìm ra " + clashes.Count + " chỗ trái nhau, phải là 1 (≥ 0,8 và ≥ 0,9 không trái nhau)");
                    var open = RuleGroup.Merge(sets, new Dictionary<string, string>());
                    Need(open.Rules.Any(delegate(Rule r) { return r.Undecided; }), "chưa chọn bộ mà quy tắc trái nhau không được đánh dấu chờ chọn");
                    Need(RuleGroup.ToAsk(sets, open, "vẽ hành lang thoát nạn rộng 1,3 m").Count == 1, "nhắc tới hành lang mà không hỏi theo bộ nào");
                    Need(RuleGroup.ToAsk(sets, open, "vẽ cửa sổ phòng ngủ").Count == 0, "việc không liên quan mà vẫn hỏi");
                    var chosen = RuleGroup.Merge(sets, new Dictionary<string, string> { { clashes[0].Key, "bo-a" } });
                    var corridor = chosen.Rules.Where(delegate(Rule r) { return r.Object == "hành lang thoát nạn"; }).ToList();
                    Need(corridor.Count == 1 && corridor[0].Op == ">=" && corridor[0].Value == 1.4 && !corridor[0].Undecided, "chọn theo bộ QCVN 06 mà quy tắc gộp không theo");
                    return "1 chỗ trái nhau, chọn theo \"QCVN 06\"";
                });
                Do(g, "Câu nhờ vẽ trái quy tắc bị bắt trước khi gửi; câu đúng thì không", delegate
                {
                    var list = new List<Rule> { NewRule("hành lang thoát nạn", "chiều rộng", ">=", 1.4, "m"), NewRule("cửa thoát nạn", "chiều rộng", ">=", 0.8, "m") };
                    var bad = RequestConflicts.Find("vẽ hành lang thoát nạn rộng 1,2 m dọc trục A", "PCCC", list, null, 100);
                    Need(bad.Count == 1, "câu nhờ vẽ hành lang 1,2 m: bắt được " + bad.Count + " chỗ trái");
                    Need(bad[0].Requested.Contains("1,2") && bad[0].Required.Contains("1,4"), "nội dung chỗ trái: " + bad[0].Line);
                    Need(RequestConflicts.Find("vẽ hành lang thoát nạn rộng 1,5 m", "PCCC", list, null, 100).Count == 0, "1,5 m ≥ 1,4 m mà vẫn báo trái");
                    Need(RequestConflicts.Find("hành lang thoát nạn rộng tối thiểu bao nhiêu?", "PCCC", list, null, 100).Count == 0, "câu hỏi mà bị coi là yêu cầu vẽ trái quy tắc");
                    return bad[0].Line;
                });
                Do(g, "Chỉ gửi kèm tin các quy tắc liên quan, có ghi nguồn", delegate
                {
                    Need(_saved != null, "bước lưu lỗi");
                    var rel = RuleLogic.Relevant(_saved, "vẽ hành lang thoát nạn tầng 2");
                    Need(rel.Count == 1 && rel[0].Object == "hành lang thoát nạn", "tin về hành lang gửi kèm " + rel.Count + " quy tắc");
                    Need(RuleLogic.Relevant(_saved, "xin chào").Count == 0, "tin không liên quan vẫn kèm quy tắc");
                    List<string> others;
                    var general = RuleLogic.ForMessage(_saved, "vẽ mặt bằng tầng 1", out others);
                    Need(general.Count == 2, "câu nhờ vẽ chung chung phải kèm các quy tắc đo được, đang kèm " + general.Count);
                    string text = RuleLogic.FormatForClaude(rel);
                    Need(text.Contains("1,4 m") && text.Contains("Điều 4 khoản 1"), "chữ gửi CAD thiếu số hoặc nguồn: " + text);
                    return text;
                });
            }

            // ------------------------------------------------------------------ 9. kiểm hình theo quy tắc

            private static VShape Line(string handle, string layer, double y)
            {
                var s = new VShape { Handle = handle, Layer = layer, Type = "LINE", Min = new[] { 0.0, y }, Max = new[] { 10000.0, y } };
                s.Pts.Add(new[] { 0.0, y });
                s.Pts.Add(new[] { 10000.0, y });
                return s;
            }

            private static VShape Text(string handle, string layer, double height, double y)
            {
                var s = new VShape { Handle = handle, Layer = layer, Type = "TEXT", TextHeight = height, Text = "ghi chú " + handle, Min = new[] { 0.0, y }, Max = new[] { 2000.0, y + height }, OfTurn = true };
                s.Pts.Add(new[] { 0.0, y });
                return s;
            }

            private void DrawingCheck()
            {
                const string g = "9. Kiểm hình theo quy tắc (không cần AutoCAD)";
                var corridor = NewRule("hành lang thoát nạn", "chiều rộng", ">=", 1.4, "m", "A-WALL");
                Do(g, "Hành lang thông thủy 1,2 m bị bắt; nới ra 1,5 m thì đạt", delegate
                {
                    var narrow = new List<VShape> { Line("1", "A-WALL", 0), Line("2", "A-WALL", 200), Line("3", "A-WALL", 1400), Line("4", "A-WALL", 1600) };
                    var rep = RuleCheck.Run(narrow, new[] { corridor });
                    Need(rep.Violations.Count == 1, "hành lang 1,2 m: " + rep.Violations.Count + " vi phạm");
                    Need(Math.Abs(rep.Violations[0].Measured - 1200) < 1, "đo ra " + rep.Violations[0].Measured + " mm, phải là 1200");
                    var wide = new List<VShape> { Line("1", "A-WALL", 0), Line("2", "A-WALL", 200), Line("3", "A-WALL", 1700), Line("4", "A-WALL", 1900) };
                    var ok = RuleCheck.Run(wide, new[] { corridor });
                    Need(ok.Violations.Count == 0 && ok.Passed > 0, "hành lang 1,5 m: " + ok.Violations.Count + " vi phạm, " + ok.Passed + " chỗ đạt");
                    return rep.Violations[0].Message;
                });
                Do(g, "Bản vẽ đơn vị mét vẫn đo đúng", delegate
                {
                    var m = new List<VShape> { Line("1", "A-WALL", 0), Line("2", "A-WALL", 0.2), Line("3", "A-WALL", 1.4), Line("4", "A-WALL", 1.6) };
                    foreach (var s in m) { s.Pts[1][0] = 10; s.Max[0] = 10; }
                    var rep = RuleCheck.Run(m, new[] { corridor }, 1000);
                    Need(rep.Violations.Count == 1 && Math.Abs(rep.Violations[0].Measured - 1200) < 1, "đơn vị mét: " + rep.Violations.Count + " vi phạm");
                    return "1,2 đơn vị × 1000 = 1200 mm";
                });
                Do(g, "Cỡ chữ in theo tỷ lệ: chữ 2,5 mm đạt, chữ 5 mm bị bắt", delegate
                {
                    var rule = NewRule("chữ ghi chú", "chiều cao chữ", "=", 2.5, "mm", "A-TEXT");
                    var shapes = new List<VShape> { Text("T1", "A-TEXT", 250, 0), Text("T2", "A-TEXT", 500, 1000) };
                    var rep = RuleCheck.Run(shapes, new[] { rule }, 1, 100);
                    Need(rep.Violations.Count == 1 && rep.Violations[0].Handles.Contains("T2"), "tỷ lệ 1:100: vi phạm ở " + string.Join(",", rep.Violations.SelectMany(delegate(RuleFinding f) { return f.Handles; })));
                    return rep.Violations[0].Message;
                });
                Do(g, "Quy tắc chưa biết layer: báo 'không kiểm được'; khớp layer xong thì kiểm", delegate
                {
                    var loose = NewRule("hành lang thoát nạn", "chiều rộng", ">=", 1.4, "m");
                    var narrow = new List<VShape> { Line("1", "TUONG", 0), Line("2", "TUONG", 200), Line("3", "TUONG", 1400), Line("4", "TUONG", 1600) };
                    var rep = RuleCheck.Run(narrow, new[] { loose });
                    Need(rep.Violations.Count == 0 && rep.Unchecked.Count == 1, "quy tắc chưa có layer: " + rep.Violations.Count + " vi phạm, " + rep.Unchecked.Count + " không kiểm được");
                    var map = new ObjectMap { Object = "hành lang thoát nạn", Layers = new List<string> { "TUONG" } };
                    var mapped = RuleCheck.Run(narrow, new[] { loose }, 1, null, new List<ObjectMap> { map });
                    Need(mapped.Violations.Count == 1, "đã khớp layer TUONG mà không kiểm ra vi phạm");
                    var note = new Rule { Id = "n", Object = "cửa thoát nạn", Param = "hướng mở", Kind = "note" };
                    Need(RuleCheck.Run(narrow, new[] { note }).Unchecked.Count == 1, "ghi chú cần phán đoán không được báo là không kiểm được");
                    return "lý do: " + rep.Unchecked[0].Value;
                });
                Do(g, "Kết quả kiểm gửi CAD và chỗ đánh dấu trên bản vẽ", delegate
                {
                    var narrow = new List<VShape> { Line("1", "A-WALL", 0), Line("2", "A-WALL", 200), Line("3", "A-WALL", 1400), Line("4", "A-WALL", 1600) };
                    var rep = RuleCheck.Run(narrow, new[] { corridor });
                    var toClaude = RuleGate.ForClaude(rep, "PCCC", new List<string>(), null, new List<string> { "1", "2", "3", "4" }, false);
                    Need(toClaude != null && JsonCodec.Serialize(toClaude).Contains("1,2"), "phần gửi CAD không nêu số đo vi phạm: " + JsonCodec.Serialize(toClaude));
                    var marks = RuleGate.Marks(rep.Violations, narrow, 1, 100);
                    Need(marks.Count == 1 && marks[0].Cloud.Count >= 4, "không tạo được mây đánh dấu chỗ vi phạm");
                    string summary = RuleCheck.Summary(rep, "PCCC", "cả bản vẽ");
                    Need(summary.Contains("PCCC"), "bản tóm tắt thiếu tên bộ quy tắc");
                    return summary.Replace("\n", " ");
                });
            }

            // ------------------------------------------------------------------ 10. rà soát

            private void Review()
            {
                const string g = "10. Rà soát cả thư mục";
                Do(g, "Đi hết mọi file: file nào cũng được đọc đủ hoặc nêu tên kèm lý do", delegate
                {
                    NeedTools();
                    Reindex();
                    var tools = NewTools();
                    var key = new object();
                    tools.ReviewKey = delegate { return key; };
                    var listed = Rows(Call(tools, "folder_list"), "files").Select(delegate(Dictionary<string, object> f) { return S(f, "path"); }).ToList();
                    tools.NewTurn();
                    var got = new Dictionary<string, StringBuilder>();
                    Dictionary<string, object> last = null;
                    int steps = 0, turns = 1;
                    while (true)
                    {
                        Need(++steps < 400, "rà soát không kết thúc sau 400 bước");
                        last = Call(tools, "folder_review");
                        foreach (var item in Rows(last, "items"))
                        {
                            StringBuilder sb;
                            if (!got.TryGetValue(S(item, "path"), out sb)) got[S(item, "path")] = sb = new StringBuilder();
                            sb.Append(item.ContainsKey("text") ? S(item, "text") : "[hồ sơ]");
                        }
                        if (last.ContainsKey("image_base64")) got[S(last, "file")] = new StringBuilder("[ảnh]");
                        string state = S(last, "state");
                        if (state == "done") break;
                        if (state == "paused") { tools.NewTurn(); turns++; }
                        else Need(state == "more", "trạng thái rà soát lạ: " + state);
                    }
                    string report = S(last, "report");
                    var missing = listed.Where(delegate(string f) { return !got.ContainsKey(f) && report.IndexOf(Path.GetFileName(f), StringComparison.OrdinalIgnoreCase) < 0; }).ToList();
                    Need(missing.Count == 0, "file không được đọc mà cũng không có trong báo cáo: " + string.Join(", ", missing));
                    Need(got.ContainsKey("TaiLieu/dai.txt") && got["TaiLieu/dai.txt"].ToString().Contains(LastLine), "file dài không được đưa tới dòng cuối");
                    Need(got.ContainsKey(DocPath) && got[DocPath].ToString().Contains(CorridorQuote), "file Word không được đưa đủ");
                    Need(report.Contains("BanScan.pdf"), "báo cáo không nêu PDF scan không đọc được");
                    Need(report.Contains("hong.docx"), "báo cáo không nêu file Word hỏng");
                    Need(listed.Count == Visible, "rà soát bắt đầu với " + listed.Count + " file, dự án mẫu có " + Visible);
                    Need(!got.Keys.Any(delegate(string k) { return k.Contains(RuleExport.FolderName); }), "file quy tắc do plugin tự ghi bị đưa cho CAD đọc như tài liệu");
                    var progress = (Dictionary<string, object>)last["progress"];
                    Need(S(progress, "remaining") == "0", "báo xong mà còn " + S(progress, "remaining") + " file");
                    // FB-12: tổng chỉ gồm tài liệu của khách; thư mục quy tắc, file ẩn, file chứa khóa nêu tên ở mục riêng
                    Need(S(progress, "files") == Visible.ToString(), "báo cáo đếm " + S(progress, "files") + " file, dự án mẫu có " + Visible);
                    int rules = report.IndexOf("BỎ QUA THEO QUY ĐỊNH", StringComparison.Ordinal);
                    Need(rules >= 0 && S(progress, "skipped_by_rule") != "0", "báo cáo không có mục \"bỏ qua theo quy định\"");
                    int unread = report.IndexOf("KHÔNG XEM ĐƯỢC:", StringComparison.Ordinal);
                    string bad = unread >= 0 && unread < rules ? report.Substring(unread, rules - unread) : "";
                    foreach (var name in new[] { ".env", "khoa.pem", ".git/", RuleExport.FolderName + "/" })
                    {
                        Need(!bad.Contains(name), "\"" + name + "\" bị tính là file không xem được");
                        Need(report.IndexOf(name, rules, StringComparison.Ordinal) >= 0, "mục \"bỏ qua theo quy định\" không nêu " + name);
                    }
                    var status = tools.ReviewStatusNow();
                    Need(status != null && status.Pending == 0 && status.Read + status.Bad == status.Total, "sổ rà soát: " + (status == null ? "không có" : status.Read + " đọc + " + status.Bad + " lỗi ≠ " + status.Total));
                    return S(last, "summary") + " · " + steps + " bước, " + turns + " lượt";
                });
                Do(g, "Tự chạy lượt kế khi còn file, dừng khi không đọc thêm được gì", delegate
                {
                    var run = new ReviewRun();
                    Need(run.AfterTurn(new ReviewStatus { Total = 10, Pending = 6, Progressed = true }, null) == ReviewRun.Next.Continue && run.Turn == 2, "còn file và có tiến triển mà không chạy lượt kế");
                    Need(run.AfterTurn(new ReviewStatus { Total = 10, Pending = 6, Progressed = false }, null) == ReviewRun.Next.Stop && run.StopReason != null, "không đọc thêm được gì mà vẫn chạy tiếp");
                    Need(new ReviewRun().AfterTurn(new ReviewStatus { Total = 10, Pending = 0 }, null) == ReviewRun.Next.Finish, "hết file mà không kết thúc");
                    Need(new ReviewRun().AfterTurn(new ReviewStatus { Total = 10, Pending = 3, Progressed = true }, "hết hạn mức tài khoản") == ReviewRun.Next.Stop, "lượt lỗi mà vẫn chạy tiếp");
                    return "lý do dừng: " + run.StopReason;
                });
            }

            // ------------------------------------------------------------------ 11. luồng làm việc

            private void Workflow()
            {
                Do("11. Luồng làm việc trọn vẹn", "Hỏi → tìm → đọc → lập quy tắc → lưu → nhờ vẽ → kiểm → sửa → đạt", delegate
                {
                    NeedTools();
                    Reindex();
                    var tools = NewTools();
                    tools.NewTurn();
                    // lượt 1: khách hỏi "hành lang thoát nạn rộng tối thiểu bao nhiêu?" → Claude tìm rồi đọc đúng file
                    var hit = Rows(Call(tools, "folder_search", "query", "hanh lang thoat nan"), "hits").First(delegate(Dictionary<string, object> h) { return S(h, "path") == DocPath; });
                    string text = S(Call(tools, "folder_read", "path", S(hit, "path")), "text");
                    Need(text.Contains(CorridorQuote), "đọc file theo kết quả tìm mà không thấy câu trả lời");
                    // lượt 2: khách nhờ lập bộ quy tắc → bảng duyệt → khách bấm Lưu
                    tools.NewTurn();
                    _proposed = null;
                    Call(tools, "propose_rule_set", "name", "Luồng tự kiểm", "rules", new List<object>
                    {
                        Row("object", "hành lang thoát nạn", "param", "chiều rộng", "op", ">=", "value", 1.4, "unit", "m", "path", DocPath, "where", S(hit, "where"), "text", CorridorQuote),
                    });
                    Need(_proposed != null && _proposed.Count == 1 && string.IsNullOrEmpty(_proposed[0].Conflict), "quy tắc lập từ chính câu vừa đọc bị đánh dấu ⚠: " + (_proposed == null ? "không có đề xuất" : _proposed[0].Conflict));
                    var set = new RuleSet { Id = RuleLogic.NewId(), Name = "Luồng tự kiểm" };
                    set.Rules.AddRange(_proposed);
                    set.Rules[0].Layers.Add("A-WALL");   // khách chọn layer trong bảng duyệt
                    var rules = ProjectRules.Of(_store, _project);
                    rules.SaveBackup(set, Environment.MachineName, DateTime.UtcNow);
                    rules.SaveToFolder(set, null);
                    var active = rules.All().First(delegate(RuleSet s) { return s.Id == set.Id; });
                    Need(active.ReviewReason == null, "bộ vừa lưu trên máy này lại đòi xem lại");
                    // lượt 3: khách nhờ vẽ hành lang 1,2 m → plugin bắt trước khi gửi
                    var clash = RequestConflicts.Find("vẽ hành lang thoát nạn rộng 1,2 m", active.Name, active.Rules, null, 100);
                    Need(clash.Count == 1, "câu nhờ vẽ trái bộ quy tắc vừa lưu không bị bắt");
                    string sent = RuleLogic.FormatForClaude(RuleLogic.Relevant(active, "vẽ hành lang thoát nạn rộng 1,2 m"));
                    Need(sent.Contains("1,4 m"), "quy tắc không được gửi kèm tin nhờ vẽ");
                    // Claude vẽ 1,2 m: hết lượt plugin kiểm và giữ lại; vẽ lại 1,5 m thì đạt
                    var drawn = new List<VShape> { Line("A", "A-WALL", 0), Line("B", "A-WALL", 200), Line("C", "A-WALL", 1400), Line("D", "A-WALL", 1600) };
                    var first = RuleCheck.Run(drawn, active.Rules);
                    Need(first.Violations.Count == 1, "hình vẽ 1,2 m không bị giữ lại");
                    drawn[2] = Line("C", "A-WALL", 1700); drawn[3] = Line("D", "A-WALL", 1900);
                    var second = RuleCheck.Run(drawn, active.Rules);
                    Need(second.Violations.Count == 0 && second.Passed > 0, "sửa thành 1,5 m mà vẫn báo vi phạm");
                    return "tìm ra " + S(hit, "where") + " → lưu 1 quy tắc → bắt 1,2 m → sửa 1,5 m đạt";
                });
            }

            // ------------------------------------------------------------------ 12. không đổi file của khách

            private void Untouched()
            {
                Do("12. An toàn dữ liệu", "File tài liệu mẫu không bị đổi, plugin chỉ ghi trong thư mục quy tắc", delegate
                {
                    var after = Snapshot();
                    var changed = _before.Keys.Where(delegate(string k) { return !after.ContainsKey(k) || after[k] != _before[k]; }).ToList();
                    var added = after.Keys.Where(delegate(string k) { return !_before.ContainsKey(k); }).ToList();
                    Need(changed.Count == 0, "file bị đổi hoặc mất: " + string.Join(", ", changed));
                    Need(added.Count == 0, "file lạ xuất hiện ngoài thư mục quy tắc: " + string.Join(", ", added));
                    var extraDirs = Directory.GetDirectories(_docs).Concat(Directory.GetDirectories(_dwgs)).Select(delegate(string d) { return Path.GetFileName(d); })
                        .Where(delegate(string n) { return n != "QuyChuan" && n != ".git" && n != RuleExport.FolderName; }).ToList();
                    Need(extraDirs.Count == 0, "plugin tạo thư mục lạ trong dự án: " + string.Join(", ", extraDirs));
                    return _before.Count + " file giữ nguyên cỡ và giờ sửa";
                });
            }

            private void Cleanup()
            {
                Do("12. An toàn dữ liệu", "Dọn dẹp sau khi kiểm", delegate
                {
                    var stores = new List<string>();
                    foreach (var root in new[] { _docs, _dwgs })
                    {
                        var idx = FolderIndex.Peek(root);
                        if (idx != null) stores.Add(idx.StoreFile);
                        FolderIndex.Forget(root);
                    }
                    if (_o.MaySwitchGate && !_gateWasOn) FolderGate.Set(false);
                    Need(FolderGate.Enabled == _gateWasOn, "cổng tính năng không trở lại trạng thái cũ");
                    var left = stores.Where(delegate(string f) { return File.Exists(f); }).ToList();
                    Need(left.Count == 0, "chỉ mục của thư mục mẫu còn nằm lại trên máy: " + string.Join(", ", left));
                    bool failed = _steps.Any(delegate(Step s) { return !s.Ok && !s.Skipped; });
                    if (_o.KeepFiles || failed) return "giữ thư mục mẫu để xem lại: " + _dir;
                    Directory.Delete(_dir, true);
                    string parent = Path.GetDirectoryName(_dir);
                    if (_o.WorkDir == null && parent != null && Directory.Exists(parent) && Directory.GetFileSystemEntries(parent).Length == 0) Directory.Delete(parent);
                    return "đã xóa thư mục mẫu và chỉ mục của nó";
                });
            }
        }
    }
}
