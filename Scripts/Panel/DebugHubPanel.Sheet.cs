using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Ngăn kéo (xem <see cref="HubSheet"/>): window neo vào một cạnh của vùng an toàn, rộng hết cạnh đó, sâu theo nấc — Nửa màn hoặc
    /// Toàn màn. Không còn nền tối: Nửa màn chạm ra ngoài xuyên xuống game, Toàn màn thì chẳng còn "ngoài". Tay nắm là một dải ở mép
    /// phía game: kéo để đổi nấc (kéo về sát cạnh = đóng, còn dock ghim cạnh bong bóng), bấm để đổi Nửa ↔ Toàn.
    ///
    /// Nửa màn giữ luật của "giữ mở khi chơi" cũ: lệnh đóng panel coi như ở lại, phím dòng chỉ ăn khi bàn phím thuộc panel
    /// (<see cref="Engaged"/>), dòng kết quả đứng trên mép ngăn (<see cref="DockedTop"/>).
    public partial class DebugHubPanel
    {
        /// Dải tay nắm, đơn vị canvas: dày chừng này ở phía game của window, lấn vào dưới window chừng kia để hai mảnh liền một khối.
        internal const float HANDLE_THICKNESS = 64f;
        private const float HANDLE_OVERLAP = 40f;
        private const float PILL_LENGTH = 132f;
        private const float PILL_THICKNESS = 14f;

        /// Thả tay khi ngăn còn nông hơn chừng này phần của Nửa màn thì đóng.
        private const float CLOSE_FRACTION = 0.6f;

        private static readonly Color PillColor = new(0.20f, 0.27f, 0.37f, 1f);

        private Button keepButton;
        private DebugHubIcon keepIcon;
        private Color keepOffColor;
        private readonly Vector3[] dockCorners = new Vector3[4];
        private RectTransform handle;

        /// Độ sâu của ngăn (dọc trục kéo, gồm cả dải tay nắm) trong lúc kéo; null = theo nấc.
        private float? dragExtent;

        /// Nấc mà trang đang hiện được dựng theo; null = chưa dựng. ApplySheet chỉ dựng lại khi khác.
        private bool? builtHalf;

        /// Đang ở Nửa màn: cờ lưu theo máy, hoặc Esc vừa hạ Toàn → Nửa cho lần mở này (không ghi đè lựa chọn đã lưu; đóng là quên).
        internal bool SheetHalf => loweredByBack || HubSheet.Half;

        /// Esc / Back ở gốc tab đã hạ Toàn màn xuống Nửa màn trong lần mở này.
        private bool loweredByBack;

        /// Hạ Toàn → Nửa cho lần mở này, không lưu (Esc / Back ở gốc tab).
        internal void LowerForNow()
        {
            if (SheetHalf) return;
            loweredByBack = true;
            ApplySheet();
        }

        /// Cạnh đang neo (tính lại mỗi lần xếp chỗ, theo hướng của vùng an toàn).
        internal SheetEdge DockedEdge { get; private set; }

        /// Tay nắm (test).
        internal RectTransform Handle => handle;

        /// Đổi nấc: lưu, rồi áp ngay lên panel đang mở. DebugHub cũng nghe <see cref="HubSheet.Changed"/> (cho lệnh `hub.half`) và gọi
        /// <see cref="ApplySheet"/> — lần gọi sau thấy trang đã dựng theo nấc mới thì chỉ xếp lại chỗ.
        internal void SetDetent(DebugHubSheet value)
        {
            loweredByBack = false;
            HubSheet.Detent = value;
            ApplySheet();
        }

        /// Nấc hoặc phía đổi khi panel mở: nấc khác thì dựng lại trang đang xem (luật lệnh và phím theo nấc), giữ stack và vị trí cuộn;
        /// chỉ đổi phía thì xếp lại chỗ.
        internal void ApplySheet()
        {
            if (!IsOpen) return;
            if (builtHalf != SheetHalf)
            {
                Refresh();
                return;
            }
            var position = scrollRect.verticalNormalizedPosition;
            FitWindowToContent();
            RestoreScroll(position);
        }

        /// Nền tối không còn dùng (ngăn kéo không có "ngoài" để bấm đóng); giữ cho prefab / scene cũ có nút đó.
        internal void BackgroundClicked()
        {
        }

        /// Mép trên của ngăn khi Nửa màn neo Dưới, trong toạ độ local của <paramref name="space"/>; null trong mọi trường hợp khác.
        /// Dòng kết quả không được nằm dưới mép này (bị ngăn che).
        internal float? DockedTop(RectTransform space)
        {
            if (!IsOpen || !SheetHalf || DockedEdge != SheetEdge.Bottom || !space) return null;
            (handle ? handle : window).GetWorldCorners(dockCorners);
            return space.InverseTransformPoint(dockCorners[1]).y;
        }

        /// Vùng an toàn của panel, toạ độ local của nó. Chưa nằm dưới canvas (EditMode) thì dùng cỡ màn hình.
        internal Rect DockArea()
        {
            var root = (RectTransform)transform;
            if (root.rect.height > 0f) return HubScreen.SafeAreaIn(root);
            var canvas = window.GetComponentInParent<Canvas>();
            var scale = Mathf.Max(canvas ? canvas.scaleFactor : 1f, 0.0001f);
            return new Rect(0f, 0f, Screen.width / scale, Screen.height / scale);
        }

        /// Độ sâu đầy đủ của ngăn ở nấc <paramref name="half"/> (gồm dải tay nắm), dọc trục kéo.
        private float ExtentOf(Rect area, SheetEdge edge, bool half)
        {
            if (HubSheet.Spans(edge)) return half ? area.height * HubSheet.HALF_HEIGHT : area.height;
            if (!half) return area.width;
            return Mathf.Min(area.width, Mathf.Max(area.width * HubSheet.HALF_WIDTH, HubSheet.MIN_SIDE_WIDTH));
        }

        /// Ngăn và window trong toạ độ local của panel: ngăn neo cạnh <see cref="DockedEdge"/>, window là ngăn trừ dải tay nắm ở phía game.
        private void SheetRects(out Rect sheet, out Rect body)
        {
            var area = DockArea();
            DockedEdge = HubSheet.EdgeOf(area);
            var full = HubSheet.Spans(DockedEdge) ? area.height : area.width;
            var extent = Mathf.Clamp(dragExtent ?? ExtentOf(area, DockedEdge, SheetHalf), HANDLE_THICKNESS + 1f, full);
            sheet = DockedEdge switch
            {
                SheetEdge.Top => new Rect(area.xMin, area.yMax - extent, area.width, extent),
                SheetEdge.Right => new Rect(area.xMax - extent, area.yMin, extent, area.height),
                SheetEdge.Left => new Rect(area.xMin, area.yMin, extent, area.height),
                _ => new Rect(area.xMin, area.yMin, area.width, extent),
            };
            body = sheet;
            switch (DockedEdge)
            {
                case SheetEdge.Bottom: body.yMax -= HANDLE_THICKNESS; break;
                case SheetEdge.Top: body.yMin += HANDLE_THICKNESS; break;
                case SheetEdge.Right: body.xMin += HANDLE_THICKNESS; break;
                case SheetEdge.Left: body.xMax -= HANDLE_THICKNESS; break;
            }
        }

        /// Cỡ window ở nấc và cạnh lúc này (lưới hai cột quyết theo bề ngang này trước khi dựng trang).
        internal Vector2 PlannedWindowSize()
        {
            SheetRects(out _, out var body);
            return body.size;
        }

        /// Xếp window và tay nắm theo nấc / cạnh. Nội dung (row, header) theo window qua anchor.
        private void DockSheet()
        {
            if (backgroundButton && backgroundButton.gameObject.activeSelf) backgroundButton.gameObject.SetActive(false);
            EnsureHandle();
            SheetRects(out var sheet, out var body);
            var root = (RectTransform)transform;
            Place(window, body, root);

            var strip = sheet;
            switch (DockedEdge)
            {
                case SheetEdge.Bottom: strip.yMin = body.yMax - HANDLE_OVERLAP; break;
                case SheetEdge.Top: strip.yMax = body.yMin + HANDLE_OVERLAP; break;
                case SheetEdge.Right: strip.xMax = body.xMin + HANDLE_OVERLAP; break;
                case SheetEdge.Left: strip.xMin = body.xMax - HANDLE_OVERLAP; break;
            }
            Place(handle, strip, root);
            // Viên tay nắm nằm giữa phần dải lộ ra ngoài window.
            var pill = (RectTransform)handle.GetChild(0);
            var spans = HubSheet.Spans(DockedEdge);
            pill.anchorMin = pill.anchorMax = DockedEdge switch
            {
                SheetEdge.Bottom => new Vector2(0.5f, 1f),
                SheetEdge.Top => new Vector2(0.5f, 0f),
                SheetEdge.Right => new Vector2(0f, 0.5f),
                _ => new Vector2(1f, 0.5f),
            };
            pill.pivot = new Vector2(0.5f, 0.5f);
            pill.sizeDelta = spans ? new Vector2(PILL_LENGTH, PILL_THICKNESS) : new Vector2(PILL_THICKNESS, PILL_LENGTH);
            // Phần lộ ra dày HANDLE_THICKNESS tính từ mép ngoài của dải; viên nằm giữa phần đó.
            var inward = HANDLE_THICKNESS * 0.5f;
            pill.anchoredPosition = DockedEdge switch
            {
                SheetEdge.Bottom => new Vector2(0f, -inward),
                SheetEdge.Top => new Vector2(0f, inward),
                SheetEdge.Right => new Vector2(inward, 0f),
                _ => new Vector2(-inward, 0f),
            };
        }

        private static void Place(RectTransform rect, Rect at, RectTransform root)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.sizeDelta = at.size;
            rect.anchoredPosition = at.position - root.rect.min;
        }

        /// Dải tay nắm: cùng nền với window, nằm **sau** window (window phủ phần lấn), viên ở giữa phần lộ ra.
        private void EnsureHandle()
        {
            if (handle) return;
            var go = new GameObject("SheetHandle", typeof(RectTransform), typeof(Image), typeof(SheetHandle));
            handle = (RectTransform)go.transform;
            handle.SetParent(transform, false);
            handle.SetSiblingIndex(window.GetSiblingIndex());
            var background = go.GetComponent<Image>();
            if (window.TryGetComponent<Image>(out var windowImage))
            {
                background.sprite = windowImage.sprite;
                background.type = windowImage.type;
                background.color = windowImage.color;
                background.pixelsPerUnitMultiplier = windowImage.pixelsPerUnitMultiplier;
            }
            go.GetComponent<SheetHandle>().Panel = this;

            var pill = new GameObject("Pill", typeof(RectTransform), typeof(Image));
            pill.transform.SetParent(handle, false);
            var image = pill.GetComponent<Image>();
            image.sprite = background.sprite;
            image.type = Image.Type.Sliced;
            image.color = PillColor;
            image.raycastTarget = false;
        }

        #region Kéo

        /// Độ sâu của ngăn lúc này (gồm dải tay nắm), dọc trục kéo.
        private float CurrentExtent()
        {
            SheetRects(out var sheet, out _);
            return HubSheet.Spans(DockedEdge) ? sheet.height : sheet.width;
        }

        internal void BeginSheetDrag() => dragExtent = CurrentExtent();

        /// <paramref name="delta"/>: dịch chuyển của con trỏ trong toạ độ local của panel. Kéo về phía game là sâu thêm.
        internal void DragSheet(Vector2 delta)
        {
            dragExtent ??= CurrentExtent();
            var grow = DockedEdge switch
            {
                SheetEdge.Bottom => delta.y,
                SheetEdge.Top => -delta.y,
                SheetEdge.Right => -delta.x,
                _ => delta.x,
            };
            // Kẹp ngay ở đây (không chỉ lúc vẽ): kéo quá Toàn màn rồi kéo ngược thì ngăn đi theo tay ngay.
            var area = DockArea();
            var full = HubSheet.Spans(DockedEdge) ? area.height : area.width;
            dragExtent = Mathf.Clamp(dragExtent.Value + grow, HANDLE_THICKNESS + 1f, full);
            DockSheet();
        }

        /// Thả: nông hơn <see cref="CLOSE_FRACTION"/> Nửa màn thì đóng (về dock ghim), còn lại về nấc gần nhất.
        internal void EndSheetDrag()
        {
            if (dragExtent == null) return;
            var extent = dragExtent.Value;
            dragExtent = null;
            var area = DockArea();
            var edge = HubSheet.EdgeOf(area);
            var half = ExtentOf(area, edge, true);
            var full = ExtentOf(area, edge, false);
            if (extent < half * CLOSE_FRACTION)
            {
                Close();
                return;
            }
            var target = Mathf.Abs(extent - half) <= Mathf.Abs(extent - full) ? DebugHubSheet.Half : DebugHubSheet.Full;
            if (target == HubSheet.Detent) ApplySheet();
            else SetDetent(target);
        }

        /// Bấm tay nắm: Nửa ↔ Toàn.
        internal void ToggleDetent() => SetDetent(SheetHalf ? DebugHubSheet.Full : DebugHubSheet.Half);

        /// Panel tắt giữa lúc đang kéo (×, Back bằng ngón khác, HidesHub): EventSystem không gửi OnEndDrag cho object đã tắt.
        private void OnDisable() => dragExtent = null;

        #endregion

        /// Nút ở header cạnh `⋯`: nhân bản từ nút `⋯` (cùng nền, cỡ, vùng bấm), icon cửa sổ nửa dưới; sáng khi đang Nửa màn.
        private void EnsureKeepButton()
        {
            if (keepButton) return;
            keepButton = Instantiate(moreButton, moreButton.transform.parent, false);
            keepButton.name = "Detent";
            keepButton.transform.SetSiblingIndex(moreButton.transform.GetSiblingIndex());
            keepIcon = keepButton.GetComponentInChildren<DebugHubIcon>(true);
            keepIcon.symbol = DebugHubIcon.Symbol.Keep;
            // Toàn màn: mờ như chữ phụ. Màu chữ của header (gần trắng) trên một icon nửa đặc là thứ chói nhất header, trong khi nó chỉ là
            // nút phụ; Nửa màn vẫn sáng ngọc.
            keepOffColor = Palette.MutedColor;
            keepButton.onClick.RemoveAllListeners();
            keepButton.onClick.AddListener(ToggleDetent);
        }

        /// Chỉ ở gốc tab (cạnh `⋯`); accent khi đang Nửa màn.
        private void PaintKeep(bool shown)
        {
            keepButton.gameObject.SetActive(shown);
            if (shown) keepIcon.color = SheetHalf ? Palette.Accent : keepOffColor;
        }

        /// Chép bộ ghim vào clipboard, mỗi ghim một dòng (xem <see cref="Pins.Export"/>). Hiện dòng kết quả bất kể cài đặt: người dùng vừa xin.
        internal void CopyPinSet()
        {
            if (Pins.Count == 0)
            {
                ShowReport("Chưa ghim gì để copy.", true);
                return;
            }
            HubClipboard.Text = Pins.Export();
            ShowReport($"Đã copy {Pins.Count} ghim", false);
            Refresh();
        }

        /// Dán bộ ghim từ clipboard: thêm vào cuối bộ hiện có (không thay), bỏ dòng không đọc được và dòng đã có.
        internal void PastePinSet()
        {
            var text = HubClipboard.Text;
            if (string.IsNullOrWhiteSpace(text))
            {
                ShowReport("Clipboard trống, không có ghim nào để dán.", true);
                return;
            }
            var lines = 0;
            foreach (var line in text.Split('\n'))
            {
                if (line.Trim().Length > 0) lines++;
            }
            var added = Pins.Import(text, false, out var skipped);
            if (lines - skipped <= 0)
            {
                ShowReport("Clipboard không có dòng ghim hợp lệ.", true);
                return;
            }
            ShowReport($"Đã thêm {added} ghim, bỏ {skipped} dòng", false);
            Refresh();
        }
    }
}
