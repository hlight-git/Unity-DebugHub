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

        /// Node con của folder Live là node mới mỗi nhịp, mang getter đóng băng dữ liệu lúc dựng node: widget giữ qua nhịp
        /// phải nhận getter mới, không thì chữ đứng im ở dữ liệu lượt đầu.
        [Test]
        public void Status_FollowsTheNewNodesGetter_EachTick_WithoutRecreating()
        {
            var counter = 0;
            panel.Show(new DebugPage("live", page =>
            {
                var snapshot = counter;
                Render(page, Node.Status("S", () => Status.Good(snapshot.ToString())));
            }, live: true));
            var root = TestPanel.Rows(panel)[0].Q(className: "widget-status");
            var text = root.Q<Label>(className: "widget-status__text");
            Assert.AreEqual(LogText.Escape("0"), text.text);

            counter = 7;
            panel.Refresh();

            Assert.AreSame(root, TestPanel.Rows(panel)[0].Q(className: "widget-status"), "không Create lại");
            Assert.AreEqual(LogText.Escape("7"), text.text);
        }

        [Test]
        public void ProgressBarsAndSlider_FollowTheNewNodeEachTick()
        {
            var counter = 1;
            var sets = new List<(int snapshot, float value)>();
            panel.Show(new DebugPage("live", page =>
            {
                var snapshot = counter;
                Render(page, Node.Progress("P", () => (snapshot, 10f)));
                Render(page, Node.Bars("B", () => new List<(string label, float value)> { ("a", snapshot) }));
                Render(page, Node.Slider("S", () => snapshot, v => sets.Add((snapshot, v)), 0f, snapshot * 10f));
            }, live: true));
            var rows = TestPanel.Rows(panel);
            var progress = rows[0].Q<Label>(className: "widget-progress__text");
            var bar = rows[1].Q<Label>(className: "widget-bars__value");
            var slider = rows[2].Q<Slider>();
            Assert.AreEqual("1 / 10", progress.text);
            Assert.AreEqual(10f, slider.highValue);

            counter = 3;
            panel.Refresh();

            Assert.AreEqual("3 / 10", progress.text);
            Assert.AreEqual("3", bar.text);
            Assert.AreEqual(30f, slider.highValue, "min/max của node mới");
            Assert.AreEqual(3f, slider.value);
            TestPanel.Click(rows[2].Q<Button>("Number"));
            TestPanel.Submit(rows[2].Q<TextField>("Edit"), "9");
            CollectionAssert.AreEqual(new[] { (3, 9f) }, sets, "set của node mới, kẹp theo max mới");
        }

        [Test]
        public void DefaultStatus_ReadsAsOff()
        {
            Assert.AreEqual(StatusLevel.Off, default(Status).Level);
        }

        /// Chạm Status phải sống qua nhịp Live: Clickable giữ pointer lúc nhấn nên LiveRefreshPaused bỏ lượt dựng lại
        /// giữa lúc nhấn và nhả; ClickEvent trần thì mất cú bấm nếu nhịp rơi vào giữa.
        [Test]
        public void Status_TapCopiesTheText_HoldingThePointer_AndEmptyTextCopiesNothing()
        {
            var saved = GUIUtility.systemCopyBuffer;
            try
            {
                var status = Status.Good("đã nhận");
                panel.Show(Live(Node.Status("Remote", () => status)));
                TestPanel.Layout(panel);
                TestPanel.Layout(panel);
                var root = TestPanel.Rows(panel)[0].Q(className: "widget-status");
                GUIUtility.systemCopyBuffer = "sentinel";

                TestPanel.Mouse(root, EventType.MouseDown, root.worldBound.center);
                Assert.IsTrue(panel.LiveRefreshPaused, "đang nhấn Status: nhịp Live bỏ lượt");
                TestPanel.Mouse(root, EventType.MouseUp, root.worldBound.center);
                Assert.IsFalse(panel.LiveRefreshPaused);
                Assert.AreEqual("đã nhận", GUIUtility.systemCopyBuffer);

                status = Status.Off("");
                panel.Refresh();
                GUIUtility.systemCopyBuffer = "sentinel";
                TestPanel.Mouse(root, EventType.MouseDown, root.worldBound.center);
                TestPanel.Mouse(root, EventType.MouseUp, root.worldBound.center);
                Assert.AreEqual("sentinel", GUIUtility.systemCopyBuffer, "chữ rỗng: không copy");
            }
            finally
            {
                GUIUtility.systemCopyBuffer = saved;
            }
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

        [Test]
        public void Slider_SetsOnlyOnRelease_TypingSetsClamped()
        {
            var value = 1f;
            var sets = new List<float>();
            panel.Show(Live(Node.Slider("Tốc độ", () => value, v => { sets.Add(v); value = v; }, 0f, 3f)));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);
            var slider = TestPanel.Rows(panel)[0].Q<Slider>();
            Assert.AreEqual(1f, slider.value);

            var dragger = slider.Q(className: BaseSlider<float>.draggerUssClassName);
            TestPanel.Mouse(dragger, EventType.MouseDown, dragger.worldBound.center);
            slider.value = 2f;   // đang kéo
            Assert.IsTrue(panel.LiveRefreshPaused, "đang kéo: nhịp Live bỏ qua (Task 1)");
            Assert.IsEmpty(sets, "chưa thả thì chưa set");
            TestPanel.Mouse(dragger, EventType.MouseUp, dragger.worldBound.center);
            CollectionAssert.AreEqual(new[] { 2f }, sets, "thả tay: set đúng một lần");

            var row = TestPanel.Rows(panel)[0];
            TestPanel.Click(row.Q<Button>("Number"));
            var field = row.Q<TextField>("Edit");
            Assert.IsTrue(field.Shown());
            TestPanel.Submit(field, "9");
            CollectionAssert.AreEqual(new[] { 2f, 3f }, sets, "gõ số: kẹp vào [min, max]");
        }

        /// live: `set` theo từng lần đổi trong lúc kéo; thả tay không gửi lại giá trị đã gửi.
        [Test]
        public void Slider_Live_SetsWhileDragging_NotAgainOnRelease()
        {
            var value = 1f;
            var sets = new List<float>();
            panel.Show(Live(Node.Slider("Tốc độ", () => value, v => { sets.Add(v); value = v; }, 0f, 3f, 0f, live: true)));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);
            var slider = TestPanel.Rows(panel)[0].Q<Slider>();
            var dragger = slider.Q(className: BaseSlider<float>.draggerUssClassName);

            TestPanel.Mouse(dragger, EventType.MouseDown, dragger.worldBound.center);
            slider.value = 2f;
            slider.value = 2.5f;
            CollectionAssert.AreEqual(new[] { 2f, 2.5f }, sets, "đang kéo: set mỗi lần đổi");
            TestPanel.Mouse(dragger, EventType.MouseUp, dragger.worldBound.center);
            CollectionAssert.AreEqual(new[] { 2f, 2.5f }, sets, "thả tay: không gửi lại");

            slider.value = 0.5f;   // không kéo (Live vá / code đổi): không set
            CollectionAssert.AreEqual(new[] { 2f, 2.5f }, sets);
        }

        [Test]
        public void Slider_TypedNonFiniteNumbers_AreRejected()
        {
            var sets = new List<float>();
            panel.Show(Live(Node.Slider("Tốc độ", () => 1f, sets.Add, 0f, 3f)));
            var row = TestPanel.Rows(panel)[0];

            foreach (var text in new[] { "NaN", "Infinity", "-Infinity" })
            {
                TestPanel.Click(row.Q<Button>("Number"));
                TestPanel.Submit(row.Q<TextField>("Edit"), text);
            }

            Assert.IsEmpty(sets, "NaN / vô cực không thành giá trị");
            Assert.IsTrue(row.Q<Button>("Number").Shown(), "ô gõ đã đóng lại");
        }

        /// Nhấn nút phải / giữa không phải cú kéo của slider: Dragger chỉ nhận nút trái, nên cờ dragging cũng chỉ bật cho nút
        /// trái — không thì nhả ra là `set` với giá trị chưa ai kéo.
        [Test]
        public void Slider_NonPrimaryPress_IsNotADrag_SoNothingIsSet()
        {
            var sets = new List<float>();
            panel.Show(Live(Node.Slider("Tốc độ", () => 1f, sets.Add, 0f, 3f)));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);
            var slider = TestPanel.Rows(panel)[0].Q<Slider>();
            var dragger = slider.Q(className: BaseSlider<float>.draggerUssClassName);
            var at = dragger.worldBound.center;

            using (var down = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = at, button = 1 }))
                TestPanel.SendMouse(dragger, down);
            slider.value = 2f;
            using (var up = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, mousePosition = at, button = 1 }))
                TestPanel.SendMouse(dragger, up);

            Assert.IsEmpty(sets);
        }

        [Test]
        public void DraggingTheSlider_DoesNotScrollThePage()
        {
            panel.ShowFromRoot(new DebugPage("dài", page =>
            {
                Render(page, Node.Slider("Tốc độ", () => 1f, _ => { }, 0f, 3f));
                for (var i = 0; i < 40; i++) page.AddButton($"Lệnh {i}", () => { });
            }));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);
            var dragger = TestPanel.Rows(panel)[0].Q<Slider>().Q(className: BaseSlider<float>.draggerUssClassName);
            var start = dragger.worldBound.center;

            TestPanel.Mouse(dragger, EventType.MouseDown, start);
            TestPanel.Mouse(dragger, EventType.MouseDrag, start + new Vector2(0f, -30f));
            TestPanel.Mouse(dragger, EventType.MouseDrag, start + new Vector2(0f, -330f));
            TestPanel.Mouse(dragger, EventType.MouseUp, start + new Vector2(0f, -330f));

            Assert.AreEqual(0f, TestPanel.ScrollOf(panel).scrollOffset.y, 0.5f, "hub-drag: vùng cuộn không giành cú kéo");
        }
    }
}
