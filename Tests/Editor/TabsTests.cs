using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Tab bar (spec ⑧ §3.1): bốn khu, mỗi khu giữ stack riêng; bấm tab đang mở là về gốc; trang có footer ẩn tab bar.
    public class TabsTests
    {
        private DebugHubPanel panel;
        private string watchBackup;

        [SetUp]
        public void SetUp()
        {
            watchBackup = PlayerPrefs.GetString("DebugHub.Watches", string.Empty);
            PlayerPrefs.DeleteKey("DebugHub.Watches");
            panel = TestPanel.Build();
        }

        [TearDown]
        public void TearDown()
        {
            PlayerPrefs.SetString("DebugHub.Watches", watchBackup);
            TestPanel.Destroy(panel);
        }

        private string Title => ((Label)TestPanel.Field(panel, "title")).text;
        private Button Tab(HubTab tab) => TestPanel.Find<Button>(panel, "Tab" + tab);

        private void OpenDeepCommandsPage() =>
            panel.ShowFromRoot(new DebugPage("root", p => p.AddNavigation("deep", new DebugPage("deep", _ => { }))));

        [Test]
        public void TabBar_ListsTheFourAreas_InOrder()
        {
            OpenDeepCommandsPage();
            var bar = TestPanel.Find<VisualElement>(panel, "Tabs");
            Assert.IsTrue(bar.Shown());
            CollectionAssert.AreEqual(new[] { "TabCommands", "TabLog", "TabObjects", "TabBrowse" },
                new[] { bar[0].name, bar[1].name, bar[2].name, bar[3].name });
            Assert.IsTrue(Tab(HubTab.Commands).ClassListContains("hub-tab--on"));
            Assert.IsFalse(Tab(HubTab.Log).ClassListContains("hub-tab--on"));
        }

        [Test]
        public void SwitchingTabs_KeepsEachTabsPage()
        {
            OpenDeepCommandsPage();
            TestPanel.ClickRowContaining(panel, "deep");
            Assert.AreEqual(2, panel.StackDepth);

            TestPanel.Click(Tab(HubTab.Objects));
            Assert.AreEqual(HubTab.Objects, panel.CurrentTab);
            Assert.AreEqual("Objects", Title);
            Assert.AreEqual(1, panel.StackDepth);
            Assert.IsTrue(Tab(HubTab.Objects).ClassListContains("hub-tab--on"));

            TestPanel.Click(Tab(HubTab.Commands));
            Assert.AreEqual("deep", Title, "quay lại tab Lệnh về đúng trang đang xem");
            Assert.AreEqual(2, panel.StackDepth);
        }

        [Test]
        public void TappingTheOpenTab_ReturnsToItsRoot()
        {
            OpenDeepCommandsPage();
            TestPanel.ClickRowContaining(panel, "deep");

            TestPanel.Click(Tab(HubTab.Commands));

            Assert.AreEqual("root", Title);
            Assert.AreEqual(1, panel.StackDepth);
            Assert.IsTrue(panel.IsOpen, "bấm tab đang ở gốc không đóng panel");
            TestPanel.Click(Tab(HubTab.Commands));
            Assert.AreEqual("root", Title);
        }

        /// Bấm dòng kết quả mở Log tại đúng lần chạy: không chồng lên stack của Lệnh — quay lại tab Lệnh vẫn ở trang cũ.
        [Test]
        public void OpeningTheLogTab_LeavesTheCommandsStackAlone()
        {
            OpenDeepCommandsPage();
            TestPanel.ClickRowContaining(panel, "deep");

            panel.OpenTab(HubTab.Log, LogPage.Build());
            Assert.AreEqual(HubTab.Log, panel.CurrentTab);
            Assert.AreEqual("Log", Title);

            TestPanel.Click(Tab(HubTab.Commands));
            Assert.AreEqual("deep", Title);
        }

        [Test]
        public void CloseAndReopen_KeepsTheSelectedTab()
        {
            OpenDeepCommandsPage();
            TestPanel.Click(Tab(HubTab.Browse));
            var browseTitle = Title;

            panel.Close();
            panel.Show(CommandsPage.Root());

            Assert.AreEqual(HubTab.Browse, panel.CurrentTab);
            Assert.AreEqual(browseTitle, Title);
        }

        /// Trang tác vụ (có footer) ẩn tab bar: hai thanh ghim đáy chồng nhau là mất chỗ cho nội dung.
        [Test]
        public void PagesWithAFooter_HideTheTabBar()
        {
            panel.ShowFromRoot(new DebugPage("task", p => p.ShowBar(null, null, "Chạy", () => { }, null, null)));
            Assert.IsFalse(TestPanel.Find<VisualElement>(panel, "Tabs").Shown());

            panel.ShowFromRoot(new DebugPage("plain", p => p.AddText("x")));
            Assert.IsTrue(TestPanel.Find<VisualElement>(panel, "Tabs").Shown());
        }

        /// Window co theo nội dung (kể cả trang có tab bar) và căn giữa màn hình theo chiều dọc.
        [Test]
        public void ShortBrowsingPage_ShrinksTheWindow_AndCentersIt()
        {
            panel.ShowFromRoot(new DebugPage("short", p => p.AddText("x")));
            TestPanel.Layout(panel);
            var window = TestPanel.Find<VisualElement>(panel, "Window");
            var screen = window.parent.layout;
            var max = screen.height * (float)TestPanel.Field(panel, "maxScreenHeight");
            Assert.Less(window.layout.height, max - 100f, "trang ngắn không chiếm trọn chiều cao tối đa");
            Assert.AreEqual(screen.height / 2f, window.layout.center.y, 2f, "căn giữa theo chiều dọc");
            Assert.IsTrue(TestPanel.Find<VisualElement>(panel, "Tabs").Shown(), "tab bar vẫn ở đáy window");
        }
    }
}
