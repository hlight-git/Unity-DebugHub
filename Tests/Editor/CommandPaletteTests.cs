using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Bảng lệnh dựng từ panel thật (prefab): Enter / Shift+Enter / Tab trên từng loại dòng, xác nhận hai lần, lệnh của hub, ô trống,
    /// mở khi panel đóng. Gọi thẳng Submit / Complete / Move như HubKeyboard gọi; giờ đưa vào bằng tay.
    ///
    /// P3f (uitk-mainline): port từ bản uGUI — tiêu đề nhóm đọc qua CommandPalette.GroupHeaders (element), thêm phím trong ô gõ
    /// (KeyDownEvent gửi vào TextField), chạm dòng = Enter, chạm nền = đóng.
    public class CommandPaletteTests
    {
        public enum Mood { Calm, Happy, Angry }

        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;
        private PrefsSnapshot density;
        private DebugHubPanel panel;
        private CommandPalette palette;
        private string clipboard;
        private float now;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            density = new PrefsSnapshot(HubDensity.KEY).Clear();
            registered.Clear();
            now = 0f;
            DebugHubPanel.Clock = () => now;
            clipboard = GUIUtility.systemCopyBuffer;
            panel = TestPanel.Build();
            palette = panel.PaletteBox;
        }

        [TearDown]
        public void TearDown()
        {
            DebugHubPanel.Clock = () => Time.unscaledTime;
            GUIUtility.systemCopyBuffer = clipboard;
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

        /// Gõ <paramref name="query"/>, chọn dòng của <paramref name="path"/>.
        private PaletteItem Type(string query, string path)
        {
            palette.Query = query;
            var index = palette.Items.ToList().FindIndex(item => item.Entry != null && item.Entry.Path == path);
            Assert.GreaterOrEqual(index, 0, $"\"{query}\" không ra {path}");
            palette.Move(index - palette.Selected);
            Assert.AreEqual(index, palette.Selected);
            return palette.Items[index];
        }

        #region Open

        /// Ô trống: tiêu đề nhóm Gần đây rồi Đã ghim; mở được khi panel đóng, panel vẫn đóng.
        [Test]
        public void Open_WithPanelClosed_ShowsRecentsThenPins()
        {
            Track(DebugHub.Add<int>(null, "pal.goto", "d", _ => { }));
            Track(DebugHub.Add(null, "pal.reset", "d", () => { }));
            Recents.Record("pal.goto", "7", false);
            Pins.Add("pal.reset", string.Empty);

            panel.OpenPalette();

            Assert.IsTrue(palette.IsOpen);
            Assert.IsFalse(panel.IsOpen, "bảng lệnh không mở panel");
            Assert.AreEqual(2, palette.Items.Count);
            Assert.AreEqual(PaletteSearch.RECENT_GROUP, palette.Items[0].Group);
            Assert.AreEqual(PaletteSearch.PINS_GROUP, palette.Items[1].Group);
            StringAssert.Contains("7", TestPanel.Plain(palette.LabelOf(0)));
            StringAssert.Contains("đã ghim", palette.LabelOf(1));
            CollectionAssert.AreEqual(new[] { PaletteSearch.RECENT_GROUP, PaletteSearch.PINS_GROUP }, palette.GroupHeaders());
        }

        /// Gợi ý phím ở chân bảng chỉ ở mật độ Gọn.
        [Test]
        public void Footer_OnlyInCompact()
        {
            panel.Density = DebugHubDensity.Compact;
            panel.OpenPalette();
            Assert.IsTrue(palette.FooterShown);
            palette.Close();
            panel.Density = DebugHubDensity.Comfy;
            panel.OpenPalette();
            Assert.IsFalse(palette.FooterShown);
        }

        /// Chữ khớp tô accent; tên là dữ liệu nên vẫn trong noparse.
        [Test]
        public void Highlight_MarksMatches_AndEscapesNames()
        {
            var text = CommandPalette.Highlight("<b>go", new[] { 3, 4 });
            StringAssert.Contains("<noparse><b></noparse>", text);
            StringAssert.Contains("<b><noparse>go</noparse></b>", text);
        }

        #endregion

        #region Enter

        /// Lệnh không tham số: Enter chạy, đóng bảng, vào Gần đây.
        [Test]
        public void Enter_RunsAnAction_AndRecordsIt()
        {
            var runs = 0;
            Track(DebugHub.Add(null, "pal.reset", "d", () => runs++));
            panel.OpenPalette();
            Type("reset", "pal.reset");

            palette.Submit(false);

            Assert.AreEqual(1, runs);
            Assert.IsFalse(palette.IsOpen);
            Assert.AreEqual("pal.reset", Recents.All[0].Path);
        }

        /// Lệnh có tham số + đối số đã gõ: chạy và nhớ đối số (LastArgs) cho row lần sau. Chưa gõ đối số: điền tên rồi chờ.
        [Test]
        public void Enter_ActionWithParameters_RunsWithTypedArgs_OrFillsTheName()
        {
            var level = 0;
            var node = Track(DebugHub.Add<int>(null, "pal.goto", "d", v => level = v));
            panel.OpenPalette();

            Type("goto", "pal.goto");
            palette.Submit(false);
            Assert.AreEqual(0, level, "chưa có đối số: không chạy");
            Assert.IsTrue(palette.IsOpen);
            Assert.AreEqual("goto ", palette.Query);
            Assert.AreEqual(node, palette.SelectedItem.Entry.Node);

            Type("goto 30", "pal.goto");
            palette.Submit(false);
            Assert.AreEqual(30, level);
            Assert.IsFalse(palette.IsOpen);
            Assert.IsTrue(LastArgs.TryGet(node, out var last));
            CollectionAssert.AreEqual(new[] { "30" }, last);
            Assert.AreEqual("pal.goto 30", Recents.All[0].Line);
        }

        /// Giá trị: có đối số thì gán; bool không đối số thì bật/tắt; số không đối số thì điền tên; chỉ đọc thì copy.
        [Test]
        public void Enter_OnValues_AssignsTogglesFillsOrCopies()
        {
            var coin = 10;
            var fps = false;
            var mood = Mood.Calm;
            Track(DebugHub.AddValue(null, "pal.coin", "d", () => coin, v => coin = v));
            Track(DebugHub.AddValue(null, "pal.fps", "d", () => fps, v => fps = v));
            Track(DebugHub.AddValue(null, "pal.mood", "d", () => mood, v => mood = v));
            Track(DebugHub.AddValue<int>(null, "pal.level", "d", () => 12, null));
            panel.OpenPalette();

            Type("coin 50000", "pal.coin");
            palette.Submit(false);
            Assert.AreEqual(50000, coin);
            Assert.IsFalse(palette.IsOpen);

            panel.OpenPalette();
            Type("fps", "pal.fps");
            palette.Submit(false);
            Assert.IsTrue(fps, "bool: bật/tắt");

            panel.OpenPalette();
            Type("mood ang", "pal.mood");
            palette.Submit(false);
            Assert.AreEqual(Mood.Angry, mood, "enum theo tiền tố");

            panel.OpenPalette();
            Type("coin", "pal.coin");
            palette.Submit(false);
            Assert.IsTrue(palette.IsOpen, "số chưa có đối số: điền tên");
            Assert.AreEqual("coin ", palette.Query);

            Type("level", "pal.level");
            palette.Submit(false);
            Assert.AreEqual("12", GUIUtility.systemCopyBuffer, "chỉ đọc: copy");
            Assert.IsFalse(palette.IsOpen);
        }

        /// `.Confirms()`: Enter lần đầu lên cò (dòng đỏ, "Enter lần nữa:"), lần hai chạy; gõ tiếp thì gỡ; hết hạn thì gỡ.
        [Test]
        public void Enter_OnConfirmingCommand_ArmsThenRuns()
        {
            var runs = 0;
            Track(DebugHub.Add(null, "pal.wipe", "d", () => runs++).Confirms());
            panel.OpenPalette();
            Type("wipe", "pal.wipe");

            palette.Submit(false);
            Assert.AreEqual(0, runs);
            Assert.IsNotNull(palette.ArmedEntry);
            StringAssert.Contains(CommandPalette.ARMED_PREFIX, palette.LabelOf(palette.Selected));

            palette.Query = "wip";
            Assert.IsNull(palette.ArmedEntry, "gõ tiếp: gỡ lên cò");

            Type("wipe", "pal.wipe");
            palette.Submit(false);
            now += Arming.SECONDS + 0.1f;
            palette.Tick(now);
            Assert.IsNull(palette.ArmedEntry, "hết hạn");

            palette.Submit(false);
            palette.Submit(false);
            Assert.AreEqual(1, runs);
            Assert.IsFalse(palette.IsOpen);
        }

        /// Lệnh `.HidesHub()` / ClosePanel chạy từ bảng lệnh đi đúng luồng của row: panel đang mở thì đóng.
        [Test]
        public void Enter_FollowsTheRowFlow_ClosingThePanel()
        {
            Track(DebugHub.Add(null, "pal.close", "d", () => { }));
            var kept = 0;
            Track(DebugHub.Add(null, "pal.keep", "d", () => kept++).Stays());
            panel.ShowFromRoot(CommandsPage.Root());

            panel.OpenPalette();
            Type("keep", "pal.keep");
            palette.Submit(false);
            Assert.AreEqual(1, kept);
            Assert.IsTrue(panel.IsOpen, ".Stays(): panel vẫn mở");

            panel.OpenPalette();
            Type("close", "pal.close");
            palette.Submit(false);
            Assert.IsFalse(panel.IsOpen, "mặc định đóng panel như bấm row");
        }

        #endregion

        #region Shift+Enter, Tab, arrows

        /// Shift+Enter: ghim / bỏ ghim đúng dòng (có đối số → preset; giá trị không đối số → ghim sống; lệnh có tham số chưa gõ →
        /// đối số lần trước / .Defaults()). Bảng vẫn mở, dòng hiện "đã ghim".
        [Test]
        public void ShiftEnter_PinsAndUnpinsTheLine()
        {
            Track(DebugHub.Add<int>(null, "pal.goto", "d", _ => { }).Defaults("7"));
            var fps = false;
            Track(DebugHub.AddValue(null, "pal.fps", "d", () => fps, v => fps = v));
            panel.OpenPalette();

            Type("goto 30", "pal.goto");
            palette.Submit(true);
            Assert.IsTrue(Pins.Contains("pal.goto", "30"));
            Assert.IsTrue(palette.IsOpen);
            StringAssert.Contains("đã ghim", palette.LabelOf(palette.Selected));

            palette.Submit(true);
            Assert.IsFalse(Pins.Contains("pal.goto", "30"), "lần hai bỏ ghim");

            Type("goto", "pal.goto");
            palette.Submit(true);
            Assert.IsTrue(Pins.Contains("pal.goto", "7"), "chưa gõ: đối số mặc định");

            Type("fps", "pal.fps");
            palette.Submit(true);
            Assert.IsTrue(Pins.Contains("pal.fps", string.Empty), "giá trị: ghim sống");
            Assert.IsFalse(fps, "ghim không chạy");

            Type("fps on", "pal.fps");
            palette.Submit(true);
            Assert.IsTrue(Pins.Contains("pal.fps", "true"), "giá trị có đối số: preset gán");
        }

        /// Tab điền tên + dấu cách; ↑/↓ dời dòng chọn, kẹp hai đầu.
        [Test]
        public void Tab_CompletesTheName_AndArrowsMoveTheSelection()
        {
            Track(DebugHub.Add<int>(null, "pal.goto", "d", _ => { }));
            Track(DebugHub.Add(null, "pal.gold", "d", () => { }));
            panel.OpenPalette();

            Type("gt", "pal.goto");
            palette.Complete();
            Assert.AreEqual("goto ", palette.Query);

            palette.Query = "go";
            Assert.GreaterOrEqual(palette.Items.Count, 2);
            palette.Move(-1);
            Assert.AreEqual(0, palette.Selected);
            palette.Move(1);
            Assert.AreEqual(1, palette.Selected);
            palette.Move(50);
            Assert.AreEqual(palette.Items.Count - 1, palette.Selected);
        }

        #endregion

        #region Hub commands

        /// Lệnh của hub nằm trong bảng: mở Log / Công cụ, mật độ, chế độ dòng kết quả, copy bộ ghim, Trợ giúp.
        [Test]
        public void HubCommands_ArePresent_AndRun()
        {
            var names = palette.HubCommands.Select(command => command.Name).ToList();
            CollectionAssert.IsSubsetOf(new[]
            {
                "Mở Log", "Mở Công cụ dev", "Mật độ Gọn (chuột)", "Mật độ Thoáng (chạm)", "Dòng kết quả: chỉ lỗi",
                "Dòng kết quả: tất cả", "Nửa màn", "Toàn màn", "Đổi phía ngăn kéo", "Copy bộ ghim", "Dán bộ ghim", "Trợ giúp",
            }, names);

            panel.OpenPalette();
            palette.Query = "mo log";
            Assert.AreEqual("Mở Log", palette.SelectedItem.Hub?.Name);
            palette.Submit(false);
            Assert.IsTrue(panel.IsOpen);
            Assert.AreEqual(HubTab.Log, panel.CurrentTab);

            panel.OpenPalette();
            palette.Query = "mat do thoang";
            palette.Submit(false);
            Assert.AreEqual(DebugHubDensity.Comfy, DebugHub.Density);
            panel.OpenPalette();
            palette.Query = "mat do gon";
            palette.Submit(false);
            Assert.AreEqual(DebugHubDensity.Compact, DebugHub.Density);

            panel.OpenPalette();
            palette.Query = "ket qua tat ca";
            palette.Submit(false);
            Assert.IsTrue(ResultLine.All);

            Pins.Add("pal.a", string.Empty);
            Pins.Add("pal.b", "5");
            panel.OpenPalette();
            palette.Query = "copy ghim";
            palette.Submit(false);
            Assert.AreEqual("pal.a\npal.b 5", GUIUtility.systemCopyBuffer);
        }

        /// "Mở Công cụ dev" / "Mở Log" về gốc tab trước: gọi nhiều lần không chất chồng trang (mỗi tab giữ chồng riêng).
        [Test]
        public void OpenToolsAndLog_StartFromTheTabRoot()
        {
            for (var i = 0; i < 3; i++)
            {
                panel.OpenPalette();
                palette.Query = "mo cong cu dev";
                Assert.AreEqual("Mở Công cụ dev", palette.SelectedItem.Hub?.Name);
                palette.Submit(false);
            }
            Assert.IsTrue(panel.LogJumpShown, "trang sâu trong chồng của tab Lệnh");
            Assert.AreEqual(2, panel.StackDepth, "gốc Lệnh + Công cụ dev, không thêm tầng mỗi lần gọi");

            panel.OpenPalette();
            palette.Query = "mo log";
            palette.Submit(false);
            Assert.AreEqual(HubTab.Log, panel.CurrentTab);
            Assert.AreEqual(1, panel.StackDepth, "danh sách log, không phải trang đã cất");
        }

        #endregion

        #region Keys in the field, taps

        private void Key(KeyCode code, EventModifiers modifiers = EventModifiers.None)
        {
            using var down = KeyDownEvent.GetPooled(default(char), code, modifiers);
            down.target = palette.Input;
            palette.Input.SendEvent(down);
        }

        /// Phím trong ô gõ (đang có focus): ↓ / ↑ dời dòng, Tab điền tên, Enter chạy, Shift+Enter ghim, Esc đóng. Phím không lọt vào ô.
        [Test]
        public void KeysInTheField_DriveThePalette()
        {
            var level = 0;
            Track(DebugHub.Add<int>(null, "pal.goto", "d", v => level = v));
            Track(DebugHub.Add(null, "pal.gold", "d", () => { }));
            panel.OpenPalette();

            palette.Query = "go";
            Assume.That(palette.Items.Count >= 2);
            Key(KeyCode.DownArrow);
            Assert.AreEqual(1, palette.Selected);
            Key(KeyCode.UpArrow);
            Assert.AreEqual(0, palette.Selected);

            Type("gt", "pal.goto");
            Key(KeyCode.Tab);
            Assert.AreEqual("goto ", palette.Query, "Tab điền tên, không chèn ký tự tab");

            palette.Query = "goto 30";
            Type("goto 30", "pal.goto");
            Key(KeyCode.Return, EventModifiers.Shift);
            Assert.IsTrue(Pins.Contains("pal.goto", "30"), "Shift+Enter ghim");
            Assert.IsTrue(palette.IsOpen);

            Key(KeyCode.Return);
            Assert.AreEqual(30, level, "Enter chạy");
            Assert.IsFalse(palette.IsOpen);

            panel.OpenPalette();
            Key(KeyCode.Escape);
            Assert.IsFalse(palette.IsOpen, "Esc đóng");
        }

        /// Chạm vào một dòng = Enter trên dòng đó; chạm ra nền ngoài hộp = đóng. Dòng, nền không lấy focus của ô gõ.
        [Test]
        public void TapOnARow_RunsIt_TapOnTheBackdrop_Closes()
        {
            var runs = 0;
            Track(DebugHub.Add(null, "pal.reset", "d", () => runs++));
            panel.OpenPalette();
            var index = Type("reset", "pal.reset");

            TestPanel.Click(palette.RowButton(palette.Selected));
            Assert.AreEqual(1, runs);
            Assert.IsFalse(palette.IsOpen);
            Assert.IsFalse(palette.RowButton(0).focusable, "dòng không lấy focus khỏi ô gõ");

            panel.OpenPalette();
            var backdrop = palette.Root.Q("Backdrop");
            using (var down = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, button = 0 }))
            {
                down.target = backdrop;
                backdrop.SendEvent(down);
            }
            Assert.IsFalse(palette.IsOpen, "chạm ra ngoài hộp là đóng");
            Assert.IsNotNull(index);
        }

        /// Rebuild không dựng lại dòng: gõ thêm chữ dùng lại element của dòng cũ (pool).
        [Test]
        public void Typing_ReusesTheRowElements()
        {
            Track(DebugHub.Add(null, "pal.alpha", "d", () => { }));
            Track(DebugHub.Add(null, "pal.alps", "d", () => { }));
            panel.OpenPalette();
            palette.Query = "al";
            var first = palette.RowButton(0);
            palette.Query = "alp";
            Assert.AreSame(first, palette.RowButton(0));
        }

        #endregion
    }
}