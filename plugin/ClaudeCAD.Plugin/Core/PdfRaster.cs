using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Một ảnh cần dựng: trang (từ 1), cạnh dài (px), vùng theo tỷ lệ của trang (0–1, gốc ở góc trên trái).</summary>
    public sealed class PdfShot
    {
        public int Page = 1;
        public int LongSide = 1568;
        public double X, Y, W = 1, H = 1;
    }

    /// <summary>
    /// Trang PDF → ảnh PNG bằng bộ đọc PDF có sẵn trong Windows 10 trở lên (Windows.Data.Pdf), việc 3 và 12 của docs/ke-hoach-ve-shop.md. Gọi qua
    /// Windows PowerShell 5.1 ở tiến trình riêng: không thêm thư viện vào bộ cài, và PDF hỏng không kéo AutoCAD sập theo. File gốc chỉ được chép
    /// ra thư mục tạm để đọc.
    /// </summary>
    public static class PdfRaster
    {
        public const int MaxLongSide = 4000;
        public static int TimeoutMs = 60000;

        public sealed class Result
        {
            public int Pages;
            /// <summary>Cỡ trang của từng ảnh (đơn vị của bộ đọc: 1/96 inch).</summary>
            public readonly List<double[]> PageSizes = new List<double[]>();
            public readonly List<byte[]> Images = new List<byte[]>();
        }

        public static bool Supported => Path.DirectorySeparatorChar == '\\' && File.Exists(Shell);

        private static string Shell => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "WindowsPowerShell", "v1.0", "powershell.exe");

        // Mỗi dòng của $Jobs: trang;cạnh dài;x;y;w;h;file ra
        internal const string Script = @"param([string]$Pdf,[string]$Jobs)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=[Text.Encoding]::UTF8
