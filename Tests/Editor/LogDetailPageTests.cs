using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    public class LogDetailPageTests
    {
        private const string STACK =
            "UnityEngine.Debug:LogError (object)\n" +
            "Harvest.ItemPiece:OnPointerUp (UnityEngine.EventSystems.PointerEventData) (at Assets/ItemPiece.cs:212)\n";

        private DebugHubPanel panel;
        private LogView view;
        private string clipboard;

        [SetUp]
        public void SetUp()
        {
            clipboard = GUIUtility.systemCopyBuffer;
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
            GUIUtility.systemCopyBuffer = clipboard;
        }

        private void Open()
        {
            panel.Show(CommandsPage.Root());
            panel.Push(LogPage.Build());
            view.Tick();
        }

        /// Footer ghim đáy window, không nằm trong spawnedRows. Chưa bật thì fail ngay thay vì trả về một bar ẩn.
        private VisualElement Bar()
        {
            var footer = TestPanel.Find<VisualElement>(panel, "Footer");
            Assert.IsNotNull(footer, "panel không có Footer");
            Assert.IsTrue(footer.Shown(), "footer đang tắt");
            return footer;
        }

        private Button BarButton(string name) => Bar().Q<Button>(name);

        private LogItem Item(string message)
        {
            var model = LogModel.Shared;
            for (var i = 1; i < model.RowCount; i++)
            {
                if (model.RowAt(i).Entry.Message == message) return model.RowAt(i);
            }
            Assert.Fail($"không có log '{message}'");
            return null;
        }

        [Test]
        public void RowClick_OpensTheDetail_WithMessageFramesAndBar()
        {
            LogRecorder.Receive("boom", STACK, LogType.Error);
            Open();
            TestPanel.Layout(panel);
            view.Tick();
            TestPanel.Layout(panel);
            TestPanel.Click(TestPanel.LogRows(panel).First(r => r.Index == 1).button);

            Assert.AreEqual(3, panel.StackDepth);
            var labels = TestPanel.LabelsOf(panel);
            Assert.IsTrue(labels.Any(l => l.Contains("boom")));
            Assert.IsTrue(labels.Any(l => l.Contains("ItemPiece.OnPointerUp")));
            Assert.IsNotNull(Bar());
        }

        [Test]
        public void Next_ReplacesThePage_AndSkipsMarkers()
        {
            LogRecorder.Start();
            LogRecorder.Receive("first", null, LogType.Log);
            LogRecorder.Mark("cmd");
            LogRecorder.Receive("second", null, LogType.Log);
            Open();
            panel.Push(LogDetailPage.For(LogModel.Shared, Item("first")));
            var depth = panel.StackDepth;

            TestPanel.Click(BarButton("Next"));
            Assert.AreEqual(depth, panel.StackDepth);
            Assert.IsTrue(TestPanel.LabelsOf(panel).Any(l => l.Contains("second")));
        }

        [Test]
        public void FirstLog_HasNoPrevious()
        {
            LogRecorder.Receive("only", null, LogType.Log);
            Open();
            panel.Push(LogDetailPage.For(LogModel.Shared, Item("only")));
            Assert.IsFalse(BarButton("Previous").enabledSelf);
            Assert.IsTrue(BarButton("Primary").enabledSelf);
        }

        [Test]
        public void Copy_PutsMessageAndStackOnTheClipboard()
        {
            LogRecorder.Receive("boom", STACK, LogType.Error);
            Open();
            panel.Push(LogDetailPage.For(LogModel.Shared, Item("boom")));
            TestPanel.Click(BarButton("Primary"));
            StringAssert.Contains("boom", GUIUtility.systemCopyBuffer);
            StringAssert.Contains("ItemPiece.cs:212", GUIUtility.systemCopyBuffer);
        }

        /// Hàng lặp ≥ 100 lần: TailOf(40) cắt từ đầu nên dòng phụ phải đủ ngắn để không mất giờ đầu.
        [Test]
        public void CollapsedRepeat_KeepsTheFullTimeAndTheCount_InTheSubtitle()
        {
            for (var i = 0; i < 1234; i++) LogRecorder.Receive("spam", null, LogType.Log);
            Open();
            LogModel.Shared.Collapse = true;
            view.Tick();
            var item = Item("spam");
            Assert.AreEqual(1234, item.Repeat);

            panel.Push(LogDetailPage.For(LogModel.Shared, item));
            var subtitle = TestPanel.SubtitleOf(panel);
            StringAssert.StartsWith("<noparse>" + item.Time, subtitle);
            StringAssert.Contains("×1.234", subtitle);
        }

        /// Footer ghim đáy, ngoài vùng cuộn; Trước/Sau không làm nó nhảy chỗ dù hai trang có độ dài stack khác nhau.
        [Test]
        public void Footer_StaysPinned_AndTheWindowKeepsItsMaxHeight_WhenNavigating()
        {
            var frames = new System.Text.StringBuilder();
            for (var i = 0; i < 40; i++)
                frames.Append($"Harvest.Gameplay.Piece{i}:Step{i} (UnityEngine.EventSystems.PointerEventData) (at Assets/Piece{i}.cs:{i + 1})\n");
            LogRecorder.Receive("long", frames.ToString(), LogType.Error);
            LogRecorder.Receive("short", null, LogType.Log);
            Open();
            panel.Push(LogDetailPage.For(LogModel.Shared, Item("long")));

            var footer = Bar();
            var window = (VisualElement)TestPanel.Field(panel, "window");
            Assert.IsFalse(TestPanel.ScrollOf(panel).contentContainer.Contains(footer), "footer nằm trong vùng cuộn");
            Assert.AreSame(window, footer.parent);
            TestPanel.Layout(panel);
            var max = window.parent.layout.height * (float)TestPanel.Field(panel, "maxScreenHeight");
            var height = window.layout.height;
            Assert.AreEqual(max, height, 2f, "trang chi tiết cao tối đa cố định");
            Assert.AreEqual(window.worldBound.yMax - 18f, footer.worldBound.yMax, 2f, "footer ghim đáy window");
            var bottom = footer.worldBound.yMax;

            TestPanel.Click(BarButton("Next"));
            TestPanel.Layout(panel);
            Assert.IsTrue(TestPanel.LabelsOf(panel).Any(l => l.Contains("short")));
            Assert.AreEqual(height, window.layout.height, 1f);
            Assert.AreEqual(bottom, Bar().worldBound.yMax, 1f);
        }

        /// Log native: dòng tiếp theo là chữ thường, hiện nguyên văn — qua bộ đọc frame C# thì `v12.3.0` thành `3.0`.
        [Test]
        public void NativeLog_ShowsItsFollowingLinesVerbatim()
        {
            LogRecorder.ReceiveNative(System.DateTime.Now, LogType.Error, "AndroidRuntime", "FATAL EXCEPTION: main",
                "Initializing SDK v12.3.0\n\tat com.x.Y.z(Y.java:12)");
            Open();
            panel.Push(LogDetailPage.For(LogModel.Shared, Item("FATAL EXCEPTION: main")));

            var labels = TestPanel.LabelsOf(panel);
            Assert.IsTrue(labels.Any(l => l.Contains("Initializing SDK v12.3.0")), string.Join(" | ", labels));
            Assert.IsTrue(labels.Any(l => l.Contains("com.x.Y.z(Y.java:12)")), string.Join(" | ", labels));
            Assert.IsFalse(labels.Any(l => l.Contains("Stack trace")));
        }

        /// Frame engine liền nhau gộp thành một dòng (số frame + tên frame đầu); bấm là mở hết, bấm "Gộp" là gộp lại.
        [Test]
        public void EngineFrameRuns_CollapseToOneRow_AndExpandOnTap()
        {
            const string stack =
                "Harvest.ItemPiece:OnPointerUp (UnityEngine.EventSystems.PointerEventData) (at Assets/ItemPiece.cs:212)\n" +
                "UnityEngine.EventSystems.ExecuteEvents:Execute (UnityEngine.EventSystems.IPointerUpHandler,UnityEngine.EventSystems.BaseEventData)\n" +
                "UnityEngine.EventSystems.EventSystem:Update ()\n" +
                "Harvest.GameLoop:Update () (at Assets/GameLoop.cs:31)\n";
            LogDetailPage.ShowEngineFrames = false;
            try
            {
                LogRecorder.Receive("boom", stack, LogType.Error);
                Open();
                panel.Push(LogDetailPage.For(LogModel.Shared, Item("boom")));

                var labels = TestPanel.LabelsOf(panel);
                Assert.IsTrue(labels.Exists(l => l.Contains("2 frame engine")), string.Join(" | ", labels));
                Assert.IsFalse(labels.Exists(l => l.Contains("EventSystem.Update")), "frame đã gộp không hiện riêng");
                Assert.IsTrue(labels.Exists(l => l.Contains("GameLoop.Update")), "frame game sau đoạn gộp vẫn hiện");

                TestPanel.ClickRowContaining(panel, "2 frame engine");
                labels = TestPanel.LabelsOf(panel);
                Assert.IsTrue(labels.Exists(l => l.Contains("EventSystem.Update")));
                Assert.IsTrue(labels.Exists(l => l.Contains("Gộp frame engine")));
            }
            finally { LogDetailPage.ShowEngineFrames = false; }
        }

        /// Mỗi frame là một row dựng lại ở mỗi Trước/Sau: chỉ hiện MAX_FRAMES frame đầu + một dòng "… còn N".
        [Test]
        public void LongStack_ShowsTheFirstFramesAndARemainderRow_CopyKeepsEveryFrame()
        {
            var frames = new System.Text.StringBuilder();
            for (var i = 0; i < 100; i++)
                frames.Append($"Harvest.Gameplay.Piece{i}:Step{i} (UnityEngine.EventSystems.PointerEventData) (at Assets/Piece{i}.cs:{i + 1})\n");
            LogRecorder.Receive("deep", frames.ToString(), LogType.Error);
            Open();
            panel.Push(LogDetailPage.For(LogModel.Shared, Item("deep")));

            var labels = TestPanel.LabelsOf(panel);
            Assert.AreEqual(LogDetailPage.MAX_FRAMES, labels.Count(l => l.Contains(".cs:")));
            Assert.IsTrue(labels.Any(l => l.Contains("… còn 40 frame")), string.Join(" | ", labels.Skip(60)));
            // Nội dung + "Stack trace" + 60 frame + dòng "…".
            Assert.LessOrEqual(labels.Count, LogDetailPage.MAX_FRAMES + 3);

            TestPanel.Click(BarButton("Primary"));
            StringAssert.Contains("Assets/Piece99.cs:100", GUIUtility.systemCopyBuffer);
        }

        /// Đỏ / vàng cho lỗi / cảnh báo; Log thường để màu tiêu đề mặc định, không tô mờ như trang bị tắt.
        [Test]
        public void Title_ColorsOnlyWarningsAndErrors()
        {
            LogRecorder.Receive("plain", null, LogType.Log);
            LogRecorder.Receive("careful", null, LogType.Warning);
            Open();
            Assert.AreEqual("Log", LogDetailPage.For(LogModel.Shared, Item("plain")).Title);
            StringAssert.Contains($"<color={Palette.WARN}>", LogDetailPage.For(LogModel.Shared, Item("careful")).Title);
        }

        /// Trang dưới là trang thường cao cố định có dòng address như trang chi tiết: cùng chiều cao window, cùng header —
        /// chỉ khác footer. (Trang log thì giấu hẳn vùng cuộn, không so được.)
        [Test]
        public void LeavingTheDetail_HidesTheFooter_AndGivesTheScrollAreaItsHeightBack()
        {
            LogRecorder.Receive("boom", STACK, LogType.Error);
            LogModel.Shared.Pull();
            panel.Show(new DebugPage("plain", p =>
            {
                for (var i = 0; i < 40; i++) p.AddButton("row " + i, () => { });
            }, subtitle: "x.y", fixedHeight: true));
            var scroll = TestPanel.ScrollOf(panel);
            TestPanel.Layout(panel);
            var full = scroll.layout.height;

            panel.Push(LogDetailPage.For(LogModel.Shared, Item("boom")));
            var footer = Bar();
            TestPanel.Layout(panel);
            // Footer thế chỗ tab bar ở đáy: vùng cuộn kết thúc trên footer, không bị footer đè.
            Assert.IsFalse(TestPanel.Find<VisualElement>(panel, "Tabs").Shown(), "trang có footer ẩn tab bar");
            Assert.LessOrEqual(scroll.worldBound.yMax, footer.worldBound.yMin + 1f, "footer phải lấy chỗ của vùng cuộn");

            panel.Pop();
            TestPanel.Layout(panel);
            Assert.IsFalse(footer.Shown());
            Assert.AreEqual(full, scroll.layout.height, 1f);
        }
    }
}
