using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Spec ⑦: Refresh vá row tại chỗ khi cấu trúc trang không đổi, dựng lại toàn bộ khi đổi.
    public class LivePatchTests
    {
        private DebugHubPanel panel;

        [SetUp]
        public void SetUp() => panel = TestPanel.Build();

        [TearDown]
        public void TearDown() => TestPanel.Destroy(panel);

        private static DebugPage Page(Action<DebugHubPanel> build) => new("p", build, live: true);

        [Test]
        public void SameStructure_KeepsEveryRow_AndUpdatesTheirText()
        {
            var n = 1;
            panel.ShowFromRoot(Page(p =>
            {
                p.AddText($"đếm {n}");
                p.AddButton("Nút", () => { }, $"mô tả {n}");
                p.AddNavigation("Thư mục", new DebugPage("x", _ => { }), null, n.ToString());
                p.AddCopyRow("Giá trị", $"v{n}");
            }));
            var before = TestPanel.Rows(panel).ToArray();

            n = 2;
            panel.Refresh();

            var after = TestPanel.Rows(panel);
            Assert.AreEqual(before.Length, after.Count);
            for (var i = 0; i < before.Length; i++) Assert.AreSame(before[i], after[i], $"row {i} phải là row cũ");
            StringAssert.Contains("đếm 2", after[0].label.text);
            StringAssert.Contains("mô tả 2", after[1].label.text);
            Assert.AreEqual("2", after[2].detail.text);
            StringAssert.Contains("v2", after[3].detail.text);
            Assert.AreEqual(1, panel.PatchCount);
        }

        [Test]
        public void PatchedRows_RunTheNewestCallbacks()
        {
            var pass = 1;
            var log = new List<string>();
            panel.ShowFromRoot(Page(p =>
            {
                var mine = pass;
                p.AddButton("Nút", () => log.Add("nút " + mine));
                p.AddAction("Chạy", () => log.Add("chạy " + mine));
                p.AddCopyRow("Copy", "giá trị " + mine);
                p.AddChoice("Chọn", new[] { "a", "b" }, mine == 1 ? "a" : "b", value => log.Add($"chọn {value} {mine}"));
            }));

            pass = 2;
            panel.Refresh();
            Assert.AreEqual(1, panel.PatchCount, "nhãn gốc không đổi: vá được dù giá trị trong nhãn của row chọn đổi");

            var rows = TestPanel.Rows(panel);
            TestPanel.Click(rows[0].button);
            TestPanel.Click(rows[1].button);
            CollectionAssert.AreEqual(new[] { "nút 2", "chạy 2" }, log);

            var saved = GUIUtility.systemCopyBuffer;
            try
            {
                TestPanel.Click(rows[2].button);
                Assert.AreEqual("giá trị 2", GUIUtility.systemCopyBuffer);
            }
            finally { GUIUtility.systemCopyBuffer = saved; }

            StringAssert.Contains("b", rows[3].label.text);
            TestPanel.Click(rows[3].button);
            Assert.AreEqual(2, panel.StackDepth, "mở trang chọn của lượt mới");
            TestPanel.ClickRowContaining(panel, "a");
            CollectionAssert.Contains(log, "chọn a 2");
        }

        [Test]
        public void StructureChange_FallsBackToAFullRebuild()
        {
            var count = 2;
            var tail = true;
            var copy = false;
            panel.ShowFromRoot(Page(p =>
            {
                for (var i = 0; i < count; i++) p.AddButton($"Nút {i}", () => { });
                if (!tail) return;
                if (copy) p.AddCopyRow("X", "1");
                else p.AddButton("X", () => { });
            }));

            count = 3;
            panel.Refresh();
            CollectionAssert.AreEqual(new[] { "Nút 0", "Nút 1", "Nút 2", "X" }, TestPanel.LabelsOf(panel));

            tail = false;
            panel.Refresh();
            CollectionAssert.AreEqual(new[] { "Nút 0", "Nút 1", "Nút 2" }, TestPanel.LabelsOf(panel), "trang ngắn lại");

            tail = true;
            copy = true;
            panel.Refresh();
            Assert.IsNotNull(TestPanel.Rows(panel)[3].detail, "đổi loại row cùng nhãn: dựng lại ra row copy");
            Assert.AreEqual(0, panel.PatchCount);
        }

        [Test]
        public void PageStopsShowingTheBar_FooterHides()
        {
            var bar = true;
            panel.ShowFromRoot(Page(p =>
            {
                p.AddButton("Nút", () => { });
                if (bar) p.ShowBar("‹", null, "Chạy", () => { }, "›", null);
            }));
            var footer = (DebugHubBar)TestPanel.Field(panel, "footer");
            Assert.IsTrue(footer.Root.Shown());

            bar = false;
            panel.Refresh();

            Assert.AreEqual(1, panel.PatchCount);
            Assert.IsFalse(footer.Root.Shown());
        }

        [Test]
        public void PageThrowsWhilePatching_ShowsTheErrorRow_LoggedOnce()
        {
            var boom = false;
            panel.ShowFromRoot(Page(p =>
            {
                p.AddButton("Nút", () => { });
                if (boom) throw new InvalidOperationException("patch boom");
            }));

            boom = true;
            LogAssert.Expect(LogType.Exception, new Regex("patch boom"));
            for (var i = 0; i < 3; i++) panel.Refresh();

            StringAssert.Contains("patch boom", TestPanel.LabelsOf(panel).Last());
        }
    }
}
