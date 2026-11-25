using UnityEngine;
using UnityEngine.EventSystems;

namespace Hlight.Debug.Hub
{
    /// Tay nắm đầu một row trong mục Đã ghim: kéo lên / xuống để xếp lại thứ tự ghim (thứ tự này là số 1–9 trên dock). Kéo bắt
    /// đầu trên tay nắm thì không cuộn trang; kéo ở chỗ khác của row vẫn cuộn như thường.
    [DisallowMultipleComponent]
    internal sealed class PinGrip : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal DebugHubPanel Panel;
        internal int Index;

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (Panel) Panel.BeginPinDrag(Index);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (Panel) Panel.DragPin(eventData.position, eventData.pressEventCamera);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (Panel) Panel.EndPinDrag();
        }
    }
}
