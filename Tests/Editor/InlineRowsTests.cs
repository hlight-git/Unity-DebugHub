using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub.Tests
{
    /// Row nhập ngay trên dòng của trang Lệnh: −/+ trên số, nút chọn cho enum / Node.Choice ít lựa chọn, ô đối số + ▶,
    /// xác nhận hai lần bấm, chip cho tiêu đề phụ. Dựng bằng panel thật từ prefab; thời gian (giữ nút, hẹn giờ) đưa vào bằng tay.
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

        #region Number stepper

        [Test]
        public void NumberRow_HasStepButtons_AndTheTypableValue()
        {
            var count = 5;
            Track(DebugHub.AddValue(null, "inlnum.count", "d", () => count, v => count = v));
            panel.ShowFromRoot(CommandsPage.Root());

            var row = Row("inlnum", "count");

            Assert.IsNotNull(row.Inline);
            Assert.IsTrue(row.Inline.Minus.gameObject.activeSelf);
            Assert.IsTrue(row.Inline.Plus.gameObject.activeSelf);
            Assert.AreEqual("5", row.Inline.Value.text);
            Assert.AreSame(row.Inline.Value, row.input, "row số vẫn là row có ô nhập");
            Assert.IsFalse(row.Inline.Args[0].gameObject.activeSelf);
            Assert.IsFalse(row.Inline.Segments[0].gameObject.activeSelf);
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
            Assert.AreEqual("6", inline.Value.text, "ô giá trị cập nhật tại chỗ, không dựng lại trang");

            inline.BeginHold(-1, true, now);
            inline.EndHold();
            Assert.AreEqual(-4, count);
            Assert.AreEqual("-4", inline.Value.text);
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
            Assert.AreEqual("0.5", floatRow.Value.text);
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

            inline.EndHold();
            inline.Tick(5f);
            Assert.AreEqual(2, count);
        }

        /// Kéo ngang trên nhãn: 6 pixel một bước, phần dư giữ lại; Shift ×10. Chỉ bật ở Gọn.
        [Test]
        public void Scrub_SixPixelsPerStep_OnlyInCompact()
        {
            var count = 0;
            Track(DebugHub.AddValue(null, "inlnum.count", "d", () => count, v => count = v));
            panel.ShowFromRoot(CommandsPage.Root());
            Assert.IsFalse(Row("inlnum", "count").Inline.Gestures.enabled, "Thoáng: không cuộn/kéo, trang cuộn như thường");

            panel.Density = DebugHubDensity.Compact;
            var inline = Row("inlnum", "count").Inline;
            Assert.IsTrue(inline.Gestures.enabled);

            inline.Gestures.Scrub(6f, false);
            Assert.AreEqual(1, count);
            inline.Gestures.Scrub(3f, false);
            Assert.AreEqual(1, count);
            inline.Gestures.Scrub(3f, false);
            Assert.AreEqual(2, count, "hai nửa bước cộng dồn");
            inline.Gestures.Scrub(-6f, true);
            Assert.AreEqual(-8, count);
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

            inline.Value.onEndEdit.Invoke("42");

            Assert.AreEqual(42, count);
            CollectionAssert.AreEqual(new[] { "inlnum.count 42" }, Lines());

            inline.StepBy(1);
            Assert.AreEqual(43, count);
            inline.Value.onEndEdit.Invoke("50");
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
            const float phoneScale = 360f / 1080f;

            var comfy = Row("inlnum", "count").Inline;
            Assert.GreaterOrEqual(((RectTransform)comfy.Plus.transform).rect.height * phoneScale, 44f - 0.01f);
            Assert.GreaterOrEqual(((RectTransform)comfy.Plus.transform).rect.width * phoneScale, 44f - 0.01f);
            Assert.GreaterOrEqual(((RectTransform)comfy.Value.transform).rect.height * phoneScale, 44f - 0.01f);
            var comfyHeight = ((RectTransform)comfy.Plus.transform).rect.height;

            panel.Density = DebugHubDensity.Compact;
            var compact = Row("inlnum", "count").Inline;
            Assert.Less(((RectTransform)compact.Plus.transform).rect.height, comfyHeight);
        }

        /// Row số rộng cả hàng: lưới hai cột của Gọn không ghép nó cạnh row hẹp.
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
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(CommandsPage.Root());

            foreach (var name in new[] { "count", "mood", "take" })
            {
                var row = Row("inlgrid", name);
                Assert.AreEqual(panel.transform.Find("Window/Scroll View/Viewport/Content"), row.transform.parent,
                    $"{name}: row inline nằm trên Content, không trong một hàng hai cột");
            }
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
            Assert.AreEqual(3, inline.Segments.Count(s => s.gameObject.activeSelf));
            StringAssert.Contains("Happy", inline.Segments[1].GetComponentInChildren<TMPro.TMP_Text>().text);
            var on = inline.Segments[0].image.color;
            var off = inline.Segments[1].image.color;
            Assert.AreNotEqual(on, off, "lựa chọn hiện tại sáng");

            inline.Segments[1].onClick.Invoke();

            Assert.AreEqual(Mood.Happy, mood);
            Assert.AreEqual(on, inline.Segments[1].image.color, "chỗ sáng chuyển sang lựa chọn mới");
            Assert.AreEqual(off, inline.Segments[0].image.color);
            CollectionAssert.AreEqual(new[] { "inlseg.mood Happy" }, Lines());
            Assert.IsTrue(row.more.gameObject.activeSelf, "enum vẫn có nút … (Watch/Gán)");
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
            Assert.AreEqual(3, rows[0].Inline.Segments.Count(s => s.gameObject.activeSelf));
            rows[0].Inline.Segments[2].onClick.Invoke();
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
            var before = inline.Segments[1].image.color;

            inline.Segments[1].onClick.Invoke();

            Assert.AreEqual(Mood.Calm, mood);
            Assert.AreEqual(2, panel.StackDepth, "trang xác nhận");
            Assert.AreEqual(before, inline.Segments[1].image.color);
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

            Assert.AreEqual(1, Row("inlarg", "one").Inline.Args.Count(a => a.gameObject.activeSelf));
            Assert.AreEqual(2, Row("inlarg", "two").Inline.Args.Count(a => a.gameObject.activeSelf));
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

            inline.Args[0].text = "7";
            inline.Args[1].text = "hi";
            inline.Run.onClick.Invoke();
            Assert.AreEqual(7, number);
            Assert.AreEqual("hi", text);

            inline.Args[1].text = "again";
            inline.Args[1].onSubmit.Invoke("again");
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

            inline.Args[0].text = "abc";
            inline.Run.onClick.Invoke();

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
            Assert.AreEqual("12", oneRow.Args[0].text, "chưa dùng: giá trị của .Defaults()");
            Assert.AreEqual("0", twoRow.Args[0].text);

            oneRow.Args[0].text = "9";
            oneRow.Run.onClick.Invoke();
            Assert.IsTrue(PlayerPrefs.HasKey(LastArgs.KEY));

            // Khởi động lại: gỡ node (xoá args trong RAM), quên cache, đăng ký lại với cùng .Defaults("12").
            DebugHub.Remove(one);
            registered.Remove(one);
            LastArgs.Unload();
            Track(DebugHub.Add<int>(null, "inlarg.go", "d", _ => { }).Defaults("12").Stays());
            panel.ShowFromRoot(CommandsPage.Root());

            oneRow = TestPanel.SectionRows(panel, "inlarg").First(r => r.label.text.Contains("1 args")).Inline;
            twoRow = TestPanel.SectionRows(panel, "inlarg").First(r => r.label.text.Contains("2 args")).Inline;
            Assert.AreEqual("9", oneRow.Args[0].text, "lần chạy trước thắng .Defaults()");
            Assert.AreEqual("0", twoRow.Args[0].text, "số tham số khác là mục khác");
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

            row.button.onClick.Invoke();

            Assert.AreEqual(0, ran);
            Assert.AreEqual(1, panel.StackDepth, "không mở trang xác nhận");
            Assert.AreSame(row, panel.ArmedRow);
            Assert.AreEqual("Bấm lần nữa: " + plain, row.label.text);
            Assert.IsTrue(row.transform.Find("Armed").gameObject.activeSelf, "lớp nền đỏ");

            row.button.onClick.Invoke();

            Assert.AreEqual(1, ran);
            Assert.IsNull(panel.ArmedRow);
            Assert.AreEqual(plain, row.label.text, "nhãn trả lại");
            Assert.IsFalse(row.transform.Find("Armed").gameObject.activeSelf);
        }

        [Test]
        public void ConfirmAction_DisarmsAfterTwoAndAHalfSeconds()
        {
            var ran = 0;
            Track(DebugHub.Add(null, "inlcf.wipe", "d", () => ran++).Confirms().Stays());
            panel.ShowFromRoot(CommandsPage.Root());
            var row = Row("inlcf", "wipe");
            var plain = row.label.text;

            row.button.onClick.Invoke();
            now = 2.4f;
            panel.TickTimers();
            Assert.IsNotNull(panel.ArmedRow, "chưa hết 2,5 s");

            now = 2.6f;
            panel.TickTimers();
            Assert.IsNull(panel.ArmedRow);
            Assert.AreEqual(plain, row.label.text);

            row.button.onClick.Invoke();
            Assert.AreEqual(0, ran, "sau khi hết hạn, bấm là lên cò lại chứ không chạy");
            Assert.IsNotNull(panel.ArmedRow);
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
            DebugHubRow Find(string name) => TestPanel.Rows(panel).First(row => row.label && row.label.text.StartsWith(name));
            var t = 100f;
            Assert.IsTrue(panel.TickLive(t), "trang Live dựng lại theo nhịp");

            var row = Find("wipe");
            row.button.onClick.Invoke();
            Assert.AreSame(row, panel.ArmedRow);
            t += 1f;
            Assert.IsFalse(panel.TickLive(t), "đang lên cò: không dựng lại");
            Assert.AreSame(row, panel.ArmedRow);
            row.button.onClick.Invoke();
            Assert.AreEqual(1, ran, "bấm lần hai vẫn chạy");

            t += 1f;
            Assert.IsTrue(panel.TickLive(t));
            var inline = Find("count").Inline;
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

            a.button.onClick.Invoke();
            b.button.onClick.Invoke();

            Assert.AreEqual(0, ran);
            Assert.AreSame(b, panel.ArmedRow);
            Assert.AreEqual(plainA, a.label.text);
        }

        /// ▶ của lệnh có đối số cũng hai lần bấm; Enter trong ô là một lần bấm ▶.
        [Test]
        public void ConfirmArgsAction_PlayArmsThenRuns()
        {
            var got = 0;
            Track(DebugHub.Add<int>(null, "inlcf.take", "d", v => got = v).Confirms().Stays());
            panel.ShowFromRoot(CommandsPage.Root());
            var row = Row("inlcf", "take");

            row.Inline.Args[0].text = "5";
            row.Inline.Run.onClick.Invoke();
            Assert.AreEqual(0, got);
            Assert.AreSame(row, panel.ArmedRow);

            row.Inline.Args[0].onSubmit.Invoke("5");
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

        #region Rail

        /// Gốc chứa mọi lệnh của game (Bus Go: Cheat): thư mục con có chip riêng, sau chip của mục cha; nhóm phẳng thì không.
        [Test]
        public void Rail_HasChipsForSubheaders_AfterTheirParent()
        {
            Track(DebugHub.Add(null, "railroot.Coin.add", "d", () => { }));
            Track(DebugHub.Add(null, "railroot.Level.go", "d", () => { }));
            Track(DebugHub.Add(null, "railroot.loose", "d", () => { }));
            Track(DebugHub.Add(null, "railflat.one", "d", () => { }));

            panel.ShowFromRoot(CommandsPage.Root());

            var ids = panel.SectionIds;
            Assert.AreEqual(ids.IndexOf("railroot") + 1, ids.IndexOf(CommandsPage.SubSectionId("railroot", "Coin")),
                "chip thư mục con đứng ngay sau chip mục cha");
            Assert.AreEqual(ids.IndexOf("railroot") + 2, ids.IndexOf(CommandsPage.SubSectionId("railroot", "Level")));
            Assert.IsFalse(ids.Exists(id => id.StartsWith("railflat/")), "nhóm phẳng không có chip phụ");

            var labels = panel.ChipLabels;
            Assert.AreEqual(ids.Count, labels.Count, "một chip mỗi mục / tiêu đề phụ");
            Assert.AreEqual("railroot", labels[ids.IndexOf("railroot")]);
            Assert.AreEqual("› Coin", labels[ids.IndexOf(CommandsPage.SubSectionId("railroot", "Coin"))]);
        }

        [Test]
        public void Rail_SubChip_ScrollsToItsHeader_AndHighlights()
        {
            for (var i = 0; i < 40; i++) Track(DebugHub.Add(null, $"railbig.Coin.cmd{i:00}", "d", () => { }));
            Track(DebugHub.Add(null, "railbig.Level.go", "d", () => { }));
            panel.ShowFromRoot(CommandsPage.Root());
            var chips = ((List<Button>)TestPanel.Field(panel, "chips")).Where(chip => chip.gameObject.activeSelf).ToList();
            var ids = panel.SectionIds;
            var level = CommandsPage.SubSectionId("railbig", "Level");

            chips[ids.IndexOf(level)].onClick.Invoke();

            Assert.AreEqual(level, panel.ActiveSection);
            Assert.Less(TestPanel.ScrollOf(panel).verticalNormalizedPosition, 1f, "đã cuộn xuống tiêu đề phụ");
        }

        /// Mục thu gọn thì tiêu đề phụ trong nó không dựng, chip phụ cũng không có.
        [Test]
        public void Rail_CollapsedSection_HasNoSubChips()
        {
            Track(DebugHub.Add(null, "railcol.Coin.add", "d", () => { }));
            CollapsedSections.Set("railcol", true);

            panel.ShowFromRoot(CommandsPage.Root());

            Assert.IsTrue(panel.SectionIds.Contains("railcol"));
            Assert.IsFalse(panel.SectionIds.Contains(CommandsPage.SubSectionId("railcol", "Coin")));
        }

        #endregion
    }
}
