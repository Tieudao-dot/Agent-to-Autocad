using System;
using System.Collections.Generic;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>Phép biến đổi 2D của một lần chèn block: x' = A·x + C·y + Tx, y' = B·x + D·y + Ty.</summary>
    public struct Affine2
    {
        public double A, B, C, D, Tx, Ty;
        public Affine2(double a, double b, double c, double d, double tx, double ty) { A = a; B = b; C = c; D = d; Tx = tx; Ty = ty; }
        public static readonly Affine2 Identity = new Affine2(1, 0, 0, 1, 0, 0);

        public double[] Apply(double[] p) => p == null ? null : new[] { A * p[0] + C * p[1] + Tx, B * p[0] + D * p[1] + Ty };
        public double Det => A * D - B * C;
        /// <summary>Tỷ lệ độ dài (tỷ lệ không đều: trung bình nhân).</summary>
        public double Scale => Math.Sqrt(Math.Abs(Det));

        /// <summary>Tỷ lệ X = Y, không xiên: cung tròn vẫn là cung tròn.</summary>
        public bool Uniform
        {
            get
            {
                double u = Math.Sqrt(A * A + B * B), v = Math.Sqrt(C * C + D * D), m = Math.Max(u, v);
                return Math.Abs(u - v) <= 1e-6 * m && Math.Abs(A * C + B * D) <= 1e-6 * m * m;
            }
        }

        /// <summary>Làm inner trước, rồi this.</summary>
        public Affine2 After(Affine2 inner) => new Affine2(
            A * inner.A + C * inner.B, B * inner.A + D * inner.B, A * inner.C + C * inner.D, B * inner.C + D * inner.D,
            A * inner.Tx + C * inner.Ty + Tx, B * inner.Tx + D * inner.Ty + Ty);
    }

    /// <summary>Nội dung một block hoặc bản vẽ nền (xref), đọc một lần; mỗi lần chèn được suy ra bằng <see cref="NestedShapes"/>.</summary>
    public sealed class BlockContent
    {
        public string Name = "";
        /// <summary>Tên file nền; null = block thường.</summary>
        public string XrefFile;
        /// <summary>Lý do không đọc được (nền chưa nạp…).</summary>
        public string Problem;
        /// <summary>Đối tượng có nhưng chưa đọc (quá giới hạn).</summary>
        public int Unread;
        public readonly List<BlockItem> Items = new List<BlockItem>();
    }

    /// <summary>Một đối tượng; Content khác null = đối tượng là một lần chèn block.</summary>
    public sealed class BlockItem
    {
        public VShape Shape;
        public BlockContent Content;
        public Affine2 Matrix = Affine2.Identity;
    }

    /// <summary>
    /// FB-15 đợt 3: đối tượng nằm trong block lồng nhau và bản vẽ nền, đổi về tọa độ bản vẽ đang mở. Thuần dữ liệu (phần AutoCAD chỉ đọc nội
    /// dung từng block một lần).
    /// </summary>
    public static class NestedShapes
    {
        public const int MaxDepth = 8;

        public sealed class Result
        {
            public readonly List<VShape> Shapes = new List<VShape>();
            /// <summary>Tổng số đối tượng nếu đọc hết (gồm phần đã bỏ vì quá giới hạn).</summary>
            public long Total;
            public readonly List<string> Notes = new List<string>();
        }

        /// <summary>"2F&gt;1A" → "2F": đối tượng nằm trực tiếp trong bản vẽ chứa nó.</summary>
        public static string Top(string handle)
        {
            int i = (handle ?? "").IndexOf('>');
            return i < 0 ? handle : handle.Substring(0, i);
        }

        private sealed class Work { public BlockItem Item; public VShape Placed; public Affine2 Matrix; public int Depth; }

        /// <summary>
        /// Đối tượng trực tiếp trước, rồi block theo từng cấp, bản vẽ nền sau cùng: chạm giới hạn thì phần bị bỏ là phần ít quan trọng nhất.
        /// </summary>
        public static Result Expand(IEnumerable<BlockItem> items, int max)
        {
            var res = new Result();
            var blocks = new Queue<Work>();
            var xrefs = new Queue<Work>();
            var counts = new Dictionary<BlockContent, long>();
            void Next(BlockItem item, VShape placed, Affine2 m, int depth)
            {
                if (item.Content == null) return;
                (item.Content.XrefFile != null || placed.ReadOnly ? xrefs : blocks).Enqueue(new Work { Item = item, Placed = placed, Matrix = m, Depth = depth });
            }
            foreach (var i in items)
            {
                res.Total += 1 + (i.Content == null ? 0 : Count(i.Content, counts, 0));
                if (res.Shapes.Count >= max) continue;
                i.Shape.XrefInsert = i.Content?.XrefFile != null;
                res.Shapes.Add(i.Shape);
                Next(i, i.Shape, i.Matrix, 0);
            }
            while (blocks.Count + xrefs.Count > 0)
            {
                var w = blocks.Count > 0 ? blocks.Dequeue() : xrefs.Dequeue();
                var c = w.Item.Content;
                if (c.Problem != null) { Note(res, $"{(c.XrefFile != null ? "Nền " + c.XrefFile : "Block " + c.Name)}: {c.Problem}, chưa kiểm phần bên trong."); continue; }
                if (w.Depth >= MaxDepth) { Note(res, $"Block lồng quá {MaxDepth} cấp: phần sâu hơn chưa kiểm."); continue; }
                if (res.Shapes.Count >= max) continue;
                foreach (var i in c.Items)
                {
                    if (res.Shapes.Count >= max) break;
                    var s = Place(i.Shape, w.Matrix, w.Placed, c);
                    s.XrefInsert = i.Content?.XrefFile != null;
                    res.Shapes.Add(s);
                    Next(i, s, i.Content == null ? w.Matrix : w.Matrix.After(i.Matrix), w.Depth + 1);
                }
            }
            return res;
        }

        private static void Note(Result r, string note) { if (r.Notes.Count < 10 && !r.Notes.Contains(note)) r.Notes.Add(note); }

        private static long Count(BlockContent c, Dictionary<BlockContent, long> known, int depth)
        {
            if (known.TryGetValue(c, out var n)) return n;
            if (depth >= MaxDepth) return 0;
            n = c.Unread;
            foreach (var i in c.Items) n += 1 + (i.Content == null ? 0 : Count(i.Content, known, depth + 1));
            return known[c] = n;
        }

        /// <summary>"KT-T1|A-WALL" → "A-WALL": layer / block của nền khớp cùng tên với bản vẽ đang mở.</summary>
        private static string Plain(string name) { int i = (name ?? "").LastIndexOf('|'); return i < 0 ? name : name.Substring(i + 1); }

        private static VShape Place(VShape s, Affine2 m, VShape parent, BlockContent c)
        {
            string layer = Plain(s.Layer), file = c.XrefFile ?? parent.InXref;
            var t = new VShape
            {
                Handle = parent.Handle + ">" + s.Handle, Type = s.Type, Block = Plain(s.Block), Text = s.Text, Content = s.Content, Closed = s.Closed,
                Layer = layer == "0" ? parent.Layer : layer,   // layer 0 trong block theo layer của chỗ chèn
                Parent = parent, Layout = parent.Layout, PaperMm = parent.PaperMm, InXref = file, ReadOnly = file != null,
                Place = c.XrefFile != null ? "trong nền " + file : "trong block " + Plain(c.Name) + (file != null ? " của nền " + file : ""),
                Center = m.Apply(s.Center), Insert = m.Apply(s.Insert), TextHeight = s.TextHeight * m.Scale, Radius = s.Radius * m.Scale,
                Box = s.Box?.Select(m.Apply).ToList(), Pts = s.Pts.Select(m.Apply).ToList(), StartAngle = s.StartAngle, EndAngle = s.EndAngle,
            };
            if (s.Bulges != null)
            {
                bool curved = s.Bulges.Any(b => Math.Abs(b) > 1e-9);
                if (m.Uniform || !curved) t.Bulges = m.Det < 0 ? s.Bulges.Select(b => -b).ToList() : s.Bulges.ToList();
                else { t.Pts = RuleCheck.Flatten(s).Select(m.Apply).ToList(); t.Bulges = null; }   // cung bị kéo dẹt: chia thành đoạn thẳng
            }
            if ((s.Type == "CIRCLE" || s.Type == "ARC") && !m.Uniform) { t.Type = "OTHER"; t.Radius = 0; }
            var box = s.Type == "LINE" || (s.Type == "POLY" && (t.Bulges == null || t.Bulges.All(b => Math.Abs(b) <= 1e-9))) ? t.Pts
                : s.Type == "CIRCLE" && t.Type == "CIRCLE" ? new List<double[]> { new[] { t.Center[0] - t.Radius, t.Center[1] - t.Radius }, new[] { t.Center[0] + t.Radius, t.Center[1] + t.Radius } }
                : s.Min != null && s.Max != null ? new List<double[]> { m.Apply(s.Min), m.Apply(s.Max), m.Apply(new[] { s.Min[0], s.Max[1] }), m.Apply(new[] { s.Max[0], s.Min[1] }) } : null;
            if (box != null && box.Count > 0)
            {
                t.Min = new[] { box.Min(p => p[0]), box.Min(p => p[1]) };
                t.Max = new[] { box.Max(p => p[0]), box.Max(p => p[1]) };
            }
            return t;
        }
    }
}
