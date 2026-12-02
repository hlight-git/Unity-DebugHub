using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Mật độ Gọn / Thoáng: tự chọn, lưu, row hẹp, lưới hai cột ở Gọn, đổi mật độ giữ stack (P3d); hover ở RowChromeTests. Xem
    /// reports/uitk-mainline/tests.csv.
    ///
    /// P3c (uitk-mainline): lưới viết lại từ bản uGUI — hàng hai cột là element "Pair" (TestPanel.PairOf) thay Transform cha; một dòng
    /// cắt `…` đọc resolvedStyle của nhãn (nowrap + text-overflow) thay TMP textWrappingMode / overflowMode.
    public class DensityTests
    {
        private bool hadSaved;
        private string saved;
        private DebugHubPanel panel;

        [SetUp]
        public void SetUp()
        {
            hadSaved = HubStore.HasKey(HubDensity.KEY);
            saved = HubStore.GetString(HubDensity.KEY, string.Empty);
            HubDensity.Unload();
            panel = TestPanel.Build();
            // Bề ngang của panel EditMode theo Game view: lưới hai cột ở đây không phụ thuộc bề rộng (có test riêng cho ngưỡng).
            panel.GridMinWindowWidth = 0f;
        }

        [TearDown]
        public void TearDown()
        {
            TestPanel.Destroy(panel);
            if (hadSaved) HubStore.SetString(HubDensity.KEY, saved);
            else HubStore.DeleteKey(HubDensity.KEY);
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
                Assert.AreEqual("Compact", HubStore.GetString(HubDensity.KEY));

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

            Assert.IsNotNull(TestPanel.PairOf(a), "a, b liền nhau và đều hẹp: chung một hàng");
            Assert.AreEqual(TestPanel.PairOf(a), TestPanel.PairOf(b));
            Assert.IsNotNull(TestPanel.PairOf(c), "hai switch liền nhau: chung một hàng");
            Assert.AreEqual(TestPanel.PairOf(c), TestPanel.PairOf(d));
            Assert.AreNotEqual(TestPanel.PairOf(a), TestPanel.PairOf(c));
            Assert.IsNull(TestPanel.PairOf(e), "ô số là row rộng");
            Assert.IsNull(TestPanel.PairOf(f), "row hẹp lẻ giữ cả chiều ngang");

            var content = TestPanel.ScrollOf(panel).contentContainer;
            Assert.Less(content.IndexOf(TestPanel.PairOf(a)), content.IndexOf(TestPanel.PairOf(c)));
            Assert.Less(content.IndexOf(TestPanel.PairOf(c)), content.IndexOf(e));
            Assert.Less(content.IndexOf(e), content.IndexOf(f));

            TestPanel.Layout(panel);
            var width = a.layout.width;
            Assert.AreEqual(width, b.layout.width, 1f, "hai cột bằng nhau bất kể chữ");
            Assert.Less(width, content.layout.width * 0.6f);
            Assert.Greater(width, content.layout.width * 0.4f);
            Assert.AreEqual(a.layout.height, b.layout.height, 0.5f, "hai row của hàng cao bằng nhau");
            Assert.AreEqual(a.layout.y, b.layout.y, 0.5f, "cùng một hàng");
        }

        [Test]
        public void Compact_WindowNarrowerThanTwoColumns_KeepsOneColumn()
        {
            panel.GridMinWindowWidth = float.MaxValue;
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(GridPage());

            foreach (var row in TestPanel.Rows(panel)) Assert.IsNull(TestPanel.PairOf(row));
            Assert.IsFalse(Row("a").label.ClassListContains("row__label--single"), "một cột: mô tả xuống dòng như Thoáng");
        }

        [Test]
        public void Compact_GridThreshold_IsReadOnEachRebuild()
        {
            panel.GridMinWindowWidth = float.MaxValue;
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(GridPage());
            Assert.IsNull(TestPanel.PairOf(Row("a")));

            panel.GridMinWindowWidth = 0f;
            panel.Refresh();
            Assert.IsNotNull(TestPanel.PairOf(Row("a")));
        }

        /// Ngưỡng đọc bề ngang thật của window (đơn vị panel): hẹp hơn ngưỡng thì một cột, rộng hơn thì hai.
        [Test]
        public void Compact_GridThreshold_FollowsTheMeasuredWindowWidth()
        {
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(GridPage());
            TestPanel.Layout(panel);
            var width = ((VisualElement)TestPanel.Field(panel, "window")).layout.width;
            Assume.That(width > 10f, "panel EditMode chưa có bề ngang");

            panel.GridMinWindowWidth = width + 1f;
            panel.Refresh();
            Assert.IsNull(TestPanel.PairOf(Row("a")), "hẹp hơn ngưỡng");

            panel.GridMinWindowWidth = width - 1f;
            panel.Refresh();
            Assert.IsNotNull(TestPanel.PairOf(Row("a")), "rộng hơn ngưỡng");
        }

        [Test]
        public void Comfy_KeepsOneColumn()
        {
            panel.ShowFromRoot(GridPage());

            Assert.AreEqual(DebugHubDensity.Comfy, panel.Density, "panel dựng riêng mặc định Thoáng");
            foreach (var row in TestPanel.Rows(panel)) Assert.IsNull(TestPanel.PairOf(row));
        }

        [Test]
        public void Compact_PagesThatAreNotGrids_AndSearchResults_KeepOneColumn()
        {
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(new DebugPage("form", p => RenderAll(p, Node.Action("a", () => { }), Node.Action("b", () => { }))));
            foreach (var row in TestPanel.Rows(panel)) Assert.IsNull(TestPanel.PairOf(row));

            panel.ShowFromRoot(GridPage());
            panel.Query = "x";
            Assert.Greater(TestPanel.Rows(panel).Count, 1);
            foreach (var row in TestPanel.Rows(panel)) Assert.IsNull(TestPanel.PairOf(row));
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
            Assert.IsNotNull(TestPanel.PairOf(rows[0]));
            Assert.AreEqual(TestPanel.PairOf(rows[0]), TestPanel.PairOf(rows[1]));
            TestPanel.Layout(panel);
            Assert.AreEqual(WhiteSpace.NoWrap, rows[0].label.resolvedStyle.whiteSpace);
            Assert.AreEqual(TextOverflow.Ellipsis, rows[0].label.resolvedStyle.textOverflow);
            StringAssert.DoesNotContain("\n", rows[0].label.text, "description chung dòng với tên");
            StringAssert.Contains("and a description", rows[0].label.text);
            Assert.AreEqual(rows[1].layout.height, rows[0].layout.height, 0.5f);
            Assert.AreEqual(rows[1].label.layout.height, rows[0].label.layout.height, 0.5f, "nhãn một dòng như row bên cạnh");
        }

        /// Đổi mật độ lúc đang ở sâu ba tầng: vẫn ba tầng, trang trên cùng dựng lại theo mật độ mới; về Thoáng thì row không mang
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
            Assert.IsNotNull(TestPanel.PairOf(Row("a")), "trang đang xem dựng lại thành lưới");
            Assert.IsTrue(TestPanel.WindowOf(panel).ClassListContains("hub-window--compact"));

            panel.Density = DebugHubDensity.Comfy;
            Assert.AreEqual(3, panel.StackDepth);
            var a = Row("a");
            Assert.IsNull(TestPanel.PairOf(a), "về một cột");
            Assert.IsFalse(a.label.ClassListContains("row__label--single"), "nhãn về hai dòng như Thoáng");
            Assert.IsFalse(TestPanel.WindowOf(panel).ClassListContains("hub-window--compact"));

            panel.Pop();
            CollectionAssert.AreEqual(new[] { "c1", "c2" }, TestPanel.LabelsOf(panel));
        }

        /// Trang thư mục của trang Lệnh là trang lưới.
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
                Assert.IsNotNull(TestPanel.PairOf(rows[0]));
                Assert.AreEqual(TestPanel.PairOf(rows[0]), TestPanel.PairOf(rows[1]));
            }
            finally
            {
                DebugHub.Remove(one);
                DebugHub.Remove(two);
            }
        }

        /// Trang lưới vá tại chỗ như mọi trang: lượt vá giữ nguyên cặp, không dựng lại (trang FolderNode Live).
        [Test]
        public void Compact_Grid_PatchesInPlace()
        {
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(GridPage());
            var a = Row("a");
            var pair = TestPanel.PairOf(a);
            var patches = panel.PatchCount;

            panel.Refresh();

            Assert.AreEqual(patches + 1, panel.PatchCount, "vá được");
            Assert.AreSame(a, Row("a"));
            Assert.AreSame(pair, TestPanel.PairOf(a));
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
            var row = TestPanel.Rows(panel).FirstOrDefault(r => r.label != null && r.label.text == label);
            Assert.IsNotNull(row, $"không thấy row \"{label}\"");
            return row;
        }
    }
}
