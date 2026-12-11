using System;
using UnityEngine;
using UnityEngine.UIElements;
using PointerType = UnityEngine.UIElements.PointerType;

namespace Hlight.Debug.Hub
{
    /// Kéo ngăn ngoài tay nắm: tay nắm chỉ là một dải mỏng ở mép, phải chạm trúng mới kéo được. Gắn vào window của panel, nghe ở pha
    /// trickle (chạy trước nút, trước ScrollView), không giành gì lúc bấm — chạm vẫn là bấm. Chỉ khi ngón đã đi quá ngưỡng
    /// (<see cref="SheetGrip.THRESHOLD"/>, touch slop với chạm) theo đúng hướng thì giành pointer (nút đang bấm mất capture và tự huỷ cú
    /// bấm, như ScrollView làm) rồi kéo ngăn y như tay nắm: <see cref="SheetController.BeginDrag"/> / Drag / EndDrag.
    ///
    /// - **Header** (tiêu đề, tab, nút, dòng address; không tính ô nhập): kéo dọc trục của cạnh neo là kéo ngăn, mọi cạnh, mọi loại con
    ///   trỏ. Kéo ngang trên dải tab không phải của nó.
    /// - **Nội dung** (chỉ ngăn neo Dưới): danh sách đang ở đầu mà kéo xuống thì kéo ngăn xuống (Toàn → Nửa, Nửa → đóng) thay vì giãn
    ///   lố đầu danh sách. Kéo lên luôn là cuộn: Nửa màn là để vừa chơi vừa cuộn, không được biến mọi cú cuộn thành nới ngăn. Lúc còn
    ///   chưa rõ hướng thì nuốt cú di (ScrollView của UI Toolkit đã cuộn sau 10 đơn vị, trước touch slop): không giãn lố rồi giật về.
    ///
    /// Phần tử tự kéo (class hub-drag: slider, row số đang tua) và ô nhập (kéo là bôi chữ) không bao giờ thành kéo ngăn.
    internal sealed class SheetPull : PointerManipulator
    {
        private readonly SheetController sheet;
        private readonly VisualElement header;
        private readonly Func<ScrollView> content;
        private readonly VelocityTracker velocity = new();
        private readonly EventCallback<PointerMoveEvent> onMove;
        private readonly EventCallback<PointerUpEvent> onUp;
        private readonly EventCallback<PointerCancelEvent> onCancel;

        /// Nút con giữ pointer ngay lúc bấm: sự kiện chỉ tới nó, tổ tiên không thấy (kể cả pha trickle) — móc vào chính nó, như
        /// <see cref="MouseDragScroll"/>.
        private VisualElement captor;
        private VisualElement root;
        private int pointerId = -1;
        private bool fromContent;
        private bool pulling;
        private Vector2 start;
        private Vector2 last;

        internal SheetPull(SheetController owner, VisualElement header, Func<ScrollView> content)
        {
            sheet = owner;
            this.header = header;
            this.content = content;
            onMove = OnMove;
            onUp = OnUp;
            onCancel = OnCancel;
        }

        /// Đang kéo ngăn bằng cú này.
        internal bool Pulling => pulling;

        protected override void RegisterCallbacksOnTarget()
        {
            target.RegisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
            target.RegisterCallback(onMove, TrickleDown.TrickleDown);
            target.RegisterCallback(onUp, TrickleDown.TrickleDown);
            target.RegisterCallback(onCancel, TrickleDown.TrickleDown);
            // Trickle để móc vào nút con trước ScrollView (nó móc ở pha nổi): cú di tới tay mình trước, nuốt được trước khi nó cuộn.
            target.RegisterCallback<PointerCaptureEvent>(OnCapture, TrickleDown.TrickleDown);
            target.RegisterCallback<PointerCaptureEvent>(OnCapture);
            target.RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
            target.RegisterCallback<AttachToPanelEvent>(OnAttach);
            target.RegisterCallback<DetachFromPanelEvent>(OnDetach);
            Watch(target.panel?.visualTree);
        }

        protected override void UnregisterCallbacksFromTarget()
        {
            Forget();
            Watch(null);
            target.UnregisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
            target.UnregisterCallback(onMove, TrickleDown.TrickleDown);
            target.UnregisterCallback(onUp, TrickleDown.TrickleDown);
            target.UnregisterCallback(onCancel, TrickleDown.TrickleDown);
            target.UnregisterCallback<PointerCaptureEvent>(OnCapture, TrickleDown.TrickleDown);
            target.UnregisterCallback<PointerCaptureEvent>(OnCapture);
            target.UnregisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
            target.UnregisterCallback<AttachToPanelEvent>(OnAttach);
            target.UnregisterCallback<DetachFromPanelEvent>(OnDetach);
        }

        private void OnAttach(AttachToPanelEvent e) => Watch(e.destinationPanel.visualTree);

        private void OnDetach(DetachFromPanelEvent e) => Watch(null);

        /// Nhả ngoài window (ngoài hub, trên tay nắm) không đi qua target: nghe ở gốc panel, để cú bấm cũ không sót lại.
        private void Watch(VisualElement panelRoot)
        {
            root?.UnregisterCallback(onUp, TrickleDown.TrickleDown);
            root?.UnregisterCallback(onCancel, TrickleDown.TrickleDown);
            root = panelRoot;
            root?.RegisterCallback(onUp, TrickleDown.TrickleDown);
            root?.RegisterCallback(onCancel, TrickleDown.TrickleDown);
        }

