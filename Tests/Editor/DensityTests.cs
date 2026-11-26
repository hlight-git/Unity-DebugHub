using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub.Tests
{
    /// Mật độ Gọn / Thoáng: tự chọn, lưu, row hẹp, lưới hai cột ở Gọn, đổi mật độ giữ stack.
    public class DensityTests
    {
        private DebugHubPanel panel;
        private Transform content;
        private bool hadSaved;
        private string saved;

        [SetUp]
        public void SetUp()
        {
            hadSaved = PlayerPrefs.HasKey(HubDensity.KEY);
            saved = PlayerPrefs.GetString(HubDensity.KEY, string.Empty);
            HubDensity.Unload();
            panel = TestPanel.Build();
            // Canvas EditMode theo cỡ Game view: lưới hai cột ở đây không phụ thuộc bề rộng (có test riêng cho ngưỡng).
            panel.GridMinWindowWidth = 0f;
            content = panel.transform.Find("Window/Scroll View/Viewport/Content");
            Assert.IsNotNull(content, "Content transform not found at expected path");
        }

        [TearDown]
        public void TearDown()
        {
            TestPanel.Destroy(panel);
            if (hadSaved) PlayerPrefs.SetString(HubDensity.KEY, saved);
            else PlayerPrefs.DeleteKey(HubDensity.KEY);
            HubDensity.Unload();
        }

        #region Tự chọn và lưu

        [TestCase(false, false, "", "", ExpectedResult = DebugHubDensity.Compact)]   // Editor, PC, Mac
        [TestCase(true, false, "samsung SM-A055F", "Mali-G52", ExpectedResult = DebugHubDensity.Comfy)]
        [TestCase(true, true, "samsung SM-A055F", "Mali-G52", ExpectedResult = DebugHubDensity.Compact)] // cắm chuột
        [TestCase(true, false, "Google sdk_gphone64_x86_64", "Android Emulator OpenGL ES Translator (Google SwiftShader)",
            ExpectedResult = DebugHubDensity.Compact)]                                                  // máy ảo Android Studio
        [TestCase(true, false, "samsung SM-S908N", "NVIDIA GeForce GTX 1650/PCIe/SSE2",
            ExpectedResult = DebugHubDensity.Compact)]                                                  // giả lập giữ tên máy thật
        [TestCase(true, false, "NVIDIA SHIELD Android TV", "NVIDIA Tegra X1", ExpectedResult = DebugHubDensity.Comfy)]
        [TestCase(true, false, null, null, ExpectedResult = DebugHubDensity.Comfy)]
        public DebugHubDensity AutoPick_ByPointerAndEmulatorMarkers(bool mobile, bool mouse, string model, string gpu) =>
            HubDensity.AutoPick(mobile, mouse, model, gpu);

        [TestCase("Comfy", ExpectedResult = DebugHubDensity.Comfy)]
        [TestCase("Compact", ExpectedResult = DebugHubDensity.Compact)]
        [TestCase("", ExpectedResult = DebugHubDensity.Compact)]       // chưa chọn tay: đoán
        [TestCase("Huge", ExpectedResult = DebugHubDensity.Compact)]   // bản lưu hỏng: đoán
        [TestCase("7", ExpectedResult = DebugHubDensity.Compact)]      // số ngoài enum: đoán
        public DebugHubDensity Resolve_SavedChoiceWins_OtherwiseAutoPick(string stored) =>
            HubDensity.Resolve(stored, () => DebugHubDensity.Compact);

        [Test]
        public void Setting_Persists_AndRaisesChangedOnlyWhenItChanges()
        {
            DebugHub.Density = DebugHubDensity.Comfy;
            var seen = new List<DebugHubDensity>();
            void Record(DebugHubDensity value) => seen.Add(value);
            DebugHub.DensityChanged += Record;
            try
            {
                DebugHub.Density = DebugHubDensity.Compact;
                DebugHub.Density = DebugHubDensity.Compact;
                CollectionAssert.AreEqual(new[] { DebugHubDensity.Compact }, seen);
                Assert.AreEqual("Compact", PlayerPrefs.GetString(HubDensity.KEY));

                HubDensity.Unload();
                Assert.AreEqual(DebugHubDensity.Compact, DebugHub.Density, "mở app lại đọc đúng bản đã chọn");
            }
            finally { DebugHub.DensityChanged -= Record; }
        }

        #endregion

        #region Row hẹp

        [Test]
        public void Narrow_IsRunNowActionsAndWritableBools_Only()
        {
            Assert.IsTrue(NodeRenderer.IsNarrow(Node.Action("run", () => { })));
            Assert.IsTrue(NodeRenderer.IsNarrow(Node.Value("flag", () => true, v => { })));

            Assert.IsFalse(NodeRenderer.IsNarrow(new ActionNode
                { Label = "take", Parameters = new[] { new DebugParameter("amount", typeof(int)) } }));
            Assert.IsFalse(NodeRenderer.IsNarrow(new ActionNode { Label = "wait", Awaitable = true }));
            Assert.IsFalse(NodeRenderer.IsNarrow(Node.Value<bool>("readonly", () => true, null)));
            Assert.IsFalse(NodeRenderer.IsNarrow(Node.Value("number", () => 1, v => { })));
            Assert.IsFalse(NodeRenderer.IsNarrow(Node.Value("mode", () => DebugHubDensity.Comfy, v => { })));
            Assert.IsFalse(NodeRenderer.IsNarrow(Node.Choice("to", () => "a", v => { }, () => new[] { "a" })));
            Assert.IsFalse(NodeRenderer.IsNarrow(Node.Folder("folder", () => new DebugNode[0])));
            Assert.IsFalse(NodeRenderer.IsNarrow(Node.Text("text")));
        }

        #endregion

        #region Lưới hai cột

        [Test]
        public void Compact_PairsConsecutiveNarrowRows_OnAGridPage()
        {
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(GridPage());

            var a = Row("a");
            var b = Row("b");
            var c = Row("c");
            var d = Row("d");
            var e = Row("e");
            var f = Row("f");

            Assert.AreNotEqual(content, a.transform.parent, "a, b liền nhau và đều hẹp: chung một hàng");
            Assert.AreEqual(a.transform.parent, b.transform.parent);
            Assert.AreNotEqual(content, c.transform.parent, "hai switch liền nhau: chung một hàng");
            Assert.AreEqual(c.transform.parent, d.transform.parent);
            Assert.AreNotEqual(a.transform.parent, c.transform.parent);
            Assert.AreEqual(content, e.transform.parent, "ô số là row rộng");
            Assert.AreEqual(content, f.transform.parent, "row hẹp lẻ giữ cả chiều ngang");

            Assert.Less(a.transform.parent.GetSiblingIndex(), c.transform.parent.GetSiblingIndex());
            Assert.Less(c.transform.parent.GetSiblingIndex(), e.transform.GetSiblingIndex());
            Assert.Less(e.transform.GetSiblingIndex(), f.transform.GetSiblingIndex());

            var width = ((RectTransform)a.transform).rect.width;
            Assert.AreEqual(width, ((RectTransform)b.transform).rect.width, 1f, "hai cột bằng nhau bất kể chữ");
            Assert.Less(width, ((RectTransform)content).rect.width * 0.6f);
            Assert.Greater(width, ((RectTransform)content).rect.width * 0.4f);
            var pair = (RectTransform)a.transform.parent;
            Assert.AreEqual(((RectTransform)a.transform).rect.height, pair.rect.height, 0.5f, "hàng cao bằng row");
        }

        [Test]
        public void Compact_WindowNarrowerThanTwoColumns_KeepsOneColumn()
        {
            panel.GridMinWindowWidth = float.MaxValue;
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(GridPage());

            foreach (var row in TestPanel.Rows(panel)) Assert.AreEqual(content, row.transform.parent);
            Assert.AreEqual(TextWrappingModes.Normal, Row("a").label.textWrappingMode, "một cột: mô tả xuống dòng như Thoáng");
        }

        [Test]
        public void Compact_GridThreshold_IsReadOnEachRebuild()
        {
            panel.GridMinWindowWidth = float.MaxValue;
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(GridPage());
            Assert.AreEqual(content, Row("a").transform.parent);

            panel.GridMinWindowWidth = 0f;
            panel.Refresh();
            Assert.AreNotEqual(content, Row("a").transform.parent);
        }

        [Test]
        public void Comfy_KeepsOneColumn()
        {
            panel.ShowFromRoot(GridPage());

            Assert.AreEqual(DebugHubDensity.Comfy, panel.Density, "panel dựng riêng mặc định giữ hình prefab");
            foreach (var row in TestPanel.Rows(panel)) Assert.AreEqual(content, row.transform.parent);
        }

        [Test]
        public void Compact_PagesThatAreNotGrids_AndSearchResults_KeepOneColumn()
        {
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(new DebugPage("form", p => RenderAll(p, Node.Action("a", () => { }), Node.Action("b", () => { }))));
            foreach (var row in TestPanel.Rows(panel)) Assert.AreEqual(content, row.transform.parent);

            panel.ShowFromRoot(GridPage());
            panel.Query = "x";
            Assert.Greater(TestPanel.Rows(panel).Count, 1);
            foreach (var row in TestPanel.Rows(panel)) Assert.AreEqual(content, row.transform.parent);
        }

        /// Nửa chiều ngang: tên dài cắt `…` trên một dòng, không wrap làm hàng cao lệch với row bên cạnh.
        [Test]
        public void Compact_NarrowLabel_IsOneLineWithEllipsis_AndKeepsTheRowHeight()
        {
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(new DebugPage("cmd", p => RenderAll(p,
                Node.Action("a very long command name that cannot fit in half a row at all", () => { },
                    "and a description that is even longer than the name, so it would wrap twice"),
                Node.Action("short", () => { })), grid: true));

            var rows = TestPanel.Rows(panel);
            Assert.AreEqual(rows[0].transform.parent, rows[1].transform.parent);
            Assert.AreEqual(TextWrappingModes.NoWrap, rows[0].label.textWrappingMode);
            Assert.AreEqual(TextOverflowModes.Ellipsis, rows[0].label.overflowMode);
            StringAssert.DoesNotContain("\n", rows[0].label.text, "description chung dòng với tên");
            Assert.AreEqual(((RectTransform)rows[1].transform).rect.height, ((RectTransform)rows[0].transform).rect.height,
                0.5f);
        }

        /// Đổi mật độ lúc đang ở sâu ba tầng: vẫn ba tầng, trang trên cùng dựng lại theo mật độ mới; row về pool không mang
        /// theo cột / một dòng của Gọn.
        [Test]
        public void SwitchingDensity_KeepsTheStack_AndRebuildsTheCurrentPage()
        {
            panel.ShowFromRoot(new DebugPage("root", p => RenderAll(p, Node.Action("r1", () => { }), Node.Action("r2", () => { })),
                grid: true));
            panel.Push(new DebugPage("child", p => RenderAll(p, Node.Action("c1", () => { }), Node.Action("c2", () => { })),
                grid: true));
            panel.Push(GridPage());
            Assert.AreEqual(3, panel.StackDepth);

            panel.Density = DebugHubDensity.Compact;
            Assert.AreEqual(3, panel.StackDepth);
            Assert.AreNotEqual(content, Row("a").transform.parent, "trang đang xem dựng lại thành lưới");

            panel.Density = DebugHubDensity.Comfy;
            Assert.AreEqual(3, panel.StackDepth);
            var template = (DebugHubRow)TestPanel.Field(panel, "buttonTemplate");
            var a = Row("a");
            Assert.AreEqual(content, a.transform.parent);
            Assert.AreEqual(template.label.textWrappingMode, a.label.textWrappingMode);
            var element = a.GetComponent<LayoutElement>();
            var source = template.GetComponent<LayoutElement>();
            Assert.AreEqual(source.preferredWidth, element.preferredWidth);
            Assert.AreEqual(source.minWidth, element.minWidth);

            panel.Pop();
            CollectionAssert.AreEqual(new[] { "c1", "c2" }, TestPanel.LabelsOf(panel));
        }

        /// Trang Commands (cây lệnh) là trang lưới.
        [Test]
        public void CommandFolder_IsAGrid()
        {
            var one = DebugHub.Add(null, "densitytest.one", "d", () => { });
            var two = DebugHub.Add(null, "densitytest.two", "d", () => { });
            try
            {
                panel.Density = DebugHubDensity.Compact;
                panel.ShowFromRoot(CommandsPage.Folder(new[] { "densitytest" }, "densitytest"));

                var rows = TestPanel.Rows(panel);
                Assert.AreEqual(2, rows.Count);
                Assert.AreNotEqual(content, rows[0].transform.parent);
                Assert.AreEqual(rows[0].transform.parent, rows[1].transform.parent);
            }
            finally
            {
                DebugHub.Remove(one);
                DebugHub.Remove(two);
            }
        }

        #endregion

        #region Hover

        [Test]
        public void Hover_LightsRowsInCompact_AndIsOffInComfy()
        {
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(GridPage());
            var row = Row("a");
            var hover = row.GetComponent<RowHover>();
            Assert.IsNotNull(hover);
            Assert.IsTrue(hover.enabled);
            var background = row.GetComponent<Image>();
            var normal = background.color;

            hover.Light();
            Assert.AreNotEqual(normal, background.color);
            hover.Unlight();
            Assert.AreEqual(normal, background.color);

            panel.Density = DebugHubDensity.Comfy;
            foreach (var spawned in TestPanel.Rows(panel))
            {
                var component = spawned.GetComponent<RowHover>();
                Assert.IsTrue(component == null || !component.enabled, "ngón tay: không hover (sáng kẹt sau khi chạm)");
            }
        }

        #endregion

        /// a, b: lệnh chạy ngay; c, d: switch; e: ô số (rộng); f: lệnh chạy ngay lẻ.
        private static DebugPage GridPage()
        {
            var nodes = new DebugNode[]
            {
                Node.Action("a", () => { }),
                Node.Action("b", () => { }),
                Node.Value("c", () => true, v => { }),
                Node.Value("d", () => false, v => { }),
                Node.Value("e", () => 1, v => { }),
                Node.Action("f", () => { }),
            };
            return new DebugPage("cmd", p => RenderAll(p, nodes),
                (p, _) => RenderAll(p, nodes),
                grid: true);
        }

        private static void RenderAll(DebugHubPanel page, params DebugNode[] nodes)
        {
            foreach (var node in nodes) NodeRenderer.Render(page, node, (_, _) => { });
        }

        private DebugHubRow Row(string label)
        {
            var row = TestPanel.Rows(panel).FirstOrDefault(r => r.label && r.label.text == label);
            Assert.IsNotNull(row, $"không thấy row \"{label}\"");
            return row;
        }
    }
}
