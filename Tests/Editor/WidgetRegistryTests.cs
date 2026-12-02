using System;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Hlight.Debug.Hub.Tests
{
    /// Thứ tự chọn widget (spec ⑥ §2): khai báo trên node > Register<T> > mặc định của hub.
    public class WidgetRegistryTests
    {
        private DebugHubPanel panel;
        private GameObject owner;

        private sealed class Marker { }

        private sealed class MarkerWidget : DebugWidget
        {
            public override VisualElement Create() => new Label("marker") { name = "Marker" };
        }

        [SetUp]
        public void SetUp()
        {
            panel = TestPanel.Build();
            owner = new GameObject("widget-owner");
        }

        [TearDown]
        public void TearDown()
        {
            TestPanel.Destroy(panel);
            Object.DestroyImmediate(owner);
            WidgetRegistry.Set(typeof(Marker), null);
            WidgetRegistry.Set(typeof(Color), null);
            WidgetRegistry.Set(typeof(string), null);
        }

        private static void Render(DebugHubPanel page, DebugNode node) => NodeRenderer.Render(page, node, (_, _) => { });

        [Test]
        public void RegisteredType_UsesTheWidget_InsteadOfTheDefaultRow()
        {
            DebugHub.Register<Marker>(_ => new MarkerWidget());
            panel.Show(new DebugPage("p", page => Render(page, Node.Value("m", () => new Marker()))));

            var row = TestPanel.Rows(panel)[0];
            Assert.IsTrue(row.ClassListContains("row--widget"));
            Assert.IsNotNull(row.Q<Label>("Marker"));
            Assert.IsNotNull(row.more, "vẫn có … (copy, ghim)");
        }

        /// Enter Play Mode không reload domain giữ nguyên static: đăng ký của lần Play trước trỏ vào code đã chết. Như
        /// DebugRegistry, bảng được xoá ở SubsystemRegistration.
        [Test]
        public void ResetStatics_ClearsTheRegisteredTypes()
        {
            DebugHub.Register<Marker>(_ => new MarkerWidget());
            Assert.IsTrue(WidgetRegistry.TryGet(typeof(Marker), out _));

            typeof(WidgetRegistry).GetMethod("ResetStatics", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);

            Assert.IsFalse(WidgetRegistry.TryGet(typeof(Marker), out _));
        }

        /// Widget dựng sẵn đăng ký theo kiểu: hub gọi lại factory mỗi nhịp để nó nhận node mới. Factory ném ở nhịp sau thì
        /// row thành dòng lỗi, log một lần, hub thôi gọi — cùng luật lỗi như Create/Update.
        [Test]
        public void RegisteredBuiltIn_FactoryThrowsOnALaterTick_RowIsAnError_LoggedOnce()
        {
            var calls = 0;
            DebugHub.Register<Marker>(_ =>
            {
                if (++calls > 1) throw new InvalidOperationException("adopt boom");
                return new StatusWidget(() => Status.Good("ok"));
            });
            LogAssert.Expect(LogType.Exception, new Regex("adopt boom"));
            panel.Show(new DebugPage("p", page => Render(page, Node.Value("m", () => new Marker())), live: true));

            for (var i = 0; i < 3; i++) panel.Refresh();

            StringAssert.Contains("adopt boom", TestPanel.LabelsOf(panel)[0]);
            Assert.AreEqual(2, calls, "lỗi rồi hub thôi gọi factory");
        }

        [Test]
        public void Choice_StaysAChoice_EvenWhenItsTypeIsRegistered()
        {
            DebugHub.Register<string>(_ => new MarkerWidget());
            panel.Show(new DebugPage("p", page =>
                Render(page, Node.Choice("c", () => "a", _ => { }, () => new[] { "a", "b" }))));

            // Hai lựa chọn: nút chọn trong row (P3b); nhiều hơn bốn thì vẫn là row chọn — cả hai đều không phải widget của Register.
            var row = TestPanel.Rows(panel)[0];
            Assert.IsTrue(row.Inline != null && row.Inline.SegmentCount == 2, "Node.Choice khai báo rõ: thắng Register");
            Assert.IsNull(row.widgetContent);
        }

        [Test]
        public void Color_DefaultRowHasASwatch_RegisterColorReplacesIt()
        {
            var red = new Color(1f, 0f, 0f, 1f);
            panel.Show(new DebugPage("p", page =>
            {
                Render(page, Node.Value("đọc", () => red));
                Render(page, Node.Value("sửa", () => red, _ => { }));
            }));
            TestPanel.Layout(panel);

            foreach (var row in TestPanel.Rows(panel))
            {
                var swatch = row.Q("Swatch");
                Assert.IsNotNull(swatch, row.label.text);
                var color = swatch.resolvedStyle.backgroundColor;
                Assert.AreEqual(1f, color.r, 0.01f);
                Assert.AreEqual(0f, color.g, 0.01f);
            }
            Assert.IsNotNull(TestPanel.Rows(panel)[1].input, "sửa được: vẫn là ô nhập");

            DebugHub.Register<Color>(_ => new MarkerWidget());
            panel.Refresh();
            Assert.IsNull(TestPanel.Rows(panel)[0].Q("Swatch"));
            Assert.IsTrue(TestPanel.Rows(panel)[0].ClassListContains("row--widget"));
        }

        [Test]
        public void AddWidget_RendersFromTheRegistry_OwnsItsPath_AndCannotRun()
        {
            var node = DebugHub.AddWidget(owner, "zz.widget.probe", "mô tả", () => new MarkerWidget());
            Assert.AreEqual("probe", node.Label);
            Assert.AreEqual("cmd:zz.widget.probe#widget", node.Key, "không rơi vào nhánh #text của node chữ");

            panel.Show(new DebugPage("p", page => Render(page, node)));
            Assert.IsTrue(TestPanel.Rows(panel)[0].ClassListContains("row--widget"));

            Assert.IsFalse(DebugHub.Execute("zz.widget.probe", out var message));
            StringAssert.Contains("chỉ để xem", message);

            LogAssert.Expect(LogType.Error, new Regex("zz.widget.probe"));
            DebugHub.Add(owner, "zz.widget.probe", "trùng path", () => { });
        }
    }
}