        /// Quên cú bấm / kéo dở mà không đổi nấc (panel đóng giữa lúc kéo).
        internal void Forget()
        {
            pulling = false;
            Unhook();
            var id = pointerId;
            pointerId = -1;
            if (id >= 0 && target != null && target.HasPointerCapture(id)) target.ReleasePointer(id);
        }

        private void OnDown(PointerDownEvent e)
        {
            if (pulling || e.button != 0 || !e.isPrimary) return;
            Forget();
            if (e.target is not VisualElement hit || hit.InTextInput() || MouseDragScroll.OwnsDrag(hit)) return;
            if (Within(hit, header)) fromContent = false;
            else if (sheet.Edge == SheetEdge.Bottom && content() is { } view && Within(hit, view.contentViewport)
                     && view.scrollOffset.y <= 0.5f) fromContent = true;
            else return;
            pointerId = e.pointerId;
            start = last = e.position;
            velocity.Reset();
            velocity.Sample(start, Time.realtimeSinceStartup);
        }

        private void OnMove(PointerMoveEvent e)
        {
            if (e.pointerId != pointerId) return;
            Vector2 position = e.position;
            velocity.Sample(position, Time.realtimeSinceStartup);
            if (pulling)
            {
                sheet.Drag(position - last);
                last = position;
                e.StopImmediatePropagation();
                return;
            }
            // Nhả chuột mà PointerUp không tới đây: đi chuột không được thành kéo.
            if (e.pointerType == PointerType.mouse && (e.pressedButtons & 1) == 0)
            {
                Forget();
                return;
            }
            var moved = position - start;
            var spans = HubSheet.Spans(sheet.Edge);
            var along = spans ? moved.y : moved.x;
            var across = Mathf.Abs(spans ? moved.x : moved.y);
            var slop = Ui.Slop(target, e.pointerType, SheetGrip.THRESHOLD);
            if (fromContent)
            {
                // Neo Dưới: along > 0 là kéo xuống (về phía cạnh). Lên là cuộn; ngang rõ ràng là của row (tua số).
                if (along < -1f || (across >= slop && across > along))
                {
                    Forget();
                    return;
                }
                if (along >= slop) TakeOver(e, position);
                else e.StopImmediatePropagation();
                return;
            }
            if (Mathf.Abs(along) < slop && across < slop) return;
            if (Mathf.Abs(along) >= across) TakeOver(e, position);
            else Forget();
        }

        private void TakeOver(PointerMoveEvent e, Vector2 position)
        {
            pulling = true;
            Unhook();
            target.CapturePointer(pointerId);
            sheet.BeginDrag();
            // Đi theo ngón từ chỗ bấm (như tay nắm): ngăn không trễ một đoạn bằng ngưỡng.
            sheet.Drag(position - start);
            last = position;
            e.StopImmediatePropagation();
        }

        private void OnUp(PointerUpEvent e)
        {
            if (e.pointerId != pointerId) return;
            var pulled = pulling;
            var speed = velocity.VelocityAt(e.position, Time.realtimeSinceStartup);
            Forget();
            if (!pulled) return;
            sheet.EndDrag(speed);
            e.StopImmediatePropagation();
        }

        /// Hệ điều hành huỷ chạm (kéo thanh thông báo, cuộc gọi đến, app mất focus): không có PointerUp. Chưa qua ngưỡng mà không quên
        /// thì cú bấm cũ còn treo — ngón sau cùng id (touch id 0 được dùng lại) tính độ lệch từ điểm bấm cũ và có thể giành kéo ngăn.
        /// Đang kéo thì thả như nhấc tay (SheetController.EndDrag), không hất.
        private void OnCancel(PointerCancelEvent e)
        {
            if (e.pointerId != pointerId) return;
            var pulled = pulling;
            Forget();
            if (pulled) sheet.EndDrag();
        }

        private void OnCapture(PointerCaptureEvent e)
        {
            if (pulling || e.pointerId != pointerId || e.target is not VisualElement element) return;
            if (element == target || element == captor) return;
            Unhook();
            captor = element;
            captor.RegisterCallback(onMove, TrickleDown.TrickleDown);
            captor.RegisterCallback(onUp, TrickleDown.TrickleDown);
            captor.RegisterCallback(onCancel, TrickleDown.TrickleDown);
        }

        /// Nút con nhả pointer: gỡ móc (sự kiện lại đi qua target). Target mất pointer giữa cú kéo (element rời cây): thả như nhấc tay.
        private void OnCaptureOut(PointerCaptureOutEvent e)
        {
            if (e.target == captor)
            {
                Unhook();
                return;
            }
            if (e.target != target || !pulling || e.pointerId != pointerId) return;
            pulling = false;
            pointerId = -1;
            sheet.EndDrag();
        }

        private void Unhook()
        {
            if (captor == null) return;
            captor.UnregisterCallback(onMove, TrickleDown.TrickleDown);
            captor.UnregisterCallback(onUp, TrickleDown.TrickleDown);
            captor.UnregisterCallback(onCancel, TrickleDown.TrickleDown);
            captor = null;
        }

        /// <paramref name="element"/> là <paramref name="area"/> hoặc nằm trong nó. Đi theo cây thật (hierarchy.parent): parent của row
        /// trong ScrollView là chính ScrollView (cha logic), bỏ qua contentViewport.
        private static bool Within(VisualElement element, VisualElement area)
        {
            for (; element != null; element = element.hierarchy.parent)
                if (element == area) return true;
            return false;
        }
    }
}
