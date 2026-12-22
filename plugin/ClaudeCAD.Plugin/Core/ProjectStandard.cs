using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Một layer của chuẩn rút từ bản vẽ gốc: tên / màu / nét lấy từ FILE, "dùng cho" do Claude diễn giải.</summary>
    public sealed class BaseLayer
    {
        public string Name;
        public string Purpose;
        public int? Aci;
        public string Linetype;
        public double? Lineweight;
    }

    /// <summary>Một cỡ chữ của chuẩn: chiều cao trong model lấy từ FILE, quy ra mm trên giấy theo tỷ lệ in.</summary>
    public sealed class BaseText
    {
        public string Purpose;
        public double ModelHeight;
        public double PaperMm;
        public string Layers = "";
        public int Count;
    }

    /// <summary>Đề xuất "chuẩn dự án" từ một bản vẽ gốc, chờ khách duyệt trên thẻ.</summary>
    public sealed class BaseStandardProposal
    {
        public string Id = Guid.NewGuid().ToString("N").Substring(0, 12);
        public string File = "";
        public double MmPerUnit;
        public double? Scale;
        public readonly List<BaseLayer> Layers = new List<BaseLayer>();
        public readonly List<BaseText> Texts = new List<BaseText>();
        /// <summary>Tên / cỡ Claude gửi nhưng không có trong file (bị bỏ, không vào chuẩn).</summary>
        public readonly List<string> Rejected = new List<string>();
        /// <summary>Chỗ bản vẽ gốc lệch chuẩn của skill đang dùng (FB-6: bản vẽ gốc thắng skill khi áp dụng).</summary>
        public readonly List<string> Differences = new List<string>();
        public string Markdown = "";
    }

    /// <summary>
    /// "Bản vẽ gốc" G2 (docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md): hồ sơ bản vẽ → chuẩn dự án. Chuẩn lưu ở
    /// &lt;thư mục dự án&gt;\standard.md theo đúng định dạng bảng mà <see cref="DrawingStandard.Parse"/> đọc, nên công cụ vẽ, chữ
    /// tự lấy chiều cao và Tự kiểm dùng được ngay. Khi gộp với skill: chuẩn dự án thắng, skill lấp chỗ thiếu (FB-6).
    /// </summary>
    public static class ProjectStandard
    {
        public const string FileName = "standard.md";
        public const string SourceName = "chuẩn dự án";
        public const int MaxLayers = 120;
        public const int MaxTexts = 20;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Num(double v) => v.ToString("0.###", Inv);

        /// <summary>
        /// Kiểm đề xuất của Claude với dữ liệu thật của file: layer phải có trong file (màu / nét lấy từ file, không nhận số Claude
        /// đưa); cỡ chữ phải là một chiều cao có trong file (sai số 1 %). scale = mẫu số tỷ lệ in; không có thì không dựng bảng chữ.
        /// </summary>
        public static BaseStandardProposal Propose(CadDrawing d, IList<KeyValuePair<string, string>> layers, IList<KeyValuePair<double, string>> texts,
                                                   double? scale, DrawingStandard skill)
        {
            var (_, mm) = CadProfile.Units(d.InsUnits);
            var p = new BaseStandardProposal { File = d.File, MmPerUnit = mm, Scale = scale };
            foreach (var kv in (layers ?? new List<KeyValuePair<string, string>>()).Take(MaxLayers))
            {
                var name = (kv.Key ?? "").Trim();
                var l = d.Layers.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
                if (l == null) { p.Rejected.Add("layer " + name + " (không có trong bản vẽ)"); continue; }
                if (DrawingStandard.IsLayer0(l.Name) || l.Name.Equals("Defpoints", StringComparison.OrdinalIgnoreCase)) { p.Rejected.Add("layer " + l.Name + " (layer hệ thống)"); continue; }
                if (p.Layers.Any(x => x.Name.Equals(l.Name, StringComparison.OrdinalIgnoreCase))) continue;
                p.Layers.Add(new BaseLayer
                {
                    Name = l.Name,
                    Purpose = Clean(kv.Value, 60),
                    Aci = l.Color >= 1 && l.Color <= 255 ? l.Color : (int?)null,
                    Linetype = string.IsNullOrEmpty(l.Linetype) ? null : l.Linetype.ToUpperInvariant(),
                    Lineweight = l.Lineweight,
                });
            }
            if (texts != null && texts.Count > 0)
            {
                if (scale == null || scale <= 0) p.Rejected.Add("bảng chữ (chưa có tỷ lệ in để đổi chiều cao trong model ra mm trên giấy)");
                else if (mm <= 0) p.Rejected.Add("bảng chữ (bản vẽ không đặt đơn vị)");
                else
                {
                    var all = d.Entities.Where(e => (e.Type == "TEXT" || e.Type == "MTEXT") && e.Height > 0).ToList();
                    foreach (var kv in texts.Take(MaxTexts))
                    {
                        var on = all.Where(t => Math.Abs(t.Height - kv.Key) <= Math.Abs(kv.Key) * 0.01).ToList();
                        if (on.Count == 0) { p.Rejected.Add("chữ cao " + Num(kv.Key) + " (không có trong bản vẽ)"); continue; }
                        double paper = Math.Round(kv.Key * mm / scale.Value, 2);
                        if (paper <= 0 || paper > 50) { p.Rejected.Add("chữ cao " + Num(kv.Key) + " (ra " + Num(paper) + " mm trên giấy: sai tỷ lệ?)"); continue; }
                        p.Texts.Add(new BaseText
                        {
                            Purpose = Clean(kv.Value, 60), ModelHeight = kv.Key, PaperMm = paper, Count = on.Count,
                            Layers = string.Join(", ", on.Select(t => t.Layer).Distinct(StringComparer.OrdinalIgnoreCase).Take(4)),
                        });
                    }
                }
            }
            p.Differences.AddRange(Differences(p, skill));
            p.Markdown = ToMarkdown(p);
            return p;
        }

        private static string Clean(string s, int n)
        {
            s = (s ?? "").Replace('|', '/').Replace('`', '\'').Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (s.Length == 0) s = "—";
            return s.Length <= n ? s : s.Substring(0, n) + "…";
        }

        /// <summary>Markdown theo định dạng skill: "Bảng layer chuẩn" + "Chữ và kích thước theo tỷ lệ in" (cột "Trên giấy").</summary>
        public static string ToMarkdown(BaseStandardProposal p)
        {
            var sb = new StringBuilder();
            sb.Append("# Chuẩn dự án rút từ bản vẽ gốc ").Append(p.File).Append("\n\n");
            sb.Append("> Màu / linetype / lineweight lấy từ bản vẽ; cột \"Nội dung\" do CAD diễn giải, chủ dự án đã duyệt. Bộ quy tắc > chuẩn này > skill.\n\n");
            if (p.Layers.Count > 0)
            {
                sb.Append("## Bảng layer chuẩn\n\n| Layer | Nội dung | Màu | Linetype | Lineweight |\n| --- | --- | --- | --- | --- |\n");
                foreach (var l in p.Layers)
                    sb.Append("| `").Append(l.Name).Append("` | ").Append(l.Purpose).Append(" | ").Append(l.Aci?.ToString(Inv) ?? "")
                      .Append(" | ").Append(l.Linetype ?? "").Append(" | ").Append(l.Lineweight.HasValue ? Num(l.Lineweight.Value) : "").Append(" |\n");
                sb.Append('\n');
            }
            if (p.Texts.Count > 0)
            {
                sb.Append("### Chữ và kích thước theo tỷ lệ in\n\n| Loại | Trên giấy | 1:").Append(Num(p.Scale ?? 0)).Append(" |\n| --- | --- | --- |\n");
                foreach (var t in p.Texts)
                    sb.Append("| ").Append(t.Purpose).Append(" | ").Append(Num(t.PaperMm)).Append(" mm | ").Append(Num(t.ModelHeight)).Append(" |\n");
                sb.Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>Chỗ bản vẽ gốc khác chuẩn của skill: cùng tên layer khác màu / nét; layer không có trong bảng của skill.</summary>
        public static List<string> Differences(BaseStandardProposal p, DrawingStandard skill)
        {
            var res = new List<string>();
            if (skill == null || skill.IsEmpty) return res;
            foreach (var l in p.Layers)
            {
                if (!skill.Layers.TryGetValue(l.Name, out var s))
                {
                    if (skill.HasLayers) res.Add($"Layer {l.Name} không có trong bảng layer của skill ({string.Join(", ", skill.Sources)}).");
                    continue;
                }
                if (s.Color.HasValue && l.Aci.HasValue && s.Color.Value != l.Aci.Value) res.Add($"Layer {l.Name}: màu {l.Aci} (bản vẽ) ≠ {s.Color} (skill).");
                if (!string.IsNullOrEmpty(s.Linetype) && !string.IsNullOrEmpty(l.Linetype) && !s.Linetype.Equals(l.Linetype, StringComparison.OrdinalIgnoreCase))
                    res.Add($"Layer {l.Name}: linetype {l.Linetype} (bản vẽ) ≠ {s.Linetype} (skill).");
                if (s.Lineweight.HasValue && l.Lineweight.HasValue && Math.Abs(s.Lineweight.Value - l.Lineweight.Value) > 1e-6)
                    res.Add($"Layer {l.Name}: lineweight {Num(l.Lineweight.Value)} (bản vẽ) ≠ {Num(s.Lineweight.Value)} (skill).");
            }
            if (skill.HasTexts)
                foreach (var t in p.Texts.Where(t => !skill.Texts.Any(s => Math.Abs(s.PaperMm - t.PaperMm) < 0.01)))
                    res.Add($"Chữ \"{t.Purpose}\" {Num(t.PaperMm)} mm trên giấy: skill không có cỡ này ({string.Join(", ", skill.Texts.Select(s => Num(s.PaperMm)).Distinct())} mm).");
            return res;
        }

        /// <summary>
        /// FB-3 Q3: cỡ chữ của bản vẽ gốc (mm trên giấy) trái quy tắc "chiều cao chữ" của bộ quy tắc đang bật. Khớp quy tắc với
        /// cỡ chữ theo loại chữ (bỏ chữ "chữ", so chứa nhau) hoặc theo layer chung.
        /// </summary>
        public static List<string> RuleDifferences(BaseStandardProposal p, IEnumerable<Rule> rules)
        {
            var res = new List<string>();
            if (p == null || rules == null) return res;
            foreach (var r in rules.Where(r => r.Enabled && r.Value.HasValue && RuleLogic.ParamKey(r.Param) == "text_height"))
                foreach (var t in p.Texts)
                {
                    var tl = t.Layers.Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries);
                    bool match = RuleSkillConflicts.SameKind(t.Purpose, r.Object) || r.Layers.Any(l => tl.Contains(l, StringComparer.OrdinalIgnoreCase));
                    if (!match || RuleSkillConflicts.Satisfies(r, t.PaperMm)) continue;
                    if (res.Count < RuleSkillConflicts.MaxConflicts)
                        res.Add($"Lệch bộ quy tắc: chữ \"{t.Purpose}\" {Num(t.PaperMm)} mm trên giấy, quy tắc \"{r.Object} · {r.Param} {RuleLogic.Condition(r)}\""
                            + (string.IsNullOrEmpty(r.Source) ? "" : $" ({r.Source})") + " — khi vẽ tiếp, CAD theo bộ quy tắc.");
                }
            return res;
        }

        /// <summary>
        /// Chuẩn của lượt theo thứ tự FB-6: bộ quy tắc &gt; bản vẽ gốc &gt; giá trị người dùng chốt trong chat &gt; skill. deviation = chỗ
        /// người dùng vừa chọn "vẽ theo yêu cầu" cho RIÊNG lượt này: nhận thêm cỡ chữ / layer đó để Tự kiểm không bắt sửa ngược.
        /// </summary>
        public static DrawingStandard Effective(DrawingStandard skill, DrawingStandard project, StandardOverrides chat, IEnumerable<Rule> rules, IEnumerable<RequestConflict> deviation = null)
        {
            var std = WithProject(StandardOverrides.Apply(WithProject(skill, project), chat), project);
            std = RuleSkillConflicts.Apply(std, rules);
            var dev = (deviation ?? Enumerable.Empty<RequestConflict>()).Where(d => d.PaperMm.HasValue || d.Layer != null).ToList();
            if (std == null || dev.Count == 0) return std;
            var r = new DrawingStandard { DimTextMm = std.DimTextMm, GapMm = std.GapMm };
            foreach (var kv in std.Layers) r.Layers[kv.Key] = kv.Value;
            r.Texts.AddRange(std.Texts);
            r.Sources.AddRange(std.Sources);
            foreach (var d in dev)
            {
                if (d.Layer != null && r.HasLayers && !r.Layers.ContainsKey(d.Layer)) r.Layers[d.Layer] = new LayerStandard { Name = d.Layer, Content = d.Object };
                if (d.PaperMm is double mm)
                {
                    if (TextMatch.Fold(d.Object).Contains("kich thuoc")) r.DimTextMm = mm;
                    else if (r.HasTexts) r.Texts.Add(new TextStandard { Label = d.Object, PaperMm = mm });
                }
            }
            return r;
        }

        /// <summary>Bảng chuẩn dự án gọn cho AI (tin gửi kèm): layer → dùng cho, cỡ chữ trên giấy.</summary>
        public static string ForPrompt(DrawingStandard p, int maxChars = 3000)
        {
            if (p == null || p.IsEmpty) return null;
            var sb = new StringBuilder();
            foreach (var l in p.Layers.Values)
                sb.Append("- layer ").Append(RuleLogic.Clean(l.Name)).Append(": ").Append(RuleLogic.Clean(l.Content ?? "")).Append(l.Color.HasValue ? $" · màu {l.Color}" : "")
                  .Append(string.IsNullOrEmpty(l.Linetype) ? "" : " · " + RuleLogic.Clean(l.Linetype)).Append('\n');
            foreach (var t in p.Texts) sb.Append("- chữ ").Append(RuleLogic.Clean(t.Label)).Append(": ").Append(Num(t.PaperMm)).Append(" mm trên giấy\n");
            if (p.DimTextMm is double d) sb.Append("- chữ kích thước: ").Append(Num(d)).Append(" mm trên giấy\n");
            string s = sb.ToString().TrimEnd();
            return s.Length <= maxChars ? s : s.Substring(0, s.LastIndexOf('\n', maxChars)) + "\n- … (bảng còn dài)";
        }

        public static string FilePath(string projectDir) => Path.Combine(projectDir, FileName);

        /// <summary>Chuẩn dự án đã lưu (null = chưa có / lỗi đọc).</summary>
        public static DrawingStandard Load(string projectDir)
        {
            try
            {
                var f = FilePath(projectDir);
                if (!System.IO.File.Exists(f)) return null;
                var std = DrawingStandard.Parse(System.IO.File.ReadAllText(f, Encoding.UTF8), SourceName);
                return std.IsEmpty ? null : std;
            }
            catch (Exception) { return null; }
        }

        public static void Save(string projectDir, string markdown)
        {
            Directory.CreateDirectory(projectDir);
            SafeFile.WriteAllText(FilePath(projectDir), markdown);
        }

        /// <summary>
        /// Gộp vào lượt (FB-6): chuẩn dự án (bản vẽ gốc) thắng skill ở cùng layer / cùng loại chữ; skill chỉ lấp layer, loại chữ và
        /// ô (màu, nét) mà bản vẽ gốc không có. Bộ quy tắc áp sau, thắng cả hai (<see cref="RuleSkillConflicts"/>).
        /// </summary>
        public static DrawingStandard WithProject(DrawingStandard skill, DrawingStandard project)
        {
            if (project == null) return skill;
            if (skill == null) return project;
            var m = new DrawingStandard { DimTextMm = project.DimTextMm ?? skill.DimTextMm, GapMm = project.GapMm ?? skill.GapMm };
            foreach (var kv in project.Layers)
            {
                skill.Layers.TryGetValue(kv.Key, out var s);
                m.Layers[kv.Key] = new LayerStandard
                {
                    Name = kv.Value.Name, Content = string.IsNullOrEmpty(kv.Value.Content) ? s?.Content : kv.Value.Content, Color = kv.Value.Color ?? s?.Color,
                    Linetype = string.IsNullOrEmpty(kv.Value.Linetype) ? s?.Linetype : kv.Value.Linetype, Lineweight = kv.Value.Lineweight ?? s?.Lineweight,
                };
            }
            foreach (var kv in skill.Layers) if (!m.Layers.ContainsKey(kv.Key)) m.Layers[kv.Key] = kv.Value;
            m.Texts.AddRange(project.Texts);
            m.Texts.AddRange(skill.Texts.Where(t => !project.Texts.Any(p => RuleSkillConflicts.SameKind(p.Label, t.Label))));
            m.Sources.AddRange(project.Sources.Concat(skill.Sources));
            return m.IsEmpty ? null : m;
        }

        /// <summary>
        /// Quy tắc đo được cho Bộ quy tắc của dự án: mỗi cỡ chữ → "chữ trên layer … cao = x mm (trên giấy)", nguồn = bản vẽ gốc.
        /// Chỉ cỡ chữ (đo trên từng đối tượng, có sẵn trong bộ kiểm); khách duyệt trong bảng quy tắc trước khi lưu.
        /// </summary>
        public static List<Rule> ToRules(BaseStandardProposal p)
        {
            var list = new List<Rule>();
            foreach (var t in p.Texts)
            {
                var r = new Rule
                {
                    Id = RuleLogic.NewId(), Object = "Chữ " + t.Purpose, Param = "chiều cao chữ", Op = "=", Value = t.PaperMm, Unit = "mm",
                    Kind = "measure", Source = p.File + " · chữ cao " + Num(t.ModelHeight), SourceText = $"{t.Count} chữ cao {Num(t.ModelHeight)} trong bản vẽ gốc, tỷ lệ 1:{Num(p.Scale ?? 0)}",
                };
                foreach (var l in t.Layers.Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries)) r.Layers.Add(l);
                list.Add(r);
            }
            return list;
        }
    }
}
