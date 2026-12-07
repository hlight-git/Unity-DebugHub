using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Ngăn kéo (xem <see cref="HubSheet"/>): window neo vào một cạnh của vùng an toàn, rộng hết cạnh đó, sâu theo nấc — Nửa màn hoặc
    /// Toàn màn. Không còn nền tối: Nửa màn chạm ra ngoài xuyên xuống game, Toàn màn thì chẳng còn "ngoài". Tay nắm là một dải ở mép
    /// phía game: kéo để đổi nấc (kéo về sát cạnh = đóng, còn dock ghim cạnh bong bóng), bấm để đổi Nửa ↔ Toàn.
    ///
    /// Cỡ theo nấc đặt bằng phần trăm của vùng an toàn (Yoga tự tính, không phải đo cỡ màn hình ở đây); lúc kéo thì đặt số đơn vị
    /// panel. Vùng an toàn là element "Safe" có lề theo `HubScreen.SafeArea` tính bằng phần trăm màn hình: đúng cả khi panel vẽ vào
    /// RenderTexture, và không phụ thuộc hệ số cỡ của PanelSettings.
    ///
    /// Nửa màn giữ luật của "giữ mở khi chơi": lệnh đóng panel coi như ở lại (NodeRenderer, CommandsPage đọc <see cref="SheetHalf"/>);
    /// phím dòng chỉ ăn khi bàn phím thuộc panel (DebugHubPanel.Engaged).
    public partial class DebugHubPanel
    {
        /// Dải tay nắm, đơn vị panel: dày chừng này ở phía game của window.
        internal const float HANDLE_THICKNESS = 64f;

        /// Thả tay khi ngăn còn nông hơn chừng này phần của Nửa màn thì đóng.
        private const float CLOSE_FRACTION = 0.6f;

        private VisualElement safe;
        private VisualElement sheet;
        private VisualElement handle;
        private SheetGrip grip;

        /// Độ sâu của ngăn (dọc trục kéo, gồm cả dải tay nắm) trong lúc kéo; null = theo nấc.
        private float? dragExtent;

        /// Nấc mà trang đang hiện được dựng theo; null = chưa dựng. ApplySheet chỉ dựng lại khi khác.
        private bool? builtHalf;

        /// Esc / Back ở gốc tab đã hạ Toàn màn xuống Nửa màn trong lần mở này.
        private bool loweredByBack;

        /// Vùng an toàn và cỡ màn lúc xếp ngăn lần cuối: Update so mỗi frame, khác (xoay máy, ẩn / hiện status bar, đổi Game view)
        /// thì xếp lại.
        private Rect placedSafeArea;
        private Vector2Int placedScreen;

        /// Đang ở Nửa màn: cờ lưu theo máy, hoặc Esc vừa hạ Toàn → Nửa cho lần mở này (không ghi đè lựa chọn đã lưu; đóng là quên).
        internal bool SheetHalf => loweredByBack || HubSheet.Half;

        /// Cạnh đang neo (tính lại mỗi lần xếp chỗ, theo hướng của vùng an toàn).
        internal SheetEdge DockedEdge { get; private set; }

        /// Tay nắm (test).
        internal VisualElement Handle => handle;

        /// Số lần dựng trang — dựng lại hoặc vá (test đếm: đổi nấc chỉ dựng lại một lần).
        internal int Builds { get; private set; }

        /// Hạ Toàn → Nửa cho lần mở này, không lưu (Esc / Back ở gốc tab).
        internal void LowerForNow()
        {
            if (SheetHalf) return;
            var from = MotionStart();
            loweredByBack = true;
            ApplySheet();
            AnimateExtentFrom(from, 0f);
        }

        /// Đổi nấc: lưu, rồi áp ngay lên panel đang mở. DebugHub cũng nghe <see cref="HubSheet.Changed"/> (cho lệnh `hub.half`) và gọi
        /// <see cref="ApplySheet"/> — lần gọi sau thấy trang đã dựng theo nấc mới thì chỉ xếp lại chỗ.
        internal void SetDetent(DebugHubSheet value) => SetDetent(value, MotionStart(), 0f);

        /// Đổi nấc, rồi cho độ sâu chạy từ <paramref name="from"/> (độ sâu đang vẽ) tới nấc mới với vận tốc ban đầu
        /// <paramref name="velocity"/> (DebugHubPanel.Motion).
        private void SetDetent(DebugHubSheet value, float from, float velocity)
        {
            loweredByBack = false;
            HubSheet.Detent = value;
            ApplySheet();
            AnimateExtentFrom(from, velocity);
        }

        /// Độ sâu đang vẽ, làm điểm xuất phát của chuyển động (NaN = chưa có layout, không chạy).
        private float MotionStart()
        {
            if (!IsOpen || sheet == null) return float.NaN;
            if (motionExtent.HasValue) return motionExtent.Value;
            var rect = sheet.layout;
            return HubSheet.Spans(DockedEdge) ? rect.height : rect.width;
        }

        /// Bấm tay nắm / nút nấc ở header: Nửa ↔ Toàn.
        internal void ToggleDetent() => SetDetent(SheetHalf ? DebugHubSheet.Full : DebugHubSheet.Half);

        /// Nấc hoặc phía đổi khi panel mở: nấc khác thì làm mới trang đang xem (luật lệnh theo nấc; nút nấc ở header đổi màu), giữ
        /// stack và vị trí cuộn; chỉ đổi phía thì xếp lại chỗ.
        internal void ApplySheet()
        {
            if (!IsOpen) return;
            if (builtHalf != SheetHalf) Refresh();
            PlaceSheet();
        }

        /// Esc trong panel (HubKeyboard gọi): lùi một trang (menu `⋯`, menu ghim, trang sâu hơn), đóng ô tìm, rồi hạ một nấc: Toàn màn →
        /// Nửa màn → đóng (còn dock ghim cạnh bong bóng).
        internal void Back()
        {
            if (stack.Count > 1)
            {
                Pop();
                return;
            }
            if (stack.Count == 1 && stack.Peek().SearchOpen)
            {
                CloseSearch();
                return;
            }
            if (!SheetHalf)
            {
                LowerForNow();
                return;
            }
            Dismiss();
        }

        /// Vùng an toàn trong toạ độ của lớp phủ (đơn vị panel, gốc trên-trái, y xuống). Chưa layout lần nào thì rỗng.
        internal Rect DockArea()
        {
            if (safe == null) return Rect.zero;
            var rect = safe.layout;
            return float.IsNaN(rect.width) ? Rect.zero : rect;
        }

        /// Mép trên của ngăn Nửa màn neo Dưới (toạ độ thế giới của panel); null trong mọi trường hợp khác. Dòng kết quả không được
        /// nằm dưới mép này (DebugHubPanel.ShowReport).
        internal float? DockedTop()
        {
            if (!IsOpen || !SheetHalf || DockedEdge != SheetEdge.Bottom || sheet == null) return null;
            var top = sheet.worldBound.yMin;
            return float.IsNaN(top) ? null : top;
        }

        /// Độ sâu đầy đủ của ngăn ở nấc <paramref name="half"/> (gồm dải tay nắm), dọc trục kéo, đơn vị panel.
        private static float ExtentOf(Rect area, SheetEdge edge, bool half)
        {
            if (HubSheet.Spans(edge)) return half ? area.height * HubSheet.HALF_HEIGHT : area.height;
            if (!half) return area.width;
            return Mathf.Min(area.width, Mathf.Max(area.width * HubSheet.HALF_WIDTH, HubSheet.MIN_SIDE_WIDTH));
        }

        /// Hướng màn để chọn cạnh: theo vùng an toàn đã layout, chưa có thì theo vùng an toàn của màn hình (cùng tỉ lệ).
        private SheetEdge EdgeNow()
        {
            var area = DockArea();
            return HubSheet.EdgeOf(area.width > 0f && area.height > 0f ? area : HubScreen.SafeArea);
        }

        /// Xếp ngăn theo vùng an toàn, cạnh và nấc (hoặc độ sâu đang kéo). Mọi lần mở / dựng / đổi nấc / đổi phía / đổi vùng an toàn
        /// đều qua đây; chỉ gán style, Yoga lo phần còn lại ở lượt layout kế.
        private void PlaceSheet()
        {
            Build();
            PlaceSafeArea();
            DockedEdge = EdgeNow();
            var edge = DockedEdge;
            var spans = HubSheet.Spans(edge);
            var style = sheet.style;
            style.left = Pin(edge != SheetEdge.Right);
            style.right = Pin(edge != SheetEdge.Left);
            style.top = Pin(edge != SheetEdge.Bottom);
            style.bottom = Pin(edge != SheetEdge.Top);
            // Tay nắm luôn ở phía game: Dưới → trên window, Trên → dưới, Phải → trái, Trái → phải.
            style.flexDirection = edge switch
            {
                SheetEdge.Top => FlexDirection.ColumnReverse,
                SheetEdge.Right => FlexDirection.Row,
                SheetEdge.Left => FlexDirection.RowReverse,
                _ => FlexDirection.Column,
            };
            var half = SheetHalf;
            StyleLength depth;
            StyleLength min = StyleKeyword.Auto;
            StyleLength max = StyleKeyword.None;
            if (dragExtent.HasValue) depth = dragExtent.Value;
            else if (motionExtent.HasValue) depth = motionExtent.Value;
            else if (spans) depth = Length.Percent(half ? HubSheet.HALF_HEIGHT * 100f : 100f);
            else if (!half) depth = Length.Percent(100f);
            else
            {
                // Nửa màn cạnh bên: 46% bề ngang nhưng không hẹp hơn một row nhãn + điều khiển, và không quá cả vùng.
                depth = Length.Percent(HubSheet.HALF_WIDTH * 100f);
                min = HubSheet.MIN_SIDE_WIDTH;
                max = Length.Percent(100f);
            }
            if (spans)
            {
                style.width = StyleKeyword.Auto;
                style.minWidth = StyleKeyword.Auto;
                style.maxWidth = StyleKeyword.None;
                style.height = depth;
                style.minHeight = min;
                style.maxHeight = max;
            }
            else
            {
                style.height = StyleKeyword.Auto;
                style.minHeight = StyleKeyword.Auto;
                style.maxHeight = StyleKeyword.None;
                style.width = depth;
                style.minWidth = min;
                style.maxWidth = max;
            }
            sheet.EnableInClassList("hub-sheet--bottom", edge == SheetEdge.Bottom);
            sheet.EnableInClassList("hub-sheet--top", edge == SheetEdge.Top);
            sheet.EnableInClassList("hub-sheet--right", edge == SheetEdge.Right);
            sheet.EnableInClassList("hub-sheet--left", edge == SheetEdge.Left);
            handle.EnableInClassList("hub-handle--side", !spans);
        }

        /// Neo sát mép (0) hoặc để trống (auto).
        private static StyleLength Pin(bool pinned) => pinned ? new StyleLength(0f) : new StyleLength(StyleKeyword.Auto);

        /// Lề của "Safe" = phần màn ngoài vùng an toàn, phần trăm của màn (trái / phải theo bề ngang, trên / dưới theo chiều cao).
        private void PlaceSafeArea()
        {
            float width = Mathf.Max(1, HubScreen.Width), height = Mathf.Max(1, HubScreen.Height);
            var area = HubScreen.SafeArea;
            placedSafeArea = HubScreen.SafeArea;
            placedScreen = new Vector2Int(HubScreen.Width, HubScreen.Height);
            var style = safe.style;
            style.left = Length.Percent(area.xMin / width * 100f);
            style.right = Length.Percent((width - area.xMax) / width * 100f);
            // HubScreen.SafeArea gốc dưới-trái, panel gốc trên-trái.
            style.top = Length.Percent((height - area.yMax) / height * 100f);
            style.bottom = Length.Percent(area.yMin / height * 100f);
        }

        /// Update gọi mỗi frame lúc panel mở: hai phép so, xếp lại khi màn / vùng an toàn đổi.
        private void KeepSheetPlaced()
        {
            if (HubScreen.SafeArea == placedSafeArea && HubScreen.Width == placedScreen.x && HubScreen.Height == placedScreen.y) return;
            // Đích của chuyển động đo theo vùng cũ: bỏ, về thẳng nấc theo vùng mới.
            motionExtent = null;
            motionVelocity = 0f;
            PlaceSheet();
        }

        /// Dải tay nắm: cùng nền với ngăn, viên ở giữa. Kéo / bấm qua SheetGrip.
        private VisualElement BuildHandle()
        {
            handle = new VisualElement { name = "SheetHandle" };
            handle.AddToClassList("hub-handle");
            var pill = new VisualElement { name = "Pill", pickingMode = PickingMode.Ignore };
            pill.AddToClassList("hub-handle__pill");
            handle.Add(pill);
            grip = new SheetGrip(this);
            handle.AddManipulator(grip);
            return handle;
        }

        /// Quên cú kéo dở (đóng panel giữa lúc kéo: ×, HidesHub, ngón khác bấm Back).
        private void ForgetSheetDrag()
        {
            dragExtent = null;
            grip?.Forget();
        }

        #region Kéo

        /// Độ sâu của ngăn lúc này (gồm dải tay nắm), dọc trục kéo.
        private float CurrentExtent()
        {
            var rect = sheet.layout;
            var extent = HubSheet.Spans(DockedEdge) ? rect.height : rect.width;
            return float.IsNaN(extent) ? ExtentOf(DockArea(), DockedEdge, SheetHalf) : extent;
        }

        internal void BeginSheetDrag()
        {
            // Nắm lại giữa lúc ngăn đang chạy: bắt lấy đúng chỗ đang vẽ, thôi chạy; đang trượt vào / ra thì về chỗ.
            dragExtent = CurrentExtent();
            motionExtent = null;
            motionVelocity = 0f;
            if (slide.HasValue)
            {
                slide = null;
                slideVelocity = 0f;
                CancelClosing();
                sheet.style.translate = StyleKeyword.Null;
            }
        }

        /// <paramref name="delta"/>: dịch chuyển của con trỏ trong toạ độ panel (y xuống). Kéo về phía game là sâu thêm.
        internal void DragSheet(Vector2 delta)
        {
            dragExtent ??= CurrentExtent();
            var grow = GrowOf(DockedEdge, delta);
            // Kẹp ngay ở đây (không chỉ lúc vẽ): kéo quá Toàn màn rồi kéo ngược thì ngăn đi theo tay ngay.
            var area = DockArea();
            var full = HubSheet.Spans(DockedEdge) ? area.height : area.width;
            dragExtent = Mathf.Clamp(dragExtent.Value + grow, HANDLE_THICKNESS + 1f, Mathf.Max(HANDLE_THICKNESS + 1f, full));
            PlaceSheet();
        }

        /// Thả: chiếu điểm dừng = độ sâu lúc thả + vận tốc × <see cref="SHEET_PROJECTION"/> (hất nhanh là đi tiếp theo đà, như bong
        /// bóng). Điểm chiếu nông hơn <see cref="CLOSE_FRACTION"/> Nửa màn thì đóng (về dock ghim), còn lại về nấc gần nó nhất.
        /// <paramref name="velocity"/>: vận tốc con trỏ lúc nhấc tay, toạ độ panel (y xuống), đơn vị panel / giây.
        internal void EndSheetDrag(Vector2 velocity = default)
        {
            if (dragExtent == null) return;
            var extent = dragExtent.Value;
            dragExtent = null;
            var area = DockArea();
            var edge = EdgeNow();
            var half = ExtentOf(area, edge, true);
            var full = ExtentOf(area, edge, false);
            // Cú hất cực mạnh chiếu không quá một lần cả vùng (đơn vị panel tuỳ cỡ màn, nên kẹp theo vùng chứ không theo số cố định).
            var grow = Mathf.Clamp(GrowOf(edge, velocity), -full / SHEET_PROJECTION, full / SHEET_PROJECTION);
            var projected = extent + grow * SHEET_PROJECTION;
            if (projected < half * CLOSE_FRACTION)
            {
                // Trượt ra từ chỗ đang đứng: giữ độ sâu lúc thả (dragExtent) tới khi đóng hẳn — Close quên nó.
                if (SheetAnimates) dragExtent = extent;
                Dismiss();
                return;
            }
            var target = Mathf.Abs(projected - half) <= Mathf.Abs(projected - full) ? DebugHubSheet.Half : DebugHubSheet.Full;
            // Thả về đúng nấc đang có (kể cả nấc hạ tạm bằng Esc): chỉ chạy về chỗ.
            if ((target == DebugHubSheet.Half) == SheetHalf)
            {
                PlaceSheet();
                AnimateExtentFrom(extent, grow);
            }
            else SetDetent(target, extent, grow);
        }

        /// Thành phần "sâu thêm" của một vector trong toạ độ panel (y xuống), theo cạnh neo.
        private static float GrowOf(SheetEdge edge, Vector2 delta) => edge switch
        {
            SheetEdge.Bottom => -delta.y,
            SheetEdge.Top => delta.y,
            SheetEdge.Right => -delta.x,
            _ => delta.x,
        };

        #endregion

        /// Nút nấc ở header: chỉ ở gốc tab (cạnh `⋯`); accent khi đang Nửa màn.
        private void PaintKeep(bool shown)
        {
            keepButton.Show(shown);
            keepButton.EnableInClassList("hub-tool--on", SheetHalf);
        }
    }

    /// Tay nắm của ngăn kéo: bấm = đổi Nửa ↔ Toàn, kéo (quá <see cref="THRESHOLD"/> đơn vị panel dọc trục của cạnh) = đổi độ sâu, thả
    /// về nấc gần nhất. Giữ pointer suốt cú kéo; mất pointer giữa chừng (panel đóng, element rời cây) thì thả như nhấc tay.
    internal sealed class SheetGrip : PointerManipulator
    {
        /// Như ngưỡng kéo của EventSystem: run tay khi bấm không thành kéo.
        internal const float THRESHOLD = 12f;

        private readonly DebugHubPanel panel;
        private readonly VelocityTracker velocity = new();
        private int pointerId = -1;
        private Vector2 start;
        private Vector2 last;
        private bool dragging;

        internal SheetGrip(DebugHubPanel owner) => panel = owner;

        protected override void RegisterCallbacksOnTarget()
        {
            target.RegisterCallback<PointerDownEvent>(OnDown);
            target.RegisterCallback<PointerMoveEvent>(OnMove);
            target.RegisterCallback<PointerUpEvent>(OnUp);
            target.RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
        }

        protected override void UnregisterCallbacksFromTarget()
        {
            target.UnregisterCallback<PointerDownEvent>(OnDown);
            target.UnregisterCallback<PointerMoveEvent>(OnMove);
            target.UnregisterCallback<PointerUpEvent>(OnUp);
            target.UnregisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
        }

        /// Quên cú bấm / kéo dở mà không đổi nấc (panel đóng).
        internal void Forget()
        {
            dragging = false;
            var id = pointerId;
            pointerId = -1;
            if (id >= 0 && target != null && target.HasPointerCapture(id)) target.ReleasePointer(id);
        }

        private void OnDown(PointerDownEvent e)
        {
            if (pointerId >= 0 || e.button != 0) return;
            pointerId = e.pointerId;
            start = last = e.position;
            dragging = false;
            velocity.Reset();
            velocity.Sample(start, Time.realtimeSinceStartup);
            target.CapturePointer(pointerId);
            e.StopPropagation();
        }

        private void OnMove(PointerMoveEvent e)
        {
            if (e.pointerId != pointerId) return;
            Vector2 position = e.position;
            velocity.Sample(position, Time.realtimeSinceStartup);
            if (!dragging)
            {
                var moved = position - start;
                var along = HubSheet.Spans(panel.DockedEdge) ? Mathf.Abs(moved.y) : Mathf.Abs(moved.x);
                // Bấm tay nắm là đổi nấc: rung tay khi bấm (dưới touch slop 8 dp) không được thành kéo, cũng không được nuốt cú bấm.
                if (along < Ui.Slop(target, e.pointerType, THRESHOLD)) return;
                dragging = true;
                panel.BeginSheetDrag();
                last = start;
            }
            panel.DragSheet(position - last);
            last = position;
            e.StopPropagation();
        }

        private void OnUp(PointerUpEvent e)
        {
            if (e.pointerId != pointerId) return;
            var dragged = dragging;
            var speed = velocity.VelocityAt(e.position, Time.realtimeSinceStartup);
            Forget();
            if (dragged) panel.EndSheetDrag(speed);
            else panel.ToggleDetent();
            e.StopPropagation();
        }

        private void OnCaptureOut(PointerCaptureOutEvent e)
        {
            if (e.pointerId != pointerId) return;
            var dragged = dragging;
            dragging = false;
            pointerId = -1;
            if (dragged) panel.EndSheetDrag();
        }
    }
}
