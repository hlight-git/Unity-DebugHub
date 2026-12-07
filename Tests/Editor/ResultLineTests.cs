using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Dòng kết quả: khi nào hiện (lỗi luôn; chạy được thì im trừ `.Reports()` hoặc "Tất cả"; `.Silent()` không bao giờ trừ lỗi; giá trị
    /// gán không in), cài đặt `Lỗi` / `Tất cả` và công tắc ở `⋯`, không chặn chạm, không bấm được, chỗ đứng cạnh bong bóng và
    /// vị trí dự phòng, thời gian tự ẩn.
    ///
    /// P3f (uitk-mainline): port từ bản uGUI. Chữ đọc từ Label của dòng (TestPanel.ResultText); "không chặn chạm" = mọi element
    /// `pickingMode = Ignore`, "không bấm được" = Label (không Clickable); chỗ đứng qua panel thật đo bằng PlacedRect (toạ độ panel, y xuống).
    public class ResultLineTests
    {
        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            ResultLine.Unload();
            panel = TestPanel.Build();
        }

        [TearDown]
        public void TearDown()
        {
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

        private string Text => TestPanel.ResultText(panel);

        /// Chạy lệnh đã đăng ký ở <paramref name="path"/> như bấm row (CommandsPage.RunNow).
        private void Run(string path, params string[] values)
        {
            var line = values.Length == 0 ? path : $"{path} {string.Join(" ", values)}";
            Assert.IsTrue(DebugRegistry.Find(line, out var entry), line);
            CommandsPage.RunNow(panel, entry, values);
        }

        #region Rule

        [Test]
        public void Success_ShowsNothingByDefault()
        {
            Track(DebugHub.Add(null, "reslt.plain", "d", () => UnityEngine.Debug.Log("hello")));
            Track(DebugHub.Add(null, "reslt.stays", "d", () => UnityEngine.Debug.Log("hello")).Stays());

            Run("reslt.plain");
            Assert.IsFalse(TestPanel.ResultShown(panel), "chạy được: row loé là đủ");
            Run("reslt.stays");
            Assert.IsFalse(TestPanel.ResultShown(panel), "Stays() không còn tự hiện kết quả");
            Assert.IsEmpty(panel.LastResult);
        }

        [Test]
        public void Reports_ShowsTheMessage_EvenInErrorsOnlyMode()
        {
            Track(DebugHub.Add(null, "reslt.report", "d", () => UnityEngine.Debug.Log("hello")).Reports());

            Run("reslt.report");

            Assert.IsTrue(TestPanel.ResultShown(panel));
            StringAssert.Contains("hello", Text);
        }

        [Test]
        public void Reports_WithNothingToSay_ShowsNothing()
        {
            Track(DebugHub.Add(null, "reslt.mute", "d", () => { }).Reports());

            Run("reslt.mute");

            Assert.IsFalse(TestPanel.ResultShown(panel));
        }

        [Test]
        public void Silent_NeverShowsSuccess_EvenInAllMode()
        {
            ResultLine.All = true;
            Track(DebugHub.Add(null, "reslt.silent", "d", () => UnityEngine.Debug.Log("hello")).Silent());

            Run("reslt.silent");

            Assert.IsFalse(TestPanel.ResultShown(panel));
        }

        [Test]
        public void Error_AlwaysShows_EvenForSilentNodes()
        {
            Track(DebugHub.Add(null, "reslt.boom", "d", () => throw new System.InvalidOperationException("bùm")).Silent());

            LogAssert.Expect(LogType.Exception, "InvalidOperationException: bùm");
            Run("reslt.boom");

            Assert.IsTrue(TestPanel.ResultShown(panel));
            StringAssert.Contains("bùm", Text);
        }

        [Test]
        public void AllMode_ShowsPlainSuccessThatPrinted_ButNotAnAssignedValue()
        {
            ResultLine.All = true;
            var value = 0;
            Track(DebugHub.Add(null, "reslt.plain", "d", () => UnityEngine.Debug.Log("hello")));
            Track(DebugHub.AddValue(null, "reslt.value", "d", () => value, v =>
            {
                value = v;
                UnityEngine.Debug.Log("assigned");
            }));

            Run("reslt.plain");
            Assert.IsTrue(TestPanel.ResultShown(panel));
            StringAssert.Contains("hello", Text);

            Run("reslt.value", "5");
            Assert.AreEqual(5, value);
            Assert.IsFalse(TestPanel.ResultShown(panel), "giá trị gán từ row / chip không in khi thành công");
        }

        /// Lời báo của giao diện (copy, ghim…) theo cùng cài đặt: lỗi luôn hiện, còn lại chỉ khi "Tất cả".
        [Test]
        public void UiFeedback_FollowsTheSetting_ErrorsAlwaysShow()
        {
            panel.ShowResult("đã copy x", false);
            Assert.IsFalse(TestPanel.ResultShown(panel));

            panel.ShowResult("hỏng", true);
            Assert.IsTrue(TestPanel.ResultShown(panel));

            panel.HideResult();
            ResultLine.All = true;
            panel.ShowResult("đã copy x", false);
            Assert.IsTrue(TestPanel.ResultShown(panel));
        }

        /// Kết quả "xin đọc" (`ShowReport`, như "Đang gửi…") hiện bất kể cài đặt.
        [Test]
        public void ShowReport_IgnoresTheSetting()
        {
            panel.ShowReport("Đang gửi…", false);
            Assert.IsTrue(TestPanel.ResultShown(panel));
        }

        #endregion

        #region Setting

        [Test]
        public void Mode_IsRemembered_AndDefaultsToErrors()
        {
            Assert.AreEqual(ResultLine.ERRORS, ResultLine.Mode);
            Assert.IsFalse(ResultLine.All);

            ResultLine.Mode = ResultLine.ALL;
            Assert.AreEqual("Tất cả", HubStore.GetString(ResultLine.KEY));

            ResultLine.Unload();
            Assert.IsTrue(ResultLine.All, "đọc lại từ PlayerPrefs");

            ResultLine.Mode = ResultLine.ERRORS;
            Assert.AreEqual("Lỗi", HubStore.GetString(ResultLine.KEY));
        }

        [Test]
        public void MoreMenu_HasAChoiceForEveryResult()
        {
            panel.ShowFromRoot(HubMenu.Page(CommandsPage.Root(), true));

            Assert.AreEqual(ResultLine.ERRORS, TestPanel.SelectedSegment(panel, "Dòng kết quả"));

            TestPanel.PickSegment(panel, "Dòng kết quả", ResultLine.ALL);

            Assert.IsTrue(ResultLine.All);
            Assert.AreEqual("Tất cả", HubStore.GetString(ResultLine.KEY));
            Assert.AreEqual(ResultLine.ALL, TestPanel.SelectedSegment(panel, "Dòng kết quả"));
        }

        #endregion

        #region Line

        /// Không chặn chạm xuống game (mọi element bỏ qua pick), không bấm được (Label, không Clickable), cắt ngắn.
        [Test]
        public void Line_BlocksNoTouches_AndIsNotClickable()
        {
            panel.ShowReport(new string('x', 400), false);

            var view = panel.Toast.View;
            Assert.AreEqual(PickingMode.Ignore, view.pickingMode, "dòng chặn chạm");
            view.Query<VisualElement>().ForEach(element =>
                Assert.AreEqual(PickingMode.Ignore, element.pickingMode, $"{element.name} chặn chạm"));
            Assert.IsNotInstanceOf<Button>(view, "không bấm được");
            Assert.LessOrEqual(view.text.Length, 121, "cắt ở 120 ký tự");
            Assert.AreSame(panel.Document.Layer(HubLayer.Toast), view.parent, "lớp trên cùng của hub");
        }

        [Test]
        public void Line_HidesAfterOneAndAHalfSeconds_ErrorsAfterThree()
        {
            Assert.AreEqual(1.5f, DebugHubToast.DurationOf(false));
            Assert.AreEqual(3f, DebugHubToast.DurationOf(true));
        }

        /// Bong bóng bên phải, nửa dưới (dock mọc lên): dòng nằm bên trái bong bóng, đỉnh bằng đỉnh bong bóng nên nằm xuống, dưới dock.
        [Test]
        public void Place_BesideTheBubble_OnTheSideAwayFromTheDock()
        {
            var area = Rect.MinMaxRect(-500f, -1000f, 500f, 1000f);
            var size = new Vector2(400f, 100f);

            var lowerRight = DebugHubToast.Place(area, Rect.MinMaxRect(400f, -700f, 520f, -580f), size);
            Assert.LessOrEqual(lowerRight.xMax, 400f - DebugHubToast.GAP + 0.01f, "bên trong, không đè bong bóng");
            Assert.AreEqual(-580f, lowerRight.yMax, 0.01f, "dock mọc lên từ đỉnh bong bóng: dòng nằm từ đỉnh đó xuống");
            Assert.GreaterOrEqual(-580f + PinDock.GAP, lowerRight.yMax, "không lấn vào cột dock");

            var upperLeft = DebugHubToast.Place(area, Rect.MinMaxRect(-520f, 300f, -400f, 420f), size);
            Assert.GreaterOrEqual(upperLeft.xMin, -400f + DebugHubToast.GAP - 0.01f);
            Assert.AreEqual(300f, upperLeft.yMin, 0.01f, "dock mọc xuống từ đáy bong bóng: dòng nằm từ đáy đó lên");
        }

        [Test]
        public void Place_StaysInsideTheSafeArea()
        {
            var area = Rect.MinMaxRect(-500f, -1000f, 500f, 1000f);
            var size = new Vector2(560f, 120f);

            // Bong bóng sát đáy: dòng bị đẩy lên cho khỏi tràn.
            var placed = DebugHubToast.Place(area, Rect.MinMaxRect(400f, -990f, 520f, -870f), size);
            Assert.GreaterOrEqual(placed.yMin, area.yMin + DebugHubToast.EDGE - 0.01f);
            Assert.GreaterOrEqual(placed.xMin, area.xMin + DebugHubToast.EDGE - 0.01f);
            Assert.LessOrEqual(placed.xMax, area.xMax - DebugHubToast.EDGE + 0.01f);
            Assert.LessOrEqual(placed.yMax, area.yMax - DebugHubToast.EDGE + 0.01f);
        }

        [Test]
        public void AvailableWidth_ShrinksNearTheMiddle_AndNeverExceedsTheMax()
        {
            var area = Rect.MinMaxRect(-500f, -1000f, 500f, 1000f);
            Assert.AreEqual(DebugHubToast.MAX_WIDTH, DebugHubToast.AvailableWidth(area, Rect.MinMaxRect(400f, 0f, 520f, 100f)));
            var near = DebugHubToast.AvailableWidth(area, Rect.MinMaxRect(-300f, 0f, -180f, 100f));
            Assert.AreEqual(DebugHubToast.MAX_WIDTH, near, "bong bóng nửa trái: chỗ trống bên phải còn rất rộng");
            var tight = DebugHubToast.AvailableWidth(area, Rect.MinMaxRect(-480f, 0f, 500f, 100f));
            Assert.GreaterOrEqual(tight, DebugHubToast.MIN_WIDTH);
        }

        /// Không có bong bóng: giữa đáy vùng an toàn như dòng kết quả cũ.
        [Test]
        public void PlaceAtBottom_CentersAboveTheBottomEdge()
        {
            var area = Rect.MinMaxRect(-500f, -1000f, 500f, 1000f);

            var placed = DebugHubToast.PlaceAtBottom(area, new Vector2(400f, 100f));

            Assert.AreEqual(0f, placed.center.x, 0.01f);
            Assert.AreEqual(-1000f + DebugHubToast.FALLBACK_BOTTOM, placed.yMin, 0.01f);
        }

        /// Qua panel thật: có bong bóng thì dòng không đè lên bong bóng, đứng phía trong màn; bong bóng ẩn hoặc không có thì về giữa.
        [Test]
        public void Show_PlacesBesideTheBubbleSource_AndFallsBackWhenItIsGone()
        {
            var layer = panel.Document.Layer(HubLayer.Bubble);
            var fake = new VisualElement { name = "FakeBubble" };
            fake.style.position = Position.Absolute;
            fake.style.right = 0;
            fake.style.bottom = Length.Percent(25);
            fake.style.width = 120;
            fake.style.height = 120;
            layer.Add(fake);
            try
            {
                TestPanel.Layout(fake);
                var bubble = fake.worldBound;
                var size = layer.layout.size;
                var safe = HubScreen.SafeArea;
                var middle = safe.center.x / Mathf.Max(1f, HubScreen.Width) * size.x;
                Assume.That(size.x > 300f && !float.IsNaN(bubble.x), "EditMode không dựng được panel có cỡ");

                panel.SetResultAnchor(() => fake);
                panel.ShowReport("xin chào", false);
                var placed = panel.Toast.PlacedRect;
                Assert.IsFalse(placed.Overlaps(bubble), "không đè lên bong bóng");
                Assert.Less(placed.center.x, bubble.center.x, "bong bóng nửa phải: dòng ở bên trái nó");
                Assert.AreEqual(bubble.yMin, placed.yMin, 0.5f, "bong bóng nửa dưới (dock mọc lên): dòng từ đỉnh bong bóng xuống");

                fake.Show(false);
                panel.ShowReport("xin chào", false);
                Assert.AreEqual(middle, panel.Toast.PlacedRect.center.x, 1f, "bong bóng ẩn: về giữa");

                panel.SetResultAnchor(null);
                panel.ShowReport("xin chào", false);
                Assert.AreEqual(middle, panel.Toast.PlacedRect.center.x, 1f, "không có bong bóng: về giữa");
            }
            finally
            {
                fake.RemoveFromHierarchy();
            }
        }

        #endregion
    }
}
