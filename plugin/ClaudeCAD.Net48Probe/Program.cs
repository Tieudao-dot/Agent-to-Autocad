using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

// "Thư mục làm việc" trên .NET Framework 4.8 (AutoCAD 2022–2024): đọc PDF bằng ClaudeCAD.Plugin.dll của bundle, nạp như AutoCAD
// nạp plugin. Mã thoát 0 = đạt. In danh sách DLL đi kèm + phiên bản assembly để đối chiếu với DLL của AutoCAD trên máy thật.
internal static class Program
{
    private static int _fail;

    private static int Main(string[] args)
    {
        if (args.Length < 1 || !Directory.Exists(args[0])) { Console.Error.WriteLine("usage: ClaudeCAD.Net48Probe <bundle>\\Contents"); return 2; }
        string contents = Path.GetFullPath(args[0]);
        Console.WriteLine("Runtime: " + Environment.Version + " · " + (Environment.Is64BitProcess ? "x64" : "x86"));
        // the SDK writes an .exe.config with <supportedRuntime> only; a bindingRedirect in it would hide the mismatches acad.exe hits
        string cfg = AppDomain.CurrentDomain.SetupInformation.ConfigurationFile ?? "";
        bool redirects = File.Exists(cfg) && File.ReadAllText(cfg).IndexOf("bindingRedirect", StringComparison.OrdinalIgnoreCase) >= 0;
        Console.WriteLine("Probe config: " + (File.Exists(cfg) ? cfg : "(none)") + (redirects ? " — HAS binding redirects (would hide errors)" : " — no binding redirects"));
        if (redirects) _fail++;

        CheckReferences(contents);

        var asm = Assembly.LoadFrom(Path.Combine(contents, "ClaudeCAD.Plugin.dll"));
        Console.WriteLine("Loaded " + asm.GetName().Name + " " + asm.GetName().Version + " (" + TargetFramework(asm) + ")");
        var reader = asm.GetType("ClaudeCAD.Plugin.Core.FolderReader", true);
        var pdfText = asm.GetType("ClaudeCAD.Plugin.Core.PdfText", true);

        // thư mục thử cạnh exe (không trong %TEMP%: nằm trong %LOCALAPPDATA%, vùng chặn của tính năng)
        string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "pdf-probe-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllBytes(Path.Combine(root, "co-chu.pdf"), Pdf("Trang mot noi dung A", "Trang hai noi dung B"));
            File.WriteAllBytes(Path.Combine(root, "scan.pdf"), Pdf("", "", ""));

            // 1. PdfText trực tiếp
            var pages = pdfText.GetMethod("Read").Invoke(null, new object[] { Path.Combine(root, "co-chu.pdf"), 1, 2 });
            string err = (string)Field(pages, "Error");
            int count = (int)Field(pages, "PageCount");
            var list = (System.Collections.IList)Field(pages, "Pages");
            Check("PdfText.Read: no error", err == null, err);
            Check("PdfText.Read: 2 pages", count == 2, count.ToString());
            Check("PdfText.Read: page 1 text", list.Count > 0 && ((string)list[0]).Contains("noi dung A"), list.Count > 0 ? (string)list[0] : "");
            Check("PdfText.Read: page 2 text", list.Count > 1 && ((string)list[1]).Contains("noi dung B"), list.Count > 1 ? (string)list[1] : "");

            // 2. Đường folder_read: FolderReader.Read(root, rel, part, sheet, page)
            var read = reader.GetMethod("Read");
            var c = read.Invoke(null, new object[] { root, "co-chu.pdf", 1, null, null });
            Check("folder_read pdf: readable", !(bool)Field(c, "Unreadable"), "");
            Check("folder_read pdf: both pages", ((string)Field(c, "Text")).Contains("noi dung A") && ((string)Field(c, "Text")).Contains("noi dung B"), (string)Field(c, "Text"));
            var p2 = read.Invoke(null, new object[] { root, "co-chu.pdf", 1, null, 2 });
            Check("folder_read pdf page=2: only page 2", !((string)Field(p2, "Text")).Contains("noi dung A") && ((string)Field(p2, "Text")).Contains("noi dung B"), (string)Field(p2, "Text"));
            var s = read.Invoke(null, new object[] { root, "scan.pdf", 1, null, null });
            Check("folder_read scanned pdf: reported unreadable", (bool)Field(s, "Unreadable") && ((string)Field(s, "Text")).Contains("scan"), (string)Field(s, "Text"));
        }
        catch (TargetInvocationException ex) { Report(ex.InnerException); }
        catch (Exception ex) { Report(ex); }
        finally { try { Directory.Delete(root, true); } catch (IOException) { } }

