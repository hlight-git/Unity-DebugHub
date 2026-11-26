using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace Hlight.Debug.Hub.Tests
{
    /// Mô tả và phần phụ của row: dòng phụ một dòng (Gọn) / tối đa hai dòng (Thoáng) cắt `…`, tooltip mô tả đầy đủ sau 0,45 s rê
    /// chuột, dòng đầu của menu giữ dòng, nút `…` chỉ hiện khi rê / chọn bằng phím ở Gọn.
    public class RowChromeTests
    {
        private const string LONG =
            "Mô tả rất dài để thử cắt dòng: nhảy tới level đã chọn, level phải có trong bộ level đang cài, không thì báo lỗi ở dòng kết quả và không đổi gì cả.";

        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;
        private float now;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            registered.Clear();
            now = 0f;
            DebugHubPanel.Clock = () => now;
            panel = TestPanel.Build();
            // Một cột: đo dòng phụ dưới nhãn (lưới hai cột của Gọn để nhãn và mô tả chung một dòng).
            panel.GridMinWindowWidth = float.MaxValue;
        }

        [TearDown]
        public void TearDown()
        {
            DebugHubPanel.Clock = () => Time.unscaledTime;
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

        private DebugHubRow Row(string section, string name)
        {
            var row = TestPanel.SectionRows(panel, section).FirstOrDefault(r => TestPanel.Plain(r.label.text).StartsWith(name));
            Assert.IsNotNull(row, $"không thấy row \"{name}\" trong mục \"{section}\"");
            return row;
        }

        private static float Height(TMP_Text label, string text) =>
            label.GetPreferredValues(text, label.rectTransform.rect.width, 0f).y;

        private void Show(DebugHubDensity density)
        {
            panel.Density = density;
            panel.ShowFromRoot(CommandsPage.Root());
        }

        [Test]
        public void Compact_LongDescription_IsOneLine_WithEllipsis()
        {
            Track(DebugHub.Add(null, "chrome.go", LONG, () => { }).Stays());
            Track(DebugHub.Add(null, "chrome.short", "Ngắn.", () => { }).Stays());
            Show(DebugHubDensity.Compact);

            var row = Row("chrome", "go");
            var label = row.label;
            var oneLine = Height(label, "go\n<size=90%>Ặgỷ</size>");
            Assert.AreEqual(TextOverflowModes.Ellipsis, label.overflowMode);
            Assert.LessOrEqual(label.rectTransform.rect.height, oneLine + 2f, "nhãn + đúng một dòng mô tả");
            Assert.IsTrue(row.TooltipNeeded);
            Assert.AreEqual(LONG, row.Tooltip);

            Assert.IsFalse(Row("chrome", "short").TooltipNeeded, "mô tả ngắn không cần tooltip");
        }

        [Test]
        public void Comfy_LongDescription_IsAtMostTwoLines()
        {
            Track(DebugHub.Add(null, "chrome.go", LONG + " " + LONG, () => { }).Stays());
            Show(DebugHubDensity.Comfy);

            var label = Row("chrome", "go").label;
            var twoLines = Height(label, "go\n<size=90%>Ặgỷ\nẶgỷ</size>");
            Assert.AreEqual(TextOverflowModes.Ellipsis, label.overflowMode);
            Assert.LessOrEqual(label.rectTransform.rect.height, twoLines + 2f);
        }

        [Test]
        public void Tooltip_ShowsAfterTheHoverDelay_AndHidesOnExit()
        {
            Track(DebugHub.Add(null, "chrome.go", LONG, () => { }).Stays());
            Show(DebugHubDensity.Compact);
            var row = Row("chrome", "go");
            var hover = row.GetComponent<RowHover>();

            hover.Light();
            now = DebugHubPanel.TOOLTIP_DELAY - 0.1f;
            panel.TickTimers();
            Assert.IsFalse(panel.TooltipShown, "chưa đủ 0,45 s");

            now = DebugHubPanel.TOOLTIP_DELAY + 0.01f;
            panel.TickTimers();
            Assert.IsTrue(panel.TooltipShown);
            Assert.AreEqual(LONG, panel.TooltipText);

            hover.Unlight();
            Assert.IsFalse(panel.TooltipShown);

            hover.Light();
            now += 1f;
            panel.TickTimers();
            Assert.IsTrue(panel.TooltipShown);
            TestPanel.ScrollOf(panel).onValueChanged.Invoke(Vector2.zero);
            Assert.IsFalse(panel.TooltipShown, "cuộn là ẩn");
        }

        [Test]
        public void Tooltip_ShowsTheDescription_WhenShowsReplacedIt()
        {
            Track(DebugHub.Add(null, "chrome.lv", "Nhảy tới level", () => { }).Stays().Shows(() => "đang ở 12"));
            Show(DebugHubDensity.Compact);
            var row = Row("chrome", "lv");
            Assert.IsTrue(row.TooltipNeeded);

            row.GetComponent<RowHover>().Light();
            now = 1f;
            panel.TickTimers();
            Assert.AreEqual("Nhảy tới level", panel.TooltipText);
        }

        [Test]
        public void MoreButton_Compact_OnlyWhileHovered_ComfyAlways()
        {
            var count = 1;
            Track(DebugHub.AddValue(null, "chrome.count", "d", () => count, v => count = v));
            Show(DebugHubDensity.Compact);
            var row = Row("chrome", "count");

            Assert.IsTrue(row.MoreOnHover);
            Assert.IsFalse(row.more.gameObject.activeSelf, "Gọn: ẩn khi không rê");
            row.GetComponent<RowHover>().Light();
            Assert.IsTrue(row.more.gameObject.activeSelf);
            row.GetComponent<RowHover>().Unlight();
            Assert.IsFalse(row.more.gameObject.activeSelf);

            panel.FocusRow(row);
            Assert.IsTrue(row.more.gameObject.activeSelf, "chọn bằng phím cũng hiện");

            Show(DebugHubDensity.Comfy);
            row = Row("chrome", "count");
            Assert.IsFalse(row.MoreOnHover);
            Assert.IsTrue(row.more.gameObject.activeSelf, "Thoáng như cũ");
        }

        [Test]
        public void PinMenu_StartsWithTheFullDescription()
        {
            Track(DebugHub.Add(null, "chrome.go", LONG, () => { }).Stays());
            Show(DebugHubDensity.Comfy);
            Assert.IsTrue(DebugRegistry.Find("chrome.go", out var entry));

            panel.OpenPinMenu(PinTarget.Live(entry, "go"));

            var first = TestPanel.Rows(panel).First(r => r && r.gameObject.activeSelf);
            StringAssert.Contains(LONG, first.label.text);
            Assert.IsTrue(first.button == null || first.button.onClick.GetPersistentEventCount() == 0 && first.Template != null,
                "dòng chữ");
        }
    }
}
