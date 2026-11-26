using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Hlight.Debug.Hub.Tests
{
    /// Đi đúng luồng người dùng: mở trang Lệnh -> tìm lệnh trong mục của nhóm nó -> nhập param -> Run,
    /// bật/tắt row tại chỗ, xác nhận, và mở lại panel đúng page cũ. Search theo từ khoá nằm ở
    /// SearchTests; mục, thu gọn, Gần đây ở CommandSectionsTests và RecentsTests.
    /// Chạy được ở EditMode nên không cần click tay trong Play Mode.
    public class CommandsFlowTests
    {
        private const string PREFAB_PATH = "Packages/com.hlight.debug-hub/Prefabs/DebugHub.prefab";
        /// 132 units ở canvas rộng 1080 tương đương 44 px tại viewport rộng 360.
        private const float ROW_HEIGHT = 132f;

        private static int lastInt;
        private static bool noArgCalled;
        private static bool toggled;
        private static int lastMixedAmount;
        private static LogType lastMixedType;

        private static void TakeInt(int value) => lastInt = value;
        private static void NoArg() => noArgCalled = true;

        private static void TakeMixed(int amount, LogType type)
        {
            lastMixedAmount = amount;
            lastMixedType = type;
        }

        private static void TakeMixed3(int amount, LogType type, int extra) => TakeMixed(amount, type);

        private readonly List<DebugNode> registered = new();
        private GameObject instance;
        private DebugHubPanel panel;
        private Transform content;
        private PrefsSnapshot prefs;

        private T Track<T>(T node) where T : DebugNode
        {
            registered.Add(node);
            return node;
        }

        /// Lệnh 3 tham số: quá 2 tham số nên vẫn mở trang nhập (lệnh 1–2 tham số đơn giản nhập ngay trên row).
        private void AddMany() =>
            Track(DebugHub.Add<int, int, int>(null, "flowtest.takemany", "Nhiều số", (a, b, c) => lastInt = a));

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();

            lastInt = 0;
            noArgCalled = false;
            toggled = false;

            Track(DebugHub.Add<int>(null, "flowtest.takeint", "Nhận một số", TakeInt));
            Track(DebugHub.Add(null, "flowtest.noarg", "Chạy ngay", NoArg));
            Track(DebugHub.Add<int, LogType>(null, "flowtest.mixed", "Số và enum", TakeMixed));
            Track(DebugHub.AddValue(null, "flowtest.flag", "Bật/tắt cờ", () => toggled, value => toggled = value));

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH);
            instance = Object.Instantiate(prefab);
            TestFont.Apply(instance);
            panel = instance.GetComponentInChildren<DebugHubPanel>(true);
            content = panel.transform.Find("Window/Scroll View/Viewport/Content");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var node in registered) DebugHub.Remove(node);
            registered.Clear();
            prefs.Restore();
            Object.DestroyImmediate(instance);
        }

        /// Row hiện tên lá + description, không hiện cả đường dẫn và không hiện chữ ký tham số.
        [Test]
        public void CommandRows_ShowLeafNameAndDescription()
        {
            panel.Show(CommandsPage.Root());

            var labels = TestPanel.SectionLabels(panel, "flowtest");
            foreach (var label in labels)
            {
                Assert.IsFalse(label.Contains("["), "row không được mang chữ ký tham số: " + label);
                Assert.IsFalse(label.StartsWith("flowtest."), "row chỉ hiện tên lá: " + label);
            }
            Assert.IsTrue(labels.Exists(label => label.StartsWith("takeint\n") && label.Contains("Nhận một số")),
                "row phải có description ở dòng thứ hai. Rows: " + string.Join(" | ", labels));
        }

        /// Tiêu đề mục: tên và số lệnh trên cùng một dòng, số ở cột phụ căn phải chứ không dính vào tên.
        [Test]
        public void SectionHeader_ShowsCountOnTheSameLine()
        {
            panel.Show(CommandsPage.Root());

            var row = TestPanel.SectionHeaderRow(panel, "flowtest");

            // So nguyên nhãn, không tìm chữ "4": màu của tiêu đề (#91A4BC) có sẵn chữ số 4.
            Assert.AreEqual(TestPanel.SectionHeader("flowtest"), row.label.text, "tên nhóm không được kèm số");
            Assert.IsNotNull(row.detail, "row nav phải có cột chữ phụ");
            Assert.AreEqual("4", row.detail.text);
            Assert.AreEqual(TextAlignmentOptions.MidlineRight, row.detail.alignment);
            var labelCorners = new Vector3[4];
            var detailCorners = new Vector3[4];
            row.label.rectTransform.GetWorldCorners(labelCorners);
            row.detail.rectTransform.GetWorldCorners(detailCorners);
            Assert.Greater(detailCorners[2].y, labelCorners[0].y);
            Assert.LessOrEqual(labelCorners[2].x, detailCorners[0].x);
        }

        /// Sao trên tiêu đề mục: bấm được (vùng bấm riêng, không thu gọn mục), và đưa nhóm lên đầu trang (sau Gần đây).
        [Test]
        public void SectionStar_IsRaycastable_AndMovesCategoryToTheTop()
        {
            Track(DebugHub.Add(null, "aaflow.one", "d", NoArg));
            panel.Show(CommandsPage.Root());
            var ids = panel.SectionIds;
            Assert.Less(ids.IndexOf("aaflow"), ids.IndexOf("flowtest"), "chưa sao: theo tên");
            var row = TestPanel.SectionHeaderRow(panel, "flowtest");
            Assert.IsTrue(row.more.gameObject.activeSelf);
            Assert.IsTrue(row.more.targetGraphic.enabled);
            Assert.IsTrue(row.more.targetGraphic.raycastTarget);

            row.more.onClick.Invoke();

            Assert.IsTrue(CommandCategoryFavorites.Contains("flowtest"));
            Assert.IsFalse(CollapsedSections.Contains("flowtest"), "bấm sao không thu gọn mục");
            ids = panel.SectionIds;
            Assert.AreEqual(CommandsPage.PINS_SECTION, ids[0]);
            Assert.AreEqual(CommandsPage.RECENT_SECTION, ids[1]);
            Assert.AreEqual("flowtest", ids[2], "nhóm có sao lên ngay sau Đã ghim và Gần đây");
        }

        /// Switch tắt mà không có núm thì chỉ là một thanh trống, nhìn không ra là switch.
        [Test]
        public void ToggleRow_KnobMovesWithState()
        {
            panel.Show(CommandsPage.Root());

            var row = TestPanel.SectionRows(panel, "flowtest").First(r => r.label.text.StartsWith("flag"));
            Assert.IsNotNull(row.knob, "switch phải có núm");
            var off = row.knob.anchoredPosition.x;

            row.toggle.isOn = true;

            Assert.Greater(row.knob.anchoredPosition.x, off + 1f, "núm phải chạy sang phải khi bật");
        }

        /// Chạy xong thì đóng panel để nhìn game (DismissMode mặc định của node dạng action).
        [Test]
        public void CommandWithoutParams_RunsOnClick_AndClosesPanel()
        {
            panel.Show(CommandsPage.Root());
            TestPanel.ClickRowInSection(panel, "flowtest", "noarg");

            Assert.IsTrue(noArgCalled);
            Assert.IsFalse(panel.IsOpen, "action mặc định đóng panel sau khi chạy");
        }

        /// HideHub phải đóng panel cả khi trong scene không có DebugHub (panel dùng riêng, test):
        /// DebugHub.Visible không có instance để tác động thì panel sẽ nằm nguyên đó.
        [Test]
        public void HideHubCommand_ClosesPanel_WithoutHubInstance()
        {
            Track(DebugHub.Add(null, "flowtest.hide", "Ẩn hub", NoArg).HidesHub());

            panel.Show(CommandsPage.Root());
            TestPanel.ClickRowInSection(panel, "flowtest", "hide");

            Assert.IsTrue(noArgCalled);
            Assert.IsFalse(panel.IsOpen);
        }

        /// Dòng kết quả mặc định im khi chạy được (row loé là đủ); chỉ hiện cho node xin `.Reports()` mà có in ra gì. `.Stays()` không còn
        /// tự hiện, node đổi state của game thì im kể cả khi luồng bên trong nó có log — đó là ca của level.*.
        [Test]
        public void Result_ShowsOnlyForReportingCommandsThatLogged()
        {
            var toast = instance.transform.Find("Toast").gameObject;
            Track(DebugHub.Add(null, "flowtest.quiet", "Không in gì", NoArg).Stays().Reports());
            Track(DebugHub.Add(null, "flowtest.reads", "Đọc dữ liệu",
                () => UnityEngine.Debug.Log("coins: 120")).Stays().Reports());
            Track(DebugHub.Add(null, "flowtest.staysonly", "Ở lại nhưng không xin báo",
                () => UnityEngine.Debug.Log("coins: 7")).Stays());
            Track(DebugHub.Add(null, "flowtest.changes", "Đổi state, luồng bên trong có log",
                () => UnityEngine.Debug.Log("[Flow] loading level 5")));

            panel.Show(CommandsPage.Root());
            TestPanel.ClickRowInSection(panel, "flowtest", "quiet");
            Assert.IsFalse(toast.activeSelf, "không in gì thì không hiện dòng kết quả");

            TestPanel.ClickRowInSection(panel, "flowtest", "reads");
            Assert.IsTrue(toast.activeSelf);
            StringAssert.Contains("coins: 120", toast.GetComponentInChildren<TMP_Text>(true).text);

            TestPanel.ClickRowInSection(panel, "flowtest", "staysonly");
            Assert.IsFalse(toast.activeSelf, "Stays() không xin báo thì im");

            TestPanel.ClickRowInSection(panel, "flowtest", "changes");
            Assert.IsFalse(toast.activeSelf, "command đổi state thì im, dù trong lúc chạy có log");
        }

        [Test]
        public void Result_ShowsErrorEvenWhenNothingWasLogged()
        {
            var toast = instance.transform.Find("Toast").gameObject;
            Track(DebugHub.Add(null, "flowtest.boom", "Nổ",
                () => throw new System.InvalidOperationException("bùm")));

            panel.Show(CommandsPage.Root());

            LogAssert.Expect(LogType.Exception, "InvalidOperationException: bùm");
            TestPanel.ClickRowInSection(panel, "flowtest", "boom");

            Assert.IsTrue(toast.activeSelf, "lỗi thì luôn phải hiện");
            var text = toast.GetComponentInChildren<TMP_Text>(true).text;
            StringAssert.Contains("flowtest.boom", text);
            StringAssert.Contains("bùm", text);
        }

        /// Lệnh 1 tham số số: ô nhập + ▶ ngay trong row (không mở trang), chạy bằng ▶.
        [Test]
        public void CommandWithOneParam_TakesTheValueInTheRow_AndRunsOnPlay()
        {
            panel.Show(CommandsPage.Root());
            var inline = TestPanel.SectionRows(panel, "flowtest").First(r => r.label.text.StartsWith("takeint")).Inline;
            Assert.IsNotNull(inline, "lệnh 1 tham số đơn giản là row inline");
            Assert.AreEqual(1, panel.StackDepth, "không mở trang nhập");
            Assert.AreEqual(TMP_InputField.ContentType.IntegerNumber, inline.Args[0].contentType);
            Assert.IsTrue(inline.Args[0].gameObject.activeSelf);
            Assert.IsFalse(inline.Args[1].gameObject.activeSelf, "một tham số: một ô");

            inline.Args[0].text = "7";
            inline.Run.onClick.Invoke();

            Assert.AreEqual(7, lastInt);
        }

        /// Lệnh 3 tham số vẫn mở trang nhập.
        [Test]
        public void CommandWithMoreThanTwoParams_OpensFieldPage_AndRunsTypedValue()
        {
            AddMany();
            panel.Show(CommandsPage.Root());
            TestPanel.ClickRowInSection(panel, "flowtest", "takemany");

            var input = content.GetComponentsInChildren<TMP_InputField>(false).First();
            Assert.AreEqual(TMP_InputField.ContentType.IntegerNumber, input.contentType);

            input.text = "7";
            TestPanel.ClickRowContaining(panel, "Chạy");

            Assert.AreEqual(7, lastInt);
        }

        /// Row bật/tắt: đọc đúng state hiện tại, bấm là áp ngay, và panel ở lại để bật tắt tiếp.
        [Test]
        public void ToggleCommand_AppliesImmediately_AndKeepsPanelOpen()
        {
            panel.Show(CommandsPage.Root());

            var toggle = TestPanel.SectionRows(panel, "flowtest").First(r => r.label.text.StartsWith("flag")).toggle;
            Assert.IsFalse(toggle.isOn, "switch phải hiện state hiện tại (đang tắt)");

            toggle.isOn = true;

            Assert.IsTrue(toggled, "bật switch là áp ngay, không cần nút Run");
            Assert.IsTrue(panel.IsOpen, "row bật/tắt phải ở lại page");
        }

        /// Page được build lại mỗi lần Push/Pop, nên đi chọn enum rồi quay lại không được mất
        /// giá trị đã gõ ở các field khác.
        [Test]
        public void PickingEnum_KeepsValuesTypedInOtherFields()
        {
            lastMixedAmount = 0;
            lastMixedType = LogType.Log;
            Track(DebugHub.Add<int, LogType, int>(null, "flowtest.mixed3", "Số, enum, số", TakeMixed3));

            panel.Show(CommandsPage.Root());
            TestPanel.ClickRowInSection(panel, "flowtest", "mixed3");

            content.GetComponentsInChildren<TMP_InputField>(false).First().text = "7";

            TestPanel.ClickRowContaining(panel, "type:");
            TestPanel.ClickRowContaining(panel, nameof(LogType.Exception));

            Assert.AreEqual("7", content.GetComponentsInChildren<TMP_InputField>(false).First().text,
                "typed value must survive the trip to the choice page");

            TestPanel.ClickRowContaining(panel, "Chạy");
            Assert.AreEqual(7, lastMixedAmount);
            Assert.AreEqual(LogType.Exception, lastMixedType);
        }

        /// Giá trị nhập lần trước còn đó, khỏi gõ lại mỗi lần vào.
        [Test]
        public void ParamsPage_RemembersLastTypedValue()
        {
            AddMany();
            panel.Show(CommandsPage.Root());
            TestPanel.ClickRowInSection(panel, "flowtest", "takemany");
            content.GetComponentsInChildren<TMP_InputField>(false).First().text = "13";
            panel.Pop();

            TestPanel.ClickRowInSection(panel, "flowtest", "takemany");

            Assert.AreEqual("13", content.GetComponentsInChildren<TMP_InputField>(false).First().text);
        }

        [Test]
        public void ConfirmCommand_AsksBeforeRunning()
        {
            Track(DebugHub.Add(null, "flowtest.danger", "Nguy hiểm", NoArg).Confirms());

            panel.Show(CommandsPage.Root());
            TestPanel.ClickRowInSection(panel, "flowtest", "danger");

            Assert.IsFalse(noArgCalled, "bấm lần đầu chỉ lên cò, chưa chạy");
            Assert.AreEqual(1, panel.StackDepth, "xác nhận ngay trên row, không mở trang");
            Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.StartsWith("Bấm lần nữa: ")), "row lên cò");

            TestPanel.ClickRowContaining(panel, "Bấm lần nữa: ");
            Assert.IsTrue(noArgCalled);
        }

        /// Đóng panel rồi mở lại phải về đúng page đang xem, không bò lại từ root.
        [Test]
        public void ReopeningPanel_ReturnsToThePageItWasClosedOn()
        {
            AddMany();
            panel.Show(CommandsPage.Root());
            TestPanel.ClickRowInSection(panel, "flowtest", "takemany");
            var title = panel.transform.Find("Window/Header/Title").GetComponent<TMP_Text>();
            Assert.AreEqual("takemany", title.text);

            panel.Close();
            panel.Show(CommandsPage.Root());

            Assert.AreEqual("takemany", title.text, "mở lại phải ở đúng page cũ");
            Assert.AreEqual(3, content.GetComponentsInChildren<TMP_InputField>(false).Length);
        }

        [Test]
        public void Reset_GoesBackToRootPage()
        {
            panel.Show(CommandsPage.Root());
            panel.Close();

            panel.ShowFromRoot(CommandsPage.Root());

            Assert.AreEqual(1, panel.StackDepth);
            Assert.AreEqual(HubTab.Commands, panel.CurrentTab);
        }

        /// Spec (2026-09-22-debug-hub-redesign-design.md:20) "Bỏ root page cũ — gốc panel chính là
        /// cây command": bấm entry phải mở thẳng tab Lệnh, không qua trang menu trung
        /// gian "Debug Hub" (Commands/Help/Console/Proxima/Show entry button) nữa.
        [Test]
        public void EntryClick_OpensCommandTreeDirectly()
        {
            var hub = instance.GetComponentInChildren<DebugHub>(true);
            var openCommandTree = typeof(DebugHub).GetMethod("OpenCommandTree", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(openCommandTree, "entry.Clicked handler (OpenCommandTree) missing");

            openCommandTree.Invoke(hub, null);

            Assert.IsTrue(panel.IsOpen);
            Assert.AreEqual(HubTab.Commands, panel.CurrentTab,
                "entry phải mở thẳng tab Lệnh, không qua trang menu trung gian");
            Assert.IsNull(typeof(DebugHub).GetMethod("RootPage", BindingFlags.NonPublic | BindingFlags.Instance),
                "trang menu 'Debug Hub' cũ phải bị xoá hẳn, không chỉ ngừng gọi tới");
        }

        [Test]
        public void CloseButton_ClosesPanel_RegardlessOfStackDepth_AndThereIsNoBackdrop()
        {
            // EditMode không gọi Awake khi Instantiate prefab (có lần gọi, có lần không, tuỳ domain
            // reload) nên gọi tay để listener của × chắc chắn được gắn. Gọi hai lần cũng
            // không sao vì Close() không phải thao tác cộng dồn — khác Pop(), nên test nút back
            // không dùng cách này.
            typeof(DebugHubPanel).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(panel, null);

            AddMany();
            panel.Show(CommandsPage.Root());
            TestPanel.ClickRowInSection(panel, "flowtest", "takemany");
            Assert.AreEqual(3, content.GetComponentsInChildren<TMP_InputField>(false).Length, "should be on the params page");
            Assert.IsFalse(panel.transform.Find("BG").gameObject.activeSelf, "ngăn kéo: không nền tối");

            ((Button)TestPanel.Field(panel, "closeButton")).onClick.Invoke();

            Assert.IsFalse(panel.IsOpen, "× must close the panel even from a deep page");
        }

        [Test]
        public void SpawnedRows_KeepRowHeight_AndStackWithoutOverlap()
        {
            panel.Show(new DebugPage("Layout", page =>
            {
                page.AddButton("a", () => { });
                page.AddToggle("b", false, _ => { });
                page.AddField("c", typeof(int), "0", _ => { });
            }));

            LayoutRebuilder.ForceRebuildLayoutImmediate(content as RectTransform);

            var rows = TestPanel.Rows(panel);
            Assert.AreEqual(3, rows.Count);
            var total = 0f;
            foreach (var row in rows)
            {
                var rect = (RectTransform)row.transform;
                Assert.GreaterOrEqual(rect.rect.height, ROW_HEIGHT - 0.5f,
                    $"row '{row.label.text}' is {rect.rect.height} tall, below the {ROW_HEIGHT} touch target");
                total += rect.rect.height;
            }

            var contentHeight = ((RectTransform)content).rect.height;
            Assert.GreaterOrEqual(contentHeight, total, "content must be tall enough to hold every row");
        }

        /// Back phải nhìn thấy được, không chỉ dựa vào việc bấm ra ngoài panel.
        [Test]
        public void BackButton_HiddenOnRootPage_VisibleDeeper_AndPops()
        {
            var back = panel.transform.Find("Window/Header/Back").GetComponent<Button>();

            AddMany();
            panel.Show(CommandsPage.Root());
            Assert.IsFalse(back.gameObject.activeSelf, "root page has nowhere to go back to");

            TestPanel.ClickRowInSection(panel, "flowtest", "takemany");
            Assert.IsTrue(back.gameObject.activeSelf, "sub page must show the back button");

            // Không bấm back.onClick: EditMode instantiate prefab đã chạy Awake nên gọi Awake tay lần
            // nữa sẽ gắn listener Pop hai lần và pop hai tầng.
            panel.Pop();
            Assert.IsTrue(TestPanel.SectionLabels(panel, "flowtest").Exists(l => l.StartsWith("takemany")),
                "back must return to the command page");
            Assert.IsFalse(back.gameObject.activeSelf);
        }

        [Test]
        public void Root_MixesPackageFoldersWithGameFolders_Alphabetically()
        {
            Track(DebugHub.Add(null, "aaa.one", "d", () => { }));
            Track(DebugHub.Add(null, "zzz.two", "d", () => { }));
            panel.ShowFromRoot(CommandsPage.Root());

            var ids = panel.SectionIds;
            Assert.Less(ids.IndexOf("aaa"), ids.IndexOf("zzz"));
            Assert.IsFalse(TestPanel.LabelsOf(panel).Exists(l => l.Contains("Built-in")));
        }

        [Test]
        public void ValueCommand_ShowsCurrentState_AndAppliesOnSubmit()
        {
            var on = false;
            Track(DebugHub.AddValue(null, "view.ui2", "d", () => on, v => on = v));
            panel.ShowFromRoot(CommandsPage.Root());

            TestPanel.SectionRows(panel, "view").First(r => r.label.text.StartsWith("ui2")).toggle.onValueChanged.Invoke(true);

            Assert.IsTrue(on);
        }

        [Test]
        public void FolderCommand_BuildsItsNodesWhenOpened()
        {
            Track(DebugHub.AddFolder(null, "info.app2", "d",
                () => new DebugNode[] { Node.Value("bundle", () => "com.x") }));
            panel.ShowFromRoot(CommandsPage.Root());
            TestPanel.ClickRowInSection(panel, "info", "app2");

            Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.Contains("bundle")));
        }

        [Test]
        public void DuplicatePathsInSameFolder_AreToldApartByArgCount()
        {
            Track(DebugHub.Add(null, "dup.x", "d", () => { }));
            Track(DebugHub.Add<int>(null, "dup.x", "d", _ => { }));
            panel.ShowFromRoot(CommandsPage.Root());

            Assert.IsTrue(TestPanel.SectionLabels(panel, "dup").Exists(l => l.Contains("1 args")));
        }

        /// Regression: BuildFolder/SearchAll từng ghi thẳng vào entry.Node.Label để hiện full path /
        /// nhãn kèm (N args) trên row — nhưng entry.Node là object sống, ParamsPage.For và trang xác
        /// nhận của Run đều lấy title từ chính node.Label đó. Ghi đè ở đây thì mở tiếp vào trang sau
        /// sẽ thấy full path (hoặc "(N args)") rò vào tiêu đề, dù trang đó chỉ cần tên lá.
        [Test]
        public void SearchResult_OpensParamsPage_WithLeafTitle_NotFullPath()
        {
            Track(DebugHub.Add<int, int, int>(null, "search.deep.thing", "d", (a, b, c) => { }));
            panel.ShowFromRoot(CommandsPage.Root());
            panel.Query = "deep";

            TestPanel.ClickRowContaining(panel, "search.deep.thing");

            var title = panel.transform.Find("Window/Header/Title").GetComponent<TMP_Text>();
            Assert.AreEqual("thing", title.text,
                "mở từ kết quả search không được để full path rò vào tiêu đề trang sau");
        }

        [Test]
        public void DuplicateArityRow_OpensParamsPage_WithoutRowLabelLeakingIntoTitle()
        {
            Track(DebugHub.Add(null, "dup.y", "d", () => { }));
            Track(DebugHub.Add<int, int, int>(null, "dup.y", "d", (a, b, c) => { }));
            panel.ShowFromRoot(CommandsPage.Root());

            TestPanel.ClickRowInSection(panel, "dup", "3 args");

            var title = panel.transform.Find("Window/Header/Title").GetComponent<TMP_Text>();
            Assert.AreEqual("y", title.text,
                "nhãn '(3 args)' chỉ ở trên row, không được rò vào tiêu đề trang params");
        }

        /// Trang chọn enum tự back sau khi chọn — nhưng node có Confirms() vừa push trang xác nhận,
        /// back mù là gỡ luôn trang đó và giá trị không bao giờ được gán.
        [Test]
        public void ChoosingAnEnumOnAConfirmingValue_StillAsksBeforeApplying()
        {
            var level = LogType.Log;
            Track(DebugHub.AddValue(null, "choicetest.level", "d", () => level, v => level = v).Confirms());
            panel.ShowFromRoot(CommandsPage.Root());
            TestPanel.ClickRowInSection(panel, "choicetest", "level");
            TestPanel.ClickRowContaining(panel, "Warning");

            Assert.AreEqual(LogType.Log, level, "phải hỏi lại trước khi gán");
            Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.StartsWith("Huỷ")), "trang xác nhận phải còn đó");

            TestPanel.ClickRowContaining(panel, "Chạy");
            Assert.AreEqual(LogType.Warning, level);
        }
    }
}
