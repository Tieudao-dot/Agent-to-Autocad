using System.IO;
using System.IO.Compression;
using System.Text;
using ClaudeCAD.Plugin.Core;
using Xunit;

namespace ClaudeCAD.Core.Tests
{
    public class SnapshotVersionTests
    {
        private static byte[] Zip(string json)
        {
            var ms = new MemoryStream();
            using (var gz = new GZipStream(ms, CompressionMode.Compress, true)) gz.Write(Encoding.UTF8.GetBytes(json));
            return ms.ToArray();
        }

        private static DrawingSnapshot Now()
        {
            var s = new DrawingSnapshot { Full = true };
            s.Entries["A1"] = new SnapshotEntry { Type = "Line", Layer = "W", Sig = "new" };
            s.LayerCounts["W"] = 1;
            return s;
        }

        [Fact]
        public void A_snapshot_of_the_previous_version_reports_no_edited_objects()
        {
            var old = DrawingSnapshot.FromBytes(Zip("{\"version\":1,\"full\":true,\"layers\":{\"W\":1},\"entries\":[[\"A1\",\"Line\",\"W\",\"old\"]]}"));
            Assert.True(SnapshotDiff.Compare(old, Now()).IsEmpty);
        }

        [Fact]
        public void The_previous_version_still_shows_layer_counts()
        {
            var old = DrawingSnapshot.FromBytes(Zip("{\"version\":1,\"layers\":{\"W\":3},\"entries\":[]}"));
            Assert.Single(SnapshotDiff.Compare(old, Now()).LayerCountChanges);
        }

        [Fact]
        public void The_current_version_is_compared_object_by_object_and_summed_up_by_type()
        {
            var before = DrawingSnapshot.FromBytes(Now().ToBytes());
            var now = Now();
            now.Entries["A1"].Sig = "newer";
            var diff = SnapshotDiff.Compare(before, now);
            Assert.Single(diff.Items);
            Assert.Equal("modified Line 1", diff.Breakdown(before, now));
        }
    }
}
