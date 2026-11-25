using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Nút −/+ báo đè và nhả chuột/ngón tay cho <see cref="InlineControls"/>. Bước đầu chạy lúc đè chứ không lúc nhả, nên giữ
    /// lặp được; rời khỏi nút thì thôi lặp.
    internal sealed class StepButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public InlineControls Owner;
        public int Direction = 1;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            Owner.BeginHold(Direction, HubKeys.ShiftHeld(), Time.unscaledTime);
        }

        public void OnPointerUp(PointerEventData eventData) => Owner.EndHold();

        public void OnPointerExit(PointerEventData eventData) => Owner.EndHold();
    }
}
