using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub.Tests
{
    /// Row nhập ngay trên dòng của trang Lệnh: −/+ trên số, nút chọn cho enum / Node.Choice ít lựa chọn, ô đối số + ▶,
    /// xác nhận hai lần bấm, chip cho tiêu đề phụ. Dựng bằng panel thật từ prefab; thời gian (giữ nút, hẹn giờ) đưa vào bằng tay.
    ///
    /// P3a (uitk-mainline): phần lên cò trên row viết lại cho UI Toolkit; −/+, nút chọn, ô đối số chờ P3b (còn ở `ugui-final`).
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

        #endregion

        #region Segments

        #endregion

        #region Inline args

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

        #region Inline confirm

        #endregion

        #region Rail

        #endregion
    }
}
