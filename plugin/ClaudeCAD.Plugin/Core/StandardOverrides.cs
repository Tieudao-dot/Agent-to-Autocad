using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Values the user confirmed in one chat that differ from the skill's tables (tool set_chat_standard, saved with the
    /// chat): text heights, dimension text, layer rows, gap, print scale. They win over the tables for the rest of the
    /// chat, in the drawing tools and in verify_drawing (docs/ke-hoach-tu-kiem.md §11).
    /// They only change tables the skills already have: no check is added that the skill does not ask for.
    /// </summary>
    public sealed class StandardOverrides
    {
        public const int MaxRows = 40;

        public readonly List<TextStandard> Texts = new List<TextStandard>();
        public double? DimTextMm;
        public double? GapMm;
        /// <summary>"1:50"; used only while the palette's Tỷ lệ box is empty (the box always wins).</summary>
        public string Scale;
        public readonly List<LayerStandard> Layers = new List<LayerStandard>();

        public bool IsEmpty => Texts.Count == 0 && DimTextMm == null && GapMm == null && string.IsNullOrEmpty(Scale) && Layers.Count == 0;

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly Regex LayerName = new Regex(@"^[^<>/\\"":;?*|,=`]{1,255}$");
        private static readonly Regex LinetypeName = new Regex(@"^[A-Za-z0-9_\-.$]+$");

        // ------------------------------------------------------------------ parameters of set_chat_standard

        /// <summary>Reads the parameters of set_chat_standard (texts, dim_text_mm, layers, gap_mm, scale); bad values throw INVALID_PARAMS.</summary>
        public static StandardOverrides FromParams(Params p)
        {
            var o = new StandardOverrides();
            if (p.Has("texts"))
            {
                foreach (var v in p.Array("texts"))
                {
                    if (!(v is Dictionary<string, object> d)) throw ToolException.Invalid("set_chat_standard: mỗi mục của \"texts\" phải có dạng {\"label\", \"paper_mm\"}.");
                    var row = new Params(p.Tool, d);
                    var label = (row.Str("label", "") ?? "").Trim();
                    if (label.Length == 0) throw ToolException.Invalid("set_chat_standard: \"texts[].label\" is the row label of the skill's text table, e.g. \"Tên phòng\".");
                    o.Texts.Add(new TextStandard { Label = label, PaperMm = PaperMm(row.Num("paper_mm"), "texts[].paper_mm") });
                }
            }
            if (p.Has("dim_text_mm")) o.DimTextMm = PaperMm(p.Num("dim_text_mm"), "dim_text_mm");
            if (p.Has("gap_mm"))
            {
                var g = p.Num("gap_mm");
                if (!(g >= 0.1 && g <= 1000)) throw ToolException.Invalid("set_chat_standard: \"gap_mm\" phải từ 0.1 đến 1000 mm.");
                o.GapMm = g;
            }
            if (p.Has("scale"))
            {
                var s = p.Str("scale").Trim();
                var d = DrawingStandard.ScaleDenominator(s);
                if (d == null || d > 100000) throw ToolException.Invalid($"set_chat_standard: \"scale\" \"{s}\" phải có dạng \"1:50\".");
                o.Scale = "1:" + d.Value.ToString("0.###", Inv);
            }
            if (p.Has("layers"))
            {
                foreach (var v in p.Array("layers"))
                {
                    if (!(v is Dictionary<string, object> d)) throw ToolException.Invalid("set_chat_standard: mỗi mục của \"layers\" phải có dạng {\"name\", \"color\"?, \"linetype\"?, \"lineweight\"?}.");
                    var row = new Params(p.Tool, d);
                    var name = (row.Str("name", "") ?? "").Trim();
                    if (!LayerName.IsMatch(name)) throw ToolException.Invalid($"set_chat_standard: tên layer \"{name}\" không hợp lệ.");
                    var l = new LayerStandard { Name = name };
                    if (row.Has("color"))
                    {
                        var c = row.Num("color");
                        int aci = (int)Math.Round(c);
                        if (Math.Abs(c - aci) > 1e-9 || aci < 1 || aci > 255) throw ToolException.Invalid("set_chat_standard: \"color\" của layer phải là chỉ số màu ACI 1-255.");
                        l.Color = aci;
                    }
                    if (row.Has("linetype"))
                    {
                        var lt = row.Str("linetype").Trim();
                        if (!LinetypeName.IsMatch(lt)) throw ToolException.Invalid($"set_chat_standard: linetype \"{lt}\" phải là tên kiểu đường, ví dụ CONTINUOUS.");
                        l.Linetype = lt.ToUpperInvariant();
                    }
                    if (row.Has("lineweight"))
                    {
                        var w = row.Num("lineweight");
                        if (!(w >= 0 && w <= 2.11)) throw ToolException.Invalid("set_chat_standard: \"lineweight\" của layer phải từ 0 đến 2.11 mm.");
                        l.Lineweight = w;
                    }
                    o.Layers.Add(l);
                }
            }
            if (o.Texts.Count > MaxRows || o.Layers.Count > MaxRows) throw ToolException.Invalid($"set_chat_standard: tối đa {MaxRows} cỡ chữ / layer.");
            return o;
        }

        private static double PaperMm(double v, string name)
        {
            if (!(v > 0 && v <= 50)) throw ToolException.Invalid($"set_chat_standard: \"{name}\" là chiều cao trên giấy tính bằng mm (0-50), ví dụ 3.5.");
            return v;
        }

        // ------------------------------------------------------------------ merging

        /// <summary>A copy with `update` on top: same text label / layer name replaced (a layer keeps the fields the update leaves out).</summary>
        public StandardOverrides With(StandardOverrides update)
        {
            var r = Copy();
            if (update == null) return r;
            foreach (var t in update.Texts)
            {
                r.Texts.RemoveAll(x => Norm(x.Label) == Norm(t.Label));
                r.Texts.Add(new TextStandard { Label = t.Label, PaperMm = t.PaperMm });
            }
            r.DimTextMm = update.DimTextMm ?? r.DimTextMm;
            r.GapMm = update.GapMm ?? r.GapMm;
            r.Scale = string.IsNullOrEmpty(update.Scale) ? r.Scale : update.Scale;
            foreach (var l in update.Layers)
            {
                var old = r.Layers.FirstOrDefault(x => string.Equals(x.Name, l.Name, StringComparison.OrdinalIgnoreCase));
                var row = old ?? new LayerStandard { Name = l.Name };
                if (old == null) r.Layers.Add(row);
                row.Color = l.Color ?? row.Color;
                row.Linetype = l.Linetype ?? row.Linetype;
                row.Lineweight = l.Lineweight ?? row.Lineweight;
            }
            return r;
        }

        public StandardOverrides Copy()
        {
            var r = new StandardOverrides { DimTextMm = DimTextMm, GapMm = GapMm, Scale = Scale };
            r.Texts.AddRange(Texts.Select(t => new TextStandard { Label = t.Label, PaperMm = t.PaperMm }));
            r.Layers.AddRange(Layers.Select(CopyLayer));
            return r;
        }

        private static LayerStandard CopyLayer(LayerStandard l) =>
            new LayerStandard { Name = l.Name, Content = l.Content, Color = l.Color, Linetype = l.Linetype, Lineweight = l.Lineweight };

        private static string Norm(string s) => Regex.Replace((s ?? "").Trim().ToLowerInvariant(), @"\s+", " ");

        /// <summary>Rows of the skill's text table this label stands for: same label, or one label containing the other.</summary>
        private static bool SameKind(string tableLabel, string label)
        {
            string a = Norm(tableLabel), b = Norm(label);
            if (a.Length == 0 || b.Length == 0) return false;
            return a == b || (b.Length >= 3 && a.Contains(b)) || (a.Length >= 3 && b.Contains(a));
        }

        // ------------------------------------------------------------------ the effective standard

        /// <summary>
        /// The skill's standard with the chat's confirmed values on top (null when there is neither). Rows change only in
        /// tables the skills have; what has no table is listed in `ignored` (in Vietnamese, for the tool result).
        /// </summary>
        public static DrawingStandard Apply(DrawingStandard skill, StandardOverrides ov, List<string> ignored = null)
        {
            ignored = ignored ?? new List<string>();
            if (ov == null || ov.IsEmpty) return skill;
            var r = new DrawingStandard { Sheet = skill?.Sheet };
            if (skill != null)
            {
                foreach (var kv in skill.Layers) r.Layers[kv.Key] = CopyLayer(kv.Value);
                r.Texts.AddRange(skill.Texts.Select(t => new TextStandard { Label = t.Label, PaperMm = t.PaperMm }));
                r.DimTextMm = skill.DimTextMm;
                r.GapMm = skill.GapMm;
                r.Sources.AddRange(skill.Sources);
            }

            if (ov.Texts.Count > 0)
            {
                if (!r.HasTexts) ignored.Add("cỡ chữ (skill không có bảng \"Chữ và kích thước theo tỷ lệ in\")");
                else
                    foreach (var t in ov.Texts)
                    {
                        var same = r.Texts.Where(x => SameKind(x.Label, t.Label)).ToList();
                        if (same.Count == 0) r.Texts.Add(new TextStandard { Label = t.Label, PaperMm = t.PaperMm });
                        foreach (var x in same) x.PaperMm = t.PaperMm;
                    }
            }
            if (ov.DimTextMm is double dt)
            {
                if (r.DimTextMm == null) ignored.Add("chữ kích thước (skill không có dòng \"Chữ kích thước\")");
                else r.DimTextMm = dt;
            }
            if (ov.Layers.Count > 0)
            {
                if (!r.HasLayers) ignored.Add("layer (skill không có \"Bảng layer chuẩn\")");
                else
                    foreach (var l in ov.Layers)
                    {
                        if (r.Layers.TryGetValue(l.Name, out var row))
                        {
                            row.Color = l.Color ?? row.Color;
                            row.Linetype = l.Linetype ?? row.Linetype;
                            row.Lineweight = l.Lineweight ?? row.Lineweight;
                        }
                        else r.Layers[l.Name] = CopyLayer(l);
                    }
            }
            if (ov.GapMm is double g) r.GapMm = g;
            if (!r.IsEmpty && !r.Sources.Contains(ChatSource)) r.Sources.Add(ChatSource);
            return r.IsEmpty ? skill : r;
        }

        /// <summary>Source name of the confirmed values in DrawingStandard.Sources.</summary>
        public const string ChatSource = "thông số đã xác nhận trong đoạn chat";

        /// <summary>Short Vietnamese list of the values, for the tool result and the docs ("chữ Tên phòng 5 mm; layer TUONG màu 1").</summary>
        public string Summary()
        {
            var parts = new List<string>();
            foreach (var t in Texts) parts.Add($"chữ {t.Label} {Mm(t.PaperMm)} mm");
            if (DimTextMm is double dt) parts.Add($"chữ kích thước {Mm(dt)} mm");
            foreach (var l in Layers)
            {
                var props = new List<string>();
                if (l.Color is int c) props.Add($"màu {c}");
                if (!string.IsNullOrEmpty(l.Linetype)) props.Add(l.Linetype);
                if (l.Lineweight is double w) props.Add($"{Mm(w)} mm");
                parts.Add($"layer {l.Name}" + (props.Count > 0 ? " " + string.Join(" ", props) : ""));
            }
            if (GapMm is double g) parts.Add($"khe hở {Mm(g)} mm");
            if (!string.IsNullOrEmpty(Scale)) parts.Add($"tỷ lệ {Scale}");
            return string.Join("; ", parts);
        }

        private static string Mm(double v) => v.ToString("0.###", Inv);

        // ------------------------------------------------------------------ JSON (saved with the chat)

        public Dictionary<string, object> ToDict()
        {
            var d = new Dictionary<string, object>();
            if (Texts.Count > 0)
                d["texts"] = Texts.Select(t => (object)new Dictionary<string, object> { ["label"] = t.Label, ["paper_mm"] = t.PaperMm }).ToList();
            if (DimTextMm is double dt) d["dim_text_mm"] = dt;
            if (GapMm is double g) d["gap_mm"] = g;
            if (!string.IsNullOrEmpty(Scale)) d["scale"] = Scale;
            if (Layers.Count > 0)
                d["layers"] = Layers.Select(l =>
                {
                    var x = new Dictionary<string, object> { ["name"] = l.Name };
                    if (l.Color is int c) x["color"] = (double)c;
                    if (!string.IsNullOrEmpty(l.Linetype)) x["linetype"] = l.Linetype;
                    if (l.Lineweight is double w) x["lineweight"] = w;
                    return (object)x;
                }).ToList();
            return d;
        }

        /// <summary>Reads a saved value; anything malformed is dropped (a chat file never fails to open because of it).</summary>
        public static StandardOverrides FromDict(Dictionary<string, object> d)
        {
            if (d == null) return null;
            try
            {
                var o = FromParams(new Params("set_chat_standard", d));
                return o.IsEmpty ? null : o;
            }
            catch (ToolException) { return null; }
        }
    }
}
