using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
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
    /// mọc xuống. Cao tối đa tới mép màn hình (trừ safe area), quá thì cuộn. Đầu dock là chip "Ghim" — bấm để thu gọn còn
    /// "N ghim" (nhớ qua phiên). Ghim số 1 luôn nằm sát bong bóng.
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
        private const float HEADER_FONT = 32f;
        private const float CHIP_HEIGHT = 112f;
        private const float CHIP_FONT = 38f;
        private const float CHIP_PADDING = 30f;
        private const float STEP_BUTTON = 88f;
        private const float MAX_LABEL = 520f;
        private const float DEAD_ALPHA = 0.42f;

        private static readonly Color ChipColor = new(0.09f, 0.12f, 0.17f, 0.93f);
        private static readonly Color ChipArmedColor = new(0.29f, 0.11f, 0.13f, 0.96f);
        private static readonly Color HeaderColor = new(0.09f, 0.12f, 0.17f, 0.85f);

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
                PlayerPrefs.Save();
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
                PlayerPrefs.Save();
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
        private Button header;
        private TMP_Text headerLabel;
        private RectTransform list;
        private LayoutElement listElement;
        private ScrollRect scroll;
        private RectTransform content;
        private VerticalLayoutGroup contentLayout;

        private readonly List<PinChip> chips = new();
        private readonly Vector3[] corners = new Vector3[4];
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
        private Rect placedBubble;
        private Vector2 placedCanvas;
        private Placement placement;

        /// Dock đang hiện (theo các luật ẩn ở lần Tick gần nhất).
        internal bool Shown => shown;

        internal IReadOnlyList<PinChip> Chips => chips;

        internal Placement LastPlacement => placement;

        /// Chip "Ghim" / "N ghim" ở đầu dock.
        internal Button Header => header;

        internal TMP_Text HeaderLabel => headerLabel;

        /// Chip đang lên cò (`.Confirms()`), null khi không có.
        internal PinChip ArmedChip => arming?.Armed as PinChip;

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
                }
                else
                {
                    arming.Disarm();
                    steps.Flush();
                }
            }
            if (!shown) return;

            arming.Tick(now);
            steps.Tick(now);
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

            header = panel.CloneChip("Header", dock, "Ghim", HEADER_FONT);
            header.image.color = HeaderColor;
            headerLabel = header.GetComponentInChildren<TMP_Text>(true);
            headerLabel.color = Palette.ToColor(Palette.MUTED);
            var headerRow = header.gameObject.AddComponent<HorizontalLayoutGroup>();
            headerRow.padding = new RectOffset(22, 26, 0, 0);
            headerRow.spacing = 8f;
            headerRow.childAlignment = TextAnchor.MiddleCenter;
            headerRow.childControlWidth = headerRow.childControlHeight = true;
            headerRow.childForceExpandWidth = headerRow.childForceExpandHeight = false;
            var pin = NewRect("Icon", header.transform);
            pin.SetAsFirstSibling();
            var glyph = pin.gameObject.AddComponent<DebugHubIcon>();
            glyph.raycastTarget = false;
            glyph.symbol = DebugHubIcon.Symbol.Pin;
            glyph.color = Palette.ToColor(Palette.MUTED);
            Fix(pin.gameObject, 44f, 44f);
            Fix(header.gameObject, -1f, HEADER_HEIGHT);
            header.onClick.AddListener(() =>
            {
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

        /// Chép thước của canvas hub (cả mật độ Gọn). true khi vừa đổi.
        private bool CopyScaler()
        {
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
            headerLabel.text = builtCollapsed ? $"{pins.Count} ghim" : "Ghim";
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
            Layout();
            relayout = false;
        }

        private static PinChip Resolve(Pins.Pin pin, int index)
        {
            var chip = new PinChip { Pin = pin, Index = index, Name = pin.Name };
            if (Pins.TryResolve(pin, out var entry) && Pins.CanPin(entry.Node))
            {
                chip.Entry = entry;
                chip.Name = CommandsPage.LastSegment(entry);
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
            chip.Label = button.GetComponentInChildren<TMP_Text>(true);
            chip.Label.alignment = TextAlignmentOptions.MidlineLeft;
            chip.Group = button.gameObject.AddComponent<CanvasGroup>();
            chip.Group.alpha = chip.Dead ? DEAD_ALPHA : 1f;

            var row = button.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset((int)CHIP_PADDING, (int)CHIP_PADDING, 0, 0);
            row.spacing = 14f;
            row.childAlignment = TextAnchor.MiddleLeft;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            Fix(button.gameObject, -1f, CHIP_HEIGHT);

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
            Fix(steps.Minus.gameObject, STEP_BUTTON, STEP_BUTTON);
            Fix(steps.Plus.gameObject, STEP_BUTTON, STEP_BUTTON);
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

            var up = placement.Up;
            var right = placement.Right;
            dock.pivot = new Vector2(right ? 1f : 0f, up ? 0f : 1f);
            dock.anchoredPosition = placement.Anchor;
            var alignment = up
                ? right ? TextAnchor.LowerRight : TextAnchor.LowerLeft
                : right ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            dockLayout.childAlignment = alignment;
            contentLayout.childAlignment = alignment;
            // Gần bong bóng trước: mọc lên thì chip "Ghim" ở đáy, ghim 1 ngay trên nó.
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
                var room = Mathf.Max(CHIP_HEIGHT, placement.MaxHeight - HEADER_HEIGHT - SPACING);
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
        private Rect SafeArea()
        {
            var rect = root.rect;
            var safe = HubScreen.SafeArea;
            var sx = rect.width / Mathf.Max(1f, Screen.width);
            var sy = rect.height / Mathf.Max(1f, Screen.height);
            var area = Rect.MinMaxRect(rect.xMin + safe.xMin * sx, rect.yMin + safe.yMin * sy,
                rect.xMin + safe.xMax * sx, rect.yMin + safe.yMax * sy);
            return area.width > 0f && area.height > 0f ? area : rect;
        }

        /// Bong bóng trong toạ độ canvas dock. Đi qua toạ độ màn hình nên không phụ thuộc thước của hai canvas.
        private bool TryBubbleRect(out Rect rect)
        {
            rect = default;
            if (!bubble || !bubble.gameObject.activeInHierarchy) return false;
            var canvas = bubble.GetComponentInParent<Canvas>();
            var camera = canvas && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            bubble.GetWorldCorners(corners);
            var min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            var max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, min, null, out var a) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(root, max, null, out var b)) return false;
            rect = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            return rect.width > 0f && rect.height > 0f;
        }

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
            if (dirty || chips.Count != Pins.Count || builtVersion != DebugRegistry.Version) Rebuild();
            if (index < 0 || index >= chips.Count) return false;
            Activate(chips[index]);
            return true;
        }

        /// Bấm một chip. Chạy qua đúng luồng của trang Lệnh (CommandsPage.RunNow: dòng kết quả, Gần đây, HidesHub); `.Confirms()` thì
        /// bấm hai lần như row (Arming). Ghim chết chỉ báo "chưa có trong cảnh này".
        internal void Activate(PinChip chip)
        {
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
                // Dock thu gọn (chạy bằng phím): không có chip để tô đỏ, nói bằng dòng kết quả.
                if (!chip.Rect) panel.ShowResult(Arming.PREFIX + Pins.LabelOf(chip.Name, chip.Pin.Arguments, chip.IsValue), true);
                return;
            }
            if (chip.Rect) FlashOverlay.Play(chip.Rect);
            CommandsPage.RunNow(panel, chip.Entry, values);
            chip.Shown = null;
            Refresh(chip);
        }

        private void Step(PinChip chip, int units)
        {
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
            PaintLabel(chip);
            FitLabel(chip);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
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
