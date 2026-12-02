using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Ghim trong panel: mục Đã ghim đầu trang Lệnh, biểu tượng ghim cuối row (luôn hiện, rõ hơn khi rê chuột ở Gọn), giữ row / chuột
    /// phải mở menu ghim, ghim từ Gần đây, ghim chết / sống lại, số thứ tự và xếp lại bằng tay nắm. Panel thật từ prefab; giờ đưa vào
    /// bằng tay.
    ///
    /// P3e (uitk-mainline): viết lại từ bản uGUI — biểu tượng là <see cref="RowPin"/> (row.Pin) thay component uGUI, bấm qua
    /// TestPanel.Click, giữ / chuột phải / kéo tay nắm bằng sự kiện pointer UI Toolkit gửi vào đúng element (TestPanel.Mouse*).
    public class PinRowsTests
    {
        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;
        private float now;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            registered.Clear();
            Pins.ClearSets();
            now = 0f;
            DebugHubPanel.Clock = () => now;
            HubDensity.HoverAvailable = true;
            panel = TestPanel.Build();
        }

        [TearDown]
        public void TearDown()
        {
            DebugHubPanel.Clock = () => Time.unscaledTime;
            HubDensity.HoverAvailable = !Application.isMobilePlatform;
            foreach (var node in registered) DebugHub.Remove(node);
            registered.Clear();
            Pins.ClearSets();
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
            var row = TestPanel.SectionRows(panel, section).FirstOrDefault(r => TestPanel.Plain(r.label.text).StartsWith(name));
            Assert.IsNotNull(row, $"không thấy row \"{name}\" trong mục \"{section}\"");
            return row;
        }

        private static RowPin PinOf(DebugHubRow row)
        {
            Assert.IsNotNull(row.Pin, "row lệnh phải có biểu tượng ghim");
            Assert.IsNotNull(row.Pin.Target);
            return row.Pin;
        }

        private static List<string> Lines() => Pins.All.Select(pin => pin.Line).ToList();

        #region Section

        /// Đã ghim là mục đầu; chưa ghim gì thì có lời nhắc theo cách ghim của mật độ.
        [Test]
        public void PinsSection_IsFirst_WithAHintThatFollowsDensity()
        {
            Track(DebugHub.Add(null, "pinrow.go", "d", () => { }));
            panel.ShowFromRoot(CommandsPage.Root());

            Assert.AreEqual(CommandsPage.PINS_SECTION, panel.SectionIds[0]);
            StringAssert.Contains(CommandsPage.EmptyPinsHint(DebugHubDensity.Comfy), TestPanel.SectionLabels(panel, "Đã ghim")[0]);

            panel.Density = DebugHubDensity.Compact;
            StringAssert.Contains(CommandsPage.EmptyPinsHint(DebugHubDensity.Compact), TestPanel.SectionLabels(panel, "Đã ghim")[0]);
            Assert.AreNotEqual(CommandsPage.EmptyPinsHint(DebugHubDensity.Comfy), CommandsPage.EmptyPinsHint(DebugHubDensity.Compact));
        }

        /// Ghim sống dựng như row thường, ghim có đối số là row preset, ghim của cảnh khác mờ + gạch ngang + "chưa có trong cảnh
        /// này". Mỗi row có tay nắm để kéo xếp và biểu tượng ghim đặc.
        [Test]
        public void PinsSection_RendersLivePresetAndDeadPins()
        {
            var flag = false;
            var level = 0;
            Track(DebugHub.AddValue(null, "pinrow.flag", "d", () => flag, v => flag = v));
            Track(DebugHub.Add<int>(null, "pinrow.goto", "d", v => level = v).Stays());
            Pins.Add("pinrow.flag", string.Empty);
            Pins.Add("pinrow.goto", "5");
            Pins.Add("pinrow.gone", string.Empty);

            panel.ShowFromRoot(CommandsPage.Root());

            var rows = TestPanel.SectionRows(panel, "Đã ghim");
            Assert.AreEqual(3, rows.Count);
            Assert.IsNotNull(rows[0].toggle, "bool sống: công tắc");
            StringAssert.StartsWith("goto 5", TestPanel.Plain(rows[1].label.text));
            StringAssert.Contains("<s>gone</s>", rows[2].label.text);
            StringAssert.Contains("chưa có trong cảnh này", rows[2].label.text);
            foreach (var row in rows)
            {
                Assert.IsNotNull(row.grip, "tay nắm");
                Assert.AreSame(row, row.grip.parent);
                Assert.IsTrue(PinOf(row).Pinned, "row của Đã ghim: biểu tượng đặc");
            }
            Assert.AreEqual("3", TestPanel.SectionHeaderRow(panel, "Đã ghim").detail.text);

            TestPanel.Click(rows[1].button);
            Assert.AreEqual(5, level, "preset chạy đúng đối số đã ghim");
            TestPanel.Click(rows[2].button);
            StringAssert.Contains("chưa có trong cảnh này", panel.LastResult);
        }

        /// Gọn: số 1–9 trước nhãn; ghim không ghép hai cột (có tay nắm và số) dù trang đang dựng lưới.
        [Test]
        public void PinsSection_Compact_HasNumberBadges_AndOneColumn()
        {
            Track(DebugHub.Add(null, "pinrow.a", "d", () => { }));
            Track(DebugHub.Add(null, "pinrow.b", "d", () => { }));
            Pins.Add("pinrow.a", string.Empty);
            Pins.Add("pinrow.b", string.Empty);
            panel.GridMinWindowWidth = 0f;
            panel.Density = DebugHubDensity.Compact;

            panel.ShowFromRoot(CommandsPage.Root());

            var rows = TestPanel.SectionRows(panel, "Đã ghim");
            StringAssert.StartsWith(DebugHubPanel.PinBadge(0) + "a", rows[0].label.text);
            StringAssert.StartsWith(DebugHubPanel.PinBadge(1) + "b", rows[1].label.text);
            Assert.IsNull(TestPanel.PairOf(rows[0]));
            Assert.IsNull(TestPanel.PairOf(rows[1]));
        }

        /// Bộ ghim đặt sẵn chỉ đọc: không có tay nắm (vẫn có số ở Gọn).
        [Test]
        public void PresetSet_HasNoGrip()
        {
            Track(DebugHub.Add(null, "pinrow.a", "d", () => { }));
            DebugHub.PinSet("Đặt sẵn", "pinrow.a");
            Pins.SelectSet("Đặt sẵn");
            panel.ShowFromRoot(CommandsPage.Root());

            var row = TestPanel.SectionRows(panel, "Đã ghim").First(r => r.Chips == null);
            Assert.IsNull(row.grip);
            Assert.IsNotNull(row.Pin);
        }

        /// Kéo tay nắm thả ở row khác = dời ghim tới chỗ đó; thứ tự mới lưu ngay và trang dựng theo.
        [Test]
        public void Reorder_MovesThePin_AndTheSectionFollows()
        {
            foreach (var name in new[] { "a", "b", "c" })
            {
                Track(DebugHub.Add(null, "pinrow." + name, "d", () => { }));
                Pins.Add("pinrow." + name, string.Empty);
            }
            panel.ShowFromRoot(CommandsPage.Root());

            panel.MovePin(0, 2);

            CollectionAssert.AreEqual(new[] { "pinrow.b", "pinrow.c", "pinrow.a" }, Lines());
            var labels = TestPanel.SectionLabels(panel, "Đã ghim").Select(TestPanel.Plain).ToList();
            StringAssert.StartsWith("b", labels[0]);
            StringAssert.StartsWith("a", labels[2]);
            Pins.Unload();
            CollectionAssert.AreEqual(new[] { "pinrow.b", "pinrow.c", "pinrow.a" }, Lines(), "đã lưu");
        }

        /// Kéo tay nắm bằng pointer thật: nhấn trên tay nắm row 1, kéo xuống tới row 3 (row đích tô ngọc), thả = ghim 1 thành ghim 3.
        /// Trang không cuộn theo cú kéo.
        [Test]
        public void DragTheGrip_ReordersByPointer()
        {
            foreach (var name in new[] { "a", "b", "c" })
            {
                Track(DebugHub.Add(null, "pinrow." + name, "d", () => { }));
                Pins.Add("pinrow." + name, string.Empty);
            }
            panel.ShowFromRoot(CommandsPage.Root());
            var rows = TestPanel.SectionRows(panel, "Đã ghim");
            TestPanel.Layout(rows[0]);
            var scroll = TestPanel.ScrollOf(panel).scrollOffset.y;
            var delta = new Vector2(0f, rows[2].worldBound.center.y - rows[0].worldBound.center.y);

            var end = TestPanel.Press(rows[0].grip, delta);

            Assert.AreEqual(2, panel.PinDropTarget, "đang kéo tới row 3");
            Assert.IsTrue(rows[2].ClassListContains("row--drop"), "row đích tô ngọc");
            TestPanel.Mouse(rows[0].grip, EventType.MouseUp, end);

            CollectionAssert.AreEqual(new[] { "pinrow.b", "pinrow.c", "pinrow.a" }, Lines());
            Assert.AreEqual(-1, panel.PinDropTarget);
            Assert.AreEqual(scroll, TestPanel.ScrollOf(panel).scrollOffset.y, 0.5f, "kéo tay nắm không cuộn trang");
        }

        [Test]
        public void PinDropIndex_PicksTheNearestRow()
        {
            var centers = new[] { 100f, 0f, -100f };
            Assert.AreEqual(0, DebugHubPanel.PinDropIndex(140f, centers));
            Assert.AreEqual(1, DebugHubPanel.PinDropIndex(-30f, centers));
            Assert.AreEqual(2, DebugHubPanel.PinDropIndex(-400f, centers));
            Assert.AreEqual(-1, DebugHubPanel.PinDropIndex(0f, new float[0]));
        }

        /// Ghim của lệnh chưa đăng ký giữ chỗ (mờ); lệnh đăng ký lại là sáng, gỡ đi là mờ lại.
        [Test]
        public void DeadPin_LightsUpWhenRegistered_AndDimsWhenRemoved()
        {
            Pins.Add("pinrow.later", string.Empty);
            panel.ShowFromRoot(CommandsPage.Root());
            StringAssert.Contains("<s>later</s>", TestPanel.SectionLabels(panel, "Đã ghim")[0]);

            var node = Track(DebugHub.Add(null, "pinrow.later", "d", () => { }));
            panel.Refresh();
            Assert.AreEqual("later", TestPanel.SectionLabels(panel, "Đã ghim")[0].Split('\n')[0]);

            DebugHub.Remove(node);
            panel.Refresh();
            StringAssert.Contains("<s>later</s>", TestPanel.SectionLabels(panel, "Đã ghim")[0]);
        }

        #endregion

        #region Pin icon

        /// Gọn: biểu tượng luôn hiện (rỗng, mờ), rê chuột vào row thì rõ hơn; bấm là ghim, row thành đặc và lên mục Đã ghim.
        [Test]
        public void Compact_IconAlwaysShown_BrighterOnHover_AndPins()
        {
            Track(DebugHub.Add(null, "pinrow.go", "d", () => { }));
            panel.Density = DebugHubDensity.Compact;
            panel.GridMinWindowWidth = float.MaxValue;
            panel.ShowFromRoot(CommandsPage.Root());

            var row = Row("pinrow", "go");
            var pin = PinOf(row);
            Assert.IsTrue(pin.IconShown, "chưa ghim vẫn thấy biểu tượng");
            Assert.IsFalse(pin.Bright, "chưa ghim, không rê: mờ");
            Assert.IsFalse(pin.Icon.ClassListContains("row__pin--on"));
            row.Light();
            Assert.IsTrue(pin.Bright, "rê chuột: rõ hẳn");
            Assert.IsTrue(row.ClassListContains("row--lit"));
            row.Unlight();
            Assert.IsTrue(pin.IconShown);
            Assert.IsFalse(pin.Bright);

            ResultLine.All = true;   // lời báo "Đã ghim" chỉ hiện khi bật "Tất cả" (P3f)
            TestPanel.Click(pin.Icon);

            CollectionAssert.AreEqual(new[] { "pinrow.go" }, Lines());
            StringAssert.Contains("Đã ghim", panel.LastResult);
            var again = PinOf(Row("pinrow", "go"));
            Assert.IsTrue(again.Pinned);
            Assert.IsTrue(again.IconShown, "đã ghim: biểu tượng đặc luôn hiện");
            Assert.IsTrue(again.Icon.ClassListContains("row__pin--on"));
            Assert.AreEqual(1, TestPanel.SectionRows(panel, "Đã ghim").Count);
        }

        /// Thoáng: biểu tượng cũng luôn hiện (ghim không chỉ qua giữ row); bấm là ghim, bấm lần nữa là bỏ ghim.
        [Test]
        public void Comfy_IconAlwaysShown_ClickPinsThenUnpins()
        {
            Track(DebugHub.Add(null, "pinrow.go", "d", () => { }));
            panel.ShowFromRoot(CommandsPage.Root());
            var pin = PinOf(Row("pinrow", "go"));
            Assert.IsTrue(pin.IconShown);
            Assert.IsFalse(pin.Pinned);

            TestPanel.Click(pin.Icon);
            pin = PinOf(Row("pinrow", "go"));
            Assert.IsTrue(pin.Pinned);
            Assert.IsTrue(pin.IconShown);

            ResultLine.All = true;
            TestPanel.Click(pin.Icon);
            Assert.AreEqual(0, Pins.Count);
            StringAssert.Contains("Đã bỏ ghim", panel.LastResult);
            Assert.IsTrue(PinOf(Row("pinrow", "go")).IconShown, "bỏ ghim: về biểu tượng rỗng, vẫn hiện");
        }

        /// Row có ô đối số: biểu tượng đặc chỉ khi **đúng** đối số đang gõ đã ghim (bấm = bỏ ghim đúng cái đó); lệnh ghim với đối số
        /// khác thì biểu tượng rỗng màu accent (bấm = ghim thêm). Biểu tượng đổi theo lúc gõ.
        [Test]
        public void ArgsRow_FilledIconMeansTheseArgumentsArePinned()
        {
            Track(DebugHub.Add<int>(null, "pinrow.goto", "d", _ => { }).Stays());
            Pins.Add("pinrow.goto", "5");
            panel.ShowFromRoot(CommandsPage.Root());
            var row = Row("pinrow", "goto");
            var pin = PinOf(row);
            var arg = row.Inline.Args[0];

            arg.value = "5";
            Assert.IsTrue(pin.Pinned);
            Assert.IsTrue(pin.IconShown);

            arg.value = "6";
            Assert.IsFalse(pin.Pinned, "6 chưa ghim: không đặc");
            Assert.IsTrue(pin.PinnedOther);
            Assert.IsTrue(pin.IconShown, "ghim đối số khác: biểu tượng rỗng vẫn hiện");
            Assert.IsTrue(pin.Icon.ClassListContains("row__pin--on"), "rỗng màu ngọc");

            TestPanel.Click(pin.Icon);
            CollectionAssert.AreEquivalent(new[] { "pinrow.goto 5", "pinrow.goto 6" }, Lines(), "bấm biểu tượng rỗng: ghim thêm 6");

            var again = PinOf(Row("pinrow", "goto"));
            Assert.IsTrue(again.Pinned, "giờ 6 đã ghim: đặc");
            TestPanel.Click(again.Icon);
            CollectionAssert.AreEqual(new[] { "pinrow.goto 5" }, Lines(), "bấm biểu tượng đặc: bỏ đúng 6, giữ 5");
        }

        /// Ghim là một cột của row, vá được: lượt vá giữ nguyên nút ghim; trang mới không ghim được thì row không có ghim.
        [Test]
        public void PinColumn_IsPatchedInPlace_AndAbsentOnPlainRows()
        {
            Track(DebugHub.Add(null, "pinrow.go", "d", () => { }));
            panel.ShowFromRoot(CommandsPage.Root());
            var row = Row("pinrow", "go");
            var icon = PinOf(row).Icon;
            var patches = panel.PatchCount;

            panel.Refresh();

            Assert.Greater(panel.PatchCount, patches, "trang Lệnh vá được khi có ghim");
            Assert.AreSame(icon, Row("pinrow", "go").Pin.Icon, "vá tại chỗ: cùng nút ghim");

            panel.ShowFromRoot(new DebugPage("plain", p => p.AddAction("plain", () => { })));
            var plain = TestPanel.Rows(panel)[0];
            Assert.IsNull(plain.Pin);
            Assert.IsNull(plain.Q(RowPin.NAME));
        }

        #endregion

        #region Menu

        /// Thoáng: giữ row 0,45 s mở menu ghim, và cú nhấc tay sau đó không còn là một lần bấm row. Trượt quá 8 đơn vị là đang cuộn: thôi.
        [Test]
        public void LongPress_OpensTheMenu_AndMovingCancels()
        {
            var ran = 0;
            Track(DebugHub.Add(null, "pinrow.go", "d", () => ran++).Stays());
            panel.ShowFromRoot(CommandsPage.Root());
            var row = Row("pinrow", "go");

            TestPanel.MouseButton(row.button, EventType.MouseDown, 0);
            now = 0.3f;
            panel.TickTimers();
            Assert.AreEqual(1, panel.StackDepth, "chưa đủ 0,45 s");
            now = 0.5f;
            panel.TickTimers();
            Assert.AreEqual(2, panel.StackDepth);
            Assert.IsNull(TestPanel.ScrollOf(panel).panel.GetCapturingElement(PointerId.mousePointerId),
                "nút đang giữ đã nhả pointer: cú nhấc tay sau đó không thành một lần bấm row");
            Assert.AreEqual(0, ran, "nhấc tay không chạy row");
            var labels = TestPanel.LabelsOf(panel);
            CollectionAssert.Contains(labels, "Ghim ra màn hình");
            CollectionAssert.Contains(labels, "Copy dòng lệnh");

            TestPanel.ClickRowContaining(panel, "Ghim ra màn hình");
            Assert.AreEqual(1, panel.StackDepth);
            CollectionAssert.AreEqual(new[] { "pinrow.go" }, Lines());

            row = Row("pinrow", "go");
            now = 1f;
            TestPanel.Layout(row);
            var at = row.button.worldBound.center;
            TestPanel.MouseButton(row.button, EventType.MouseDown, 0);
            TestPanel.Mouse(row.button, EventType.MouseDrag, at + new Vector2(12f, 0f));
            now = 2f;
            panel.TickTimers();
            Assert.AreEqual(1, panel.StackDepth, "trượt tay: không mở menu");
            TestPanel.Mouse(row.button, EventType.MouseUp, at + new Vector2(12f, 0f));
        }

        /// Gọn không giữ row: giữ 0,45 s không mở gì (chuột), cú nhả vẫn là bấm row.
        [Test]
        public void Compact_LongPress_DoesNothing()
        {
            var ran = 0;
            Track(DebugHub.Add(null, "pinrow.go", "d", () => ran++).Stays());
            panel.Density = DebugHubDensity.Compact;
            panel.GridMinWindowWidth = float.MaxValue;
            panel.ShowFromRoot(CommandsPage.Root());
            var row = Row("pinrow", "go");

            TestPanel.MouseButton(row.button, EventType.MouseDown, 0);
            now = 1f;
            panel.TickTimers();
            Assert.AreEqual(1, panel.StackDepth);
            TestPanel.MouseButton(row.button, EventType.MouseUp, 0);
            Assert.AreEqual(1, ran);
        }

        /// Chuột phải (cả hai mật độ) mở menu. Giá trị có thêm "Ghim preset" (gán đúng giá trị đang có) và "Copy giá trị".
        [Test]
        public void RightClick_OpensTheMenu_WithAPresetForValues()
        {
            var coin = 50;
            Track(DebugHub.AddValue(null, "pinrow.coin", "d", () => coin, v => coin = v));
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(CommandsPage.Root());

            var row = Row("pinrow", "coin");
            TestPanel.MouseButton(row.label, EventType.MouseDown, 1);
            TestPanel.MouseButton(row.label, EventType.MouseUp, 1);

            Assert.AreEqual(2, panel.StackDepth);
            var labels = TestPanel.LabelsOf(panel).Select(TestPanel.Plain).ToList();
            CollectionAssert.Contains(labels, "Ghim ra màn hình");
            CollectionAssert.Contains(labels, "Ghim preset \"coin = 50\"");
            CollectionAssert.Contains(labels, "Copy dòng lệnh");
            CollectionAssert.Contains(labels, "Copy giá trị");
            Assert.IsFalse(labels.Exists(l => l.Contains("Theo dõi")), "theo dõi (Objects) ở nút …, không ở menu ghim");

            TestPanel.ClickRowContaining(panel, "Ghim preset");
            CollectionAssert.AreEqual(new[] { "pinrow.coin 50" }, Lines());
            StringAssert.Contains("coin = 50", TestPanel.Plain(TestPanel.SectionLabels(panel, "Đã ghim")[0]));
        }

        /// Row có ô đối số: ghim đúng đối số đang gõ.
        [Test]
        public void ArgsRow_PinsTheArgumentsBeingTyped()
        {
            Track(DebugHub.Add<int>(null, "pinrow.goto", "d", _ => { }));
            panel.ShowFromRoot(CommandsPage.Root());
            var row = Row("pinrow", "goto");
            row.Inline.Args[0].value = "25";

            panel.OpenPinMenu(PinOf(row).Target);
            TestPanel.ClickRowContaining(panel, "Ghim \"goto");

            CollectionAssert.AreEqual(new[] { "pinrow.goto 25" }, Lines());
        }

        /// Dòng Gần đây ghim được: ghim đúng dòng lệnh đó.
        [Test]
        public void RecentRow_CanBePinned()
        {
            Track(DebugHub.Add<int>(null, "pinrow.goto", "d", _ => { }));
            DebugHub.Execute("pinrow.goto 7", out _);
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(CommandsPage.Root());

            var row = TestPanel.SectionRows(panel, "Gần đây").First(r => TestPanel.Plain(r.label.text).StartsWith("goto 7"));
            row.Light();
            TestPanel.Click(PinOf(row).Icon);

            CollectionAssert.AreEqual(new[] { "pinrow.goto 7" }, Lines());
        }

        /// Copy dòng lệnh: đúng cú pháp Execute.
        [Test]
        public void Menu_CopiesTheCommandLine()
        {
            Track(DebugHub.Add<int>(null, "pinrow.goto", "d", _ => { }));
            Pins.Add("pinrow.goto", "9");
            panel.ShowFromRoot(CommandsPage.Root());
            var backup = GUIUtility.systemCopyBuffer;
            try
            {
                var row = TestPanel.SectionRows(panel, "Đã ghim")[0];
                TestPanel.MouseButton(row.label, EventType.MouseDown, 1);
                TestPanel.MouseButton(row.label, EventType.MouseUp, 1);
                CollectionAssert.Contains(TestPanel.LabelsOf(panel), "Bỏ ghim");
                TestPanel.ClickRowContaining(panel, "Copy dòng lệnh");
                Assert.AreEqual("pinrow.goto 9", GUIUtility.systemCopyBuffer);
            }
            finally { GUIUtility.systemCopyBuffer = backup; }
        }

        #endregion
    }
}
