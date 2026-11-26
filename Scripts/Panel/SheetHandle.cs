using UnityEngine;
using UnityEngine.EventSystems;

namespace Hlight.Debug.Hub
{
    /// Tay nắm của ngăn kéo (<see cref="DebugHubPanel"/>, phần Sheet): kéo để đổi nấc, bấm để đổi Nửa ↔ Toàn. Chỉ chuyển sự kiện sang panel.
    internal sealed class SheetHandle : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal DebugHubPanel Panel;
        private bool dragging;

        /// Bị tắt giữa lúc kéo thì không nhận OnEndDrag: quên cú kéo, không thì bấm tay nắm bị bỏ qua tới cú kéo kế tiếp.
        private void OnDisable() => Forget();

        /// Quên cú kéo dở. Panel gọi lúc đóng (EditMode không gọi OnDisable).
        internal void Forget() => dragging = false;

        public void OnPointerClick(PointerEventData eventData)
        {
            // Một cú kéo cũng kết thúc bằng click nếu thả trên tay nắm: đã kéo thì không tính.
            if (dragging || eventData.dragging || !Panel) return;
            Panel.ToggleDetent();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!Panel) return;
            dragging = true;
            Panel.BeginSheetDrag();
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!Panel) return;
            Panel.DragSheet(ToLocal(eventData.delta));
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            dragging = false;
            if (Panel) Panel.EndSheetDrag();
        }

        /// Dịch chuyển màn hình (pixel) → toạ độ local của panel (đơn vị canvas).
        private Vector2 ToLocal(Vector2 screenDelta)
        {
            var canvas = GetComponentInParent<Canvas>();
            var scale = canvas ? Mathf.Max(canvas.rootCanvas.scaleFactor, 0.0001f) : 1f;
            return screenDelta / scale;
        }
    }
}
