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

        /// Slider ghim lên dock là chip số: −/+ ghi qua setter của widget theo bước (mặc định 1% khoảng), bám lưới bước, kẹp biên; giữ thì
        /// lặp như chip số; nhịp 4 Hz đọc lại giá trị game đổi; chạm chip chỉ báo giá trị.
        [Test]
        public void SliderChip_StepsThroughTheWidgetSetter()
        {
            var speed = 37.4f;
            Track(DebugHub.AddWidget(null, "wcmd.Speed", "tốc độ", () => new SliderWidget(() => speed, v => speed = v, 0f, 100f)));
            Pins.Add("wcmd.Speed", string.Empty);
            Dock();
            var chip = dock.Chips[0];
            Assert.AreEqual(PinKind.Number, chip.Kind);
            Assert.IsNotNull(chip.Steps);
            Assert.AreEqual("37.4", TestPanel.Plain(chip.Value.text));

            chip.Steps.StepBy(1);
            Assert.AreEqual(38f, speed, 1e-4f, "bước 1% rồi bám lưới bước");
            Assert.AreEqual("38", TestPanel.Plain(chip.Value.text));
            chip.Steps.StepBy(-3);
            Assert.AreEqual(35f, speed, 1e-4f);
            chip.Steps.StepBy(500);
            Assert.AreEqual(100f, speed, 1e-4f, "kẹp max");

            TestPanel.MouseButton(chip.Steps.Minus, EventType.MouseDown, 0);
            for (var i = 0; i < 10; i++)
            {
                now += 0.1f;
                dock.Tick(now);
            }
            TestPanel.MouseButton(chip.Steps.Minus, EventType.MouseUp, 0);
            Assert.Less(speed, 98f, "giữ − thì lặp");

            speed = 12f;
            now += PinDock.REFRESH_SECONDS;
            dock.Tick(now);
            Assert.AreEqual("12", TestPanel.Plain(chip.Value.text), "chip đọc lại giá trị game đổi");

            dock.Activate(chip);
            Assert.AreEqual(12f, speed, "chạm chip không đổi giá trị");
            Assert.IsFalse(panel.IsOpen);
        }

        [Test]
        public void SliderChip_UsesTheGivenStep_AndStopsAtTheEdges()
        {
            var level = 0f;
            Track(DebugHub.AddWidget(null, "wcmd.Level", "mức", () => new SliderWidget(() => level, v => level = v, 0f, 1f, 0.25f)));
            Pins.Add("wcmd.Level", string.Empty);
            Dock();
            var chip = dock.Chips[0];

            chip.Steps.StepBy(-1);
            Assert.AreEqual(0f, level, "đã ở min: không đổi");
            chip.Steps.StepBy(1);
            Assert.AreEqual(0.25f, level, 1e-4f);
            Assert.AreEqual("0.25", TestPanel.Plain(chip.Value.text));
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
