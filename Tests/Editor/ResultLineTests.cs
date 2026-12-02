using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Hlight.Debug.Hub.Tests
{
    /// Dòng kết quả: khi nào hiện (lỗi luôn; chạy được thì im trừ `.Reports()` hoặc "Tất cả"; `.Silent()` không bao giờ trừ lỗi; giá trị
    /// gán không in), cài đặt `Lỗi` / `Tất cả` và công tắc ở `⋯`, không chặn chạm, không bấm được, chỗ đứng cạnh bong bóng và
    /// vị trí dự phòng, thời gian tự ẩn.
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

        private string Text => TestPanel.ToastOf(panel).GetComponentInChildren<TMP_Text>(true).text;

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
            Assert.AreEqual("Tất cả", PlayerPrefs.GetString(ResultLine.KEY));

            ResultLine.Unload();
            Assert.IsTrue(ResultLine.All, "đọc lại từ PlayerPrefs");

            ResultLine.Mode = ResultLine.ERRORS;
            Assert.AreEqual("Lỗi", PlayerPrefs.GetString(ResultLine.KEY));
        }

        [Test]
        public void MoreMenu_HasAChoiceForEveryResult()
        {
            panel.ShowFromRoot(HubMenu.Page(CommandsPage.Root(), true));

            Assert.AreEqual(ResultLine.ERRORS, TestPanel.SelectedSegment(panel, "Dòng kết quả"));

            TestPanel.PickSegment(panel, "Dòng kết quả", ResultLine.ALL);

            Assert.IsTrue(ResultLine.All);
            Assert.AreEqual("Tất cả", PlayerPrefs.GetString(ResultLine.KEY));
            Assert.AreEqual(ResultLine.ALL, TestPanel.SelectedSegment(panel, "Dòng kết quả"));
        }

        #endregion

        #region Line

        /// Không chặn chạm xuống game (không phần tử nào là raycast target), không bấm được, cắt ngắn.
        [Test]
        public void Line_BlocksNoTouches_AndIsNotClickable()
        {
            panel.ShowReport("hello", false);

            var toast = TestPanel.ToastOf(panel);
            foreach (var graphic in toast.GetComponentsInChildren<Graphic>(true))
                Assert.IsFalse(graphic.raycastTarget, $"{graphic.name} chặn chạm");
            var button = toast.GetComponent<Button>();
            Assert.IsTrue(!button || !button.interactable, "không bấm được");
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

        /// Qua panel thật: có bong bóng thì dòng không đè lên bong bóng; không có (hoặc ẩn) thì về giữa.
        [Test]
        public void Show_PlacesBesideTheBubbleSource_AndFallsBackWhenItIsGone()
        {
            var root = (RectTransform)TestPanel.RootOf(panel).transform;
            var go = new GameObject("FakeBubble", typeof(RectTransform));
            go.transform.SetParent(root, false);
            var fake = (RectTransform)go.transform;
            fake.anchorMin = fake.anchorMax = new Vector2(1f, 0.25f);
            fake.pivot = new Vector2(1f, 0.5f);
            fake.sizeDelta = new Vector2(120f, 120f);
            try
            {
                var toast = TestPanel.ToastOf(panel).GetComponent<DebugHubToast>();
                var parent = (RectTransform)toast.transform.parent;
                Assume.That(HubScreen.BubbleIn(parent, fake, out var bubble), "EditMode không dựng được canvas thật");

                panel.SetResultAnchor(() => fake);
                panel.ShowReport("xin chào", false);
                Assert.IsFalse(toast.PlacedRect.Overlaps(bubble), "không đè lên bong bóng");
                Assert.Less(toast.PlacedRect.center.x, bubble.center.x, "bong bóng nửa phải: dòng ở bên trái nó");

                go.SetActive(false);
                panel.ShowReport("xin chào", false);
                Assert.AreEqual(parent.rect.center.x, toast.PlacedRect.center.x, 1f, "bong bóng ẩn: về giữa");

                panel.SetResultAnchor(null);
                panel.ShowReport("xin chào", false);
                Assert.AreEqual(parent.rect.center.x, toast.PlacedRect.center.x, 1f, "không có bong bóng: về giữa");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        #endregion
    }
}
