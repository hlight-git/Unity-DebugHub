using NUnit.Framework;
using UnityEngine;

namespace Hlight.Debug.Hub.Tests
{
    public class BrowsePageTests
    {
        private DebugHubPanel panel;

        [SetUp] public void SetUp() { AddressFixture.Reset(); panel = TestPanel.Build(); }
        [TearDown] public void TearDown() => TestPanel.Destroy(panel);

        [Test]
        public void Assemblies_FilterAsYouType()
        {
            panel.ShowFromRoot(BrowsePage.Assemblies());
            panel.Query = "Hlight.Debug";

            var labels = TestPanel.LabelsOf(panel);
            Assert.IsTrue(labels.Exists(l => l.Contains("Hlight.Debug.Hub")));
            Assert.IsFalse(labels.Exists(l => l.Contains("Assembly-CSharp")));
        }

        [Test]
        public void Assemblies_ListEverythingWhenNothingIsTyped()
        {
            panel.ShowFromRoot(BrowsePage.Assemblies());

            var first = TestPanel.LabelsOf(panel);
            Assert.LessOrEqual(first.Count, 44, "long lists must not instantiate every assembly at once");
            Assert.IsTrue(first.Exists(label => label.Contains("Assembly-CSharp")));
            TestPanel.ClickRowContaining(panel, "Trang tiếp");
            CollectionAssert.AreNotEqual(first, TestPanel.LabelsOf(panel));
            TestPanel.ClickRowContaining(panel, "Trang trước");
            CollectionAssert.AreEqual(first, TestPanel.LabelsOf(panel));
        }

