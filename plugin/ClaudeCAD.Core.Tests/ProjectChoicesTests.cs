using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    public class ProjectChoicesTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "ccad-choices-" + Guid.NewGuid().ToString("N"));
        public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }
        private static KeyValuePair<string, string>[] One(string k, string v) => new[] { new KeyValuePair<string, string>(k, v) };

        [Fact]
        public void SharedByTheProject_NothingLostWhenTwoFilesChoose()
        {
            Assert.Empty(ProjectChoices.Load(_dir));
            Parallel.For(0, 10, i => ProjectChoices.Add(_dir, One("k" + i, "bo" + i)));
            Assert.Equal(10, ProjectChoices.Load(_dir).Count);
            ProjectChoices.Add(_dir, One("k1", "khac"));
            Assert.Equal("khac", ProjectChoices.Load(_dir)["k1"]);
            ProjectChoices.Clear(_dir);
            Assert.Empty(ProjectChoices.Load(_dir));
        }

        [Fact]
        public void TheProjectWinsOverAnOldChatChoice()
        {
            var m = ProjectChoices.Merge(new Dictionary<string, string> { ["a"] = "cu", ["b"] = "chat" }, new Dictionary<string, string> { ["a"] = "moi" });
            Assert.Equal(("moi", "chat"), (m["a"], m["b"]));
        }
    }
}
