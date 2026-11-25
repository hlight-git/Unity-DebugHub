using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace Hlight.Debug.Hub.Tests
{
    /// Header ba tab (Lệnh / Log / Công cụ) ở gốc panel và trang `⋯`.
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

        private TMP_Text Title => (TMP_Text)TestPanel.Field(panel, "title");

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

            panel.ShowTab(HubTab.Tools);
            Assert.AreEqual(HubTab.Tools, panel.CurrentTab);
            Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.StartsWith("Objects")));

            panel.ShowTab(HubTab.Commands);
            Assert.AreEqual(HubTab.Commands, panel.CurrentTab);
            Assert.AreEqual(1, panel.StackDepth);
        }

        [Test]
        public void TabButtons_SwitchTabs()
        {
            panel.Show(CommandsPage.Root());

            TestPanel.TabOf(panel, HubTab.Tools).onClick.Invoke();

            Assert.AreEqual(HubTab.Tools, panel.CurrentTab);
            Assert.AreEqual("Công cụ", TestPanel.TabOf(panel, HubTab.Tools).GetComponentInChildren<TMP_Text>().text);
        }

        /// Mở sâu hơn gốc: header như mọi trang (‹ + tiêu đề), không có tab. Lùi về gốc là có tab lại.
        [Test]
        public void DrilledPages_ShowBackAndTitle_InsteadOfTabs()
        {
            panel.Show(CommandsPage.Root());
            Assert.IsTrue(TestPanel.TabStripOf(panel).activeSelf);
            Assert.IsFalse(Title.gameObject.activeSelf);

            panel.Push(CommandsPage.Folder(new[] { "info" }, "info"));

            Assert.IsFalse(TestPanel.TabStripOf(panel).activeSelf);
            Assert.IsTrue(Title.gameObject.activeSelf);
            Assert.AreEqual("info", Title.text);
            Assert.IsNull(panel.CurrentTab);

            panel.Pop();
            Assert.IsTrue(TestPanel.TabStripOf(panel).activeSelf);
            Assert.AreEqual(HubTab.Commands, panel.CurrentTab);
        }

        /// ⋯ ở gốc tab: mục của hub — công tắc mật độ và Trợ giúp.
        [Test]
        public void Menu_AtATabRoot_HasDensityAndHelp()
        {
            panel.Show(CommandsPage.Root());
            Assert.IsTrue(TestPanel.MoreButtonOf(panel).gameObject.activeSelf);

            panel.OpenMenu();

            Assert.AreEqual(2, panel.StackDepth);
            var labels = TestPanel.LabelsOf(panel);
            Assert.IsTrue(labels.Exists(l => l.StartsWith("Mật độ Gọn")));
            Assert.IsTrue(labels.Exists(l => l.StartsWith("Trợ giúp")));
            TestPanel.ClickRowContaining(panel, "Trợ giúp");
            Assert.AreEqual("Trợ giúp", Title.text);
        }

        /// Công tắc mật độ trong ⋯ đổi mật độ của hub (lưu như hub.density): bật = Gọn, tắt = Thoáng.
        [Test]
        public void Menu_DensitySwitch_ChangesTheHubDensity()
        {
            DebugHub.Density = DebugHubDensity.Comfy;
            panel.Show(CommandsPage.Root());
            panel.OpenMenu();
            DebugHubRow Switch() => TestPanel.Rows(panel).Find(row => row.label.text.StartsWith("Mật độ Gọn"));
            Assert.IsFalse(Switch().toggle.isOn);

            Switch().toggle.isOn = true;
            Assert.AreEqual(DebugHubDensity.Compact, DebugHub.Density);
            Assert.AreEqual("Compact", PlayerPrefs.GetString(HubDensity.KEY));

            Switch().toggle.isOn = false;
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
            Assert.Less(copy, labels.FindIndex(l => l.StartsWith("Mật độ Gọn")));

            panel.ShowFromRoot(CommandsPage.Root());
            panel.Push(CommandsPage.Folder(new[] { "info" }, "info"));
            panel.Push(LogPage.Build());
            panel.OpenMenu();
            labels = TestPanel.LabelsOf(panel);
            Assert.IsTrue(labels.Exists(l => l.StartsWith("Copy tất cả")));
            Assert.IsFalse(labels.Exists(l => l.StartsWith("Mật độ Gọn")), "mục của hub chỉ ở gốc tab");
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
                panel.Show(CommandsPage.Root());
                var scroll = TestPanel.ScrollOf(panel);
                scroll.verticalNormalizedPosition = 0.4f;

                panel.ShowTab(HubTab.Tools);
                panel.ShowTab(HubTab.Commands);

                Assert.AreEqual(0.4f, scroll.verticalNormalizedPosition, 0.01f);
            }
            finally
            {
                foreach (var node in nodes) DebugHub.Remove(node);
            }
        }
    }
}
