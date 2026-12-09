using UnityEngine;
using UnityEngine.UIElements;
using PointerType = UnityEngine.UIElements.PointerType;

namespace Hlight.Debug.Hub
{
    /// ScrollView của UI Toolkit chỉ kéo-cuộn bằng chạm/bút; ScrollRect bản uGUI kéo được cả bằng chuột (Editor, bản
    /// Windows). Gắn vào contentViewport nên kéo thanh cuộn không lọt vào đây. Kéo quá ngưỡng thì giành pointer như
    /// ScrollView làm với chạm: nút đang bấm mất capture và tự huỷ cú bấm.
    /// Trên Editor, InputSystemUIInputModule gửi PointerMove đã-bấm TRƯỚC PointerDown của cú bấm mới. Vì thế mọi cú nhả
    /// phải xoá trạng thái bấm, kể cả nhả ngoài vùng cuộn hay nhả trên nút vừa chuyển trang: sót lại là move đó bị tính
    /// là kéo xa chỗ bấm cũ — giành pointer, nuốt cú bấm.
    /// Cảm giác là của ScrollRect bản uGUI: kéo lố biên thì giãn (RubberDelta), thả ra trôi theo đà, lố biên lò xo kéo
    /// về (LateUpdate). Hệ số lấy từ chính ScrollView (elasticity, scrollDecelerationRate) — chạm và chuột cùng một số.
    internal sealed class MouseDragScroll : PointerManipulator
    {
        /// Như FloatingBubble: pixelDragThreshold của EventSystem (10 px) trên canvas tham chiếu 1080.
        private const float DragThreshold = 20f;

        private readonly ScrollView view;
        private readonly EventCallback<PointerMoveEvent> onMove;
        private readonly EventCallback<PointerUpEvent> onUp;
        private VisualElement captor;
        private VisualElement root;
        private bool pressing;
        private bool dragging;
        private Vector2 anchor;
        private float anchorOffset;
        private IVisualElementScheduledItem tick;
        private float velocity;
        private float previous;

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
            target.RegisterCallback<AttachToPanelEvent>(OnAttach);
            target.RegisterCallback<DetachFromPanelEvent>(OnDetach);
            Watch(target.panel?.visualTree);
            tick ??= target.schedule.Execute(() => Step(Time.unscaledDeltaTime)).Every(0);
            tick.Pause();
        }

        protected override void UnregisterCallbacksFromTarget()
        {
            Unhook();
            Watch(null);
            tick.Pause();
            target.UnregisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
            target.UnregisterCallback(onMove, TrickleDown.TrickleDown);
            target.UnregisterCallback(onUp, TrickleDown.TrickleDown);
            target.UnregisterCallback<PointerCaptureEvent>(OnCapture);
            target.UnregisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
            target.UnregisterCallback<AttachToPanelEvent>(OnAttach);
            target.UnregisterCallback<DetachFromPanelEvent>(OnDetach);
        }

        private void OnAttach(AttachToPanelEvent e) => Watch(e.destinationPanel.visualTree);

        private void OnDetach(DetachFromPanelEvent e) => Watch(null);

        /// Nhả ngoài vùng cuộn (trên tiêu đề, ngoài hub) không đi qua target: nghe ở gốc panel, như ScrollView
        /// (OnRootPointerUp).
        private void Watch(VisualElement panelRoot)
        {
            root?.UnregisterCallback(onUp, TrickleDown.TrickleDown);
            root = panelRoot;
            root?.RegisterCallback(onUp, TrickleDown.TrickleDown);
        }

        /// Chạm/bút để ScrollView tự lo. Bấm trong ô nhập thì kéo là bôi chữ, như ô TMP bản uGUI. Phần tử hub-drag cũng
        /// vậy: kéo là việc của nó.
        private void OnDown(PointerDownEvent e)
        {
            if (e.pointerType != PointerType.mouse || !CanStartManipulation(e)) return;
            if (e.target is VisualElement hit && (hit.InTextInput() || OwnsDrag(hit))) return;
            pressing = true;
            dragging = false;
            anchor = e.position;
            // Bấm xuống là chặn đà đang trôi, như ScrollRect.
            velocity = 0f;
        }

        /// Phần tử tự kéo (slider, biểu đồ kéo ngang) gắn class hub-drag: cú bấm trong đó không thành kéo-cuộn (spec ⑥ §5). Row số ở
        /// Gọn chỉ gắn nó lúc đã quyết định tua (kéo ngang) — kéo dọc trên row đó vẫn cuộn trang.
        internal static bool OwnsDrag(VisualElement element)
        {
            for (; element != null; element = element.parent)
                if (element.ClassListContains("hub-drag")) return true;
            return false;
        }

