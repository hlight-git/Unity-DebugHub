using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Row giá trị chỉ đọc và row lỗi chỉ có một dòng cắt `…`: bấm là mở trang xem đủ (ValueDetailPage), Copy ở footer lấy nguyên văn.
    public class ValueDetailPageTests
    {
        private const string JSON = "{\"interLv\":7,\"interCD\":90,\"tag\":\"a{b}\\\"c\",\"list\":[1,2],\"none\":{}}";

        private DebugHubPanel panel;
        private string clipboard;

        [SetUp]
        public void SetUp()
        {
            clipboard = GUIUtility.systemCopyBuffer;
            panel = TestPanel.Build();
        }

        [TearDown]
        public void TearDown()
        {
            TestPanel.Destroy(panel);
            GUIUtility.systemCopyBuffer = clipboard;
        }

        private void ShowRoot()
        {
            panel.Show(new DebugPage("Gốc", page =>
            {
                page.AddValueRow("StringValue", JSON);
                page.AddError("BooleanValue", "ConfigValue '" + JSON + "' is not a valid boolean.");
            }));
        }

        private string Body() => string.Join("\n", TestPanel.LabelsOf(panel).Select(TestPanel.Plain));

        private Button Footer(string name)
        {
            var footer = TestPanel.Find<VisualElement>(panel, "Footer");
            Assert.IsNotNull(footer);
            Assert.IsTrue(footer.Shown(), "trang xem đủ có footer");
            return footer.Q<Button>(name);
        }

        [Test]
        public void ValueRow_OpensFullValuePage_JsonIndented_CopyTakesTheRawText()
        {
            ShowRoot();
            TestPanel.Click(TestPanel.Rows(panel)[0].button);

            Assert.AreEqual(2, panel.StackDepth, "bấm row giá trị: mở trang, không copy");
            var body = Body();
            StringAssert.Contains("\"interLv\": 7", body, "JSON xuống dòng, `: ` dễ đọc");
            StringAssert.Contains("\"tag\": \"a{b}\\\"c\"", body, "ngoặc và nháy trong chuỗi giữ nguyên");
            StringAssert.Contains("\"none\": {}", body, "object rỗng giữ một dòng");
            StringAssert.Contains("JSON", TestPanel.SubtitleOf(panel));
            Assert.IsFalse(Footer("Previous").Shown(), "không có Trước / Sau");
            Assert.IsFalse(Footer("Next").Shown());

            TestPanel.Click(Footer("Primary"));
            Assert.AreEqual(JSON, GUIUtility.systemCopyBuffer, "Copy lấy nguyên văn, không thụt bậc");
        }

        [Test]
        public void ErrorRow_OpensThePage_WithTheWholeMessage()
        {
            ShowRoot();
            TestPanel.Click(TestPanel.Rows(panel)[1].button);

            Assert.AreEqual(2, panel.StackDepth, "row lỗi bấm được");
            var body = Body();
            StringAssert.Contains("is not a valid boolean.", body, "đủ cả đuôi lời lỗi");
            StringAssert.Contains("lỗi", TestPanel.SubtitleOf(panel));
            TestPanel.Click(Footer("Primary"));
            StringAssert.EndsWith("is not a valid boolean.", GUIUtility.systemCopyBuffer);
        }

        [Test]
        public void TryIndentJson_OnlyForBalancedObjectsAndArrays()
        {
            Assert.IsTrue(ValueDetailPage.TryIndentJson("[1, [2], []]", out var array));
            Assert.AreEqual("[\n    1,\n    [\n" +
                            "        2\n    ],\n" +
                            "    []\n]", array);
            Assert.IsFalse(ValueDetailPage.TryIndentJson("hello", out _));
            Assert.IsFalse(ValueDetailPage.TryIndentJson("{\"a\":1", out _), "thiếu ngoặc đóng");
            Assert.IsFalse(ValueDetailPage.TryIndentJson("{\"a\":\"}", out _), "chuỗi chưa đóng");
            Assert.IsFalse(ValueDetailPage.TryIndentJson("{]", out _), "ngoặc lệch");
        }

        [Test]
        public void Chunks_SplitLongTextByLines_AndCutOverlongLines()
        {
            var line = new string('x', ValueDetailPage.CHUNK_CHARS + 10);
            var chunks = ValueDetailPage.Chunks("a\nb\n" + line);
            Assert.AreEqual("a\nb", chunks[0]);
            Assert.AreEqual(ValueDetailPage.CHUNK_CHARS, chunks[1].Length);
            Assert.AreEqual(10, chunks[2].Length);
        }
    }
}
