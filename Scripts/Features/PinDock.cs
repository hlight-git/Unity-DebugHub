using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Một chip trên dock: một ghim, đã tra (Entry) hoặc chết (Entry null). Dữ liệu + ref UI; PinDock dựng và điều khiển.
    internal sealed class PinChip
    {
        internal Pins.Pin Pin;
        internal int Index;
        internal string Name;
        internal DebugRegistry.Entry Entry;
        internal PinKind Kind;

        internal RectTransform Rect;
        internal Button Button;
        internal TMP_Text Label;

        /// Giá trị bên phải nhãn (số, lựa chọn, chỉ đọc); null với nút chạy và công tắc.
        internal TMP_Text Value;

        /// Công tắc (rãnh + núm vẽ bằng lưới đỉnh).
        internal ChipSwitch Switch;

        /// Chip số: −/+ giữ để lặp (cùng logic với row số).
        internal InlineControls Steps;

        internal CanvasGroup Group;
        internal bool Armed;

        internal bool Dead => Entry == null;

        internal bool IsValue => Entry?.Node is ValueNode;

        /// Chữ cuối cùng vừa hiện ở ô giá trị (so để khỏi gán TMP khi không đổi).
        internal string Shown;
    }

    /// Dock ghim trên màn game: cột chip cạnh bong bóng, cùng mép với bong bóng; bong bóng ở nửa dưới thì mọc lên, nửa trên thì
    /// mọc xuống. Cao tối đa tới mép màn hình (trừ safe area), quá thì cuộn. Đầu dock là nút bật/tắt: icon ghim + mũi tên (chỉ về phía
    /// danh sách mở ra khi đang thu gọn, ngược lại khi đang mở) — bấm để thu gọn còn "N ghim" (nhớ qua phiên). Ghim số 1 luôn nằm sát
    /// bong bóng.
    ///
    /// **Mờ khi rảnh**: <see cref="IDLE_SECONDS"/> giây không ai chạm (rê chuột / chạm vào header hay chip, bấm chip, chạy ghim bằng
    /// phím, chip đang lên cò) thì cả dock mờ còn <see cref="IDLE_ALPHA"/>; chạm lại là rõ ngay. Mờ không chặn chạm: chip vẫn ăn ở lần
    /// bấm đầu. Dùng giờ thật (time scale 0 vẫn mờ), và chỉ tính khi đang hiện.
    ///
    /// Canvas riêng ngay dưới canvas của hub (panel mở thì che dock — mà dock vốn ẩn khi panel mở). Không có nền chặn: chạm vào
    /// khe giữa các chip đi thẳng xuống game. Dựng bằng code lúc hub đã mở khoá **và** có ít nhất một ghim (DebugHub), nên máy
    /// người chơi không có object nào.
    ///
    /// Ẩn khi panel mở, khi đang kéo bong bóng, khi hub ẩn (`DebugHub.Visible = false`, `hub.hide`, lệnh `.HidesHub()`), khi tắt
    /// `hub.pins`. Đang hiện thì đọc lại giá trị trên chip 4 lần/giây; ẩn thì không đọc gì.
    internal sealed class PinDock : MonoBehaviour
    {
        internal const string ENABLED_KEY = "DebugHub.PinDock";
        internal const string COLLAPSED_KEY = "DebugHub.PinDockCollapsed";

        /// Ngay dưới canvas của hub (32767), cùng tầng với ô FPS (hai thứ ở hai góc khác nhau).
        internal const int SORTING_ORDER = 32766;

        internal const float REFRESH_SECONDS = 0.25f;

        /// Đơn vị canvas Thoáng (1080 ngang), như mọi hằng layout của hub; Gọn nhỏ theo CanvasScaler.
        internal const float GAP = 16f;
        /// Lề dọc tới mép vùng an toàn (chiều cao tối đa của cột chip).
        private const float MARGIN = 24f;

        /// Mép ngoài của dock cách mép vùng an toàn chừng này, dù bong bóng có lấn ra ngoài mép (FloatingBubble cho lấn 18).
        internal const float EDGE = 8f;
        private const float SPACING = 12f;
        private const float HEADER_HEIGHT = 76f;
        private const float HEADER_FONT = 38f;
        private const float CHIP_HEIGHT = 112f;
        private const float CHIP_FONT = 44f;
        private const float CHIP_PADDING = 30f;
        private const float STEP_BUTTON = 88f;
        private const float MAX_LABEL = 520f;
        private const float DEAD_ALPHA = 0.42f;

        /// Không ai chạm dock chừng này giây (giờ thật) thì nó mờ đi còn <see cref="IDLE_ALPHA"/> trong <see cref="FADE_SECONDS"/>.
        internal const float IDLE_SECONDS = 3f;
        internal const float FADE_SECONDS = 0.25f;
        internal const float IDLE_ALPHA = 0.35f;

        /// Lúc mờ chữ (nhãn, giá trị, icon) không dưới chừng này: chỉ nền nhạt đi, chữ vẫn đọc được trên nền game.
        internal const float IDLE_TEXT_ALPHA = 0.85f;

        /// Gọn (chuột, trỏ chính xác) thu chip nhỏ lại chừng này: chiều cao, đệm hai bên, nút −/+, header. Thoáng giữ nguyên để ngón tay
        /// vẫn bấm trúng (≥ 44 px thật).
        internal const float COMPACT_TIGHTEN = 0.9f;

        private static readonly Color ChipColor = new(0.09f, 0.12f, 0.17f, 0.80f);
        private static readonly Color ChipArmedColor = new(0.29f, 0.11f, 0.13f, 0.88f);
        /// Header ngả sang xanh ngọc để thấy ngay là nút bấm, không lẫn với chip.
        private static readonly Color HeaderColor = new(0.10f, 0.20f, 0.23f, 0.88f);

        private static bool? savedEnabled;
        private static bool? savedCollapsed;

        /// `hub.pins`: dock có hiện hay không (mặc định có). Lưu PlayerPrefs `DebugHub.PinDock`, đọc lần đầu có người hỏi.
        internal static bool Enabled
        {
            get => savedEnabled ??= PlayerPrefs.GetInt(ENABLED_KEY, 1) == 1;
            set
            {
                savedEnabled = value;
                PlayerPrefs.SetInt(ENABLED_KEY, value ? 1 : 0);
                HubPrefs.Save();
            }
        }

        /// Dock thu gọn còn chip "N ghim". Lưu PlayerPrefs `DebugHub.PinDockCollapsed`. Ghim thêm một lệnh thì mở ra.
        internal static bool Collapsed
        {
            get => savedCollapsed ??= PlayerPrefs.GetInt(COLLAPSED_KEY, 0) == 1;
            set
            {
                if (Collapsed == value) return;
                savedCollapsed = value;
                PlayerPrefs.SetInt(COLLAPSED_KEY, value ? 1 : 0);
                HubPrefs.Save();
            }
        }

        /// Quên bản đã đọc của hai cờ trên. Cho test.
        internal static void Unload()
        {
            savedEnabled = null;
            savedCollapsed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Unload();

        /// Dock có hiện không. Tách riêng để test đủ các luật ẩn mà không cần dựng gì.
        internal static bool ShouldShow(int pins, bool dockEnabled, bool hubVisible, bool panelOpen, bool bubbleDragging) =>
            pins > 0 && dockEnabled && hubVisible && !panelOpen && !bubbleDragging;

        internal readonly struct Placement
        {
            /// Mọc lên (bong bóng ở nửa dưới) hay xuống.
            public readonly bool Up;

            /// Bám mép phải (bong bóng ở nửa phải) hay trái.
            public readonly bool Right;

            /// Góc của dock sát bong bóng, toạ độ local của canvas dock.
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

        /// Chỗ của dock theo bong bóng, trong vùng an toàn <paramref name="area"/> (cùng hệ toạ độ, chưa trừ lề). Cùng mép với bong
        /// bóng, mép ngoài thẳng mép ngoài bong bóng nhưng **luôn** trong vùng an toàn cách mép <see cref="EDGE"/> (bong bóng được lấn
        /// ra ngoài mép, chip thì không được cắt); nửa dưới thì mọc lên từ đỉnh bong bóng, nửa trên thì mọc xuống từ đáy. Cao tối đa
        /// tới mép trên / dưới trừ <see cref="MARGIN"/>.
        internal static Placement Place(Rect area, Rect bubble)
        {
            var right = bubble.center.x >= area.center.x;
            var up = bubble.center.y < area.center.y;
            var x = right ? Mathf.Min(bubble.xMax, area.xMax - EDGE) : Mathf.Max(bubble.xMin, area.xMin + EDGE);
            var y = up ? bubble.yMax + GAP : bubble.yMin - GAP;
            var max = up ? area.yMax - MARGIN - y : y - (area.yMin + MARGIN);
            return new Placement(up, right, new Vector2(x, y), Mathf.Max(0f, max));
        }

        private DebugHubPanel panel;
        private RectTransform bubble;
        private CanvasScaler hubScaler;
        private Func<bool> hubVisible;
        private Func<bool> bubbleDragging;

        private RectTransform root;
        private CanvasScaler scaler;
        private RectTransform dock;
        private VerticalLayoutGroup dockLayout;
        private CanvasGroup dockGroup;

        /// Độ rõ của nền (1 = rõ, <see cref="IDLE_ALPHA"/> = mờ khi rảnh). Chữ theo CanvasGroup của dock, không dưới
        /// <see cref="IDLE_TEXT_ALPHA"/>; nền nhân thêm phần còn lại (xem <see cref="SetAlpha"/>).
        private float fade = 1f;

        /// Nền của header, chip, nút −/+: alpha gốc của từng cái. Dựng lại cùng chip; mờ chỉ đổi alpha của các nền này.
        private readonly List<(Graphic Graphic, PinChip Chip, bool Face, float Alpha)> backgrounds = new();
        private Button header;
        private TMP_Text headerLabel;
        private DebugHubIcon headerPin;
        private DebugHubIcon headerChevron;
        private HorizontalLayoutGroup headerRow;
        private RectTransform list;
        private LayoutElement listElement;
        private ScrollRect scroll;
        private RectTransform content;
        private VerticalLayoutGroup contentLayout;

        private readonly List<PinChip> chips = new();
        private readonly StepRecord steps = new();
        private Arming arming;

        private bool shown;
        private bool dirty = true;

        /// Chữ trên chip đổi độ dài (giá trị mới): đo lại bề rộng cột ở cuối nhịp.
        private bool relayout;
        private bool released;
        private bool builtCollapsed;
        private DebugHubDensity builtDensity;
        private int builtVersion = -1;
        private float nextRefresh;
        private float lastTouched;
        private float fadedAt;
        private Rect placedBubble;
        private Vector2 placedCanvas;
        private Placement placement;

        /// Dock đang hiện (theo các luật ẩn ở lần Tick gần nhất).
        internal bool Shown => shown;

        internal IReadOnlyList<PinChip> Chips => chips;

        internal Placement LastPlacement => placement;

        /// Nút bật/tắt ở đầu dock: icon ghim, "N ghim" (chỉ khi thu gọn), mũi tên.
        internal Button Header => header;

        internal TMP_Text HeaderLabel => headerLabel;

        /// Mũi tên của nút bật/tắt: hướng về phía danh sách mở ra khi đang thu gọn, ngược lại khi đang mở.
        internal DebugHubIcon HeaderChevron => headerChevron;

        /// Độ rõ hiện tại của nền dock (1 = rõ, <see cref="IDLE_ALPHA"/> = mờ khi rảnh).
        internal float Alpha => fade;

        /// Độ rõ của chữ trên dock: CanvasGroup của cả dock, không dưới <see cref="IDLE_TEXT_ALPHA"/>.
        internal float TextAlpha => dockGroup ? dockGroup.alpha : 1f;

        /// Alpha thật của nền chip <paramref name="index"/> (test).
        internal float ChipBackgroundAlpha(int index) => chips[index].Button ? chips[index].Button.image.color.a : 0f;

        /// Chiều cao một chip theo mật độ lúc dựng (Gọn thu <see cref="COMPACT_TIGHTEN"/>).
        internal float ChipHeight => Tight(CHIP_HEIGHT);

        private float HeaderHeight => Tight(HEADER_HEIGHT);

        private float Tight(float value) => builtDensity == DebugHubDensity.Compact ? value * COMPACT_TIGHTEN : value;

        /// Chip đang lên cò (`.Confirms()`), null khi không có.
        internal PinChip ArmedChip => arming?.Armed as PinChip;

        /// Bề rộng cột chip (đo ở Layout). Test so với nhãn đang lên cò.
        internal float ListWidth => listElement ? listElement.preferredWidth : 0f;

        /// CanvasScaler của hub mà dock chép thước (null = dựng thiếu, test bắt lỗi dock dựng trước khi hub chuẩn bị UI).
        internal CanvasScaler HubScaler => hubScaler;

        /// <paramref name="bubble"/>: bong bóng của hub (dock bám theo). <paramref name="hubScaler"/>: CanvasScaler của hub — dock
        /// chép thước của nó (cả mật độ). <paramref name="hubVisible"/>, <paramref name="bubbleDragging"/>: hai luật ẩn hỏi mỗi frame.
        internal static PinDock Create(DebugHubPanel panel, RectTransform bubble, CanvasScaler hubScaler, Func<bool> hubVisible,
            Func<bool> bubbleDragging)
        {
            var go = new GameObject("DebugHub Pins", typeof(RectTransform));
            go.layer = panel.gameObject.layer;
            if (Application.isPlaying) DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SORTING_ORDER;
            var scaler = go.AddComponent<CanvasScaler>();
            go.AddComponent<GraphicRaycaster>();

            var created = go.AddComponent<PinDock>();
            created.panel = panel;
            created.bubble = bubble;
            created.hubScaler = hubScaler;
            created.hubVisible = hubVisible;
            created.bubbleDragging = bubbleDragging;
            created.root = (RectTransform)go.transform;
            created.scaler = scaler;
            created.arming = new Arming(created.PaintArmed);
            created.CopyScaler();
            created.BuildFrame();

            DebugRegistry.Added += created.OnRegistryChanged;
            DebugRegistry.Removed += created.OnRegistryChanged;
            Pins.Changed += created.MarkDirty;
            return created;
        }

        /// Gỡ đăng ký sự kiện. OnDestroy gọi; test gọi trước DestroyImmediate (EditMode không gọi OnDestroy).
        internal void Release()
        {
            if (released) return;
            released = true;
            DebugRegistry.Added -= OnRegistryChanged;
            DebugRegistry.Removed -= OnRegistryChanged;
            Pins.Changed -= MarkDirty;
            steps.Flush();
        }

        private void OnDestroy() => Release();

        private void OnRegistryChanged(DebugRegistry.Entry entry) => dirty = true;

        /// Dựng lại chip ở lần Tick kế tiếp (bộ ghim đổi, registry đổi).
        internal void MarkDirty() => dirty = true;

        private void Update() => Tick(DebugHubPanel.Clock());

        /// Một nhịp: luật ẩn, hẹn giờ (lên cò, ghi Gần đây cho −/+), dựng lại khi cần, bám bong bóng, đọc lại giá trị 4 lần/giây.
        /// Update gọi mỗi frame; test gọi tay với giờ tự chọn.
        internal void Tick(float now)
        {
            var show = ShouldShow(Pins.Count, Enabled, hubVisible == null || hubVisible(), panel && panel.IsOpen,
                bubbleDragging != null && bubbleDragging());
            if (show != shown)
            {
                shown = show;
                dock.gameObject.SetActive(show);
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
                    arming.Disarm();
                    steps.Flush();
                }
            }
            // Cò hết hạn cả khi dock ẩn: Alt+N lên cò lúc panel mở / hub ẩn mà không bấm lần hai thì vẫn gỡ sau 2,5 s.
            arming.Tick(now);
            if (!shown) return;

            steps.Tick(now);
            FadeTick(now);
            if (CopyScaler()) dirty = true;
            if (builtCollapsed != Collapsed || builtDensity != HubDensity.Current) dirty = true;
            if (dirty) Rebuild();
            else if (BubbleMoved()) Layout();

            if (now >= nextRefresh)
            {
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
            if (!relayout) return;
            relayout = false;
            Layout();
        }

        #region Idle fade

        /// Có người vừa chạm dock: rõ ngay, đếm lại <see cref="IDLE_SECONDS"/>. Chip, header gọi qua <see cref="DockWake"/>; chạy ghim
        /// bằng phím (API) gọi trong Activate.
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
            if (arming.Armed != null) lastTouched = now;
            var idle = now - lastTouched >= IDLE_SECONDS;
            if (idle && Alpha > IDLE_ALPHA)
                SetAlpha(Mathf.MoveTowards(Alpha, IDLE_ALPHA, Mathf.Max(0f, now - fadedAt) / FADE_SECONDS * (1f - IDLE_ALPHA)));
            fadedAt = now;
        }

        /// Mờ hai tầng: CanvasGroup của dock (chữ, icon, cả nền) giữ ≥ <see cref="IDLE_TEXT_ALPHA"/>; nền nhân thêm alpha / tầng đó để
        /// tổng cộng đúng bằng <paramref name="alpha"/>. Chỉ chạy khi độ rõ đổi (0,25 s lúc mờ dần, một lần lúc chạm): không gì mỗi frame.
        private void SetAlpha(float alpha)
        {
            if (Mathf.Approximately(fade, alpha)) return;
            fade = alpha;
            ApplyFade();
        }

        private void ApplyFade()
        {
            if (!dockGroup) return;
            var group = Mathf.Max(fade, IDLE_TEXT_ALPHA);
            if (!Mathf.Approximately(dockGroup.alpha, group)) dockGroup.alpha = group;
            var scale = fade / group;
            foreach (var (graphic, chip, face, alpha) in backgrounds)
            {
                if (!graphic) continue;
                var color = graphic.color;
                color.a = (face && chip.Armed ? ChipArmedColor.a : alpha) * scale;
                graphic.color = color;
            }
        }

        /// <paramref name="face"/>: nền chính của chip (đổi màu khi lên cò).
        private void AddBackground(Graphic graphic, PinChip chip = null, bool face = false)
        {
            if (graphic) backgrounds.Add((graphic, chip, face, graphic.color.a));
        }

        private void AddWake(GameObject target) => target.AddComponent<DockWake>().Owner = this;

        #endregion

        #region Build

        private void BuildFrame()
        {
            dock = NewRect("Dock", root);
            dock.anchorMin = dock.anchorMax = new Vector2(0.5f, 0.5f);
            dockLayout = dock.gameObject.AddComponent<VerticalLayoutGroup>();
            dockLayout.spacing = SPACING;
            dockLayout.childControlWidth = true;
            dockLayout.childControlHeight = true;
            dockLayout.childForceExpandWidth = false;
            dockLayout.childForceExpandHeight = false;
            var fitter = dock.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            // Mờ khi rảnh: một CanvasGroup cho cả dock (chip có CanvasGroup riêng cho ghim chết, hai alpha nhân nhau).
            dockGroup = dock.gameObject.AddComponent<CanvasGroup>();

            // Header = nút bật/tắt: icon ghim + (khi thu gọn) "N ghim" + mũi tên. Màu ngọc, không xám như chip, để thấy ngay là bấm được.
            header = panel.CloneChip("Header", dock, "Ghim", HEADER_FONT);
            header.image.color = HeaderColor;
            AddBackground(header.image);
            headerLabel = header.GetComponentInChildren<TMP_Text>(true);
            headerLabel.color = Color.white;
            headerRow = header.gameObject.AddComponent<HorizontalLayoutGroup>();
            headerRow.spacing = 8f;
            headerRow.childAlignment = TextAnchor.MiddleCenter;
            headerRow.childControlWidth = headerRow.childControlHeight = true;
            headerRow.childForceExpandWidth = headerRow.childForceExpandHeight = false;
            var pin = NewRect("Icon", header.transform);
            pin.SetAsFirstSibling();
            headerPin = pin.gameObject.AddComponent<DebugHubIcon>();
            headerPin.raycastTarget = false;
            headerPin.symbol = DebugHubIcon.Symbol.Pin;
            headerPin.color = DebugHubPanel.Accent;
            Fix(pin.gameObject, 44f, 44f);
            var arrow = NewRect("Chevron", header.transform);
            headerChevron = arrow.gameObject.AddComponent<DebugHubIcon>();
            headerChevron.raycastTarget = false;
            headerChevron.symbol = DebugHubIcon.Symbol.ChevronDown;
            headerChevron.color = DebugHubPanel.Accent;
            Fix(arrow.gameObject, 44f, 44f);
            Fix(header.gameObject, -1f, HEADER_HEIGHT);
            AddWake(header.gameObject);
            header.onClick.AddListener(() =>
            {
                Wake();
                Collapsed = !Collapsed;
                Rebuild();
            });

            list = NewRect("List", dock);
            list.gameObject.AddComponent<RectMask2D>();
            listElement = list.gameObject.AddComponent<LayoutElement>();
            scroll = list.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            content = NewRect("Chips", list);
            contentLayout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            contentLayout.spacing = SPACING;
            contentLayout.childControlWidth = true;
            contentLayout.childControlHeight = true;
            contentLayout.childForceExpandWidth = false;
            contentLayout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = list;
            scroll.content = content;
            dock.gameObject.SetActive(false);
        }

        /// Chép thước của canvas hub (cả mật độ Gọn). true khi vừa đổi. Dựng mà chưa có scaler (dock tạo trước khi hub chuẩn bị UI)
        /// thì tự tìm CanvasScaler của canvas chứa panel: dock không kẹt mãi ở thước mặc định.
        private bool CopyScaler()
        {
            if (!hubScaler && panel) hubScaler = panel.GetComponentInParent<CanvasScaler>(true);
            if (!hubScaler) return false;
            if (scaler.uiScaleMode == hubScaler.uiScaleMode && scaler.referenceResolution == hubScaler.referenceResolution &&
                Mathf.Approximately(scaler.matchWidthOrHeight, hubScaler.matchWidthOrHeight)) return false;
            scaler.uiScaleMode = hubScaler.uiScaleMode;
            scaler.referenceResolution = hubScaler.referenceResolution;
            scaler.screenMatchMode = hubScaler.screenMatchMode;
            scaler.matchWidthOrHeight = hubScaler.matchWidthOrHeight;
            return true;
        }

        /// Dựng lại mọi chip theo bộ ghim và registry lúc này. Ít ghim, dựng lại hết rẻ hơn đối chiếu từng chip.
        internal void Rebuild()
        {
            dirty = false;
            builtVersion = DebugRegistry.Version;
            builtCollapsed = Collapsed;
            builtDensity = HubDensity.Current;
            relayout = false;
            arming.Forget();
            steps.Flush();
            // Nền của chip cũ đi theo chip; nền header giữ.
            backgrounds.RemoveAll(item => item.Chip != null);
            foreach (var chip in chips)
            {
                if (!chip.Rect) continue;
                chip.Rect.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(chip.Rect.gameObject);
                else DestroyImmediate(chip.Rect.gameObject);
            }
            chips.Clear();

            // Thu gọn vẫn giữ dữ liệu của từng ghim (không UI): chạy ghim N bằng phím vẫn được khi dock thu gọn.
            var pins = Pins.All;
            PaintHeader(pins.Count);
            list.gameObject.SetActive(!builtCollapsed);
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
            ApplyFade();
            Layout();
            relayout = false;
        }

        /// Nút bật/tắt theo trạng thái: thu gọn = icon + "N ghim" + mũi tên (chỉ về phía danh sách sẽ mở ra); đang mở = icon + mũi tên
        /// gọn (chỉ ngược lại, về phía bong bóng), nhãn ẩn. Cỡ theo mật độ (Gọn nhỏ hơn 10%).
        private void PaintHeader(int pinCount)
        {
            headerLabel.text = builtCollapsed ? $"{pinCount} ghim" : "Ghim";
            headerLabel.gameObject.SetActive(builtCollapsed);
            headerRow.padding = builtCollapsed
                ? new RectOffset((int)Tight(22f), (int)Tight(18f), 0, 0)
                : new RectOffset((int)Tight(18f), (int)Tight(14f), 0, 0);
            Fix(header.gameObject, -1f, HeaderHeight);
            PaintChevron();
        }

        /// Mũi tên: dock mọc lên thì danh sách mở lên trên. Thu gọn → chỉ hướng mở; đang mở → chỉ hướng thu (về bong bóng).
        private void PaintChevron()
        {
            var opensUp = placement.Up;
            var towardsList = builtCollapsed;
            headerChevron.symbol = opensUp == towardsList ? DebugHubIcon.Symbol.ChevronUp : DebugHubIcon.Symbol.ChevronDown;
        }

        private static PinChip Resolve(Pins.Pin pin, int index)
        {
            var chip = new PinChip { Pin = pin, Index = index, Name = pin.Name };
            if (Pins.TryResolve(pin, out var entry) && Pins.CanPin(entry.Node))
            {
                chip.Entry = entry;
                chip.Name = CommandsPage.DisplayName(entry);
                chip.Kind = Pins.KindOf(entry.Node, pin.HasArguments);
            }
            else chip.Kind = pin.HasArguments ? PinKind.Preset : PinKind.Run;
            return chip;
        }

        private void BuildChip(PinChip chip)
        {
            var index = chip.Index;
            var button = panel.CloneChip("Chip " + (index + 1), content, string.Empty, CHIP_FONT);
            chip.Button = button;
            chip.Rect = (RectTransform)button.transform;
            button.image.color = ChipColor;
            AddBackground(button.image, chip, true);
            chip.Label = button.GetComponentInChildren<TMP_Text>(true);
            chip.Label.alignment = TextAlignmentOptions.MidlineLeft;
            AddWake(button.gameObject);
            chip.Group = button.gameObject.AddComponent<CanvasGroup>();
            chip.Group.alpha = chip.Dead ? DEAD_ALPHA : 1f;

            var row = button.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset((int)Tight(CHIP_PADDING), (int)Tight(CHIP_PADDING), 0, 0);
            row.spacing = 14f;
            row.childAlignment = TextAnchor.MiddleLeft;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            Fix(button.gameObject, -1f, ChipHeight);

            // Điều khiển trước, LayoutElement của nhãn sau: ô giá trị nhân bản từ nhãn, không được mang theo bề rộng cố định của nó.
            if (!chip.Dead)
            {
                switch (chip.Kind)
                {
                    case PinKind.Switch:
                        BuildSwitch(chip);
                        break;
                    case PinKind.Number:
                        BuildNumber(chip);
                        break;
                    case PinKind.Cycle:
                    case PinKind.Readout:
                        chip.Value = NewValueText(chip);
                        break;
                }
            }

            chip.Label.gameObject.AddComponent<LayoutElement>();
            button.onClick.AddListener(() => Activate(chip));
            PaintLabel(chip);
        }

        private TMP_Text NewValueText(PinChip chip)
        {
            var value = Instantiate(chip.Label, chip.Rect, false);
            value.name = "Value";
            value.text = string.Empty;
            value.color = Color.white;
            value.fontStyle = FontStyles.Bold;
            value.alignment = TextAlignmentOptions.MidlineRight;
            value.overflowMode = TextOverflowModes.Overflow;
            return value;
        }

        private void BuildSwitch(PinChip chip)
        {
            // Không mượn sprite của nút: nút ‹ của prefab không có sprite bo góc, Image trơn thành ô vuông trắng.
            var track = NewRect("Switch", chip.Rect);
            Fix(track.gameObject, 104f, 60f);
            chip.Switch = track.gameObject.AddComponent<ChipSwitch>();
            chip.Switch.raycastTarget = false;
        }

        private void BuildNumber(PinChip chip)
        {
            var steps = chip.Rect.gameObject.AddComponent<InlineControls>();
            steps.Minus = panel.CloneIcon("Minus", chip.Rect, DebugHubIcon.Symbol.Minus);
            chip.Value = NewValueText(chip);
            chip.Value.alignment = TextAlignmentOptions.Center;
            steps.Plus = panel.CloneIcon("Plus", chip.Rect, DebugHubIcon.Symbol.Plus);
            AddBackground(steps.Minus.image, chip);
            AddBackground(steps.Plus.image, chip);
            Fix(steps.Minus.gameObject, Tight(STEP_BUTTON), Tight(STEP_BUTTON));
            Fix(steps.Plus.gameObject, Tight(STEP_BUTTON), Tight(STEP_BUTTON));
            AddStep(steps.Minus, steps, -1);
            AddStep(steps.Plus, steps, 1);
            steps.OnStep = units => Step(chip, units);
            chip.Steps = steps;
        }

        private static void AddStep(Button button, InlineControls owner, int direction)
        {
            var step = button.gameObject.AddComponent<StepButton>();
            step.Owner = owner;
            step.Direction = direction;
        }

        #endregion

        #region Layout

        private bool BubbleMoved()
        {
            if (!TryBubbleRect(out var rect)) return false;
            return rect != placedBubble || root.rect.size != placedCanvas;
        }

        /// Dock sát bong bóng, cùng mép; cột chip cao tối đa tới mép vùng an toàn, quá thì cuộn. Ghim 1 luôn sát bong bóng.
        private void Layout()
        {
            var area = SafeArea();
            if (!TryBubbleRect(out var bubbleRect)) bubbleRect = new Rect(area.xMax - 1f, area.center.y, 1f, 1f);
            placedBubble = bubbleRect;
            placedCanvas = root.rect.size;
            placement = Place(area, bubbleRect);
            PaintChevron();

            var up = placement.Up;
            var right = placement.Right;
            dock.pivot = new Vector2(right ? 1f : 0f, up ? 0f : 1f);
            dock.anchoredPosition = placement.Anchor;
            var alignment = up
                ? right ? TextAnchor.LowerRight : TextAnchor.LowerLeft
                : right ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            dockLayout.childAlignment = alignment;
            contentLayout.childAlignment = alignment;
            // Gần bong bóng trước: mọc lên thì nút bật/tắt ở đáy, ghim 1 ngay trên nó.
            dockLayout.reverseArrangement = up;
            contentLayout.reverseArrangement = up;

            content.anchorMin = new Vector2(0f, up ? 0f : 1f);
            content.anchorMax = new Vector2(1f, up ? 0f : 1f);
            content.pivot = new Vector2(0.5f, up ? 0f : 1f);
            content.anchoredPosition = Vector2.zero;
            // Neo giãn ngang: bề rộng = cột List + sizeDelta.x. RectTransform mới có sizeDelta 100 — để nguyên thì cột chip
            // rộng hơn List 100 đơn vị, lòi 50 ra ngoài mép màn hình.
            content.sizeDelta = new Vector2(0f, content.sizeDelta.y);

            if (!builtCollapsed)
            {
                foreach (var chip in chips) FitLabel(chip);
                LayoutRebuilder.ForceRebuildLayoutImmediate(content);
                var room = Mathf.Max(ChipHeight, placement.MaxHeight - HeaderHeight - SPACING);
                listElement.preferredWidth = listElement.minWidth = LayoutUtility.GetPreferredWidth(content);
                listElement.preferredHeight = Mathf.Min(LayoutUtility.GetPreferredHeight(content), room);
                scroll.verticalNormalizedPosition = up ? 0f : 1f;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(dock);
        }

        /// Nhãn dài thì cắt `…` ở MAX_LABEL, ngắn thì đúng bề rộng chữ.
        private static void FitLabel(PinChip chip)
        {
            if (!chip.Rect || !chip.Label || !chip.Label.TryGetComponent<LayoutElement>(out var element)) return;
            chip.Label.textWrappingMode = TextWrappingModes.NoWrap;
            chip.Label.overflowMode = TextOverflowModes.Ellipsis;
            var width = Mathf.Min(chip.Label.GetPreferredValues(chip.Label.text).x, MAX_LABEL);
            // min = preferred: cột hẹp hơn chip thì chip vẫn đủ rộng (layout group co nhãn trước — ra "Coi…").
            element.preferredWidth = width;
            element.minWidth = width;
        }

        /// Vùng an toàn của màn hình (notch, thanh điều hướng; đã kẹp vào màn, xem HubScreen) trong toạ độ canvas dock. Lề do
        /// Place trừ.
        private Rect SafeArea() => HubScreen.SafeAreaIn(root);

        /// Bong bóng trong toạ độ canvas dock. Đi qua toạ độ màn hình nên không phụ thuộc thước của hai canvas.
        private bool TryBubbleRect(out Rect rect) => HubScreen.BubbleIn(root, bubble, out rect);

        #endregion

        #region Values

        private void RefreshValues()
        {
            foreach (var chip in chips) Refresh(chip);
        }

        /// Đọc lại giá trị của một chip sống. Getter ném thì hiện `?` (lỗi đầy đủ xem ở row trong panel).
        private void Refresh(PinChip chip)
        {
            if (!chip.Rect || chip.Dead || chip.Entry.Node is not ValueNode node || chip.Kind == PinKind.Preset) return;
            string text;
            try { text = DebugValues.ToText(node.Get()); }
            catch (Exception) { text = "?"; }
            if (text == chip.Shown) return;
            chip.Shown = text;
            if (chip.Kind == PinKind.Switch)
            {
                if (chip.Switch) chip.Switch.On = text == "true";
                return;
            }
            if (chip.Steps) chip.Steps.SetValueText(text);
            if (!chip.Value) return;
            chip.Value.text = LogText.Escape(text);
            relayout = true;
        }

        #endregion

        #region Run

        /// Bấm chip <paramref name="index"/> (0 = ghim 1) như bấm bằng tay. Bước bàn phím (Alt+1–9) gọi qua DebugHub.RunPin.
        internal bool Activate(int index)
        {
            Wake();
            if (dirty || chips.Count != Pins.Count || builtVersion != DebugRegistry.Version) Rebuild();
            if (index < 0 || index >= chips.Count) return false;
            Activate(chips[index]);
            return true;
        }

        /// Bấm một chip. Chạy qua đúng luồng của trang Lệnh (CommandsPage.RunNow: dòng kết quả theo ResultLine, Gần đây, HidesHub); `.Confirms()` thì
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
                    var text = ReadText((ValueNode)node);
                    GUIUtility.systemCopyBuffer = text;
                    panel.ShowResult($"đã copy {chip.Name}: {LogText.Escape(text)}", false);
                    return;
                }
            }
        }

        private void Run(PinChip chip, string[] values)
        {
            if (!arming.Press(chip, chip.Entry.Node.Confirm, DebugHubPanel.Clock()))
            {
                // Không thấy chip để tô đỏ (dock thu gọn, hoặc đang ẩn — Alt+N lúc panel mở / hub ẩn): nói bằng dòng kết quả.
                if (!chip.Rect || !shown) panel.ShowReport(Arming.PREFIX + Pins.LabelOf(chip.Name, chip.Pin.Arguments, chip.IsValue), true);
                return;
            }
            if (chip.Rect) FlashOverlay.Play(chip.Rect);
            CommandsPage.RunNow(panel, chip.Entry, values);
            chip.Shown = null;
            Refresh(chip);
        }

        private void Step(PinChip chip, int units)
        {
            Wake();
            if (chip.Dead || chip.Entry.Node is not ValueNode node) return;
            if (!NumberStep.Apply(node, units, out var shown, out var error))
            {
                if (error != null) panel.ShowResult($"{chip.Name}: {error}", true);
                return;
            }
            chip.Shown = shown;
            chip.Steps.SetValueText(shown);
            chip.Value.text = LogText.Escape(shown);
            relayout = true;
            steps.Note(node, DebugHubPanel.Clock());
        }

        private static string ReadText(ValueNode node)
        {
            try { return DebugValues.ToText(node.Get()); }
            catch (Exception) { return string.Empty; }
        }

        private void PaintArmed(object target, bool armed)
        {
            if (target is not PinChip chip || !chip.Rect) return;
            chip.Armed = armed;
            chip.Button.image.color = armed ? ChipArmedColor : ChipColor;
            ApplyFade();
            PaintLabel(chip);
            // Nhãn dài / ngắn thêm "Bấm lần nữa: ": bề rộng cột chỉ đo ở Layout, không đo lại thì nhãn lên cò bị cắt.
            if (!shown)
            {
                relayout = true;
                return;
            }
            var position = scroll.verticalNormalizedPosition;
            Layout();
            scroll.verticalNormalizedPosition = position;
        }

        /// Số 1–9 (Gọn) + "Bấm lần nữa: " khi lên cò + tên (preset kèm đối số); chết thì gạch ngang.
        private void PaintLabel(PinChip chip)
        {
            var name = Pins.LabelOf(chip.Name, chip.Pin.Arguments, chip.IsValue);
            var text = chip.Dead ? $"<s>{name}</s>" : name;
            if (chip.Armed) text = Arming.PREFIX + text;
            if (builtDensity == DebugHubDensity.Compact && chip.Index < 9) text = DebugHubPanel.PinBadge(chip.Index) + text;
            chip.Label.text = text;
            var action = !chip.Dead && (chip.Kind == PinKind.Run || chip.Kind == PinKind.Preset);
            chip.Label.color = chip.Armed ? new Color(1f, 0.70f, 0.71f) : action ? DebugHubPanel.Accent : Color.white;
        }

        #endregion

        #region Helpers

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        /// Cỡ ưu tiên cho layout group của cha; -1 = để layout tự tính chiều đó.
        private static void Fix(GameObject go, float width, float height)
        {
            if (!go.TryGetComponent<LayoutElement>(out var element)) element = go.AddComponent<LayoutElement>();
            element.preferredWidth = width;
            element.preferredHeight = height;
            if (width >= 0f) element.minWidth = width;
            if (height >= 0f) element.minHeight = height;
        }

        #endregion
    }
}
