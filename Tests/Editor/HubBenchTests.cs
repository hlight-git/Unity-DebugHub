using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Hlight.Debug.Hub.Tests
{
    public class HubBenchTests
    {
        /// Nearest-rank: luôn là một mẫu có thật. 100 mẫu thì trung vị là mẫu thứ 50, p95 là mẫu thứ 95.
        [Test]
        public void Summarize_UsesNearestRank_ForMedianAndP95()
        {
            var samples = Enumerable.Range(1, 100).Select(i => (double)(101 - i)).ToList();
            var stats = HubBench.Summarize(samples);
            Assert.AreEqual(50d, stats.Median);
            Assert.AreEqual(95d, stats.P95);
            Assert.AreEqual(100, stats.Count);
        }

        /// Build release không có counter: không có mẫu thì báo NaN, không ném.
        [Test]
        public void Summarize_NoSamples_IsNaN()
        {
            var stats = HubBench.Summarize(new List<double>());
            Assert.IsNaN(stats.Median);
            Assert.AreEqual(0, stats.Count);
        }

        [Test]
        public void MixedRows_BuildsExactlyN_WithEveryKind()
        {
            var panel = TestPanel.Build();
            try
            {
                panel.Show(new DebugPage("Bench", page => HubBench.MixedRows(page, 10), searchable: false));
                var rows = TestPanel.Rows(panel);
                Assert.AreEqual(10, rows.Count);
                Assert.AreEqual(2, rows.Count(r => r.toggle != null));
                Assert.AreEqual(2, rows.Count(r => r.input != null));
            }
            finally { TestPanel.Destroy(panel); }
        }

        /// Bộ đo bị đóng giữa chừng (trên máy: lệnh bấm từ panel đóng panel) thì lần mở hub sau phải về Commands. Trang log
        /// mà nằm lại làm gốc thì không có nút lùi — tester kẹt ở đó tới khi tắt app.
        [Test]
        public void Cancel_LeavesCommandsAsTheRoot()
        {
            var panel = TestPanel.Build();
            try
            {
                panel.ShowFromRoot(LogPage.Build());
                HubBench.Cancel(panel, "log");
                Assert.IsFalse(panel.IsOpen);
                StringAssert.Contains("log huỷ", panel.LastResult);

                // Show chỉ dùng trang truyền vào khi stack trống.
                panel.Show(LogPage.Build());
                Assert.IsFalse(panel.TopIsLog, "mở lại phải về Commands, không phải trang log của bộ đo");
                Assert.AreEqual(1, panel.StackDepth);
            }
            finally { TestPanel.Destroy(panel); }
        }
    }
}
