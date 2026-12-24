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

    public sealed class BaseDimStyle
    {
        public CadDimStyle Style;
        public string Purpose;
        /// <summary>Cỡ chữ / mũi tên trên giấy (mm); null = chưa có tỷ lệ in nên không đổi được.</summary>
        public double? TextMm, ArrowMm;
    }

    public sealed class BaseSymbol { public string Block, Purpose; public int Count; public string Tags = ""; }

    /// <summary>Phần Claude gửi thêm cho chuẩn trình bày tờ (việc 2); plugin kiểm lại với file.</summary>
    public sealed class SheetProposal
    {
        public readonly List<KeyValuePair<string, string>> DimStyles = new List<KeyValuePair<string, string>>();
        public readonly List<KeyValuePair<string, string>> Symbols = new List<KeyValuePair<string, string>>();
        public string TitleBlock;
        public Dictionary<string, string> TitleTags = new Dictionary<string, string>();
        public bool IsEmpty => DimStyles.Count + Symbols.Count == 0 && string.IsNullOrEmpty(TitleBlock);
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
        public readonly List<BaseDimStyle> DimStyles = new List<BaseDimStyle>();
        public readonly List<BaseSymbol> Symbols = new List<BaseSymbol>();
        public TitleBlock Title;
        /// <summary>Tỷ lệ khung nhìn dùng trong các trang in (mẫu số → số khung nhìn) và mẫu đánh số tờ (mẫu → số tờ): plugin tự đọc.</summary>
        public List<KeyValuePair<double, int>> Scales = new List<KeyValuePair<double, int>>();
        public List<KeyValuePair<string, int>> Numbering = new List<KeyValuePair<string, int>>();
        public bool HasSheetPart => DimStyles.Count + Symbols.Count + Scales.Count + Numbering.Count > 0 || Title != null;
        /// <summary>Các dòng trình bày tờ để hiện trên thẻ duyệt.</summary>
        public List<string> SheetLines()
        {
            var r = new List<string>();
            foreach (var s in DimStyles) r.Add($"Kiểu kích thước {s.Style.Name}: {s.Purpose}" + (s.TextMm.HasValue ? $" · chữ {ProjectStandard.Num(s.TextMm.Value)} mm trên giấy" : "") + (s.Style.Arrow.Length > 0 ? " · mũi " + s.Style.Arrow : ""));
            if (Title != null) r.Add($"Khung tên: block {Title.Block} (" + string.Join(", ", Title.Tags.Select(kv => ProjectStandard.FieldLabel(kv.Key) + " = ô " + kv.Value)) + ")");
            foreach (var s in Symbols) r.Add($"Ký hiệu {s.Block}: {s.Purpose} ({s.Count} chỗ)");
            if (Scales.Count > 0) r.Add("Tỷ lệ khung nhìn: " + string.Join(", ", Scales.Select(s => $"1:{ProjectStandard.Num(s.Key)} ({s.Value})")));
            if (Numbering.Count > 0) r.Add("Cách đánh số tờ: " + string.Join(", ", Numbering.Select(n => $"{n.Key} ({n.Value} tờ)")));
            return r;
        }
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
                                                   double? scale, DrawingStandard skill, SheetProposal sheet = null)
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
            ProposeSheet(p, d, scale, mm, sheet);
            p.Differences.AddRange(Differences(p, skill));
            p.Markdown = ToMarkdown(p);
            return p;
        }

        public static string FieldLabel(string field)
        {
            switch (field)
            {
                case "number": return "số tờ";
                case "name": return "tên tờ";
                case "scale": return "tỷ lệ";
                case "date": return "ngày";
                case "revision": return "lần sửa";
                case "project": return "dự án";
                case "drawn": return "người vẽ";
                case "checked": return "người kiểm";
                default: return field;
            }
        }

        private static IEnumerable<CadEntity> Everything(CadDrawing d) => d.Entities.Concat(d.Sheets.SelectMany(s => s.Entities));

        private static void ProposeSheet(BaseStandardProposal p, CadDrawing d, double? scale, double mm, SheetProposal s)
        {
            foreach (var kv in (s?.DimStyles ?? new List<KeyValuePair<string, string>>()).Take(10))
            {
                var row = d.DimStyleRows.FirstOrDefault(x => x.Name.Equals((kv.Key ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
                if (row == null) { p.Rejected.Add("kiểu kích thước " + kv.Key + " (không có trong bản vẽ)"); continue; }
                if (p.DimStyles.Any(x => x.Style == row)) continue;
                var b = new BaseDimStyle { Style = row, Purpose = Clean(kv.Value, 60) };
                // DIMSCALE 0 / annotative / đúng bằng tỷ lệ in: DIMTXT đã là mm trên giấy; còn lại đổi từ cỡ trong model
                bool paper = row.Annotative || row.Scale <= 0 || (scale.HasValue && row.Scale > 1 && Math.Abs(row.Scale * Math.Max(mm, 0) - scale.Value) <= scale.Value * 0.01);
                double? Paper(double v) => paper ? Math.Round(v, 2) : scale > 0 && mm > 0 ? Math.Round(v * row.Scale * mm / scale.Value, 2) : (double?)null;
                b.TextMm = Paper(row.TextHeight); b.ArrowMm = Paper(row.ArrowSize);
                if (b.TextMm > 50 || b.TextMm <= 0) b.TextMm = b.ArrowMm = null;
                p.DimStyles.Add(b);
            }
            foreach (var kv in (s?.Symbols ?? new List<KeyValuePair<string, string>>()).Take(60))
            {
                var on = Everything(d).Where(e => e.Type == "INSERT" && !e.Xref && string.Equals(e.Block, (kv.Key ?? "").Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
                if (on.Count == 0) { p.Rejected.Add("ký hiệu " + kv.Key + " (block không có trong bản vẽ)"); continue; }
                if (p.Symbols.Any(x => x.Block.Equals(on[0].Block, StringComparison.OrdinalIgnoreCase))) continue;
                p.Symbols.Add(new BaseSymbol { Block = on[0].Block, Purpose = Clean(kv.Value, 60), Count = on.Count, Tags = string.Join(", ", (on.FirstOrDefault(e => e.Attributes != null)?.Attributes ?? new List<KeyValuePair<string, string>>()).Select(a => a.Key).Take(8)) });
            }
            var all = Everything(d).ToList();
            List<TitleBlock> titles;
            if (!string.IsNullOrEmpty(s?.TitleBlock))
            {
                var bad = s.TitleTags.Where(kv => !SheetInfo.Fields.Contains(kv.Key) || !all.Any(e => string.Equals(e.Block, s.TitleBlock, StringComparison.OrdinalIgnoreCase) && e.Attributes != null && e.Attributes.Any(a => a.Key.Equals(kv.Value, StringComparison.OrdinalIgnoreCase)))).ToList();
                foreach (var kv in bad) p.Rejected.Add($"ô khung tên {kv.Key} = {kv.Value} (không có trong block {s.TitleBlock})");
                titles = SheetInfo.TitleBlocks(all, s.TitleBlock, s.TitleTags.Where(kv => !bad.Contains(kv)).ToDictionary(kv => kv.Key, kv => kv.Value))
                    .Where(t => t.Block.Equals(s.TitleBlock, StringComparison.OrdinalIgnoreCase)).ToList();
                if (titles.Count == 0) p.Rejected.Add($"khung tên {s.TitleBlock} (không có block này kèm ô thuộc tính)");
            }
            else titles = SheetInfo.TitleBlocks(all);
            // chỉ đưa khung tên vào chuẩn khi được chỉ ra: tự nhận chỉ dùng để rút cách đánh số
            if (!string.IsNullOrEmpty(s?.TitleBlock) && titles.Count > 0) p.Title = titles.OrderByDescending(t => t.Tags.Count).First();
            if (s == null || s.IsEmpty) return;
            p.Scales = d.Sheets.SelectMany(x => x.Viewports).Where(v => v.Scale > 0).GroupBy(v => Math.Round(v.Scale, 1))
                .Select(g => new KeyValuePair<double, int>(g.Key, g.Count())).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).Take(12).ToList();
            p.Numbering = SheetNumbering.Patterns(titles.Select(t => t.Number)).Take(8).ToList();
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
            // cỡ chữ của kiểu kích thước nhiều nhất vào bảng chữ, để công cụ ghi kích thước và Tự kiểm dùng được ngay
            var dim = p.DimStyles.Where(s => s.TextMm.HasValue).OrderByDescending(s => s.Style.Count).FirstOrDefault();
            if (p.Texts.Any(t => t.Purpose.ToLowerInvariant().Contains("kích thước"))) dim = null;
            if (p.Texts.Count > 0 || dim != null)
            {
                sb.Append("### Chữ và kích thước theo tỷ lệ in\n\n| Loại | Trên giấy | 1:").Append(Num(p.Scale ?? 0)).Append(" |\n| --- | --- | --- |\n");
                foreach (var t in p.Texts)
                    sb.Append("| ").Append(t.Purpose).Append(" | ").Append(Num(t.PaperMm)).Append(" mm | ").Append(Num(t.ModelHeight)).Append(" |\n");
                if (dim != null) sb.Append("| Chữ kích thước | ").Append(Num(dim.TextMm.Value)).Append(" mm | |\n");
                sb.Append('\n');
            }
            void Section(string title, string header, IEnumerable<string> rows)
            {
                var list = rows.ToList();
                if (list.Count == 0) return;
                sb.Append("## ").Append(title).Append(' ').Append(DrawingStandard.ProjectSection).Append("\n\n").Append(header).Append('\n')
                  .Append(string.Concat(Enumerable.Repeat("| --- ", header.Count(c => c == '|') - 1))).Append("|\n");
                foreach (var r in list) sb.Append(r).Append('\n');
                sb.Append('\n');
            }
            Section("Kiểu kích thước", "| Tên | Dùng cho | Chữ trên giấy | Mũi trên giấy | Kiểu mũi | Kiểu chữ |", p.DimStyles.Select(s =>
                $"| `{Clean(s.Style.Name, 120)}` | {s.Purpose} | {(s.TextMm.HasValue ? "chữ " + Num(s.TextMm.Value) + " mm" : "")} | {(s.ArrowMm.HasValue ? "mũi " + Num(s.ArrowMm.Value) + " mm" : "")} | {s.Style.Arrow} | {s.Style.TextStyle} |"));
            if (p.Title != null) Section("Khung tên", "| Trường | Giá trị |", new[] { $"| block | `{p.Title.Block}` |" }.Concat(p.Title.Tags.Select(kv => $"| {kv.Key} | `{kv.Value}` |")));
            Section("Ký hiệu", "| Block | Dùng cho | Ô thuộc tính |", p.Symbols.Select(s => $"| `{s.Block}` | {s.Purpose} | {s.Tags} |"));
            Section("Tỷ lệ khung nhìn", "| Tỷ lệ | Số khung nhìn trong mẫu |", p.Scales.Select(s => $"| 1:{Num(s.Key)} | {s.Value} |"));
            Section("Cách đánh số tờ", "| Mẫu (# = chữ số) | Số tờ trong mẫu |", p.Numbering.Select(n => $"| `{n.Key}` | {n.Value} |"));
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
            var r = new DrawingStandard { DimTextMm = std.DimTextMm, GapMm = std.GapMm, Sheet = std.Sheet };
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
            if (p.Sheet is SheetStandard sh)
            {
                foreach (var kv in sh.DimStyles) sb.Append("- kiểu kích thước ").Append(RuleLogic.Clean(kv.Key)).Append(": ").Append(RuleLogic.Clean(kv.Value)).Append('\n');
                if (!string.IsNullOrEmpty(sh.TitleBlock))
                    sb.Append("- khung tên: block ").Append(RuleLogic.Clean(sh.TitleBlock)).Append(" (").Append(string.Join(", ", sh.TitleTags.Select(kv => FieldLabel(kv.Key) + " = ô " + RuleLogic.Clean(kv.Value)))).Append(")\n");
                if (sh.Scales.Count > 0) sb.Append("- tỷ lệ khung nhìn: ").Append(string.Join(", ", sh.Scales.Select(x => "1:" + Num(x)))).Append('\n');
                if (sh.Numbering.Count > 0) sb.Append("- cách đánh số tờ (# = chữ số): ").Append(string.Join(", ", sh.Numbering.Select(RuleLogic.Clean))).Append('\n');
                foreach (var kv in sh.Symbols) sb.Append("- ký hiệu block ").Append(RuleLogic.Clean(kv.Key)).Append(": ").Append(RuleLogic.Clean(kv.Value)).Append('\n');
            }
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
            var m = new DrawingStandard { DimTextMm = project.DimTextMm ?? skill.DimTextMm, GapMm = project.GapMm ?? skill.GapMm, Sheet = project.Sheet ?? skill.Sheet };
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