        [Test]
        public void Assemblies_OfferAGlobalTypeSearch()
        {
            panel.ShowFromRoot(BrowsePage.Assemblies());

            Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.Contains("Mọi assembly")));
        }

        [Test]
        public void SearchAll_FindsATypeWithoutKnowingItsAssembly()
        {
            var found = TypeFinder.SearchAll("DebugRegistry");

            Assert.IsTrue(System.Linq.Enumerable.Contains(found, typeof(DebugRegistry)));
        }

        /// UnityEngine.dll chỉ chuyển tiếp type sang các *Module — tìm trong nó không ra Application.
        [Test]
        public void SearchAll_ReachesTypesThatUnityEngineOnlyForwards()
        {
            Assert.IsTrue(System.Linq.Enumerable.Contains(TypeFinder.SearchAll("UnityEngine.Application"), typeof(Application)));
        }

        /// Cắt ở trần, và là N cái đầu **theo tên** (không phải N cái gặp trước). Chuỗi hiếm: chuỗi ngắn như "e" khớp gần hết domain.
        [Test]
        public void SearchAll_RespectsItsLimit_AndKeepsTheFirstByName()
        {
            var found = TypeFinder.SearchAll("Hlight.Debug.Hub.DebugHub", limit: 3);

            Assert.AreEqual(3, found.Count);
            Assert.AreEqual(typeof(DebugHub), found[0], "DebugHub đứng đầu theo tên");
            for (var i = 1; i < found.Count; i++)
                Assert.Less(string.CompareOrdinal(found[i - 1].FullName, found[i].FullName), 0, "theo thứ tự tên");
        }

        [Test]
        public void Types_AreScopedToTheChosenAssembly()
        {
            panel.ShowFromRoot(BrowsePage.Types(typeof(DebugRegistry).Assembly));

            panel.Query = "DebugRegistry";
            TestPanel.PumpUntil(panel, () => TestPanel.LabelsOf(panel).Exists(l => l.Contains("DebugRegistry")));
        }

        /// Hai trang Types của hai assembly khác nhau, cùng một query: kết quả không được lọt sang nhau.
        [Test]
        public void Types_OfTwoAssemblies_DoNotShareResults()
        {
            panel.ShowFromRoot(BrowsePage.Types(typeof(DebugRegistry).Assembly));
            panel.Query = "DebugRegistry";
            TestPanel.PumpUntil(panel, () => TestPanel.LabelsOf(panel).Exists(l => l.Contains("DebugRegistry")));

            panel.ShowFromRoot(BrowsePage.Types(typeof(Rigidbody).Assembly));
            panel.Query = "DebugRegistry";
            TestPanel.PumpUntil(panel, () => TestPanel.LabelsOf(panel).Exists(l => l.Contains("Không có type nào khớp")));
        }

        [Test]
        public void Types_OfferStaticMembers_EvenForTypesWithNoInstance()
        {
            panel.ShowFromRoot(BrowsePage.Instances(typeof(DebugRegistry)));

            Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.Contains("static")),
                "type không phải UnityEngine.Object vẫn phải mở được member static");
        }

        [Test]
        public void Instances_ListLiveObjects_WithAnAddressEach()
        {
            var go = new GameObject("probe", typeof(BoxCollider));
            try
            {
                panel.ShowFromRoot(BrowsePage.Instances(typeof(BoxCollider)));

                var labels = TestPanel.LabelsOf(panel);
                Assert.IsTrue(labels.Exists(l => l.Contains("probe")));
                Assert.IsTrue(labels.Exists(l => l.Contains("#UnityEngine.BoxCollider[")));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void At_OpensTheMemberListAndCanPinTheAddress()
        {
            var backup = PlayerPrefs.GetString("DebugHub.Watches", string.Empty);
            PlayerPrefs.DeleteKey("DebugHub.Watches");
            try
            {
                panel.ShowFromRoot(BrowsePage.At("Hlight.Debug.Hub.Tests.AddressFixture.Instance", "fixture"));

                Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.Contains("Number")));
                TestPanel.ClickRowContaining(panel, "Theo dõi ở Objects");
                Assert.AreEqual(1, Watches.All.Count);
            }
            finally { PlayerPrefs.SetString("DebugHub.Watches", backup); }
        }

        [Test]
        public void At_ShowsTheAddressUnderTheTitle_NotAsTheFirstRow()
        {
            panel.ShowFromRoot(BrowsePage.At("Hlight.Debug.Hub.Tests.AddressFixture.Instance", "fixture"));

            var labels = TestPanel.LabelsOf(panel);
            Assert.IsFalse(labels[0].Contains("Copy address"), "dòng đầu là chỗ đắt nhất trang");
            StringAssert.Contains("AddressFixture.Instance", TestPanel.SubtitleOf(panel));
        }

        [Test]
        public void DrillingIntoAMember_KeepsTheAddressVisible()
        {
            panel.ShowFromRoot(BrowsePage.At("Hlight.Debug.Hub.Tests.AddressFixture.Instance", "fixture"));
            TestPanel.ClickRowContaining(panel, "Box");

            StringAssert.Contains(".Box", TestPanel.SubtitleOf(panel));
        }

        /// Bug đã sửa (bản nút Adv): ở Objects/Duyệt/trang member, header không được cho mở thêm một Công cụ nữa lên
        /// stack. Giờ tab chỉ hiện ở gốc: mở sâu dưới Công cụ thì header là ‹ + tiêu đề.
        [Test]
        public void Tabs_StayHidden_AnywhereUnderTheToolsPage()
        {
            panel.ShowFromRoot(AdvancedPage.Root());
            Assert.IsFalse(TestPanel.TabStripOf(panel).activeSelf, "Công cụ dev không còn là tab");
            panel.Push(BrowsePage.At("Hlight.Debug.Hub.Tests.AddressFixture.Instance", "fixture"));
            TestPanel.ClickRowContaining(panel, "Box");

            Assert.IsFalse(TestPanel.TabStripOf(panel).activeSelf);
            Assert.IsNull(panel.CurrentTab);
        }

        [Test]
        public void Tabs_ShowOnlyAtATabRoot()
        {
            panel.ShowFromRoot(CommandsPage.Root());
            Assert.IsTrue(TestPanel.TabStripOf(panel).activeSelf);
            panel.Push(CommandsPage.Folder(new[] { "info" }, "info"));
            Assert.IsFalse(TestPanel.TabStripOf(panel).activeSelf);
            panel.ShowFromRoot(BrowsePage.At("Hlight.Debug.Hub.Tests.AddressFixture.Instance", "fixture"));

            Assert.IsFalse(TestPanel.TabStripOf(panel).activeSelf, "gốc không phải tab: header có tiêu đề");
        }

        /// Root static có Value null — trang Method vẫn phải liệt kê được, không ra chữ "null".
        [Test]
        public void At_StaticRoot_OpensItsMethodPage()
        {
            panel.ShowFromRoot(BrowsePage.At("Hlight.Debug.Hub.DebugRegistry", "DebugRegistry"));
            TestPanel.ClickRowContaining(panel, "Method");

            // Method `DebugRegistry.Run` — không phải nút chạy.
            Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.Contains("Run")));
        }
    }
}
