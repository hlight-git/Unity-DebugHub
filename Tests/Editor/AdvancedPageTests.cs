using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hlight.Debug.Hub.Tests
{
    public class AdvancedPageTests
    {
        private const string ROOT = "Hlight.Debug.Hub.Tests.AddressFixture.Instance";
        private DebugHubPanel panel;
        private string watchBackup;

        [SetUp]
        public void SetUp()
        {
            watchBackup = PlayerPrefs.GetString("DebugHub.Watches", string.Empty);
            PlayerPrefs.DeleteKey("DebugHub.Watches");
            AddressFixture.Reset();
            panel = TestPanel.Build();
        }

        [TearDown]
        public void TearDown()
        {
            PlayerPrefs.SetString("DebugHub.Watches", watchBackup);
            TestPanel.Destroy(panel);
        }

        /// Công cụ dev (`⋯`): Objects, Duyệt, Trợ giúp; không có kênh gửi nào thì không có row báo lỗi / message. Không phải một tab.
        [Test]
        public void Root_ListsObjectsBrowseAndHelp()
        {
            panel.ShowFromRoot(AdvancedPage.Root());

            var labels = TestPanel.LabelsOf(panel);
            Assert.IsNull(panel.CurrentTab, "trang đẩy lên, không phải gốc tab");
            Assert.IsTrue(labels[0].StartsWith("Objects"));
            Assert.IsTrue(labels[1].StartsWith("Duyệt"));
            Assert.IsTrue(labels[labels.Count - 1].StartsWith("Trợ giúp"));
            Assert.AreEqual(3, labels.Count);
        }

        /// hub.report / hub.message (đăng ký khi có Reporter / Messenger) có row ở Công cụ, mở đúng form của nó.
        [Test]
        public void Root_ListsTheSendingChannels_WhenRegistered()
        {
            var report = DebugHub.AddFolder(null, "hub.report", "Báo lỗi lên nền tảng issue của project.",
                () => new DebugNode[] { Node.Text("form báo lỗi") });
            try
            {
                panel.ShowFromRoot(AdvancedPage.Root());
                var labels = TestPanel.LabelsOf(panel);
                Assert.IsTrue(labels.Exists(l => l.StartsWith("Báo lỗi")));
                Assert.IsFalse(labels.Exists(l => l.StartsWith("Gửi message")), "chưa đăng ký thì không có row");

                TestPanel.ClickRowContaining(panel, "Báo lỗi");
                Assert.AreEqual(2, panel.StackDepth);
                Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.Contains("form báo lỗi")));
            }
            finally { DebugHub.Remove(report); }
        }
    }
}