        Console.WriteLine();
        Console.WriteLine("Assemblies loaded after reading (name, version, from):");
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies().OrderBy(a => a.GetName().Name))
        {
            string loc = a.IsDynamic ? "(dynamic)" : a.GlobalAssemblyCache ? "GAC" : a.Location;
            Console.WriteLine($"  {a.GetName().Name,-48} {a.GetName().Version,-12} {loc}");
        }
        Console.WriteLine(_fail == 0 ? "\nRESULT: PASS" : $"\nRESULT: FAIL ({_fail})");
        return _fail == 0 ? 0 : 1;
    }

    /// <summary>
    /// Mỗi DLL đi kèm: phiên bản assembly + phiên bản nó tham chiếu tới các DLL đi kèm khác. Không có binding redirect thì
    /// .NET Framework chỉ nhận đúng phiên bản được tham chiếu: lệch là lỗi nạp trong AutoCAD.
    /// </summary>
    private static void CheckReferences(string dir)
    {
        var shipped = new Dictionary<string, AssemblyName>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in Directory.GetFiles(dir, "*.dll"))
        {
            try { var n = AssemblyName.GetAssemblyName(f); shipped[n.Name] = n; }
            catch (BadImageFormatException) { }
        }
        Console.WriteLine("DLLs next to ClaudeCAD.Plugin.dll (net48):");
        foreach (var n in shipped.Values.OrderBy(n => n.Name))
        {
            string fv = "";
            try { fv = System.Diagnostics.FileVersionInfo.GetVersionInfo(Path.Combine(dir, n.Name + ".dll")).FileVersion; } catch (Exception) { }
            Console.WriteLine($"  {n.Name,-48} assembly {n.Version,-12} file {fv}");
        }
        Console.WriteLine("References between shipped DLLs:");
        foreach (var n in shipped.Values.OrderBy(n => n.Name))
        {
            Assembly ro;
            try { ro = Assembly.ReflectionOnlyLoadFrom(Path.Combine(dir, n.Name + ".dll")); }
            catch (Exception ex) { Console.WriteLine($"  {n.Name}: cannot inspect ({ex.GetType().Name})"); continue; }
            foreach (var r in ro.GetReferencedAssemblies())
            {
                if (!shipped.TryGetValue(r.Name, out var have)) continue;
                bool ok = have.Version == r.Version;
                Console.WriteLine($"  {n.Name} -> {r.Name} {r.Version}: shipped {have.Version} {(ok ? "OK" : "MISMATCH (needs a binding redirect acad.exe does not have)")}");
                if (!ok) _fail++;
            }
        }
        Console.WriteLine();
    }

    private static string TargetFramework(Assembly a)
    {
        // metadata only: instantiating every attribute would also build the AutoCAD ones (no AutoCAD on the CI runner)
        var t = a.GetCustomAttributesData().FirstOrDefault(x => x.AttributeType.Name == "TargetFrameworkAttribute");
        return t != null && t.ConstructorArguments.Count > 0 ? t.ConstructorArguments[0].Value as string ?? "?" : "?";
    }

    private static object Field(object o, string name) => o.GetType().GetField(name).GetValue(o);

    private static void Check(string what, bool ok, string detail)
    {
        Console.WriteLine((ok ? "  ok   " : "  FAIL ") + what + (ok ? "" : " — " + (detail ?? "").Replace("\n", " ⏎ ")));
        if (!ok) _fail++;
    }

    private static void Report(Exception ex)
    {
        _fail++;
        Console.WriteLine("  FAIL exception: " + ex);
        if (ex is FileLoadException fl) Console.WriteLine("  fusion log: " + fl.FusionLog);
        if (ex is FileNotFoundException fn) Console.WriteLine("  fusion log: " + fn.FusionLog);
    }

    /// <summary>PDF 1 trang mỗi chuỗi; chuỗi rỗng = trang chỉ có hình (giống bản scan). Cùng cách dựng với test lõi.</summary>
    private static byte[] Pdf(params string[] pages)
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
        return Encoding.ASCII.GetBytes(sb.ToString());
    }
}
