using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Cuộn chuột trên row = một bước; kéo ngang trên nhãn = tua giá trị (6 pixel một bước). Chỉ bật ở mật độ Gọn và trên row
    /// số (component tắt thì EventSystem bỏ qua, cuộn và kéo trang vẫn như thường). Kéo dọc, hoặc kéo bắt đầu trên điều khiển, được
    /// chuyển nguyên cho ScrollRect của trang — để không mất kéo-cuộn bằng chuột.
    [DisallowMultipleComponent]
    internal sealed class StepperGestures : MonoBehaviour, IScrollHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal const float PIXELS_PER_STEP = 6f;

        public InlineControls Controls;

        private bool scrubbing;
        private float carried;
        private ScrollRect forwardTo;

        public void OnScroll(PointerEventData eventData)
        {
            if (eventData.scrollDelta.y == 0f) return;
            Controls.StepBy((eventData.scrollDelta.y > 0f ? 1 : -1) * (HubKeys.ShiftHeld() ? 10 : 1));
            eventData.Use();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            var hit = eventData.pointerPressRaycast.gameObject;
            var onControls = hit && Controls.Group && hit.transform.IsChildOf(Controls.Group);
            scrubbing = !onControls && Mathf.Abs(eventData.delta.x) > Mathf.Abs(eventData.delta.y);
            carried = 0f;
            if (scrubbing) return;
            forwardTo = GetComponentInParent<ScrollRect>();
            if (forwardTo) forwardTo.OnBeginDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!scrubbing)
            {
                if (forwardTo) forwardTo.OnDrag(eventData);
                return;
            }
            Scrub(eventData.delta.x, HubKeys.ShiftHeld());
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!scrubbing && forwardTo) forwardTo.OnEndDrag(eventData);
            scrubbing = false;
            forwardTo = null;
        }

        /// Cộng dồn <paramref name="deltaX"/> pixel; đủ 6 là một bước (phần dư giữ cho lần sau).
        internal void Scrub(float deltaX, bool shift)
        {
            carried += deltaX;
            var steps = (int)(carried / PIXELS_PER_STEP);
            if (steps == 0) return;
            carried -= steps * PIXELS_PER_STEP;
            Controls.StepBy(steps * (shift ? 10 : 1));
        }
    }
}
