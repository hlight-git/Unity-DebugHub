using NUnit.Framework;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Ô FPS (`view.fps`): đếm theo cửa sổ, FPS nhắm tới để tô màu; ô log nổi (`view.logs`). P3f: thêm phần element (lớp Overlay của hub,
    /// không chặn chạm, màu bằng class, chuỗi số không cấp phát lại).
    public class FpsOverlayTests
    {
        [Test]
        public void Meter_ReportsOnlyWhenAWindowEnds()
        {
            var meter = new FpsMeter();
            // Bước 0,03 s để tổng không rơi đúng vào 0,5 s (sai số float quyết định cửa sổ đóng ở khung nào).
            for (var i = 0; i < 16; i++) Assert.IsFalse(meter.Add(0.03f));
            Assert.IsTrue(meter.Add(0.03f));
            Assert.AreEqual(33, meter.Fps); // 17 khung trong 0,51 s
        }

        [Test]
        public void Meter_WorstIsTheSlowestFrameOfTheWindow_ThenResets()
        {
            var meter = new FpsMeter();
            meter.Add(0.1f);
            meter.Add(0.25f);
            Assert.IsTrue(meter.Add(0.2f));
            Assert.AreEqual(250f, meter.WorstMs, 0.01f);
            Assert.AreEqual(5, meter.Fps); // 3 khung trong 0,55 s

            for (var i = 0; i < 8; i++) Assert.IsFalse(meter.Add(0.06f));
            Assert.IsTrue(meter.Add(0.06f));
            Assert.AreEqual(60f, meter.WorstMs, 0.01f);
        }

        [TestCase(-1, 0, true, 120.0, ExpectedResult = 30)]   // mobile mặc định 30
        [TestCase(60, 0, true, 120.0, ExpectedResult = 60)]
        [TestCase(120, 0, true, 60.0, ExpectedResult = 60)]   // mobile không vượt tần số màn hình
        [TestCase(60, 1, true, 120.0, ExpectedResult = 60)]   // mobile bỏ qua vSyncCount
        [TestCase(-1, 0, false, 144.0, ExpectedResult = 144)]
        [TestCase(30, 0, false, 144.0, ExpectedResult = 30)]
        [TestCase(30, 2, false, 144.0, ExpectedResult = 72)]  // desktop: vSync thắng targetFrameRate
        [TestCase(-1, 0, false, 0.0, ExpectedResult = 60)]    // không đọc được tần số
        public int Target_FollowsUnityFrameRateRules(int targetFrameRate, int vSync, bool mobile, double refresh) =>
            FpsOverlay.TargetFps(targetFrameRate, vSync, mobile, refresh);

        [TestCase(60, 60, ExpectedResult = TextStyle.Good)]
        [TestCase(54, 60, ExpectedResult = TextStyle.Good)]
        [TestCase(53, 60, ExpectedResult = TextStyle.Warn)]
        [TestCase(36, 60, ExpectedResult = TextStyle.Warn)]
        [TestCase(35, 60, ExpectedResult = TextStyle.Bad)]
        public TextStyle Grade_ByShareOfTarget(int fps, int target) => FpsOverlay.Grade(fps, target);

        /// Ô dựng trong lớp Overlay của hub (dưới dock / bong bóng / panel): không element nào nhận chạm; màu số FPS theo mức bằng class.
        [Test]
        public void Overlay_SitsUnderTheHub_BlocksNoTouches_AndColorsTheNumber()
        {
            var panel = TestPanel.Build();
            try
            {
                var layer = panel.Document.Layer(HubLayer.Overlay);
                var overlay = FpsOverlay.Create(layer);
                var root = layer[layer.childCount - 1];
                Assert.AreEqual(0, layer.parent.IndexOf(layer), "lớp dưới cùng của hub");
                root.Query<VisualElement>().ForEach(e => Assert.AreEqual(PickingMode.Ignore, e.pickingMode, e.name));

                overlay.Show(60, 18.4f, TextStyle.Good);
                var value = root.Q<Label>(className: "hub-fps__value");
                Assert.AreEqual("60", value.text);
                Assert.AreEqual("18", root.Q<Label>(className: "hub-fps__ms").text);
                Assert.IsTrue(value.ClassListContains("hub-fps__value--good"));

                overlay.Show(20, 80f, TextStyle.Bad);
                Assert.IsFalse(value.ClassListContains("hub-fps__value--good"));
                Assert.IsTrue(value.ClassListContains("hub-fps__value--bad"));
            }
            finally
            {
                TestPanel.Destroy(panel);
            }
        }

        /// Số FPS / ms lấy từ bảng chuỗi dựng sẵn: cùng số = cùng chuỗi (gán Label.text không cấp phát mỗi nửa giây).
        [Test]
        public void NumberText_IsCached()
        {
            Assert.AreSame(FpsOverlay.NumberText(60), FpsOverlay.NumberText(60));
            Assert.AreEqual("1234", FpsOverlay.NumberText(1234));
        }

        /// Ô log nổi dựng trong cùng lớp, không nhận chạm.
        [Test]
        public void LogOverlay_SitsInTheOverlayLayer_AndBlocksNoTouches()
        {
            var panel = TestPanel.Build();
            try
            {
                var layer = panel.Document.Layer(HubLayer.Overlay);
                Assert.IsNotNull(LogOverlay.Create(layer));
                var root = layer[layer.childCount - 1];
                Assert.AreEqual("LogOverlay", root.name);
                root.Query<VisualElement>().ForEach(e => Assert.AreEqual(PickingMode.Ignore, e.pickingMode, e.name));
            }
            finally
            {
                TestPanel.Destroy(panel);
            }
        }
    }
}
