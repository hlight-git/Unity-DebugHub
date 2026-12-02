using NUnit.Framework;
using UnityEngine;

namespace Hlight.Debug.Hub.Tests
{
    /// Một key PlayerPrefs cho mọi trạng thái của hub; key riêng của bản cũ chuyển vào rồi bị xoá.
    public class HubStoreTests
    {
        private bool hadState;
        private string savedState;

        [SetUp]
        public void SetUp()
        {
            hadState = PlayerPrefs.HasKey(HubStore.STATE_KEY);
            savedState = PlayerPrefs.GetString(HubStore.STATE_KEY, string.Empty);
            PlayerPrefs.DeleteKey(HubStore.STATE_KEY);
            HubStore.Reload();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var key in new[] { "DebugHub.Pins", "DebugHub.Scale", "DebugHub.PinDock" }) PlayerPrefs.DeleteKey(key);
            if (hadState) PlayerPrefs.SetString(HubStore.STATE_KEY, savedState);
            else PlayerPrefs.DeleteKey(HubStore.STATE_KEY);
            HubStore.Reload();
        }

        /// Luật kiểu như PlayerPrefs: đọc sai kiểu ra mặc định; số thực giữ đúng giá trị qua JSON.
        [Test]
        public void Types_BehaveLikePlayerPrefs()
        {
            HubStore.SetString("t.s", "a\nb");
            HubStore.SetInt("t.i", -7);
            HubStore.SetFloat("t.f", 1.25f);

            HubStore.Reload();
            Assert.AreEqual("a\nb", HubStore.GetString("t.s"));
            Assert.AreEqual(-7, HubStore.GetInt("t.i"));
            Assert.AreEqual(1.25f, HubStore.GetFloat("t.f"));
            Assert.AreEqual(5, HubStore.GetInt("t.s", 5), "đọc chuỗi bằng GetInt ra mặc định");
            Assert.AreEqual("x", HubStore.GetString("t.i", "x"));
            Assert.IsTrue(HubStore.HasKey("t.f"));

            HubStore.DeleteKey("t.f");
            Assert.IsFalse(HubStore.HasKey("t.f"));
        }

        /// Mọi thứ nằm trong đúng một key PlayerPrefs; không tạo key riêng nào.
        [Test]
        public void EverythingLives_UnderOneKey()
        {
            HubStore.SetString("DebugHub.Pins", "coin.add");
            Assert.IsTrue(PlayerPrefs.HasKey(HubStore.STATE_KEY));
            Assert.IsFalse(PlayerPrefs.HasKey("DebugHub.Pins"));
            StringAssert.Contains("coin.add", PlayerPrefs.GetString(HubStore.STATE_KEY));
        }

        /// Máy có key riêng của bản cũ: lần đọc đầu chuyển vào state (đúng kiểu) rồi xoá key cũ.
        [Test]
        public void LegacyKeys_MoveIntoTheState_AndAreDeleted()
        {
            PlayerPrefs.SetString("DebugHub.Pins", "level.goto 25");
            PlayerPrefs.SetFloat("DebugHub.Scale", 1.3f);
            PlayerPrefs.SetInt("DebugHub.PinDock", 0);
            HubStore.Reload();

            Assert.AreEqual("level.goto 25", HubStore.GetString("DebugHub.Pins"));
            Assert.AreEqual(1.3f, HubStore.GetFloat("DebugHub.Scale"));
            Assert.AreEqual(0, HubStore.GetInt("DebugHub.PinDock", 1));
            Assert.IsFalse(PlayerPrefs.HasKey("DebugHub.Pins"));
            Assert.IsFalse(PlayerPrefs.HasKey("DebugHub.Scale"));
            Assert.IsFalse(PlayerPrefs.HasKey("DebugHub.PinDock"));
            StringAssert.Contains("level.goto 25", PlayerPrefs.GetString(HubStore.STATE_KEY));
        }

        /// State hỏng (sửa tay, ghi dở): bắt đầu lại từ trống, không ném.
        [Test]
        public void BrokenState_StartsEmpty()
        {
            PlayerPrefs.SetString(HubStore.STATE_KEY, "{không phải json");
            HubStore.Reload();
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("hỏng"));
            Assert.AreEqual("d", HubStore.GetString("DebugHub.Pins", "d"));
        }
    }
}
