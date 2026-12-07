using NUnit.Framework;

namespace Hlight.Debug.Hub.Tests
{
    /// Một chỗ giữ trạng thái trong RAM: ReloadPrefs làm mọi kho đọc lại HubStore, Reset bỏ cả model log.
    public class HubStateTests
    {
        private PrefsSnapshot prefs;

        [SetUp]
        public void SetUp() => prefs = PrefsSnapshot.CommandPage();

        [TearDown]
        public void TearDown() => prefs.Restore();

        [Test]
        public void ReloadPrefs_EveryStoreRereadsHubStore_TheLogModelStays()
        {
            Assert.IsFalse(ResultLine.All, "điều kiện đầu: mặc định Lỗi");
            Assert.IsFalse(PinDock.Collapsed);
            var log = LogModel.Shared;

            // Ghi thẳng vào HubStore, bỏ qua kho: bản trong RAM còn cũ cho tới khi đọc lại.
            HubStore.SetString(ResultLine.KEY, ResultLine.ALL);
            HubStore.SetInt(PinDock.COLLAPSED_KEY, 1);
            HubStore.SetString(OpenGroup.KEY, "nhóm");
            Assert.IsFalse(ResultLine.All);

            HubState.ReloadPrefs();

            Assert.IsTrue(ResultLine.All);
            Assert.IsTrue(PinDock.Collapsed);
            Assert.IsTrue(OpenGroup.Is("NHÓM"));
            Assert.AreSame(log, LogModel.Shared);
        }

        [Test]
        public void Reset_GivesAFreshLogModel()
        {
            var log = LogModel.Shared;
            var before = HubState.Current;
            try
            {
                HubState.Reset();
                Assert.AreNotSame(log, LogModel.Shared);
            }
            finally
            {
                // Trả lại trạng thái của các test khác trong cùng lượt (HubSheet.Assume của PrefsSnapshot nằm trong bản cũ).
                typeof(HubState).GetProperty(nameof(HubState.Current), System.Reflection.BindingFlags.Static |
                    System.Reflection.BindingFlags.NonPublic)!.SetValue(null, before);
            }
        }
    }
}
