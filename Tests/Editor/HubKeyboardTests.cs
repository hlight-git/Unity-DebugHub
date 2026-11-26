using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace Hlight.Debug.Hub.Tests
{
    /// Phím đưa vào bằng tay cho HubKeyboard: một frame một tổ hợp.
    internal sealed class FakeKeys : IHubKeyReader
    {
        private readonly HashSet<HubKey> pressed = new();
        private readonly HashSet<HubKey> held = new();

        public bool Shift { get; set; }
        public bool Control { get; set; }
        public bool Alt { get; set; }
        public bool Command { get; set; }
        public bool PointerPressed { get; set; }
        public Vector2? PointerPosition { get; set; }

        public bool AnyPressed => pressed.Count > 0;
        public bool Pressed(HubKey key) => pressed.Contains(key);
        public bool Held(HubKey key) => held.Contains(key) || pressed.Contains(key);

        public void Down(HubKey key, bool shift, bool control, bool alt)
        {
            pressed.Clear();
            pressed.Add(key);
            Shift = shift;
            Control = control;
            Alt = alt;
        }

        /// Nhả mọi phím (hết frame).
        public void Up()
        {
            pressed.Clear();
            held.Clear();
            Shift = Control = Alt = Command = false;
            PointerPressed = false;
        }

        /// Giữ <paramref name="key"/> qua các frame sau (lặp).
        public void Hold(HubKey key)
        {
            pressed.Clear();
            held.Add(key);
        }
    }

    /// Bàn phím của hub: ` / F1, Ctrl+K và `/`, Alt+1–9, thứ tự của Esc, ↑/↓ chọn dòng, Enter / Space dùng dòng, ←/→ bước số và
    /// đổi lựa chọn, P ghim, Alt+↑/↓ đổi chỗ ghim, ô nhập của hub và của game, máy chưa mở khoá. Panel thật từ prefab; phím, ô đang gõ
    /// và giờ đưa vào bằng tay.
    public class HubKeyboardTests
    {
        public enum Mood { Calm, Happy, Angry }

        private readonly List<DebugNode> registered = new();
        private readonly List<int> ranPins = new();
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;
        private FakeKeys keys;
        private HubKeyboard keyboard;
        private Component focused;
        private bool unlocked;
        private bool overWindow;
        private float now;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            registered.Clear();
            ranPins.Clear();
            now = 0f;
            DebugHubPanel.Clock = () => now;
            panel = TestPanel.Build();
            // Mọi lệnh của test ở nhóm "kb": mở sẵn để phím đi được tới các dòng (nhóm thu gọn sẵn trên trang chủ).
            OpenGroup.Open("kb");
            keys = new FakeKeys();
            focused = null;
            unlocked = true;
            overWindow = false;
            keyboard = new HubKeyboard(panel, keys)
            {
                RunPin = index =>
                {
                    ranPins.Add(index);
                    return true;
                },
                FocusedField = () => focused,
                Unlocked = () => unlocked,
                OverWindow = _ => overWindow,
            };
        }

        [TearDown]
        public void TearDown()
        {
            DebugHubPanel.Clock = () => Time.unscaledTime;
            foreach (var node in registered) DebugHub.Remove(node);
            registered.Clear();
            if (focused && !focused.transform.IsChildOf(TestPanel.RootOf(panel).transform)) Object.DestroyImmediate(focused.gameObject);
            TestPanel.Destroy(panel);
            prefs.Restore();
        }

        private T Track<T>(T node) where T : DebugNode
        {
            registered.Add(node);
            return node;
        }

        /// Một frame có <paramref name="key"/> vừa nhấn, rồi nhả.
        private void Press(HubKey key, bool shift = false, bool control = false, bool alt = false)
        {
            keys.Down(key, shift, control, alt);
            keyboard.Tick(now);
            keys.Up();
            keyboard.Tick(now);
            now += 0.02f;
        }

        /// Một frame có cú bấm chuột / chạm (ở trong window hay ngoài tuỳ <see cref="overWindow"/>), rồi nhả.
        private void Click()
        {
            keys.PointerPressed = true;
            keyboard.Tick(now);
            keys.Up();
            keyboard.Tick(now);
            now += 0.02f;
        }

        /// ↓ tới khi dòng chọn có <paramref name="name"/> (tối đa 40 lần).
        private DebugHubRow FocusOn(string name)
        {
            for (var i = 0; i < 40; i++)
            {
                if (panel.FocusedRow && TestPanel.Plain(panel.FocusedRow.label.text).Contains(name)) return panel.FocusedRow;
                Press(HubKey.Down);
            }
            Assert.Fail($"↓ không tới được dòng \"{name}\"");
            return null;
        }

        private static bool RingShown(DebugHubRow row)
        {
            var ring = row.transform.Find(DebugHubPanel.FOCUS_RING);
            return ring && ring.gameObject.activeSelf;
        }

        #region Global keys

        /// ` và F1 mở / đóng panel.
        [Test]
        public void BackquoteAndF1_TogglePanel()
        {
            Press(HubKey.Backquote);
            Assert.IsTrue(panel.IsOpen);
            Assert.AreEqual(HubTab.Commands, panel.CurrentTab);
            Press(HubKey.Backquote);
            Assert.IsFalse(panel.IsOpen);
            Press(HubKey.F1);
            Assert.IsTrue(panel.IsOpen);
            Press(HubKey.F1);
            Assert.IsFalse(panel.IsOpen);
        }

        /// Ctrl/Cmd+K và `/` mở bảng lệnh (panel đóng vẫn mở được, panel không mở theo); Ctrl+K lần nữa / Esc đóng.
        [Test]
        public void CtrlKAndSlash_OpenThePalette_EvenWithThePanelClosed()
        {
            Press(HubKey.K, control: true);
            Assert.IsTrue(panel.PaletteOpen);
            Assert.IsFalse(panel.IsOpen);
            Press(HubKey.K, control: true);
            Assert.IsFalse(panel.PaletteOpen);

            Press(HubKey.Slash);
            Assert.IsTrue(panel.PaletteOpen);
            Press(HubKey.Escape);
            Assert.IsFalse(panel.PaletteOpen);

            Press(HubKey.K);
            Assert.IsFalse(panel.PaletteOpen, "K trơn không mở");
        }

        /// Bảng lệnh mở: ↑/↓ dời dòng chọn, Tab điền tên, Enter chạy.
        [Test]
        public void PaletteKeys_MoveCompleteAndRun()
        {
            var level = 0;
            Track(DebugHub.Add<int>(null, "kb.goto", "d", v => level = v));
            Track(DebugHub.Add(null, "kb.gold", "d", () => { }));
            Press(HubKey.Slash);
            var palette = panel.PaletteBox;

            palette.Query = "go";
            Press(HubKey.Down);
            Assert.AreEqual(1, palette.Selected);
            Press(HubKey.Up);
            Assert.AreEqual(0, palette.Selected);

            palette.Query = "gt";
            Press(HubKey.Tab);
            Assert.AreEqual("goto ", palette.Query);
            palette.Query = "goto 12";
            Press(HubKey.Enter);
            Assert.AreEqual(12, level);
            Assert.IsFalse(panel.PaletteOpen);
        }

        /// Alt+1–9 chạy ghim N, panel mở hay đóng; số trơn thì không.
        [Test]
        public void AltDigit_RunsPinN()
        {
            Press(HubKey.Digit3, alt: true);
            Press(HubKey.Digit3);
            panel.ShowFromRoot(CommandsPage.Root());
            Press(HubKey.Digit1, alt: true);
            CollectionAssert.AreEqual(new[] { 2, 0 }, ranPins);
        }

        /// Esc: đóng bảng lệnh → lùi trang (menu `⋯`) → đóng panel.
        [Test]
        public void Escape_ClosesPaletteThenPage_ThenLowersTheSheet_ThenCloses()
        {
            panel.ShowFromRoot(CommandsPage.Root());
            panel.OpenMenu();
            Assert.AreEqual(2, panel.StackDepth);
            panel.OpenPalette();

            Press(HubKey.Escape);
            Assert.IsFalse(panel.PaletteOpen);
            Assert.AreEqual(2, panel.StackDepth);
            Press(HubKey.Escape);
            Assert.AreEqual(1, panel.StackDepth);
            Assert.IsTrue(panel.IsOpen);
            Press(HubKey.Escape);
            Assert.IsTrue(panel.IsOpen, "gốc tab ở Toàn màn: hạ xuống Nửa màn");
            Assert.AreEqual(DebugHubSheet.Half, HubSheet.Detent);
            Press(HubKey.Escape);
            Assert.IsFalse(panel.IsOpen);
        }

        /// Máy chưa mở khoá: không phím nào có tác dụng.
        [Test]
        public void Locked_IgnoresEveryKey()
        {
            unlocked = false;
            Press(HubKey.Backquote);
            Press(HubKey.K, control: true);
            Press(HubKey.Digit1, alt: true);
            Assert.IsFalse(panel.IsOpen);
            Assert.IsFalse(panel.PaletteOpen);
            CollectionAssert.IsEmpty(ranPins);
        }

        /// Đang gõ ở ô nhập của game: hub bỏ qua mọi phím, kể cả Esc.
        [Test]
        public void GameInputField_IgnoresEveryKey()
        {
            // Ô nhập ngoài canvas của hub (bản sao ô của bảng lệnh, đặt ở gốc scene) = ô của game.
            var game = Object.Instantiate(panel.PaletteBox.Input.gameObject);
            focused = game.GetComponent<TMP_InputField>();
            Assert.IsFalse(focused.transform.IsChildOf(TestPanel.RootOf(panel).transform));
            Press(HubKey.Backquote);
            Press(HubKey.Slash);
            Press(HubKey.Digit2, alt: true);
            Assert.IsFalse(panel.IsOpen);
            Assert.IsFalse(panel.PaletteOpen);
            CollectionAssert.IsEmpty(ranPins);

            panel.ShowFromRoot(CommandsPage.Root());
            Press(HubKey.Escape);
            Assert.IsTrue(panel.IsOpen);
        }

        #endregion

        #region Rows

        /// ↓/↑ đi giữa các dòng bấm được, viền chọn hiện trên dòng đang chọn (cả hai mật độ); Enter chạy lệnh, Space bật/tắt công tắc.
        [Test]
        public void Arrows_MoveFocus_EnterAndSpaceActivate()
        {
            var runs = 0;
            var flag = false;
            Track(DebugHub.Add(null, "kb.alpha", "d", () => runs++).Stays());
            Track(DebugHub.AddValue(null, "kb.flag", "d", () => flag, v => flag = v));
            panel.ShowFromRoot(CommandsPage.Root());
            Assert.IsNull(panel.FocusedRow, "chưa dùng phím: không có viền");

            Press(HubKey.Down);
            var first = panel.FocusedRow;
            Assert.IsNotNull(first);
            Assert.IsTrue(RingShown(first));

            var alpha = FocusOn("alpha");
            Assert.IsFalse(RingShown(first), "chỉ một viền");
            Assert.IsTrue(RingShown(alpha));
            Press(HubKey.Enter);
            Assert.AreEqual(1, runs);

            FocusOn("flag");
            Press(HubKey.Space);
            Assert.IsTrue(flag);
            Assert.IsTrue(TestPanel.Plain(panel.FocusedRow.label.text).Contains("flag"), "dựng lại vẫn giữ dòng chọn");
            Press(HubKey.Left);
            Assert.IsFalse(flag, "← tắt");

            Press(HubKey.Up);
            Assert.IsTrue(TestPanel.Plain(panel.FocusedRow.label.text).Contains("alpha"));

            panel.Density = DebugHubDensity.Compact;
            Assert.IsTrue(RingShown(panel.FocusedRow), "Gọn cũng có viền");
            panel.Density = DebugHubDensity.Comfy;
        }

        /// Giữ ↓ thì lặp sau một quãng chờ.
        [Test]
        public void HoldingDown_Repeats()
        {
            Track(DebugHub.Add(null, "kb.a", "d", () => { }));
            Track(DebugHub.Add(null, "kb.b", "d", () => { }));
            Track(DebugHub.Add(null, "kb.c", "d", () => { }));
            panel.ShowFromRoot(CommandsPage.Root());
            var rows = panel.FocusableRows();

            keys.Down(HubKey.Down, false, false, false);
            keyboard.Tick(now);
            keys.Hold(HubKey.Down);
            Assert.AreEqual(rows[0], panel.FocusedRow);
            keyboard.Tick(now + 0.1f);
            Assert.AreEqual(rows[0], panel.FocusedRow, "chưa đủ lâu");
            keyboard.Tick(now + HubKeyboard.REPEAT_DELAY + 0.01f);
            Assert.AreEqual(rows[1], panel.FocusedRow);
            keyboard.Tick(now + HubKeyboard.REPEAT_DELAY + HubKeyboard.REPEAT_INTERVAL + 0.02f);
            Assert.AreEqual(rows[2], panel.FocusedRow);
            keys.Up();
            keyboard.Tick(now + 2f);
            Assert.AreEqual(rows[2], panel.FocusedRow, "nhả thì thôi");
        }

        /// ←/→ trên row số bước một (Shift ×10); trên nút chọn đổi lựa chọn (kẹp hai đầu); Enter trên nút chọn sang lựa chọn kế;
        /// Enter trên row số vào ô số.
        [Test]
        public void LeftRight_StepNumbers_AndMoveSegments()
        {
            var coin = 10;
            var mood = Mood.Calm;
            Track(DebugHub.AddValue(null, "kb.coin", "d", () => coin, v => coin = v));
            Track(DebugHub.AddValue(null, "kb.mood", "d", () => mood, v => mood = v));
            panel.ShowFromRoot(CommandsPage.Root());

            var row = FocusOn("coin");
            Press(HubKey.Right);
            Assert.AreEqual(11, coin);
            Press(HubKey.Right, shift: true);
            Assert.AreEqual(21, coin);
            Press(HubKey.Left);
            Assert.AreEqual(20, coin);
            Press(HubKey.Enter);
            Assert.AreEqual(row.Inline.Value, panel.EnteredField, "Enter: vào ô số");

            FocusOn("mood");
            Press(HubKey.Right);
            Assert.AreEqual(Mood.Happy, mood);
            Press(HubKey.Right);
            Press(HubKey.Right);
            Assert.AreEqual(Mood.Angry, mood, "kẹp ở cuối");
            Press(HubKey.Left);
            Assert.AreEqual(Mood.Happy, mood);
            Press(HubKey.Enter);
            Assert.AreEqual(Mood.Angry, mood);
            Press(HubKey.Space);
            Assert.AreEqual(Mood.Calm, mood, "Enter / Space: lựa chọn kế, quay vòng");
        }

        /// P ghim / bỏ ghim dòng chọn; dòng chọn ở lại đúng lệnh dù mục Đã ghim vừa thêm một dòng phía trên.
        [Test]
        public void P_PinsTheFocusedRow_AndFocusStaysPut()
        {
            Track(DebugHub.Add(null, "kb.alpha", "d", () => { }));
            Track(DebugHub.Add(null, "kb.beta", "d", () => { }));
            panel.ShowFromRoot(CommandsPage.Root());

            FocusOn("beta");
            Press(HubKey.P);
            Assert.IsTrue(Pins.Contains("kb.beta", string.Empty));
            Assert.IsTrue(TestPanel.Plain(panel.FocusedRow.label.text).Contains("beta"));
            CollectionAssert.DoesNotContain(TestPanel.SectionRows(panel, "Đã ghim"), panel.FocusedRow,
                "vẫn là dòng của lệnh, không nhảy sang dòng ghim");
            Press(HubKey.P);
            Assert.IsFalse(Pins.Contains("kb.beta", string.Empty));
        }

        /// Alt+↑/↓ trên một dòng của Đã ghim đổi chỗ ghim; dòng chọn đi theo ghim. Dòng không phải ghim thì Alt+↓ chỉ đi xuống.
        [Test]
        public void AltArrows_ReorderPins()
        {
            Track(DebugHub.Add(null, "kb.a", "d", () => { }));
            Track(DebugHub.Add(null, "kb.b", "d", () => { }));
            Track(DebugHub.Add(null, "kb.c", "d", () => { }));
            Pins.Add("kb.a", string.Empty);
            Pins.Add("kb.b", string.Empty);
            Pins.Add("kb.c", string.Empty);
            panel.ShowFromRoot(CommandsPage.Root());

            Press(HubKey.Down);
            Press(HubKey.Down);
            var pinRows = TestPanel.SectionRows(panel, "Đã ghim");
            Assert.AreEqual(pinRows[0], panel.FocusedRow, "dòng 2 = ghim đầu (sau tiêu đề mục)");

            Press(HubKey.Down, alt: true);
            CollectionAssert.AreEqual(new[] { "kb.b", "kb.a", "kb.c" }, Pins.All.Select(pin => pin.Path).ToArray());
            Assert.AreEqual(TestPanel.SectionRows(panel, "Đã ghim")[1], panel.FocusedRow, "dòng chọn đi theo ghim");

            Press(HubKey.Up, alt: true);
            CollectionAssert.AreEqual(new[] { "kb.a", "kb.b", "kb.c" }, Pins.All.Select(pin => pin.Path).ToArray());
            Press(HubKey.Up, alt: true);
            CollectionAssert.AreEqual(new[] { "kb.a", "kb.b", "kb.c" }, Pins.All.Select(pin => pin.Path).ToArray(), "đầu rồi");
        }

        #endregion

        #region Hub fields

        /// Ô số của hub: ↑/↓ bước, Enter chốt chữ đã gõ, Esc rời ô về dòng. Ô đối số: ↑/↓ cộng trừ số, Enter chạy.
        [Test]
        public void HubFields_StepCommitAndLeave()
        {
            var coin = 10;
            var level = 0;
            Track(DebugHub.AddValue(null, "kb.coin", "d", () => coin, v => coin = v));
            Track(DebugHub.Add<int>(null, "kb.goto", "d", v => level = v).Stays().Defaults("5"));
            panel.ShowFromRoot(CommandsPage.Root());

            var coinRow = TestPanel.SectionRows(panel, "kb").First(row => TestPanel.Plain(row.label.text).StartsWith("coin"));
            focused = coinRow.Inline.Value;
            Press(HubKey.Up);
            Assert.AreEqual(11, coin);
            Press(HubKey.Down, shift: true);
            Assert.AreEqual(1, coin);
            Press(HubKey.Backquote);
            Assert.IsFalse(panel.PaletteOpen);
            Assert.IsTrue(panel.IsOpen, "đang gõ ở ô của hub: ` không đóng panel");

            coinRow.Inline.Value.text = "42";
            Press(HubKey.Enter);
            Assert.AreEqual(42, coin);
            Assert.AreEqual(coinRow, panel.FocusedRow, "Enter: về dòng");

            Press(HubKey.Escape);
            Assert.AreEqual(coinRow, panel.FocusedRow);
            Assert.IsTrue(panel.IsOpen, "Esc trong ô chỉ rời ô");

            var gotoRow = TestPanel.SectionRows(panel, "kb").First(row => TestPanel.Plain(row.label.text).StartsWith("goto"));
            var arg = gotoRow.Inline.Args[0];
            focused = arg;
            Assert.AreEqual("5", arg.text);
            Press(HubKey.Up);
            Assert.AreEqual("6", arg.text);
            Press(HubKey.Enter);
            Assert.AreEqual(6, level);
        }

        /// Esc trong ô số: chữ đang gõ bị huỷ, ô về giá trị đang có, không gán gì — kể cả khi TMP bắn onEndEdit lúc nhả ô sau đó.
        [Test]
        public void EscapeInANumberField_RestoresTheValue_AndAssignsNothing()
        {
            var coin = 10;
            var sets = 0;
            Track(DebugHub.AddValue(null, "kb.coin", "d", () => coin, v =>
            {
                coin = v;
                sets++;
            }));
            panel.ShowFromRoot(CommandsPage.Root());
            var coinRow = TestPanel.SectionRows(panel, "kb").First(row => TestPanel.Plain(row.label.text).StartsWith("coin"));
            var field = coinRow.Inline.Value;
            focused = field;

            field.text = "42";
            Press(HubKey.Escape);

            Assert.AreEqual(10, coin);
            Assert.AreEqual("10", field.text, "ô về giá trị đang có");
            Assert.AreEqual(coinRow, panel.FocusedRow, "Esc: về dòng");
            Assert.IsTrue(panel.IsOpen, "Esc trong ô chỉ rời ô");
            field.onEndEdit.Invoke(field.text);
            Assert.AreEqual(0, sets, "onEndEdit muộn của TMP không gán");

            // Bước bằng ↑ rồi gõ dở rồi Esc: về giá trị sau bước, không về chữ lúc vào ô.
            Press(HubKey.Up);
            Assert.AreEqual(11, coin);
            field.text = "99";
            Press(HubKey.Escape);
            Assert.AreEqual(11, coin);
            Assert.AreEqual("11", field.text);
        }

        /// Esc trong ô giá trị thường (chuỗi): về chữ đã chốt lần cuối, không gán. Chốt bằng onEndEdit vẫn như cũ.
        [Test]
        public void EscapeInAValueField_RestoresTheCommittedText_AndAssignsNothing()
        {
            var name = "bob";
            var sets = 0;
            Track(DebugHub.AddValue(null, "kb.name", "d", () => name, v =>
            {
                name = v;
                sets++;
            }));
            panel.ShowFromRoot(CommandsPage.Root());
            var nameRow = TestPanel.SectionRows(panel, "kb").First(row => TestPanel.Plain(row.label.text).StartsWith("name"));
            var field = nameRow.input;
            Assert.IsNotNull(field);
            focused = field;

            field.text = "alice";
            Press(HubKey.Escape);
            Assert.AreEqual("bob", name);
            Assert.AreEqual("bob", field.text);
            field.onEndEdit.Invoke(field.text);
            Assert.AreEqual(0, sets);

            field.text = "carol";
            field.onEndEdit.Invoke(field.text);
            Assert.AreEqual("carol", name, "chốt bằng Enter / rời ô vẫn gán");
            Assert.AreEqual(1, sets);
            // Chạy lệnh có thể dựng lại trang: lấy lại row.
            nameRow = TestPanel.SectionRows(panel, "kb").First(row => TestPanel.Plain(row.label.text).StartsWith("name"));
            field = nameRow.input;
            focused = field;

            field.text = "dave";
            Press(HubKey.Escape);
            Assert.AreEqual("carol", name);
            Assert.AreEqual("carol", field.text, "về chữ chốt lần cuối");
            Assert.AreEqual(1, sets);
        }

        #endregion

        #region Keep open

        /// Giữ mở: panel mở bằng chuột / code thì phím dòng để cho game. ↑/↓ lúc con trỏ trên window, bấm trong window, hay mở bằng
        /// phím thì bàn phím về panel; bấm ra ngoài window (vào game) hoặc đóng panel thì trả lại.
        [Test]
        public void KeepOpen_RowKeysWaitUntilTheUserEngagesThePanel()
        {
            var runs = 0;
            Track(DebugHub.Add(null, "kb.alpha", "d", () => runs++).Stays());
            HubSheet.Assume(DebugHubSheet.Half);
            panel.ShowFromRoot(CommandsPage.Root());

            Press(HubKey.Down);
            Assert.IsNull(panel.FocusedRow, "chưa làm việc với panel: ↓ là của game");
            Press(HubKey.Enter);
            Press(HubKey.Space);
            Press(HubKey.P);
            Assert.AreEqual(0, runs);
            Assert.AreEqual(0, Pins.Count);

            overWindow = true;
            Press(HubKey.Down);
            Assert.IsTrue(panel.Engaged, "↓ lúc con trỏ trên window");
            Assert.IsNotNull(panel.FocusedRow);

            overWindow = false;
            Click();
            Assert.IsFalse(panel.Engaged, "bấm vào game");
            Assert.IsNull(panel.FocusedRow, "viền chọn tắt");
            Press(HubKey.Down);
            Assert.IsNull(panel.FocusedRow);

            overWindow = true;
            Click();
            Assert.IsTrue(panel.Engaged, "bấm trong window");
            overWindow = false;
            FocusOn("alpha");
            Press(HubKey.Enter);
            Assert.AreEqual(1, runs);

            panel.Close();
            Assert.IsFalse(panel.Engaged, "đóng panel thì trả bàn phím");
            Press(HubKey.Backquote);
            Assert.IsTrue(panel.IsOpen);
            Assert.IsTrue(panel.Engaged, "mở bằng phím");
            Press(HubKey.Down);
            Assert.IsNotNull(panel.FocusedRow);
        }

        /// Không giữ mở (panel che game): phím dòng ăn ngay, không cần gì trước; bấm chuột không đổi gì.
        [Test]
        public void Modal_RowKeysWorkWithoutEngaging()
        {
            Track(DebugHub.Add(null, "kb.alpha", "d", () => { }));
            panel.ShowFromRoot(CommandsPage.Root());
            Click();
            Press(HubKey.Down);
            Assert.IsNotNull(panel.FocusedRow);
        }

        #endregion
    }
}
