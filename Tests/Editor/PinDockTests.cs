using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Dock ghim trên màn game: luật ẩn, hướng mọc theo bong bóng, thu gọn nhớ qua phiên, loại chip, xác nhận hai lần trên chip,
    /// đọc lại giá trị chỉ khi đang hiện, ghim chết / sống theo registry, chạy qua đúng luồng của trang Lệnh. Dock dựng từ panel và
    /// bong bóng của prefab thật; giờ và các luật ẩn đưa vào bằng tay (EditMode không chạy Update).
    ///
    /// P3e (uitk-mainline): viết lại từ bản uGUI — dock là lớp Dock của HubDocument (không Canvas / CanvasScaler riêng), mờ khi rảnh là
    /// opacity của gốc dock (thay CanvasGroup), đánh thức bằng sự kiện pointer gửi vào header / chip (thay component DockWake).
    public class PinDockTests
    {
        public enum Mood { Calm, Happy }

        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;
        private PrefsSnapshot density;
        private DebugHubPanel panel;
        private PinDock dock;
        private float now;
        private bool hubVisible;
        private bool dragging;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            density = new PrefsSnapshot(HubDensity.KEY);
            // Mật độ cố định: số 1–9 chỉ có ở Gọn.
            HubDensity.Set(DebugHubDensity.Comfy);
            registered.Clear();
            now = 0f;
            hubVisible = true;
            dragging = false;
            DebugHubPanel.Clock = () => now;
            panel = TestPanel.Build();
        }

        [TearDown]
        public void TearDown()
        {
            DebugHubPanel.Clock = () => Time.unscaledTime;
            dock?.Release();
            dock = null;
            foreach (var node in registered) DebugHub.Remove(node);
            registered.Clear();
            TestPanel.Destroy(panel);
            prefs.Restore();
            density.Restore();
        }

        private T Track<T>(T node) where T : DebugNode
        {
            registered.Add(node);
            return node;
        }

        private PinDock Dock()
        {
            var bubble = TestPanel.BubbleOf(panel);
            dock = PinDock.Create(panel, () => bubble, () => hubVisible, () => dragging);
            return dock;
        }

        private PinChip Chip(int index)
        {
            Assert.Less(index, dock.Chips.Count);
            return dock.Chips[index];
        }

        #region Visibility

        /// Ẩn khi: không có ghim, tắt hub.pins, hub ẩn (Visible = false, hub.hide, HidesHub), panel mở, đang kéo bong bóng.
        [Test]
        public void ShouldShow_FollowsTheOldRepeatButtonRules()
        {
            Assert.IsTrue(PinDock.ShouldShow(1, true, true, false, false));
            Assert.IsFalse(PinDock.ShouldShow(0, true, true, false, false), "không có ghim");
            Assert.IsFalse(PinDock.ShouldShow(1, false, true, false, false), "hub.pins tắt");
            Assert.IsFalse(PinDock.ShouldShow(1, true, false, false, false), "hub ẩn");
            Assert.IsFalse(PinDock.ShouldShow(1, true, true, true, false), "panel mở");
            Assert.IsFalse(PinDock.ShouldShow(1, true, true, false, true), "đang kéo bong bóng");
        }

        [Test]
        public void Dock_HidesWithTheHub_ThePanel_AndTheDrag()
        {
            Track(DebugHub.Add(null, "pindock.go", "d", () => { }));
            Pins.Add("pindock.go", string.Empty);
            Dock();

            dock.Tick(now);
            Assert.IsTrue(dock.Shown);
            Assert.IsTrue(dock.Root.Shown());

            hubVisible = false;
            dock.Tick(now);
            Assert.IsFalse(dock.Shown);
            Assert.IsFalse(dock.Root.Shown(), "ẩn hẳn: không chiếm chỗ, không nhận chạm");
            hubVisible = true;

            panel.ShowFromRoot(CommandsPage.Root());
            dock.Tick(now);
            Assert.IsFalse(dock.Shown, "panel mở thì dock ẩn");
            panel.Close();

            dragging = true;
            dock.Tick(now);
            Assert.IsFalse(dock.Shown);
            dragging = false;

            PinDock.Enabled = false;
            dock.Tick(now);
            Assert.IsFalse(dock.Shown);
            Assert.AreEqual(0, HubStore.GetInt(PinDock.ENABLED_KEY, 1), "hub.pins nhớ qua phiên");
            PinDock.Enabled = true;

            dock.Tick(now);
            Assert.IsTrue(dock.Shown);
            Pins.Remove("pindock.go", string.Empty);
            dock.Tick(now);
            Assert.IsFalse(dock.Shown, "hết ghim");
        }

        /// Dock là một lớp của HubDocument (cùng UIDocument, cùng PanelSettings — cùng thước với hub), dưới bong bóng. Gốc dock và vùng
        /// cuộn không nhận chạm: khe giữa các chip đi xuống game. Release gỡ nó khỏi cây.
        [Test]
        public void Dock_IsALayerOfTheHubDocument_AndLetsTouchesThroughItsGaps()
        {
            Track(DebugHub.Add(null, "pindock.go", "d", () => { }));
            Pins.Add("pindock.go", string.Empty);
            Dock();
            dock.Tick(now);

            var document = TestPanel.RootOf(panel).GetComponent<HubDocument>();
            Assert.AreSame(document.Layer(HubLayer.Dock), dock.Root.parent);
            Assert.AreSame(TestPanel.BubbleOf(panel).panel, dock.Root.panel, "một panel cho cả hub");
            var layers = document.Layer(HubLayer.Dock).parent.Children().ToList();
            Assert.Less(layers.IndexOf(document.Layer(HubLayer.Dock)), layers.IndexOf(document.Layer(HubLayer.Bubble)), "dưới bong bóng");
            Assert.AreEqual(PickingMode.Ignore, dock.Root.pickingMode);
            Assert.AreEqual(PickingMode.Ignore, dock.List.pickingMode);
            Assert.AreEqual(PickingMode.Ignore, dock.List.contentContainer.pickingMode);
            Assert.AreEqual(PickingMode.Position, Chip(0).Root.pickingMode);

            dock.Release();
            Assert.IsNull(dock.Root.parent);
            dock = null;
        }

        #endregion

        #region Layout

        /// Cùng mép với bong bóng; bong bóng ở nửa dưới thì mọc lên từ đỉnh nó, nửa trên thì mọc xuống từ đáy nó. Cao tối đa tới mép.
        [Test]
        public void Place_FollowsTheBubbleSideAndHalf()
        {
            var area = Rect.MinMaxRect(-500f, -1000f, 500f, 1000f);

            // Bong bóng lấn 20 ra ngoài mép phải (FloatingBubble cho lấn 18): dock vẫn trong vùng an toàn, cách mép EDGE.
            var lowerRight = PinDock.Place(area, Rect.MinMaxRect(400f, -700f, 520f, -580f));
            Assert.IsTrue(lowerRight.Up);
            Assert.IsTrue(lowerRight.Right);
            Assert.AreEqual(500f - PinDock.EDGE, lowerRight.Anchor.x, "mép ngoài không ra ngoài vùng an toàn");
            Assert.AreEqual(-580f + PinDock.GAP, lowerRight.Anchor.y);
            Assert.Less(lowerRight.MaxHeight, 1000f - (-580f + PinDock.GAP), "chừa lề trên");

            var upperLeft = PinDock.Place(area, Rect.MinMaxRect(-520f, 300f, -400f, 420f));
            Assert.IsFalse(upperLeft.Up);
            Assert.IsFalse(upperLeft.Right);
            Assert.AreEqual(-500f + PinDock.EDGE, upperLeft.Anchor.x, "mép trái cũng vậy");
            Assert.AreEqual(300f - PinDock.GAP, upperLeft.Anchor.y);
            Assert.Less(upperLeft.MaxHeight, 300f - PinDock.GAP - (-1000f), "chừa lề dưới");

            // Bong bóng nằm hẳn trong vùng: mép ngoài dock thẳng mép ngoài bong bóng.
            var inside = PinDock.Place(area, Rect.MinMaxRect(300f, -700f, 420f, -580f));
            Assert.AreEqual(420f, inside.Anchor.x);
        }

        /// Đặt trên màn thật (toạ độ panel, y xuống): bong bóng nửa dưới bên phải → đáy dock ngay trên đỉnh bong bóng, mép phải thẳng
        /// mép phải bong bóng, ghim 1 sát bong bóng; header liền bên trái bong bóng (một viên thuốc), gỡ nối khi dock ẩn.
        [Test]
        public void Layout_SitsAboveTheBubble_WithPinOneNextToIt()
        {
            Track(DebugHub.Add(null, "pindock.a", "d", () => { }));
            Track(DebugHub.Add(null, "pindock.b", "d", () => { }));
            Pins.Add("pindock.a", string.Empty);
            Pins.Add("pindock.b", string.Empty);
            var bubble = TestPanel.BubbleOf(panel);
            bubble.Show(true);
            TestPanel.Layout(bubble);
            var size = bubble.parent.layout.size;
            Dock();
            dock.Tick(now);
            TestPanel.Layout(bubble);
            // Bong bóng ở 3/4 chiều cao, sát mép phải (translate như FloatingBubble đặt). Gán sau lần dựng đầu: nối header đổi bề rộng
            // bong bóng, và FloatingBubble đặt lại bong bóng về chỗ đã lưu mỗi khi nó đổi cỡ.
            bubble.style.translate = new Translate(size.x - bubble.layout.width - 40f, size.y * 0.75f);
            TestPanel.Layout(bubble);
            dock.Tick(now + 0.01f);
            TestPanel.Layout(bubble);

            Assert.IsTrue(dock.LastPlacement.Up);
            Assert.IsTrue(dock.LastPlacement.Right);
            var top = bubble.worldBound.yMin;
            var box = dock.Root.worldBound;
            Assert.AreEqual(top - PinDock.GAP, box.yMax, 1f, "đáy dock cách đỉnh bong bóng GAP");
            Assert.AreEqual(bubble.worldBound.xMax, box.xMax, 1f, "cùng mép phải với bong bóng");
            var head = dock.Header.worldBound;
            var face = bubble.worldBound;
            Assert.AreEqual(face.xMin, head.xMax, 1f, "header liền cạnh trong (phía giữa màn) của bong bóng");
            Assert.AreEqual(face.yMin, head.yMin, 1f, "cùng đỉnh");
            Assert.AreEqual(face.height, head.height, 1f, "cao bằng bong bóng: một viên thuốc");
            Assert.IsTrue(bubble.ClassListContains("hub-entry--pin-before"), "cạnh bong bóng chạm header thành vuông");
            Assert.AreEqual(top - PinDock.GAP - 6f, Chip(0).Root.worldBound.yMax, 1f, "ghim 1 sát bong bóng (GAP + lề 6 của chip)");
            Assert.Greater(Chip(0).Root.worldBound.yMin, Chip(1).Root.worldBound.yMax - 1f, "ghim 2 trên ghim 1");

            dragging = true;
            dock.Tick(now + 0.02f);
            Assert.IsFalse(bubble.ClassListContains("hub-entry--pin-before"), "dock ẩn: bong bóng lại tròn đủ hai đầu");
        }

        /// Nút ở đầu dock: icon ghim + số ghim ở cả hai trạng thái (không chữ "ghim", không mũi tên); bấm thu gọn / mở, nhớ qua phiên.
        /// Ghim thêm một lệnh từ panel thì dock mở ra.
        [Test]
        public void Toggle_ShowsOnlyThePinCount_AndIsRemembered()
        {
            Track(DebugHub.Add(null, "pindock.a", "d", () => { }));
            Track(DebugHub.Add(null, "pindock.b", "d", () => { }));
            Pins.Add("pindock.a", string.Empty);
            Pins.Add("pindock.b", string.Empty);
            Dock();
            dock.Tick(now);
            Assert.IsTrue(dock.HeaderLabel.Shown());
            Assert.AreEqual("2", dock.HeaderLabel.text, "đang mở: icon ghim + số ghim");
            Assert.IsNull(dock.Header.Q<DebugHubIcon>("Chevron"), "không còn mũi tên");
            Assert.IsNotNull(Chip(0).Root);

            TestPanel.Click(dock.Header);

            Assert.IsTrue(PinDock.Collapsed);
            Assert.AreEqual(1, HubStore.GetInt(PinDock.COLLAPSED_KEY));
            Assert.IsTrue(dock.HeaderLabel.Shown());
            Assert.AreEqual("2", dock.HeaderLabel.text, "thu gọn: vẫn chỉ số ghim, không chữ");
            Assert.IsNull(Chip(0).Root, "thu gọn: không có chip nào");
            Assert.IsFalse(dock.List.Shown());
            PinDock.Unload();
            Assert.IsTrue(PinDock.Collapsed, "đọc lại từ PlayerPrefs");
            Assert.IsTrue(dock.Activate(0), "thu gọn vẫn chạy được ghim bằng phím");

            Track(DebugHub.Add(null, "pindock.c", "d", () => { }));
            panel.ShowFromRoot(CommandsPage.Root());
            panel.SetPinned(PinTarget.Live(DebugRegistry.All.First(e => e.Path == "pindock.c"), "c"), string.Empty, true);
            Assert.IsFalse(PinDock.Collapsed, "ghim mới: dock mở ra");
        }

        #endregion

        #region Idle fade

        private void OnePin()
        {
            Track(DebugHub.Add(null, "pindock.fade", "d", () => { }));
            Pins.Add("pindock.fade", string.Empty);
            Dock();
            dock.Tick(now);
        }

        /// Sau 3 s không ai chạm: mờ về IDLE_ALPHA trong 0,25 s. Chưa đủ 3 s thì vẫn rõ. Giờ đưa vào bằng Tick (không phụ thuộc time scale).
        [Test]
        public void Dock_FadesToIdleAlpha_AfterThreeIdleSeconds()
        {
            OnePin();
            Assert.AreEqual(1f, dock.Alpha);

            now = PinDock.IDLE_SECONDS - 0.1f;
            dock.Tick(now);
            Assert.AreEqual(1f, dock.Alpha, "chưa đủ rảnh");

            now = PinDock.IDLE_SECONDS;
            dock.Tick(now);
            Assert.Less(dock.Alpha, 1f, "bắt đầu mờ");
            Assert.Greater(dock.Alpha, PinDock.IDLE_ALPHA, "nhưng chưa tới đáy: mờ dần, không tắt phụt");

            now += PinDock.FADE_SECONDS;
            dock.Tick(now);
            Assert.AreEqual(PinDock.IDLE_ALPHA, dock.Alpha, 0.001f);
            now += 10f;
            dock.Tick(now);
            Assert.AreEqual(PinDock.IDLE_ALPHA, dock.Alpha, 0.001f, "không mờ thêm");
        }

        /// Mờ khi rảnh áp lên cột chip (chữ, icon, nền cùng nhạt), không lên nút ghim liền bong bóng (viên thuốc không lệch màu); chạm
        /// lại là rõ hẳn.
        [Test]
        public void IdleFade_AppliesToTheChipColumn_NotThePinToggle_AndWakingRestoresIt()
        {
            OnePin();

            now = PinDock.IDLE_SECONDS + PinDock.FADE_SECONDS + 1f;
            dock.Tick(now);
            dock.Tick(now + 1f);
            Assert.AreEqual(PinDock.IDLE_ALPHA, dock.Alpha, 0.001f);
            Assert.AreEqual(PinDock.IDLE_ALPHA, dock.AppliedAlpha, 0.001f);
            Assert.AreEqual(StyleKeyword.Null, dock.Root.style.opacity.keyword, "gốc dock (chứa nút ghim) không mờ");
            Assert.AreEqual(StyleKeyword.Null, dock.Header.style.opacity.keyword, "nút ghim không mờ");

            dock.Wake();
            Assert.AreEqual(1f, dock.AppliedAlpha);
        }

        /// Chữ chip là màu sáng trên nền chip tối nằm thẳng trên game: mờ khi rảnh làm nền game sáng lộ ra. Ở đúng mức mờ của dock, chữ
        /// ngọc (màu nhạt nhất trên chip) phải giữ ≥ 4,5:1 trên nền trời và ≥ 3:1 trên nền trắng (WCAG, chữ thường / chữ lớn). Tính
        /// từ đúng các hằng của dock nên đổi màu chip hay mức mờ mà làm chữ chìm là đỏ ngay.
        [Test]
        public void IdleFade_KeepsTextContrast_OnBrightGame()
        {
            var sky = new Color(0.55f, 0.80f, 0.95f);
            Assert.GreaterOrEqual(IdleContrast(sky), 4.5f, "trên nền trời");
            Assert.GreaterOrEqual(IdleContrast(Color.white), 3f, "trên nền trắng");
        }

        /// Độ tương phản của chữ ngọc trên chip đang mờ, chip nằm trên nền game <paramref name="game"/> (trộn alpha theo sRGB).
        private static float IdleContrast(Color game)
        {
            var chip = PinDock.ChipColor;
            var background = Color.Lerp(game, new Color(chip.r, chip.g, chip.b, 1f), chip.a * PinDock.IDLE_ALPHA);
            var text = Color.Lerp(background, PinDock.TextColor, PinDock.IDLE_ALPHA);
            var (light, dark) = (Luminance(text), Luminance(background));
            if (light < dark) (light, dark) = (dark, light);
            return (light + 0.05f) / (dark + 0.05f);
        }

        private static float Luminance(Color color)
        {
            static float Linear(float c) => c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * Linear(color.r) + 0.7152f * Linear(color.g) + 0.0722f * Linear(color.b);
        }

        private static void Over(VisualElement target)
        {
            using var over = PointerOverEvent.GetPooled(new Event { type = EventType.MouseMove, mousePosition = Vector2.zero });
            over.target = target;
            target.SendEvent(over);
        }

        /// Rê chuột vào / bấm xuống header hay chip: rõ ngay, đếm lại 3 s.
        [Test]
        public void PointerOnTheDock_WakesItAtOnce_AndRestartsTheTimer()
        {
            OnePin();
            now = PinDock.IDLE_SECONDS + PinDock.FADE_SECONDS;
            dock.Tick(now);
            dock.Tick(now + PinDock.FADE_SECONDS);
            Assert.AreEqual(PinDock.IDLE_ALPHA, dock.Alpha, 0.001f);

            now += 1f;
            Over(dock.Header);
            Assert.AreEqual(1f, dock.Alpha, "rê chuột vào header: rõ ngay");

            now += PinDock.IDLE_SECONDS - 0.5f;
            dock.Tick(now);
            Assert.AreEqual(1f, dock.Alpha, "timer đếm lại từ lúc chạm");

            using (var down = TestPanel.MouseEvent(EventType.MouseDown, Vector2.zero))
            {
                down.target = Chip(0).Root;
                Chip(0).Root.SendEvent(down);
            }
            using (var up = TestPanel.MouseEvent(EventType.MouseUp, Vector2.zero)) TestPanel.SendMouse(Chip(0).Root, up);
            now += PinDock.IDLE_SECONDS - 0.5f;
            dock.Tick(now);
            Assert.AreEqual(1f, dock.Alpha, "bấm xuống chip cũng đếm lại");

            now += 0.5f + PinDock.FADE_SECONDS;
            dock.Tick(now);
            dock.Tick(now + PinDock.FADE_SECONDS);
            Assert.Less(dock.Alpha, 1f, "rảnh tiếp thì lại mờ");
        }

        /// Chip đang mờ vẫn ăn ở lần bấm đầu (không cần "đánh thức" bằng một cú bấm trước), và bấm xong thì rõ lại. Mờ là opacity, không
        /// đổi pickingMode.
        [Test]
        public void ChipsWork_OnTheFirstTap_WhileTheDockIsFaded()
        {
            var ran = 0;
            Track(DebugHub.Add(null, "pindock.tap", "d", () => ran++));
            Pins.Add("pindock.tap", string.Empty);
            Dock();
            dock.Tick(now);
            now = 10f;
            dock.Tick(now);
            now += PinDock.FADE_SECONDS;
            dock.Tick(now);
            Assert.AreEqual(PinDock.IDLE_ALPHA, dock.Alpha, 0.001f);
            Assert.AreEqual(PickingMode.Position, Chip(0).Root.pickingMode, "mờ không chặn chạm");

            TestPanel.Click(Chip(0).Root);

            Assert.AreEqual(1, ran);
            Assert.AreEqual(1f, dock.Alpha);
        }

        /// Chạy ghim bằng phím (API) cũng là một lần chạm.
        [Test]
        public void RunningAPinByKey_WakesTheDock()
        {
            OnePin();
            now = 10f;
            dock.Tick(now);
            now += PinDock.FADE_SECONDS;
            dock.Tick(now);
            Assert.Less(dock.Alpha, 1f);

            Assert.IsTrue(dock.Activate(0));

            Assert.AreEqual(1f, dock.Alpha);
        }

        /// Ẩn thì không tính giờ; hiện lại là rõ, không ló ra đã mờ.
        [Test]
        public void Dock_ShowsAgainFullyOpaque_AfterBeingHiddenWhileFaded()
        {
            OnePin();
            now = 10f;
            dock.Tick(now);
            now += PinDock.FADE_SECONDS;
            dock.Tick(now);
            Assert.Less(dock.Alpha, 1f);

            hubVisible = false;
            dock.Tick(now);
            hubVisible = true;
            now += 5f;
            dock.Tick(now);

            Assert.IsTrue(dock.Shown);
            Assert.AreEqual(1f, dock.Alpha);
        }

        #endregion

        #region Density

        /// Gọn thu chip nhỏ lại ~10% (chiều cao), nền nhạt; Thoáng giữ cỡ cho ngón tay (≥ 44 px thật ở màn tham chiếu 1080).
        [Test]
        public void Compact_TightensChipsByTenPercent_ComfyKeepsTheTouchSize()
        {
            OnePin();
            TestPanel.Layout(dock.Root);
            var comfy = dock.ChipHeight;
            Assert.GreaterOrEqual(comfy, 44f * 1080f / 360f * 0.5f, "Thoáng: đủ to cho ngón tay");
            Assert.AreEqual(comfy, Chip(0).Root.resolvedStyle.height, 1f);
            Assert.Less(Chip(0).Root.resolvedStyle.backgroundColor.a, 0.9f, "nền chip nhẹ");

            HubDensity.Set(DebugHubDensity.Compact);
            dock.Tick(now);
            TestPanel.Layout(dock.Root);

            Assert.AreEqual(comfy * PinDock.COMPACT_TIGHTEN, dock.ChipHeight, 0.01f);
            Assert.AreEqual(dock.ChipHeight, Chip(0).Root.resolvedStyle.height, 1f);
        }

        #endregion

        #region Chips

        /// Lệnh = nút chạy, preset = nút có đối số, bool = công tắc, số = − giá trị +, enum = bấm đổi lựa chọn, chỉ đọc = ô đọc.
        [Test]
        public void Chips_TakeTheShapeOfTheNode()
        {
            var flag = false;
            var count = 3;
            var mood = Mood.Calm;
            Track(DebugHub.Add(null, "pindock.go", "d", () => { }).Stays());
            Track(DebugHub.Add<int>(null, "pindock.goto", "d", _ => { }).Stays());
            Track(DebugHub.AddValue(null, "pindock.flag", "d", () => flag, v => flag = v));
            Track(DebugHub.AddValue(null, "pindock.count", "d", () => count, v => count = v));
            Track(DebugHub.AddValue(null, "pindock.mood", "d", () => mood, v => mood = v));
            Track(DebugHub.AddValue(null, "pindock.level", "d", () => 12, null));
            foreach (var line in new[] { "pindock.go", "pindock.goto 25", "pindock.flag", "pindock.count", "pindock.mood", "pindock.level" })
            {
                Pins.TryParse(line, out var pin);
                Pins.Add(pin.Path, pin.Arguments);
            }
            Dock();
            dock.Tick(now);

            CollectionAssert.AreEqual(
                new[] { PinKind.Run, PinKind.Preset, PinKind.Switch, PinKind.Number, PinKind.Cycle, PinKind.Readout },
                dock.Chips.Select(chip => chip.Kind).ToArray());
            StringAssert.Contains("goto", Chip(1).Label.text);
            StringAssert.Contains("25", Chip(1).Label.text);
            Assert.IsNotNull(Chip(2).Switch);
            Assert.IsFalse(Chip(2).Switch.On);
            Assert.AreEqual("3", Chip(3).Steps.Shown);
            StringAssert.Contains("Calm", Chip(4).Value.text);
            StringAssert.Contains("12", Chip(5).Value.text);

            TestPanel.Click(Chip(2).Root);
            Assert.IsTrue(flag, "bấm công tắc");
            Assert.IsTrue(Chip(2).Switch.On, "công tắc vẽ theo giá trị mới");
            Chip(3).Steps.StepBy(2);
            Assert.AreEqual(5, count, "−/+ như row số");
            StringAssert.Contains("5", Chip(3).Value.text);
            TestPanel.Click(Chip(4).Root);
            Assert.AreEqual(Mood.Happy, mood, "bấm là lựa chọn kế tiếp");
            TestPanel.Click(Chip(4).Root);
            Assert.AreEqual(Mood.Calm, mood, "hết thì quay về đầu");
        }

        /// Giữ − / + trên chip số: bước ngay lúc nhấn, giữ thì dock đưa nhịp lặp vào (panel đóng nên không có Update nào của panel).
        [Test]
        public void NumberChip_HoldRepeats_DrivenByTheDock()
        {
            var count = 0;
            Track(DebugHub.AddValue(null, "pindock.count", "d", () => count, v => count = v));
            Pins.Add("pindock.count", string.Empty);
            Dock();
            dock.Tick(now);
            var plus = Chip(0).Steps.Plus;

            TestPanel.MouseButton(plus, EventType.MouseDown, 0);
            Assert.AreEqual(1, count, "bước ngay lúc nhấn");
            Assert.IsTrue(Chip(0).Steps.Holding);
            for (var i = 0; i < 20; i++)
            {
                now += 0.1f;
                dock.Tick(now);
            }
            Assert.Greater(count, 3, "giữ thì lặp");
            TestPanel.MouseButton(plus, EventType.MouseUp, 0);
            var held = count;
            now += 1f;
            dock.Tick(now);
            Assert.AreEqual(held, count, "nhả thì dừng");
            Assert.AreEqual(held.ToString(), Chip(0).Steps.Shown);
        }

        /// Chạy từ chip đi đúng luồng của trang Lệnh: dòng kết quả, Gần đây; chip loé lên.
        [Test]
        public void RunningAChip_UsesThePanelFlow_AndFlashes()
        {
            var coin = 0;
            Track(DebugHub.Add(null, "pindock.say", "d", () => UnityEngine.Debug.Log("pindock said")).Stays().Reports());
            Track(DebugHub.AddValue(null, "pindock.coin", "d", () => coin, v => coin = v));
            Pins.Add("pindock.say", string.Empty);
            Pins.Add("pindock.coin", "50000");
            Dock();
            dock.Tick(now);

            TestPanel.Click(Chip(0).Root);
            StringAssert.Contains("pindock said", panel.LastResult);
            Assert.IsTrue(Chip(0).Flash.Playing);

            TestPanel.Click(Chip(1).Root);
            Assert.AreEqual(50000, coin);
            Assert.AreEqual("pindock.coin 50000", Recents.All[0].Line, "preset gán ghi Gần đây như panel");
            Assert.AreEqual("pindock.say", Recents.All[1].Line);
        }

        /// `.Confirms()` trên chip: bấm lần đầu lên cò (đỏ, "Bấm lần nữa: …", 2,5 s), lần hai mới chạy — cùng lớp Arming với row.
        [Test]
        public void ConfirmChip_ArmsThenRuns_AndDisarmsAfterTwoAndAHalfSeconds()
        {
            var ran = 0;
            Track(DebugHub.Add(null, "pindock.wipe", "d", () => ran++).Confirms().Stays());
            Pins.Add("pindock.wipe", string.Empty);
            Dock();
            dock.Tick(now);
            var chip = Chip(0);

            TestPanel.Click(chip.Root);
            Assert.AreEqual(0, ran);
            Assert.AreSame(chip, dock.ArmedChip);
            StringAssert.StartsWith(Arming.PREFIX, chip.Label.text);
            Assert.IsTrue(chip.Root.ClassListContains("hub-chip--armed"), "nền đỏ");

            now = 2.6f;
            dock.Tick(now);
            Assert.IsNull(dock.ArmedChip, "hết 2,5 s thì gỡ");
            StringAssert.DoesNotStartWith(Arming.PREFIX, chip.Label.text);
            Assert.IsFalse(chip.Root.ClassListContains("hub-chip--armed"));

            TestPanel.Click(chip.Root);
            TestPanel.Click(chip.Root);
            Assert.AreEqual(1, ran);
            Assert.IsNull(dock.ArmedChip);
        }

        /// Alt+N trên ghim `.Confirms()` lúc dock ẩn (panel mở, hub ẩn): lần đầu lên cò và nói bằng dòng kết quả (không có chip nào để
        /// tô đỏ); cò vẫn hết hạn sau 2,5 s dù dock ẩn; Alt+N lần hai trong hạn mới chạy.
        [Test]
        public void ConfirmPin_ByKeyWhileHidden_ReportsTheArm_ExpiresAndRunsOnTheSecondPress()
        {
            var ran = 0;
            Track(DebugHub.Add(null, "pindock.wipe", "d", () => ran++).Confirms().Stays());
            Pins.Add("pindock.wipe", string.Empty);
            Dock();
            hubVisible = false;
            dock.Tick(now);
            Assert.IsFalse(dock.Shown);

            Assert.IsTrue(dock.Activate(0));
            Assert.AreEqual(0, ran);
            Assert.IsNotNull(dock.ArmedChip);
            StringAssert.StartsWith(Arming.PREFIX, panel.LastResult, "lên cò mà dock ẩn: nói bằng dòng kết quả");

            now = Arming.SECONDS + 0.1f;
            dock.Tick(now);
            Assert.IsNull(dock.ArmedChip, "hết hạn cả khi dock ẩn");

            dock.Activate(0);
            Assert.AreEqual(0, ran, "hết hạn rồi: lần sau là lên cò lại");
            now += 1f;
            dock.Tick(now);
            dock.Activate(0);
            Assert.AreEqual(1, ran, "lần hai trong hạn thì chạy");
            Assert.IsNull(dock.ArmedChip);
        }

        /// Chip lên cò dài ra ("Bấm lần nữa: …"): cột chip rộng theo, không cắt nhãn; gỡ cò thì co lại.
        [Test]
        public void ArmedChip_WidensTheColumn_AndShrinksBackOnDisarm()
        {
            Track(DebugHub.Add(null, "pindock.wipe", "d", () => { }).Confirms().Stays());
            Pins.Add("pindock.wipe", string.Empty);
            Dock();
            dock.Tick(now);
            var chip = Chip(0);
            TestPanel.Layout(dock.Root);
            var before = dock.ListWidth;
            Assert.Greater(before, 0f);

            TestPanel.Click(chip.Root);
            TestPanel.Layout(dock.Root);

            Assert.IsNotNull(dock.ArmedChip);
            Assert.Greater(dock.ListWidth, before, "cột rộng ra theo nhãn lên cò");
            Assert.GreaterOrEqual(dock.ListWidth + 0.5f, chip.Root.layout.width, "chip lọt trong cột");

            now = Arming.SECONDS + 0.1f;
            dock.Tick(now);
            TestPanel.Layout(dock.Root);
            Assert.IsNull(dock.ArmedChip);
            Assert.AreEqual(before, dock.ListWidth, 0.5f, "gỡ cò: cột về như cũ");
        }

        /// Giá trị trên chip đọc lại 4 lần/giây, chỉ khi dock đang hiện (và không thu gọn). Giá trị đứng yên thì không gán lại chữ.
        [Test]
        public void Values_AreReadOnlyWhileShown()
        {
            var reads = 0;
            Track(DebugHub.AddValue(null, "pindock.level", "d", () => { reads++; return 7; }, null));
            Pins.Add("pindock.level", string.Empty);
            Dock();

            hubVisible = false;
            dock.Tick(0f);
            dock.Tick(1f);
            Assert.AreEqual(0, reads, "ẩn: không đọc gì");

            hubVisible = true;
            dock.Tick(2f);
            Assert.Greater(reads, 0);
            var shown = reads;
            dock.Tick(2.1f);
            Assert.AreEqual(shown, reads, "chưa tới nhịp 0,25 s");
            dock.Tick(2.3f);
            Assert.Greater(reads, shown);

            hubVisible = false;
            dock.Tick(3f);
            shown = reads;
            dock.Tick(4f);
            dock.Tick(5f);
            Assert.AreEqual(shown, reads, "ẩn lại: thôi đọc");
        }

        /// Ghim mà lệnh chưa đăng ký: chip mờ, gạch ngang, bấm báo "chưa có trong cảnh này". Lệnh đăng ký là sáng lại, gỡ là mờ lại.
        [Test]
        public void DeadChip_LightsUpOnRegister_AndDimsOnRemove()
        {
            Pins.Add("pindock.later", string.Empty);
            Dock();
            dock.Tick(now);
            Assert.IsTrue(Chip(0).Dead);
            StringAssert.Contains("<s>", Chip(0).Label.text);
            Assert.Less(Chip(0).Opacity, 1f);
            TestPanel.Click(Chip(0).Root);
            StringAssert.Contains("chưa có trong cảnh này", panel.LastResult);

            var ran = 0;
            var node = Track(DebugHub.Add(null, "pindock.later", "d", () => ran++).Stays());
            now = 1f;
            dock.Tick(now);
            Assert.IsFalse(Chip(0).Dead, "đăng ký lại là sáng");
            Assert.AreEqual(1f, Chip(0).Opacity);
            TestPanel.Click(Chip(0).Root);
            Assert.AreEqual(1, ran);

            DebugHub.Remove(node);
            now = 2f;
            dock.Tick(now);
            Assert.IsTrue(Chip(0).Dead, "gỡ là mờ");
        }

        /// Gọn: số 1–9 trước nhãn chip (số của Alt+1–9 ở bước bàn phím).
        [Test]
        public void Compact_ChipsHaveNumberBadges()
        {
            Track(DebugHub.Add(null, "pindock.go", "d", () => { }));
            Pins.Add("pindock.go", string.Empty);
            HubDensity.Set(DebugHubDensity.Compact);
            Dock();
            dock.Tick(now);

            StringAssert.StartsWith(DebugHubPanel.PinBadge(0), Chip(0).Label.text);
        }

        #endregion
    }
}
