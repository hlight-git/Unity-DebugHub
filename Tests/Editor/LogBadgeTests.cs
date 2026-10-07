using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    public class LogBadgeTests
    {
        private DebugHubPanel panel;

        [SetUp]
        public void SetUp()
        {
            LogRecorder.Reset();
            LogModel.ResetShared();
            panel = TestPanel.Build();
        }

        [TearDown]
        public void TearDown()
        {
            TestPanel.Destroy(panel);
            LogRecorder.Reset();
            LogModel.ResetShared();
        }

        [Test]
        public void Entry_ShowsAllThreeCounts_DimsZeros_CapsAt99()
        {
            var entry = panel.transform.root.GetComponentInChildren<DebugHubEntry>(true);
            entry.SetCounts(3, 0, 120);
            Assert.AreEqual("3", entry.CountText(LogGroup.Log));
            Assert.AreEqual(1f, entry.CountOpacity(LogGroup.Log));
            Assert.AreEqual("0", entry.CountText(LogGroup.Warning), "số 0 vẫn hiện, ô không đổi hình");
            Assert.Less(entry.CountOpacity(LogGroup.Warning), 1f, "số 0 mờ đi");
            Assert.AreEqual("99+", entry.CountText(LogGroup.Error));
        }

        /// DebugHub.Update: đếm log Unity mới theo loại, chỉ khi máy đang ghi. Log native (MIUI, SDK…) không đếm.
        /// Entry ẩn thì không đẩy số (đẩy là dựng UI); hiện ra thì bắt kịp ở frame kế.
        [Test]
        public void HubUpdate_CountsUnseenUnityLogsByType_OnlyWhileRecording()
        {
            var root = panel.transform.root;
            var hub = root.GetComponentInChildren<DebugHub>(true);
            var entry = root.GetComponentInChildren<DebugHubEntry>(true);
            entry.Activating = true;
            string Count(LogGroup group) => entry.CountText(group);
            var update = typeof(DebugHub).GetMethod("Update",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            LogRecorder.Receive("e", null, LogType.Error);

            update.Invoke(hub, null);
            Assert.AreEqual("0", Count(LogGroup.Error), "máy không ghi thì không đếm");

            LogRecorder.Start();
            LogRecorder.Receive("w", null, LogType.Warning);
            LogRecorder.ReceiveNative(System.DateTime.Now, LogType.Error, "MIUIInput", "noise", null);
            update.Invoke(hub, null);
            Assert.AreEqual("0", Count(LogGroup.Log));
            Assert.AreEqual("1", Count(LogGroup.Warning));
            Assert.AreEqual("1", Count(LogGroup.Error), "lỗi native không đếm");
        }

        /// Mở trang log là "đã xem": quay về gốc thì chấm đỏ trên nút Log tắt.
        [Test]
        public void LogButtonBadge_ClearsOnceTheLogPageWasSeen()
        {
            LogRecorder.Receive("e1", null, LogType.Error);
            LogRecorder.Receive("e2", null, LogType.Error);
            panel.Show(CommandsPage.Root());
            var badge = (Label)TestPanel.Field(panel, "logBadge");
            Assert.IsTrue(badge.Shown());
            Assert.AreEqual("2", badge.text);

            panel.Push(LogPage.Build());
            ((LogView)TestPanel.Field(panel, "logView")).Tick();
            panel.Pop();
            Assert.IsFalse(badge.Shown());
        }
    }
}
