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
            Assert.True(old.Outdated);   // DrawingHistory.LoadBaseline không dùng: dấu nhận dạng khác, lại có đối tượng của trang đã xóa
            Assert.False(DrawingSnapshot.FromBytes(Now().ToBytes()).Outdated);
        }

        [Fact]
        public void Objects_that_went_with_a_deleted_sheet_leave_the_snapshot()
        {
            // máy chủ dự án 24/12: biên bản 739 mục, bản vẽ 618 đối tượng, 121 mục của 8 trang in đã xóa
            var s = new DrawingSnapshot { Full = true };
            for (int i = 0; i < 739; i++) s.Entries[(0x1000 + i).ToString("X")] = new SnapshotEntry { Type = i < 618 ? "Line" : "DBText", Layer = "0", Sig = "s" + i };
            var alive = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < 618; i++) alive.Add((0x1000 + i).ToString("x"));
            var now = new DrawingSnapshot { Full = true };
            foreach (var h in alive) now.Entries[h] = s.Entries[h];
            Assert.Equal(121, SnapshotDiff.Compare(s, now).Items.Count);   // 0.9.18: 121 đối tượng "xóa tay"

            Assert.Empty(s.Reconcile(alive));
            Assert.Equal(618, s.Entries.Count);
            Assert.True(SnapshotDiff.Compare(DrawingSnapshot.FromBytes(s.ToBytes()), now).IsEmpty);

            alive.Add("FFFF");   // có trong bản vẽ mà biên bản chưa có (hoàn tác việc xóa trang)
            Assert.Equal(new[] { "FFFF" }, s.Reconcile(alive));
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
