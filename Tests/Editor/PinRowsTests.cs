using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Hlight.Debug.Hub.Tests
{
    /// Ghim trong panel: mục Đã ghim đầu trang Lệnh, biểu tượng ghim cuối row (Gọn: hiện khi rê chuột; Thoáng: chỉ khi đã ghim),
    /// giữ row / chuột phải mở menu ghim, ghim từ Gần đây, ghim chết / sống lại, số thứ tự và xếp lại. Panel thật từ prefab; giờ
    /// đưa vào bằng tay.
    public class PinRowsTests
    {
        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;
        private Transform content;
        private float now;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            registered.Clear();
            now = 0f;
            DebugHubPanel.Clock = () => now;
            panel = TestPanel.Build();
            content = panel.transform.Find("Window/Scroll View/Viewport/Content");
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
            var row = TestPanel.SectionRows(panel, section).FirstOrDefault(r => TestPanel.Plain(r.label.text).StartsWith(name));
            Assert.IsNotNull(row, $"không thấy row \"{name}\" trong mục \"{section}\"");
            return row;
        }

        private static RowPin PinOf(DebugHubRow row)
        {
            var pin = row.GetComponent<RowPin>();
            Assert.IsNotNull(pin, "row lệnh phải có RowPin");
            Assert.IsNotNull(pin.Target);
            return pin;
        }

        private static List<string> Lines() => Pins.All.Select(pin => pin.Line).ToList();

        private static PointerEventData Pointer(PointerEventData.InputButton button, Vector2 position) =>
            new(null) { button = button, position = position, eligibleForClick = true };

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
        /// này". Mỗi row có tay nắm để kéo xếp.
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
            foreach (var row in rows) Assert.IsTrue(row.transform.Find(DebugHubPanel.GRIP).gameObject.activeSelf);
            Assert.AreEqual("3", TestPanel.SectionHeaderRow(panel, "Đã ghim").detail.text);

            rows[1].button.onClick.Invoke();
            Assert.AreEqual(5, level, "preset chạy đúng đối số đã ghim");
            rows[2].button.onClick.Invoke();
            StringAssert.Contains("chưa có trong cảnh này", panel.LastResult);
        }

        /// Gọn: số 1–9 trước nhãn; ghim không ghép hai cột (có tay nắm và số).
        [Test]
        public void PinsSection_Compact_HasNumberBadges_AndOneColumn()
        {
            Track(DebugHub.Add(null, "pinrow.a", "d", () => { }));
            Track(DebugHub.Add(null, "pinrow.b", "d", () => { }));
            Pins.Add("pinrow.a", string.Empty);
            Pins.Add("pinrow.b", string.Empty);
            panel.Density = DebugHubDensity.Compact;

            panel.ShowFromRoot(CommandsPage.Root());

            var rows = TestPanel.SectionRows(panel, "Đã ghim");
            StringAssert.StartsWith(DebugHubPanel.PinBadge(0) + "a", rows[0].label.text);
            StringAssert.StartsWith(DebugHubPanel.PinBadge(1) + "b", rows[1].label.text);
            Assert.AreEqual(content, rows[0].transform.parent);
            Assert.AreEqual(content, rows[1].transform.parent);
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
            panel.ShowFromRoot(CommandsPage.Root());

            var row = Row("pinrow", "go");
            var pin = PinOf(row);
            Assert.IsTrue(pin.IconShown, "chưa ghim vẫn thấy biểu tượng");
            var glyph = pin.Icon.GetComponentInChildren<DebugHubIcon>(true);
            Assert.AreEqual(RowPin.IDLE_ALPHA, glyph.color.a, 0.001f);
            var hover = row.GetComponent<RowHover>();
            hover.Light();
            Assert.AreEqual(1f, glyph.color.a, 0.001f, "rê chuột: rõ hẳn");
            hover.Unlight();
            Assert.IsTrue(pin.IconShown);
            Assert.AreEqual(RowPin.IDLE_ALPHA, glyph.color.a, 0.001f);

            hover.Light();
            ResultLine.All = true;   // lời báo "Đã ghim" chỉ hiện khi bật "Tất cả"
            pin.Icon.onClick.Invoke();

            CollectionAssert.AreEqual(new[] { "pinrow.go" }, Lines());
            StringAssert.Contains("Đã ghim", panel.LastResult);
            var again = PinOf(Row("pinrow", "go"));
            Assert.IsTrue(again.Pinned);
            Assert.IsTrue(again.IconShown, "đã ghim: biểu tượng đặc luôn hiện");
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

            pin.Icon.onClick.Invoke();
            pin = PinOf(Row("pinrow", "go"));
            Assert.IsTrue(pin.Pinned);
            Assert.IsTrue(pin.IconShown);

            ResultLine.All = true;
            pin.Icon.onClick.Invoke();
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

            arg.text = "5";
            Assert.IsTrue(pin.Pinned);
            Assert.IsTrue(pin.IconShown);

            arg.text = "6";
            Assert.IsFalse(pin.Pinned, "6 chưa ghim: không đặc");
            Assert.IsTrue(pin.PinnedOther);
            Assert.IsTrue(pin.IconShown, "ghim đối số khác: biểu tượng rỗng vẫn hiện");

            pin.Icon.onClick.Invoke();
            CollectionAssert.AreEquivalent(new[] { "pinrow.goto 5", "pinrow.goto 6" }, Lines(), "bấm biểu tượng rỗng: ghim thêm 6");

            var again = PinOf(Row("pinrow", "goto"));
            Assert.IsTrue(again.Pinned, "giờ 6 đã ghim: đặc");
            again.Icon.onClick.Invoke();
            CollectionAssert.AreEqual(new[] { "pinrow.goto 5" }, Lines(), "bấm biểu tượng đặc: bỏ đúng 6, giữ 5");
        }

        /// Cột ghim lùi các con neo mép phải của row; row về pool thì trả lại đúng chỗ cũ.
        [Test]
        public void PinColumn_IsGivenBack_WhenTheRowIsReused()
        {
            Track(DebugHub.Add(null, "pinrow.go", "d", () => { }));
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(CommandsPage.Root());
            var row = Row("pinrow", "go");
            var shifted = row.label.rectTransform.offsetMax.x;

            panel.ShowFromRoot(new DebugPage("plain", p => p.AddAction("plain", () => { })));

            var reused = TestPanel.Rows(panel)[0];
            Assert.IsTrue(!reused.TryGetComponent<RowPin>(out var leftover) || leftover.Target == null);
            Assert.Greater(reused.label.rectTransform.offsetMax.x, shifted, "nhãn không còn chừa cột ghim");
        }

        #endregion

        #region Menu

        /// Thoáng: giữ row 0,45 s mở menu ghim, và cú nhấc tay sau đó không còn là một lần bấm row. Trượt quá 8 px là đang cuộn: thôi.
        [Test]
        public void LongPress_OpensTheMenu_AndMovingCancels()
        {
            var ran = 0;
            Track(DebugHub.Add(null, "pinrow.go", "d", () => ran++).Stays());
            panel.ShowFromRoot(CommandsPage.Root());
            var pin = PinOf(Row("pinrow", "go"));

            var press = Pointer(PointerEventData.InputButton.Left, new Vector2(100f, 100f));
            pin.OnPointerDown(press);
            now = 0.3f;
            panel.TickTimers();
            Assert.AreEqual(1, panel.StackDepth, "chưa đủ 0,45 s");
            now = 0.5f;
            panel.TickTimers();
            Assert.AreEqual(2, panel.StackDepth);
            Assert.IsFalse(press.eligibleForClick, "nhấc tay không chạy row");
            Assert.AreEqual(0, ran);
            var labels = TestPanel.LabelsOf(panel);
            CollectionAssert.Contains(labels, "Ghim ra màn hình");
            CollectionAssert.Contains(labels, "Copy dòng lệnh");

            TestPanel.ClickRowContaining(panel, "Ghim ra màn hình");
            Assert.AreEqual(1, panel.StackDepth);
            CollectionAssert.AreEqual(new[] { "pinrow.go" }, Lines());

            pin = PinOf(Row("pinrow", "go"));
            now = 1f;
            press = Pointer(PointerEventData.InputButton.Left, new Vector2(100f, 100f));
            pin.OnPointerDown(press);
            press.position += new Vector2(12f, 0f);
            now = 2f;
            panel.TickTimers();
            Assert.AreEqual(1, panel.StackDepth, "trượt tay: không mở menu");
        }

        /// Gọn không giữ row: chuột phải mở menu. Giá trị có thêm "Ghim preset" (gán đúng giá trị đang có) và "Copy giá trị".
        [Test]
        public void RightClick_OpensTheMenu_WithAPresetForValues()
        {
            var coin = 50;
            Track(DebugHub.AddValue(null, "pinrow.coin", "d", () => coin, v => coin = v));
            panel.Density = DebugHubDensity.Compact;
            panel.ShowFromRoot(CommandsPage.Root());

            PinOf(Row("pinrow", "coin")).OnPointerClick(Pointer(PointerEventData.InputButton.Right, Vector2.zero));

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
            row.Inline.Args[0].text = "25";

            PinOf(row).OnPointerClick(Pointer(PointerEventData.InputButton.Right, Vector2.zero));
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
            var pin = PinOf(row);
            row.GetComponent<RowHover>().Light();
            pin.Icon.onClick.Invoke();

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
                PinOf(row).OnPointerClick(Pointer(PointerEventData.InputButton.Right, Vector2.zero));
                CollectionAssert.Contains(TestPanel.LabelsOf(panel), "Bỏ ghim");
                TestPanel.ClickRowContaining(panel, "Copy dòng lệnh");
                Assert.AreEqual("pinrow.goto 9", GUIUtility.systemCopyBuffer);
            }
            finally { GUIUtility.systemCopyBuffer = backup; }
        }

        /// Chạy từ row thì row loé lên (như chip của dock).
        [Test]
        public void RunningARow_FlashesIt()
        {
            Track(DebugHub.Add(null, "pinrow.go", "d", () => { }).Stays());
            panel.ShowFromRoot(CommandsPage.Root());
            var row = Row("pinrow", "go");

            row.button.onClick.Invoke();

            var flash = row.transform.Find(FlashOverlay.NAME);
            Assert.IsNotNull(flash);
            Assert.IsTrue(flash.gameObject.activeSelf);
        }

        #endregion
    }
}
