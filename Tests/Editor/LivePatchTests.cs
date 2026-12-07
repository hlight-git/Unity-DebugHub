using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Spec ⑦: Refresh vá row tại chỗ khi cấu trúc trang không đổi, dựng lại toàn bộ khi đổi.
    public class LivePatchTests
    {
        private DebugHubPanel panel;

        [SetUp]
        public void SetUp() => panel = TestPanel.Build();

        [TearDown]
        public void TearDown() => TestPanel.Destroy(panel);

        private static DebugPage Page(Action<DebugHubPanel> build) => new("p", build, live: true);

        [Test]
        public void SameStructure_KeepsEveryRow_AndUpdatesTheirText()
        {
            var n = 1;
            panel.ShowFromRoot(Page(p =>
            {
                p.AddText($"đếm {n}");
                p.AddButton("Nút", () => { }, $"mô tả {n}");
                p.AddNavigation("Thư mục", new DebugPage("x", _ => { }), null, n.ToString());
                p.AddCopyRow("Giá trị", $"v{n}");
            }));
            var before = TestPanel.Rows(panel).ToArray();

            n = 2;
            panel.Refresh();

            var after = TestPanel.Rows(panel);
            Assert.AreEqual(before.Length, after.Count);
            for (var i = 0; i < before.Length; i++) Assert.AreSame(before[i], after[i], $"row {i} phải là row cũ");
            StringAssert.Contains("đếm 2", after[0].label.text);
            StringAssert.Contains("mô tả 2", after[1].label.text);
            Assert.AreEqual("2", after[2].detail.text);
            StringAssert.Contains("v2", after[3].detail.text);
            Assert.AreEqual(1, panel.PatchCount);
        }

        [Test]
        public void PatchedRows_RunTheNewestCallbacks()
        {
            var pass = 1;
            var log = new List<string>();
            panel.ShowFromRoot(Page(p =>
            {
                var mine = pass;
                p.AddButton("Nút", () => log.Add("nút " + mine));
                p.AddAction("Chạy", () => log.Add("chạy " + mine));
                p.AddCopyRow("Copy", "giá trị " + mine);
                p.AddChoice("Chọn", new[] { "a", "b" }, mine == 1 ? "a" : "b", value => log.Add($"chọn {value} {mine}"));
            }));

            pass = 2;
            panel.Refresh();
            Assert.AreEqual(1, panel.PatchCount, "nhãn gốc không đổi: vá được dù giá trị trong nhãn của row chọn đổi");

            var rows = TestPanel.Rows(panel);
            TestPanel.Click(rows[0].button);
            TestPanel.Click(rows[1].button);
            CollectionAssert.AreEqual(new[] { "nút 2", "chạy 2" }, log);

            var saved = GUIUtility.systemCopyBuffer;
            try
            {
                TestPanel.Click(rows[2].button);
                Assert.AreEqual("giá trị 2", GUIUtility.systemCopyBuffer);
            }
            finally { GUIUtility.systemCopyBuffer = saved; }

            StringAssert.Contains($"<b>{LogText.Escape("b")}</b>", rows[3].label.text, "giá trị đang chọn của lượt mới");
            TestPanel.Click(rows[3].button);
            Assert.AreEqual(2, panel.StackDepth, "mở trang chọn của lượt mới");
            TestPanel.ClickRowContaining(panel, "a");
            CollectionAssert.Contains(log, "chọn a 2");
        }

        [Test]
        public void StructureChange_FallsBackToAFullRebuild()
        {
            var count = 2;
            var tail = true;
            var copy = false;
            panel.ShowFromRoot(Page(p =>
            {
                for (var i = 0; i < count; i++) p.AddButton($"Nút {i}", () => { });
                if (!tail) return;
                if (copy) p.AddCopyRow("X", "1");
                else p.AddButton("X", () => { });
            }));

            count = 3;
            panel.Refresh();
            CollectionAssert.AreEqual(new[] { "Nút 0", "Nút 1", "Nút 2", "X" }, TestPanel.LabelsOf(panel));

            tail = false;
            panel.Refresh();
            CollectionAssert.AreEqual(new[] { "Nút 0", "Nút 1", "Nút 2" }, TestPanel.LabelsOf(panel), "trang ngắn lại");

            tail = true;
            copy = true;
            panel.Refresh();
            Assert.IsNotNull(TestPanel.Rows(panel)[3].detail, "đổi loại row cùng nhãn: dựng lại ra row copy");
            Assert.AreEqual(0, panel.PatchCount);
        }

        [Test]
        public void PageStopsShowingTheBar_FooterHides()
        {
            var bar = true;
            panel.ShowFromRoot(Page(p =>
            {
                p.AddButton("Nút", () => { });
                if (bar) p.ShowBar("‹", null, "Chạy", () => { }, "›", null);
            }));
            var footer = (DebugHubBar)TestPanel.Field(panel, "footer");
            Assert.IsTrue(footer.Root.Shown());

            bar = false;
            panel.Refresh();

            Assert.AreEqual(1, panel.PatchCount);
            Assert.IsFalse(footer.Root.Shown());
        }

        [Test]
        public void PageThrowsWhilePatching_ShowsTheErrorRow_LoggedOnce()
        {
            var boom = false;
            panel.ShowFromRoot(Page(p =>
            {
                p.AddButton("Nút", () => { });
                if (boom) throw new InvalidOperationException("patch boom");
            }));

            boom = true;
            LogAssert.Expect(LogType.Exception, new Regex("patch boom"));
            for (var i = 0; i < 3; i++) panel.Refresh();

            StringAssert.Contains("patch boom", TestPanel.LabelsOf(panel).Last());
        }

        /// Ném ở một lượt vá rồi dựng lại vẫn qua (lỗi thoáng qua, hay lỗi trong chính code vá của hub): vẫn phải log, không
        /// nuốt im — không thì nhịp nào cũng dựng lại mà không ai biết vì sao.
        [Test]
        public void PageThrowsOnOnePatchOnly_LogsItOnce_AndTheRebuildShowsThePage()
        {
            var boom = false;
            panel.ShowFromRoot(Page(p =>
            {
                p.AddButton("Nút", () => { });
                if (!boom) return;
                boom = false;
                throw new InvalidOperationException("patch blip");
            }));

            boom = true;
            LogAssert.Expect(LogType.Exception, new Regex("patch blip"));
            panel.Refresh();

            CollectionAssert.AreEqual(new[] { "Nút" }, TestPanel.LabelsOf(panel), "dựng lại bình thường, không có dòng lỗi");
        }

        [Test]
        public void Toggle_PatchesTheValueWithoutFiring_AndRunsTheNewCallback()
        {
            var value = false;
            var pass = 1;
            var log = new List<string>();
            panel.ShowFromRoot(Page(p =>
            {
                var mine = pass;
                p.AddToggle("Bật", value, on => log.Add($"{on} {mine}"));
            }));
            var row = TestPanel.Rows(panel)[0];

            value = true;
            pass = 2;
            panel.Refresh();

            Assert.AreEqual(1, panel.PatchCount);
            Assert.AreSame(row, TestPanel.Rows(panel)[0]);
            Assert.IsTrue(row.toggle.value);
            Assert.IsEmpty(log, "vá giá trị không bắn onChanged");
            row.toggle.value = false;
            CollectionAssert.AreEqual(new[] { "False 2" }, log);
        }

        [Test]
        public void Field_UnfocusedTakesTheNewValue_FocusedKeepsWhatIsTyped_SubmitRunsTheNewCallback()
        {
            var current = "1";
            var pass = 1;
            var log = new List<string>();
            panel.ShowFromRoot(Page(p =>
            {
                var mine = pass;
                p.AddField("Số", typeof(int), current, null, value => log.Add($"{value} {mine}"));
            }));
            var input = TestPanel.Rows(panel)[0].input;

            current = "2";
            pass = 2;
            panel.Refresh();
            Assert.AreEqual(1, panel.PatchCount);
            Assert.AreSame(input, TestPanel.Rows(panel)[0].input);
            Assert.AreEqual("2", input.value);

            input.Focus();
            input.SetValueWithoutNotify("77");
            current = "3";
            pass = 3;
            panel.Refresh();
            Assert.AreEqual(2, panel.PatchCount, "ô đang gõ vẫn vá được, không dựng lại");
            Assert.AreEqual("77", input.value, "ô đang gõ không bị đè");

            TestPanel.Submit(input, "9");
            CollectionAssert.AreEqual(new[] { "9 3" }, log, "lượt vá lúc ô đang focus vẫn thay onSubmit");
            input.Blur();
        }

        [Test]
        public void TrailingIcon_FollowsTheNewAction_AndItsSymbolChanges()
        {
            var pass = 1;
            var starred = false;
            var log = new List<string>();
            panel.ShowFromRoot(Page(p =>
            {
                var mine = pass;
                p.AddNavigation("Mục", new DebugPage("x", _ => { }));
                p.AttachTrailingAction(starred ? DebugHubIcon.Symbol.StarFilled : DebugHubIcon.Symbol.Star, Color.white,
                    () => log.Add("sao " + mine));
            }));
            var row = TestPanel.Rows(panel)[0];
            var icon = row.more.Q<DebugHubIcon>();

            pass = 2;
            starred = true;
            panel.Refresh();

            Assert.AreEqual(1, panel.PatchCount);
            Assert.AreSame(icon, row.more.Q<DebugHubIcon>());
            Assert.AreEqual(DebugHubIcon.Symbol.StarFilled, icon.symbol);
            TestPanel.Click(row.more);
            CollectionAssert.AreEqual(new[] { "sao 2" }, log);
        }

        [Test]
        public void AttachmentAppearsOrDisappears_FallsBackToARebuild()
        {
            var attached = true;
            panel.ShowFromRoot(Page(p =>
            {
                p.AddButton("Nút", () => { });
                if (attached) p.AttachTrailingAction(DebugHubIcon.Symbol.Star, Color.white, () => { });
            }));

            attached = false;
            panel.Refresh();
            Assert.IsNull(TestPanel.Rows(panel)[0].more);

            attached = true;
            panel.Refresh();
            Assert.IsNotNull(TestPanel.Rows(panel)[0].more);
            Assert.AreEqual(0, panel.PatchCount);
        }

        [Test]
        public void ColorRow_AndWidgetRow_StayInPlace()
        {
            var color = Color.red;
            panel.ShowFromRoot(Page(p =>
            {
                NodeRenderer.Render(p, Node.Value("Màu", () => color), (_, _) => { });
                NodeRenderer.Render(p, Node.Status("Máy chủ", () => Status.Good("ok")), (_, _) => { });
            }));
            var rows = TestPanel.Rows(panel).ToArray();
            var swatch = rows[0].Q("Swatch");
            var status = rows[1].Q(className: "widget-status");
            var statusParent = status.parent;

            color = Color.blue;
            panel.Refresh();

            Assert.AreEqual(1, panel.PatchCount);
            Assert.AreSame(rows[0], TestPanel.Rows(panel)[0]);
            Assert.AreSame(rows[1], TestPanel.Rows(panel)[1]);
            Assert.AreSame(swatch, TestPanel.Rows(panel)[0].Q("Swatch"));
            Assert.AreEqual(Color.blue, swatch.style.backgroundColor.value);
            Assert.AreSame(statusParent, status.parent, "element widget không bị tháo ra gắn lại");
        }

        /// Gõ dở rồi chạm ra ngoài mà chốt hỏng: ô không còn focus, field.current (đang chốt) và giá trị của game đều
        /// không đổi — nhịp sau vẫn phải trả ô về giá trị của game, và bỏ chữ đỏ.
        [Test]
        public void Field_UnfocusedWithAnUnchangedGameValue_ResetsTheTypedTextAndTheInvalidMark()
        {
            panel.ShowFromRoot(Page(p => p.AddField("Số", typeof(int), "1", null, _ => { })));
            var input = TestPanel.Rows(panel)[0].input;
            input.value = "abc";
            Assert.IsTrue(input.ClassListContains("row__input--invalid"), "gõ sai thì chữ đỏ (điều kiện đầu của test)");

            panel.Refresh();

            Assert.AreEqual(1, panel.PatchCount);
            Assert.AreSame(input, TestPanel.Rows(panel)[0].input);
            Assert.AreEqual("1", input.value);
            Assert.IsFalse(input.ClassListContains("row__input--invalid"));
        }

        /// Class --placeholder (chữ mờ, nhỏ) chỉ được tính lúc gán placeholder: vá tại chỗ giá trị từ rỗng sang có chữ
        /// (và ngược lại) thì class còn sai — ô có chữ mà trông như chữ gợi ý. Rỗng ↔ có chữ nên dựng lại ô; đổi chữ mà
        /// vẫn có chữ thì vẫn vá tại chỗ.
        [Test]
        public void Field_BetweenEmptyAndText_FollowsThePlaceholderLook_OtherChangesStayInPlace()
        {
            var current = string.Empty;
            panel.ShowFromRoot(Page(p => p.AddField("Tên", typeof(string), current, null, _ => { })));
            TextField Input() => TestPanel.Rows(panel)[0].input;
            bool Dim() => Input().Q(className: TextInputBaseField<string>.inputUssClassName)
                .ClassListContains(TextInputBaseField<string>.placeholderUssClassName);
            Assert.IsTrue(Dim(), "ô rỗng hiện chữ gợi ý (điều kiện đầu của test)");

            current = "abc";
            panel.Refresh();
            Assert.AreEqual("abc", Input().value);
            Assert.IsFalse(Dim(), "có chữ rồi thì không còn kiểu chữ gợi ý");

            var input = Input();
            var patches = panel.PatchCount;
            current = "abd";
            panel.Refresh();
            Assert.AreEqual(patches + 1, panel.PatchCount, "đổi chữ mà vẫn có chữ: vá tại chỗ");
            Assert.AreSame(input, Input());
            Assert.AreEqual("abd", input.value);
            Assert.IsFalse(Dim());

            current = string.Empty;
            panel.Refresh();
            Assert.AreEqual(string.Empty, Input().value);
            Assert.IsTrue(Dim(), "rỗng lại thì hiện lại chữ gợi ý");
        }

        [Test]
        public void Field_SameLabelWithAnotherType_FallsBackToARebuild()
        {
            var type = typeof(int);
            panel.ShowFromRoot(Page(p => p.AddField("Giá trị", type, "1", null, _ => { })));
            var before = TestPanel.Rows(panel)[0];
            Assert.AreEqual(TouchScreenKeyboardType.NumberPad, before.input.keyboardType);

            type = typeof(string);
            panel.Refresh();

            Assert.AreEqual(0, panel.PatchCount);
            var after = TestPanel.Rows(panel)[0];
            Assert.AreNotSame(before, after);
            Assert.AreEqual(TouchScreenKeyboardType.Default, after.input.keyboardType, "ô mới theo kiểu mới");
        }

        /// Lo ngại: dựng lại mà nội dung giữ chiều cao thì callback khôi phục cuộn (RestoreScroll) nằm chờ, lượt vá không
        /// đụng tới nó — người dùng cuộn đi, một lượt vá làm trang cao thêm là nó kéo về chỗ cũ. Unity 6000.3 không ra
        /// vậy: thêm / gỡ con của contentContainer (Clear của dựng lại luôn làm) là layout kế bắn GeometryChanged với
        /// oldRect cao 0 dù cỡ không đổi — callback gỡ ngay sau lần dựng lại. Test giữ để bắt bản Unity đổi điều đó.
        [Test]
        public void PatchThatGrowsThePage_AfterASameHeightRebuild_KeepsWhereTheUserScrolled()
        {
            var flipped = false;
            var tall = false;
            panel.ShowFromRoot(Page(p =>
            {
                p.AddText(tall ? "dòng 1\ndòng 2\ndòng 3\ndòng 4" : "dòng 1");
                p.AddButton(flipped ? "Tắt" : "Bật", () => { });
                for (var i = 0; i < 60; i++) p.AddButton($"Nút {i}", () => { });
            }));
            TestPanel.Layout(panel);
            var scroll = TestPanel.ScrollOf(panel);

            flipped = true;
            panel.Refresh();
            Assert.AreEqual(0, panel.PatchCount, "nhãn là khoá: đổi nhãn thì dựng lại (điều kiện đầu của test)");
            TestPanel.Layout(panel);

            scroll.scrollOffset = new Vector2(0f, 500f);
            tall = true;
            panel.Refresh();
            Assert.AreEqual(1, panel.PatchCount, "chữ đổi mà cấu trúc giữ nguyên: vá");
            TestPanel.Layout(panel);

            Assert.AreEqual(500f, scroll.scrollOffset.y, 0.5f);
        }
        /// Phần gắn thêm có ở lượt trước mà lượt này không gắn: lệch (dựng lại), và chỗ lệch nói đúng phần nào.
        [Test]
        public void PartLeftOut_FallsBackToARebuild_AndNamesThePart()
        {
            var swatch = true;
            panel.ShowFromRoot(Page(p =>
            {
                p.AddCopyRow("màu", "đỏ");
                if (swatch) p.AttachSwatch(Color.red);
                p.AddText("sau");
            }));
            Assert.IsNotNull(TestPanel.Rows(panel)[0].swatch, "điều kiện đầu: row có ô màu");

            swatch = false;
            panel.Refresh();

            Assert.AreEqual(0, panel.PatchCount);
            StringAssert.Contains("Swatch", panel.LastPatchMiss);
            StringAssert.Contains("\"màu\"", panel.LastPatchMiss);
            Assert.IsNull(TestPanel.Rows(panel)[0].swatch, "dựng lại: hết ô màu");
        }

        /// Trang Live đổi cấu trúc mỗi nhịp: cảnh báo một lần sau LIVE_MISS_WARN nhịp liền, nêu tên trang và chỗ lệch.
        [Test]
        public void LivePageThatNeverPatches_WarnsOnce()
        {
            var count = 1;
            panel.ShowFromRoot(new DebugPage("Lớn dần", p =>
            {
                for (var i = 0; i < count; i++) p.AddText($"dòng {i}");
            }, live: true));

            LogAssert.Expect(LogType.Warning, new Regex("Lớn dần.*dựng lại 3 nhịp.*row text"));
            for (var tick = 0; tick < DebugHubPanel.LIVE_MISS_WARN * 2; tick++)
            {
                count++;
                panel.Refresh();
            }
            Assert.AreEqual(0, panel.PatchCount);
            LogAssert.NoUnexpectedReceived();
        }

        /// Hỏng vá xen giữa các nhịp vá được không phải "dựng lại mãi": bộ đếm về 0 mỗi lần vá được.
        [Test]
        public void LivePageThatPatchesBetweenMisses_DoesNotWarn()
        {
            var count = 1;
            panel.ShowFromRoot(Page(p =>
            {
                for (var i = 0; i < count; i++) p.AddText($"dòng {i}");
            }));
            for (var tick = 0; tick < DebugHubPanel.LIVE_MISS_WARN * 3; tick++)
            {
                if (tick % 2 == 0) count++;
                panel.Refresh();
            }
            Assert.Greater(panel.PatchCount, 0);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
