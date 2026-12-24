using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using ClaudeCAD.Plugin.Sidecar;
using Xunit;

namespace ClaudeCAD.Plugin.Sidecar
{
    /// <summary>Stands in for the plugin's DPAPI store (Windows only): these tests never read a saved key.</summary>
    internal static class ApiKeyStore
    {
        public static string Load() => null;
    }
}

namespace ClaudeCAD.Core.Tests
{
    /// <summary>
    /// The real SidecarManager with a real child process in place of the assistant. Stop() / Restart() used to block for
    /// good: they hold the manager's lock while Process waits for its own lock, which .NET holds while it raises Exited,
    /// and the Exited handler waited for the manager's lock. AutoCAD then froze on exit.
    /// It was a race (about 1 in 3 stops), so each test repeats the operation on several managers at once.
    /// </summary>
    public class SidecarManagerTests : IDisposable
    {
        private const int Managers = 8;
        private const int Rounds = 4;
        private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20); // a stop takes well under a second

        private readonly string _agentDir = Path.Combine(Path.GetTempPath(), "claudecad-sidecar-" + Guid.NewGuid().ToString("N"));
        private readonly string _oldAgentDir = Environment.GetEnvironmentVariable("CLAUDECAD_AGENT_DIR");
        private readonly string _oldNode = Environment.GetEnvironmentVariable("CLAUDECAD_NODE");

        /// <summary>The child is started as "node dist/index.js --pipe ...": node on Windows, sh elsewhere.</summary>
        private void Assistant(string node, string sh)
        {
            bool windows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
            Directory.CreateDirectory(Path.Combine(_agentDir, "dist"));
            File.WriteAllText(Path.Combine(_agentDir, "dist", "index.js"), windows ? node : sh);
            Environment.SetEnvironmentVariable("CLAUDECAD_AGENT_DIR", _agentDir);
            if (!windows) Environment.SetEnvironmentVariable("CLAUDECAD_NODE", "/bin/sh");
            Assert.True(PluginPaths.NodeExecutable != null, "Node.js (node.exe on PATH) is needed to run this test");
        }

        private void AssistantThatStaysUp() => Assistant("setInterval(() => {}, 1000);", "exec sleep 120\n");

        public void Dispose()
        {
            Environment.SetEnvironmentVariable("CLAUDECAD_AGENT_DIR", _oldAgentDir);
            Environment.SetEnvironmentVariable("CLAUDECAD_NODE", _oldNode);
            try { Directory.Delete(_agentDir, true); } catch { /* a child may still hold it */ }
        }

        /// <summary>Runs the body for every manager on its own thread; returns how many did not come back in time.</summary>
        private static int Blocked(IEnumerable<SidecarManager> managers, Action<SidecarManager> body)
        {
            var threads = managers.Select(m => new Thread(() => body(m)) { IsBackground = true }).ToList();
            threads.ForEach(t => t.Start());
            var until = DateTime.UtcNow + Limit;
            return threads.Count(t =>
            {
                var left = until - DateTime.UtcNow;
                return !t.Join(left > TimeSpan.Zero ? left : TimeSpan.Zero);
            });
        }

        [Fact]
        public void StoppingARunningAssistantNeverBlocks()
        {
            AssistantThatStaysUp();
            for (int round = 1; round <= Rounds; round++)
            {
                var managers = Enumerable.Range(0, Managers).Select(i => new SidecarManager("test")).ToList();
                foreach (var m in managers) m.EnsureStarted();
                Assert.All(managers, m => Assert.True(m.IsRunning));
                Thread.Sleep(100);

                Assert.Equal(0, Blocked(managers, m => m.Dispose())); // what the plugin calls when AutoCAD exits
                Assert.All(managers, m => Assert.Equal(SidecarState.Stopped, m.State));
                Assert.All(managers, m => Assert.False(m.IsRunning));
            }
        }

        [Fact]
        public void RestartingARunningAssistantNeverBlocks()
        {
            AssistantThatStaysUp();
            var managers = Enumerable.Range(0, Managers).Select(i => new SidecarManager("test")).ToList();
            foreach (var m in managers) m.EnsureStarted();
            for (int round = 1; round <= Rounds; round++)
            {
                Thread.Sleep(100);
                Assert.Equal(0, Blocked(managers, m => m.Restart()));
                // the late Exited event of the replaced process must not touch the new one
                Thread.Sleep(50);
                Assert.All(managers, m => Assert.Equal(SidecarState.Running, m.State));
                Assert.All(managers, m => Assert.True(m.IsRunning));
            }
            Assert.Equal(0, Blocked(managers, m => m.Dispose()));
        }

        [Fact]
        public void AnAssistantThatExitsByItselfIsStillStartedAgain()
        {
            Assistant("process.exit(3);", "exit 3\n");
            var seen = new List<SidecarState>();
            var m = new SidecarManager("test");
            m.StateChanged += (s, message) => { lock (seen) seen.Add(s); };
            m.EnsureStarted();
            bool again = SpinWait.SpinUntil(() => { lock (seen) return seen.Count(s => s == SidecarState.Running) >= 2; }, Limit);
            Assert.Equal(0, Blocked(new[] { m }, x => x.Dispose())); // with a time limit: a block must fail the test, not hang the run
            lock (seen)
            {
                Assert.True(again, "not started again: " + string.Join(" > ", seen));
                Assert.Contains(SidecarState.Restarting, seen);
            }
        }
    }
}
