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
            watchBackup = HubStore.GetString("DebugHub.Watches", string.Empty);
            HubStore.DeleteKey("DebugHub.Watches");
            AddressFixture.Reset();
            panel = TestPanel.Build();
        }

        [TearDown]
        public void TearDown()
        {
            HubStore.SetString("DebugHub.Watches", watchBackup);
            TestPanel.Destroy(panel);
        }

        [Test]
        public void Root_ListsObjectsAndBrowse()
        {
            panel.ShowFromRoot(AdvancedPage.Root());

            var labels = TestPanel.LabelsOf(panel);
            Assert.IsTrue(labels.Exists(l => l.Contains("Objects")));
            Assert.IsTrue(labels.Exists(l => l.Contains("Duyệt")));
            Assert.AreEqual(2, labels.FindAll(l => l.Contains("›") || l.Contains("Objects") || l.Contains("Duyệt")).Count);
        }

        /// Công cụ dev (`⋯`): Objects, Duyệt, Thông tin máy, Trợ giúp; không có kênh gửi nào thì không có row báo lỗi / message.
        /// Không phải một tab.
        [Test]
        public void Root_ListsObjectsBrowseDeviceInfoAndHelp()
        {
            panel.ShowFromRoot(AdvancedPage.Root());

            var labels = TestPanel.LabelsOf(panel);
            Assert.IsNull(panel.CurrentTab, "trang đẩy lên, không phải gốc tab");
            Assert.IsTrue(labels[0].StartsWith("Objects"));
            Assert.IsTrue(labels[1].StartsWith("Duyệt"));
            Assert.IsTrue(labels[2].StartsWith("Thông tin máy"));
            Assert.IsTrue(labels[labels.Count - 1].StartsWith("Trợ giúp"));
            Assert.AreEqual(4, labels.Count);
        }

        /// Thông tin máy: Copy tất cả rồi từng nhóm; Copy đưa đúng chữ của DeviceInfo.Text vào clipboard.
        [Test]
        public void DeviceInfo_ShowsGroups_AndCopiesAll()
        {
            string copied = null;
            HubClipboard.Use(() => copied, text => copied = text);
            try
            {
                panel.ShowFromRoot(AdvancedPage.Root());
                TestPanel.ClickRowContaining(panel, "Thông tin máy");
                var labels = TestPanel.LabelsOf(panel);
                Assert.IsTrue(labels.Exists(l => l.StartsWith("Copy tất cả")));
                foreach (var title in new[] { "App", "Máy", "Đồ hoạ", "Màn hình" })
                    Assert.IsTrue(labels.Exists(l => l == $"<b>{title}</b>"), title);   // tiêu đề Section
                Assert.IsTrue(labels.Exists(l => l.Contains("Version")));

                TestPanel.ClickRowContaining(panel, "Copy tất cả");
                StringAssert.Contains("Version: " + Application.version, copied);
                StringAssert.Contains("Model: ", copied);
            }
            finally { HubClipboard.Reset(); }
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
