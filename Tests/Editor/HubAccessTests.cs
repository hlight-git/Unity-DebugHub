using NUnit.Framework;
using UnityEngine;

namespace Hlight.Debug.Hub.Tests
{
    public class HubAccessTests
    {
        private bool hadKey, hadLegacy;
        private string savedValue;
        private int savedLegacy;

        [SetUp]
        public void SetUp()
        {
            hadKey = PlayerPrefs.HasKey(HubAccess.UNLOCK_KEY);
            savedValue = PlayerPrefs.GetString(HubAccess.UNLOCK_KEY);
            hadLegacy = PlayerPrefs.HasKey(HubAccess.LEGACY_UNLOCK_KEY);
            savedLegacy = PlayerPrefs.GetInt(HubAccess.LEGACY_UNLOCK_KEY);
            PlayerPrefs.DeleteKey(HubAccess.UNLOCK_KEY);
            PlayerPrefs.DeleteKey(HubAccess.LEGACY_UNLOCK_KEY);
            HubAccess.Device = () => "device-a";
            HubAccess.Version = () => "1.0.0";
        }

        [TearDown]
        public void TearDown()
        {
            HubAccess.Device = () => SystemInfo.deviceUniqueIdentifier;
            HubAccess.Version = () => Application.version;
            if (hadKey) PlayerPrefs.SetString(HubAccess.UNLOCK_KEY, savedValue);
            else PlayerPrefs.DeleteKey(HubAccess.UNLOCK_KEY);
            if (hadLegacy) PlayerPrefs.SetInt(HubAccess.LEGACY_UNLOCK_KEY, savedLegacy);
            else PlayerPrefs.DeleteKey(HubAccess.LEGACY_UNLOCK_KEY);
        }

        [Test]
        public void Unlock_IsRemembered_OnThisDeviceAndVersion()
        {
            Assert.IsFalse(HubAccess.ReadUnlocked());
            HubAccess.SaveUnlocked();
            Assert.IsTrue(HubAccess.ReadUnlocked());
        }

        /// Mở khoá được ở bản trước không mở được bản sau: lên version là phải mở khoá lại.
        [Test]
        public void NewVersion_LocksAgain()
        {
            HubAccess.SaveUnlocked();
            HubAccess.Version = () => "1.0.1";
            Assert.IsFalse(HubAccess.ReadUnlocked());
        }

        /// Chép PlayerPrefs của máy đã mở khoá sang máy khác không mở được.
        [Test]
        public void OtherDevice_IsNotUnlocked_ByACopiedValue()
        {
            HubAccess.SaveUnlocked();
            HubAccess.Device = () => "device-b";
            Assert.IsFalse(HubAccess.ReadUnlocked());
        }

        /// Cờ của bản cũ (số 2, sửa tay được) không còn mở hub, và bị dọn khi đọc.
        [Test]
        public void LegacyFlag_IsNotTrusted_AndIsRemoved()
        {
            PlayerPrefs.SetInt(HubAccess.LEGACY_UNLOCK_KEY, 2);
            Assert.IsFalse(HubAccess.ReadUnlocked());
            Assert.IsFalse(PlayerPrefs.HasKey(HubAccess.LEGACY_UNLOCK_KEY));
        }

        /// Giá trị đoán được (số, chuỗi tuỳ ý) không phải chữ ký.
        [Test]
        public void GuessedValue_IsNotUnlocked()
        {
            PlayerPrefs.SetString(HubAccess.UNLOCK_KEY, "2");
            Assert.IsFalse(HubAccess.ReadUnlocked());
        }

        [Test]
        public void Token_DependsOnDeviceAndVersion()
        {
            var token = HubAccess.Token("d", "1");
            Assert.AreEqual(token, HubAccess.Token("d", "1"));
            Assert.AreNotEqual(token, HubAccess.Token("d", "2"));
            Assert.AreNotEqual(token, HubAccess.Token("e", "1"));
            Assert.AreEqual(64, token.Length);
        }

        /// App Tester có thể tự cài (installing) hoặc nhờ trình cài hệ thống (initiating).
        [Test]
        public void AppTester_MatchesEitherField()
        {
            Assert.IsTrue(InstallSource.IsAppTester(InstallSource.APP_TESTER, "com.google.android.packageinstaller"));
            Assert.IsTrue(InstallSource.IsAppTester(null, InstallSource.APP_TESTER));
            Assert.IsFalse(InstallSource.IsAppTester("com.android.vending", "com.android.vending"));
            Assert.IsFalse(InstallSource.IsAppTester(null, null));
        }

        [Test]
        public void Editor_IsInternal()
        {
            Assert.IsTrue(InstallSource.IsInternal);
        }

        /// Editor không phải hỏi hệ thống: bản async trả ngay (máy thật mới đợi khung đầu và hỏi trên thread riêng).
        [Test]
        public void Editor_IsInternalAsync_CompletesAtOnce()
        {
            var awaiter = InstallSource.IsInternalAsync().GetAwaiter();
            Assert.IsTrue(awaiter.IsCompleted);
            Assert.IsTrue(awaiter.GetResult());
        }
    }

    public class HubPasswordTests
    {
        [Test]
        public void Hash_MatchesOnlyTheSamePassword()
        {
            var stored = HubPassword.Hash("s3cret", iterations: 10);
            Assert.IsTrue(HubPassword.Matches(stored, "s3cret"));
            Assert.IsFalse(HubPassword.Matches(stored, "s3cre"));
            Assert.IsFalse(HubPassword.Matches(stored, "S3cret"));
            Assert.IsFalse(HubPassword.Matches(stored, ""));
            StringAssert.DoesNotContain("s3cret", stored);
        }

        /// Salt ngẫu nhiên: cùng password, hai lần hash khác nhau (bảng tra sẵn vô dụng).
        [Test]
        public void Hash_IsSalted()
        {
            Assert.AreNotEqual(HubPassword.Hash("abc", 10), HubPassword.Hash("abc", 10));
        }

        [Test]
        public void EmptyPassword_HashesToEmpty_AndNeverMatches()
        {
            Assert.AreEqual(string.Empty, HubPassword.Hash(""));
            Assert.IsFalse(HubPassword.Matches("", "x"));
            Assert.IsFalse(HubPassword.Matches("không phải hash", "x"));
            Assert.IsFalse(HubPassword.IsHash("không phải hash"));
        }

        /// Vector chuẩn PBKDF2-HMAC-SHA256 (RFC 7914 §11): "passwd" / "salt", 1 vòng.
        [Test]
        public void Derive_MatchesTheRfcVector()
        {
            var bytes = HubPassword.Derive("passwd", System.Text.Encoding.UTF8.GetBytes("salt"), 1);
            StringAssert.StartsWith("55ac046e56e3089fec1691c22544b605", HubPassword.Hex(bytes));
        }
    }
}
