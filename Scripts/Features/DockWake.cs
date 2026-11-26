using UnityEngine;
using UnityEngine.EventSystems;

namespace Hlight.Debug.Hub
{
    /// Gắn vào header và mọi chip của dock ghim: rê chuột / chạm vào là đánh thức dock khỏi trạng thái mờ khi rảnh (PinDock.Wake). Không
    /// nuốt sự kiện: chỉ báo cho dock, nút bấm chạy như thường — nên lần chạm đầu vào chip đang mờ vẫn bấm được.
    ///
    /// Phải gắn ở từng chip: PointerDown bị Button của chip nuốt, không nổi lên cha. Enter thì nổi lên cả cha của nút −/+.
    internal sealed class DockWake : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler
    {
        internal PinDock Owner;

        public void OnPointerEnter(PointerEventData eventData) { if (Owner) Owner.Wake(); }

        public void OnPointerDown(PointerEventData eventData) { if (Owner) Owner.Wake(); }
    }
}
