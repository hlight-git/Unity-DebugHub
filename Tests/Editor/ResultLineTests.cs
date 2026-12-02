using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Hlight.Debug.Hub.Tests
{
    /// Dòng kết quả: khi nào hiện (lỗi luôn; chạy được thì im trừ `.Reports()` hoặc "Tất cả"; `.Silent()` không bao giờ trừ lỗi; giá trị
    /// gán không in), cài đặt `Lỗi` / `Tất cả` và công tắc ở `⋯`, không chặn chạm, không bấm được, chỗ đứng cạnh bong bóng và
    /// vị trí dự phòng, thời gian tự ẩn.
    ///
    /// P2 (uitk-mainline): mới mang phần không vẽ; test cần lớp UI còn ở `ugui-final` (xem reports/uitk-mainline/tests.csv).
    public class ResultLineTests
    {
        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            ResultLine.Unload();
            panel = TestPanel.Build();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var node in registered) DebugHub.Remove(node);
            registered.Clear();
            TestPanel.Destroy(panel);
            prefs.Restore();
        }

        private T Track<T>(T node) where T : DebugNode
        {
            registered.Add(node);
            return node;
        }

        private string Text => TestPanel.ToastOf(panel).GetComponentInChildren<TMP_Text>(true).text;

        /// Chạy lệnh đã đăng ký ở <paramref name="path"/> như bấm row (CommandsPage.RunNow).
        private void Run(string path, params string[] values)
        {
            var line = values.Length == 0 ? path : $"{path} {string.Join(" ", values)}";
            Assert.IsTrue(DebugRegistry.Find(line, out var entry), line);
            CommandsPage.RunNow(panel, entry, values);
        }

        #region Rule

        #endregion

        #region Setting

        [Test]
        public void Mode_IsRemembered_AndDefaultsToErrors()
        {
            Assert.AreEqual(ResultLine.ERRORS, ResultLine.Mode);
            Assert.IsFalse(ResultLine.All);

            ResultLine.Mode = ResultLine.ALL;
            Assert.AreEqual("Tất cả", HubStore.GetString(ResultLine.KEY));

            ResultLine.Unload();
            Assert.IsTrue(ResultLine.All, "đọc lại từ PlayerPrefs");

            ResultLine.Mode = ResultLine.ERRORS;
            Assert.AreEqual("Lỗi", HubStore.GetString(ResultLine.KEY));
        }

        #endregion

        #region Line

        #endregion
    }
}
