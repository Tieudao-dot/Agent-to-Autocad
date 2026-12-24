using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    /// <summary>FB-24: đang Tự động làm thì in / lưu chỉ chạy khi người dùng đã yêu cầu.</summary>
    public class OutputGateTests
    {
        private static string Ask(string tool, string message, string agreed = "", string agreedTool = null, string path = null, string existing = null) =>
            OutputGate.Refusal(tool, path, "/du an/nha.dwg", p => p == existing, message, agreed, agreedTool);

        [Fact]
        public void NotRequested_IsAsked_RequestedInMessagePlanOrCard_Runs()
        {
            foreach (var tool in OutputGate.Tools) Assert.NotNull(Ask(tool, "vẽ mặt bằng tầng 1"));
            Assert.Null(Ask("plot_pdf", "vẽ xong thì xuất PDF"));
            Assert.Null(Ask("save_drawing", "vẽ xong thì lưu bản vẽ"));
            Assert.Null(Ask("plot_pdf", "Làm theo kế hoạch.", "Vẽ nhà\nVẽ tường\nXuất PDF trang A1"));
            Assert.Null(Ask("save_drawing", "Làm theo kế hoạch.", "Vẽ nhà\nVẽ tường\nLưu bản vẽ"));
            Assert.NotNull(Ask("save_drawing", "Làm theo kế hoạch.", "Vẽ nhà\nVẽ tường"));
            Assert.Null(Ask("save_drawing", "Đồng ý", "Save it?", "save_drawing"));
            Assert.NotNull(Ask("save_drawing", "Đồng ý", "Tạo PDF?", "plot_pdf"));                 // đồng ý in không phải là đồng ý lưu
            Assert.NotNull(Ask("plot_pdf", "Đồng ý", "Xóa 57 đối tượng?"));
            Assert.Null(Ask("draw_line", "vẽ"));
        }

        [Fact]
        public void PrintAgainToTheUsualPlace_IsNotAnOverwrite_KeepAnywayRuns()
        {
            Assert.True(OutputGate.IsDefaultPdf("/du an/nha-A1.pdf", "/du an/nha.dwg", "A1"));
            Assert.False(OutputGate.IsDefaultPdf("/du an/nha-A1.pdf", "/du an/nha.dwg", null));
            Assert.False(OutputGate.IsDefaultPdf("/du an/khac.pdf", "/du an/nha.dwg", "A1"));
            Assert.False(OutputGate.IsDefaultPdf("Drawing1-A1.pdf", "Drawing1.dwg", "A1"));       // bản vẽ chưa lưu
            Assert.Null(Ask("plot_pdf", "Đồng ý", "Xuất PDF, ghi đè a1.pdf?", "plot_pdf", "/du an/a1.pdf", "/du an/a1.pdf"));
            Assert.Null(Ask("save_drawing", "Vẫn lưu bản vẽ, giữ nguyên các vi phạm quy tắc."));   // nút "Vẫn lưu" (FB-15)
            Assert.Null(Ask("save_drawing", "Lưu ở đâu, tên gì? → D:\\du an\\A-101.dwg", path: "D:\\du an\\A-101.dwg"));   // bản vẽ chưa lưu lần nào
        }

        [Fact]
        public void Card_SaysWhatTheYesAllows()
        {
            Assert.Equal("Lưu bản vẽ?", OutputGate.CardText("Lưu bản vẽ?", "save_drawing"));
            Assert.Equal("Xóa 3 đường? (CAD sẽ lưu bản vẽ)", OutputGate.CardText("Xóa 3 đường?", "save_drawing"));
            Assert.Equal("Tiếp nhé? (CAD sẽ in / xuất PDF)", OutputGate.CardText("Tiếp nhé?", "plot_pdf"));
        }

        [Fact]
        public void AnotherFile_MustBeNamed_OverwriteMustBeAgreed()
        {
            Assert.Null(Ask("save_drawing", "lưu bản vẽ", path: "/du an/nha.dwg", existing: "/du an/nha.dwg"));   // chính bản vẽ đang mở
            Assert.NotNull(Ask("save_drawing", "lưu bản vẽ", path: "/du an/khac.dwg"));
            Assert.Null(Ask("save_drawing", "lưu thành nha-B.dwg", path: "/du an/nha-B.dwg"));
            Assert.NotNull(Ask("save_drawing", "lưu thành nha-B.dwg", path: "/du an/nha.dwg.dwg"));
            Assert.NotNull(Ask("save_drawing", "lưu thành nha-B.dwg", path: "/du an/nha-B.dwg", existing: "/du an/nha-B.dwg"));
            Assert.Null(Ask("save_drawing", "Đồng ý", "Lưu ghi đè nha-B.dwg?", "save_drawing", "/du an/nha-B.dwg", "/du an/nha-B.dwg"));
            Assert.Null(Ask("plot_pdf", "xuất pdf", path: "/du an/a1.pdf"));
            Assert.NotNull(Ask("plot_pdf", "xuất pdf", path: "/du an/a1.pdf", existing: "/du an/a1.pdf"));
            Assert.NotNull(OutputGate.Refusal("plot_pdf", "/x.pdf", null, p => throw new IOException(), "xuất pdf", "", null));
        }

        [Theory]
        [InlineData("lưu lại giúp tớ")]
        [InlineData("Vẽ tường rồi lưu file")]
        [InlineData("save bản vẽ")]
        [InlineData("Lưu bản vẽ không? → Có")]
        [InlineData("lưu thành A-101.dwg")]
        public void SaveAsked(string s) => Assert.True(SaveIntent.Asked(s));

        [Theory]
        [InlineData("lưu ý tường dày 200")]
        [InlineData("lưu thành skill")]
        [InlineData("lưu các bước này thành macro")]
        [InlineData("đừng lưu")]
        [InlineData("chưa cần lưu vội")]
        [InlineData("kiểm tra trước khi lưu")]
        [InlineData("mở bản lưu hôm qua")]
        [InlineData("bản vẽ đã lưu, vẽ tiếp tường")]
        [InlineData("Lưu bản vẽ không? → Chưa")]
        [InlineData("vẽ đường ống lưu lượng lớn")]
        [InlineData("")]
        [InlineData(null)]
        public void SaveNotAsked(string s) => Assert.False(SaveIntent.Asked(s));

        /// <summary>Công cụ mới gọi API ghi file / in mà quên đưa vào OutputGate thì test này đỏ.</summary>
        [Fact]
        public void EveryDrawingFileThatWritesOutside_IsKnown()
        {
            var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "ClaudeCAD.Plugin", "Drawing"))) dir = dir.Parent;
            Assert.NotNull(dir);
            var writes = new Regex(@"\.SaveAs\(|\.Save\(\)|\.DxfOut\(|CreatePublishEngine|File\.(Write|Create|Copy|Move|Open)\w*\(|new (FileStream|StreamWriter)\(");
            var found = Directory.GetFiles(Path.Combine(dir.FullName, "ClaudeCAD.Plugin", "Drawing"), "*.cs").Where(f => writes.IsMatch(File.ReadAllText(f))).Select(Path.GetFileName).OrderBy(x => x).ToArray();
            // DrawingHistory: bản sao phiên bản / biên bản của plugin, AI không gọi được. LayoutTools: plot_pdf. ViewTools: save_drawing. ShopTools: export_excel. SheetFileEditor: folder_edit. SheetPlotter: folder_plot.
            Assert.Equal(new[] { "DrawingHistory.cs", "LayoutTools.cs", "SheetFileEditor.cs", "SheetPlotter.cs", "ShopTools.cs", "ViewTools.cs" }, found);
        }
    }
}
