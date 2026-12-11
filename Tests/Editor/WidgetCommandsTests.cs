using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// P4 (uitk-mainline): widget của bản UI Toolkit trong cây Lệnh của bản bus-go — nhóm thu gọn (thụt một bậc), khối Nâng cao (hai
    /// bậc), Đã ghim (ghim được như ô đọc: tay nắm, số thứ tự), dock (chip là bản đọc gọn; widget không có bản gọn thì chạm mở panel ở Đã
    /// ghim), bảng lệnh (chữ phụ = bản gọn, Enter copy), lưới hai cột Gọn (widget là row rộng, không ghép cặp).
    public class WidgetCommandsTests
    {
        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;
        private PrefsSnapshot density;
        private DebugHubPanel panel;
        private PinDock dock;
        private string clipboard;
        private float now;
        private string server;

        private sealed class Plain : DebugWidget
        {
            public override VisualElement Create() => new Label("plain");
        }

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            density = new PrefsSnapshot(HubDensity.KEY);
            HubDensity.Set(DebugHubDensity.Comfy);
            registered.Clear();
            server = "đã kết nối";
            now = 0f;
            DebugHubPanel.Clock = () => now;
            clipboard = GUIUtility.systemCopyBuffer;
            panel = TestPanel.Build();
            panel.GridMinWindowWidth = 0f;
            Track(DebugHub.AddWidget(null, "wcmd.Net.Server", "máy chủ", () => new StatusWidget(() => Status.Good(server))));
            Track(DebugHub.AddWidget(null, "wcmd.Net.Upload", "tải lên", () => new ProgressWidget(() => (3f, 10f))));
            Track(DebugHub.AddWidget(null, "wcmd.Net.Graph", "đồ thị", () => new Plain()).Advanced());
            Track(DebugHub.Add(null, "wcmd.Net.Ping", "ping", () => { }));
            Track(DebugHub.Add(null, "wcmd.Net.Pong", "pong", () => { }));
            Track(DebugHub.AddValue(null, "wcmd.Net.On", "bật", () => true, _ => { }));
        }

        [TearDown]
        public void TearDown()
        {
            DebugHubPanel.Clock = () => Time.unscaledTime;
            GUIUtility.systemCopyBuffer = clipboard;
            dock?.Release();
            dock = null;
            foreach (var node in registered) DebugHub.Remove(node);
            registered.Clear();
            TestPanel.Destroy(panel);
            density.Restore();
            prefs.Restore();
        }

        private T Track<T>(T node) where T : DebugNode
        {
            registered.Add(node);
            return node;
        }

        private DebugHubRow WidgetRow(string label) =>
            TestPanel.Rows(panel).FirstOrDefault(row => row.widgetContent != null && TestPanel.Plain(row.label.text).StartsWith(label));

        private PinDock Dock()
        {
            var bubble = TestPanel.BubbleOf(panel);
            dock = PinDock.Create(panel, () => bubble, () => true, () => false);
            dock.Tick(now);
            return dock;
        }

        /// Nhóm thu gọn không dựng widget nào; mở nhóm thì widget là row của nhóm (thụt một bậc), widget `.Advanced()` vào khối Nâng
        /// cao (thu gọn mặc định; mở thì thụt hai bậc).
        [Test]
        public void Group_ShowsWidgetsOnlyWhenOpen_AdvancedWidgetsInTheAdvancedBlock()
        {
            panel.ShowFromRoot(CommandsPage.Root());
            Assert.IsNull(WidgetRow("Server"), "nhóm thu gọn: không dựng widget");
            Assert.AreEqual(0, panel.WidgetCount);

            OpenGroup.Open(CommandsPage.SubSectionId("wcmd", "Net"));
            panel.Refresh();
            var serverRow = WidgetRow("Server");
            Assert.IsNotNull(serverRow);
            Assert.AreEqual(1, serverRow.Indent, "row của nhóm thụt một bậc");
            Assert.IsNotNull(WidgetRow("Upload"));
            Assert.AreEqual("widget-block", WidgetRow("Upload").kind);
            Assert.IsNull(WidgetRow("Graph"), "khối Nâng cao thu gọn");
            StringAssert.Contains("Nâng cao (1)", TestPanel.SectionLabels(panel, "Net").Last());

            CollapsedSections.Toggle(CommandsPage.AdvancedId(CommandsPage.SubSectionId("wcmd", "Net")));
            panel.Refresh();
            Assert.IsNotNull(WidgetRow("Graph"));
            Assert.AreEqual(2, WidgetRow("Graph").Indent, "trong khối Nâng cao của nhóm: hai bậc");
        }

        /// Widget đăng ký ghim được như ô đọc: biểu tượng ghim cuối row, ghim rồi thì ở Đã ghim là cả widget (tay nắm, cùng loại row).
        [Test]
        public void Widget_IsPinnable_AndShowsWhole_InPinned()
        {
            var entry = DebugRegistry.All.First(e => e.Path == "wcmd.Net.Server");
            Assert.IsTrue(Pins.CanPin(entry.Node));
            Assert.AreEqual(PinKind.Readout, Pins.KindOf(entry.Node, false));

            OpenGroup.Open(CommandsPage.SubSectionId("wcmd", "Net"));
            panel.ShowFromRoot(CommandsPage.Root());
            var row = WidgetRow("Server");
            Assert.IsNotNull(row.Pin, "widget có biểu tượng ghim");
            TestPanel.Click(row.Pin.Icon);
            Assert.IsTrue(Pins.Contains("wcmd.Net.Server", string.Empty), "bấm ghim");

            panel.Refresh();
            var pinned = TestPanel.SectionRows(panel, "Đã ghim");
            var widget = pinned.FirstOrDefault(r => r.widgetContent != null);
            Assert.IsNotNull(widget, "Đã ghim hiện cả widget");
            Assert.AreEqual("widget", widget.kind);
            Assert.IsNotNull(widget.grip, "tay nắm như mọi ghim");
            Assert.AreEqual("đã kết nối", TestPanel.Plain(widget.Q<Label>(className: "widget-status__text").text));
        }

        /// Chip trên dock: Status / Progress hiện bản đọc gọn (sống theo nhịp 4 Hz), chạm là copy; widget không có bản gọn thì chip chỉ
        /// có tên, chạm mở panel ở trang Lệnh với Đã ghim mở.
        [Test]
        public void DockChip_ShowsTheReadout_CopiesIt_OrOpensThePanelWhenThereIsNone()
        {
            Pins.Add("wcmd.Net.Server", string.Empty);
            Pins.Add("wcmd.Net.Upload", string.Empty);
            Pins.Add("wcmd.Net.Graph", string.Empty);
            CollapsedSections.Set(CommandsPage.PINS_SECTION, true);
            Dock();
            Assert.AreEqual(3, dock.Chips.Count);
            Assert.AreEqual(PinKind.Readout, dock.Chips[0].Kind);
            Assert.AreEqual("đã kết nối", TestPanel.Plain(dock.Chips[0].Value.text));
            Assert.AreEqual("3 / 10", TestPanel.Plain(dock.Chips[1].Value.text));
            Assert.IsFalse(dock.Chips[2].Value.Shown(), "không có bản gọn: chỉ tên");

            server = "đang thử lại";
            now += PinDock.REFRESH_SECONDS;
            dock.Tick(now);
            Assert.AreEqual("đang thử lại", TestPanel.Plain(dock.Chips[0].Value.text), "chip sống theo nhịp");

            dock.Activate(dock.Chips[0]);
            Assert.AreEqual("đang thử lại", GUIUtility.systemCopyBuffer, "chạm chip có bản gọn: copy");
            Assert.IsFalse(panel.IsOpen);

            dock.Activate(dock.Chips[2]);
            Assert.IsTrue(panel.IsOpen, "chạm chip không có bản gọn: mở panel");
            Assert.IsFalse(CollapsedSections.Contains(CommandsPage.PINS_SECTION), "Đã ghim mở");
            Assert.IsNotNull(TestPanel.SectionRows(panel, "Đã ghim").FirstOrDefault(r => r.widgetContent != null),
                "widget hiện đủ ở Đã ghim");
        }

        /// Slider ghim lên dock: chip là ô đọc như cũ; chạm chip mở khay slider dùng chung sát chip (phía trong màn, cùng hàng, cao bằng
        /// chip), chạm lại thì đóng. Kéo khay: số trên chip chạy theo tay, `set` theo `live` của slider.
        [Test]
        public void SliderChip_IsAReadout_TapOpensTheSharedTray_BesideIt()
        {
            var speed = 37f;
            var sets = new List<float>();
            Track(DebugHub.AddWidget(null, "wcmd.Speed", "tốc độ",
                () => new SliderWidget(() => speed, v => { sets.Add(v); speed = v; }, 0f, 100f)));
            Pins.Add("wcmd.Speed", string.Empty);
            Dock();
            // Lớp dock chưa có cỡ lúc dựng: nhịp sau layout mới xếp dock cạnh bong bóng, thêm một lượt layout để chip đứng yên.
            TestPanel.Layout(panel);
            dock.Tick(now);
            TestPanel.Layout(panel);
            var chip = dock.Chips[0];
            Assert.AreEqual(PinKind.Readout, chip.Kind);
            Assert.AreEqual("37", TestPanel.Plain(chip.Value.text));
            Assert.IsFalse(dock.Tray.Root.Shown());

            GUIUtility.systemCopyBuffer = "x";
            dock.Activate(chip);
            // Mỗi frame dock đặt lại khay theo chip; ở đây layout chạy tay nên cho thêm một nhịp sau layout.
            TestPanel.Layout(panel);
            dock.Tick(now);
            TestPanel.Layout(panel);
            Assert.AreSame(chip, dock.Tray.Chip);
            Assert.IsTrue(dock.Tray.Root.Shown());
            Assert.IsTrue(chip.Root.ClassListContains("hub-chip--active"));
            Assert.AreEqual(37f, dock.Tray.Slider.value);
            Assert.IsEmpty(sets, "mở khay không ghi gì");
            Assert.AreEqual("x", GUIUtility.systemCopyBuffer, "chạm chip slider không copy");

            var tray = dock.Tray.Root.worldBound;
            var at = chip.Root.worldBound;
            Assert.AreEqual(at.center.y, tray.center.y, 1f, "cùng hàng với chip");
            Assert.AreEqual(at.height, tray.height, 1f, "cao bằng chip");
            if (dock.LastPlacement.Right) Assert.LessOrEqual(tray.xMax, at.xMin, "dock bám phải: khay bên trái chip");
            else Assert.GreaterOrEqual(tray.xMin, at.xMax, "dock bám trái: khay bên phải chip");

            var slider = dock.Tray.Slider;
            var dragger = slider.Q(className: BaseSlider<float>.draggerUssClassName);
            TestPanel.Mouse(dragger, EventType.MouseDown, dragger.worldBound.center);
            slider.value = 62f;
            Assert.AreEqual("62", TestPanel.Plain(chip.Value.text), "số trên chip theo tay");
            Assert.IsEmpty(sets, "slider không live: chưa thả chưa set");
            now += PinDock.REFRESH_SECONDS;
            dock.Tick(now);
            Assert.AreEqual("62", TestPanel.Plain(chip.Value.text), "nhịp 4 Hz không đè số đang kéo");
            var chipWidth = chip.Root.worldBound.width;
            var trayAt = dock.Tray.Root.worldBound;
            slider.value = 100f;   // số rộng hơn (3 chữ số)
            dock.Tick(now);
            TestPanel.Layout(panel);
            dock.Tick(now);
            TestPanel.Layout(panel);
            Assert.AreEqual(chipWidth, chip.Root.worldBound.width, 0.5f, "chip giữ sẵn chỗ cho số rộng nhất: không giãn");
            Assert.AreEqual(trayAt, dock.Tray.Root.worldBound, "đang kéo: khay đứng yên dưới tay");
            slider.value = 62f;
            TestPanel.Mouse(dragger, EventType.MouseUp, dragger.worldBound.center);
            CollectionAssert.AreEqual(new[] { 62f }, sets, "thả tay: set một lần");

            dock.Activate(chip);
            Assert.IsNull(dock.Tray.Chip, "chạm lại chip: đóng");
            Assert.IsFalse(dock.Tray.Root.Shown());
            Assert.IsFalse(chip.Root.ClassListContains("hub-chip--active"));
        }

        /// Khay đóng khi dock rảnh như lúc dock mờ (thanh âm lượng của điện thoại); đang giữ thanh thì không tính rảnh. Live: set ngay khi kéo.
        [Test]
        public void SliderTray_ClosesWhenTheDockIdles_NotWhileHeld_AndLiveSetsAsYouDrag()
        {
            var level = 0.2f;
            Track(DebugHub.AddWidget(null, "wcmd.Level", "mức", () => new SliderWidget(() => level, v => level = v, 0f, 1f, true)));
            Pins.Add("wcmd.Level", string.Empty);
            Dock();
            TestPanel.Layout(panel);
            dock.Activate(dock.Chips[0]);
            dock.Tick(now);
            TestPanel.Layout(panel);

            var slider = dock.Tray.Slider;
            var dragger = slider.Q(className: BaseSlider<float>.draggerUssClassName);
            TestPanel.Mouse(dragger, EventType.MouseDown, dragger.worldBound.center);
            slider.value = 0.7f;
            Assert.AreEqual(0.7f, level, 1e-4f, "live: set ngay khi kéo");
            now += PinDock.IDLE_SECONDS + 1f;
            dock.Tick(now);
            Assert.IsTrue(dock.Tray.IsOpen, "đang giữ thanh: không rảnh");
            TestPanel.Mouse(dragger, EventType.MouseUp, dragger.worldBound.center);

            now += PinDock.IDLE_SECONDS + 0.1f;
            dock.Tick(now);
            Assert.IsFalse(dock.Tray.IsOpen, "rảnh như lúc dock mờ: đóng");
        }

        /// Chip dài, bên trong không còn đủ chỗ: khay sang hàng kế bên, về phía cột mọc ra, thẳng mép dock.
        [Test]
        public void SliderTray_Fit_GoesBesideTheChip_OrToTheNextRowWhenThereIsNoRoom()
        {
            var area = new Rect(0f, 0f, 1080f, 1920f);
            var chip = new Rect(1072f - 400f, 1000f, 400f, 112f);
            var beside = SliderTray.Fit(chip, area, true, true);
            Assert.AreEqual(chip.xMin - SliderTray.GAP, beside.xMax, 0.01f);
            Assert.AreEqual(SliderTray.MAX_WIDTH, beside.width, 0.01f);
            Assert.AreEqual(chip.y, beside.y, 0.01f);

            var wide = new Rect(1072f - 800f, 1000f, 800f, 112f);
            var above = SliderTray.Fit(wide, area, true, true);
            Assert.AreEqual(wide.yMin - SliderTray.GAP - wide.height, above.y, 0.01f, "mọc lên: hàng trên");
            Assert.AreEqual(wide.xMax, above.xMax, 0.01f, "thẳng mép dock");
            var below = SliderTray.Fit(new Rect(8f, 300f, 800f, 112f), area, false, false);
            Assert.AreEqual(300f + 112f + SliderTray.GAP, below.y, 0.01f, "mọc xuống: hàng dưới");
            Assert.AreEqual(8f, below.x, 0.01f);
        }

        /// Bảng lệnh tìm thấy widget: chữ phụ là bản đọc gọn, Enter copy nó. Widget không có bản gọn: Enter chỉ báo, bảng vẫn mở.
        [Test]
        public void Palette_FindsWidgets_ShowsTheReadout_EnterCopiesIt()
        {
            var palette = panel.PaletteBox;
            panel.OpenPalette();
            palette.Query = "server";
            var index = palette.Items.ToList().FindIndex(item => item.Entry != null && item.Entry.Path == "wcmd.Net.Server");
            Assert.GreaterOrEqual(index, 0, "bảng lệnh có widget");
            StringAssert.Contains("đã kết nối", TestPanel.Plain(palette.DetailOf(index)));
            palette.Move(index - palette.Selected);
            palette.Submit(false);
            Assert.AreEqual("đã kết nối", GUIUtility.systemCopyBuffer);
            Assert.IsFalse(palette.IsOpen);

            panel.OpenPalette();
            palette.Query = "graph";
            index = palette.Items.ToList().FindIndex(item => item.Entry != null && item.Entry.Path == "wcmd.Net.Graph");
            palette.Move(index - palette.Selected);
            palette.Submit(false);
            Assert.IsTrue(palette.IsOpen, "không có gì để copy: bảng vẫn mở");
            StringAssert.Contains("xem trong panel", TestPanel.ResultText(panel));
        }

        /// Lưới hai cột ở Gọn ghép hai row hẹp liền nhau; widget (Inline hay Block) là row rộng: không ghép, và không làm hai lệnh
        /// hẹp hai bên nó thành một cặp.
        [Test]
        public void CompactGrid_NeverPairsAWidget()
        {
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(new DebugPage("Lưới", page =>
            {
                NodeRenderer.Render(page, Node.Action("a", () => { }), (_, _) => { });
                NodeRenderer.Render(page, Node.Status("s", () => Status.Good("ok")), (_, _) => { });
                NodeRenderer.Render(page, Node.Action("b", () => { }), (_, _) => { });
                NodeRenderer.Render(page, Node.Progress("p", () => (1f, 2f)), (_, _) => { });
                NodeRenderer.Render(page, Node.Action("c", () => { }), (_, _) => { });
                NodeRenderer.Render(page, Node.Action("d", () => { }), (_, _) => { });
            }, grid: true));

            var rows = TestPanel.Rows(panel);
            DebugHubRow Row(string label) => rows.First(r => TestPanel.Plain(r.label.text).StartsWith(label));
            Assert.IsNull(TestPanel.PairOf(Row("s")), "widget Inline không ghép");
            Assert.IsNull(TestPanel.PairOf(Row("p")), "widget Block không ghép");
            Assert.IsNull(TestPanel.PairOf(Row("a")), "a, b cách nhau bởi widget: không thành cặp");
            Assert.IsNull(TestPanel.PairOf(Row("b")));
            Assert.IsNotNull(TestPanel.PairOf(Row("c")), "c, d liền nhau: một cặp (lưới đang bật)");
            Assert.AreEqual(TestPanel.PairOf(Row("c")), TestPanel.PairOf(Row("d")));
        }
    }
}
