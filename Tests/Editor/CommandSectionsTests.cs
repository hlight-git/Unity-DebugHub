using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Trang Lệnh phẳng: thứ tự mục, thu gọn nhớ theo máy, thư mục tầng hai dựng tại chỗ, dải chip, lưới hai cột trong
    /// từng mục, tiêu đề đứng yên khi mở / thu. Luồng bấm lệnh ở CommandsFlowTests, Gần đây ở RecentsTests.
    ///
    /// P3c (uitk-mainline): viết lại từ bản uGUI — bậc thụt đọc row.Indent (thay RowIndent), chevron đọc class của icon (thay góc xoay),
    /// sao là nút `…` của row (Button), hàng hai cột là element "Pair" (TestPanel.PairOf) thay Transform cha.
    public class CommandSectionsTests
    {
        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            registered.Clear();
            panel = TestPanel.Build();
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
            Assert.AreEqual(1, TestPanel.SectionRows(panel, "secmix").Count(r => r.label != null), "chỉ lệnh không OffPage");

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

            var rows = TestPanel.SectionRows(panel, "secind");
            DebugHubRow Find(string start)
            {
                var found = rows.FirstOrDefault(r => r.label.text.StartsWith(start) || r.label.text.Contains(">" + start));
                Assert.IsNotNull(found, $"không có row \"{start}\": " +
                                        string.Join(" | ", rows.Select(r => TestPanel.Plain(r.label.text))));
                return found;
            }
            Assert.AreEqual(1, Find("plain").Indent);
            Assert.AreEqual(1, Find("Nâng cao").Indent);
            Assert.AreEqual(2, Find("rare").Indent);
            Assert.AreEqual(0, TestPanel.SectionHeaderRow(panel, "secind").Indent);
            Assert.AreEqual(0, TestPanel.SectionHeaderRow(panel, CommandsPage.PINS_SECTION).Indent);

            // Thu nhóm rồi dựng lại: không row nào mang bậc cũ sang chỗ khác.
            OpenGroup.Toggle("secind");
            panel.Refresh();
            Assert.IsTrue(TestPanel.Rows(panel).All(r => r.Indent == 0), "nhóm thu gọn: không row nào thụt");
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

            TestPanel.Click(TestPanel.SectionHeaderRow(panel, id).more);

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
            var more = TestPanel.SectionHeaderRow(panel, "secs1").more;
            Assert.IsTrue(more == null || !more.Shown(), "2 nhóm: không sao");

            Add("secs3.one");
            panel.ShowFromRoot(CommandsPage.Root());
            more = TestPanel.SectionHeaderRow(panel, "secs1").more;
            Assert.IsNotNull(more);
            Assert.IsTrue(more.Shown());
            Assert.IsNotNull(more.Q<DebugHubIcon>(), "sao là icon vẽ");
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

            TestPanel.Click(TestPanel.SectionHeaderRow(panel, "secx").button);
            Assert.IsTrue(TestPanel.SectionLabels(panel, "secx", false).Exists(l => l.StartsWith("first")));

            TestPanel.Click(TestPanel.SectionHeaderRow(panel, "secy").button);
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
            Assert.IsFalse(TestPanel.ChevronOpen(TestPanel.SectionHeaderRow(panel, "secc")), "thu: chevron chỉ sang phải");

            TestPanel.Click(TestPanel.SectionHeaderRow(panel, "secc").button);
            Assert.IsTrue(OpenGroup.Is("secc"));
            Assert.AreEqual(2, TestPanel.SectionRows(panel, "secc", false).Count(r => r.label.text.StartsWith("one") ||
                                                                                    r.label.text.StartsWith("two")));
            Assert.IsTrue(TestPanel.ChevronOpen(TestPanel.SectionHeaderRow(panel, "secc")), "mở: chevron chỉ xuống");

            var other = TestPanel.Build();
            try
            {
                other.ShowFromRoot(CommandsPage.Root());
                Assert.IsTrue(TestPanel.SectionLabels(other, "secc", false).Exists(l => l.StartsWith("one")), "nhớ qua lần mở");
            }
            finally { TestPanel.Destroy(other); }

            TestPanel.Click(TestPanel.SectionHeaderRow(panel, "secc").button);
            Assert.IsFalse(OpenGroup.Is("secc"));
            Assert.AreEqual(0, TestPanel.SectionRows(panel, "secc", false).Count);
            Assert.AreEqual("2", TestPanel.SectionHeaderRow(panel, "secc").detail.text, "thu gọn vẫn hiện số lệnh");

            TestPanel.Click(TestPanel.SectionHeaderRow(panel, "Đã ghim").button);
            Assert.IsTrue(CollapsedSections.Contains(CommandsPage.PINS_SECTION));
            Assert.IsFalse(OpenGroup.Is(CommandsPage.PINS_SECTION));
        }

        /// Bản uGUI: tiêu đề mục tái dùng row nav từ pool, về pool phải trả nền / chevron. UI Toolkit không pool — tiêu đề là kind riêng
        /// ("section"), lượt vá không bao giờ lấy nó làm row nav: trang khác dựng sau trang Lệnh không mang lớp tiêu đề nào.
        [Test]
        public void SectionHeaderRows_ComeBackFromThePoolAsPlainRows()
        {
            Add("secp.one");
            panel.ShowFromRoot(CommandsPage.Root());
            Assert.IsTrue(TestPanel.SectionHeaderRow(panel, "secp").ClassListContains("row--section"));

            panel.ShowFromRoot(new DebugPage("plain", p =>
            {
                for (var i = 0; i < 20; i++) p.AddNavigation("nav " + i, new DebugPage("x", _ => { }));
            }));

            Assert.AreEqual(0, panel.SectionIds.Count);
            foreach (var row in TestPanel.Rows(panel))
            {
                Assert.IsFalse(row.ClassListContains("row--section") || row.ClassListContains("row--heading"));
                Assert.IsNull(row.chevron);
                Assert.IsNotNull(row.Q<Label>(className: "row__chevron"), "row nav giữ chevron `›` của nó");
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
            Assert.IsNull(TestPanel.PairOf(Row("secg1", "solo")), "lệnh lẻ của mục giữ cả hàng");
            var left = Row("secg2", "left");
            Assert.IsNotNull(TestPanel.PairOf(left));
            Assert.AreEqual(TestPanel.PairOf(left), TestPanel.PairOf(Row("secg2", "right")));
            Assert.AreEqual(1, left.Indent, "row trái thụt như mọi row của nhóm");
            Assert.AreEqual(0, Row("secg2", "right").Indent, "row phải của cặp không thụt");
            TestPanel.Layout(panel);
            Assert.AreEqual(left.layout.width, Row("secg2", "right").layout.width, 1f,
                "hai cột bằng nhau dù row trái thụt (lề trong không làm nó rộng hơn)");
        }

        /// Bấm một tiêu đề nhóm ở giữa trang đã cuộn: nhóm phía trên đang mở thu lại (mỗi lúc một nhóm), nhưng tiêu đề vừa bấm đứng
        /// yên trên màn hình — không trôi theo phần đã thu.
        [Test]
        public void ToggleKeeping_HeaderStaysPut_WhenAGroupAboveCollapses()
        {
            for (var i = 0; i < 10; i++) Add($"seckeep1.cmd{i}");
            Add("seckeep2.only");
            // Phía dưới đủ dài để sau khi nhóm trên thu lại trang vẫn cuộn tới được chỗ giữ tiêu đề.
            for (var i = 0; i < 15; i++) Add($"seckeepz{i:00}.cmd");
            OpenGroup.Open("seckeep1");
            panel.ShowFromRoot(CommandsPage.Root());
            TestPanel.Layout(panel);
            var scroll = TestPanel.ScrollOf(panel);
            if (scroll.MaxScroll() <= 0f) Assert.Inconclusive("panel EditMode quá cao, không cuộn được");

            var header = TestPanel.SectionHeaderRow(panel, "seckeep2");
            scroll.scrollOffset = new Vector2(0f, Mathf.Min(scroll.MaxScroll(), header.layout.y - 200f));
            TestPanel.Layout(panel);
            var before = header.worldBound.yMin;

            TestPanel.Click(header.button);
            TestPanel.Layout(panel);

            Assert.IsTrue(OpenGroup.Is("seckeep2"));
            var after = TestPanel.SectionHeaderRow(panel, "seckeep2");
            Assert.AreNotSame(header, after, "dựng lại: row mới");
            Assert.AreEqual(before, after.worldBound.yMin, 2f, "tiêu đề vừa bấm đứng yên");
        }
    }
}
