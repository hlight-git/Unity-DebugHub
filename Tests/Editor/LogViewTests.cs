using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    public class LogViewTests
    {
        private DebugHubPanel panel;
        private LogView view;

        [SetUp]
        public void SetUp()
        {
            LogRecorder.Reset();
            LogModel.ResetShared();
            panel = TestPanel.Build();
            view = (LogView)TestPanel.Field(panel, "logView");
        }

        [TearDown]
        public void TearDown()
        {
            TestPanel.Destroy(panel);
            LogRecorder.Reset();
            LogModel.ResetShared();
        }

        private void Open()
        {
            panel.Show(CommandsPage.Root());
            panel.Push(LogPage.Build());
            view.Tick();
        }

        /// Một nhịp như frame thật: layout (ListView tạo/gắn hàng, danh sách nhận chiều cao mới) rồi Tick, rồi layout và
        /// việc hẹn của ListView (gán lại hàng theo vị trí cuộn mới).
        private void Frame()
        {
            TestPanel.Layout(panel);
            view.Tick();
            TestPanel.Layout(panel);
            TestPanel.RunScheduled(panel);
            TestPanel.Layout(panel);
        }

        private static void Logs(int n, LogType type = LogType.Log)
        {
            for (var i = 0; i < n; i++) LogRecorder.Receive($"log {i}", null, type);
        }

        private Scroller Bar => view.ScrollView.verticalScroller;

        private VisualElement Window => (VisualElement)TestPanel.Field(panel, "window");

        [Test]
        public void LogPage_SwapsTheScrollContent_AndBackRestoresIt()
        {
            Open();
            var scroll = TestPanel.ScrollOf(panel);
            var list = TestPanel.Find<ListView>(panel, "LogList");
            Assert.IsTrue(view.IsOpen);
            Assert.IsFalse(scroll.Shown());
            Assert.IsTrue(list.Shown());
            Assert.IsTrue(TestPanel.Find<VisualElement>(panel, "LogBar").Shown());

            panel.Pop();
            Assert.IsFalse(view.IsOpen);
            Assert.IsTrue(scroll.Shown());
            Assert.IsFalse(list.Shown());
            Assert.IsFalse(TestPanel.Find<VisualElement>(panel, "LogBar").Shown());
        }

        [Test]
        public void ThousandsOfLogs_OnlyBuildTheVisibleRows()
        {
            Logs(3000);
            Open();
            Frame();
            Assert.AreEqual(LogModel.Shared.RowCount * LogView.ROW_HEIGHT, view.ScrollView.contentContainer.layout.height, 0.5f);
            Assert.Greater(view.ActiveRowCount, 0);
            Assert.Less(view.ActiveRowCount, 30);
        }

        /// Chip Báo lỗi cuối thanh lọc: chỉ khi project có kênh báo lỗi (`hub.report`); bấm là mở form chồng lên trang log.
        [Test]
        public void ReportChip_ShowsOnlyWithAReportChannel_AndOpensItsForm()
        {
            Open();
            Assert.IsFalse(view.ReportButton.Shown(), "chưa có kênh: không có chip");

            var report = DebugHub.AddFolder(null, LogView.REPORT_PATH, "d", () => new DebugNode[] { Node.Text("form báo lỗi") });
            try
            {
                view.Tick();
                Assert.IsTrue(view.ReportButton.Shown());
                Assert.AreSame(TestPanel.Find<VisualElement>(panel, "LogBar"), view.ReportButton.parent, "chip nằm trên thanh lọc");

                var depth = panel.StackDepth;
                TestPanel.Click(view.ReportButton);
                Assert.AreEqual(depth + 1, panel.StackDepth);
                Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.Contains("form báo lỗi")));
            }
            finally
            {
                DebugHub.Remove(report);
            }
        }

        [Test]
        public void LogPage_UsesTheFullPanelHeight_EvenWhenEmpty()
        {
            Open();
            TestPanel.Layout(panel);
            // Window là ngăn kéo (cha) trừ dải tay nắm: cao theo nấc, không theo nội dung.
            var body = Window.parent.layout.height - SheetController.HANDLE_THICKNESS;
            Assert.AreEqual(body, Window.layout.height, 2f);
        }

        /// Gốc: tab Log và `⋯` (mục của hub). Trang log chồng lên stack (mở từ dòng kết quả lúc đang ở sâu): không có tab, `⋯` vẫn
        /// còn vì trang log có thao tác riêng; trang không có thao tác thì không có `⋯`.
        [Test]
        public void Header_ShowsLogTabOnRoot_AndMoreOnTheLogPage()
        {
            panel.Show(CommandsPage.Root());
            var more = TestPanel.MoreButtonOf(panel);
            Assert.IsTrue(TestPanel.Visible(TestPanel.TabOf(panel, HubTab.Log)));
            Assert.IsTrue(more.Shown());

            panel.Push(new DebugPage("plain", p => p.AddText("plain")));
            Assert.IsFalse(more.Shown(), "trang không có thao tác: không có ⋯");

            panel.Push(LogPage.Build());
            Assert.IsFalse(TestPanel.TabStripOf(panel).Shown());
            Assert.IsTrue(more.Shown());
        }

        /// Chip Unity: ẩn khi chưa có log native (Editor); đang bật thì luôn hiện — Xoá xong chưa có log native mới mà ẩn
        /// chip thì không tắt lọc được.
        [Test]
        public void UnityChip_ShowsWithNativeLogs_AndStaysWhileOn()
        {
            Logs(1);
            Open();
            var chip = TestPanel.Find<Button>(panel, "ChipUnity");
            Assert.IsFalse(chip.Shown());

            LogRecorder.ReceiveNative(System.DateTime.Now, LogType.Log, "AppLovinSdk", "ready", null);
            view.Tick();
            Assert.IsTrue(chip.Shown());
            TestPanel.Click(chip);
            Assert.IsTrue(LogModel.Shared.UnityOnly);

            LogModel.Shared.Clear();
            view.Tick();
            Assert.IsTrue(chip.Shown(), "đang lọc thì chip phải còn để tắt");
        }

        [Test]
        public void ErrorChip_HidesErrors_ButKeepsTheCount()
        {
            Logs(3);
            Logs(2, LogType.Error);
            Open();
            Frame();
            TestPanel.Click(TestPanel.Find<Button>(panel, "ChipError"));
            Frame();
            Assert.AreEqual(1 + 3, LogModel.Shared.RowCount);
            Assert.AreEqual(2, LogModel.Shared.Count(LogGroup.Error));
            Assert.AreEqual("2", TestPanel.Find<Button>(panel, "ChipError").Q<Label>().text, "ẩn lỗi vẫn đếm lỗi");
            Assert.IsTrue(TestPanel.Find<Button>(panel, "ChipError").ClassListContains("chip--off"));
            Assert.AreEqual(LogModel.Shared.RowCount * LogView.ROW_HEIGHT, view.ScrollView.contentContainer.layout.height, 0.5f);
            Assert.IsNotEmpty(TestPanel.LogRows(panel));
            Assert.LessOrEqual(view.ScrollView.scrollOffset.y, Mathf.Max(0f, Bar.highValue) + 0.5f);
        }

        [Test]
        public void HidingTheBulk_ShrinksTheList_AndKeepsRowsVisible()
        {
            Logs(2000);
            Logs(3, LogType.Warning);
            Open();
            Frame();
            Assert.Greater(view.ScrollView.scrollOffset.y, 1000f, "trang log mở ở đáy");
            TestPanel.Click(TestPanel.Find<Button>(panel, "ChipLog"));
            Frame();
            Assert.AreEqual(1 + 3, LogModel.Shared.RowCount);
            Assert.AreEqual(LogModel.Shared.RowCount * LogView.ROW_HEIGHT, view.ScrollView.contentContainer.layout.height, 0.5f);
            Assert.Greater(view.ActiveRowCount, 0);
            Assert.AreEqual(LogModel.Shared.RowCount, TestPanel.LogRows(panel).Count, "danh sách ngắn thì mọi hàng đều hiện");
            Assert.LessOrEqual(view.ScrollView.scrollOffset.y, Mathf.Max(0f, Bar.highValue) + 0.5f, "vị trí cuộn cũ nằm quá đáy");
        }

        private LogRowView RowShowing(int index)
        {
            var rows = TestPanel.LogRows(panel);
            var row = rows.FirstOrDefault(r => r.Index == index);
            Assert.IsNotNull(row, $"không có hàng nào đang hiện chỉ số {index} (đang hiện: " +
                string.Join(",", rows.Select(r => r.Index)) + $"; cuộn {view.ScrollView.scrollOffset.y})");
            return row;
        }

        private static string TextOf(LogRowView row, string className) => row.Q<Label>(className: className).text;

        [Test]
        public void Rows_ReuseTheCachedStrings_WhenNotSearching()
        {
            LogRecorder.Receive("bought <b>3</b>", "Harvest.Shop:Buy () (at Assets/Shop.cs:12)", LogType.Log);
            Open();
            Frame();
            var item = LogModel.Shared.RowAt(1);
            var row = RowShowing(1);
            Assert.AreSame(item.EscapedPreview, TextOf(row, "log-row__message"));
            Assert.AreSame(item.Meta, TextOf(row, "log-row__meta"));
        }

        /// Icon theo loại khác cả màu, không chỉ hình (như bản uGUI): cảnh báo vàng, lỗi đỏ, log mờ.
        [Test]
        public void RowIcons_TakeTheColorOfTheirGroup()
        {
            Logs(1);
            Logs(1, LogType.Warning);
            Logs(1, LogType.Error);
            Open();
            Frame();
            Color IconColor(int index) => RowShowing(index).Q<DebugHubIcon>().resolvedStyle.color;
            Assert.AreEqual((Color)new Color32(0xA9, 0xB6, 0xC8, 0xFF), IconColor(1), "log");
            Assert.AreEqual((Color)new Color32(0xF0, 0xB4, 0x4C, 0xFF), IconColor(2), "cảnh báo");
            Assert.AreEqual((Color)new Color32(0xFF, 0x7A, 0x7E, 0xFF), IconColor(3), "lỗi");
        }

        /// Vạch command màu accent (như bản uGUI) để nhận ra giữa log; dòng ghi chú đầu danh sách thì mờ.
        [Test]
        public void CommandMarker_IsAccent_TheNoteIsNot()
        {
            LogRecorder.Start();   // không ghi thì Mark không đánh dấu
            Logs(1);
            LogRecorder.Mark("level.goto 5");
            Logs(1);
            Open();
            Frame();
            var model = LogModel.Shared;
            var markerIndex = Enumerable.Range(1, model.RowCount - 1).First(i => model.RowAt(i).IsMarker);
            Color LabelColor(int index) =>
                RowShowing(index).Q<Label>(className: "log-row__marker-label").resolvedStyle.color;
            var accent = (Color)new Color32(0x7F, 0xD8, 0xCB, 0xFF);
            Assert.AreEqual(accent, LabelColor(markerIndex), "vạch command");
            Assert.AreNotEqual(accent, LabelColor(0), "dòng ghi chú");
        }

        /// Dòng ghi chú đầu danh sách không có hai đường kẻ như vạch command — vẫn phải nằm giữa hàng.
        [Test]
        public void NoteRow_IsCentered_WithoutTheRules()
        {
            Logs(1);
            Open();
            Frame();
            var row = RowShowing(0);
            var label = row.Q<Label>(className: "log-row__marker-label");
            Assert.AreEqual(row.worldBound.center.x, label.worldBound.center.x, 2f);
        }

        [Test]
        public void Search_HighlightsACallerOnlyMatch()
        {
            LogRecorder.Receive("bought 3", "Harvest.Shop:Buy () (at Assets/Shop.cs:12)", LogType.Log);
            Open();
            panel.Query = "Shop";
            Frame();
            var item = LogModel.Shared.RowAt(1);
            var row = RowShowing(1);
            Assert.AreEqual($"{item.Time} – {LogText.Highlight(item.Caller, "Shop")}", TextOf(row, "log-row__meta"));
            StringAssert.Contains("<mark=", TextOf(row, "log-row__meta"));
            StringAssert.DoesNotContain("<mark=", TextOf(row, "log-row__message"));
        }

        [Test]
        public void Scrollbar_FollowsTheLogList()
        {
            Logs(2000);
            Open();
            Frame();
            TestPanel.Layout(panel);
            Assert.AreEqual(ScrollView.TouchScrollBehavior.Elastic, view.ScrollView.touchScrollBehavior, "cuộn giống vùng row");
            Assert.AreEqual(DisplayStyle.Flex, Bar.resolvedStyle.display);
            Assert.Greater(Bar.highValue, 0f);
            view.ScrollView.scrollOffset = new Vector2(0f, 1000f);
            Assert.AreEqual(1000f, Bar.value, 0.5f);
            view.ScrollView.scrollOffset = Vector2.zero;
            Assert.AreEqual(0f, Bar.value, 0.5f);
        }

        [Test]
        public void ResetFilters_AlsoClosesTheSearch()
        {
            Logs(3);
            Open();
            panel.Query = "zzz";
            view.Tick();
            var reset = TestPanel.Find<Button>(panel, "Reset");
            Assert.IsTrue(TestPanel.Find<VisualElement>(panel, "LogEmpty").Shown());
            Assert.IsTrue(reset.Shown());

            TestPanel.Click(reset);
            view.Tick();
            Assert.AreEqual(string.Empty, panel.Query);
            Assert.IsFalse(((VisualElement)TestPanel.Field(panel, "searchRow")).Shown());
            Assert.AreEqual(1 + 3, LogModel.Shared.RowCount);
        }

        /// Vạch lệnh không bị lọc: bộ lọc ẩn hết log mà còn vạch thì vẫn là "không có log khớp" + Bỏ lọc (README; bản uGUI coi vạch
        /// là một hàng nên mất nút — ảnh mốc 13d).
        [Test]
        public void FilterHidingEveryLog_StillOffersReset_WhenACommandMarkerRemains()
        {
            LogRecorder.Start();   // không ghi thì Mark không đánh dấu
            Logs(2);
            LogRecorder.Mark("level.goto 5");
            Logs(2);
            Open();
            panel.Query = "zzz";
            view.Tick();

            Assert.AreEqual(2, LogModel.Shared.RowCount, "dòng ghi chú + vạch lệnh");
            var empty = TestPanel.Find<VisualElement>(panel, "LogEmpty");
            Assert.IsTrue(empty.Shown());
            Assert.AreEqual("Không có log khớp bộ lọc", empty.Q<Label>().text);
            Assert.IsTrue(TestPanel.Find<Button>(panel, "Reset").Shown());
        }

        [Test]
        public void AfterClear_TheEmptyStateSaysSo_WithoutAResetButton()
        {
            Logs(3);
            Open();
            LogModel.Shared.Clear();
            view.Tick();
            var empty = TestPanel.Find<VisualElement>(panel, "LogEmpty");
            Assert.IsTrue(empty.Shown());
            Assert.AreEqual("Đã xoá – chưa có log mới", empty.Q<Label>().text);
            Assert.IsFalse(TestPanel.Find<Button>(panel, "Reset").Shown());
        }

        [Test]
        public void Following_StaysAtTheBottom_AsLogsArrive()
        {
            Logs(200);
            Open();
            Frame();
            var before = Bar.highValue;
            Logs(50);
            Frame();
            Assert.Greater(Bar.highValue, before, "50 log mới phải làm danh sách dài ra");
            Assert.AreEqual(Bar.highValue, view.ScrollView.scrollOffset.y, 1f);
            Assert.IsTrue(LogModel.Shared.Follow);
            Assert.IsFalse(view.PillVisible);
        }

        [Test]
        public void ScrolledUp_ShowsTheNewLogsPill_InsteadOfJumping()
        {
            Logs(200);
            Open();
            Frame();
            view.ScrollView.scrollOffset = Vector2.zero;
            Assert.IsFalse(LogModel.Shared.Follow);

            Logs(5);
            Frame();
            Assert.AreEqual(0f, view.ScrollView.scrollOffset.y, 0.5f);
            Assert.IsTrue(view.PillVisible);
            Assert.AreEqual(5, view.NewRows);

            TestPanel.Click(TestPanel.Find<Button>(panel, "LogPill"));
            Frame();
            Assert.IsFalse(view.PillVisible);
            Assert.AreEqual(Bar.highValue, view.ScrollView.scrollOffset.y, 1f);
        }

        /// Đang đọc giữa danh sách (Follow tắt), mở chi tiết một log rồi lùi về: phải về đúng chỗ đang đọc.
        [Test]
        public void BackFromTheDetail_KeepsTheReadingPosition()
        {
            ScrollIntoTheMiddle(300);
            TestPanel.Click(RowShowing(101).button);
            Assert.AreEqual(3, panel.StackDepth, "bấm hàng phải mở trang chi tiết");
            TestPanel.Layout(panel);   // một frame trên trang chi tiết: danh sách log đang ẩn

            panel.Pop();
            Frame();
            Assert.AreEqual(100 * LogView.ROW_HEIGHT, view.ScrollView.scrollOffset.y, 1f);
            Assert.IsFalse(LogModel.Shared.Follow);
            Assert.IsNotNull(RowShowing(101));
        }

        [Test]
        public void ReopeningThePanel_KeepsTheReadingPosition()
        {
            ScrollIntoTheMiddle(300);

            panel.Close();
            TestPanel.Layout(panel);   // một frame lúc panel đóng
            panel.Show(CommandsPage.Root());
            Frame();
            Assert.IsTrue(view.IsOpen, "mở lại phải về trang log");
            Assert.AreEqual(100 * LogView.ROW_HEIGHT, view.ScrollView.scrollOffset.y, 1f);
            Assert.IsFalse(LogModel.Shared.Follow);
        }

        /// Mô hình ngắn lại lúc danh sách đang ẩn (bật Gộp từ code): mở lại thì ListView gắn hàng ngay ở layout đầu, trước
        /// khi Tick khớp danh sách với mô hình — hàng quá cuối mô hình không được ném.
        [Test]
        public void ModelShrinkingWhileHidden_ReopensWithoutThrowing()
        {
            for (var i = 0; i < 300; i++) LogRecorder.Receive("same", null, LogType.Log);
            Open();
            Frame();
            panel.Close();
            TestPanel.Layout(panel);
            LogModel.Shared.Collapse = true;

            panel.Show(CommandsPage.Root());
            Frame();

            Assert.AreEqual(2, LogModel.Shared.RowCount);
            Assert.AreEqual(2, view.ActiveRowCount);
        }

        /// Elastic không tự kẹp: đang đọc giữa danh sách mà lọc làm nó ngắn lại thì phải về trong khung, và bám đáy lại
        /// như người dùng tự cuộn về đáy (như bản uGUI).
        [Test]
        public void ShrinkingTheList_WhileScrolledUp_ClampsBackIntoRange()
        {
            ScrollIntoTheMiddle(300);
            TestPanel.Click(TestPanel.Find<Button>(panel, "ChipLog"));
            Frame();
            Assert.AreEqual(1, LogModel.Shared.RowCount, "chỉ còn dòng ghi chú");
            Assert.AreEqual(0f, view.ScrollView.scrollOffset.y, 0.5f, "vị trí cũ nằm quá đáy danh sách mới");
            Assert.IsTrue(LogModel.Shared.Follow);
        }

        /// Bộ ghi đầy và log mới tới khi đang đọc giữa danh sách: các log đang đọc đứng yên (vị trí lùi đúng số hàng bị cắt ở đầu).
        [Test]
        public void Eviction_WhileScrolledUp_KeepsTheReadRowsInPlace()
        {
            LogRecorder.Budget = new LogEntry(0, default, LogType.Log, "log 100", null, LogKind.Log, LogSource.Unity).Cost * 300;
            ScrollIntoTheMiddle(300);
            var reading = LogModel.Shared.RowAt(101).Entry.Seq;

            for (var i = 0; i < 20; i++) LogRecorder.Receive($"new {i:000}", null, LogType.Log);
            Frame();

            // Log ngắn ("log 5") tốn ít hơn log mới: số hàng bị cắt đọc từ model, không đoán.
            var trimmed = LogModel.Shared.TrimmedRows;
            Assert.Greater(trimmed, 0, "bộ ghi đầy phải bỏ log cũ");
            Assert.AreEqual((100 - trimmed) * LogView.ROW_HEIGHT, view.ScrollView.scrollOffset.y, 1f);
            Assert.AreEqual(reading, LogModel.Shared.RowAt(101 - trimmed).Entry.Seq, "cùng log ở cùng chỗ trên màn");
            Assert.IsFalse(LogModel.Shared.Follow);
        }

        private void ScrollIntoTheMiddle(int logs)
        {
            Logs(logs);
            Open();
            Frame();
            view.ScrollView.scrollOffset = new Vector2(0f, 100 * LogView.ROW_HEIGHT);
            Frame();
            Assert.IsFalse(LogModel.Shared.Follow, "cuộn lên giữa danh sách phải tắt Follow");
            Assert.AreEqual(100 * LogView.ROW_HEIGHT, view.ScrollView.scrollOffset.y, 1f);
        }
    }
}
