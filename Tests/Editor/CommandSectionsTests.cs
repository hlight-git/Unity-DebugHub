using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub.Tests
{
    /// Trang Lệnh phẳng: thứ tự mục, thu gọn nhớ theo máy, thư mục tầng hai dựng tại chỗ, dải chip, lưới hai cột trong
    /// từng mục. Luồng bấm lệnh ở CommandsFlowTests, Gần đây ở RecentsTests.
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

        /// OffPage: không có mục / row ở trang Lệnh (nhóm chỉ có lệnh OffPage thì không có mục), vẫn tìm và Execute được.
        [Test]
        public void OffPage_HiddenFromSections_StillSearchableAndRunnable()
        {
            var ran = 0;
            var hidden = DebugHub.Add(null, "secoff.quiet", "d", () => ran++).OffPage();
            registered.Add(hidden);
            Add("secmix.shown");
            var mixedHidden = DebugHub.Add(null, "secmix.hidden", "d", () => { }).OffPage();
            registered.Add(mixedHidden);

            panel.ShowFromRoot(CommandsPage.Root());

            Assert.IsFalse(panel.SectionIds.Contains("secoff"), "nhóm toàn lệnh OffPage không có mục");
            Assert.IsTrue(panel.SectionIds.Contains("secmix"));
            Assert.AreEqual(1, TestPanel.SectionRows(panel, "secmix").Count(r => r.label), "chỉ lệnh không OffPage");

            panel.Query = "quiet";
            Assert.IsTrue(TestPanel.LabelsOf(panel).Any(l => l.Contains("quiet")), "tìm trong panel vẫn thấy");

            Assert.IsTrue(DebugHub.Execute("secoff.quiet"));
            Assert.AreEqual(1, ran);
        }

        /// Đã ghim đầu tiên, rồi Gần đây; nhóm có sao ngay sau; còn lại theo luật thứ tự của cây (priority, thư mục theo tên);
        /// node không có nhóm gom một mục Khác.
        [Test]
        public void Sections_PinsThenRecentFirst_ThenFavorites_ThenTreeOrder_LooseCommandsInOther()
        {
            Add("seca.one");
            Add("secm.one", -5);
            Add("secz.one");
            Add("secloose");
            CommandCategoryFavorites.Toggle("secz");

            panel.ShowFromRoot(CommandsPage.Root());

            var ids = panel.SectionIds;
            Assert.AreEqual(CommandsPage.PINS_SECTION, ids[0]);
            Assert.AreEqual(CommandsPage.RECENT_SECTION, ids[1]);
            Assert.AreEqual("secz", ids[2], "nhóm có sao lên đầu");
            Assert.Less(ids.IndexOf("secm"), ids.IndexOf("seca"), "priority nhỏ lên trước");
            Assert.Greater(ids.IndexOf(CommandsPage.LOOSE_SECTION), ids.IndexOf("seca"),
                "cùng priority: thư mục trước lệnh, Khác đứng ở chỗ lệnh lẻ đầu tiên");
            Assert.IsTrue(TestPanel.SectionLabels(panel, "Khác").Exists(l => l.StartsWith("secloose")));
            Assert.AreEqual("1", TestPanel.SectionHeaderRow(panel, "seca").detail.text);
        }

        /// Mọi nhóm mở sẵn: lệnh của các nhóm cùng nằm trên trang gốc, không phải vào thư mục.
        [Test]
        public void EveryCategory_IsExpandedInline()
        {
            Add("secx.first");
            Add("secy.second");

            panel.ShowFromRoot(CommandsPage.Root());

            Assert.AreEqual(1, panel.StackDepth);
            Assert.IsTrue(TestPanel.SectionLabels(panel, "secx").Exists(l => l.StartsWith("first")));
            Assert.IsTrue(TestPanel.SectionLabels(panel, "secy").Exists(l => l.StartsWith("second")));
        }

        /// `Cheat/Coin`: thư mục tầng hai là tiêu đề phụ + con của nó ngay trong mục; sâu hơn nữa (và FolderNode động)
        /// vẫn là row mở trang như cây cũ, không gọi Children.
        [Test]
        public void NestedFolder_RendersAsAnInlineSubheader_DeeperLevelsStayNavigation()
        {
            Add("secn.Coin.add");
            Add("secn.Coin.reset");
            Add("secn.Coin.Deep.x");
            Add("secn.top");
            var calls = 0;
            registered.Add(DebugHub.AddFolder(null, "secn.dyn", "d", () => { calls++; return new DebugNode[0]; }));

            panel.ShowFromRoot(CommandsPage.Root());

            var labels = TestPanel.SectionLabels(panel, "secn");
            var coin = labels.FindIndex(l => l.Contains("<b>Coin</b>"));
            Assert.GreaterOrEqual(coin, 0, "thư mục tầng hai là tiêu đề phụ: " + string.Join(" | ", labels));
            StringAssert.Contains("3", labels[coin], "tiêu đề phụ kèm số lệnh");
            Assert.Greater(labels.FindIndex(l => l.StartsWith("add")), coin);
            Assert.Greater(labels.FindIndex(l => l.StartsWith("reset")), coin);
            Assert.IsFalse(labels.Exists(l => l.StartsWith("x")), "tầng ba không dựng tại chỗ");
            Assert.AreEqual(0, calls, "FolderNode động không bị gọi Children");

            TestPanel.ClickRowInSection(panel, "secn", "Deep");
            Assert.AreEqual(2, panel.StackDepth);
            StringAssert.Contains("secn › Coin › Deep", TestPanel.SubtitleOf(panel));
            Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.StartsWith("x")));
        }

        /// Bấm tiêu đề: thu gọn (row bên trong biến mất, chevron quay ngang), nhớ theo máy — panel khác, lần mở sau vẫn
        /// thu gọn. Bấm lại là mở.
        [Test]
        public void Collapse_HidesTheRows_AndIsRemembered()
        {
            Add("secc.one");
            Add("secc.two");
            panel.ShowFromRoot(CommandsPage.Root());
            Assert.AreEqual(2, TestPanel.SectionRows(panel, "secc").Count(r => r.label.text.StartsWith("one") ||
                                                                             r.label.text.StartsWith("two")));

            TestPanel.SectionHeaderRow(panel, "secc").button.onClick.Invoke();

            Assert.IsTrue(CollapsedSections.Contains("secc"));
            Assert.IsFalse(TestPanel.SectionLabels(panel, "secc").Exists(l => l.StartsWith("one")));
            Assert.AreEqual("2", TestPanel.SectionHeaderRow(panel, "secc").detail.text, "thu gọn vẫn hiện số lệnh");
            var chevron = TestPanel.SectionHeaderRow(panel, "secc").transform.Find("Chevron");
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, chevron.localEulerAngles.z), 0.5f, "thu gọn: chevron chỉ ngang");

            var other = TestPanel.Build();
            try
            {
                other.ShowFromRoot(CommandsPage.Root());
                Assert.IsFalse(TestPanel.SectionLabels(other, "secc").Exists(l => l.StartsWith("one")), "nhớ qua lần mở");
            }
            finally { TestPanel.Destroy(other); }

            TestPanel.SectionHeaderRow(panel, "secc").button.onClick.Invoke();
            Assert.IsFalse(CollapsedSections.Contains("secc"));
            Assert.IsTrue(TestPanel.SectionLabels(panel, "secc").Exists(l => l.StartsWith("one")));
        }

        /// Tiêu đề mục tái dùng row nav: về pool rồi thành row thường thì không mang theo nền trong suốt, chevron xoay.
        [Test]
        public void SectionHeaderRows_ComeBackFromThePoolAsPlainRows()
        {
            Add("secp.one");
            panel.ShowFromRoot(CommandsPage.Root());
            var template = (DebugHubRow)TestPanel.Field(panel, "navTemplate");

            panel.ShowFromRoot(new DebugPage("plain", p =>
            {
                for (var i = 0; i < 20; i++) p.AddNavigation("nav " + i, new DebugPage("x", _ => { }));
            }));

            foreach (var row in TestPanel.Rows(panel))
            {
                Assert.AreEqual(template.GetComponent<Image>().color, row.GetComponent<Image>().color);
                Assert.AreEqual(template.transform.Find("Chevron").localRotation, row.transform.Find("Chevron").localRotation);
            }
        }

        /// Một chip mỗi mục. Bấm chip: mục đang thu gọn thì mở ra, cuộn tới mục, chip sáng.
        [Test]
        public void RailChip_ExpandsAndScrollsToItsSection()
        {
            for (var i = 0; i < 40; i++) Add($"secbig.cmd{i:00}");
            Add("seczz.last");
            CollapsedSections.Set("seczz", true);
            panel.ShowFromRoot(CommandsPage.Root());

            var chips = ((List<Button>)TestPanel.Field(panel, "chips")).Where(chip => chip.gameObject.activeSelf).ToList();
            var ids = panel.SectionIds;
            Assert.AreEqual(ids.Count, chips.Count, "một chip mỗi mục");
            Assert.AreEqual(CommandsPage.PINS_SECTION, panel.ActiveSection, "mở trang: chip đầu sáng");
            Assert.AreEqual(1f, TestPanel.ScrollOf(panel).verticalNormalizedPosition, 0.001f);

            chips[ids.IndexOf("seczz")].onClick.Invoke();

            Assert.IsFalse(CollapsedSections.Contains("seczz"), "bấm chip mở mục đang thu gọn");
            Assert.IsTrue(TestPanel.SectionLabels(panel, "seczz").Exists(l => l.StartsWith("last")));
            Assert.AreEqual("seczz", panel.ActiveSection);
            Assert.Less(TestPanel.ScrollOf(panel).verticalNormalizedPosition, 1f, "đã cuộn xuống mục");
        }

        /// Gọn: row hẹp liền nhau trong một mục chung một hàng; tiêu đề mục cắt mạch — không ghép lệnh của hai nhóm.
        [Test]
        public void CompactGrid_PairsWithinASection_NeverAcrossSections()
        {
            Add("secg1.solo");
            Add("secg2.left");
            Add("secg2.right");
            panel.GridMinWindowWidth = 0f;
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(CommandsPage.Root());

            DebugHubRow Row(string section, string name) =>
                TestPanel.SectionRows(panel, section).First(r => r.label.text.StartsWith(name));
            Assert.AreEqual(content, Row("secg1", "solo").transform.parent, "lệnh lẻ của mục giữ cả hàng");
            var left = Row("secg2", "left");
            Assert.AreNotEqual(content, left.transform.parent);
            Assert.AreEqual(left.transform.parent, Row("secg2", "right").transform.parent);
        }
    }
}
