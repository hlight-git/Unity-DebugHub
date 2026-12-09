using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Kéo ngăn ngoài tay nắm (<see cref="SheetPull"/>): kéo header (kể cả bắt đầu trên một tab) và kéo xuống khi danh sách ở đầu là
    /// kéo ngăn; bấm vẫn là bấm, kéo ngang trên header và kéo lên trên danh sách thì không. Sự kiện pointer thật (chuột).
    public class SheetPullTests
    {
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            panel = TestPanel.Build();
            // Mặc định của sản phẩm: Nửa màn, phía chính.
            HubSheet.Unload();
        }

        [TearDown]
        public void TearDown()
        {
            TestPanel.Destroy(panel);
            prefs.Restore();
        }

        private Vector2 WindowSize()
        {
            TestPanel.Layout(panel);
            return TestPanel.WindowOf(panel).worldBound.size;
        }

        private float Span()
        {
            TestPanel.Layout(panel);
            var area = panel.Sheet.DockArea();
            return HubSheet.Spans(panel.DockedEdge) ? area.height : area.width;
        }

        /// Hướng "sâu thêm" của cạnh đang neo, toạ độ panel (y xuống).
        private Vector2 Inward => panel.DockedEdge switch
        {
            SheetEdge.Bottom => Vector2.down,
            SheetEdge.Top => Vector2.up,
            SheetEdge.Right => Vector2.left,
            _ => Vector2.right,
        };

        private Vector2 Across => HubSheet.Spans(panel.DockedEdge) ? Vector2.right : Vector2.up;

        /// Dừng tay quá cửa sổ đo vận tốc rồi mới nhả: các bước kéo của test cách nhau vài ms, nhả ngay là một cú hất cực mạnh.
        private static void HoldStill() => System.Threading.Thread.Sleep((int)(VelocityTracker.WINDOW * 1000f) + 30);

        private VisualElement FirstRow() => TestPanel.Rows(panel).First(r => TestPanel.Visible(r));

        private void RequireBottom()
        {
            TestPanel.Layout(panel);
            if (panel.DockedEdge != SheetEdge.Bottom) Assert.Ignore("kéo từ danh sách chỉ có ở ngăn neo Dưới");
        }

        [Test]
        public void HeaderDrag_StartingOnATab_PullsTheSheet_WithoutSwitchingTab()
        {
            panel.Show(CommandsPage.Root());
            var tab = TestPanel.TabOf(panel, HubTab.Log);
            var before = WindowSize();

            var at = TestPanel.Press(tab, Inward * Span() * 0.3f);
            Assert.AreNotEqual(before, WindowSize(), "ngăn đi theo tay");
            TestPanel.Mouse(tab, EventType.MouseUp, at);

            Assert.AreEqual(DebugHubSheet.Full, HubSheet.Detent, "thả gần Toàn màn");
            Assert.AreEqual(HubTab.Commands, panel.CurrentTab, "kéo không phải bấm tab");
            Assert.IsNull(tab.panel.GetCapturingElement(PointerId.mousePointerId), "nhả pointer");
        }

        [Test]
        public void HeaderDrag_FromTheTitle_LowersTheSheet()
        {
            panel.SetDetent(DebugHubSheet.Full);
            panel.Show(CommandsPage.Root());
            var header = TestPanel.WindowOf(panel).Q("Header");

            var at = TestPanel.Press(header, -Inward * Span() * 0.3f);
            HoldStill();
            TestPanel.Mouse(header, EventType.MouseUp, at);

            Assert.AreEqual(DebugHubSheet.Half, HubSheet.Detent);
        }

        [Test]
        public void HeaderTap_StillClicksTheTab()
        {
            panel.Show(CommandsPage.Root());
            TestPanel.Tap(TestPanel.TabOf(panel, HubTab.Log));

            Assert.AreEqual(HubTab.Log, panel.CurrentTab);
            Assert.AreEqual(DebugHubSheet.Half, HubSheet.Detent, "bấm không đổi nấc");
        }

        [Test]
        public void HeaderDrag_Across_DoesNotPull()
        {
            panel.Show(CommandsPage.Root());
            var tab = TestPanel.TabOf(panel, HubTab.Log);
            var before = WindowSize();

            var at = TestPanel.Press(tab, Across * 200f);
            Assert.AreEqual(before, WindowSize(), "kéo ngang không kéo ngăn");
            TestPanel.Mouse(tab, EventType.MouseUp, at);

            Assert.AreEqual(DebugHubSheet.Half, HubSheet.Detent);
        }

        [Test]
        public void ContentPullDown_AtTheTop_LowersTheSheet()
        {
            panel.SetDetent(DebugHubSheet.Full);
            panel.Show(CommandsPage.Root());
            RequireBottom();
            var row = FirstRow();
            var before = WindowSize();

            var at = TestPanel.Press(row, new Vector2(0f, Span() * 0.3f));
            Assert.Less(WindowSize().y, before.y, "ngăn đi xuống theo tay");
            Assert.AreEqual(0f, TestPanel.ScrollOf(panel).scrollOffset.y, "danh sách không giãn lố");
            HoldStill();
            TestPanel.Mouse(row, EventType.MouseUp, at);

            Assert.AreEqual(DebugHubSheet.Half, HubSheet.Detent);
        }

        [Test]
        public void ContentPullUp_DoesNotPull()
        {
            panel.Show(CommandsPage.Root());
            RequireBottom();
            var row = FirstRow();
            var before = WindowSize();

            var at = TestPanel.Press(row, Vector2.down * 150f);
            Assert.AreEqual(before, WindowSize(), "kéo lên là cuộn, không nới ngăn");
            TestPanel.Mouse(row, EventType.MouseUp, at);

            Assert.AreEqual(DebugHubSheet.Half, HubSheet.Detent);
        }

        [Test]
        public void ContentPullDown_WhenScrolled_Scrolls()
        {
            panel.SetDetent(DebugHubSheet.Full);
            panel.ShowFromRoot(BrowsePage.Assemblies());
            RequireBottom();
            var scroll = TestPanel.ScrollOf(panel);
            TestPanel.Layout(panel);
            Assert.Greater(scroll.MaxScroll(), 40f, "danh sách assembly phải đủ dài để cuộn");
            scroll.ScrollClamped(40f);
            var row = FirstRow();
            var before = WindowSize();

            var at = TestPanel.Press(row, new Vector2(0f, 120f));
            Assert.AreEqual(before, WindowSize(), "chưa ở đầu: kéo xuống là cuộn");
            TestPanel.Mouse(row, EventType.MouseUp, at);

            Assert.AreEqual(DebugHubSheet.Full, HubSheet.Detent);
        }
    }
}