try {
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null=[Windows.Data.Pdf.PdfDocument,Windows.Data.Pdf,ContentType=WindowsRuntime]
$null=[Windows.Data.Pdf.PdfPageRenderOptions,Windows.Data.Pdf,ContentType=WindowsRuntime]
$null=[Windows.Storage.Streams.InMemoryRandomAccessStream,Windows.Storage.Streams,ContentType=WindowsRuntime]
$ext=[System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 }
$op=$ext | Where-Object { $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' } | Select-Object -First 1
$act=$ext | Where-Object { $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncAction' } | Select-Object -First 1
function Await($o,$t){ $k=$op.MakeGenericMethod($t).Invoke($null,@($o)); $null=$k.Wait(-1); $k.Result }
$inv=[Globalization.CultureInfo]::InvariantCulture
$bytes=[IO.File]::ReadAllBytes($Pdf)
$mem=New-Object Windows.Storage.Streams.InMemoryRandomAccessStream
$out=[System.IO.WindowsRuntimeStreamExtensions]::AsStreamForWrite($mem)
$out.Write($bytes,0,$bytes.Length); $out.Flush(); $mem.Seek([uint64]0)
$doc=Await ([Windows.Data.Pdf.PdfDocument]::LoadFromStreamAsync($mem)) ([Windows.Data.Pdf.PdfDocument])
Write-Output ('PAGES;'+$doc.PageCount)
foreach($line in [IO.File]::ReadAllLines($Jobs)){
  $a=$line.Split(';')
  $n=[int]$a[0]
  if($n -lt 1 -or $n -gt $doc.PageCount){ throw ('page '+$n+' of '+$doc.PageCount) }
  $page=$doc.GetPage([uint32]($n-1))
  $s=$page.Size
  $r=New-Object Windows.Foundation.Rect
  $r.X=[double]::Parse($a[2],$inv)*$s.Width; $r.Y=[double]::Parse($a[3],$inv)*$s.Height
  $r.Width=[double]::Parse($a[4],$inv)*$s.Width; $r.Height=[double]::Parse($a[5],$inv)*$s.Height
  $o=New-Object Windows.Data.Pdf.PdfPageRenderOptions
  $o.SourceRect=$r
  $k=[double]$a[1]/[Math]::Max($r.Width,$r.Height)
  $o.DestinationWidth=[uint32][Math]::Max(1,[Math]::Round($r.Width*$k)); $o.DestinationHeight=[uint32][Math]::Max(1,[Math]::Round($r.Height*$k))
  $m=New-Object Windows.Storage.Streams.InMemoryRandomAccessStream
  $null=$act.Invoke($null,@($page.RenderToStreamAsync($m,$o))).Wait(-1)
  $in=[System.IO.WindowsRuntimeStreamExtensions]::AsStreamForRead($m.GetInputStreamAt([uint64]0))
  $f=[IO.File]::Create($a[6]); $in.CopyTo($f); $f.Close(); $in.Dispose(); $m.Dispose(); $page.Dispose()
  Write-Output ('SIZE;'+$s.Width.ToString($inv)+';'+$s.Height.ToString($inv))
}
exit 0
} catch {
$e=$_.Exception; while($e.InnerException){ $e=$e.InnerException }
Write-Output ('ERROR;0x{0:X8};{1} (line {2})' -f $e.HResult,$e.Message,$_.InvocationInfo.ScriptLineNumber)
exit 1
}
";

        /// <summary>Dựng ảnh. Lỗi ném InvalidOperationException với câu tiếng Việt để báo cho người dùng.</summary>
        public static Result Render(string pdf, IList<PdfShot> shots)
        {
            if (!Supported) throw new InvalidOperationException("Máy này không có bộ đọc PDF của Windows (cần Windows 10 trở lên).");
            var dir = Path.Combine(Path.GetTempPath(), "ClaudeCAD-pdf-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                // bản chép: file mạng / OneDrive / đang bị khóa ghi vẫn mở được, và không giữ khóa trên file của khách
                string copy = Path.Combine(dir, "in.pdf"), jobs = Path.Combine(dir, "jobs.txt"), ps1 = Path.Combine(dir, "render.ps1");
                using (var src = new FileStream(pdf, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var dst = File.Create(copy)) src.CopyTo(dst);
                string N(double v) => Math.Max(0, Math.Min(1, v)).ToString("0.######", CultureInfo.InvariantCulture);
                var outs = shots.Select((_, i) => Path.Combine(dir, "p" + i + ".png")).ToList();
                File.WriteAllLines(jobs, shots.Select((s, i) => string.Join(";", s.Page, Math.Max(64, Math.Min(MaxLongSide, s.LongSide)), N(s.X), N(s.Y), N(Math.Min(s.W, 1 - s.X)), N(Math.Min(s.H, 1 - s.Y)), outs[i])), new UTF8Encoding(false));
                File.WriteAllText(ps1, Script, new UTF8Encoding(true));
                var (code, stdout) = Run(ps1, copy, jobs);
                var r = new Result();
                foreach (var line in stdout.Split('\n').Select(l => l.Trim()))
                {
                    var a = line.Split(';');
                    if (a[0] == "PAGES") r.Pages = int.Parse(a[1], CultureInfo.InvariantCulture);
                    else if (a[0] == "SIZE") r.PageSizes.Add(new[] { double.Parse(a[1], CultureInfo.InvariantCulture), double.Parse(a[2], CultureInfo.InvariantCulture) });
                    else if (a[0] == "ERROR") { Logger.Warn("pdf raster: " + line); throw new InvalidOperationException(Explain(line)); }
                }
                if (code != 0 || r.PageSizes.Count != shots.Count)
                    throw new InvalidOperationException("Bộ đọc PDF của Windows không chạy được trên máy này (có thể máy công ty chặn PowerShell).");
                foreach (var f in outs) r.Images.Add(File.ReadAllBytes(f));
                return r;
            }
            finally { try { Directory.Delete(dir, true); } catch (Exception) { } }
        }

        internal static string Explain(string error)
        {
            if (error.Contains("0x8007052B")) return "File PDF có mật khẩu, không mở được.";
            if (error.Contains(";page ")) return "File PDF không có trang này (" + error.Substring(error.IndexOf(";page ", StringComparison.Ordinal) + 6) + " trang).";
            return "Không dựng được ảnh từ file PDF này (file hỏng hoặc dạng chưa hỗ trợ).";
        }

        private static (int code, string stdout) Run(string ps1, string pdf, string jobs)
        {
            var info = new ProcessStartInfo(Shell, $"-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{ps1}\" -Pdf \"{pdf}\" -Jobs \"{jobs}\"")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8 };
            using (var p = new Process { StartInfo = info })
            {
                var sb = new StringBuilder();
                p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (sb) sb.Append(e.Data).Append('\n'); };
                p.ErrorDataReceived += (s, e) => { };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(TimeoutMs))
                {
                    try { p.Kill(); } catch (Exception) { }
                    throw new InvalidOperationException($"Dựng ảnh từ PDF quá {TimeoutMs / 1000} giây nên đã dừng.");
                }
                p.WaitForExit();   // chờ đọc hết stdout
                lock (sb) return (p.ExitCode, sb.ToString());
            }
        }

        /// <summary>
        /// Vùng của trang (tỷ lệ 0–1) trong một tờ khi in vừa khổ và canh giữa: cửa sổ w × h đặt trên giấy pw × ph. Trả (x, y, w, h).
        /// </summary>
        public static double[] FitCentered(double w, double h, double pw, double ph)
        {
            double k = Math.Min(pw / w, ph / h), fw = w * k / pw, fh = h * k / ph;
            return new[] { (1 - fw) / 2, (1 - fh) / 2, fw, fh };
        }
    }
}
