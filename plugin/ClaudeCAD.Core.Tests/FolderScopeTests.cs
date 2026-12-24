using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    [Collection("FolderGate")]
    public class FolderScopeTests : IDisposable
    {
        private static readonly string[] Files = { "a.txt", "KetCau/dam.xlsx", "KetCau/cot.pdf", "KienTruc/mb.docx", "KienTruc/chi-tiet/cua.png" };

        [Fact]
        public void EmptyScopeAllowsEverything()
        {
            Assert.True(FolderScope.Allows(null, "x/y.txt"));
            Assert.True(FolderScope.Allows(new List<string>(), "x/y.txt"));
        }

        [Fact]
        public void FolderAndFileItems()
        {
            var s = new List<string> { "KetCau", "KienTruc/mb.docx" };
            Assert.True(FolderScope.Allows(s, "KetCau/dam.xlsx"));
            Assert.True(FolderScope.Allows(s, "KetCau\\cot.pdf"));
            Assert.True(FolderScope.Allows(s, "KienTruc/mb.docx"));
            Assert.False(FolderScope.Allows(s, "KienTruc/chi-tiet/cua.png"));
            Assert.False(FolderScope.Allows(s, "a.txt"));
            Assert.False(FolderScope.Allows(s, "KetCauCu/x.txt"));   // tiền tố giống tên nhưng không phải thư mục con
        }

        [Fact]
        public void CleanDropsBadAndNested()
        {
            var c = FolderScope.Clean(new[] { "KetCau/", "KetCau/dam.xlsx", "../x", "C:/Windows", "", "\\KienTruc\\mb.docx", "KetCau" });
            Assert.Equal(new[] { "KetCau", "KienTruc/mb.docx" }, c.ToArray());
        }

        [Fact]
        public void CompactTurnsFullFoldersIntoFolderItems()
        {
            Assert.Empty(FolderScope.Compact(Files, Files));                       // tick hết = cả thư mục
            Assert.Empty(FolderScope.Compact(new string[0], Files));
            Assert.Equal(new[] { "KetCau" }, FolderScope.Compact(new[] { "KetCau/dam.xlsx", "KetCau/cot.pdf" }, Files).ToArray());
            var mixed = FolderScope.Compact(new[] { "a.txt", "KienTruc/chi-tiet/cua.png", "KetCau/cot.pdf" }, Files);
            Assert.Equal(new[] { "a.txt", "KetCau/cot.pdf", "KienTruc/chi-tiet" }, mixed.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray());
            Assert.Equal(3, FolderScope.Count(mixed, Files));
        }

        // ------------------------------------------------------------ tool áp phạm vi

        private readonly string _root;
        private List<string> _scope = new List<string>();

        public FolderScopeTests()
        {
            _root = FolderReaderTests.TestRoot("ccad-scope-");
            foreach (var f in Files.Where(f => !f.EndsWith(".png") && !f.EndsWith(".xlsx") && !f.EndsWith(".pdf") && !f.EndsWith(".docx")).Concat(new[] { "KetCau/ghi-chu.txt", "KienTruc/ghi-chu.txt" }))
            {
                var p = Path.Combine(_root, f.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                File.WriteAllText(p, "cọc D800 trong " + f);
            }
        }

        public void Dispose()
        {
            FolderGate.Set(false);
            try { Directory.Delete(_root, true); } catch (IOException) { }
        }

        private static Params P(string tool, params (string, object)[] kv)
        {
            var d = new Dictionary<string, object>();
            foreach (var (k, v) in kv) d[k] = v;
            return new Params(tool, d);
        }

        [Fact]
        public void ToolsOnlySeeTheChosenScope()
        {
            FolderGate.Set(true);
            var t = new FolderTools(() => _root, null, () => _scope);
            Assert.Equal(3, t.Run("folder_list", P("folder_list"))["count"]);      // chưa chọn = cả thư mục

            _scope = new List<string> { "KetCau" };
            var l = t.Run("folder_list", P("folder_list"));
            Assert.Equal(1, l["count"]);
            Assert.Contains("1/3", (string)l["scope_note"]);
            Assert.Contains("KetCau/ghi-chu.txt", (string)t.Run("folder_read", P("folder_read", ("path", "KetCau/ghi-chu.txt")))["text"]);
            var ex = Assert.Throws<ToolException>(() => t.Run("folder_read", P("folder_read", ("path", "a.txt"))));
            Assert.Equal("OUT_OF_SCOPE", ex.Code);
            Assert.Contains("KetCau", ex.Message);
            var hits = (List<object>)t.Run("folder_search", P("folder_search", ("query", "cọc")))["hits"];
            Assert.Single(hits);
        }

        [Fact]
        public void TranscriptKeepsTheScope()
        {
            var t = new ChatTranscript { DrawingKey = "k", WorkFolder = _root, WorkScope = new List<string> { "KetCau", "a.txt" } };
            Assert.Equal(new[] { "KetCau", "a.txt" }, ChatTranscript.FromJson(t.ToJson()).WorkScope.ToArray());
            Assert.Null(ChatTranscript.FromJson(new ChatTranscript { DrawingKey = "k" }.ToJson()).WorkScope);
        }
    }
}
