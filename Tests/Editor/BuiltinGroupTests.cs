using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hlight.Debug.Hub.Tests
{
    /// Lệnh có sẵn của hub trên trang chủ: tên tiếng Việt (Label) mà path giữ nguyên, một nhóm **Hệ thống** cuối trang (PlayerPrefs,
    /// SDK ở Nâng cao), Tua nhanh có +1 phút / +10 phút, Tốc độ game chọn ×0.5 ×1 ×2 ×5.
    public class BuiltinGroupTests
    {
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;
        private GameObject host;
        private float scale;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            scale = Time.timeScale;
            host = new GameObject("builtin");
            host.AddComponent<BuiltinCommands>().Initialize();
            panel = TestPanel.Build();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = scale;
            Object.DestroyImmediate(host);
            TestPanel.Destroy(panel);
            prefs.Restore();
        }

        private static DebugNode NodeAt(string path)
        {
            Assert.IsTrue(DebugRegistry.Find(path, out var entry), path);
            return entry.Node;
        }

        [Test]
        public void Labels_AreVietnamese_PathsUnchanged()
        {
            Assert.AreEqual("Tốc độ game", NodeAt("time.scale").Label);
            Assert.AreEqual("Tua nhanh", NodeAt("time.skip 60 10").Label);
            Assert.AreEqual("Ô FPS", NodeAt("view.fps").Label);
            Assert.AreEqual("Đọc PlayerPrefs", NodeAt("prefs.get k").Label);
            Assert.AreEqual("Ghi PlayerPrefs (chuỗi)", NodeAt("prefs.set.str k v").Label);
            Assert.AreEqual("Ghi PlayerPrefs (số nguyên)", NodeAt("prefs.set.int k 1").Label);
            Assert.AreEqual("Ghi PlayerPrefs (số thực)", NodeAt("prefs.set.float k 1").Label);
            foreach (var path in new[] { "time.scale", "time.skip 1 2", "view.fps", "prefs.get k" })
                Assert.LessOrEqual(NodeAt(path).Description.Length, 60, path);
        }

        [Test]
        public void HomePage_HasOneSystemGroup_Last_WithAMutedTitle()
        {
            panel.ShowFromRoot(CommandsPage.Root());

            var ids = panel.SectionIds;
            Assert.AreEqual(CommandsPage.SYSTEM_SECTION, ids.Last());
            foreach (var old in new[] { "time", "prefs", "view", "sdk", "console", "set" })
                Assert.IsFalse(ids.Contains(old), $"không còn nhóm \"{old}\"");
            var header = TestPanel.SectionHeaderRow(panel, CommandsPage.SYSTEM_SECTION).label.text;
            StringAssert.Contains($"<color={Palette.MUTED}>Hệ thống</color>", header);

            var labels = TestPanel.SectionLabels(panel, CommandsPage.SYSTEM_SECTION).Select(TestPanel.Plain).ToList();
            StringAssert.StartsWith("Tốc độ game", labels[0]);
            StringAssert.StartsWith("Tua nhanh", labels[1]);
            StringAssert.StartsWith("Ô FPS", labels[2]);
            StringAssert.Contains("Nâng cao (", labels[3]);
            Assert.AreEqual(4, labels.Count, "PlayerPrefs / SDK nằm trong Nâng cao, thu gọn");
        }

        [Test]
        public void TimeSkip_HasMinutePresets_AndSaneDefaults()
        {
            panel.ShowFromRoot(CommandsPage.Root());
            var row = TestPanel.SectionRows(panel, CommandsPage.SYSTEM_SECTION)
                .First(r => TestPanel.Plain(r.label.text).StartsWith("Tua nhanh"));

            Assert.IsTrue(row.TryGetComponent<ChipStrip>(out var strip));
            Assert.AreEqual("+1 phút", strip.TextOf(0).text);
            Assert.AreEqual("+10 phút", strip.TextOf(1).text);
            Assert.AreEqual("60", row.Inline.Args[0].text);
            Assert.AreEqual("10", row.Inline.Args[1].text);
        }

        [Test]
        public void TimeScale_IsAChoice_AndTheCommandLineTakesAnyNumber()
        {
            panel.ShowFromRoot(CommandsPage.Root());
            var row = TestPanel.SectionRows(panel, CommandsPage.SYSTEM_SECTION)
                .First(r => TestPanel.Plain(r.label.text).StartsWith("Tốc độ game"));
            Assert.AreEqual(4, row.Inline.SegmentCount);

            row.Inline.Segments[2].onClick.Invoke();
            Assert.AreEqual(2f, Time.timeScale);

            Assert.IsTrue(DebugHub.Execute("time.scale 0.25"));
            Assert.AreEqual(0.25f, Time.timeScale);
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("không phải tốc độ"));
            Assert.IsFalse(DebugHub.Execute("time.scale abc", out _));
            Assert.AreEqual(0.25f, Time.timeScale);

            panel.Refresh();
            StringAssert.Contains("×0.25", TestPanel.SectionHeaderRow(panel, CommandsPage.SYSTEM_SECTION).label.text,
                "tóm tắt của nhóm");
        }

        [Test]
        public void Palette_FindsBuiltins_ByVietnameseName()
        {
            var items = PaletteSearch.Build("tốc độ", null);
            Assert.IsTrue(items.Exists(item => item.Entry != null && item.Entry.Path == "time.scale"));
        }
    }
}
