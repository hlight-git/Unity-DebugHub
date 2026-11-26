using NUnit.Framework;
using UnityEngine;

namespace Hlight.Debug.Hub.Tests
{
    /// Hệ số cỡ của hub: mật độ, sàn chữ theo pixel thật, hệ số người dùng (A−/A+).
    public class HubScaleTests
    {
        private const float GAME_VIEW_SHRINK = 0.55f; // Game view 720×1600 hiện thành khung ~400 px trên màn PC

        private bool hadSaved;
        private float saved;

        [SetUp]
        public void SetUp()
        {
            hadSaved = PlayerPrefs.HasKey(HubScale.KEY);
            saved = PlayerPrefs.GetFloat(HubScale.KEY, 1f);
            PlayerPrefs.DeleteKey(HubScale.KEY);
            HubScale.Unload();
        }

        [TearDown]
        public void TearDown()
        {
            if (hadSaved) PlayerPrefs.SetFloat(HubScale.KEY, saved);
            else PlayerPrefs.DeleteKey(HubScale.KEY);
            HubScale.Unload();
        }

        /// Pixel thật của nhãn row lệnh ở hệ số này.
        private static float LabelPixels(float scale, float width, float height, float display) =>
            HubScale.LABEL_UNITS * Mathf.Sqrt(width * height / (1080f * 1920f)) * scale * display;

        [Test]
        public void Compute_PhoneAtFullSize_KeepsDensityScale()
        {
            Assert.AreEqual(HubDensity.COMPACT_SCALE, HubScale.Compute(HubDensity.COMPACT_SCALE, 1f, 1080f, 2400f, 1f), 1e-4f);
            Assert.AreEqual(1f, HubScale.Compute(1f, 1f, 1080f, 2400f, 1f), 1e-4f);
        }

        [Test]
        public void Compute_ShrunkenGameView_LiftsLabelToFloor()
        {
            var scale = HubScale.Compute(HubDensity.COMPACT_SCALE, 1f, 720f, 1600f, GAME_VIEW_SHRINK);

            Assert.Greater(scale, HubDensity.COMPACT_SCALE);
            Assert.AreEqual(HubScale.MIN_LABEL_PIXELS, LabelPixels(scale, 720f, 1600f, GAME_VIEW_SHRINK), 0.01f);
        }

        [Test]
        public void Compute_TinyView_FloorStopsAtCap()
        {
            Assert.AreEqual(HubScale.MAX_FLOOR, HubScale.Compute(HubDensity.COMPACT_SCALE, 1f, 1080f, 2400f, 0.1f), 1e-4f);
        }

        [Test]
        public void Compute_UserScale_MultipliesAfterFloor()
        {
            Assert.AreEqual(HubDensity.COMPACT_SCALE * 1.3f, HubScale.Compute(HubDensity.COMPACT_SCALE, 1.3f, 1080f, 2400f, 1f), 1e-4f);
            Assert.AreEqual(HubScale.MAX_FLOOR * 0.7f, HubScale.Compute(1f, 0.7f, 1080f, 2400f, 0.1f), 1e-4f);
        }

        [TestCase(1.23f, 1.2f)]
        [TestCase(5f, HubScale.MAX_USER)]
        [TestCase(0.2f, HubScale.MIN_USER)]
        [TestCase(-1f, 1f)]
        [TestCase(float.NaN, 1f)]
        public void User_RoundsAndClamps(float assigned, float expected)
        {
            HubScale.User = assigned;
            Assert.AreEqual(expected, HubScale.User, 1e-4f);
        }

        [Test]
        public void User_SavesAndFiresOncePerChange()
        {
            var fired = 0;
            void Count() => fired++;
            HubScale.Changed += Count;
            try
            {
                HubScale.Step(1);
                HubScale.User = 1.1f;
                HubScale.Step(-1);
            }
            finally
            {
                HubScale.Changed -= Count;
            }

            Assert.AreEqual(2, fired);
            HubScale.Unload();
            Assert.AreEqual(1f, HubScale.User, 1e-4f, "đọc lại từ PlayerPrefs");
        }
    }
}
