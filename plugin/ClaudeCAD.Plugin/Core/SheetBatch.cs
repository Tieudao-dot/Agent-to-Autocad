using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    // Sửa khung tên của các bản vẽ đang đóng, tạo file mới từ file khung tên (docs/ke-hoach-ve-shop.md, việc 4b).

    /// <summary>Việc phải làm trong một file.</summary>
    public sealed class FileEdit
    {
        /// <summary>Đường dẫn ảo + đầy đủ.</summary>
        public string File = "", Full = "";
        /// <summary>Handle block → (tag → chữ mới).</summary>
        public Dictionary<string, Dictionary<string, object>> Blocks = new Dictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Tên tab cũ → mới.</summary>
        public Dictionary<string, string> Tabs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>File mới: chép từ file này; "" = sửa file có sẵn.</summary>
        public string Template = "", TemplateFull = "";
        /// <summary>File mới: gắn bản vẽ này làm nền (đường dẫn đầy đủ).</summary>
        public string Base = "", BaseFull = "";
        /// <summary>Lấy lại từ bản sao này; "" = không.</summary>
        public string RestoreFull = "";
        public string Text = "";
        /// <summary>Dọn lỗi vẽ: handle phải xóa → handle nét trùng được giữ lại ("" = nét dài gần 0).</summary>
        public Dictionary<string, string> Erase = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Dọn lỗi vẽ: polyline đã khép, đặt thành đóng.</summary>
        public List<string> Close = new List<string>();
        /// <summary>Lúc ghi: số đã xóa theo trang ("" = Model), và những chỗ AutoCAD thấy không chắc nên để nguyên.</summary>
        public Dictionary<string, int> Gone = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public List<string> Kept = new List<string>();
        /// <summary>Lúc lập kế hoạch: file đổi sau đó thì không sửa.</summary>
        public long Ticks;
        public bool New => Template.Length > 0;
        public bool Done;

        public void Set(string handle, string tag, string value)
        {
            if (!Blocks.TryGetValue(handle, out var b)) Blocks[handle] = b = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            b[tag] = value;
        }
    }

    public sealed class FileEditResult
    {
        public string File;
        /// <summary>done | busy | changed | failed</summary>
        public string State;
        public string Message = "";
    }

    /// <summary>
    /// Ghi từng file: xem có ai mở không, chép bản sao, ghi ra file tạm, đọc lại file tạm để so, rồi mới thay file thật. Hỏng ở bước nào thì file thật
    /// vẫn nguyên. Phần sửa DWG do AutoCAD làm (edit), phần này không phụ thuộc AutoCAD.
    /// </summary>
    public sealed class SheetBatch
    {
        public const string BackupFolder = "Bản sao";
        /// <summary>(nguồn, đích, việc) → ghi đích.</summary>
        public Action<string, string, FileEdit> Edit;
        /// <summary>Đọc lại để so.</summary>
        public Func<string, CadDrawing> Read;

        /// <summary>null = không ai mở; khác null = câu báo, kèm tên người mở nếu AutoCAD có ghi (.dwl).</summary>
        public static string Busy(string full)
        {
            try
            {
                if ((File.GetAttributes(full) & FileAttributes.ReadOnly) != 0) return "file đang đặt chỉ đọc";
                using (new FileStream(full, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            }
            catch (UnauthorizedAccessException) { return "Windows không cho ghi file này"; }
            catch (IOException) { return "đang có người mở" + Who(full); }
            // AutoCAD của máy khác trên ổ mạng: có file .dwl đang bị giữ
            return File.Exists(Path.ChangeExtension(full, ".dwl")) && Who(full) is string w && w.Length > 0 ? "có dấu hiệu đang mở" + w : null;
        }

        private static string Who(string full)
        {
            try
            {
                using (var s = new FileStream(Path.ChangeExtension(full, ".dwl"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var r = new StreamReader(s, Encoding.Default))
                {
                    string user = (r.ReadLine() ?? "").Trim(), pc = (r.ReadLine() ?? "").Trim();
                    return user.Length > 0 ? $" ({user}{(pc.Length > 0 ? ", máy " + pc : "")})" : "";
                }
            }
            catch (Exception) { return ""; }
        }

        /// <param name="backup">thư mục bản sao của lần chạy này.</param>
        public FileEditResult Run(FileEdit e, string backup)
        {
            var r = new FileEditResult { File = e.File, State = "failed" };
            string tmp = null;
            try
            {
                if (e.New)
                {
                    if (File.Exists(e.Full)) { r.Message = "đã có file này, không ghi đè"; return r; }
                    Directory.CreateDirectory(Path.GetDirectoryName(e.Full));
                }
                else
                {
                    if (!File.Exists(e.Full)) { r.Message = "không còn file này"; return r; }
                    string busy = Busy(e.Full);
                    if (busy != null) { r.State = "busy"; r.Message = busy; return r; }
                    if (e.Ticks != 0 && File.GetLastWriteTimeUtc(e.Full).Ticks != e.Ticks) { r.State = "changed"; r.Message = "file đã được sửa sau lúc lập kế hoạch, cần lập lại"; return r; }
                    string copy = Path.Combine(backup, e.File.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(copy));
                    File.Copy(e.Full, copy, false);
                    if (new FileInfo(copy).Length != new FileInfo(e.Full).Length) { r.Message = "chép bản sao không đủ, không sửa"; return r; }
                }
                tmp = Path.Combine(Path.GetDirectoryName(e.Full), "~ccad-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".dwg");
                if (e.RestoreFull.Length > 0) File.Copy(e.RestoreFull, tmp);
                else
                {
                    Edit(e.New ? e.TemplateFull : e.Full, tmp, e);
                    if (e.Erase.Count + e.Close.Count > 0 && e.Kept.Count == e.Erase.Count + e.Close.Count) { r.State = "kept"; r.Message = "không chỗ nào chắc chắn, file để nguyên: " + string.Join("; ", e.Kept.Take(5)); return r; }
                    string wrong = Compare(e, Read(e.New ? e.TemplateFull : e.Full), Read(tmp));
                    if (wrong != null) { r.Message = "đọc lại file vừa ghi thấy " + wrong + ", đã bỏ, file gốc còn nguyên"; return r; }
                }
                if (e.New) File.Move(tmp, e.Full);
                else
                {
                    if (e.Ticks != 0 && File.GetLastWriteTimeUtc(e.Full).Ticks != e.Ticks) { r.State = "changed"; r.Message = "file vừa bị người khác sửa, không ghi đè"; return r; }
                    try { File.Replace(tmp, e.Full, null); }
                    catch (PlatformNotSupportedException) { File.Copy(tmp, e.Full, true); }
                }
                r.State = "done";
                if (e.Kept.Count > 0) r.Message = $"để nguyên {e.Kept.Count} chỗ không chắc: " + string.Join("; ", e.Kept.Take(5));
                return r;
            }
            catch (Exception ex)
            {
                Logger.Warn("folder_edit: " + ex.Message);
                r.Message = ErrorText.Reason(ex);
                return r;
            }
            finally { try { if (tmp != null && File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { } }
        }

        /// <summary>So file vừa ghi với file gốc: số đối tượng, trang in, và các ô phải đổi. null = đúng.</summary>
        public static string Compare(FileEdit e, CadDrawing before, CadDrawing after)
        {
            int Lost(string layout) => e.Gone.TryGetValue(layout, out var n) ? n : 0;
            int extra = (e.Base.Length > 0 ? 1 : 0) - Lost("");
            if (after.Total != before.Total + extra) return $"số đối tượng lệch ({before.Total} thành {after.Total})";
            if (after.Sheets.Count != before.Sheets.Count) return "số trang in lệch";
            foreach (var (b, a) in before.Sheets.OrderBy(s => s.Order).Zip(after.Sheets.OrderBy(s => s.Order), (b, a) => (b, a)))
            {
                if (a.Total != b.Total - Lost(b.Name)) return $"trang \"{a.Name}\" lệch số đối tượng";
                if (a.Name != (e.Tabs.TryGetValue(b.Name, out var n) ? n : b.Name)) return $"tên trang \"{a.Name}\" không đúng";
            }
            var all = after.Entities.Concat(after.Sheets.SelectMany(s => s.Entities)).Where(x => x.Attributes != null).GroupBy(x => x.Handle, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            string Norm(string s) => (s ?? "").Replace("\r", "").Replace("\\P", "\n").Trim().Normalize(NormalizationForm.FormC);
            foreach (var b in e.Blocks)
                foreach (var kv in b.Value)
                {
                    if (!all.TryGetValue(b.Key, out var x)) return "mất khung tên / ký hiệu " + b.Key;
                    if (!x.Attributes.Any(a => a.Key.Equals(kv.Key, StringComparison.OrdinalIgnoreCase) && Norm(a.Value) == Norm(Convert.ToString(kv.Value, System.Globalization.CultureInfo.InvariantCulture)))) return $"ô {kv.Key} chưa đổi đúng";
                }
            return null;
        }
    }
}
