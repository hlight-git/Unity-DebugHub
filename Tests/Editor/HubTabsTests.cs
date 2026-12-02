using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Header hai tab (Lệnh / Log) ở gốc panel và trang `⋯`.
    ///
    /// P3d (uitk-mainline): viết lại từ bản uGUI — tab / dải tab / tiêu đề là element (TestPanel.TabOf, TabStripOf, TitleOf), ẩn hiện
    /// đọc bằng display; chỗ cuộn là px từ đầu (scrollOffset) thay verticalNormalizedPosition.
    public class HubTabsTests
    {
        private DebugHubPanel panel;
        private PrefsSnapshot prefs;
        private PrefsSnapshot commandPrefs;

        [SetUp]
        public void SetUp()
        {
            prefs = new PrefsSnapshot(HubDensity.KEY).Clear();
            commandPrefs = PrefsSnapshot.CommandPage();
            HubDensity.Unload();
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
            prefs.Restore();
            commandPrefs.Restore();
            HubDensity.Unload();
        }

        private Label Title => TestPanel.TitleOf(panel);

        /// Đổi tab = thay gốc: stack vẫn một tầng, header vẫn là tab.
        [Test]
        public void ShowTab_ReplacesTheRoot()
        {
            panel.Show(CommandsPage.Root());
            Assert.AreEqual(HubTab.Commands, panel.CurrentTab);

            panel.ShowTab(HubTab.Log);
            Assert.AreEqual(HubTab.Log, panel.CurrentTab);
            Assert.AreEqual(1, panel.StackDepth);
            Assert.IsTrue(panel.TopIsLog);

            panel.ShowTab(HubTab.Commands);
            Assert.AreEqual(HubTab.Commands, panel.CurrentTab);
            Assert.AreEqual(1, panel.StackDepth);
        }

        [Test]
        public void TabButtons_SwitchTabs()
        {
            panel.Show(CommandsPage.Root());
            var log = TestPanel.TabOf(panel, HubTab.Log);
            Assert.IsTrue(TestPanel.TabOf(panel, HubTab.Commands).ClassListContains("hub-tab--on"));
            Assert.IsFalse(log.ClassListContains("hub-tab--on"));

            TestPanel.Click(log);

            Assert.AreEqual(HubTab.Log, panel.CurrentTab);
            Assert.AreEqual("Log", log.text);
            Assert.IsTrue(log.ClassListContains("hub-tab--on"), "tab đang mở nổi lên");
            Assert.IsFalse(TestPanel.TabOf(panel, HubTab.Commands).ClassListContains("hub-tab--on"));
        }

        /// Mở sâu hơn gốc: header như mọi trang (‹ + tiêu đề), không có tab. Lùi về gốc là có tab lại.
        [Test]
        public void DrilledPages_ShowBackAndTitle_InsteadOfTabs()
        {
            panel.Show(CommandsPage.Root());
            Assert.IsTrue(TestPanel.TabStripOf(panel).Shown());
            Assert.IsFalse(Title.Shown());

            panel.Push(CommandsPage.Folder(new[] { "info" }, "info"));

            Assert.IsFalse(TestPanel.TabStripOf(panel).Shown());
            Assert.IsTrue(Title.Shown());
            Assert.AreEqual("info", Title.text);
            Assert.IsNull(panel.CurrentTab);

            panel.Pop();
            Assert.IsTrue(TestPanel.TabStripOf(panel).Shown());
            Assert.AreEqual(HubTab.Commands, panel.CurrentTab);
        }

        /// ⋯ ở gốc tab: mục của hub — mật độ và Trợ giúp.
        [Test]
        public void Menu_AtATabRoot_HasDensityAndHelp()
        {
            panel.Show(CommandsPage.Root());
            Assert.IsTrue(TestPanel.MoreButtonOf(panel).Shown());

            panel.OpenMenu();

            Assert.AreEqual(2, panel.StackDepth);
            var labels = TestPanel.LabelsOf(panel);
            Assert.IsTrue(labels.Exists(l => l.StartsWith("Mật độ")));
            Assert.IsTrue(labels.Exists(l => l.StartsWith("Trợ giúp")));
            TestPanel.ClickRowContaining(panel, "Trợ giúp");
            Assert.AreEqual("Trợ giúp", Title.text);
        }

        /// Hai nút chọn mật độ trong ⋯ đổi mật độ của hub (lưu như hub.density). Trang dựng lại theo mật độ mới, tô đúng lựa chọn.
        [Test]
        public void Menu_DensityChoice_ChangesTheHubDensity()
        {
            DebugHub.Density = DebugHubDensity.Comfy;
            panel.Show(CommandsPage.Root());
            panel.OpenMenu();
            Assert.AreEqual(HubMenu.COMFY, TestPanel.SelectedSegment(panel, "Mật độ"));

            TestPanel.PickSegment(panel, "Mật độ", HubMenu.COMPACT);
            Assert.AreEqual(DebugHubDensity.Compact, DebugHub.Density);
            Assert.AreEqual("Compact", HubStore.GetString(HubDensity.KEY));
            Assert.AreEqual(HubMenu.COMPACT, TestPanel.SelectedSegment(panel, "Mật độ"));

            TestPanel.PickSegment(panel, "Mật độ", HubMenu.COMFY);
            Assert.AreEqual(DebugHubDensity.Comfy, DebugHub.Density);
        }

        /// Ở tab Log, ⋯ có thao tác của trang log trước, rồi mục của hub. Trang log chồng lên stack (mở từ dòng kết quả
        /// lúc đang ở sâu) thì ⋯ chỉ có thao tác của trang.
        [Test]
        public void Menu_OnTheLogTab_PutsLogActionsFirst()
        {
            panel.Show(CommandsPage.Root());
            panel.ShowTab(HubTab.Log);
            panel.OpenMenu();
            var labels = TestPanel.LabelsOf(panel);
            var copy = labels.FindIndex(l => l.StartsWith("Copy tất cả"));
            Assert.GreaterOrEqual(copy, 0);
            Assert.Less(copy, labels.FindIndex(l => l.StartsWith("Mật độ")));

            panel.ShowFromRoot(CommandsPage.Root());
            panel.Push(CommandsPage.Folder(new[] { "info" }, "info"));
            panel.Push(LogPage.Build());
            panel.OpenMenu();
            labels = TestPanel.LabelsOf(panel);
            Assert.IsTrue(labels.Exists(l => l.StartsWith("Copy tất cả")));
            Assert.IsFalse(labels.Exists(l => l.StartsWith("Mật độ")), "mục của hub chỉ ở gốc tab");
        }

        /// Trang không có thao tác, không ở gốc: ⋯ không làm gì.
        [Test]
        public void OpenMenu_OnAPageWithoutActions_DoesNothing()
        {
            panel.Show(CommandsPage.Root());
            panel.Push(new DebugPage("plain", p => p.AddText("plain")));

            panel.OpenMenu();

            Assert.AreEqual(2, panel.StackDepth);
            CollectionAssert.AreEqual(new List<string> { "plain" }, TestPanel.LabelsOf(panel));
        }

        /// Tab Lệnh nhớ chỗ đang đọc khi sang tab khác rồi quay lại.
        [Test]
        public void CommandsTab_KeepsItsScroll_AcrossTabSwitches()
        {
            var nodes = new List<DebugNode>();
            for (var i = 0; i < 40; i++) nodes.Add(DebugHub.Add(null, $"tabscroll.cmd{i:00}", "d", () => { }));
            try
            {
                OpenGroup.Open("tabscroll");
                HubSheet.Assume(DebugHubSheet.Half);
                panel.Show(CommandsPage.Root());
                TestPanel.Layout(panel);
                var scroll = TestPanel.ScrollOf(panel);
                Assume.That(scroll.MaxScroll() > 400f, "trang phải cuộn được");
                scroll.ScrollClamped(400f);

                panel.ShowTab(HubTab.Log);
                panel.ShowTab(HubTab.Commands);
                TestPanel.Layout(panel);

                Assert.AreEqual(400f, scroll.scrollOffset.y, 1f);
            }
            finally
            {
                foreach (var node in nodes) DebugHub.Remove(node);
            }
        }
    }
}
