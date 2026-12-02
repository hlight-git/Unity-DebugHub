using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Hlight.Debug.Hub.Tests
{
    /// Ngăn kéo: neo cạnh theo hướng màn hình + Đổi phía, Nửa / Toàn màn, tay nắm (bấm, kéo), Esc hạ nấc, lệnh đóng panel ở Nửa màn coi như ở
    /// lại, nút ở header, lưu qua phiên + `hub.half` / `hub.flip`, dòng kết quả đứng trên ngăn; các mục `⋯` (thứ tự, Copy / Dán bộ ghim qua
    /// clipboard giả). P2 chỉ mang phần không vẽ (cạnh theo hướng, Đổi phía nhớ theo hướng, `hub.half` / `hub.flip`); phần còn lại
    /// (P3d, P3e, P3f) còn ở `ugui-final`, xem reports/uitk-mainline/tests.csv.
    public class SheetTests
    {
        private PrefsSnapshot prefs;
        private string clipboard;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            clipboard = string.Empty;
            HubClipboard.Use(() => clipboard, text => clipboard = text);
            // Mặc định của sản phẩm (chưa lưu gì): Nửa màn, phía chính.
            HubSheet.Unload();
        }

        [TearDown]
        public void TearDown()
        {
            HubClipboard.Reset();
            prefs.Restore();
        }

        #region Cạnh

        [TestCase(1080f, 2340f, false, ExpectedResult = "Bottom")]
        [TestCase(1080f, 2340f, true, ExpectedResult = "Top")]
        [TestCase(2340f, 1080f, false, ExpectedResult = "Right")]
        [TestCase(2340f, 1080f, true, ExpectedResult = "Left")]
        public string EdgeOf_TwoEdgesPerOrientation(float width, float height, bool flipped)
        {
            HubSheet.Assume(DebugHubSheet.Half, flipped);
            return HubSheet.EdgeOf(new Rect(0f, 0f, width, height)).ToString();
        }

        /// Đổi phía nhớ riêng cho từng hướng: xoay máy thì về cạnh đã chọn cho hướng đó.
        [Test]
        public void Flip_IsRememberedPerOrientation()
        {
            HubSheet.SetFlipped(false, true);

            Assert.IsTrue(HubSheet.Flipped(false));
            Assert.IsFalse(HubSheet.Flipped(true));
            Assert.AreEqual(1, HubStore.GetInt(HubSheet.FLIP_PORTRAIT_KEY, 0));
            HubSheet.Unload();
            Assert.IsTrue(HubSheet.Flipped(false), "đọc lại từ PlayerPrefs");
        }

        #endregion

        #region Layout

        #endregion

        #region Đổi nấc

        #endregion

        #region State

        [Test]
        public void HubHalfAndFlipCommands_AreBoolsThatPersist()
        {
            var go = new GameObject("builtin");
            try
            {
                go.AddComponent<BuiltinCommands>().Initialize();
                Assert.IsTrue(DebugRegistry.Find("hub.half", out var half));
                var node = (ValueNode)half.Node;
                Assert.AreEqual(typeof(bool), node.Declared);
                Assert.AreEqual(true, node.Get(), "mặc định Nửa màn");
                node.Set(false);
                Assert.AreEqual(DebugHubSheet.Full, HubSheet.Detent);
                Assert.AreEqual("Full", HubStore.GetString(HubSheet.KEY, string.Empty));

                Assert.IsTrue(DebugRegistry.Find("hub.flip", out var flip));
                var flipNode = (ValueNode)flip.Node;
                Assert.AreEqual(false, flipNode.Get());
                flipNode.Set(true);
                Assert.IsTrue(HubSheet.Flipped(HubSheet.ScreenIsLandscape));
                Assert.IsFalse(HubSheet.Flipped(!HubSheet.ScreenIsLandscape), "chỉ hướng đang dùng");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        #endregion

        #region Result line and palette

        #endregion

        #region Menu

        #endregion
    }
}
