using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Row nhập ngay trên dòng của trang Lệnh: −/+ trên số, nút chọn cho enum / Node.Choice ít lựa chọn, ô đối số + ▶,
    /// xác nhận hai lần bấm, chip cho tiêu đề phụ. Dựng bằng panel thật từ prefab; thời gian (giữ nút, hẹn giờ) đưa vào bằng tay.
    ///
    /// P3b (uitk-mainline): viết lại từ bản uGUI — cùng hành vi, đọc UI qua element của UI Toolkit (InlineControls, Button,
    /// TextField) thay cho RectTransform / TMP; bấm qua TestPanel.Click, gõ qua TextField.value, Enter qua KeyDownEvent.
    public class InlineRowsTests
    {
        public enum Mood { Calm, Happy, Angry }

        [System.Flags]
        public enum Perks { A = 1, B = 2 }

        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;
        private float now;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            registered.Clear();
            now = 0f;
            DebugHubPanel.Clock = () => now;
            panel = TestPanel.Build();
        }

        [TearDown]
        public void TearDown()
        {
            DebugHubPanel.Clock = () => Time.unscaledTime;
            foreach (var node in registered) DebugHub.Remove(node);
            registered.Clear();
            TestPanel.Destroy(panel);
            prefs.Restore();
        }

        private T Track<T>(T node) where T : DebugNode
        {
            registered.Add(node);
            return node;
        }

        private DebugHubRow Row(string section, string name)
        {
            var row = TestPanel.SectionRows(panel, section).FirstOrDefault(r => r.label.text.StartsWith(name));
            Assert.IsNotNull(row, $"không thấy row \"{name}\" trong mục \"{section}\"");
            return row;
        }

        private static List<string> Lines() => Recents.All.Select(item => item.Line).ToList();

        /// Khối điều khiển đã xuống dòng dưới nhãn (đọc từ layout).
        private static bool Stacked(DebugHubRow row) =>
            row.Inline.Group.layout.yMin >= row.column.layout.yMax - 1f;

        /// Hai lượt layout: lượt đầu cho bề ngang, GeometryChanged của nhãn đặt bề ngang tối thiểu của cột tên, lượt hai xếp lại.
        private void Layout()
        {
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);
        }

        /// Bug đã sửa ở bản uGUI: ở cửa sổ hẹp khối −/+ chiếm hết bề ngang, nhãn bị bẻ từng vài chữ (`Sele / ct / Leve / l`). Tên
        /// không vừa một dòng cạnh khối thì khối xuống dòng dưới nhãn, nhãn lấy lại cả bề ngang; đủ chỗ thì giữ một dòng.
        [Test]
        public void Stepper_MovesBelowTheLabel_WhenTheNameDoesNotFitBesideIt()
        {
            var value = 1;
            Track(DebugHub.AddValue(null, "inlstack.Một tên rất dài cho một giá trị có nút cộng trừ ở bên phải",
                "d", () => value, v => value = v));
            Track(DebugHub.AddValue(null, "inlstack.n", "d", () => value, v => value = v));
            panel.ShowFromRoot(CommandsPage.Root());
            TestPanel.SectionRows(panel, "inlstack");
            Layout();

            var rows = TestPanel.SectionRows(panel, "inlstack");
            var longRow = rows.First(r => r.label.text.StartsWith("Một tên"));
            Assert.IsTrue(Stacked(longRow), "tên dài: khối xuống dòng");
            Assert.Greater(longRow.column.layout.width, longRow.Inline.Body.layout.width - 40f,
                "nhãn của row xuống dòng lấy lại cả bề ngang");
            // Tên ngắn: chỉ xuống dòng khi phần cạnh khối hẹp hơn ngưỡng (khung EditMode theo cỡ Game view).
            var shortRow = rows.First(r => r.label.text.StartsWith("n\n"));
            var beside = shortRow.Inline.Body.layout.width - shortRow.Inline.Group.layout.width;
            Assert.AreEqual(beside < DebugHubPanel.MIN_LABEL_WIDTH, Stacked(shortRow), $"beside={beside}");

            // Vá lại (nhịp Live / Refresh): không xuống dòng hai lần, cao như cũ.
            var height = longRow.layout.height;
            panel.Refresh();
            Layout();
            longRow = TestPanel.SectionRows(panel, "inlstack").First(r => r.label.text.StartsWith("Một tên"));
            Assert.AreEqual(height, longRow.layout.height, 1f);
        }

        #region Number stepper

        [Test]
        public void NumberRow_HasStepButtons_AndTheTypableValue()
        {
            var count = 5;
            Track(DebugHub.AddValue(null, "inlnum.count", "d", () => count, v => count = v));
            panel.ShowFromRoot(CommandsPage.Root());

            var row = Row("inlnum", "count");

            Assert.IsNotNull(row.Inline);
            Assert.IsNotNull(row.Inline.Minus);
            Assert.IsNotNull(row.Inline.Plus);
            Assert.AreEqual("5", row.Inline.Value.value);
            Assert.AreSame(row.Inline.Value, row.input, "row số vẫn là row có ô nhập");
            Assert.IsNull(row.Inline.Args, "không có ô đối số");
            Assert.IsNull(row.Inline.Segments, "không có nút chọn");
        }

        /// Bấm = một bước; Shift = ×10.
        [Test]
        public void Step_ClickIsOne_ShiftIsTen()
        {
            var count = 5;
            Track(DebugHub.AddValue(null, "inlnum.count", "d", () => count, v => count = v));
            panel.ShowFromRoot(CommandsPage.Root());
            var inline = Row("inlnum", "count").Inline;

            inline.BeginHold(1, false, now);
            inline.EndHold();
            Assert.AreEqual(6, count);
            Assert.AreEqual("6", inline.Value.value, "ô giá trị cập nhật tại chỗ, không dựng lại trang");

            inline.BeginHold(-1, true, now);
            inline.EndHold();
            Assert.AreEqual(-4, count);
            Assert.AreEqual("-4", inline.Value.value);
        }

        /// Nút −/+ thật: PointerDown là một bước ngay (không chờ nhả), PointerUp thôi giữ.
        [Test]
        public void StepButton_PressSteps_ReleaseStopsHolding()
        {
            var count = 5;
            Track(DebugHub.AddValue(null, "inlnum.count", "d", () => count, v => count = v));
            panel.ShowFromRoot(CommandsPage.Root());
            TestPanel.SectionRows(panel, "inlnum");
            TestPanel.Layout(panel);
            var inline = Row("inlnum", "count").Inline;
            var position = inline.Plus.worldBound.center;

            using (var down = TestPanel.MouseEvent(EventType.MouseDown, position)) TestPanel.SendMouse(inline.Plus, down);
            Assert.AreEqual(6, count);
            Assert.IsTrue(inline.Holding);
            Assert.IsTrue(panel.LiveRefreshPaused, "đang giữ −/+: trang Live không dựng lại");

            TestPanel.Mouse(inline.Plus, EventType.MouseUp, position);
            Assert.IsFalse(inline.Holding);
            Assert.AreEqual(6, count);
        }

        [Test]
        public void Step_Float_DefaultsToOneTenth_AndHonoursStep_WithoutDrift()
        {
            var f = 0.2f;
            var d = 1.0;
            Track(DebugHub.AddValue(null, "inlnum.f", "d", () => f, v => f = v));
            Track(DebugHub.AddValue(null, "inlnum.d", "d", () => d, v => d = v).Step(0.25));
            panel.ShowFromRoot(CommandsPage.Root());

            var floatRow = Row("inlnum", "f").Inline;
            floatRow.StepBy(1);
            floatRow.StepBy(1);
            floatRow.StepBy(1);
            Assert.AreEqual("0.5", floatRow.Value.value);
            Assert.AreEqual(0.5f, f, 1e-6f);

            var doubleRow = Row("inlnum", "d").Inline;
            doubleRow.StepBy(1);
            doubleRow.StepBy(-3);
            Assert.AreEqual(0.5, d, 1e-9);
        }

        [Test]
        public void Step_ClampsToTheRange_AndStopsAtTheEdge()
        {
            var level = 9;
            Track(DebugHub.AddValue(null, "inlnum.level", "d", () => level, v => level = v).Range(0, 10));
            panel.ShowFromRoot(CommandsPage.Root());
            var inline = Row("inlnum", "level").Inline;

            inline.StepBy(5);
            Assert.AreEqual(10, level);

            inline.StepBy(1);
            Assert.AreEqual(10, level, "đã ở biên: không bước nữa");

            inline.StepBy(-100);
            Assert.AreEqual(0, level);
        }

        /// Kiểu số khác int: kẹp theo kiểu (byte không xuống dưới 0).
        [Test]
        public void Step_OtherNumericTypes_ClampToTheirOwnLimits()
        {
            byte b = 2;
            Track(DebugHub.AddValue(null, "inlnum.byte", "d", () => b, v => b = v));
            panel.ShowFromRoot(CommandsPage.Root());

            Row("inlnum", "byte").Inline.StepBy(-10);

            Assert.AreEqual(0, b);
        }

        /// Giữ nút: sau 380 ms lặp mỗi 65 ms; từ lần lặp thứ 13 mỗi lần ×10. Đồng hồ đưa vào tay.
        [Test]
        public void Hold_RepeatsAfterTheDelay_AndBoostsAfterTwelveRepeats()
        {
            var hold = new StepHold();
            hold.Press(0f);
            Assert.AreEqual(0, hold.Due(StepHold.DELAY - 0.01f), "chưa tới hạn");
            Assert.AreEqual(1, hold.Due(StepHold.DELAY + 0.001f), "lần lặp đầu");
            for (var repeat = 2; repeat <= StepHold.BOOST_AFTER; repeat++)
                Assert.AreEqual(1, hold.Due(StepHold.DELAY + StepHold.INTERVAL * (repeat - 1) + 0.002f), $"lần lặp {repeat}");
            Assert.AreEqual(StepHold.BOOST,
                hold.Due(StepHold.DELAY + StepHold.INTERVAL * StepHold.BOOST_AFTER + 0.002f), "lần lặp thứ 13 ×10");

            hold.Release();
            Assert.AreEqual(0, hold.Due(100f), "nhả rồi không lặp nữa");
        }

        [Test]
        public void Hold_OnTheRow_StepsOnPressThenRepeats_AndStopsOnRelease()
        {
            var count = 0;
            Track(DebugHub.AddValue(null, "inlnum.count", "d", () => count, v => count = v));
            panel.ShowFromRoot(CommandsPage.Root());
            var inline = Row("inlnum", "count").Inline;

            inline.BeginHold(1, false, 0f);
            Assert.AreEqual(1, count);
            inline.Tick(0.2f);
            Assert.AreEqual(1, count, "chưa tới 380 ms");
            inline.Tick(0.39f);
            Assert.AreEqual(2, count);

            // Nhịp lặp do panel đưa vào mỗi frame (TickTimers).
            now = 0.39f + StepHold.INTERVAL + 0.001f;
            panel.TickTimers();
            Assert.AreEqual(3, count);

            inline.EndHold();
            inline.Tick(5f);
            now = 5f;
            panel.TickTimers();
            Assert.AreEqual(3, count);
        }

        /// Kéo ngang trên nhãn: 6 pixel một bước, phần dư giữ lại; Shift ×10. Cuộn chuột trên row: một bước. Chỉ bật ở Gọn.
        [Test]
        public void Scrub_SixPixelsPerStep_OnlyInCompact()
        {
            var count = 0;
            Track(DebugHub.AddValue(null, "inlnum.count", "d", () => count, v => count = v));
            panel.ShowFromRoot(CommandsPage.Root());
            Assert.IsFalse(Row("inlnum", "count").Inline.GesturesEnabled, "Thoáng: không cuộn/kéo, trang cuộn như thường");

            panel.Density = DebugHubDensity.Compact;
            var inline = Row("inlnum", "count").Inline;
            Assert.IsTrue(inline.GesturesEnabled);

            inline.Scrub(6f, false);
            Assert.AreEqual(1, count);
            inline.Scrub(3f, false);
            Assert.AreEqual(1, count);
            inline.Scrub(3f, false);
            Assert.AreEqual(2, count, "hai nửa bước cộng dồn");
            inline.Scrub(-6f, true);
            Assert.AreEqual(-8, count);

            using (var wheel = WheelEvent.GetPooled(new Event { type = EventType.ScrollWheel, delta = new Vector2(0f, -1f) }))
            {
                wheel.target = inline.Body;
                inline.Body.SendEvent(wheel);
            }
            Assert.AreEqual(-7, count, "lăn lên: +1");
        }

        /// Kịch bản kéo ngang thật (7.4): PointerDown trên nhãn, kéo ngang quá ngưỡng là row giành pointer và tua; vùng cuộn không
        /// cuộn. Kéo dọc thì row nhường cho vùng cuộn.
        [Test]
        public void Scrub_DraggingTheLabelSideways_StepsAndKeepsThePageStill()
        {
            var count = 0;
            Track(DebugHub.AddValue(null, "inlnum.count", "d", () => count, v => count = v));
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(CommandsPage.Root());
            TestPanel.SectionRows(panel, "inlnum");
            TestPanel.Layout(panel);
            var row = Row("inlnum", "count");
            var start = row.label.worldBound.center;
            var scroll = TestPanel.ScrollOf(panel);
            var offset = scroll.scrollOffset.y;

            using (var down = TestPanel.MouseEvent(EventType.MouseDown, start)) TestPanel.SendMouse(row.label, down);
            for (var x = 6f; x <= 60f; x += 6f) TestPanel.Mouse(row.label, EventType.MouseDrag, start + new Vector2(x, 0f));
            Assert.IsTrue(row.Inline.Body.HasPointerCapture(PointerId.mousePointerId), "row giành pointer để tua");
            TestPanel.Mouse(row.label, EventType.MouseUp, start + new Vector2(60f, 0f));

            Assert.GreaterOrEqual(count, 7, "≥ (60 − 12) / 6 bước");
            Assert.AreEqual(offset, scroll.scrollOffset.y, 0.5f, "trang không cuộn");
            Assert.IsFalse(row.Inline.Body.HasPointerCapture(PointerId.mousePointerId));
        }

        /// Bước không ghi Gần đây từng lần: ghi một lần ~0,6 s sau bước cuối.
        [Test]
        public void Steps_RecordOneRecent_AfterTheUserStops()
        {
            var count = 0;
            Track(DebugHub.AddValue(null, "inlnum.count", "d", () => count, v => count = v));
            panel.ShowFromRoot(CommandsPage.Root());
            var inline = Row("inlnum", "count").Inline;

            inline.StepBy(1);
            now = 0.3f;
            inline.StepBy(1);
            now = 0.6f;
            inline.StepBy(1);
            now = 1.0f;
            panel.TickTimers();
            Assert.AreEqual(0, Recents.All.Count, "chưa dừng đủ 0,6 s sau bước cuối");

            now = 1.3f;
            panel.TickTimers();
            CollectionAssert.AreEqual(new[] { "inlnum.count 3" }, Lines());

            now = 5f;
            panel.TickTimers();
            Assert.AreEqual(1, Recents.All.Count, "ghi một lần, không lặp");
        }

        /// Đổi trang giữa lúc đang chờ thì ghi ngay, không mất.
        [Test]
        public void PendingStep_IsRecordedWhenThePageChanges()
        {
            var count = 0;
            Track(DebugHub.AddValue(null, "inlnum.count", "d", () => count, v => count = v));
            panel.ShowFromRoot(CommandsPage.Root());
            Row("inlnum", "count").Inline.StepBy(2);

            panel.Push(new DebugPage("other", p => p.AddText("x")));

            CollectionAssert.AreEqual(new[] { "inlnum.count 2" }, Lines());
        }

        /// Gõ tay vào ô giá trị vẫn chốt như ô nhập cũ (và ghi Gần đây ngay).
        [Test]
        public void TypingTheValue_StillCommitsOnEndEdit()
        {
            var count = 1;
            Track(DebugHub.AddValue(null, "inlnum.count", "d", () => count, v => count = v));
            panel.ShowFromRoot(CommandsPage.Root());
            var inline = Row("inlnum", "count").Inline;

            TestPanel.Submit(inline.Value, "42");

            Assert.AreEqual(42, count);
            CollectionAssert.AreEqual(new[] { "inlnum.count 42" }, Lines());

            inline.StepBy(1);
            Assert.AreEqual(43, count);
            TestPanel.Submit(inline.Value, "50");
            Assert.AreEqual(50, count, "bước xong ô gõ vẫn nhận giá trị khác chữ đang hiện");
        }

        /// Số nullable, số `.Confirms()` và read-only không có −/+: vẫn ô nhập / dòng chữ như trước.
        [Test]
        public void NullableConfirmingAndReadOnlyNumbers_KeepTheirOldRows()
        {
            int? maybe = null;
            var wipe = 1;
            Track(DebugHub.AddValue(null, "inlnum.maybe", "d", () => maybe, v => maybe = v));
            Track(DebugHub.AddValue(null, "inlnum.wipe", "d", () => wipe, v => wipe = v).Confirms());
            Track(DebugHub.AddValue<int>(null, "inlnum.ro", "d", () => 3, null));
            panel.ShowFromRoot(CommandsPage.Root());

            Assert.IsNull(Row("inlnum", "maybe").Inline);
            Assert.IsNotNull(Row("inlnum", "maybe").input);
            Assert.IsNull(Row("inlnum", "wipe").Inline);
            Assert.IsNull(Row("inlnum", "ro").Inline);
        }

        /// Controls ở Thoáng cao ≥ 44 px (132 đơn vị ở canvas 1080 = 44 px ở viewport 360); Gọn nhỏ hơn.
        [Test]
        public void Controls_KeepTouchSize_InComfy_AndShrinkInCompact()
        {
            var count = 0;
            Track(DebugHub.AddValue(null, "inlnum.count", "d", () => count, v => count = v));
            panel.ShowFromRoot(CommandsPage.Root());
            TestPanel.SectionRows(panel, "inlnum");
            TestPanel.Layout(panel);
            const float phoneScale = 360f / 1080f;
            // Sai số 1 đơn vị: Yoga làm tròn cỡ theo pixel thật (hệ số cỡ của panel khác 1).

            var comfy = Row("inlnum", "count").Inline;
            Assert.GreaterOrEqual(comfy.Plus.layout.height * phoneScale, 44f - 1f * phoneScale);
            Assert.GreaterOrEqual(comfy.Plus.layout.width * phoneScale, 44f - 1f * phoneScale);
            Assert.GreaterOrEqual(comfy.Value.layout.height * phoneScale, 44f - 1f * phoneScale);
            var comfyHeight = comfy.Plus.layout.height;

            panel.Density = DebugHubDensity.Compact;
            TestPanel.Layout(panel);
            var compact = Row("inlnum", "count").Inline;
            Assert.Less(compact.Plus.layout.height, comfyHeight);
        }

        /// Lượt vá (trang Live, Refresh) giữ nguyên element của row inline, chỉ gán lại chữ và hành động (D3).
        [Test]
        public void InlineRows_ArePatchedInPlace()
        {
            var count = 1;
            var mood = Mood.Calm;
            Track(DebugHub.AddValue(null, "inlpatch.count", "d", () => count, v => count = v).Presets(10));
            Track(DebugHub.AddValue(null, "inlpatch.mood", "d", () => mood, v => mood = v));
            Track(DebugHub.Add<int>(null, "inlpatch.take", "d", _ => { }));
            panel.ShowFromRoot(CommandsPage.Root());
            var before = TestPanel.SectionRows(panel, "inlpatch");
            var patches = panel.PatchCount;

            count = 7;
            mood = Mood.Angry;
            panel.Refresh();

            Assert.AreEqual(patches + 1, panel.PatchCount, "vá được, không dựng lại");
            var after = TestPanel.SectionRows(panel, "inlpatch");
            CollectionAssert.AreEqual(before, after, "cùng element");
            Assert.AreEqual("7", Row("inlpatch", "count").Inline.Value.value);
            Assert.AreEqual(2, Row("inlpatch", "mood").Inline.Selected);
        }

        #endregion

        #region Segments

        [Test]
        public void Enum_UpToFourValues_IsSegments_AndPickingAppliesAndMovesTheHighlight()
        {
            var mood = Mood.Calm;
            Track(DebugHub.AddValue(null, "inlseg.mood", "d", () => mood, v => mood = v));
            panel.ShowFromRoot(CommandsPage.Root());
            var row = Row("inlseg", "mood");
            var inline = row.Inline;

            Assert.IsNotNull(inline);
            Assert.AreEqual(3, inline.Segments.Count(s => s.Shown()));
            StringAssert.Contains("Happy", inline.Segments[1].text);
            Assert.IsTrue(TestPanel.On(inline.Segments[0]), "lựa chọn hiện tại sáng");
            Assert.IsFalse(TestPanel.On(inline.Segments[1]));

            TestPanel.Click(inline.Segments[1]);

            Assert.AreEqual(Mood.Happy, mood);
            Assert.IsTrue(TestPanel.On(inline.Segments[1]), "chỗ sáng chuyển sang lựa chọn mới");
            Assert.IsFalse(TestPanel.On(inline.Segments[0]));
            CollectionAssert.AreEqual(new[] { "inlseg.mood Happy" }, Lines());
            Assert.IsNotNull(row.more, "enum vẫn có nút … (Watch/Gán)");
            Assert.IsTrue(row.more.Shown());
        }

        /// enum nhiều hơn 4 giá trị, hoặc [Flags]: giữ trang chọn / ô nhập như trước.
        [Test]
        public void Enum_MoreThanFour_OrFlags_KeepTheirOldRows()
        {
            var level = LogType.Log;
            var perks = Perks.A;
            Track(DebugHub.AddValue(null, "inlseg.level", "d", () => level, v => level = v));
            Track(DebugHub.AddValue(null, "inlseg.perks", "d", () => perks, v => perks = v));
            panel.ShowFromRoot(CommandsPage.Root());

            Assert.IsNull(Row("inlseg", "level").Inline, "LogType có 5 giá trị");
            StringAssert.StartsWith("level:", Row("inlseg", "level").label.text);
            Assert.IsNull(Row("inlseg", "perks").Inline, "[Flags] không thành nút chọn");
        }

        [Test]
        public void Choice_UpToFour_IsSegments_ButLongOrManyOptionsKeepThePicker()
        {
            var picked = "an";
            var node = Node.Choice("to", () => picked, v => picked = v, () => new[] { "an", "bình", "cường" });
            var many = Node.Choice("many", () => "a", _ => { }, () => new[] { "a", "b", "c", "d", "e" });
            var wordy = Node.Choice("wordy", () => "a", _ => { },
                () => new[] { "người nhận thứ nhất", "người nhận thứ hai" });
            panel.ShowFromRoot(new DebugPage("form", p =>
            {
                foreach (var n in new DebugNode[] { node, many, wordy })
                    NodeRenderer.Render(p, n, (target, values) => NodeRenderer.RunInspect(p, target, values));
            }));
            var rows = TestPanel.Rows(panel);

            Assert.IsNotNull(rows[0].Inline);
            Assert.AreEqual(3, rows[0].Inline.Segments.Count(s => s.Shown()));
            TestPanel.Click(rows[0].Inline.Segments[2]);
            Assert.AreEqual("cường", picked);

            Assert.IsNull(rows[1].Inline, "5 lựa chọn: trang chọn");
            Assert.IsNull(rows[2].Inline, "chữ quá dài để vừa một hàng: trang chọn");
        }

        /// Chọn lựa chọn của một node Confirms(): vẫn qua trang xác nhận, chưa sáng lựa chọn mới.
        [Test]
        public void Segments_OnAConfirmingValue_StillAskBeforeApplying()
        {
            var mood = Mood.Calm;
            Track(DebugHub.AddValue(null, "inlseg.mood", "d", () => mood, v => mood = v).Confirms());
            panel.ShowFromRoot(CommandsPage.Root());
            var inline = Row("inlseg", "mood").Inline;

            TestPanel.Click(inline.Segments[1]);

            Assert.AreEqual(Mood.Calm, mood);
            Assert.AreEqual(2, panel.StackDepth, "trang xác nhận");
            Assert.IsFalse(TestPanel.On(inline.Segments[1]));
        }

        #endregion

        #region Inline args

        [Test]
        public void Action_OneOrTwoSimpleParams_IsInline_OthersKeepTheInputPage()
        {
            Track(DebugHub.Add<int>(null, "inlarg.one", "d", _ => { }));
            Track(DebugHub.Add<int, string>(null, "inlarg.two", "d", (a, b) => { }));
            Track(DebugHub.Add<int, int, int>(null, "inlarg.three", "d", (a, b, c) => { }));
            Track(DebugHub.Add<Transform>(null, "inlarg.unity", "d", _ => { }));
            Track(DebugHub.Add<Perks>(null, "inlarg.flags", "d", _ => { }));
            panel.ShowFromRoot(CommandsPage.Root());

            Assert.AreEqual(1, Row("inlarg", "one").Inline.Args.Length);
            Assert.AreEqual(2, Row("inlarg", "two").Inline.Args.Length);
            Assert.IsNotNull(Row("inlarg", "two").Inline.Run.Q<DebugHubIcon>(), "▶ là icon vẽ, không phải ký tự");
            Assert.IsNull(Row("inlarg", "three").Inline, "3 tham số: trang nhập");
            Assert.IsNull(Row("inlarg", "unity").Inline, "object Unity: trang nhập");
            Assert.IsNull(Row("inlarg", "flags").Inline, "enum Flags: trang nhập");
        }

        [Test]
        public void InlineArgs_PlayRunsWithTheTypedValues_EnterRunsToo()
        {
            int number = 0;
            string text = null;
            Track(DebugHub.Add<int, string>(null, "inlarg.two", "d", (a, b) => { number = a; text = b; }).Stays());
            panel.ShowFromRoot(CommandsPage.Root());
            var inline = Row("inlarg", "two").Inline;

            inline.Args[0].value = "7";
            inline.Args[1].value = "hi";
            TestPanel.Click(inline.Run);
            Assert.AreEqual(7, number);
            Assert.AreEqual("hi", text);

            inline.Args[1].value = "again";
            TestPanel.Enter(inline.Args[1]);
            Assert.AreEqual("again", text, "Enter trong ô chạy như ▶");
            CollectionAssert.AreEqual(new[] { "inlarg.two 7 again", "inlarg.two 7 hi" }, Lines());
        }

        [Test]
        public void InlineArgs_InvalidValue_DoesNotRun_AndNamesTheParameter()
        {
            var ran = false;
            Track(DebugHub.Add<int>(null, "inlarg.one", "d", _ => ran = true, "amount"));
            panel.ShowFromRoot(CommandsPage.Root());
            var inline = Row("inlarg", "one").Inline;

            inline.Args[0].value = "abc";
            Assert.IsTrue(inline.Args[0].ClassListContains("inline__field--invalid"), "chữ đỏ ngay khi gõ");
            TestPanel.Click(inline.Run);

            Assert.IsFalse(ran);
            StringAssert.Contains("amount", panel.LastResult);
        }

        /// Nhớ theo path + số tham số, qua "khởi động lại" (gỡ rồi đăng ký lại, bỏ cache); chưa dùng thì `.Defaults()`.
        [Test]
        public void InlineArgs_AreRemembered_PerPathAndArity_AndSeededByDefaults()
        {
            var one = Track(DebugHub.Add<int>(null, "inlarg.go", "d", _ => { }).Defaults("12").Stays());
            Track(DebugHub.Add<int, int>(null, "inlarg.go", "d", (a, b) => { }).Stays());
            panel.ShowFromRoot(CommandsPage.Root());

            var oneRow = TestPanel.SectionRows(panel, "inlarg").First(r => r.label.text.Contains("1 args")).Inline;
            var twoRow = TestPanel.SectionRows(panel, "inlarg").First(r => r.label.text.Contains("2 args")).Inline;
            Assert.AreEqual("12", oneRow.Args[0].value, "chưa dùng: giá trị của .Defaults()");
            Assert.AreEqual("0", twoRow.Args[0].value);

            oneRow.Args[0].value = "9";
            TestPanel.Click(oneRow.Run);
            Assert.IsTrue(HubStore.HasKey(LastArgs.KEY));

            // Khởi động lại: gỡ node (xoá args trong RAM), quên cache, đăng ký lại với cùng .Defaults("12").
            DebugHub.Remove(one);
            registered.Remove(one);
            LastArgs.Unload();
            Track(DebugHub.Add<int>(null, "inlarg.go", "d", _ => { }).Defaults("12").Stays());
            panel.ShowFromRoot(CommandsPage.Root());

            oneRow = TestPanel.SectionRows(panel, "inlarg").First(r => r.label.text.Contains("1 args")).Inline;
            twoRow = TestPanel.SectionRows(panel, "inlarg").First(r => r.label.text.Contains("2 args")).Inline;
            Assert.AreEqual("9", oneRow.Args[0].value, "lần chạy trước thắng .Defaults()");
            Assert.AreEqual("0", twoRow.Args[0].value, "số tham số khác là mục khác");
        }

        /// Đang gõ trong ô đối số: lượt vá (trang Live) không đè chữ người dùng.
        [Test]
        public void InlineArgs_TypingSurvivesAPatch()
        {
            Track(DebugHub.Add<int>(null, "inlarg.one", "d", _ => { }).Stays());
            panel.ShowFromRoot(CommandsPage.Root());
            var inline = Row("inlarg", "one").Inline;

            inline.Args[0].value = "77";
            panel.Refresh();

            Assert.AreSame(inline, Row("inlarg", "one").Inline, "vá tại chỗ");
            Assert.AreEqual("77", inline.Args[0].value, "chữ đã gõ còn (đã lưu vào ArgsFor)");
        }

        #endregion

        #region Inline confirm

        [Test]
        public void ConfirmAction_FirstClickArms_SecondClickRuns_WithoutTheConfirmPage()
        {
            var ran = 0;
            Track(DebugHub.Add(null, "inlcf.wipe", "d", () => ran++).Confirms().Stays());
            panel.ShowFromRoot(CommandsPage.Root());
            var row = Row("inlcf", "wipe");
            var plain = row.label.text;

            TestPanel.Click(row.button);

            Assert.AreEqual(0, ran);
            Assert.AreEqual(1, panel.StackDepth, "không mở trang xác nhận");
            Assert.AreSame(row, panel.ArmedRow);
            Assert.AreEqual("Bấm lần nữa: " + plain, row.label.text);
            Assert.IsTrue(row.Armed, "lớp nền đỏ");

            TestPanel.Click(row.button);

            Assert.AreEqual(1, ran);
            Assert.IsNull(panel.ArmedRow);
            Assert.AreEqual(plain, row.label.text, "nhãn trả lại");
            Assert.IsFalse(row.Armed);
            Assert.IsTrue(row.Flashing, "chạy thì loé");
        }

        [Test]
        public void ConfirmAction_DisarmsAfterTwoAndAHalfSeconds()
        {
            var ran = 0;
            Track(DebugHub.Add(null, "inlcf.wipe", "d", () => ran++).Confirms().Stays());
            panel.ShowFromRoot(CommandsPage.Root());
            var row = Row("inlcf", "wipe");
            var plain = row.label.text;

            TestPanel.Click(row.button);
            now = 2.4f;
            panel.TickTimers();
            Assert.IsNotNull(panel.ArmedRow, "chưa hết 2,5 s");

            now = 2.6f;
            panel.TickTimers();
            Assert.IsNull(panel.ArmedRow);
            Assert.AreEqual(plain, row.label.text);
            Assert.IsFalse(row.Armed);

            TestPanel.Click(row.button);
            Assert.AreEqual(0, ran, "sau khi hết hạn, bấm là lên cò lại chứ không chạy");
            Assert.IsNotNull(panel.ArmedRow);
        }

        /// Lượt vá giữa lúc lên cò (Refresh do việc khác) giữ cò và chữ "Bấm lần nữa".
        [Test]
        public void ArmedRow_SurvivesAPatch()
        {
            var ran = 0;
            Track(DebugHub.Add(null, "inlcf.wipe", "d", () => ran++).Confirms().Stays());
            panel.ShowFromRoot(CommandsPage.Root());
            var row = Row("inlcf", "wipe");

            TestPanel.Click(row.button);
            panel.Refresh();

            Assert.AreSame(row, panel.ArmedRow);
            StringAssert.StartsWith("Bấm lần nữa: ", row.label.text);
            TestPanel.Click(row.button);
            Assert.AreEqual(1, ran);
            StringAssert.StartsWith("wipe", row.label.text);
        }

        /// Trang `live: true` dựng lại 4 lần/giây, nhưng không lúc một row đang lên cò (mất cò = bấm lần hai thành lần đầu) hay đang
        /// giữ −/+ (dựng lại nhả nút).
        [Test]
        public void LivePage_SkipsTheRebuild_WhileARowIsArmed_OrAStepperIsHeld()
        {
            var ran = 0;
            var count = 0;
            Track(DebugHub.Add(null, "inllive.wipe", "d", () => ran++).Confirms().Stays());
            Track(DebugHub.AddValue(null, "inllive.count", "d", () => count, v => count = v));
            var wipe = DebugRegistry.All.First(entry => entry.Path == "inllive.wipe");
            var counter = DebugRegistry.All.First(entry => entry.Path == "inllive.count");
            panel.ShowFromRoot(new DebugPage("Live", p =>
            {
                CommandsPage.Render(p, wipe, "wipe");
                CommandsPage.Render(p, counter, "count");
            }, live: true));
            DebugHubRow Find(string name) => TestPanel.Rows(panel).First(row => row.label != null && row.label.text.StartsWith(name));
            var t = 100f;
            Assert.IsTrue(panel.TickLive(t), "trang Live dựng lại theo nhịp");

            var row = Find("wipe");
            TestPanel.Click(row.button);
            Assert.AreSame(row, panel.ArmedRow);
            t += 1f;
            Assert.IsFalse(panel.TickLive(t), "đang lên cò: không dựng lại");
            Assert.AreSame(row, panel.ArmedRow);
            TestPanel.Click(row.button);
            Assert.AreEqual(1, ran, "bấm lần hai vẫn chạy");

            t += 1f;
            Assert.IsTrue(panel.TickLive(t));
            var inline = TestPanel.Rows(panel).First(r => r.Inline != null).Inline;
            inline.BeginHold(1, false, t);
            t += 1f;
            Assert.IsFalse(panel.TickLive(t), "đang giữ +: không dựng lại");
            Assert.IsTrue(inline.Holding);
            inline.EndHold();
            t += 1f;
            Assert.IsTrue(panel.TickLive(t));
        }

        [Test]
        public void ArmingAnotherRow_DisarmsThePreviousOne()
        {
            var ran = 0;
            Track(DebugHub.Add(null, "inlcf.a", "d", () => ran++).Confirms().Stays());
            Track(DebugHub.Add(null, "inlcf.b", "d", () => ran++).Confirms().Stays());
            panel.ShowFromRoot(CommandsPage.Root());
            var a = Row("inlcf", "a");
            var b = Row("inlcf", "b");
            var plainA = a.label.text;

            TestPanel.Click(a.button);
            TestPanel.Click(b.button);

            Assert.AreEqual(0, ran);
            Assert.AreSame(b, panel.ArmedRow);
            Assert.AreEqual(plainA, a.label.text);
            Assert.IsFalse(a.Armed);
        }

        /// ▶ của lệnh có đối số cũng hai lần bấm; Enter trong ô là một lần bấm ▶.
        [Test]
        public void ConfirmArgsAction_PlayArmsThenRuns()
        {
            var got = 0;
            Track(DebugHub.Add<int>(null, "inlcf.take", "d", v => got = v).Confirms().Stays());
            panel.ShowFromRoot(CommandsPage.Root());
            var row = Row("inlcf", "take");

            row.Inline.Args[0].value = "5";
            TestPanel.Click(row.Inline.Run);
            Assert.AreEqual(0, got);
            Assert.AreSame(row, panel.ArmedRow);

            TestPanel.Enter(row.Inline.Args[0]);
            Assert.AreEqual(5, got);
            Assert.AreEqual(1, panel.StackDepth);
        }

        /// Trang xác nhận còn cho mọi đường không phải bấm một row lệnh (ở đây: gọi thẳng cửa vào Run, như nút Chạy của trang nhập).
        [Test]
        public void ConfirmPage_IsStillUsed_WhenTheRunDoesNotComeFromARowClick()
        {
            var ran = 0;
            Track(DebugHub.Add(null, "inlcf.wipe", "d", () => ran++).Confirms().Stays());
            panel.ShowFromRoot(CommandsPage.Root());
            Assert.IsTrue(DebugRegistry.Find("inlcf.wipe", 0, out var entry));

            CommandsPage.Run(panel, entry, System.Array.Empty<string>());

            Assert.AreEqual(0, ran);
            Assert.AreEqual(2, panel.StackDepth);
        }

        #endregion

        /// Row số / nút chọn / ô đối số rộng cả hàng: lưới hai cột của Gọn không ghép nó cạnh row hẹp.
        [Test]
        public void CompactGrid_NeverPairsInlineRows()
        {
            var count = 0;
            var mood = Mood.Calm;
            Track(DebugHub.Add(null, "inlgrid.a", "d", () => { }));
            Track(DebugHub.AddValue(null, "inlgrid.count", "d", () => count, v => count = v));
            Track(DebugHub.AddValue(null, "inlgrid.mood", "d", () => mood, v => mood = v));
            Track(DebugHub.Add<int>(null, "inlgrid.take", "d", _ => { }));
            Track(DebugHub.Add(null, "inlgrid.z", "d", () => { }));
            panel.GridMinWindowWidth = 0f;
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(CommandsPage.Root());

            foreach (var name in new[] { "count", "mood", "take" })
                Assert.IsNull(TestPanel.PairOf(Row("inlgrid", name)), $"{name}: row inline giữ cả hàng, không trong một hàng hai cột");
            Assert.IsNull(TestPanel.PairOf(Row("inlgrid", "a")), "a đứng trước row rộng: lẻ");
        }
    }
}
