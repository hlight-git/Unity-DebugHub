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

        /// Máy đang chạy bản 4.0.0 UI Toolkit: mọi key riêng mà bản đó ghi (bong bóng, theo dõi, nhóm yêu thích, lệnh cuối, nút
        /// repeat) chuyển vào state đúng kiểu rồi bị xoá. Key thật của máy dev được giữ nguyên qua test.
        [Test]
        public void UitkKeys_MoveIntoTheState_AndAreDeleted()
        {
            var ints = new[] { ("DebugHub.EntryVisible", 1), ("DebugHub.BubbleEdge", 0), ("DebugHub.RepeatButton", 1) };
            var strings = new[]
            {
                ("DebugHub.Watches", "#Game.Player.coins"), ("DebugHub.CommandCategoryFavorites", "level\ncoin"),
                ("DebugHub.LastCommand", "level.goto 7"),
            };
            const string ALONG = "DebugHub.BubbleAlong";
            var keys = new System.Collections.Generic.List<string> { ALONG };
            foreach (var (key, _) in ints) keys.Add(key);
            foreach (var (key, _) in strings) keys.Add(key);
            var saved = new System.Collections.Generic.List<(string Key, bool Had, string Text, int Integer, float Real)>();
            foreach (var key in keys)
                saved.Add((key, PlayerPrefs.HasKey(key), PlayerPrefs.GetString(key, null), PlayerPrefs.GetInt(key, int.MinValue),
                    PlayerPrefs.GetFloat(key, float.NaN)));
            try
            {
                foreach (var (key, value) in ints) PlayerPrefs.SetInt(key, value);
                foreach (var (key, value) in strings) PlayerPrefs.SetString(key, value);
                PlayerPrefs.SetFloat(ALONG, 0.4f);
                HubStore.Reload();

                foreach (var (key, value) in ints) Assert.AreEqual(value, HubStore.GetInt(key, -1), key);
                foreach (var (key, value) in strings) Assert.AreEqual(value, HubStore.GetString(key), key);
                Assert.AreEqual(0.4f, HubStore.GetFloat(ALONG));
                foreach (var key in keys) Assert.IsFalse(PlayerPrefs.HasKey(key), $"{key} đã chuyển thì phải xoá");
            }
            finally
            {
                foreach (var (key, had, text, integer, real) in saved)
                {
                    PlayerPrefs.DeleteKey(key);
                    if (!had) continue;
                    if (text != null) PlayerPrefs.SetString(key, text);
                    else if (integer != int.MinValue) PlayerPrefs.SetInt(key, integer);
                    else PlayerPrefs.SetFloat(key, real);
                }
            }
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
