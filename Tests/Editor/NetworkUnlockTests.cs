using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Hlight.Debug.Hub.Tests
{
    /// Vào trang hợp lệ như bản 2.x: mở khoá ngầm, bong bóng chờ cử chỉ (lắc / 4 góc) mới hiện.
    public class NetworkUnlockTests
    {
        private const BindingFlags PRIVATE = BindingFlags.NonPublic | BindingFlags.Instance;
        private DebugHubPanel panel;
        private DebugHub hub;
        private bool hadUnlock, hadEntry;
        private string savedUnlock;
        private int savedEntry;

        [SetUp]
        public void SetUp()
        {
            hadUnlock = HubStore.HasKey(HubAccess.UNLOCK_KEY);
            savedUnlock = HubStore.GetString(HubAccess.UNLOCK_KEY);
            hadEntry = HubStore.HasKey(DebugHub.ENTRY_VISIBLE_KEY);
            savedEntry = HubStore.GetInt(DebugHub.ENTRY_VISIBLE_KEY);
            HubStore.DeleteKey(HubAccess.UNLOCK_KEY);
            HubStore.DeleteKey(DebugHub.ENTRY_VISIBLE_KEY);
            LogRecorder.Reset();
            panel = TestPanel.Build();
            hub = panel.transform.root.GetComponentInChildren<DebugHub>(true);
        }

        [TearDown]
        public void TearDown()
        {
            TestPanel.Destroy(panel);
            LogRecorder.Reset();
            if (hadUnlock) HubStore.SetString(HubAccess.UNLOCK_KEY, savedUnlock);
            else HubStore.DeleteKey(HubAccess.UNLOCK_KEY);
            Restore(DebugHub.ENTRY_VISIBLE_KEY, hadEntry, savedEntry);
        }

        private static void Restore(string key, bool had, int value)
        {
            if (had) HubStore.SetInt(key, value);
            else HubStore.DeleteKey(key);
        }

        private void Set(string field, object value) => typeof(DebugHub).GetField(field, PRIVATE).SetValue(hub, value);
        private object Get(string field) => typeof(DebugHub).GetField(field, PRIVATE).GetValue(hub);
        private void Matched() => typeof(DebugHub).GetMethod("OnNetworkMatched", PRIVATE).Invoke(hub, null);

        [Test]
        public void Match_UnlocksSilently_WithoutPoppingTheBubble()
        {
            Matched();
            Assert.IsTrue(HubAccess.ReadUnlocked());
            Assert.IsTrue(LogRecorder.Recording, "mở khoá là bắt đầu ghi log");
            // Không kiểm entry.Activating: Awake không chắc chạy trong EditMode nên Visible không làm gì, assert đó không
            // bao giờ đỏ. Bong bóng tự hiện thì phải đi qua RememberEntry(true) — PlayerPrefs bắt được.
            Assert.AreNotEqual(1, HubStore.GetInt(DebugHub.ENTRY_VISIBLE_KEY), "bong bóng chờ cử chỉ, phiên sau cũng không tự hiện");
        }

        /// Ô password đang mở = người dùng vừa làm cử chỉ: khớp thì đóng ô, như gõ đúng password.
        [Test]
        public void Match_WhileThePasswordBoxIsOpen_ClosesIt()
        {
            var input = hub.PasswordField;
            input.Show(true);
            Set("askingPassword", true);

            Matched();
            Assert.IsTrue(HubAccess.ReadUnlocked());
            Assert.IsFalse(input.Shown());
            Assert.IsFalse((bool)Get("askingPassword"));
        }

        /// Scene của bản cũ còn password chữ: vẫn mở được, và đổi sang hash thì chữ biến mất mà password vẫn đúng.
        [Test]
        public void LegacyPassword_StillMatches_ThenMigratesToAHash()
        {
            Set("passwordHash", "");
            Set("password", "old-secret");
            Assert.IsTrue(hub.PasswordMatches("old-secret"));
            Assert.IsFalse(hub.PasswordMatches("old"));

            Assert.IsTrue(hub.MigrateLegacyPassword());
            Assert.AreEqual(string.Empty, Get("password"));
            Assert.IsTrue(HubPassword.IsHash((string)Get("passwordHash")));
            Assert.IsTrue(hub.PasswordMatches("old-secret"));
            Assert.IsFalse(hub.MigrateLegacyPassword(), "không còn gì để đổi");
        }

        /// Enter với password sai: viền ô đỏ một nhịp rồi ô đóng, không có chữ nào (chưa mở khoá: không xác nhận cho người lạ đây là
        /// cửa có mật khẩu); rời ô lần nữa (ẩn ô bắn FocusOut) cũng không chốt lần hai.
        [Test]
        public void WrongPassword_ClosesTheBox_WithoutShowingAnything()
        {
            hub.SetPassword("right");
            var input = hub.PasswordField;
            input.Show(true);
            Set("askingPassword", true);
            input.value = "sai-chac-chan";
            using (var enter = UnityEngine.UIElements.KeyDownEvent.GetPooled('\n', KeyCode.Return, EventModifiers.None))
            {
                enter.target = input;
                input.SendEvent(enter);
            }
            Assert.IsTrue(input.ClassListContains(DebugHub.WRONG_CLASS), "viền đỏ một nhịp");
            Assert.AreEqual(string.Empty, input.value, "chữ đã gõ bị xoá ngay");
            Assert.IsFalse((bool)Get("askingPassword"));
            hub.FinishWrongFlash();
            Assert.IsFalse(input.Shown(), "hết nhịp thì ô đóng");
            Assert.IsFalse(input.ClassListContains(DebugHub.WRONG_CLASS));
            Assert.IsTrue(string.IsNullOrEmpty(panel.LastResult), "không hiện dòng kết quả khi chưa mở khoá");
        }

        /// Ô mở lại cho lượt gõ mới trong lúc viền đỏ của lượt trước còn chờ: lượt cũ không đóng ô mới.
        [Test]
        public void WrongPasswordFlash_DoesNotCloseABoxOpenedAgain()
        {
            hub.SetPassword("right");
            var input = hub.PasswordField;
            input.Show(true);
            Set("askingPassword", true);
            input.value = "sai";
            using (var enter = UnityEngine.UIElements.KeyDownEvent.GetPooled('\n', KeyCode.Return, EventModifiers.None))
            {
                enter.target = input;
                input.SendEvent(enter);
            }
            var stale = (int)Get("wrongFlash");
            hub.ShowPassword();
            Set("askingPassword", true);
            hub.FinishWrongFlash(stale);
            Assert.IsTrue(input.Shown(), "lượt viền đỏ cũ không đóng ô mới");
            Assert.IsFalse(input.ClassListContains(DebugHub.WRONG_CLASS));
        }
    }
}
