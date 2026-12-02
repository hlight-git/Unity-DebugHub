using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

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

        /// Lệnh 3 tham số: quá 2 tham số nên vẫn mở trang nhập (lệnh 1–2 tham số đơn giản nhập ngay trên row).
        private void AddMany() =>
            Track(DebugHub.Add<int, int, int>(null, "flowtest.takemany", "Nhiều số", (a, b, c) => lastInt = a));

        private readonly List<DebugNode> registered = new();
        private GameObject instance;
        private DebugHubPanel panel;
        /// Trạng thái trang Lệnh nhớ theo máy (nhóm đang mở, thu gọn, Gần đây, ghim…): test bắt đầu từ máy sạch (helper P2).
        private PrefsSnapshot prefs;

        private TextField[] Inputs() => TestPanel.Rows(panel).Where(r => r.input != null).Select(r => r.input).ToArray();

        private string Title => ((Label)TestPanel.Field(panel, "title")).text;

        private T Track<T>(T node) where T : DebugNode
        {
            registered.Add(node);
            return node;
        }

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
            panel = instance.GetComponentInChildren<DebugHubPanel>(true);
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

            // So nguyên nhãn: nhóm không có trạng thái thì nhãn chỉ là tên đậm.
            Assert.AreEqual("<b>flowtest</b>", row.label.text, "tên nhóm không được kèm số");
            Assert.IsNotNull(row.detail, "tiêu đề phải có cột chữ phụ");
            Assert.AreEqual("4", row.detail.text);
            Assert.IsTrue(row.detail.ClassListContains("row__detail--compact"), "số ngắn phải cùng dòng với tên");
            TestPanel.Layout(panel);
            Assert.AreEqual(row.label.worldBound.center.y, row.detail.worldBound.center.y, 4f);
            Assert.LessOrEqual(row.label.worldBound.xMax, row.detail.worldBound.xMin + 0.5f);
            Assert.AreEqual(TextAnchor.MiddleRight, row.detail.resolvedStyle.unityTextAlign);
        }

        /// Sao trên tiêu đề nhóm (từ 3 nhóm): bấm được (vùng bấm riêng, không mở / thu nhóm), và đưa nhóm lên đầu trang.
        [Test]
        public void SectionStar_IsRaycastable_AndMovesCategoryToTheTop()
        {
            Track(DebugHub.Add(null, "aaflow.one", "d", NoArg));
            Track(DebugHub.Add(null, "abflow.one", "d", NoArg));
            panel.Show(CommandsPage.Root());
            var ids = panel.SectionIds;
            Assert.Less(ids.IndexOf("aaflow"), ids.IndexOf("flowtest"), "chưa sao: theo tên");
            var row = TestPanel.SectionHeaderRow(panel, "flowtest");
            Assert.IsTrue(row.more.Shown());
            Assert.AreEqual(PickingMode.Position, row.more.pickingMode, "sao phải nhận chạm");
            Assert.AreNotSame(row.button, row.more, "sao là vùng bấm riêng, không phải nút mở / thu");

            TestPanel.Click(row.more);

            Assert.IsTrue(CommandCategoryFavorites.Contains("flowtest"));
            Assert.IsFalse(OpenGroup.Is("flowtest"), "bấm sao không mở / thu nhóm");
            ids = panel.SectionIds;
            Assert.AreEqual(CommandsPage.PINS_SECTION, ids[0]);
            Assert.AreEqual("flowtest", ids[1], "nhóm có sao lên ngay sau Đã ghim (chưa chạy gì: không có Gần đây)");
        }

        /// Switch tắt mà không có núm thì chỉ là một thanh trống, nhìn không ra là switch.
        [Test]
        public void ToggleRow_KnobMovesWithState()
        {
            panel.Show(CommandsPage.Root());

            var row = TestPanel.SectionRows(panel, "flowtest").First(r => r.label.text.StartsWith("flag"));
            Assert.IsNotNull(row.knob, "switch phải có núm");
            TestPanel.Layout(panel);
            var off = row.knob.worldBound.x;

            row.toggle.value = true;
            TestPanel.Layout(panel);

            Assert.Greater(row.knob.worldBound.x, off + 40f, "núm phải chạy sang phải khi bật");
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
            Track(DebugHub.Add(null, "flowtest.quiet", "Không in gì", NoArg).Stays().Reports());
            Track(DebugHub.Add(null, "flowtest.reads", "Đọc dữ liệu",
                () => UnityEngine.Debug.Log("coins: 120")).Stays().Reports());
            Track(DebugHub.Add(null, "flowtest.staysonly", "Ở lại nhưng không xin báo",
                () => UnityEngine.Debug.Log("coins: 7")).Stays());
            Track(DebugHub.Add(null, "flowtest.changes", "Đổi state, luồng bên trong có log",
                () => UnityEngine.Debug.Log("[Flow] loading level 5")));

            panel.Show(CommandsPage.Root());
            TestPanel.ClickRowInSection(panel, "flowtest", "quiet");
            Assert.IsFalse(TestPanel.ResultShown(panel), "không in gì thì không hiện dòng kết quả");

            TestPanel.ClickRowInSection(panel, "flowtest", "reads");
            Assert.IsTrue(TestPanel.ResultShown(panel));
            StringAssert.Contains("coins: 120", TestPanel.ResultText(panel));

            TestPanel.ClickRowInSection(panel, "flowtest", "staysonly");
            Assert.IsFalse(TestPanel.ResultShown(panel), "Stays() không xin báo thì im");

            TestPanel.ClickRowInSection(panel, "flowtest", "changes");
            Assert.IsFalse(TestPanel.ResultShown(panel), "command đổi state thì im, dù trong lúc chạy có log");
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
            var text = toast.GetComponent<DebugHubToast>().View.text;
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
            Assert.AreEqual(TouchScreenKeyboardType.NumberPad, inline.Args[0].keyboardType);
            Assert.AreEqual(1, inline.Args.Length, "một tham số: một ô");

            inline.Args[0].value = "7";
            TestPanel.Click(inline.Run);

            Assert.AreEqual(7, lastInt);
        }

        /// Lệnh 3 tham số vẫn mở trang nhập.
        [Test]
        public void CommandWithMoreThanTwoParams_OpensFieldPage_AndRunsTypedValue()
        {
            AddMany();
            panel.Show(CommandsPage.Root());
            TestPanel.ClickRowInSection(panel, "flowtest", "takemany");

            var input = Inputs().First();
            Assert.AreEqual(TouchScreenKeyboardType.NumberPad, input.keyboardType);

            input.value = "7";
            TestPanel.ClickRowContaining(panel, "Chạy");

            Assert.AreEqual(7, lastInt);
        }

        /// Row bật/tắt: đọc đúng state hiện tại, bấm là áp ngay, và panel ở lại để bật tắt tiếp.
        [Test]
        public void ToggleCommand_AppliesImmediately_AndKeepsPanelOpen()
        {
            panel.Show(CommandsPage.Root());

            var toggle = TestPanel.SectionRows(panel, "flowtest").First(r => r.label.text.StartsWith("flag")).toggle;
            Assert.IsFalse(toggle.value, "switch phải hiện state hiện tại (đang tắt)");

            toggle.value = true;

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

            Inputs().First().value = "7";

            TestPanel.ClickRowContaining(panel, "type:");
            TestPanel.ClickRowContaining(panel, nameof(LogType.Exception));

            Assert.AreEqual("7", Inputs().First().value,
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
            Inputs().First().value = "13";
            panel.Pop();

            TestPanel.ClickRowInSection(panel, "flowtest", "takemany");

            Assert.AreEqual("13", Inputs().First().value);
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
            Assert.AreEqual("takemany", Title);

            panel.Close();
            panel.Show(CommandsPage.Root());

            Assert.AreEqual("takemany", Title, "mở lại phải ở đúng page cũ");
            Assert.AreEqual(3, Inputs().Length);
            Assert.AreEqual(3, TestPanel.ScrollOf(panel).contentContainer.Query<TextField>().ToList().Count);
        }

        [Test]
        public void Reset_GoesBackToRootPage()
        {
            panel.Show(CommandsPage.Root());
            AddMany();
            TestPanel.ClickRowInSection(panel, "flowtest", "takemany");
            Assert.AreEqual(2, panel.StackDepth);
            panel.Close();

            panel.ShowFromRoot(CommandsPage.Root());

            // P2: gốc là tab Lệnh (bản bus-go), không còn tiêu đề "Commands".
            Assert.AreEqual(1, panel.StackDepth);
            Assert.AreEqual(HubTab.Commands, panel.CurrentTab);
        }

        /// Spec (2026-09-22-debug-hub-redesign-design.md:20) "Bỏ root page cũ — gốc panel chính là
        /// cây command": bấm entry phải mở thẳng CommandsPage.Root(), không qua trang menu trung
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
                "entry phải mở thẳng cây command, không qua trang menu trung gian");
            Assert.IsNull(typeof(DebugHub).GetMethod("RootPage", BindingFlags.NonPublic | BindingFlags.Instance),
                "trang menu 'Debug Hub' cũ phải bị xoá hẳn, không chỉ ngừng gọi tới");
        }

        [Test]
        public void CloseButton_ClosesPanel_RegardlessOfStackDepth_AndThereIsNoBackdrop()
        {
            AddMany();
            panel.Show(CommandsPage.Root());
            TestPanel.ClickRowInSection(panel, "flowtest", "takemany");
            Assert.AreEqual(3, Inputs().Length, "should be on the params page");
            Assert.IsNull(TestPanel.Find<Button>(panel, "BG"), "ngăn kéo: không nền tối");

            TestPanel.Click(TestPanel.CloseButtonOf(panel));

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

            TestPanel.Layout(panel);

            var rows = TestPanel.Rows(panel);
            Assert.AreEqual(3, rows.Count);
            for (var i = 0; i < rows.Count; i++)
            {
                var height = rows[i].layout.height;
                Assert.GreaterOrEqual(height, ROW_HEIGHT - 0.5f,
                    $"row '{rows[i].label.text}' is {height} tall, below the {ROW_HEIGHT} touch target");
                if (i > 0)
                    Assert.GreaterOrEqual(rows[i].worldBound.yMin, rows[i - 1].worldBound.yMax - 0.5f,
                        $"row '{rows[i].label.text}' đè lên row trước");
            }
        }

        /// Back phải nhìn thấy được, không chỉ dựa vào việc bấm ra ngoài panel.
        [Test]
        public void BackButton_HiddenOnRootPage_VisibleDeeper_AndPops()
        {
            AddMany();
            panel.Show(CommandsPage.Root());
            var back = TestPanel.Find<Button>(panel, "Back");
            Assert.IsFalse(back.Shown(), "root page has nowhere to go back to");

            TestPanel.ClickRowInSection(panel, "flowtest", "takemany");
            Assert.IsTrue(back.Shown(), "sub page must show the back button");

            TestPanel.Click(back);
            Assert.IsTrue(TestPanel.SectionLabels(panel, "flowtest").Exists(l => l.StartsWith("takemany")),
                "back must return to the command page");
            Assert.AreEqual(1, panel.StackDepth, "một lần bấm back chỉ lùi một tầng");
            Assert.IsFalse(back.Shown());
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

            TestPanel.SectionRows(panel, "view").First(r => r.label.text.StartsWith("ui2")).toggle.value = true;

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

            Assert.AreEqual("thing", Title,
                "mở từ kết quả search không được để full path rò vào tiêu đề trang sau");
        }

        [Test]
        public void DuplicateArityRow_OpensParamsPage_WithoutRowLabelLeakingIntoTitle()
        {
            Track(DebugHub.Add(null, "dup.y", "d", () => { }));
            Track(DebugHub.Add<int, int, int>(null, "dup.y", "d", (a, b, c) => { }));
            panel.ShowFromRoot(CommandsPage.Root());

            TestPanel.ClickRowInSection(panel, "dup", "3 args");

            Assert.AreEqual("y", Title,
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

        /// Thư mục sâu hơn nhóm mở trang riêng: dòng dưới tiêu đề là đường dẫn từ trang Lệnh (`Lệnh › nhóm › thư mục`), bấm là copy.
        [Test]
        public void Subtitle_IsTheFolderPath_OnFolderPages()
        {
            // Gốc có thư mục con: mỗi thư mục con là một nhóm (flowtest/sub), tầng sâu hơn nữa là row mở trang.
            Track(DebugHub.Add(null, "flowtest.sub.deep.leaf", "Lá sâu", () => { }));
            panel.Show(CommandsPage.Root());
            Assert.AreEqual(string.Empty, TestPanel.SubtitleOf(panel), "gốc tab: không có dòng dưới tiêu đề");

            TestPanel.ClickRowInSection(panel, CommandsPage.SubSectionId("flowtest", "sub"), "deep");
            Assert.AreEqual("deep", Title);
            StringAssert.Contains("Lệnh › flowtest › sub › deep", TestPanel.SubtitleOf(panel));
            Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.StartsWith("leaf")));
        }
    }
}
