using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub.Tests
{
    /// Row nhập ngay trên dòng của trang Lệnh: −/+ trên số, nút chọn cho enum / Node.Choice ít lựa chọn, ô đối số + ▶,
    /// xác nhận hai lần bấm, chip cho tiêu đề phụ. Dựng bằng panel thật từ prefab; thời gian (giữ nút, hẹn giờ) đưa vào bằng tay.
    ///
    /// P2 (uitk-mainline): mới mang phần không vẽ; test cần lớp UI còn ở `ugui-final` (xem reports/uitk-mainline/tests.csv).
    public class InlineRowsTests
    {
        public enum Mood { Calm, Happy, Angry }

        [System.Flags]
        public enum Perks { A = 1, B = 2 }

        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;
        private float now;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            registered.Clear();
            now = 0f;
            DebugHubPanel.Clock = () => now;
            panel = TestPanel.Build();
        }

        [TearDown]
        public void TearDown()
        {
            DebugHubPanel.Clock = () => Time.unscaledTime;
            foreach (var node in registered) DebugHub.Remove(node);
            registered.Clear();
            TestPanel.Destroy(panel);
            prefs.Restore();
        }

        private T Track<T>(T node) where T : DebugNode
        {
            registered.Add(node);
            return node;
        }

        private static List<string> Lines() => Recents.All.Select(item => item.Line).ToList();

        #region Number stepper

        /// Giữ nút: sau 380 ms lặp mỗi 65 ms; từ lần lặp thứ 13 mỗi lần ×10. Đồng hồ đưa vào tay.
        [Test]
        public void Hold_RepeatsAfterTheDelay_AndBoostsAfterTwelveRepeats()
        {
            var hold = new StepHold();
            hold.Press(0f);
            Assert.AreEqual(0, hold.Due(StepHold.DELAY - 0.01f), "chưa tới hạn");
            Assert.AreEqual(1, hold.Due(StepHold.DELAY + 0.001f), "lần lặp đầu");
            for (var repeat = 2; repeat <= StepHold.BOOST_AFTER; repeat++)
                Assert.AreEqual(1, hold.Due(StepHold.DELAY + StepHold.INTERVAL * (repeat - 1) + 0.002f), $"lần lặp {repeat}");
            Assert.AreEqual(StepHold.BOOST,
                hold.Due(StepHold.DELAY + StepHold.INTERVAL * StepHold.BOOST_AFTER + 0.002f), "lần lặp thứ 13 ×10");

            hold.Release();
            Assert.AreEqual(0, hold.Due(100f), "nhả rồi không lặp nữa");
        }

        #endregion

        #region Segments

        #endregion

        #region Inline args

        #endregion

        #region Inline confirm

        #endregion

        #region Rail

        #endregion
    }
}
