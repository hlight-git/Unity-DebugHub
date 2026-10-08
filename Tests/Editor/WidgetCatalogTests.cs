using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Widget dựng sẵn (spec ⑥ §4).
    public class WidgetCatalogTests
    {
        private DebugHubPanel panel;

        [SetUp]
        public void SetUp() => panel = TestPanel.Build();

        [TearDown]
        public void TearDown() => TestPanel.Destroy(panel);

        private static void Render(DebugHubPanel page, DebugNode node) => NodeRenderer.Render(page, node, (_, _) => { });

        private static DebugPage Live(params DebugNode[] nodes) =>
            new("live", page => { foreach (var node in nodes) Render(page, node); }, live: true);

        [Test]
        public void Status_ShowsEscapedTextAndLevelClass_AndFollowsTheData()
        {
            var status = Status.Good("đã nhận");
            panel.Show(Live(Node.Status("Remote", () => status)));
            var root = TestPanel.Rows(panel)[0].Q(className: "widget-status");
            var text = root.Q<Label>(className: "widget-status__text");
            Assert.AreEqual(LogText.Escape("đã nhận"), text.text);
            Assert.IsTrue(root.ClassListContains("widget-status--good"));

            status = Status.Warn("<chưa có>");
            panel.Refresh();

            Assert.IsTrue(root.ClassListContains("widget-status--warn"));
            Assert.IsFalse(root.ClassListContains("widget-status--good"));
            Assert.AreEqual(LogText.Escape("<chưa có>"), text.text, "chữ là dữ liệu: qua Escape");
        }

        [Test]
        public void Status_WarnColor_ComesFromTheTheme()
        {
            var probe = AssetDatabase.LoadAssetAtPath<StyleSheet>("Packages/com.hlight.debug-hub/Tests/Editor/Fixtures/ThemeProbe.uss");
            typeof(HubDocument).GetField("themeOverride", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(panel.GetComponentInParent<HubDocument>(true), probe);
            panel.Show(Live(Node.Status("s", () => Status.Warn("w"))));
            TestPanel.Layout(panel);

            var dot = TestPanel.Rows(panel)[0].Q(className: "widget-status__dot");
            var color = dot.resolvedStyle.backgroundColor;
            Assert.AreEqual(0f, color.r, 0.01f, "--hub-warn #00FF00 (r)");
            Assert.AreEqual(1f, color.g, 0.01f, "--hub-warn #00FF00 (g)");
            Assert.AreEqual(0f, color.b, 0.01f, "--hub-warn #00FF00 (b)");
        }

        [Test]
        public void Progress_FillsByRatio_EmptyWhenMaxIsZero()
        {
            var value = (3f, 5f);
            panel.Show(Live(Node.Progress("Khay", () => value)));
            var fill = TestPanel.Rows(panel)[0].Q(className: "widget-progress__fill");
            var text = TestPanel.Rows(panel)[0].Q<Label>(className: "widget-progress__text");
            Assert.AreEqual(LengthUnit.Percent, fill.style.width.value.unit);
            Assert.AreEqual(60f, fill.style.width.value.value, 0.01f);
            Assert.AreEqual("3 / 5", text.text);

            value = (2f, 0f);
            panel.Refresh();

            Assert.AreEqual(Length.Percent(0f), fill.style.width.value);
            Assert.AreEqual("2 / 0", text.text);
        }

        [Test]
        public void Bars_ScaleToTheLargest_CapAt12_WithARemainderLine()
        {
            var items = new List<(string label, float value)>();
            for (var i = 0; i < 15; i++) items.Add(($"Cỡ {i}", i == 2 ? 10f : 5f));
            items[3] = ("âm", -4f);
            panel.Show(Live(Node.Bars("Cỡ quả", () => items)));

            List<VisualElement> Visible() => TestPanel.Rows(panel)[0].Query(className: "widget-bars__line")
                .Where(line => line.Shown()).ToList();
            Length Width(VisualElement line) => line.Q(className: "widget-bars__bar").style.width.value;
            var more = TestPanel.Rows(panel)[0].Q<Label>(className: "widget-bars__more");

            var lines = Visible();
            Assert.AreEqual(BarsWidget.MaxLines, lines.Count);
            Assert.AreEqual(Length.Percent(100f), Width(lines[2]), "số lớn nhất là thanh đầy");
            Assert.AreEqual(Length.Percent(50f), Width(lines[0]));
            Assert.AreEqual(Length.Percent(0f), Width(lines[3]), "số âm coi như 0");
            Assert.IsTrue(more.Shown());
            Assert.AreEqual("… còn 3", more.text);

            items.RemoveRange(4, 11);
            panel.Refresh();

            Assert.AreEqual(4, Visible().Count, "ít mục hơn: ẩn bớt hàng, không dựng lại");
            Assert.IsFalse(more.Shown());
        }
    }
}