        private void OnMove(PointerMoveEvent e)
        {
            if (!pressing || e.pointerType != PointerType.mouse) return;
            // Nhả chuột mà PointerUp không tới đây thì đi chuột không được thành kéo.
            if ((e.pressedButtons & 1) == 0)
            {
                pressing = false;
                return;
            }
            if (!dragging)
            {
                if (((Vector2)e.position - anchor).sqrMagnitude < DragThreshold * DragThreshold) return;
                // Phần tử tự kéo đã giành pointer giữa chừng (row số ở Gọn tua giá trị khi kéo ngang): cú kéo là của nó.
                if (captor != null && OwnsDrag(captor))
                {
                    pressing = false;
                    return;
                }
                // Neo lại ở chỗ vượt ngưỡng: nội dung không giật một đoạn bằng ngưỡng.
                dragging = true;
                anchor = e.position;
                anchorOffset = view.scrollOffset.y;
                previous = anchorOffset;
                target.CapturePointer(e.pointerId);
                tick.Resume();
            }
            view.scrollOffset = new Vector2(0f, Stretch(anchorOffset + anchor.y - e.position.y));
            e.StopPropagation();
        }

        /// Mọi cú nhả kết thúc cú bấm, và không bao giờ để target giữ pointer sau cú nhả.
        private void OnUp(PointerUpEvent e)
        {
            if (e.pointerType != PointerType.mouse) return;
            var wasDragging = dragging;
            pressing = false;
            dragging = false;
            if (target.HasPointerCapture(e.pointerId)) target.ReleasePointer(e.pointerId);
            if (wasDragging) e.StopPropagation();
        }

        /// Element đang giữ pointer nhận sự kiện một mình, tổ tiên không thấy (kể cả pha trickle). Nút con giữ pointer
        /// ngay lúc bấm thì móc vào chính nó — cách ScrollView làm với chạm (OnPointerCapture). Móc ở pha trickle để chạy
        /// trước handler của nút: bấm row chuyển trang là nút rời panel ngay trong cú nhả, callback sau đó không chạy.
        private void OnCapture(PointerCaptureEvent e)
        {
            if (e.target is not VisualElement element || element == target) return;
            Unhook();
            captor = element;
            captor.RegisterCallback(onMove, TrickleDown.TrickleDown);
            captor.RegisterCallback(onUp, TrickleDown.TrickleDown);
        }

        /// Capture-out của nút con nổi lên tới đây (cả lúc chính mình giành pointer): gỡ móc. Của target là kéo đã xong.
        private void OnCaptureOut(PointerCaptureOutEvent e)
        {
            Unhook();
            if (e.target != target) return;
            pressing = false;
            dragging = false;
        }

        /// Một nhịp LateUpdate của ScrollRect: đang kéo thì đo vận tốc; thả rồi thì để Settle lo. Đứng yên trong biên thì
        /// thôi chạy.
        private void Step(float dt)
        {
            if (dt <= 0f) return;
            var y = view.scrollOffset.y;
            if (dragging)
            {
                velocity = Mathf.Lerp(velocity, (y - previous) / dt, dt * 10f);
            }
            else
            {
                var max = view.MaxScroll();
                y = Settle(y, max, ref velocity, view.elasticity, view.scrollDecelerationRate, dt);
                view.scrollOffset = new Vector2(0f, y);
                if (velocity == 0f && y >= 0f && y <= max) tick.Pause();
            }
            previous = y;
        }

        /// Kéo lố biên: phần lố bị nén như RubberDelta của ScrollRect — càng kéo càng nặng, không quá một khung.
        private float Stretch(float y)
        {
            var inside = Mathf.Clamp(y, 0f, view.MaxScroll());
            var over = y - inside;
            if (over == 0f) return y;
            var size = view.contentViewport.layout.height;
            return inside + (1f - 1f / (Mathf.Abs(over) * 0.55f / size + 1f)) * size * Mathf.Sign(over);
        }

        /// Đã thả: lố biên thì lò xo SmoothDamp kéo về biên, trong biên thì trôi theo đà giảm dần — y như ScrollRect
        /// (vận tốc dưới 1 coi như dừng).
        internal static float Settle(float y, float max, ref float velocity, float elasticity, float deceleration, float dt)
        {
            var bound = Mathf.Clamp(y, 0f, max);
            if (y != bound)
            {
                y = Mathf.SmoothDamp(y, bound, ref velocity, elasticity, Mathf.Infinity, dt);
                if (Mathf.Abs(velocity) < 1f) velocity = 0f;
                // SmoothDamp chỉ tiệm cận: hết đà mà còn dưới nửa px thì chốt vào biên.
                return velocity == 0f && Mathf.Abs(y - bound) < 0.5f ? bound : y;
            }
            velocity *= Mathf.Pow(deceleration, dt);
            if (Mathf.Abs(velocity) < 1f) velocity = 0f;
            return y + velocity * dt;
        }

        private void Unhook()
        {
            if (captor == null) return;
            captor.UnregisterCallback(onMove, TrickleDown.TrickleDown);
            captor.UnregisterCallback(onUp, TrickleDown.TrickleDown);
            captor = null;
        }
    }
}
