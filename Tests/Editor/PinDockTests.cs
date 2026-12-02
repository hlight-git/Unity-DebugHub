using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hlight.Debug.Hub.Tests
{
    /// Dock ghim trên màn game: luật ẩn, hướng mọc theo bong bóng, thu gọn nhớ qua phiên, loại chip, xác nhận hai lần trên chip,
    /// đọc lại giá trị chỉ khi đang hiện, ghim chết / sống theo registry, chạy qua đúng luồng của trang Lệnh. Dock dựng từ panel và
    /// bong bóng của prefab thật; giờ và các luật ẩn đưa vào bằng tay (EditMode không chạy Update).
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
            if (dock)
            {
                dock.Release();
                Object.DestroyImmediate(dock.gameObject);
            }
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
            var root = TestPanel.RootOf(panel);
            var bubble = root.GetComponentInChildren<FloatingBubble>(true);
            dock = PinDock.Create(panel, bubble ? (RectTransform)bubble.transform : null, root.GetComponent<CanvasScaler>(),
                () => hubVisible, () => dragging);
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

            hubVisible = false;
            dock.Tick(now);
            Assert.IsFalse(dock.Shown);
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
            Assert.AreEqual(0, PlayerPrefs.GetInt(PinDock.ENABLED_KEY, 1), "hub.pins nhớ qua phiên");
            PinDock.Enabled = true;

            dock.Tick(now);
            Assert.IsTrue(dock.Shown);
            Pins.Remove("pindock.go", string.Empty);
            dock.Tick(now);
            Assert.IsFalse(dock.Shown, "hết ghim");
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

        /// Nút ở đầu dock: đang mở = icon ghim + mũi tên (nhãn ẩn); bấm thu gọn còn "N ghim" + mũi tên đảo chiều; nhớ qua phiên. Ghim thêm
        /// một lệnh từ panel thì dock mở ra. Mũi tên chỉ về phía danh sách mở ra khi thu gọn, ngược lại khi đang mở.
        [Test]
        public void Toggle_ShowsLabelOnlyWhenCollapsed_FlipsTheChevron_AndIsRemembered()
        {
            Track(DebugHub.Add(null, "pindock.a", "d", () => { }));
            Track(DebugHub.Add(null, "pindock.b", "d", () => { }));
            Pins.Add("pindock.a", string.Empty);
            Pins.Add("pindock.b", string.Empty);
            Dock();
            dock.Tick(now);
            var opensUp = dock.LastPlacement.Up;
            var towardsList = opensUp ? DebugHubIcon.Symbol.ChevronUp : DebugHubIcon.Symbol.ChevronDown;
            var towardsBubble = opensUp ? DebugHubIcon.Symbol.ChevronDown : DebugHubIcon.Symbol.ChevronUp;
            Assert.IsFalse(dock.HeaderLabel.gameObject.activeSelf, "đang mở: chỉ icon ghim + mũi tên");
            Assert.AreEqual(towardsBubble, dock.HeaderChevron.symbol, "đang mở: mũi tên chỉ về phía thu lại");
            Assert.IsNotNull(Chip(0).Rect);

            dock.Header.onClick.Invoke();

            Assert.IsTrue(PinDock.Collapsed);
            Assert.AreEqual(1, PlayerPrefs.GetInt(PinDock.COLLAPSED_KEY));
            Assert.IsTrue(dock.HeaderLabel.gameObject.activeSelf);
            Assert.AreEqual("2 ghim", dock.HeaderLabel.text);
            Assert.AreEqual(towardsList, dock.HeaderChevron.symbol, "thu gọn: mũi tên chỉ về phía danh sách sẽ mở ra");
            Assert.IsNull(Chip(0).Rect, "thu gọn: không có chip nào");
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

        private static void Pointer(GameObject target, ExecuteEvents.EventFunction<IPointerEnterHandler> enter) =>
            ExecuteEvents.Execute(target, new PointerEventData(null), enter);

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

        /// Mờ khi rảnh áp lên cả dock (một CanvasGroup: chữ, icon, nền cùng nhạt); chạm lại là rõ hẳn.
        [Test]
        public void IdleFade_AppliesToTheWholeDock_AndWakingRestoresIt()
        {
            OnePin();

            now = PinDock.IDLE_SECONDS + PinDock.FADE_SECONDS + 1f;
            dock.Tick(now);
            dock.Tick(now + 1f);
            Assert.AreEqual(PinDock.IDLE_ALPHA, dock.Alpha, 0.001f);
            Assert.AreEqual(PinDock.IDLE_ALPHA, dock.AppliedAlpha, 0.001f);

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

        /// Độ tương phản của chữ ngọc trên chip đang mờ, chip nằm trên nền game <paramref name="game"/> (trộn alpha theo sRGB như uGUI).
        private static float IdleContrast(Color game)
        {
            var chip = PinDock.ChipColor;
            var background = Color.Lerp(game, chip.WithAlpha(1f), chip.a * PinDock.IDLE_ALPHA);
            var text = Color.Lerp(background, Palette.Accent, PinDock.IDLE_ALPHA);
            var (light, dark) = (Luminance(text), Luminance(background));
            if (light < dark) (light, dark) = (dark, light);
            return (light + 0.05f) / (dark + 0.05f);
        }

        private static float Luminance(Color color)
        {
            static float Linear(float c) => c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * Linear(color.r) + 0.7152f * Linear(color.g) + 0.0722f * Linear(color.b);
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
            Pointer(dock.Header.gameObject, ExecuteEvents.pointerEnterHandler);
            Assert.AreEqual(1f, dock.Alpha, "rê chuột vào header: rõ ngay");

            now += PinDock.IDLE_SECONDS - 0.5f;
            dock.Tick(now);
            Assert.AreEqual(1f, dock.Alpha, "timer đếm lại từ lúc chạm");

            ExecuteEvents.Execute(Chip(0).Button.gameObject, new PointerEventData(null), ExecuteEvents.pointerDownHandler);
            now += PinDock.IDLE_SECONDS - 0.5f;
            dock.Tick(now);
            Assert.AreEqual(1f, dock.Alpha, "bấm xuống chip cũng đếm lại");

            now += 0.5f + PinDock.FADE_SECONDS;
            dock.Tick(now);
            dock.Tick(now + PinDock.FADE_SECONDS);
            Assert.Less(dock.Alpha, 1f, "rảnh tiếp thì lại mờ");
        }

        /// Chip đang mờ vẫn ăn ở lần bấm đầu (không cần "đánh thức" bằng một cú bấm trước), và bấm xong thì rõ lại.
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
            var group = dock.GetComponentInChildren<CanvasGroup>(true);
            Assert.IsTrue(group.blocksRaycasts && group.interactable, "mờ không chặn chạm");

            Chip(0).Button.onClick.Invoke();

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

        /// Header và mọi chip đều có điểm bắt sự kiện con trỏ để đánh thức dock.
        [Test]
        public void HeaderAndChips_CarryTheWakeComponent()
        {
            OnePin();
            Assert.IsNotNull(dock.Header.GetComponent<DockWake>());
            Assert.IsNotNull(Chip(0).Button.GetComponent<DockWake>());
        }

        #endregion

        #region Density

        /// Gọn thu chip nhỏ lại ~10% (chiều cao, đệm), nền nhạt hơn; Thoáng giữ cỡ cho ngón tay (≥ 44 px thật ở canvas 1080).
        [Test]
        public void Compact_TightensChipsByTenPercent_ComfyKeepsTheTouchSize()
        {
            OnePin();
            var comfy = dock.ChipHeight;
            Assert.GreaterOrEqual(comfy, 44f * 1080f / 360f * 0.5f, "Thoáng: đủ to cho ngón tay");
            var comfyHeight = Chip(0).Rect.GetComponent<LayoutElement>().preferredHeight;
            Assert.AreEqual(comfy, comfyHeight, 0.01f);
            Assert.Less(Chip(0).Button.image.color.a, 0.9f, "nền chip nhẹ hơn trước (0,93)");

            HubDensity.Set(DebugHubDensity.Compact);
            dock.Tick(now);

            Assert.AreEqual(comfy * PinDock.COMPACT_TIGHTEN, dock.ChipHeight, 0.01f);
            Assert.AreEqual(dock.ChipHeight, Chip(0).Rect.GetComponent<LayoutElement>().preferredHeight, 0.01f);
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

            Chip(2).Button.onClick.Invoke();
            Assert.IsTrue(flag, "bấm công tắc");
            Assert.IsTrue(Chip(2).Switch.On, "công tắc vẽ theo giá trị mới");
            Chip(3).Steps.StepBy(2);
            Assert.AreEqual(5, count, "−/+ như row số");
            StringAssert.Contains("5", Chip(3).Value.text);
            Chip(4).Button.onClick.Invoke();
            Assert.AreEqual(Mood.Happy, mood, "bấm là lựa chọn kế tiếp");
            Chip(4).Button.onClick.Invoke();
            Assert.AreEqual(Mood.Calm, mood, "hết thì quay về đầu");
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

            Chip(0).Button.onClick.Invoke();
            StringAssert.Contains("pindock said", panel.LastResult);
            Assert.IsTrue(Chip(0).Rect.Find(FlashOverlay.NAME).gameObject.activeSelf);

            Chip(1).Button.onClick.Invoke();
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

            chip.Button.onClick.Invoke();
            Assert.AreEqual(0, ran);
            Assert.AreSame(chip, dock.ArmedChip);
            StringAssert.StartsWith(Arming.PREFIX, chip.Label.text);

            now = 2.6f;
            dock.Tick(now);
            Assert.IsNull(dock.ArmedChip, "hết 2,5 s thì gỡ");
            StringAssert.DoesNotStartWith(Arming.PREFIX, chip.Label.text);

            chip.Button.onClick.Invoke();
            chip.Button.onClick.Invoke();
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
            var before = dock.ListWidth;

            chip.Button.onClick.Invoke();

            Assert.IsNotNull(dock.ArmedChip);
            Assert.Greater(dock.ListWidth, before, "cột rộng ra theo nhãn lên cò");
            Assert.GreaterOrEqual(dock.ListWidth + 0.5f, LayoutUtility.GetPreferredWidth(chip.Rect), "chip lọt trong cột");

            now = Arming.SECONDS + 0.1f;
            dock.Tick(now);
            Assert.IsNull(dock.ArmedChip);
            Assert.AreEqual(before, dock.ListWidth, 0.5f, "gỡ cò: cột về như cũ");
        }

        /// Dock dựng khi chưa có CanvasScaler của hub (Alt+N trước khi hub hiện lần nào) tự tìm scaler của canvas chứa panel và chép
        /// thước của nó, không kẹt ở thước mặc định.
        [Test]
        public void Dock_BuiltWithoutTheHubScaler_FindsItAndCopiesItsScale()
        {
            Track(DebugHub.Add(null, "pindock.go", "d", () => { }));
            Pins.Add("pindock.go", string.Empty);
            var hubScaler = TestPanel.RootOf(panel).GetComponent<CanvasScaler>();
            Assume.That(hubScaler, Is.Not.Null);
            hubScaler.referenceResolution = new Vector2(1500f, 2700f);

            dock = PinDock.Create(panel, null, null, () => hubVisible, () => dragging);
            dock.Tick(now);

            Assert.AreSame(hubScaler, dock.HubScaler);
            Assert.AreEqual(new Vector2(1500f, 2700f), dock.GetComponent<CanvasScaler>().referenceResolution);
        }

        /// Giá trị trên chip đọc lại 4 lần/giây, chỉ khi dock đang hiện (và không thu gọn).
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
            Assert.Less(Chip(0).Group.alpha, 1f);
            Chip(0).Button.onClick.Invoke();
            StringAssert.Contains("chưa có trong cảnh này", panel.LastResult);

            var ran = 0;
            var node = Track(DebugHub.Add(null, "pindock.later", "d", () => ran++).Stays());
            now = 1f;
            dock.Tick(now);
            Assert.IsFalse(Chip(0).Dead, "đăng ký lại là sáng");
            Assert.AreEqual(1f, Chip(0).Group.alpha);
            Chip(0).Button.onClick.Invoke();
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
