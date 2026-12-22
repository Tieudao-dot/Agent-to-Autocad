using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>PowerPoint (.pptx) → chữ theo từng slide: tiêu đề, chữ, bảng, ghi chú người nói. Ảnh / biểu đồ chỉ được đếm.</summary>
    public static class PptxText
    {
        private const long MaxPartBytes = 50L * 1024 * 1024;
        private static readonly XNamespace P = "http://schemas.openxmlformats.org/presentationml/2006/main";
        private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
        private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace Pkg = "http://schemas.openxmlformats.org/package/2006/relationships";
        private static readonly XNamespace Mc = "http://schemas.openxmlformats.org/markup-compatibility/2006";

        public static string Read(string path, List<string> notes)
        {
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
                {
                    var pres = Load(zip, "ppt/presentation.xml");
                    if (pres == null) throw new FolderException("Không phải file PowerPoint .pptx (thiếu ppt/presentation.xml).");
                    var rels = Rels(zip, "ppt/presentation.xml");
                    var sb = new StringBuilder();
                    int n = 0, pictures = 0, charts = 0;
                    foreach (var id in pres.Root.Elements(P + "sldIdLst").Elements(P + "sldId"))
                    {
                        n++;
                        if (!rels.TryGetValue((string)id.Attribute(R + "id") ?? "", out var part)) continue;
                        var slide = Load(zip, part.Target);
                        if (slide != null) Slide(zip, slide, part.Target, n, sb, ref pictures, ref charts);
                    }
                    notes?.Add($"PowerPoint {n} slide; mỗi slide bắt đầu bằng \"## Slide N\".");
                    if (pictures > 0) notes?.Add($"Bỏ qua: {pictures} ảnh trong slide.");
                    if (charts > 0) notes?.Add($"Bỏ qua: {charts} biểu đồ / sơ đồ trong slide.");
                    return sb.ToString();
                }
            }
            catch (InvalidDataException) { throw new FolderException("Không đọc được file PowerPoint (file hỏng hoặc không phải .pptx)."); }
            catch (XmlException) { throw new FolderException("Nội dung file PowerPoint bị hỏng."); }
        }

        private static void Slide(ZipArchive zip, XDocument slide, string part, int n, StringBuilder sb, ref int pictures, ref int charts)
        {
            string title = null;
            var body = new StringBuilder();
            foreach (var e in slide.Descendants().Where(x => x.Name == P + "sp" || x.Name == P + "graphicFrame" || x.Name == P + "pic"))
            {
                if (e.Ancestors(Mc + "Fallback").Any()) continue;   // bản dự phòng của cùng một hình
                if (e.Name == P + "pic") { pictures++; continue; }
                if (e.Name == P + "graphicFrame")
                {
                    var tbl = e.Descendants(A + "tbl").FirstOrDefault();
                    if (tbl == null) { charts++; continue; }
                    foreach (var row in tbl.Elements(A + "tr"))
                        body.Append(string.Join(" | ", row.Elements(A + "tc").Select(c => Paragraphs(c).Replace('\n', ' ').Trim()))).Append('\n');
                    continue;
                }
                string type = (string)e.Elements(P + "nvSpPr").Elements(P + "nvPr").Elements(P + "ph").FirstOrDefault()?.Attribute("type");
                if (type == "sldNum" || type == "dt" || type == "ftr") continue;
                string t = Paragraphs(e.Element(P + "txBody")).Trim();
                if (t.Length == 0) continue;
                if (title == null && (type == "title" || type == "ctrTitle")) title = t.Replace('\n', ' ');
                else body.Append(t).Append('\n');
            }
            bool hidden = (string)slide.Root.Attribute("show") == "0";
            sb.Append("## Slide ").Append(n).Append(hidden ? " (đang ẩn)" : "").Append(title != null ? ": " + title : "").Append('\n').Append(body);
            foreach (var rel in Rels(zip, part).Values.Where(x => x.Type.EndsWith("/notesSlide", StringComparison.Ordinal)))
            {
                var note = Load(zip, rel.Target);
                if (note == null) continue;
                foreach (var sp in note.Descendants(P + "sp").Where(x => (string)x.Elements(P + "nvSpPr").Elements(P + "nvPr").Elements(P + "ph").FirstOrDefault()?.Attribute("type") == "body"))
                {
                    string t = Paragraphs(sp.Element(P + "txBody")).Trim();
                    if (t.Length > 0) sb.Append("Ghi chú người nói: ").Append(t).Append('\n');
                }
            }
            sb.Append('\n');
        }

        private static string Paragraphs(XElement body)
        {
            if (body == null) return "";
            return string.Join("\n", body.Descendants(A + "p").Select(p => string.Concat(p.Elements().Select(x =>
                x.Name == A + "br" ? "\n" : x.Name == A + "r" || x.Name == A + "fld" ? (string)x.Element(A + "t") ?? "" : ""))).Where(t => t.Trim().Length > 0));
        }

        private sealed class Rel { public string Type; public string Target; }

        private static Dictionary<string, Rel> Rels(ZipArchive zip, string part)
        {
            var d = new Dictionary<string, Rel>();
            int cut = part.LastIndexOf('/');
            string dir = part.Substring(0, cut);
            var x = Load(zip, dir + "/_rels/" + part.Substring(cut + 1) + ".rels");
            if (x == null) return d;
            foreach (var r in x.Root.Elements(Pkg + "Relationship"))
            {
                if ((string)r.Attribute("TargetMode") == "External") continue;
                d[(string)r.Attribute("Id") ?? ""] = new Rel { Type = (string)r.Attribute("Type") ?? "", Target = Join(dir, (string)r.Attribute("Target") ?? "") };
            }
            return d;
        }

        private static string Join(string dir, string target)
        {
            if (target.StartsWith("/", StringComparison.Ordinal)) return target.TrimStart('/');
            var seg = dir.Split('/').ToList();
            foreach (var s in target.Split('/'))
            {
                if (s == "..") { if (seg.Count > 0) seg.RemoveAt(seg.Count - 1); }
                else if (s != "." && s.Length > 0) seg.Add(s);
            }
            return string.Join("/", seg);
        }

        private static XDocument Load(ZipArchive zip, string name)
        {
            var e = zip.GetEntry(name);
            if (e == null) return null;
            if (e.Length > MaxPartBytes) throw new FolderException("File PowerPoint quá lớn để đọc.");
            var set = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxPartBytes };
            using (var s = e.Open())
            using (var r = XmlReader.Create(s, set)) return XDocument.Load(r);
        }
    }
}
