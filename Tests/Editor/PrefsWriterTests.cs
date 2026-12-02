using System;
using NUnit.Framework;
using UnityEngine;

namespace Hlight.Debug.Hub.Tests
{
    /// `prefs.set key value kiểu`: một lệnh ghi cho mọi kiểu, người dùng chọn kiểu.
    ///
    /// P2 (uitk-mainline): mới mang phần không vẽ; test cần lớp UI còn ở `ugui-final` (xem reports/uitk-mainline/tests.csv).
    public class PrefsWriterTests
    {
        private const string KEY = "DebugHub.Tests.PrefsWriter";

        [SetUp] public void SetUp() => PlayerPrefs.DeleteKey(KEY);
        [TearDown] public void TearDown() => PlayerPrefs.DeleteKey(KEY);

        [Test]
        public void KindOf_ReadsTheStoredType_EvenWhenTheValueEqualsADefault()
        {
            Assert.AreEqual(PrefsWriter.Kind.None, PrefsWriter.KindOf(KEY));
            PlayerPrefs.SetInt(KEY, 0);
            Assert.AreEqual(PrefsWriter.Kind.Int, PrefsWriter.KindOf(KEY));
            PlayerPrefs.SetFloat(KEY, 1f);
            Assert.AreEqual(PrefsWriter.Kind.Float, PrefsWriter.KindOf(KEY));
            PlayerPrefs.SetString(KEY, "1");
            Assert.AreEqual(PrefsWriter.Kind.String, PrefsWriter.KindOf(KEY));
            // Chuỗi ≤ 3 ký tự: Windows lưu 4 byte, GetInt đọc ra số — vẫn phải là chuỗi.
            PlayerPrefs.SetString(KEY, "abc");
            Assert.AreEqual(PrefsWriter.Kind.String, PrefsWriter.KindOf(KEY));
            PlayerPrefs.SetString(KEY, string.Empty);
            Assert.AreEqual(PrefsWriter.Kind.String, PrefsWriter.KindOf(KEY));
        }

        [Test]
        public void Write_UsesTheChosenType()
        {
            PrefsWriter.Write(KEY, "42", PrefsType.Int);
            Assert.AreEqual(42, PlayerPrefs.GetInt(KEY));

            PrefsWriter.Write(KEY, "1,5", PrefsType.Float);
            Assert.AreEqual(1.5f, PlayerPrefs.GetFloat(KEY), 0.0001f);

            PrefsWriter.Write(KEY, "42", PrefsType.String);
            Assert.AreEqual("42", PlayerPrefs.GetString(KEY), "chữ trông như số vẫn ghi chuỗi khi chọn String");
        }

        /// Đổi kiểu của key đang có: vẫn ghi (người dùng đã chọn), nhưng báo kiểu cũ — lý do hay gặp của "ghi rồi mà game không thấy".
        [Test]
        public void Write_ReportsATypeChange()
        {
            PlayerPrefs.SetString(KEY, "abc");
            StringAssert.Contains("trước là String", PrefsWriter.Write(KEY, "5", PrefsType.Int));
            StringAssert.DoesNotContain("Đổi kiểu", PrefsWriter.Write(KEY, "6", PrefsType.Int));
        }

        [Test]
        public void Write_RefusesTextForANumberType_AndAnEmptyKey()
        {
            PlayerPrefs.SetInt(KEY, 7);
            Assert.Throws<ArgumentException>(() => PrefsWriter.Write(KEY, "abc", PrefsType.Int));
            Assert.Throws<ArgumentException>(() => PrefsWriter.Write(KEY, "abc", PrefsType.Float));
            Assert.AreEqual(7, PlayerPrefs.GetInt(KEY), "không ghi gì");
            Assert.Throws<ArgumentException>(() => PrefsWriter.Write(string.Empty, "1", PrefsType.String));
        }

    }
}
