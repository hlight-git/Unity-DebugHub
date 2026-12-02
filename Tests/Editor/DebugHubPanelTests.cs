using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    public class DebugHubPanelTests
    {
        private DebugHubPanel panel;

        [SetUp]
        public void SetUp()
        {
            panel = TestPanel.Build();
        }

        [TearDown]
        public void TearDown()
        {
            TestPanel.Destroy(panel);
        }

        /// Số row đang thật sự nằm trong vùng cuộn — không phải số row panel nhớ.
        private int RowCount() => TestPanel.ScrollOf(panel).contentContainer.childCount;

        private VisualElement Window => (VisualElement)TestPanel.Field(panel, "window");

        /// Yoga làm tròn cỡ theo pixel thật: panel có hệ số cỡ khác 1 (PanelSettings.scale, ~1,1 pixel mỗi đơn vị) thì 132 đơn vị đọc
        /// ra 131,6–132,5. Sai số cho phép khi so cỡ cố định.
        private const float ROUNDING = 1f;

        /// Cao của window theo nấc: ngăn kéo (cha của window) trừ dải tay nắm. Panel test chạy Toàn màn.
        private float SheetBodyHeight => Window.parent.layout.height - DebugHubPanel.HANDLE_THICKNESS;

        private static DebugPage Rows(string title, int count) => new(title, p =>
        {
            for (var i = 0; i < count; i++) p.AddButton($"{title} {i}", () => { });
        });

        [Test]
        public void Show_BuildsRowsAndOpensPanel()
        {
            panel.Show(new DebugPage("Root", p =>
            {
                p.AddButton("btn", () => { });
                p.AddToggle("tgl", true, _ => { });
                p.AddText("hello");
            }));

            Assert.IsTrue(panel.IsOpen);
            Assert.AreEqual(3, RowCount());
        }

        [Test]
        public void Pop_FromRoot_ClosesPanelAndClearsRows()
        {
            panel.Show(new DebugPage("Root", p => p.AddButton("btn", () => { })));
            panel.Pop();

            Assert.IsFalse(panel.IsOpen);
            Assert.AreEqual(0, RowCount());
        }

        [Test]
        public void Push_ReplacesRowsWithChildPage_PopRestoresParent()
        {
            panel.Show(new DebugPage("Root", p => p.AddButton("only-root", () => { })));
            panel.Push(new DebugPage("Child", p =>
            {
                p.AddButton("a", () => { });
                p.AddButton("b", () => { });
            }));
            Assert.AreEqual(2, RowCount());

            panel.Pop();
            Assert.IsTrue(panel.IsOpen);
            Assert.AreEqual(1, RowCount());
        }

        /// Ngăn kéo: window cỡ theo nấc, không theo nội dung — đổi trang không làm panel nhảy.
        [Test]
        public void Window_IsTheSheet_WhateverTheContent()
        {
            panel.Show(Rows("Short", 1));
            TestPanel.Layout(panel);
            var shortSize = Window.layout.size;

            panel.ShowFromRoot(Rows("Long", 30));
            TestPanel.Layout(panel);

            Assert.AreEqual(shortSize, Window.layout.size);
            Assert.AreEqual(SheetBodyHeight, Window.layout.height, 0.5f);
        }

        /// Row của page cũ không còn trong vùng cuộn sau khi đổi trang.
        [Test]
        public void NextPage_DropsTheRowsOfThePreviousOne()
        {
            panel.Show(Rows("Long", 20));
            panel.Push(Rows("Short", 1));

            Assert.AreEqual(1, RowCount(), "stale rows from the previous page must be gone");
        }

        /// Row có chiều cao phụ thuộc chiều rộng (text wrap): window phải chứa trọn đoạn chữ dài chưa chạm trần.
        [Test]
        public void Window_FitsLongWrappedText()
        {
            var text = string.Join(" ", Enumerable.Repeat("chữ", 100));
            Assert.GreaterOrEqual(text.Length, 399);

            panel.Show(new DebugPage("Help", p => p.AddText(text)));
            TestPanel.Layout(panel);

            var row = TestPanel.Rows(panel)[0];
            var scroll = TestPanel.ScrollOf(panel);
            Assert.Greater(row.layout.height, 132f, "400 ký tự phải wrap thành nhiều dòng");
            Assert.LessOrEqual(scroll.contentContainer.layout.height, scroll.contentViewport.layout.height + 1f,
                "đoạn chữ vừa ngăn Toàn màn thì phải hiện trọn, không cắt");
        }

        /// Mọi loại row phải chừa lề như nhau so với mép row.
        [Test]
        public void Rows_KeepContentInsetFromTheRowEdge()
        {
            panel.Show(new DebugPage("Padding", p =>
            {
                p.AddNavigation("nav", new DebugPage("x", _ => { }));
                p.AddButton("button", () => { });
                p.AddAction("action", () => { });
                p.AddToggle("toggle", false, _ => { });
                p.AddField("field", typeof(int), "0", _ => { });
                p.AddText("một đoạn text dài để nó phải wrap trong page Help");
            }));
            TestPanel.Layout(panel);

            foreach (var row in TestPanel.Rows(panel))
            {
                var inset = row.label.worldBound.xMin - row.worldBound.xMin;
                Assert.GreaterOrEqual(inset, 24f, $"row '{row.label.text}' chỉ chừa {inset} so với mép");
            }
        }

        [Test]
        public void AddField_PicksWidgetByType()
        {
            panel.Show(new DebugPage("Fields", p =>
            {
                p.AddField("enum", typeof(LogType), nameof(LogType.Warning), _ => { });
                p.AddField("bool", typeof(bool), "true", _ => { });
                p.AddField("int", typeof(int), "0", _ => { });
                p.AddField("vector", typeof(Vector3), string.Empty, _ => { });
            }));

            var rows = TestPanel.Rows(panel);
            Assert.AreEqual(1, rows.Count(r => r.toggle != null), "bool should be a toggle");
            Assert.AreEqual(1, rows.Count(r => r.button != null), "enum should be a choice row (button)");

            var inputs = rows.Where(r => r.input != null).Select(r => r.input).ToList();
            Assert.AreEqual(2, inputs.Count, "int and Vector3 should both be input fields");
            Assert.AreEqual(TouchScreenKeyboardType.NumberPad, inputs[0].keyboardType);
            Assert.AreEqual(TouchScreenKeyboardType.Default, inputs[1].keyboardType);
        }

        /// Hub là một UIDocument: không Canvas, không EventSystem nhúng — UI Toolkit tự đọc input khi scene không có
        /// EventSystem (bước 0 đã thử), có thì đi qua nó.
        [Test]
        public void Prefab_IsOneUIDocument_WithoutCanvasOrEmbeddedEventSystem()
        {
            var root = panel.transform.root.gameObject;
            Assert.IsNotNull(root.GetComponent<UIDocument>());
            Assert.IsNull(root.GetComponentInChildren<Canvas>(true));
            Assert.IsNull(root.GetComponentInChildren<UnityEngine.EventSystems.EventSystem>(true));
        }

        /// Enum dùng page chọn giá trị: bấm row -> liệt kê -> chọn -> tự back.
        [Test]
        public void AddField_ForEnum_OpensChoicePage_AndReportsPickedValue()
        {
            var captured = string.Empty;
            panel.Show(new DebugPage("Enum", p =>
                p.AddField("type", typeof(LogType), nameof(LogType.Log), v => captured = v)));

            var row = TestPanel.Rows(panel)[0];
            StringAssert.Contains(nameof(LogType.Log), row.label.text);

            TestPanel.Click(row.button);
            var options = TestPanel.Rows(panel).Where(r => r.button != null).ToList();
            Assert.AreEqual(System.Enum.GetNames(typeof(LogType)).Length, options.Count, "choice page must list every enum value");

            // Contains: lựa chọn hiện qua <noparse> (dữ liệu, không phải tag).
            var wanted = options.Find(o => o.label.text.Contains(nameof(LogType.Exception)));
            Assert.IsNotNull(wanted, "Exception option missing");
            TestPanel.Click(wanted.button);

            Assert.AreEqual(nameof(LogType.Exception), captured);
            Assert.AreEqual("Enum", ((Label)TestPanel.Field(panel, "title")).text,
                "picking a value must return to the page that owns the field");
        }

        [Test]
        public void Close_FromChildPage_ClosesPanelAndClearsRows()
        {
            panel.Show(new DebugPage("Root", p => p.AddButton("only-root", () => { })));
            panel.Push(new DebugPage("Child", p => p.AddButton("a", () => { })));

            panel.Close();

            Assert.IsFalse(panel.IsOpen);
            Assert.AreEqual(0, RowCount());
        }

        /// Đóng rồi mở lại là về đúng page đang xem, không phải bò lại từ root; Reset mới về root.
        [Test]
        public void Show_AfterClose_RestoresTheClosedPage()
        {
            var root = new DebugPage("Root", p => p.AddButton("only-root", () => { }));

            panel.Show(root);
            var title = (Label)TestPanel.Field(panel, "title");
            panel.Push(new DebugPage("Child", p => p.AddButton("a", () => { })));
            panel.Close();

            panel.Show(root);
            Assert.AreEqual("Child", title.text);

            panel.ShowFromRoot(root);
            Assert.AreEqual("Root", title.text);
        }

        /// Row có description hai dòng phải cao thêm, không cắt chữ.
        [Test]
        public void Rows_GrowWhenLabelWraps()
        {
            panel.Show(new DebugPage("Rows", p => p.AddNavigation("goto", new DebugPage("x", _ => { }))));
            TestPanel.Layout(panel);
            var single = TestPanel.Rows(panel)[0].layout.height;

            panel.ShowFromRoot(new DebugPage("Rows", p => p.AddNavigation("goto", new DebugPage("x", _ => { }),
                "Nhảy tới level bất kỳ, kể cả level chưa mở, và tải lại màn đang chơi ngay lập tức")));
            TestPanel.Layout(panel);
            var wrapped = TestPanel.Rows(panel)[0].layout.height;

            Assert.Greater(wrapped, 132f, $"row có description dài phải cao hơn một row: {wrapped}");
            Assert.Greater(wrapped, single + 1f, $"row có description phải cao hơn: {single} -> {wrapped}");
        }

        /// Đổi trang là dựng lại toàn bộ, element mới: row của trang cũ rời khỏi cây (kéo theo closure của nó), panel
        /// chỉ nhớ row mới.
        [Test]
        public void Rebuild_DropsThePreviousRows()
        {
            var clicks = 0;
            panel.ShowFromRoot(new DebugPage("a", page => page.AddButton("a", () => clicks++)));
            var old = TestPanel.Rows(panel)[0];

            panel.ShowFromRoot(new DebugPage("b", page => page.AddButton("b", () => { })));

            Assert.IsNull(old.parent, "row của trang cũ vẫn nằm trong cây");
            Assert.AreEqual(1, TestPanel.Rows(panel).Count);
            Assert.AreNotSame(old, TestPanel.Rows(panel)[0]);
            Assert.AreEqual("b", TestPanel.Rows(panel)[0].label.text);
            TestPanel.Click(TestPanel.Rows(panel)[0].button);
            Assert.AreEqual(0, clicks, "row mới vẫn gọi hành động của trang cũ");
        }

        /// <paramref name="rebuild"/>: đổi nhãn một row (nhãn là khoá) ngay trước Refresh để đi đường dựng lại thay vì vá.
        [TestCase(false)]
        [TestCase(true)]
        public void Refresh_KeepsScrollPosition_WhileShowResetsIt(bool rebuild)
        {
            var flipped = false;
            panel.ShowFromRoot(new DebugPage("long", p =>
            {
                for (var i = 0; i < 60; i++) p.AddButton(i == 0 && flipped ? "long đổi" : $"long {i}", () => { });
            }));
            TestPanel.Layout(panel);
            var scroll = TestPanel.ScrollOf(panel);
            scroll.scrollOffset = new Vector2(0f, 500f);
            Assert.AreEqual(500f, scroll.scrollOffset.y, 0.5f, "60 row phải cuộn được tới 500");

            flipped = rebuild;
            panel.Refresh();
            Assert.AreEqual(rebuild ? 0 : 1, panel.PatchCount, rebuild ? "phải đi đường dựng lại" : "phải đi đường vá");
            TestPanel.Layout(panel);
            Assert.AreEqual(500f, scroll.scrollOffset.y, 0.5f);

            panel.Push(Rows("again", 60));
            TestPanel.Layout(panel);
            Assert.AreEqual(0f, scroll.scrollOffset.y, 0.5f);
        }

        /// Cao của window là phần của vùng an toàn theo nấc (đổi theo máy), không phải một con số cố định; không còn trần riêng.
        [Test]
        public void WindowHeight_IsCappedByAShareOfTheScreen_NotAFixedNumber()
        {
            panel.ShowFromRoot(Rows("long", 200));
            TestPanel.Layout(panel);

            Assert.AreEqual(panel.DockArea().height - DebugHubPanel.HANDLE_THICKNESS, Window.layout.height, 1f);
            foreach (var name in new[] { "maxWindowHeight", "maxScreenHeight", "maxWindowWidth" })
                Assert.IsNull(typeof(DebugHubPanel).GetField(name,
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic),
                    "hai trần cùng tồn tại thì không ai biết cái nào đang thắng");
        }

        [Test]
        public void NavRow_HasAMoreButton_SoObjectsCanBePinnedFromTheList()
        {
            var pinned = 0;
            panel.ShowFromRoot(new DebugPage("t", page =>
            {
                page.AddNavigation("obj", new DebugPage("x", _ => { }));
                page.AttachTrailingAction(DebugHubIcon.Symbol.Star, Color.white, () => pinned++);
            }));

            var more = TestPanel.Rows(panel)[0].more;
            Assert.IsNotNull(more);
            Assert.IsTrue(more.Shown());
            TestPanel.Click(more);
            Assert.AreEqual(1, pinned);
            Assert.AreEqual(1, panel.StackDepth, "bấm sao không được mở row");
        }

        [Test]
        public void Navigation_RestoresSearchAndScroll_WithoutFilteringTheChild()
        {
            panel.ShowFromRoot(new DebugPage("parent", p => p.AddText("all"), (p, q) =>
            {
                for (var i = 0; i < 40; i++) p.AddButton(q + i, () => { });
            }));
            panel.Query = "needle";
            TestPanel.Layout(panel);
            var scroll = TestPanel.ScrollOf(panel);
            var searchRow = (VisualElement)TestPanel.Field(panel, "searchRow");
            scroll.scrollOffset = new Vector2(0f, 300f);
            panel.Show(default);
            Assert.AreEqual("needle", panel.Query, "showing an already open panel preserves its current state");
            panel.Push(new DebugPage("child", p => p.AddText("child content"), searchable: false));
            Assert.AreEqual(string.Empty, panel.Query);
            Assert.IsFalse(searchRow.Shown());
            TestPanel.Layout(panel);
            panel.Pop();
            TestPanel.Layout(panel);
            Assert.AreEqual("needle", panel.Query);
            Assert.AreEqual(300f, scroll.scrollOffset.y, 0.5f);
            Assert.IsTrue(searchRow.Shown());
            panel.Close();
            panel.Show(default);
            TestPanel.Layout(panel);
            Assert.AreEqual("needle", panel.Query);
            Assert.AreEqual(300f, scroll.scrollOffset.y, 0.5f);
        }

        [Test]
        public void Query_BeforeOpening_DoesNotThrow_AndNewRootClearsOldSearch()
        {
            Assert.DoesNotThrow(() => panel.Query = "old");
            panel.ShowFromRoot(new DebugPage("root", p => p.AddText("content")));
            Assert.AreEqual(string.Empty, panel.Query);
            CollectionAssert.AreEqual(new[] { "content" }, TestPanel.LabelsOf(panel));
        }

        [Test]
        public void Paging_KeepsEveryItemReachable_AndRestoresPageAfterBack()
        {
            var items = new string[93];
            for (var i = 0; i < items.Length; i++) items[i] = "item " + i;
            panel.ShowFromRoot(new DebugPage("paged", p => p.AddPaged(items, item => p.AddText(item)),
                (p, q) => p.AddPaged(new[] { "filtered" }, item => p.AddText(item))));
            Assert.AreEqual(42, TestPanel.Rows(panel).Count);
            TestPanel.ClickRowContaining(panel, "Trang tiếp");
            StringAssert.Contains("41–80 / 93", TestPanel.Rows(panel)[0].label.text);
            panel.Push(new DebugPage("child", p => p.AddText("child")));
            panel.Pop();
            StringAssert.Contains("41–80 / 93", TestPanel.Rows(panel)[0].label.text);
            TestPanel.ClickRowContaining(panel, "Trang tiếp");
            Assert.IsTrue(TestPanel.LabelsOf(panel).Contains("item 92"));
            Assert.IsFalse(TestPanel.LabelsOf(panel).Contains("Trang tiếp ›"));
            panel.Query = "filter";
            CollectionAssert.AreEqual(new[] { "filtered" }, TestPanel.LabelsOf(panel));
        }

        [Test]
        public void Field_SubmitsOnlyChanges_AndReportsInvalidValues()
        {
            var writes = 0;
            panel.ShowFromRoot(new DebugPage("field", p => p.AddField("number", typeof(int), "1", null, _ => writes++)));
            var input = TestPanel.Rows(panel)[0].input;
            TestPanel.Submit(input, "1");
            Assert.AreEqual(0, writes);
            TestPanel.Submit(input, "bad");
            Assert.AreEqual(0, writes);
            StringAssert.Contains("number", panel.LastResult);
            TestPanel.Submit(input, "2");
            TestPanel.Submit(input, "2");
            Assert.AreEqual(1, writes);
            panel.Close();
            TestPanel.Submit(input, "3");
            Assert.AreEqual(1, writes, "fields of a closed page must not submit");
        }

        /// Ô đang gõ bị gỡ khỏi cây khi trang dựng lại (Refresh, Push): rời ô lúc đó không phải người dùng chốt giá trị.
        ///
        /// UI Toolkit 6000.3 gỡ ô đang focus thì bỏ focus im lặng, không bắn FocusOut/Blur (đã thử bằng eval). Test giả
        /// lập FocusOut ngay lúc ô rời panel (DetachFromPanelEvent: ô còn panel, còn focus) — điều bản Unity khác có thể
        /// làm — để chốt chặn `clearing` trong AddField thật sự bị thử: gỡ nó là test đỏ.
        ///
        /// Refresh chỉ dựng lại khi cấu trúc trang đổi (cùng cấu trúc thì vá tại chỗ, không gỡ ô nào — spec ⑦): nên test
        /// đổi cấu trúc (thêm một dòng chữ) ngay trước Refresh để đi đường dựng lại, nơi chốt chặn `clearing` có việc làm.
        /// Đường vá không chốt ô đang gõ có test riêng bên LivePatchTests.
        [Test]
        public void Rebuild_DoesNotCommitTheFieldBeingEdited()
        {
            var writes = 0;
            var focusOuts = 0;
            var extra = false;
            panel.ShowFromRoot(new DebugPage("field", p =>
            {
                p.AddField("number", typeof(int), "1", null, _ => writes++);
                if (extra) p.AddText("x");
            }));

            EditFirstField("5", () => focusOuts++);
            extra = true;
            panel.Refresh();
            Assert.AreEqual(1, focusOuts, "FocusOut giả lập không tới được ô nhập — test không thử gì");
            Assert.AreEqual(0, writes, "Refresh chốt ô đang gõ");

            EditFirstField("6", () => focusOuts++);
            panel.Push(new DebugPage("other", p => p.AddText("other")));
            Assert.AreEqual(2, focusOuts, "FocusOut giả lập không tới được ô nhập — test không thử gì");
            Assert.AreEqual(0, writes, "Push chốt ô đang gõ");
        }

        private void EditFirstField(string value, System.Action focusOut)
        {
            TestPanel.Layout(panel);
            var input = TestPanel.Rows(panel)[0].input;
            input.Focus();
            var focused = (VisualElement)input.focusController.focusedElement;
            Assert.IsTrue(focused == input || input.Contains(focused), $"ô nhập chưa nhận focus ({focused?.name})");
            input.value = value;
            input.RegisterCallback<FocusOutEvent>(_ => focusOut());
            input.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                using var e = FocusOutEvent.GetPooled(input, null, FocusChangeDirection.unspecified, input.focusController);
                TestPanel.SendNow(input, e);
            });
        }

        [Test]
        public void ShortNavigationDetail_SharesOneLine()
        {
            panel.ShowFromRoot(new DebugPage("detail", p => p.AddNavigation("name", default, detail: "12")));
            TestPanel.Layout(panel);
            var row = TestPanel.Rows(panel)[0];

            Assert.IsTrue(row.detail.ClassListContains("row__detail--compact"));
            Assert.AreEqual(132f, row.layout.height, ROUNDING, "số ngắn cùng dòng thì row không cao thêm");
            Assert.AreEqual(row.label.worldBound.center.y, row.detail.worldBound.center.y, 4f);
            Assert.LessOrEqual(row.label.worldBound.xMax, row.detail.worldBound.xMin + 0.5f);
        }

        [Test]
        public void MobileTypographyAndControls_DoNotShrinkToDesktopDensity()
        {
            panel.ShowFromRoot(new DebugPage("mobile", p =>
            {
                p.AddButton("Readable action", () => { });
                p.AddField("Amount", typeof(int), "123", _ => { });
            }));
            TestPanel.Layout(panel);
            const float phoneScale = 360f / 1080f;
            var rows = TestPanel.Rows(panel);
            // 16 = cỡ chữ thân bài chuẩn của Android ở máy 360 dp. Font OS (spec ⑧ §3.9) đọc ở 48 như font game ở 54.
            Assert.GreaterOrEqual(rows[0].label.resolvedStyle.fontSize * phoneScale, 16f);
            Assert.GreaterOrEqual(rows[0].layout.height * phoneScale, 44f - ROUNDING * phoneScale);
            var field = rows[1].input.Q(className: "unity-base-text-field__input");
            Assert.GreaterOrEqual(field.resolvedStyle.fontSize * phoneScale, 16f);
            Assert.GreaterOrEqual(rows[1].input.layout.height * phoneScale, 44f - ROUNDING * phoneScale);
            Assert.LessOrEqual(rows[1].layout.height, 240f, "larger type must not bring back excessive field padding");
            var close = (Button)TestPanel.Field(panel, "closeButton");
            Assert.GreaterOrEqual(close.layout.height * phoneScale, 44f - ROUNDING * phoneScale);
            Assert.GreaterOrEqual(close.layout.width * phoneScale, 44f - ROUNDING * phoneScale);
        }

        [Test]
        public void Toast_RemainsReadableOnAPhone_WithoutBecomingATallOverlay()
        {
            const float phoneScale = 360f / 1080f;
            var toast = (DebugHubToast)TestPanel.Field(panel, "toast");
            // Dài và có khoảng trắng: dòng nào cũng xuống hàng, nên chỉ trần cao của USS giữ nó khỏi thành tấm phủ.
            toast.Show(string.Join(" ", Enumerable.Repeat("lỗi dài", 40)), false);
            TestPanel.Layout(toast);
            Assert.GreaterOrEqual(toast.View.resolvedStyle.fontSize * phoneScale, 16f);
            Assert.LessOrEqual(toast.View.layout.height * phoneScale, 96f);
        }

        /// Trang có tiêu đề: kính lúp và ⋯ nằm bên phải tiêu đề, cùng hàng.
        [Test]
        public void HeaderIcons_RenderAndShareTheTitleRow()
        {
            panel.ShowFromRoot(new DebugPage("icons", p => p.AddText("x"), (p, _) => p.AddText("x"),
                menu: p => p.AddText("menu")));
            TestPanel.Layout(panel);
            var title = (Label)TestPanel.Field(panel, "title");
            Assert.IsTrue(title.Shown());
            foreach (var name in new[] { "searchButton", "moreButton" })
            {
                var button = (Button)TestPanel.Field(panel, name);
                Assert.IsTrue(button.Shown(), name);
                var icon = button.Q<DebugHubIcon>();
                Assert.IsNotNull(icon, $"{name} phải có icon");
                Assert.Greater(icon.layout.width, 0f, "icon phải có chỗ để vẽ");
                Assert.GreaterOrEqual(button.worldBound.xMin, title.worldBound.xMax - 0.5f);
                Assert.Less(button.worldBound.yMin, title.worldBound.yMax, $"{name} không cùng hàng với tiêu đề");
                Assert.Greater(button.worldBound.yMax, title.worldBound.yMin, $"{name} không cùng hàng với tiêu đề");
            }
        }

        /// UI Toolkit không có raycastPadding: thanh cuộn rộng 40 + lề 4 (USS) là vùng chạm — xem báo cáo Task 7.
        [Test]
        public void Scrollbar_AppearsForOverflow_DrivesScroll_AndHidesForShortPages()
        {
            panel.ShowFromRoot(Rows("long", 60));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);
            var scroll = TestPanel.ScrollOf(panel);
            Assert.AreEqual(ScrollView.TouchScrollBehavior.Elastic, scroll.touchScrollBehavior, "ScrollRect bản uGUI là Elastic");
            var bar = scroll.verticalScroller;
            Assert.AreEqual(DisplayStyle.Flex, bar.resolvedStyle.display);
            Assert.Greater(bar.highValue, 0f);
            Assert.GreaterOrEqual(bar.layout.width, 40f - ROUNDING);
            bar.value = bar.highValue;
            Assert.AreEqual(bar.highValue, scroll.scrollOffset.y, 0.5f);
            bar.value = 0f;
            Assert.AreEqual(0f, scroll.scrollOffset.y, 0.5f);

            panel.ShowFromRoot(new DebugPage("short", p => p.AddText("short")));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);
            Assert.AreEqual(DisplayStyle.None, bar.resolvedStyle.display);
        }

        /// ScrollView chỉ kéo-cuộn bằng chạm; chuột (Editor, bản Windows) kéo được như ScrollRect bản uGUI. Kéo bắt đầu
        /// trên nút hay row công tắc thì cuộn, không bấm; bấm tại chỗ vẫn là bấm. (Bấm trước: kéo xong row 0 đã ra khỏi
        /// khung, hit test không còn thấy nó.)
        [Test]
        public void MouseDrag_Scrolls_WithoutClickingWhereItStarted()
        {
            var clicks = 0;
            var flips = 0;
            panel.ShowFromRoot(new DebugPage("drag", p =>
            {
                for (var i = 0; i < 30; i++)
                {
                    p.AddButton($"Lệnh {i}", () => clicks++);
                    p.AddToggle($"Công tắc {i}", false, _ => flips++);
                }
            }));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);
            var scroll = TestPanel.ScrollOf(panel);
            var rows = TestPanel.Rows(panel);

            MouseTap(rows[0].button);
            MouseTap(rows[1].label);
            Assert.AreEqual(1, clicks, "bấm tại chỗ vẫn là bấm");
            Assert.AreEqual(1, flips);

            MouseDrag(rows[0].button, 300f);
            Assert.AreEqual(300f, scroll.scrollOffset.y, 0.5f, "nội dung đi theo chuột");
            MouseDrag(rows[1].label, -100f);
            Assert.AreEqual(200f, scroll.scrollOffset.y, 0.5f);
            Assert.AreEqual(1, clicks, "kéo không phải bấm");
            Assert.AreEqual(1, flips, "kéo trên row công tắc không gạt");
        }

        /// Cú bấm trước nhả ngoài vùng cuộn (trên tiêu đề) thì vùng cuộn không thấy nhả. Move đã-bấm tới trước down của cú
        /// bấm sau từng bị coi là kéo xa chỗ bấm cũ: giành pointer, nuốt cú bấm, rồi giữ luôn — mọi cú bấm sau đều mất.
        [Test]
        public void PressReleasedOutsideTheScroll_DoesNotSwallowLaterClicks()
        {
            var clicks = 0;
            panel.ShowFromRoot(new DebugPage("p", p =>
            {
                p.AddToggle("Công tắc", false, _ => { });
                for (var i = 0; i < 30; i++) p.AddButton($"Lệnh {i}", () => clicks++);
            }));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);
            var rows = TestPanel.Rows(panel);
            var title = (Label)TestPanel.Field(panel, "title");

            TestPanel.Mouse(rows[0].label, EventType.MouseDown, rows[0].label.worldBound.center);
            TestPanel.Mouse(title, EventType.MouseUp, title.worldBound.center);
            TestPanel.EditorClick(rows[8].button);
            TestPanel.EditorClick(rows[5].button);

            Assert.AreEqual(2, clicks);
            Assert.IsNull(panel.GetComponentInParent<UIDocument>(true).rootVisualElement.panel
                .GetCapturingElement(PointerId.mousePointerId), "không ai được giữ pointer sau khi nhả");
        }

        /// Row chuyển trang thì nút rời panel ngay trong cú nhả của chính nó; vùng cuộn vẫn phải biết cú bấm đã xong.
        [Test]
        public void ClickThatNavigates_DoesNotSwallowTheNextClick()
        {
            var clicks = 0;
            var second = new DebugPage("second", p =>
            {
                for (var i = 0; i < 30; i++) p.AddButton($"B {i}", () => clicks++);
            });
            panel.ShowFromRoot(new DebugPage("first", p =>
            {
                for (var i = 0; i < 30; i++) p.AddButton($"A {i}", () => panel.Push(second));
            }));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);

            TestPanel.EditorClick(TestPanel.Rows(panel)[0].button);
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);
            TestPanel.EditorClick(TestPanel.Rows(panel)[8].button);

            Assert.AreEqual(1, clicks);
        }

        /// Kéo chuột trong ô nhập là bôi chữ như ô TMP bản uGUI, không cuộn.
        [Test]
        public void MouseDrag_InATextField_DoesNotScroll()
        {
            panel.ShowFromRoot(new DebugPage("field", p =>
            {
                for (var i = 0; i < 40; i++) p.AddField($"Số {i}", typeof(int), "1", _ => { });
            }));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);

            MouseDrag(TestPanel.Rows(panel)[0].input.Q<TextElement>(), 300f);
            Assert.AreEqual(0f, TestPanel.ScrollOf(panel).scrollOffset.y, 0.5f);
        }

        /// IntegerField/FloatField của widget project cũng là ô nhập: kéo trong đó là bôi chữ, không phải cuộn trang.
        [Test]
        public void MouseDrag_InAnIntegerField_DoesNotScroll()
        {
            panel.ShowFromRoot(new DebugPage("field", p =>
            {
                for (var i = 0; i < 40; i++)
                    NodeRenderer.Render(p, Node.Custom($"Số {i}", () => new IntegerField()), (_, _) => { });
            }));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);

            MouseDrag(TestPanel.Rows(panel)[0].Q<IntegerField>().Q<TextElement>(), 300f);
            Assert.AreEqual(0f, TestPanel.ScrollOf(panel).scrollOffset.y, 0.5f);
        }

        /// Trang ngắn (như Commands) vẫn kéo được: lố biên thì giãn, đi ít hơn chuột — như ScrollRect Elastic.
        [Test]
        public void MouseDrag_OnAShortPage_StretchesPastTheTop()
        {
            panel.ShowFromRoot(new DebugPage("short", p =>
            {
                for (var i = 0; i < 3; i++) p.AddButton($"Lệnh {i}", () => { });
            }));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);

            MouseDrag(TestPanel.Rows(panel)[0].button, -300f);
            var y = TestPanel.ScrollOf(panel).scrollOffset.y;
            Assert.Less(y, -1f, "nội dung đi theo chuột");
            Assert.Greater(y, -300f, "lố biên thì nặng tay hơn chuột");
        }

        /// Thả tay: đà trôi tiếp rồi dừng; trôi lố đáy hay đang lố đầu thì lò xo kéo về đúng biên — như LateUpdate của
        /// ScrollRect với hệ số của prefab uGUI.
        [Test]
        public void Settle_GlidesThenStops_AndSpringsBackToTheBound()
        {
            static float Run(float y, float velocity, float max)
            {
                for (var i = 0; i < 600; i++)
                    y = MouseDragScroll.Settle(y, max, ref velocity, Ui.ELASTICITY, Ui.DECELERATION, 1f / 60f);
                Assert.AreEqual(0f, velocity, "hết đà");
                return y;
            }

            Assert.That(Run(500f, 3000f, 10000f), Is.GreaterThan(1000f).And.LessThan(2000f), "trôi theo đà");
            Assert.AreEqual(1000f, Run(900f, 3000f, 1000f), "trôi lố đáy thì bật về đáy");
            Assert.AreEqual(0f, Run(-200f, 0f, 1000f), "lố đầu thì về đầu");
        }

        /// Trang Live dựng lại 4 lần/giây. Đang kéo lố biên (dây cao su, lò xo kéo về) mà Refresh kẹp vị trí về [0, cuối] thì
        /// nội dung giật về biên giữa cú kéo rồi nhảy lại — đo trên trang demo: −156 → 0 đúng mỗi nhịp dựng lại.
        /// <paramref name="rebuild"/>: mỗi nhịp đổi nhãn một row (nhãn là khoá, cùng chiều cao) để đi đường dựng lại.
        [TestCase(false)]
        [TestCase(true)]
        public void Refresh_KeepsAnOverscrolledOffset(bool rebuild)
        {
            var flipped = false;
            panel.ShowFromRoot(new DebugPage("dài", p =>
            {
                for (var i = 0; i < 40; i++) p.AddButton(i == 0 && flipped ? "Lệnh đổi" : $"Lệnh {i}", () => { });
            }, live: true));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);
            var scroll = TestPanel.ScrollOf(panel);

            void Tick()
            {
                if (rebuild) flipped = !flipped;
                panel.Refresh();
                TestPanel.Layout(panel);
            }

            scroll.scrollOffset = new Vector2(0f, -120f);
            Tick();
            Assert.AreEqual(-120f, scroll.scrollOffset.y, 0.5f, "lố đầu giữ nguyên qua nhịp Live");

            var max = scroll.MaxScroll();
            scroll.scrollOffset = new Vector2(0f, max + 80f);
            Tick();
            Assert.AreEqual(max + 80f, scroll.scrollOffset.y, 0.5f, "lố đáy giữ nguyên qua nhịp Live");

            scroll.scrollOffset = new Vector2(0f, 300f);
            Tick();
            Assert.AreEqual(300f, scroll.scrollOffset.y, 0.5f, "trong biên: vẫn giữ chỗ như cũ");
            Assert.AreEqual(rebuild ? 0 : 3, panel.PatchCount, rebuild ? "phải đi đường dựng lại" : "phải đi đường vá");
        }

        /// Row công tắc bắt chạm bằng ClickEvent thì không giữ pointer: trang Live dựng lại giữa nhấn và nhả là gỡ row, mất cú
        /// gạt (đo trên trang demo: mất 1/3 số lần). Giữ pointer lúc nhấn thì nhịp Live chờ tới khi nhả.
        [Test]
        public void ToggleRowTap_HoldsThePointer_SoLiveWaits_AndToggles()
        {
            var on = false;
            panel.ShowFromRoot(new DebugPage("p", p => p.AddToggle("Online", on, value => on = value), live: true));
            TestPanel.Layout(panel);
            var row = TestPanel.Rows(panel)[0];
            var at = row.label.worldBound.center;

            TestPanel.Mouse(row.label, EventType.MouseDown, at);
            Assert.IsTrue(panel.LiveRefreshPaused, "đang nhấn tên của row công tắc");
            TestPanel.Mouse(row.label, EventType.MouseUp, at);
            Assert.IsTrue(on, "chạm vào tên vẫn gạt");
            Assert.IsFalse(panel.LiveRefreshPaused);

            var toggle = row.toggle;
            TestPanel.Mouse(toggle, EventType.MouseDown, toggle.worldBound.center);
            TestPanel.Mouse(toggle, EventType.MouseUp, toggle.worldBound.center);
            Assert.IsFalse(on, "chạm chính switch: gạt đúng một lần");
        }

        /// Một nấc lăn chuột đi bằng một nấc của ScrollRect bản uGUI: 48 × 6 = 288 (Ui.WHEEL_STEP).
        [Test]
        public void WheelNotch_ScrollsLikeTheUguiScrollRect()
        {
            panel.ShowFromRoot(Rows("long", 60));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);
            var scroll = TestPanel.ScrollOf(panel);

            var notch = new Event { type = EventType.ScrollWheel, delta = new Vector2(0f, WheelEvent.scrollDeltaPerTick) };
            using (var wheel = WheelEvent.GetPooled(notch))
            {
                wheel.target = scroll.contentContainer;
                scroll.contentContainer.SendEvent(wheel);
            }
            Assert.AreEqual(288f, scroll.scrollOffset.y, 0.5f);
        }

        /// Kéo lên `up` (âm là kéo xuống); bước đầu vượt ngưỡng kéo, quãng sau mới tính.
        private static void MouseDrag(VisualElement from, float up)
        {
            var start = from.worldBound.center;
            var past = start + new Vector2(0f, -30f * Mathf.Sign(up));
            TestPanel.Mouse(from, EventType.MouseDown, start);
            TestPanel.Mouse(from, EventType.MouseDrag, past);
            TestPanel.Mouse(from, EventType.MouseDrag, past + new Vector2(0f, -up));
            TestPanel.Mouse(from, EventType.MouseUp, past + new Vector2(0f, -up));
        }

        private static void MouseTap(VisualElement at)
        {
            TestPanel.Mouse(at, EventType.MouseDown, at.worldBound.center);
            TestPanel.Mouse(at, EventType.MouseUp, at.worldBound.center);
        }

        /// Gốc tab: hai tab thay tiêu đề, nút nấc, ⋯ và × ở bên phải tab, cùng hàng; không còn nút Log / Công cụ / `?` của bản
        /// UI Toolkit cũ (tab Log, `⋯` › Công cụ dev, `⋯` › Trợ giúp).
        [Test]
        public void TabRoot_ShowsTabsThenMoreAndClose_OnOneRow()
        {
            panel.ShowFromRoot(CommandsPage.Root());
            TestPanel.Layout(panel);
            Assert.IsFalse(TestPanel.TitleOf(panel).Shown());
            var strip = TestPanel.TabStripOf(panel);
            Assert.IsTrue(strip.Shown());
            foreach (var button in new[] { TestPanel.KeepButtonOf(panel), TestPanel.MoreButtonOf(panel), TestPanel.CloseButtonOf(panel) })
            {
                Assert.IsTrue(button.Shown(), button.name);
                Assert.GreaterOrEqual(button.worldBound.xMin, strip.worldBound.xMax - 1f, button.name + " nằm bên phải tab");
                Assert.That(button.worldBound.center.y, Is.InRange(strip.worldBound.yMin, strip.worldBound.yMax),
                    button.name + " cùng hàng với tab");
            }
            foreach (var removed in new[] { "logButton", "advancedButton", "helpButton" })
                Assert.IsNull(typeof(DebugHubPanel).GetField(removed,
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic), removed + " đã thay bằng tab / ⋯");
        }

        /// Trang Lệnh: ô tìm (nút) dưới tab, thay kính lúp. Bấm ô tìm mở bảng lệnh — P3f; tới đó mở ô tìm của header ngay chỗ nó.
        /// Ô tìm của header vẫn mở được bằng code (trang sâu hơn dùng kính lúp); lúc đang tìm thì kính lúp hiện để đóng.
        [Test]
        public void CommandPage_SearchBarSitsUnderTheTabs()
        {
            panel.ShowFromRoot(CommandsPage.Root());
            TestPanel.Layout(panel);
            var bar = TestPanel.SearchBarOf(panel);
            var searchRow = (VisualElement)TestPanel.Field(panel, "searchRow");
            Assert.IsTrue(bar.Shown());
            Assert.IsFalse(searchRow.Shown());
            Assert.IsFalse(TestPanel.SearchButtonOf(panel).Shown(), "trang Lệnh: ô tìm thay kính lúp");
            Assert.GreaterOrEqual(bar.worldBound.yMin, TestPanel.TabStripOf(panel).worldBound.yMax - 0.5f, "ô tìm dưới tab");
            StringAssert.Contains("Tìm lệnh", bar.Q<Label>(className: "hub-header__bar-text").text);

            panel.OpenSearch();
            Assert.IsTrue(searchRow.Shown());
            Assert.IsFalse(bar.Shown());
            Assert.IsTrue(TestPanel.TabStripOf(panel).Shown(), "tìm không che tab");
            Assert.IsTrue(TestPanel.SearchButtonOf(panel).Shown(), "kính lúp để đóng ô tìm");

            panel.CloseSearch();
            Assert.IsFalse(searchRow.Shown());
            Assert.IsTrue(bar.Shown());
        }

        /// Gợi ý phím (Ctrl K) trên ô tìm chỉ ở Gọn.
        [Test]
        public void SearchBarKeyHint_OnlyInCompact()
        {
            panel.ShowFromRoot(CommandsPage.Root());
            Assert.IsFalse(panel.SearchKeyHint.Shown(), "Thoáng: không");
            panel.Density = DebugHubDensity.Compact;
            Assert.IsTrue(panel.SearchKeyHint.Shown(), "Gọn: có");
            StringAssert.EndsWith(" K", panel.SearchKeyHint.text);
        }

        [Test]
        public void Search_LeavesTitleVisible_AndUsesItsOwnHeaderRow()
        {
            panel.ShowFromRoot(CommandsPage.Folder(new[] { "info" }, "info"));
            panel.OpenSearch();
            TestPanel.Layout(panel);
            var heading = (Label)TestPanel.Field(panel, "title");
            var searchRow = (VisualElement)TestPanel.Field(panel, "searchRow");
            Assert.IsTrue(heading.Shown());
            Assert.IsTrue(searchRow.Shown());
            Assert.GreaterOrEqual(searchRow.worldBound.yMin, heading.worldBound.yMax - 1f, "search must not cover the page title");
            panel.CloseSearch();
            Assert.IsFalse(searchRow.Shown());
        }

        [Test]
        public void EditableValue_KeepsMoreBesideLabel_InOneOpaqueCard()
        {
            panel.ShowFromRoot(new DebugPage("fields", p => NodeRenderer.Render(p,
                Node.Value("tag", () => "Untagged", _ => { }), (_, _) => { })));
            TestPanel.Layout(panel);
            var row = TestPanel.Rows(panel)[0];
            Assert.IsNotNull(row.input);
            Assert.IsNotNull(row.more);
            Assert.AreSame(row.input.parent, row.more.parent, "`…` nằm cùng hàng với ô nhập");
            Assert.AreEqual(1f, row.resolvedStyle.backgroundColor.a);
            Assert.LessOrEqual(row.label.worldBound.yMax, row.more.worldBound.yMin + 0.5f, "label must not overlap its more button");
            Assert.LessOrEqual(row.input.worldBound.xMax, row.more.worldBound.xMin + 0.5f,
                "the actions target must not intercept text editing");
        }

        /// Panel tắt sẵn trong prefab nên Awake của nó chưa chạy: dòng kết quả phải bấm được trước lần mở panel đầu.
        [Test]
        public void ToastClick_RaisesResultClicked_WithoutThePanelEverOpening()
        {
            panel.WireToast();
            panel.WireToast();
            var clicks = 0;
            panel.ResultClicked += () => clicks++;
            panel.ShowResult("x", false);

            TestPanel.Click(((DebugHubToast)TestPanel.Field(panel, "toast")).View);

            Assert.AreEqual(1, clicks, "gọi WireToast hai lần vẫn chỉ một listener");
        }

        /// Dòng kết quả mang vạch của chính lần chạy tạo ra nó; vạch đến sau không kéo nó đi, và dòng không do
        /// command tạo (copy, lỗi nhập) mang 0 = mở log ở cuối.
        [Test]
        public void CommandResult_CarriesTheMarkOfItsOwnRun_OtherResultsCarryZero()
        {
            LogRecorder.Reset();
            LogRecorder.Start();
            var node = DebugHub.Add<int>(null, "paneltest.take", "d", (int _) => { });
            try
            {
                Assert.IsTrue(DebugRegistry.Find("paneltest.take abc", out var entry));
                CommandsPage.RunNow(panel, entry, new[] { "abc" });   // parse hỏng: vẫn có vạch, toast báo lỗi

                var logs = new System.Collections.Generic.List<LogEntry>();
                LogRecorder.CopySince(0, logs);
                var mark = logs.Find(e => e.Kind == LogKind.Command && e.Message == "paneltest.take abc").Seq;
                Assert.Greater(mark, 0);
                Assert.AreEqual(mark, panel.LastResultSeq);

                LogRecorder.Mark("later");
                Assert.AreEqual(mark, panel.LastResultSeq);

                panel.ShowResult("đã copy log", false);
                Assert.AreEqual(0, panel.LastResultSeq);
            }
            finally
            {
                DebugHub.Remove(node);
                LogRecorder.Reset();
            }
        }

        /// Nút × trong ô tìm: hiện khi có chữ, bấm là xoá từ khoá (dựng lại danh sách đầy đủ) và tự ẩn.
        [Test]
        public void SearchClearButton_ShowsWithText_AndClearsTheQuery()
        {
            panel.ShowFromRoot(new DebugPage("tìm", p => p.AddText("đủ"), (p, query) => p.AddText("lọc " + query)));
            panel.OpenSearch();
            var clear = (Button)TestPanel.Field(panel, "clearSearch");
            Assert.IsFalse(clear.Shown(), "ô trống thì không có gì để xoá");

            panel.Query = "abc";
            Assert.IsTrue(clear.Shown());
            StringAssert.Contains("lọc abc", TestPanel.LabelsOf(panel)[0]);

            TestPanel.Click(clear);
            Assert.AreEqual(string.Empty, panel.Query);
            Assert.IsFalse(clear.Shown());
            Assert.AreEqual("đủ", TestPanel.LabelsOf(panel)[0]);
        }

        /// Lựa chọn đang chọn có dấu ✓ (hình vẽ), không chỉ khác màu chữ.
        [Test]
        public void ChoicePage_MarksTheCurrentOptionWithACheck()
        {
            panel.ShowFromRoot(new DebugPage("chọn", p => p.AddChoice("Cỡ", new[] { "S", "M" }, "M", _ => { })));
            TestPanel.ClickRowContaining(panel, "Cỡ");

            var rows = TestPanel.Rows(panel);
            Assert.IsNull(rows[0].more, "S không phải lựa chọn hiện tại");
            Assert.AreEqual(DebugHubIcon.Symbol.Check, rows[1].more.Q<DebugHubIcon>().symbol);
        }
    }
}
