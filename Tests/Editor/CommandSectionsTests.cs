using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub.Tests
{
    /// Trang Lệnh phẳng: thứ tự mục, thu gọn nhớ theo máy, thư mục tầng hai dựng tại chỗ, dải chip, lưới hai cột trong
    /// từng mục. Luồng bấm lệnh ở CommandsFlowTests, Gần đây ở RecentsTests.
    ///
    /// P2 (uitk-mainline): mới mang phần không vẽ; test cần lớp UI còn ở `ugui-final` (xem reports/uitk-mainline/tests.csv).
    public class CommandSectionsTests
    {
        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;
        private Transform content;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            registered.Clear();
            panel = TestPanel.Build();
            content = panel.transform.Find("Window/Scroll View/Viewport/Content");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var node in registered) DebugHub.Remove(node);
            registered.Clear();
            TestPanel.Destroy(panel);
            prefs.Restore();
        }

        private ActionNode Add(string path, int priority = 0)
        {
            var node = DebugHub.Add(null, path, "d", () => { }).Priority(priority);
            registered.Add(node);
            return node;
        }

        /// Hai gốc cùng có thư mục con trùng tên: tên nhóm ghi kèm gốc cho khỏi lẫn.
        [Test]
        public void SameSubfolderNameUnderTwoRoots_GetsTheRootInItsTitle()
        {
            Add("secq1.Coin.add");
            Add("secq2.Coin.add");

            var titles = CommandsPage.Groups().ConvertAll(group => group.Title);

            CollectionAssert.Contains(titles, "secq1 › Coin");
            CollectionAssert.Contains(titles, "secq2 › Coin");
        }

    }
}
