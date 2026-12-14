using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Một chip trên dock: một ghim, đã tra (Entry) hoặc chết (Entry null). Dữ liệu + element; PinDock dựng và điều khiển.
    internal sealed class PinChip
    {
        internal Pins.Pin Pin;
        internal int Index;
        internal string Name;
        internal DebugRegistry.Entry Entry;
        internal PinKind Kind;

        /// Nút của chip; null khi dock thu gọn (chip chỉ còn dữ liệu, Alt+N vẫn chạy được).
        internal Button Root;
        internal Label Label;

        /// Giá trị bên phải nhãn (số, lựa chọn, chỉ đọc); null với nút chạy và công tắc.
        internal Label Value;

        /// Công tắc (rãnh + núm, chỉ vẽ: bấm cả chip là gạt).
        internal ChipSwitch Switch;

        /// Chip số: −/+ giữ để lặp (cùng logic với row số).
        internal InlineControls Steps;

        internal FlashOverlay Flash;
        internal bool Armed;

        internal bool Dead => Entry == null;

        internal bool IsValue => Entry?.Node is ValueNode;

        /// Ghim một widget (`DebugHub.AddWidget`): instance để đọc bản gọn mỗi nhịp (không Create, không element của widget). Tạo lúc
        /// dựng chip, Release lúc dựng lại / gỡ dock.
        internal DebugWidget Widget;

        /// Chữ cuối cùng vừa hiện ở ô giá trị (so để khỏi gán chữ khi không đổi — nhịp 4 Hz không cấp phát khi giá trị đứng yên).
        internal string Shown;

        /// Độ rõ riêng của chip (ghim chết mờ); 1 khi không đặt.
        internal float Opacity =>
            Root == null || Root.style.opacity.keyword != StyleKeyword.Undefined ? 1f : Root.style.opacity.value;
    }

    /// Công tắc trên chip: rãnh + núm vẽ bằng USS (dock-switch / dock-switch--on). Không nhận chạm: bấm cả chip là gạt.
    internal sealed class ChipSwitch : VisualElement
    {
        private bool on;

        internal ChipSwitch()
        {
            name = "Switch";
            pickingMode = PickingMode.Ignore;
            AddToClassList("dock-switch");
            Add(new VisualElement { name = "Knob", pickingMode = PickingMode.Ignore });
            this[0].AddToClassList("dock-switch__knob");
        }

        internal bool On
        {
            get => on;
            set
            {
                on = value;
                EnableInClassList("dock-switch--on", value);
            }
        }
    }

    /// Dock ghim trên màn game: cột chip cạnh bong bóng, cùng mép với bong bóng; bong bóng ở nửa dưới thì mọc lên, nửa trên thì
    /// mọc xuống. Cao tối đa tới mép vùng an toàn, quá thì cuộn. Ghim số 1 luôn nằm sát bong bóng. Nút bật/tắt (icon ghim + số ghim, không
    /// chữ, không mũi tên) không nằm trong cột mà gắn liền cạnh trong của bong bóng (phía giữa màn), cao bằng bong bóng: hai cái thành
    /// một viên thuốc, vạch mảnh ngăn hai chỗ bấm — bấm để thu gọn / mở (nhớ qua phiên).
    ///
    /// **Mờ khi rảnh**: <see cref="IDLE_SECONDS"/> giây không ai chạm (rê chuột / chạm vào header hay chip, bấm chip, chạy ghim bằng
    /// phím, chip đang lên cò) thì cột chip mờ còn <see cref="IDLE_ALPHA"/> (opacity của cột — chữ, icon, nền cùng nhạt). Nút ghim
    /// không mờ theo: nó liền với bong bóng thành một viên thuốc, mờ riêng nửa đó thì viên thuốc lệch màu;
    /// chạm lại là rõ ngay. Mờ không chặn chạm. Dùng giờ thật (time scale 0 vẫn mờ), và chỉ tính khi đang hiện.
    ///
    /// Bản UI Toolkit: một lớp riêng (<see cref="HubLayer.Dock"/>) trong cùng UIDocument của hub — không UIDocument / PanelSettings thứ
    /// hai; thước (mật độ, sàn chữ, A−/A+) có sẵn trong PanelSettings của hub nên dock không tự nhân. Gốc dock, vùng cuộn không nhận chạm:
    /// chạm vào khe giữa các chip đi thẳng xuống game. Dựng bằng code lúc hub đã mở khoá **và** có ít nhất một ghim (DebugHub), nên máy
    /// người chơi không có element nào.
    ///
    /// Ẩn khi panel mở, khi đang kéo bong bóng, khi hub ẩn (`DebugHub.Visible = false`, `hub.hide`, lệnh `.HidesHub()`), khi tắt
    /// `hub.pins`. Đang hiện thì đọc lại giá trị trên chip 4 lần/giây (chỉ gán chữ khi đổi); ẩn thì không đọc gì.
    internal sealed class PinDock
    {
        internal const string ENABLED_KEY = "DebugHub.PinDock";
        internal const string COLLAPSED_KEY = "DebugHub.PinDockCollapsed";

        internal const float REFRESH_SECONDS = 0.25f;

        /// Đơn vị panel (canvas 1080 cũ), như mọi hằng layout của hub; Gọn nhỏ theo PanelSettings.
        internal const float GAP = 16f;
        /// Lề dọc tới mép vùng an toàn (chiều cao tối đa của cột chip).
        private const float MARGIN = 24f;

        /// Mép ngoài của dock cách mép vùng an toàn chừng này, dù bong bóng có lấn ra ngoài mép (FloatingBubble cho lấn 18).
        internal const float EDGE = 8f;
        private const float CHIP_HEIGHT = 112f;
        private const float DEAD_ALPHA = 0.42f;

        /// Không ai chạm dock chừng này giây (giờ thật) thì nó mờ đi còn <see cref="IDLE_ALPHA"/> trong <see cref="FADE_SECONDS"/>.
        internal const float IDLE_SECONDS = 3f;
        internal const float FADE_SECONDS = 0.25f;

        /// Mờ khi rảnh chỉ được tới mức chữ còn đọc được trên nền game: chữ chip là màu sáng (ngọc, trắng) trên nền chip tối, nền
        /// chip nhạt đi thì nền game sáng lộ ra và độ tương phản tụt. Chọn để chữ ngọc giữ ≥ 4,5:1 trên nền trời và ≥ 3:1 trên nền trắng
        /// (PinDockTests.IdleFade_KeepsTextContrast_OnBrightGame tính lại từ đúng các hằng này).
        internal const float IDLE_ALPHA = 0.9f;

        /// Gọn (chuột, trỏ chính xác) thu chip nhỏ lại chừng này: chiều cao, đệm hai bên, nút −/+, header (USS `hub-dock--compact`).
        /// Thoáng giữ nguyên để ngón tay vẫn bấm trúng (≥ 44 px thật).
        internal const float COMPACT_TIGHTEN = 0.9f;

        /// Nền chip và chữ ngọc — đúng `--hub-dock-chip` / `--hub-accent` của Tokens.uss (test tương phản tính từ đây).
        internal static readonly Color ChipColor = new(19f / 255f, 26f / 255f, 38f / 255f, 0.80f);
        internal static readonly Color TextColor = new(127f / 255f, 216f / 255f, 203f / 255f, 1f);

        /// Bản trong RAM của kho này, giữ ở HubState (thay cả bộ là đọc lại HubStore).
        internal sealed class State
        {
            internal bool? savedEnabled;
            internal bool? savedCollapsed;
        }

        private static State S => HubState.Current.Saved.dock;

        /// `hub.pins`: dock có hiện hay không (mặc định có). Lưu `DebugHub.PinDock` trong HubStore, đọc lần đầu có người hỏi.
        internal static bool Enabled
        {
            get => S.savedEnabled ??= HubStore.GetInt(ENABLED_KEY, 1) == 1;
            set
            {
                S.savedEnabled = value;
                HubStore.SetInt(ENABLED_KEY, value ? 1 : 0);
                HubPrefs.Save();
            }
        }

        /// Dock thu gọn còn nút icon ghim + số ghim. Lưu `DebugHub.PinDockCollapsed`. Ghim thêm một lệnh thì mở ra.
        internal static bool Collapsed
        {
            get => S.savedCollapsed ??= HubStore.GetInt(COLLAPSED_KEY, 0) == 1;
            set
            {
                if (Collapsed == value) return;
                S.savedCollapsed = value;
                HubStore.SetInt(COLLAPSED_KEY, value ? 1 : 0);
                HubPrefs.Save();
            }
        }

        /// Quên bản đã đọc của hai cờ trên. Cho test.
        internal static void Unload()
        {
            S.savedEnabled = null;
            S.savedCollapsed = null;
        }

        /// Dock có hiện không. Tách riêng để test đủ các luật ẩn mà không cần dựng gì.
        internal static bool ShouldShow(int pins, bool dockEnabled, bool hubVisible, bool panelOpen, bool bubbleDragging) =>
            pins > 0 && dockEnabled && hubVisible && !panelOpen && !bubbleDragging;

        internal readonly struct Placement
        {
            /// Mọc lên (bong bóng ở nửa dưới) hay xuống.
            public readonly bool Up;

            /// Bám mép phải (bong bóng ở nửa phải) hay trái.
            public readonly bool Right;

            /// Góc của dock sát bong bóng, hệ gốc dưới-trái của lớp dock, y hướng lên (như bản uGUI).
            public readonly Vector2 Anchor;

            /// Chiều cao còn lại tới mép vùng an toàn theo hướng mọc.
            public readonly float MaxHeight;

            public Placement(bool up, bool right, Vector2 anchor, float maxHeight)
            {
                Up = up;
                Right = right;
                Anchor = anchor;
                MaxHeight = maxHeight;
            }
        }

        /// Chỗ của dock theo bong bóng, trong vùng an toàn <paramref name="area"/> (cùng hệ toạ độ y hướng lên, chưa trừ lề). Cùng mép với
        /// bong bóng, mép ngoài thẳng mép ngoài bong bóng nhưng **luôn** trong vùng an toàn cách mép <see cref="EDGE"/> (bong bóng được lấn
        /// ra ngoài mép, chip thì không được cắt); nửa dưới thì mọc lên từ đỉnh bong bóng, nửa trên thì mọc xuống từ đáy. Cao tối đa tới mép
        /// trên / dưới trừ <see cref="MARGIN"/>.
        internal static Placement Place(Rect area, Rect bubble)
        {
            var right = bubble.center.x >= area.center.x;
            var up = bubble.center.y < area.center.y;
            var x = right ? Mathf.Min(bubble.xMax, area.xMax - EDGE) : Mathf.Max(bubble.xMin, area.xMin + EDGE);
            var y = up ? bubble.yMax + GAP : bubble.yMin - GAP;
            var max = up ? area.yMax - MARGIN - y : y - (area.yMin + MARGIN);
            return new Placement(up, right, new Vector2(x, y), Mathf.Max(0f, max));
        }

        private readonly DebugHubPanel panel;
        private readonly Func<VisualElement> bubble;
        private readonly Func<bool> hubVisible;
        private readonly Func<bool> bubbleDragging;

        private VisualElement layer;
        private VisualElement dock;
        private Button header;
        private Label headerLabel;
        private ScrollView list;
        private SliderTray tray;

        private readonly List<PinChip> chips = new();
        private readonly StepRecord steps = new();
        private readonly Arming arming;
        private InlineControls holding;

        /// Độ rõ của cả dock (1 = rõ, <see cref="IDLE_ALPHA"/> = mờ khi rảnh).
        private float fade = 1f;
        private bool shown;
        private bool dirty = true;
        private bool relayout;
        private bool released;
        private bool builtCollapsed;
        private DebugHubDensity builtDensity;
        private int builtVersion = -1;
        private float nextRefresh;
        private float lastTouched;
        private float fadedAt;
        private Rect placedBubble;
        private Vector2 placedLayer;
        private Placement placement;

        /// Dock đang hiện (theo các luật ẩn ở lần Tick gần nhất).
        internal bool Shown => shown;

        internal IReadOnlyList<PinChip> Chips => chips;

        internal Placement LastPlacement => placement;

        /// Element gốc của dock (lớp Dock của HubDocument). Test / bộ chụp đọc.
        internal VisualElement Root => dock;

        /// Nút bật/tắt ở đầu dock: icon ghim + số ghim.
        internal Button Header => header;

        internal Label HeaderLabel => headerLabel;

        /// Cột chip (vùng cuộn).
        internal ScrollView List => list;

        /// Khay slider dùng chung của các chip slider.
        internal SliderTray Tray => tray;

        /// Độ rõ hiện tại của dock (1 = rõ, <see cref="IDLE_ALPHA"/> = mờ khi rảnh).
        internal float Alpha => fade;

        /// Opacity đang áp lên cột chip: chữ, icon và nền cùng theo (nút ghim liền bong bóng thì không).
        internal float AppliedAlpha => list.style.opacity.keyword == StyleKeyword.Undefined ? list.style.opacity.value : 1f;

        /// Chiều cao một chip theo mật độ lúc dựng (Gọn thu <see cref="COMPACT_TIGHTEN"/>), đơn vị panel.
        internal float ChipHeight => Tight(CHIP_HEIGHT);

        private float Tight(float value) => builtDensity == DebugHubDensity.Compact ? value * COMPACT_TIGHTEN : value;

        /// Chip đang lên cò (`.Confirms()`), null khi không có.
        internal PinChip ArmedChip => arming.Armed as PinChip;

        /// Bề rộng cột chip sau layout (đơn vị panel). Test so với nhãn đang lên cò.
        internal float ListWidth => list.layout.width;

        private PinDock(DebugHubPanel panel, Func<VisualElement> bubble, Func<bool> hubVisible, Func<bool> bubbleDragging)
        {
            this.panel = panel;
            this.bubble = bubble;
            this.hubVisible = hubVisible;
            this.bubbleDragging = bubbleDragging;
            arming = new Arming(PaintArmed);
        }

        /// <paramref name="bubble"/>: element bong bóng của hub (dock bám theo; null = chưa có, dock về giữa mép phải).
        /// <paramref name="hubVisible"/>, <paramref name="bubbleDragging"/>: hai luật ẩn hỏi mỗi nhịp. Dựng trong lớp Dock của HubDocument
        /// của panel; null khi panel chưa có HubDocument.
        internal static PinDock Create(DebugHubPanel panel, Func<VisualElement> bubble, Func<bool> hubVisible, Func<bool> bubbleDragging)
        {
            if (!panel || !panel.Document) return null;
            var created = new PinDock(panel, bubble, hubVisible, bubbleDragging);
            created.BuildFrame(panel.Document.Layer(HubLayer.Dock));
            DebugRegistry.Added += created.OnRegistryChanged;
            DebugRegistry.Removed += created.OnRegistryChanged;
            Pins.Changed += created.MarkDirty;
            return created;
        }

        /// Gỡ đăng ký sự kiện và gỡ dock khỏi lớp của nó. DebugHub gọi lúc huỷ; test gọi ở TearDown.
        internal void Release()
        {
            if (released) return;
            released = true;
            DebugRegistry.Added -= OnRegistryChanged;
            DebugRegistry.Removed -= OnRegistryChanged;
            Pins.Changed -= MarkDirty;
            tray?.Release();
            foreach (var chip in chips) ReleaseWidget(chip);
            steps.Flush();
            if (dock != null) JoinBubble(false);
            dock?.RemoveFromHierarchy();
        }

        private void OnRegistryChanged(DebugRegistry.Entry entry) => dirty = true;

        /// Dựng lại chip ở lần Tick kế tiếp (bộ ghim đổi, registry đổi).
        internal void MarkDirty() => dirty = true;

        /// Một nhịp: luật ẩn, hẹn giờ (lên cò, ghi Gần đây cho −/+, giữ −/+), dựng lại khi cần, bám bong bóng, đọc lại giá trị 4 lần/giây.
        /// DebugHub.Update gọi mỗi frame; test gọi tay với giờ tự chọn.
        internal void Tick(float now)
        {
            if (released) return;
            var show = ShouldShow(Pins.Count, Enabled, hubVisible == null || hubVisible(), panel && panel.IsOpen,
                bubbleDragging != null && bubbleDragging());
            if (show != shown)
            {
                shown = show;
                dock.Show(show);
                if (show)
                {
                    dirty = true;
                    nextRefresh = now;
                    // Vừa hiện: rõ, đếm lại từ đầu (không hiện ra đã mờ).
                    lastTouched = fadedAt = now;
                    SetAlpha(1f);
                }
                else
                {
                    JoinBubble(false);
                    CloseTray();
                    arming.Disarm();
                    steps.Flush();
                    holding?.EndHold();
                    holding = null;
                }
            }
            // Cò hết hạn cả khi dock ẩn: Alt+N lên cò lúc panel mở / hub ẩn mà không bấm lần hai thì vẫn gỡ sau 2,5 s.
            arming.Tick(now);
            if (!shown) return;

            steps.Tick(now);
            if (holding != null)
            {
                if (holding.Holding) holding.Tick(now);
                else holding = null;
            }
            FadeTick(now);
            if (builtCollapsed != Collapsed || builtDensity != HubDensity.Current) dirty = true;
            if (dirty) Rebuild();
            else if (relayout || BubbleMoved()) Layout();
            TrayTick(now);

            if (now < nextRefresh) return;
            nextRefresh = now + REFRESH_SECONDS;
            // Owner chết không bắn Removed tới khi có người đọc registry: hỏi chính entry đang giữ, rẻ hơn quét cả registry.
            foreach (var chip in chips)
            {
                if (chip.Dead || (!chip.Entry.Detached && chip.Entry.Alive)) continue;
                Rebuild();
                break;
            }
            if (builtVersion != DebugRegistry.Version) Rebuild();
            // Thu gọn: không có chip nào hiện, không đọc giá trị nào.
            if (!builtCollapsed) RefreshValues();
        }

        #region Mờ khi rảnh

        /// Có người vừa chạm dock: rõ ngay, đếm lại <see cref="IDLE_SECONDS"/>. Chạm / rê vào dock (gốc dock nghe), chạy ghim bằng phím
        /// (Activate) gọi.
        internal void Wake() => Touch(DebugHubPanel.Clock());

        private void Touch(float now)
        {
            lastTouched = now;
            fadedAt = now;
            SetAlpha(1f);
        }

        /// Mờ dần về <see cref="IDLE_ALPHA"/> khi đủ rảnh, trong <see cref="FADE_SECONDS"/>. Chip đang lên cò (đợi bấm lần hai) không
        /// tính là rảnh.
        private void FadeTick(float now)
        {
            if (arming.Armed != null || tray.Dragging) lastTouched = now;
            var idle = now - lastTouched >= IDLE_SECONDS;
            if (idle && fade > IDLE_ALPHA)
                SetAlpha(Mathf.MoveTowards(fade, IDLE_ALPHA, Mathf.Max(0f, now - fadedAt) / FADE_SECONDS * (1f - IDLE_ALPHA)));
            fadedAt = now;
        }

        /// Chỉ gán style khi độ rõ đổi (0,25 s lúc mờ dần, một lần lúc chạm): không gì mỗi frame.
        private void SetAlpha(float alpha)
        {
            if (Mathf.Approximately(fade, alpha)) return;
            fade = alpha;
            list.style.opacity = alpha >= 1f ? new StyleFloat(StyleKeyword.Null) : new StyleFloat(alpha);
        }

        #endregion

        #region Dựng

        private void BuildFrame(VisualElement host)
        {
            layer = host;
            dock = new VisualElement { name = "PinDock", pickingMode = PickingMode.Ignore };
            dock.AddToClassList("hub-dock");
            // Chạm / bấm xuống / rê vào bất cứ đâu trong dock (header, chip, −/+): đánh thức. Trickle ở gốc nên nút giữ pointer không nuốt
            // mất; không chặn gì — lần chạm đầu vào chip đang mờ vẫn bấm được.
            dock.RegisterCallback<PointerDownEvent>(_ => Wake(), TrickleDown.TrickleDown);
            dock.RegisterCallback<PointerOverEvent>(_ => Wake());

            // Header = nút bật/tắt: icon ghim + số ghim. Absolute, Layout đặt sát cạnh trong của bong bóng (không chiếm chỗ trong cột).
            // Gốc dock không cắt (overflow mặc định) nên header nằm ngoài khung dock vẫn nhận chạm.
            header = Ui.NewButton("Header", "hub-dock__header", () =>
            {
                Wake();
                Collapsed = !Collapsed;
                Rebuild();
            });
            header.Add(new DebugHubIcon(DebugHubIcon.Symbol.Pin));
            headerLabel = Ui.NewLabel("hub-dock__count", "0");
            header.Add(headerLabel);
            dock.Add(header);

            list = new ScrollView(ScrollViewMode.Vertical) { name = "List" };
            list.AddToClassList("hub-dock__list");
            list.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            list.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            list.touchScrollBehavior = ScrollView.TouchScrollBehavior.Clamped;
            list.mouseWheelScrollSize = Ui.WHEEL_STEP;
            // Khe giữa các chip không nuốt chạm của game: chỉ chip nhận.
            list.pickingMode = PickingMode.Ignore;
            list.contentViewport.pickingMode = PickingMode.Ignore;
            list.contentContainer.pickingMode = PickingMode.Ignore;
            // Mọc lên: ghim 1 nằm đáy cột, sát header — cuộn về đáy mỗi lần cột đổi cỡ.
            list.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => KeepNearBubble());
            dock.Add(list);

            dock.Show(false);
            layer.Add(dock);
            // Sau dock trong cùng lớp: khay vẽ trên chip (khi phải sang hàng kế bên chip).
            tray = new SliderTray(layer, Wake) { Previewed = PreviewChip };
        }

        /// Vùng an toàn trong lớp dock cỡ <paramref name="size"/>, hệ y lên (gốc dưới-trái) như Place.
        private static Rect SafeIn(Vector2 size)
        {
            var safe = HubScreen.SafeArea;
            float sw = Mathf.Max(1f, HubScreen.Width), sh = Mathf.Max(1f, HubScreen.Height);
            return Rect.MinMaxRect(safe.xMin / sw * size.x, safe.yMin / sh * size.y, safe.xMax / sw * size.x, safe.yMax / sh * size.y);
        }

        private void KeepNearBubble() => list.ScrollClamped(placement.Up ? list.MaxScroll() : 0f);

        /// Dựng lại mọi chip theo bộ ghim và registry lúc này. Ít ghim, dựng lại hết rẻ hơn đối chiếu từng chip; chỉ chạy khi bộ ghim /
        /// registry / thu gọn / mật độ đổi, không ở nhịp đọc giá trị.
        internal void Rebuild()
        {
            dirty = false;
            CloseTray();
            builtVersion = DebugRegistry.Version;
            builtCollapsed = Collapsed;
            builtDensity = HubDensity.Current;
            arming.Forget();
            steps.Flush();
            holding?.EndHold();
            holding = null;
            foreach (var chip in chips)
            {
                chip.Root?.RemoveFromHierarchy();
                ReleaseWidget(chip);
            }
            chips.Clear();

            dock.EnableInClassList("hub-dock--compact", builtDensity == DebugHubDensity.Compact);
            // Thu gọn vẫn giữ dữ liệu của từng ghim (không element): chạy ghim N bằng phím vẫn được khi dock thu gọn.
            var pins = Pins.All;
            PaintHeader(pins.Count);
            list.Show(!builtCollapsed);
            for (var i = 0; i < pins.Count; i++)
            {
                var chip = Resolve(pins[i], i);
                if (!builtCollapsed) BuildChip(chip);
                chips.Add(chip);
            }
            if (!builtCollapsed)
            {
                foreach (var chip in chips) Refresh(chip);
            }
            Layout();
        }

        /// Nút bật/tắt: icon ghim + số ghim ở cả hai trạng thái (chỉ số, không chữ "ghim").
        private void PaintHeader(int pinCount)
        {
            headerLabel.text = pinCount.ToString();
            header.EnableInClassList("hub-dock__header--collapsed", builtCollapsed);
        }

        private static PinChip Resolve(Pins.Pin pin, int index)
        {
            var chip = new PinChip { Pin = pin, Index = index, Name = pin.Name };
            if (Pins.TryResolve(pin, out var entry) && Pins.CanPin(entry.Node))
            {
                chip.Entry = entry;
                chip.Name = CommandsPage.DisplayName(entry);
                chip.Kind = Pins.KindOf(entry.Node, pin.HasArguments);
                if (entry.Node is WidgetNode widget)
                {
                    // Factory do game viết: ném / null thì chip vẫn có tên (chữ `?` như getter ném), không làm hỏng cả dock.
                    try { chip.Widget = widget.Widget?.Invoke(); }
                    catch (Exception) { chip.Widget = null; }
                }
            }
            else chip.Kind = pin.HasArguments ? PinKind.Preset : PinKind.Run;
            return chip;
        }

        private void BuildChip(PinChip chip)
        {
            var root = chip.Root = Ui.NewButton("Chip " + (chip.Index + 1), "hub-chip", () => Activate(chip));
            chip.Label = Ui.NewLabel("hub-chip__label");
            root.Add(chip.Label);
            if (chip.Dead) root.style.opacity = DEAD_ALPHA;
            else
            {
                switch (chip.Kind)
                {
                    case PinKind.Switch:
                        chip.Switch = new ChipSwitch();
                        root.Add(chip.Switch);
                        break;
                    case PinKind.Number:
                        chip.Value = Ui.NewLabel("hub-chip__value");
                        chip.Value.AddToClassList("hub-chip__value--steps");
                        chip.Steps = new InlineControls(null, root) { Held = controls => holding = controls };
                        chip.Steps.BuildReadout(chip.Value);
                        chip.Steps.OnStep = units => Step(chip, units);
                        break;
                    case PinKind.Cycle:
                    case PinKind.Readout:
                        chip.Value = Ui.NewLabel("hub-chip__value");
                        root.Add(chip.Value);
                        break;
                }
            }
            PaintLabel(chip);
            list.Add(root);
        }

        #endregion

        #region Chỗ đứng

        /// Bong bóng trong hệ của lớp dock (toạ độ panel, gốc trên-trái). false khi chưa có bong bóng / chưa có layout.
        private bool TryBubbleBounds(out Rect rect)
        {
            rect = default;
            var view = bubble?.Invoke();
            if (view == null || view.panel == null) return false;
            rect = view.worldBound;
            return rect.width > 0f && !float.IsNaN(rect.x);
        }

        private bool BubbleMoved()
        {
            var size = layer.layout.size;
            if (size != placedLayer) return true;
            return TryBubbleBounds(out var rect) && rect != placedBubble;
        }

        /// Dock sát bong bóng, cùng mép; cột chip cao tối đa tới mép vùng an toàn, quá thì cuộn. Ghim 1 luôn sát bong bóng. Tính trong hệ y
        /// hướng lên của Place (như bản uGUI) rồi đặt left/right + top/bottom của gốc dock — Yoga lo bề ngang theo chip dài nhất.
        private void Layout()
        {
            relayout = false;
            var size = layer.layout.size;
            if (float.IsNaN(size.x) || size.x < 1f || size.y < 1f)
            {
                // Lớp chưa có layout (vừa dựng): thử lại nhịp sau.
                relayout = true;
                return;
            }
            placedLayer = size;
            // Vùng an toàn theo phần trăm màn (như phần tử "Safe" của ngăn kéo): không phụ thuộc hệ số cỡ. Safe area gốc dưới-trái, y lên.
            var area = SafeIn(size);
            Rect up;
            if (TryBubbleBounds(out var bounds))
            {
                placedBubble = bounds;
                up = new Rect(bounds.x, size.y - bounds.yMax, bounds.width, bounds.height);
            }
            else
            {
                placedBubble = default;
                up = new Rect(area.xMax - 1f, area.center.y, 1f, 1f);
            }
            placement = Place(area, up);
            var hasBubble = placedBubble.width > 0f;

            var style = dock.style;
            if (placement.Right)
            {
                style.right = size.x - placement.Anchor.x;
                style.left = StyleKeyword.Auto;
            }
            else
            {
                style.left = placement.Anchor.x;
                style.right = StyleKeyword.Auto;
            }
            if (placement.Up)
            {
                style.bottom = placement.Anchor.y;
                style.top = StyleKeyword.Auto;
            }
            else
            {
                style.top = size.y - placement.Anchor.y;
                style.bottom = StyleKeyword.Auto;
            }
            dock.EnableInClassList("hub-dock--up", placement.Up);
            dock.EnableInClassList("hub-dock--right", placement.Right);
            PlaceHeader(size, hasBubble);
            list.style.maxHeight = Mathf.Max(ChipHeight, placement.MaxHeight);
            KeepNearBubble();
        }

        /// Header liền cạnh trong của bong bóng (bong bóng bên trái thì header bên phải nó, và ngược lại), cùng đỉnh, cao bằng bong
        /// bóng. Toạ độ của header là tương đối với gốc dock, nên tính từ chỗ bong bóng trừ chỗ gốc dock vừa đặt. Không có bong bóng
        /// (dock về giữa mép phải) thì header nằm ở đầu cột như một chip.
        private void PlaceHeader(Vector2 size, bool hasBubble)
        {
            var hs = header.style;
            if (!hasBubble)
            {
                hs.position = Position.Relative;
                hs.left = hs.right = hs.top = hs.bottom = StyleKeyword.Null;
                hs.height = StyleKeyword.Null;
                JoinBubble(false);
                return;
            }
            var b = placedBubble;
            hs.position = Position.Absolute;
            hs.height = b.height;
            if (placement.Right)
            {
                hs.right = placement.Anchor.x - b.xMin;
                hs.left = StyleKeyword.Auto;
            }
            else
            {
                hs.left = b.xMax - placement.Anchor.x;
                hs.right = StyleKeyword.Auto;
            }
            if (placement.Up)
            {
                hs.bottom = size.y - b.yMax - placement.Anchor.y;
                hs.top = StyleKeyword.Auto;
            }
            else
            {
                hs.top = b.yMin - (size.y - placement.Anchor.y);
                hs.bottom = StyleKeyword.Auto;
            }
            JoinBubble(true);
        }

        /// Cạnh bong bóng chạm header thành vuông (USS hub-entry--pin-after / --pin-before) khi header đang gắn; gỡ khi dock ẩn.
        private void JoinBubble(bool joined)
        {
            var view = bubble?.Invoke();
            if (view == null) return;
            view.EnableInClassList("hub-entry--pin-after", joined && !placement.Right);
            view.EnableInClassList("hub-entry--pin-before", joined && placement.Right);
        }

        #endregion

        #region Giá trị

        private void RefreshValues()
        {
            foreach (var chip in chips)
            {
                // Đang kéo khay: số trên chip là của tay (PreviewChip), giá trị game có thể chưa đổi (slider không live).
                if (tray.Dragging && tray.Chip == chip) continue;
                Refresh(chip);
            }
            tray.Refresh();
        }

        /// Đọc lại giá trị của một chip sống. Getter ném thì hiện `?` (lỗi đầy đủ xem ở row trong panel). Chữ chỉ gán khi đổi.
        private static void Refresh(PinChip chip)
        {
            if (chip.Root == null || chip.Dead || chip.Kind == PinKind.Preset) return;
            if (chip.Entry.Node is WidgetNode)
            {
                RefreshWidget(chip);
                return;
            }
            if (chip.Entry.Node is not ValueNode node) return;
            string text;
            try { text = DebugValues.ToText(node.Get()); }
            catch (Exception) { text = "?"; }
            if (text == chip.Shown) return;
            chip.Shown = text;
            if (chip.Kind == PinKind.Switch)
            {
                if (chip.Switch != null) chip.Switch.On = text == "true";
                return;
            }
            if (chip.Steps != null)
            {
                // Đang giữ −/+: chữ là của bước vừa áp, không đè.
                if (!chip.Steps.Holding) chip.Steps.SetValueText(text);
                return;
            }
            if (chip.Value != null) chip.Value.text = LogText.Escape(text);
        }

        /// Chip của một widget: bản đọc gọn (Status: chữ, Progress: `3 / 5`, Slider: số). Widget không có bản gọn thì chỉ tên.
        private static void RefreshWidget(PinChip chip)
        {
            string text;
            try { text = chip.Widget?.Readout() ?? string.Empty; }
            catch (Exception) { text = "?"; }
            if (text == chip.Shown || chip.Value == null) return;
            chip.Shown = text;
            chip.Value.text = LogText.Escape(text);
            chip.Value.Show(text.Length > 0);
        }

        private static void ReleaseWidget(PinChip chip)
        {
            WidgetReadout.Release(chip.Widget);
            chip.Widget = null;
        }

        #endregion

        #region Chạy

        /// Bấm chip <paramref name="index"/> (0 = ghim 1) như bấm bằng tay. Bàn phím (Alt+1–9, HubKeyboard) gọi qua DebugHub.RunPin.
        internal bool Activate(int index)
        {
            Wake();
            if (dirty || chips.Count != Pins.Count || builtVersion != DebugRegistry.Version) Rebuild();
            if (index < 0 || index >= chips.Count) return false;
            Activate(chips[index]);
            return true;
        }

        /// Bấm một chip. Chạy qua đúng luồng của trang Lệnh (CommandsPage.RunNow: dòng kết quả, Gần đây, HidesHub); `.Confirms()` thì
        /// bấm hai lần như row (Arming). Ghim chết chỉ báo "chưa có trong cảnh này".
        internal void Activate(PinChip chip)
        {
            Wake();
            if (chip.Dead || chip.Entry.Detached || !chip.Entry.Alive)
            {
                panel.ShowResult($"\"{Pins.LabelOf(chip.Name, chip.Pin.Arguments, false)}\" chưa có trong cảnh này", true);
                return;
            }
            var node = chip.Entry.Node;
            switch (chip.Kind)
            {
                case PinKind.Run:
                case PinKind.Preset:
                    Run(chip, chip.Pin.Values());
                    return;
                case PinKind.Switch:
                {
                    var on = ReadText((ValueNode)node) == "true";
                    Run(chip, new[] { on ? "false" : "true" });
                    return;
                }
                case PinKind.Cycle:
                    if (Pins.TryNextOption((ValueNode)node, out var next)) Run(chip, new[] { DebugValues.Literal(next) });
                    return;
                case PinKind.Number:
                    panel.ShowResult($"{chip.Name}: {LogText.Escape(ReadText((ValueNode)node))}", false);
                    return;
                default:
                {
                    if (node is WidgetNode)
                    {
                        // Slider: chạm chip mở / đóng khay slider dùng chung (chỉ khi thấy chip: Alt+N lúc thu gọn / ẩn thì như ô đọc).
                        if (chip.Widget is SliderWidget slid && chip.Root != null && shown) ToggleTray(chip, slid);
                        else ActivateWidget(chip);
                        return;
                    }
                    var text = ReadText((ValueNode)node);
                    HubClipboard.Text = text;
                    panel.ShowResult($"đã copy {chip.Name}: {LogText.Escape(text)}", false);
                    return;
                }
            }
        }

        #region Khay slider

        private void ToggleTray(PinChip chip, SliderWidget slid)
        {
            var same = tray.Chip == chip;
            CloseTray();
            if (same) return;
            tray.Open(chip, slid);
            chip.Root.AddToClassList("hub-chip--active");
            ReserveValueWidth(chip, slid);
            PlaceTray();
        }

        /// Khay nằm sát chip: chip đổi bề ngang theo số (9 → 10 → 100) thì khay xô đi, tay lệch khỏi núm. Lúc khay mở, ô số của chip giữ đủ
        /// chỗ cho số rộng nhất của khoảng (min, max, số đang hiện) nên chip đứng yên; đóng khay thì trả lại.
        private static void ReserveValueWidth(PinChip chip, SliderWidget slid)
        {
            var label = chip.Value;
            if (label == null) return;
            var widest = 0f;
            foreach (var text in new[] { ProgressWidget.Number(slid.Min), ProgressWidget.Number(slid.Max), label.text })
            {
                var size = label.MeasureTextSize(text ?? string.Empty, 0f, VisualElement.MeasureMode.Undefined, 0f,
                    VisualElement.MeasureMode.Undefined);
                if (!float.IsNaN(size.x)) widest = Mathf.Max(widest, size.x);
            }
            if (widest > 0f) label.style.minWidth = Mathf.Ceil(widest);
        }

        private void CloseTray()
        {
            if (tray == null || !tray.IsOpen) return;
            var chip = tray.Chip;
            tray.Close();
            chip.Root?.RemoveFromClassList("hub-chip--active");
            if (chip.Value != null) chip.Value.style.minWidth = StyleKeyword.Null;
            // Slider không live vừa `set` lúc đóng (cú kéo dở): đọc lại ngay thay vì đợi nhịp.
            chip.Shown = null;
            Refresh(chip);
        }

        /// Mỗi frame khi khay mở: đóng khi dock rảnh (như lúc mờ), bám theo chip (cột cuộn, dock dời theo bong bóng).
        private void TrayTick(float now)
        {
            if (!tray.IsOpen) return;
            if (now - lastTouched >= IDLE_SECONDS || tray.Chip.Root == null || tray.Chip.Root.panel == null)
            {
                CloseTray();
                return;
            }
            // Đang kéo: khay đứng yên dưới tay, dù chip hay dock có xê dịch.
            if (!tray.Dragging) PlaceTray();
        }

        private void PlaceTray()
        {
            var chip = tray.Chip?.Root;
            if (chip == null || float.IsNaN(chip.worldBound.x) || chip.worldBound.width <= 0f) return;
            var size = layer.layout.size;
            if (float.IsNaN(size.x) || size.x < 1f) return;
            var origin = layer.worldBound.position;
            var rect = chip.worldBound;
            rect.position -= origin;
            var up = SafeIn(size);
            tray.Place(rect, new Rect(up.x, size.y - up.yMax, up.width, up.height), placement.Right, placement.Up);
        }

        /// Kéo khay: số trên chip chạy theo tay (cả khi slider chỉ `set` lúc thả). <paramref name="text"/>: SliderTray đã chọn chữ.
        private static void PreviewChip(PinChip chip, string text)
        {
            if (chip.Value == null) return;
            chip.Shown = text;
            chip.Value.text = text;
            chip.Value.Show(true);
        }

        #endregion

        /// Chạm chip của một widget: có bản đọc gọn thì copy như ô đọc; không có (biểu đồ, UI tự dựng) thì mở panel ở trang Lệnh với
        /// mục Đã ghim mở — nơi widget hiện đủ.
        private void ActivateWidget(PinChip chip)
        {
            string text;
            try { text = chip.Widget?.Readout(); }
            catch (Exception) { text = null; }
            if (!string.IsNullOrEmpty(text))
            {
                HubClipboard.Text = text;
                panel.ShowResult($"đã copy {chip.Name}: {LogText.Escape(text)}", false);
                return;
            }
            if (CollapsedSections.Contains(CommandsPage.PINS_SECTION)) CollapsedSections.Set(CommandsPage.PINS_SECTION, false);
            // Như phím mở panel: hub đang ẩn (Alt+N lúc `hub.hide`) thì hiện lại trước.
            panel.OpenTab(HubTab.Commands, toRoot: true);
        }

        private void Run(PinChip chip, string[] values)
        {
            if (!arming.Press(chip, chip.Entry.Node.Confirm, DebugHubPanel.Clock()))
            {
                // Không thấy chip để tô đỏ (dock thu gọn, hoặc đang ẩn — Alt+N lúc panel mở / hub ẩn): nói bằng dòng kết quả.
                if (chip.Root == null || !shown)
                    panel.ShowReport(Arming.PREFIX + Pins.LabelOf(chip.Name, chip.Pin.Arguments, chip.IsValue), true);
                return;
            }
            if (chip.Root != null) (chip.Flash ??= new FlashOverlay(chip.Root)).Play();
            CommandsPage.RunNow(panel, chip.Entry, values);
            chip.Shown = null;
            Refresh(chip);
        }

        private void Step(PinChip chip, int units)
        {
            Wake();
            if (chip.Dead || chip.Entry.Node is not ValueNode node) return;
            if (!NumberStep.Apply(node, units, out var shownText, out var error))
            {
                if (error != null) panel.ShowResult($"{chip.Name}: {error}", true);
                return;
            }
            chip.Shown = shownText;
            chip.Steps.SetValueText(shownText);
            steps.Note(node, DebugHubPanel.Clock());
        }

        private static string ReadText(ValueNode node)
        {
            try { return DebugValues.ToText(node.Get()); }
            catch (Exception) { return string.Empty; }
        }

        private void PaintArmed(object target, bool armed)
        {
            if (target is not PinChip chip || chip.Root == null) return;
            chip.Armed = armed;
            chip.Root.EnableInClassList("hub-chip--armed", armed);
            PaintLabel(chip);
        }

        /// Số 1–9 (Gọn) + "Bấm lần nữa: " khi lên cò + tên (preset kèm đối số); chết thì gạch ngang. Màu: lệnh (chạy / preset) ngọc,
        /// giá trị trắng, lên cò hồng (class).
        private void PaintLabel(PinChip chip)
        {
            var name = Pins.LabelOf(chip.Name, chip.Pin.Arguments, chip.IsValue);
            var text = chip.Dead ? $"<s>{name}</s>" : name;
            if (chip.Armed) text = Arming.PREFIX + text;
            if (builtDensity == DebugHubDensity.Compact && chip.Index < 9) text = DebugHubPanel.PinBadge(chip.Index) + text;
            chip.Label.text = text;
            var action = !chip.Dead && (chip.Kind == PinKind.Run || chip.Kind == PinKind.Preset);
            chip.Label.EnableInClassList("hub-chip__label--action", action && !chip.Armed);
            chip.Label.EnableInClassList("hub-chip__label--armed", chip.Armed);
        }

        #endregion
    }
}
