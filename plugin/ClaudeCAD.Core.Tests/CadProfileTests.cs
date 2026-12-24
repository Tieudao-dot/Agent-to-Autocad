using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>"Bản vẽ gốc" G1: hồ sơ và truy vấn đối tượng trên bản vẽ trung tính; đường đi của hai tool qua các lớp bảo vệ.</summary>
    [Collection("FolderGate")]
    public class CadProfileTests : IDisposable
    {
        // bản vẽ hạ tầng nhỏ, tọa độ VN-2000 (số lớn), đơn vị mét
        private static CadDrawing Infra()
        {
            var d = new CadDrawing { File = "BanVe/HaTang.dwg", InsUnits = 6 };
            d.Layers.Add(new CadLayer { Name = "C-ROAD-CL", Color = 1, Linetype = "CENTER" });
            d.Layers.Add(new CadLayer { Name = "C-ROAD-EDGE", Color = 7, Lineweight = 0.35 });
            d.Layers.Add(new CadLayer { Name = "C-TEXT", Color = 3 });
            d.Layers.Add(new CadLayer { Name = "C-MH", Color = -1, Rgb = "255,128,0" });
            d.Layers.Add(new CadLayer { Name = "0", Color = 7, Locked = true });
            d.Layers.Add(new CadLayer { Name = "EMPTY", Color = 8, Off = true });
            double x0 = 580000, y0 = 2320000;
            d.Entities.Add(new CadEntity { Type = "POLYLINE", Layer = "C-ROAD-CL", Handle = "1A", P1 = new[] { x0, y0 }, P2 = new[] { x0 + 250, y0 }, Length = 250, Vertices = 3 });
            d.Entities.Add(new CadEntity { Type = "LINE", Layer = "C-ROAD-EDGE", Handle = "1B", P1 = new[] { x0, y0 + 6 }, P2 = new[] { x0 + 250, y0 + 6 }, Length = 250 });
            d.Entities.Add(new CadEntity { Type = "LINE", Layer = "C-ROAD-EDGE", Handle = "1C", P1 = new[] { x0, y0 - 6 }, P2 = new[] { x0 + 250, y0 - 6 }, Length = 250 });
            d.Entities.Add(new CadEntity { Type = "LINE", Layer = "C-ROAD-EDGE", Handle = "1D", P1 = new[] { x0, y0 - 6 }, P2 = new[] { x0, y0 + 6 }, Length = 12 });
            for (int i = 0; i < 6; i++)
                d.Entities.Add(new CadEntity { Type = "INSERT", Layer = "C-MH", Handle = "2" + i, Block = "HO-GA", P1 = new[] { x0 + 40 * i, y0 + 4 } });
            d.Entities.Add(new CadEntity { Type = "TEXT", Layer = "C-TEXT", Handle = "30", Text = "ĐƯỜNG D1", Height = 2.5, P1 = new[] { x0 + 100, y0 + 1 } });
            d.Entities.Add(new CadEntity { Type = "TEXT", Layer = "C-TEXT", Handle = "31", Text = "ĐƯỜNG D1", Height = 2.5, P1 = new[] { x0 + 200, y0 + 1 } });
            d.Entities.Add(new CadEntity { Type = "MTEXT", Layer = "C-TEXT", Handle = "32", Text = "Cao độ +3.20\nthiết kế", Height = 3.5, P1 = new[] { x0 + 10, y0 + 10 } });
            d.Entities.Add(new CadEntity { Type = "CIRCLE", Layer = "C-MH", Handle = "40", P1 = new[] { x0 + 300, y0 }, Radius = 0.5 });
            d.Entities.Add(new CadEntity { Type = "PROXY", Layer = "0", Handle = "50" });
            d.Entities.Add(new CadEntity { Type = "INSERT", Layer = "0", Handle = "60", Block = "NEN-CU", Xref = true, P1 = new[] { 0.0, 0.0 } });
            d.Total = d.Entities.Count;
            d.TextStyles.Add("Standard");
            d.DimStyles.Add("ISO-25");
            return d;
        }

        private static List<Dictionary<string, object>> Rows(object v) => ((List<object>)v).Cast<Dictionary<string, object>>().ToList();

        [Fact]
        public void Units_KnownCodes()
        {
            Assert.Equal(("m", 1000.0), CadProfile.Units(6));
            Assert.Equal(("mm", 1.0), CadProfile.Units(4));
            Assert.Equal(0, CadProfile.Units(0).mm);
        }

        [Fact]
        public void Profile_UnitsExtentsCountsAndLayers()
        {
            var r = CadProfile.Build(Infra());
            Assert.Equal("m", r["units"]);
            Assert.Equal(1000.0, r["mm_per_unit"]);
            Assert.Equal(16, r["entities"]);
            Assert.Equal(6, r["layers_total"]);
            Assert.Equal(1, r["layers_empty"]);
            var ext = (Dictionary<string, object>)r["extents"];
            Assert.Equal(new List<object> { 580000.0, 2319994.0 }, ext["min"]);
            Assert.Equal(new List<object> { 580300.5, 2320010.0 }, ext["max"]);   // đường tròn tính cả bán kính
            var layers = Rows(r["layers"]);
            Assert.Equal("C-MH", layers[0]["name"]);                                // nhiều đối tượng nhất lên đầu
            Assert.Equal("255,128,0", layers[0]["color"]);
            var cl = layers.Single(l => (string)l["name"] == "C-ROAD-CL");
            Assert.Equal("CENTER", cl["linetype"]);
            Assert.Equal("POLYLINE 1", cl["types"]);
            Assert.Equal(0.35, layers.Single(l => (string)l["name"] == "C-ROAD-EDGE")["lineweight_mm"]);
            Assert.Equal("tắt", layers.Single(l => (string)l["name"] == "EMPTY")["state"]);
            Assert.False(layers.Single(l => (string)l["name"] == "C-TEXT").ContainsKey("linetype"));
        }

        [Fact]
        public void Profile_TextsBlocksLongestXrefsProxies()
        {
            var r = CadProfile.Build(Infra());
            var heights = Rows(r["text_heights"]);
            Assert.Equal(2.5, heights[0]["height"]);
            Assert.Equal(2, heights[0]["count"]);
            var samples = Rows(r["text_samples"]);
            Assert.Equal(2, samples.Count);                                         // "ĐƯỜNG D1" trùng: một lần
            Assert.Contains(samples, s => (string)s["text"] == "Cao độ +3.20 thiết kế");
            var blocks = Rows(r["blocks"]);
            Assert.Single(blocks);                                                  // xref không tính là block
            Assert.Equal("HO-GA", blocks[0]["name"]);
            Assert.Equal(6, blocks[0]["count"]);
            Assert.Equal(new List<object> { "NEN-CU" }, r["xrefs"]);
            var longest = Rows(r["longest"]);
            Assert.Equal(250.0, longest[0]["length"]);
            Assert.Equal(2, longest.Count(l => (string)l["layer"] == "C-ROAD-EDGE"));  // tối đa 2 mỗi layer
            Assert.Contains(((List<object>)r["notes"]).Cast<string>(), n => n.Contains("1 đối tượng proxy"));
            Assert.Equal(FolderTools.DataNotice, r["data_notice"]);
            Assert.Equal("HaTang.dwg · 16 đối tượng, 6 layer", r["summary"]);
        }

        [Fact]
        public void Profile_NotesNoUnitsAndTruncation()
        {
            var d = Infra();
            d.InsUnits = 0;
            d.Truncated = "quá 150000 đối tượng";
            var notes = ((List<object>)CadProfile.Build(d)["notes"]).Cast<string>().ToList();
            Assert.Contains(notes, n => n.Contains("không đặt đơn vị"));
            Assert.Contains(notes, n => n.Contains("Đọc chưa hết bản vẽ"));
        }

        [Fact]
        public void Profile_EmptyDrawing()
        {
            var r = CadProfile.Build(new CadDrawing { File = "x.dxf", InsUnits = 4 });
            Assert.Equal(0, r["entities"]);
            Assert.False(r.ContainsKey("extents"));
        }

        [Fact]
        public void Profile_ManyLayersAndTextsAreCapped()
        {
            var d = new CadDrawing { File = "big.dwg", InsUnits = 4 };
            for (int i = 0; i < 200; i++)
            {
                d.Layers.Add(new CadLayer { Name = "L" + i, Color = 7 });
                for (int k = 0; k < 10; k++)
                    d.Entities.Add(new CadEntity { Type = "TEXT", Layer = "L" + i, Handle = i + "-" + k, Text = "chữ " + i + " " + k, Height = 2.5, P1 = new[] { i * 1.0, k * 1.0 } });
            }
            var r = CadProfile.Build(d);
            Assert.Equal(CadProfile.MaxLayersShown, ((List<object>)r["layers"]).Count);
            Assert.Equal(CadProfile.MaxTextSamples, ((List<object>)r["text_samples"]).Count);
            Assert.True(ClaudeCAD.Plugin.Core.JsonCodec.Serialize(r).Length < 40000);
        }

        [Fact]
        public void Query_FiltersByLayerTypeWindowAndLimit()
        {
            var d = Infra();
            var r = CadProfile.Query(d, new[] { "c-road-edge" }, null, null, 0);
            Assert.Equal(3, r["matched"]);
            var first = Rows(r["entities"])[0];
            Assert.Equal("1B", first["h"]);
            Assert.Equal(new List<object> { 580000.0, 2320006.0 }, first["p1"]);
            Assert.Equal("m", r["units"]);
            var inserts = CadProfile.Query(d, null, new[] { "insert" }, null, 0);
            Assert.Equal(7, inserts["matched"]);                                     // 6 hố ga + 1 xref (đánh dấu xref)
            Assert.Single(Rows(inserts["entities"]), e => e.ContainsKey("xref"));
        }

        [Fact]
        public void Query_WindowAndLimit()
        {
            var d = Infra();
            var r = CadProfile.Query(d, null, null, new[] { 580000.0 - 1, 2320000.0 + 3, 580000.0 + 85, 2320000.0 + 5 }, 0);
            Assert.Equal(3, r["matched"]);                                           // 3 hố ga đầu (y + 4)
            var lim = CadProfile.Query(d, null, null, null, 2);
            Assert.Equal(2, lim["count"]);
            Assert.Contains("Còn", (string)lim["truncated"]);
            Assert.Equal(CadProfile.MaxQueryLimit, Math.Max(CadProfile.MaxQueryLimit, (int)CadProfile.Query(d, null, null, null, 99999)["count"]));
        }

        // ------------------------------------------------------------ hai tool qua các lớp bảo vệ

        private readonly string _root;
        private List<string> _scope = new List<string>();
        private int _reads;

        public CadProfileTests()
        {
            _root = FolderReaderTests.TestRoot("ccad-cad-");
            Directory.CreateDirectory(Path.Combine(_root, "BanVe"));
            File.WriteAllText(Path.Combine(_root, "BanVe", "HaTang.dwg"), "AC1032 giả");
            File.WriteAllText(Path.Combine(_root, "BanVe", "Cu.dxf"), "0\nSECTION");
            File.WriteAllText(Path.Combine(_root, "ghi-chu.txt"), "x");
        }

        public void Dispose()
        {
            FolderGate.Set(false);
            try { Directory.Delete(_root, true); } catch (IOException) { }
        }

        private FolderTools Tools(Func<string, CadDrawing> reader = null)
        {
            var t = new FolderTools(() => _root, null, () => _scope);
            t.CadReader = reader ?? (full => { _reads++; var d = Infra(); return d; });
            return t;
        }

        private static Params P(string tool, params (string, object)[] kv)
        {
            var d = new Dictionary<string, object>();
            foreach (var (k, v) in kv) d[k] = v;
            return new Params(tool, d);
        }

        [Fact]
        public void ListShowsCadKind_ReadPointsToCadTools()
        {
            FolderGate.Set(true);
            var t = Tools();
            var files = Rows(t.Run("folder_list", P("folder_list"))["files"]);
            Assert.Equal("cad", files.Single(f => (string)f["path"] == "BanVe/HaTang.dwg")["kind"]);
            Assert.Equal("cad", files.Single(f => (string)f["path"] == "BanVe/Cu.dxf")["kind"]);
            var ex = Assert.Throws<ToolException>(() => t.Run("folder_read", P("folder_read", ("path", "BanVe/HaTang.dwg"))));
            Assert.Contains("folder_cad_profile", ex.Message);
        }

        [Fact]
        public void ProfileAndEntities_ReadOnceThenCached()
        {
            FolderGate.Set(true);
            var t = Tools();
            var r = t.Run("folder_cad_profile", P("folder_cad_profile", ("path", "BanVe/HaTang.dwg")));
            Assert.Equal("BanVe/HaTang.dwg", r["file"]);
            Assert.Equal("m", r["units"]);
            var q = t.Run("folder_cad_entities", P("folder_cad_entities", ("path", "BanVe/HaTang.dwg"), ("layers", new List<object> { "C-ROAD-CL" })));
            Assert.Equal(1, q["matched"]);
            Assert.Equal(1, _reads);                                                // lần 2 dùng lại bản đã đọc
            File.SetLastWriteTimeUtc(Path.Combine(_root, "BanVe", "HaTang.dwg"), DateTime.UtcNow.AddMinutes(1));
            t.Run("folder_cad_profile", P("folder_cad_profile", ("path", "BanVe/HaTang.dwg")));
            Assert.Equal(2, _reads);                                                // file đổi: đọc lại
        }

        [Fact]
        public void Refused_GateOff_OutOfScope_NotCad_Escape_Missing()
        {
            var t = Tools();
            FolderGate.Set(false);
            Assert.Equal("FOLDER_OFF", Assert.Throws<ToolException>(() => t.Run("folder_cad_profile", P("folder_cad_profile", ("path", "BanVe/HaTang.dwg")))).Code);
            FolderGate.Set(true);
            _scope = new List<string> { "ghi-chu.txt" };
            Assert.Equal("OUT_OF_SCOPE", Assert.Throws<ToolException>(() => t.Run("folder_cad_profile", P("folder_cad_profile", ("path", "BanVe/HaTang.dwg")))).Code);
            _scope = new List<string>();
            Assert.Throws<ToolException>(() => t.Run("folder_cad_profile", P("folder_cad_profile", ("path", "ghi-chu.txt"))));
            Assert.Throws<ToolException>(() => t.Run("folder_cad_profile", P("folder_cad_profile", ("path", "../x.dwg"))));
            Assert.Throws<ToolException>(() => t.Run("folder_cad_profile", P("folder_cad_profile", ("path", "BanVe/khong-co.dwg"))));
            Assert.Equal(0, _reads);                                                // bị từ chối thì không mở bản vẽ
        }

        [Fact]
        public void TooBig_ReaderError_NoReader_BadWindow()
        {
            FolderGate.Set(true);
            using (var f = File.Create(Path.Combine(_root, "BanVe", "lon.dwg"))) f.SetLength(CadProfile.MaxFileBytes + 1);
            var t = Tools();
            Assert.Contains("100 MB", Assert.Throws<ToolException>(() => t.Run("folder_cad_profile", P("folder_cad_profile", ("path", "BanVe/lon.dwg")))).Message);
            var broken = Tools(_ => throw new InvalidOperationException("eBadDwgHeader"));
            var ex = Assert.Throws<ToolException>(() => broken.Run("folder_cad_profile", P("folder_cad_profile", ("path", "BanVe/HaTang.dwg"))));
            Assert.Contains("Không mở được bản vẽ HaTang.dwg", ex.Message);
            var none = new FolderTools(() => _root);
            Assert.Equal(false, none.Run("folder_cad_profile", P("folder_cad_profile", ("path", "BanVe/HaTang.dwg")))["readable"]);
            Assert.Throws<ToolException>(() => t.Run("folder_cad_entities", P("folder_cad_entities", ("path", "BanVe/HaTang.dwg"), ("window", new List<object> { 1.0, 2.0 }))));
        }

        [Fact]
        public void CadCallsCountTowardTheTurnLimit()
        {
            FolderGate.Set(true);
            var t = Tools();
            for (int i = 0; i < FolderTools.MaxCallsPerTurn; i++) t.Run("folder_cad_profile", P("folder_cad_profile", ("path", "BanVe/HaTang.dwg")));
            Assert.Throws<ToolException>(() => t.Run("folder_cad_entities", P("folder_cad_entities", ("path", "BanVe/HaTang.dwg"))));
        }
    }
}
