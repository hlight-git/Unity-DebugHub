using NUnit.Framework;

namespace Hlight.Debug.Hub.Tests
{
    public class ToastTests
    {
        [Test]
        public void Truncate_NeverCutsInsideARichTextTag()
        {
            var text = "ok <color=#E5484D>lỗi dài</color>";

            // Giới hạn rơi vào giữa "<color=#E5…" — nửa tag hiện ra thành chữ rác.
            var cut = DebugHubToast.Truncate(text, 10);

            Assert.AreEqual("ok …", cut);
        }

        [Test]
        public void Truncate_LeavesShortTextAlone()
        {
            Assert.AreEqual("ngắn", DebugHubToast.Truncate("ngắn", 240));
        }

        [Test]
        public void Duration_IsShortForSuccess_LongerForErrors()
        {
            Assert.AreEqual(1.5f, DebugHubToast.DurationOf(false));
            Assert.AreEqual(3f, DebugHubToast.DurationOf(true));
            Assert.AreEqual(1.5f, DebugHubToast.DurationOf(false, "Coin = 500"), "câu ngắn: thời gian gốc");
            Assert.AreEqual(1.5f, DebugHubToast.DurationOf(false, "<color=#fff>Coin = 500</color>"), "không đếm tag");
            var longer = new string('x', DebugHubToast.GLANCE_CHARS + 25);
            Assert.AreEqual(1.5f + 25 * DebugHubToast.SECONDS_PER_CHAR, DebugHubToast.DurationOf(false, longer), 0.001f, "câu dài: thêm giờ đọc");
            Assert.AreEqual(DebugHubToast.MAX_SUCCESS_SECONDS, DebugHubToast.DurationOf(false, new string('x', 1000)), "có trần");
            Assert.AreEqual(DebugHubToast.MAX_ERROR_SECONDS, DebugHubToast.DurationOf(true, new string('x', 1000)));
        }
    }
}
