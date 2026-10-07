using UnityEngine;
using UnityEngine.UIElements;
using PointerType = UnityEngine.UIElements.PointerType;

namespace Hlight.Debug.Hub
{
    /// ScrollView của UI Toolkit chỉ kéo-cuộn bằng chạm/bút; ScrollRect bản uGUI kéo được cả bằng chuột (Editor, bản
    /// Windows). Gắn vào contentViewport nên kéo thanh cuộn không lọt vào đây. Kéo quá ngưỡng thì giành pointer như
    /// ScrollView làm với chạm: nút đang bấm mất capture và tự huỷ cú bấm.
    /// ponytail: thả là dừng — không trôi theo đà, không kéo lố như chạm. Thêm khi có người thấy thiếu.
    internal sealed class MouseDragScroll : PointerManipulator
    {
        /// Như FloatingBubble: pixelDragThreshold của EventSystem (10 px) trên canvas tham chiếu 1080.
        private const float DragThreshold = 20f;

        private readonly ScrollView view;
        private readonly EventCallback<PointerMoveEvent> onMove;
        private readonly EventCallback<PointerUpEvent> onUp;
        private VisualElement captor;
        private bool pressing;
        private bool dragging;
        private Vector2 anchor;
        private float anchorOffset;

        internal MouseDragScroll(ScrollView view)
        {
            this.view = view;
            onMove = OnMove;
            onUp = OnUp;
            activators.Add(new ManipulatorActivationFilter { button = MouseButton.LeftMouse });
        }

        protected override void RegisterCallbacksOnTarget()
        {
            target.RegisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
            target.RegisterCallback(onMove, TrickleDown.TrickleDown);
            target.RegisterCallback(onUp, TrickleDown.TrickleDown);
            target.RegisterCallback<PointerCaptureEvent>(OnCapture);
            target.RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
        }

        protected override void UnregisterCallbacksFromTarget()
        {
            Unhook();
            target.UnregisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
            target.UnregisterCallback(onMove, TrickleDown.TrickleDown);
            target.UnregisterCallback(onUp, TrickleDown.TrickleDown);
            target.UnregisterCallback<PointerCaptureEvent>(OnCapture);
            target.UnregisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
        }

        /// Chạm/bút để ScrollView tự lo. Bấm trong ô nhập thì kéo là bôi chữ, như ô TMP bản uGUI.
        private void OnDown(PointerDownEvent e)
        {
            if (e.pointerType != PointerType.mouse || !CanStartManipulation(e)) return;
            if (e.target is VisualElement hit && hit.GetFirstOfType<TextField>() != null) return;
            pressing = true;
            dragging = false;
            anchor = e.position;
        }

        private void OnMove(PointerMoveEvent e)
        {
            if (!pressing || e.pointerType != PointerType.mouse) return;
            // Nhả chuột mà PointerUp không tới đây (nút con nuốt mất) thì đi chuột không được thành kéo.
            if ((e.pressedButtons & 1) == 0)
            {
                pressing = false;
                return;
            }
            if (!dragging)
            {
                if (((Vector2)e.position - anchor).sqrMagnitude < DragThreshold * DragThreshold) return;
                // Neo lại ở chỗ vượt ngưỡng: nội dung không giật một đoạn bằng ngưỡng.
                dragging = true;
                anchor = e.position;
                anchorOffset = view.scrollOffset.y;
                target.CapturePointer(e.pointerId);
            }
            view.ScrollClamped(anchorOffset + anchor.y - e.position.y);
            e.StopPropagation();
        }

        private void OnUp(PointerUpEvent e)
        {
            if (!pressing || e.pointerType != PointerType.mouse) return;
            pressing = false;
            if (!dragging) return;
            dragging = false;
            target.ReleasePointer(e.pointerId);
            e.StopPropagation();
        }

        /// Element đang giữ pointer nhận sự kiện một mình, tổ tiên không thấy (kể cả pha trickle). Nút con giữ pointer
        /// ngay lúc bấm thì móc vào chính nó để còn thấy chuột đi — cách ScrollView làm với chạm (OnPointerCapture).
        private void OnCapture(PointerCaptureEvent e)
        {
            if (e.target is not VisualElement element || element == target) return;
            Unhook();
            captor = element;
            captor.RegisterCallback(onMove);
            captor.RegisterCallback(onUp);
        }

        /// Capture-out của nút con nổi lên tới đây (cả lúc chính mình giành pointer): gỡ móc. Của target là kéo đã xong.
        private void OnCaptureOut(PointerCaptureOutEvent e)
        {
            Unhook();
            if (e.target != target) return;
            pressing = false;
            dragging = false;
        }

        private void Unhook()
        {
            if (captor == null) return;
            captor.UnregisterCallback(onMove);
            captor.UnregisterCallback(onUp);
            captor = null;
        }
    }
}
