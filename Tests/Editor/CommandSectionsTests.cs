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

        /// Đã ghim đầu tiên; Gần đây chỉ khi đã chạy gì; nhóm có sao ngay sau; còn lại theo luật thứ tự của cây (priority, thư
        /// mục theo tên); node không có nhóm gom một nhóm Khác.
        [Test]
        public void Sections_PinsFirst_RecentOnlyWhenUsed_ThenFavorites_ThenTreeOrder_LooseCommandsInOther()
        {
            Add("seca.one");
            Add("secm.one", -5);
            Add("secz.one");
            Add("secloose");
            CommandCategoryFavorites.Toggle("secz");

            panel.ShowFromRoot(CommandsPage.Root());

            var ids = panel.SectionIds;
            Assert.AreEqual(CommandsPage.PINS_SECTION, ids[0]);
            Assert.IsFalse(ids.Contains(CommandsPage.RECENT_SECTION), "chưa chạy gì: không có mục Gần đây");
            Assert.AreEqual("secz", ids[1], "nhóm có sao lên đầu");
            Assert.Less(ids.IndexOf("secm"), ids.IndexOf("seca"), "priority nhỏ lên trước");
            Assert.Greater(ids.IndexOf(CommandsPage.LOOSE_SECTION), ids.IndexOf("seca"),
                "cùng priority: thư mục trước lệnh, Khác đứng ở chỗ lệnh lẻ đầu tiên");
            Assert.IsTrue(TestPanel.SectionLabels(panel, "Khác").Exists(l => l.StartsWith("secloose")));
            Assert.AreEqual("1", TestPanel.SectionHeaderRow(panel, "seca").detail.text);

            DebugHub.Execute("seca.one");
            panel.ShowFromRoot(CommandsPage.Root());
            Assert.AreEqual(CommandsPage.RECENT_SECTION, panel.SectionIds[1], "đã chạy: Gần đây ngay sau Đã ghim");
        }

        /// Row của nhóm đang mở thụt một bậc dưới dòng nhóm; row trong khối Nâng cao thêm một bậc; dòng nhóm và tiêu đề Đã ghim
        /// không thụt.
        [Test]
        public void OpenGroup_IndentsItsRows_AdvancedOneMoreLevel()
        {
            Add("secind.plain");
            registered.Add(DebugHub.Add(null, "secind.rare", "d", () => { }).Advanced());
            OpenGroup.Open("secind");
            CollapsedSections.Toggle(CommandsPage.AdvancedId("secind"));
            panel.ShowFromRoot(CommandsPage.Root());

            int DepthOf(DebugHubRow row) => row.TryGetComponent<RowIndent>(out var indent) ? indent.Depth : 0;
            var rows = TestPanel.SectionRows(panel, "secind");
            DebugHubRow Find(string start)
            {
                var found = rows.FirstOrDefault(r => r.label.text.StartsWith(start) || r.label.text.Contains(">" + start));
                Assert.IsNotNull(found, $"không có row \"{start}\": " +
                                        string.Join(" | ", rows.Select(r => TestPanel.Plain(r.label.text))));
                return found;
            }
            Assert.AreEqual(1, DepthOf(Find("plain")));
            Assert.AreEqual(1, DepthOf(Find("Nâng cao")));
            Assert.AreEqual(2, DepthOf(Find("rare")));
            Assert.AreEqual(0, DepthOf(TestPanel.SectionHeaderRow(panel, "secind")));
            Assert.AreEqual(0, DepthOf(TestPanel.SectionHeaderRow(panel, CommandsPage.PINS_SECTION)));

            // Thu nhóm rồi mở lại: row từ pool không mang bậc cũ sang chỗ khác.
            OpenGroup.Toggle("secind");
            panel.Refresh();
            Assert.IsTrue(TestPanel.Rows(panel).All(r => DepthOf(r) == 0), "nhóm thu gọn: không row nào thụt");
        }

        /// Bug đã sửa: sao lưu theo tên nhóm (`Coin`) mà trang đọc theo id (`secg/Coin`), nên bấm sao trên nhóm con (mọi cheat
        /// của iKit nằm dưới một gốc) không đổi gì.
        [Test]
        public void Star_OnASubfolderGroup_MovesItToTheTop()
        {
            Add("secg.Coin.add");
            Add("secg.Level.next");
            Add("secg.Time.skip");
            var id = CommandsPage.SubSectionId("secg", "Time");
            panel.ShowFromRoot(CommandsPage.Root());
            Assert.Greater(panel.SectionIds.IndexOf(id), panel.SectionIds.IndexOf(CommandsPage.SubSectionId("secg", "Coin")));

            TestPanel.SectionHeaderRow(panel, id).more.onClick.Invoke();

            Assert.IsTrue(CommandCategoryFavorites.Contains(id));
            Assert.AreEqual(id, panel.SectionIds[1], "nhóm con có sao lên ngay sau Đã ghim");
        }

        /// Sao chỉ khi có từ STAR_MIN_GROUPS nhóm: hai nhóm thì thứ tự chẳng cần đổi.
        [Test]
        public void Stars_OnlyWithEnoughGroups()
        {
            Add("secs1.one");
            Add("secs2.one");
            panel.ShowFromRoot(CommandsPage.Root());
            Assert.IsFalse(TestPanel.SectionHeaderRow(panel, "secs1").more.gameObject.activeSelf, "2 nhóm: không sao");

            Add("secs3.one");
            panel.ShowFromRoot(CommandsPage.Root());
            Assert.IsTrue(TestPanel.SectionHeaderRow(panel, "secs1").more.gameObject.activeSelf);
        }

        /// Gần đây trên trang chủ: tối đa RECENT_ON_PAGE dòng.
        [Test]
        public void Recent_ShowsAtMostAFewLines()
        {
            for (var i = 0; i < 5; i++) Add($"secr.cmd{i}");
            for (var i = 0; i < 5; i++) DebugHub.Execute($"secr.cmd{i}");

            panel.ShowFromRoot(CommandsPage.Root());

            Assert.AreEqual(CommandsPage.RECENT_ON_PAGE, TestPanel.SectionRows(panel, "Gần đây").Count);
        }

        /// Nhóm thu gọn sẵn: trang chủ chỉ là danh sách nhóm. Mở một nhóm thì nhóm đang mở thu lại.
        [Test]
        public void Groups_StartCollapsed_OneOpenAtATime()
        {
            Add("secx.first");
            Add("secy.second");

            panel.ShowFromRoot(CommandsPage.Root());

            Assert.AreEqual(1, panel.StackDepth);
            Assert.AreEqual(0, TestPanel.SectionRows(panel, "secx", false).Count, "thu gọn sẵn");
            Assert.AreEqual(0, TestPanel.SectionRows(panel, "secy", false).Count);

            TestPanel.SectionHeaderRow(panel, "secx").button.onClick.Invoke();
            Assert.IsTrue(TestPanel.SectionLabels(panel, "secx", false).Exists(l => l.StartsWith("first")));

            TestPanel.SectionHeaderRow(panel, "secy").button.onClick.Invoke();
            Assert.IsTrue(TestPanel.SectionLabels(panel, "secy", false).Exists(l => l.StartsWith("second")));
            Assert.AreEqual(0, TestPanel.SectionRows(panel, "secx", false).Count, "mở nhóm này là thu nhóm kia");
        }

        /// Gốc có thư mục con (`Cheat/Coin`): mỗi thư mục con là một nhóm riêng, lá trực tiếp của gốc là nhóm mang tên gốc; sâu
        /// hơn nữa (và FolderNode động) vẫn là row mở trang, không gọi Children.
        [Test]
        public void SubfolderOfARoot_IsItsOwnGroup_DeeperLevelsStayNavigation()
        {
            Add("secn.Coin.add");
            Add("secn.Coin.reset");
            Add("secn.Coin.Deep.x");
            Add("secn.top");
            var calls = 0;
            registered.Add(DebugHub.AddFolder(null, "secn.dyn", "d", () => { calls++; return new DebugNode[0]; }));

            panel.ShowFromRoot(CommandsPage.Root());

            var coinId = CommandsPage.SubSectionId("secn", "Coin");
            Assert.IsTrue(panel.SectionIds.Contains("secn"), "lá trực tiếp của gốc: nhóm mang tên gốc");
            Assert.IsTrue(panel.SectionIds.Contains(coinId), "thư mục con: nhóm riêng");
            Assert.AreEqual("3", TestPanel.SectionHeaderRow(panel, coinId).detail.text, "số lệnh của nhóm");

            var labels = TestPanel.SectionLabels(panel, coinId);
            Assert.IsTrue(labels.Exists(l => l.StartsWith("add")));
            Assert.IsTrue(labels.Exists(l => l.StartsWith("reset")));
            Assert.IsFalse(labels.Exists(l => l.StartsWith("x")), "tầng ba không dựng tại chỗ");
            Assert.IsTrue(TestPanel.SectionLabels(panel, "secn").Exists(l => l.StartsWith("top")));
            Assert.AreEqual(0, calls, "FolderNode động không bị gọi Children");

            TestPanel.ClickRowInSection(panel, coinId, "Deep");
            Assert.AreEqual(2, panel.StackDepth);
            StringAssert.Contains("secn › Coin › Deep", TestPanel.SubtitleOf(panel));
            Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.StartsWith("x")));
        }

        /// Hai gốc cùng có thư mục con trùng tên: tên nhóm ghi kèm gốc cho khỏi lẫn.
        [Test]
        public void SameSubfolderNameUnderTwoRoots_GetsTheRootInItsTitle()
        {
            Add("secq1.Coin.add");
            Add("secq2.Coin.add");

            var titles = CommandsPage.Groups().ConvertAll(group => group.Title);

            CollectionAssert.Contains(titles, "secq1 › Coin");
            CollectionAssert.Contains(titles, "secq2 › Coin");
        }

        /// Nhóm đang mở nhớ theo máy: panel khác, lần mở sau vẫn mở đúng nhóm đó. Bấm lại là thu. Mục cố định (Đã ghim) thu gọn
        /// nhớ riêng, không đụng nhóm đang mở.
        [Test]
        public void OpenGroup_IsRemembered_FixedSectionsCollapseOnTheirOwn()
        {
            Add("secc.one");
            Add("secc.two");
            panel.ShowFromRoot(CommandsPage.Root());

            TestPanel.SectionHeaderRow(panel, "secc").button.onClick.Invoke();
            Assert.IsTrue(OpenGroup.Is("secc"));
            Assert.AreEqual(2, TestPanel.SectionRows(panel, "secc", false).Count(r => r.label.text.StartsWith("one") ||
                                                                                    r.label.text.StartsWith("two")));
            var chevron = TestPanel.SectionHeaderRow(panel, "secc").transform.Find("Chevron");
            Assert.AreEqual(-90f, Mathf.DeltaAngle(0f, chevron.localEulerAngles.z), 0.5f, "mở: chevron chỉ xuống");

            var other = TestPanel.Build();
            try
            {
                other.ShowFromRoot(CommandsPage.Root());
                Assert.IsTrue(TestPanel.SectionLabels(other, "secc", false).Exists(l => l.StartsWith("one")), "nhớ qua lần mở");
            }
            finally { TestPanel.Destroy(other); }

            TestPanel.SectionHeaderRow(panel, "secc").button.onClick.Invoke();
            Assert.IsFalse(OpenGroup.Is("secc"));
            Assert.AreEqual(0, TestPanel.SectionRows(panel, "secc", false).Count);
            Assert.AreEqual("2", TestPanel.SectionHeaderRow(panel, "secc").detail.text, "thu gọn vẫn hiện số lệnh");

            TestPanel.SectionHeaderRow(panel, "Đã ghim").button.onClick.Invoke();
            Assert.IsTrue(CollapsedSections.Contains(CommandsPage.PINS_SECTION));
            Assert.IsFalse(OpenGroup.Is(CommandsPage.PINS_SECTION));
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
