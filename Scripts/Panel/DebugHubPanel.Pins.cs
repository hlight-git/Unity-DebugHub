using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Ghim trong panel: biểu tượng ghim cuối row (<see cref="RowPin"/>), giữ row (Thoáng) / chuột phải (cả hai mật độ) mở menu
    /// ghim (PinMenu), mục Đã ghim (tay nắm kéo để xếp, số 1–9 ở Gọn, ghim chết mờ và gạch ngang). Bộ ghim nằm ở <see cref="Pins"/>;
    /// dock trên màn game là PinDock.
    ///
    /// Ghim, tay nắm vá được tại chỗ như `…` (D3): dựng một lần mỗi row, lượt vá gán lại đích / số thứ tự; có ở lượt trước mà lượt này
    /// không gắn là cấu trúc đổi (Settle).
    public partial class DebugHubPanel
    {
        /// Giữ row chừng này giây (Thoáng) là mở menu ghim; con trỏ trượt quá chừng này đơn vị panel thì thôi (đang cuộn). Bản uGUI đo
        /// 8 px màn hình; ở Thoáng một đơn vị panel ≈ một pixel của màn tham chiếu 1080.
        internal const float LONG_PRESS_SECONDS = 0.45f;
        internal const float LONG_PRESS_SLOP = 8f;

        internal const string GRIP = "Grip";

        private DebugHubRow pressingRow;
        private int pressPointer = -1;
        private Vector2 pressStart;
        private float pressDue;
        private float pressScroll;

        /// Element đang giữ pointer của cú giữ row (nút chính, công tắc): lúc giữ chỉ nó nhận move / up, nên móc vào nó.
        private VisualElement pressHolder;
        private EventCallback<PointerMoveEvent> onPressMove;
        private EventCallback<PointerUpEvent> onHolderUp;
        private EventCallback<PointerCaptureOutEvent> onHolderOut;

        /// Row của mục Đã ghim theo thứ tự ghim, để kéo xếp tìm chỗ thả.
        private readonly List<DebugHubRow> pinRows = new();
        private readonly List<float> pinCenters = new();
        private int dragFrom = -1;
        private int dragTarget = -1;

        /// Đang kéo tay nắm một ghim (test đọc): chỗ sẽ thả, -1 khi không kéo.
        internal int PinDropTarget => dragTarget;

        /// HubDocument của panel: dock ghim dựng lớp của nó trong cùng một UIDocument.
        internal HubDocument Document => document;

        #region Gắn vào row

        /// Gắn ghim cho row vừa dựng (như AttachActions). CommandsPage gọi cho mọi row của lệnh đăng ký, dòng Gần đây và Đã ghim.
        internal void AttachPin(PinTarget target)
        {
            var row = lastRow;
            if (row == null || target == null) return;
            row.pinSeen = true;
            if (row.Pin == null)
            {
                // Row cũ chưa có ghim mà lượt này gắn: cấu trúc đổi.
                if (!row.fresh) patchFailed = true;
                // Row ô nhập (nhãn trên, ô dưới): ghim cạnh ô như `…`. Còn lại: cột cuối của row.
                var host = row.Inline == null && row.input != null ? row.input.parent : (VisualElement)row;
                row.Pin = new RowPin(row, host, pin =>
                {
                    if (pin.Target != null) TogglePin(pin.Target);
                });
                row.AddToClassList("row--has-pin");
                WatchPress(row);
            }
            row.Pin.Attach(target);
        }

        /// Row vừa dựng là ghim thứ <paramref name="index"/> của mục Đã ghim: tay nắm ở đầu row (trừ bộ ghim đặt sẵn — chỉ đọc), số 1–9
        /// trước nhãn ở Gọn (số của Alt+1–9).
        internal void AttachPinOrder(int index)
        {
            var row = lastRow;
            if (row == null) return;
            pinRows.Add(row);
            if (!Pins.ReadOnly)
            {
                row.gripSeen = true;
                if (row.grip == null)
                {
                    if (!row.fresh) patchFailed = true;
                    // Cả dải trái là vùng nắm, không chỉ nét chấm. Absolute, con cuối: nằm trên nút chính (rộng hết row) để nhận chạm.
                    row.grip = new VisualElement { name = GRIP };
                    row.grip.AddToClassList("row__grip");
                    // hub-drag: MouseDragScroll để cú kéo cho tay nắm.
                    row.grip.AddToClassList("hub-drag");
                    row.grip.Add(new DebugHubIcon(DebugHubIcon.Symbol.Grip));
                    row.gripHandle = new PinGrip(this);
                    row.grip.AddManipulator(row.gripHandle);
                    row.Add(row.grip);
                    row.AddToClassList("row--grip");
                }
                row.gripHandle.Index = index;
            }
            if (density != DebugHubDensity.Compact || index >= 9 || row.label == null) return;
            var badge = PinBadge(index);
            var text = row.label.text;
            if (text.StartsWith(badge, StringComparison.Ordinal)) return;
            // Nhãn + số ghép một lần cho mỗi cặp (nhãn, số): SetLabel trả nhãn ghép sẵn (cùng chuỗi) mỗi lượt, khỏi nối chuỗi mới mỗi nhịp.
            if (!ReferenceEquals(row.badgeBase, text) || !ReferenceEquals(row.badge, badge))
            {
                row.badgeBase = text;
                row.badge = badge;
                row.badgeText = badge + text;
            }
            row.label.text = row.badgeText;
        }

        private static readonly string[] pinBadges = new string[9];
        private static string pinBadgeMuted;

        /// Số thứ tự trước nhãn (Gọn): số của phím Alt+N ở bước bàn phím. Ghép sẵn 1–9, ghép lại khi theme đổi màu mờ.
        internal static string PinBadge(int index)
        {
            if (index < 0 || index >= pinBadges.Length) return $"<color={Palette.MUTED}><size=80%>{index + 1}</size></color>  ";
            if (!string.Equals(pinBadgeMuted, Palette.MUTED))
            {
                Array.Clear(pinBadges, 0, pinBadges.Length);
                pinBadgeMuted = Palette.MUTED;
            }
            return pinBadges[index] ??= $"<color={Palette.MUTED}><size=80%>{index + 1}</size></color>  ";
        }

        /// Ghim chết: nhãn mờ gạch ngang, dòng phụ "chưa có trong cảnh này". Bấm là báo lại ở dòng kết quả. Khoá là nhãn gốc (chữ
        /// hiện có markup). Tay nắm / biểu tượng ghim như mọi row của Đã ghim (AttachPin, AttachPinOrder).
        internal void AddDeadPin(string label, Action onClick)
        {
            var row = Acquire("deadpin", null, label, out var fresh);
            if (fresh) BuildClickable(row);
            // Khoá là nhãn nên chữ gạch ngang của row không đổi, trừ khi theme đổi màu mờ: ghép một lần (plan 7.5).
            if (row.deadText == null || !string.Equals(row.deadMuted, Palette.MUTED))
            {
                row.deadMuted = Palette.MUTED;
                row.deadText = $"<color={Palette.MUTED}><s>{label}</s></color>";
            }
            SetLabel(row, row.deadText, "chưa có trong cảnh này");
            row.onClick = onClick;
        }

        /// Quên row Đã ghim, cú giữ và cú kéo dở: trang sắp dựng lại / đóng.
        private void ForgetPinRows()
        {
            CancelLongPress();
            EndPinDragState();
            pinRows.Clear();
        }

        #endregion

        #region Ghim / bỏ ghim

        /// Bấm biểu tượng ghim: ghim / bỏ ghim đúng đối số của dòng lúc này.
        internal void TogglePin(PinTarget target)
        {
            var arguments = target.Arguments();
            if (arguments == null)
            {
                ShowResult($"{target.Name}: tham số chưa hợp lệ (hoặc là object), không ghim được.", true);
                return;
            }
            SetPinned(target, arguments, !Pins.Contains(target.Path, arguments));
        }

        /// Ghim / bỏ ghim một dòng lệnh rồi dựng lại trang (biểu tượng, mục Đã ghim). Ghim mới thì dock mở ra nếu đang thu gọn.
        internal void SetPinned(PinTarget target, string arguments, bool pin)
        {
            var label = Pins.LabelOf(target.Name, arguments, target.IsValue);
            if (pin)
            {
                if (!Pins.Add(target.Path, arguments)) return;
                PinDock.Collapsed = false;
                ShowResult($"Đã ghim \"{label}\"", false);
            }
            else
            {
                if (!Pins.Remove(target.Path, arguments)) return;
                ShowResult($"Đã bỏ ghim \"{label}\"", false);
            }
            Refresh();
        }

        /// Menu ghim của một dòng (giữ / chuột phải): Ghim / Bỏ ghim, Ghim preset, Copy dòng lệnh, Copy giá trị.
        internal void OpenPinMenu(PinTarget target)
        {
            if (target == null || !IsOpen) return;
            CancelLongPress();
            Push(PinMenu.For(target));
        }

        #endregion

        #region Giữ row, chuột phải

        /// Một lần mỗi row có ghim. Giữ (Thoáng, nút chính): hẹn <see cref="LONG_PRESS_SECONDS"/>; trượt quá
        /// <see cref="LONG_PRESS_SLOP"/>, nhả, mất pointer (vùng cuộn giành khi kéo), trang cuộn là thôi. Chuột phải (cả hai mật độ): nhả
        /// nút phải trên row là mở menu — nút chính chỉ nhận chuột trái nên cú phải không chạy row.
        private void WatchPress(DebugHubRow row)
        {
            onPressMove ??= OnPressMove;
            onHolderUp ??= OnHolderUp;
            onHolderOut ??= OnHolderOut;
            row.RegisterCallback<PointerDownEvent>(e => OnRowDown(row, e), TrickleDown.TrickleDown);
            row.RegisterCallback(onPressMove);
            row.RegisterCallback<PointerUpEvent>(e => OnRowUp(row, e));
            row.RegisterCallback<PointerCaptureEvent>(OnPressCaptured);
        }

        private void OnRowDown(DebugHubRow row, PointerDownEvent e)
        {
            if (e.button != 0 || density == DebugHubDensity.Compact || row.Pin?.Target == null) return;
            // Bấm trên chính biểu tượng ghim / tay nắm: việc của chúng.
            if (e.target is VisualElement hit && (row.Pin.Icon.Contains(hit) || (row.grip != null && row.grip.Contains(hit)))) return;
            CancelLongPress();
            pressingRow = row;
            pressPointer = e.pointerId;
            pressStart = e.position;
            pressDue = Clock() + LONG_PRESS_SECONDS;
            pressScroll = scroll.scrollOffset.y;
        }

        private void OnPressCaptured(PointerCaptureEvent e)
        {
            if (pressingRow == null || e.pointerId != pressPointer || e.target is not VisualElement held || held == pressHolder) return;
            UnhookHolder();
            pressHolder = held;
            held.RegisterCallback(onPressMove);
            held.RegisterCallback(onHolderUp);
            held.RegisterCallback(onHolderOut);
        }

        private void OnPressMove(PointerMoveEvent e)
        {
            if (pressingRow == null || e.pointerId != pressPointer) return;
            // Sàn LONG_PRESS_SLOP (chuột), trên điện thoại là touch slop 8 dp — ngón giữ yên vẫn rung quá 8 pixel.
            var slop = Ui.Slop(pressingRow, e.pointerType, LONG_PRESS_SLOP);
            if (((Vector2)e.position - pressStart).sqrMagnitude > slop * slop) CancelLongPress();
        }

        private void OnHolderUp(PointerUpEvent e)
        {
            if (e.pointerId == pressPointer) CancelLongPress();
        }

        private void OnHolderOut(PointerCaptureOutEvent e) => CancelLongPress();

        private void OnRowUp(DebugHubRow row, PointerUpEvent e)
        {
            if (e.button == 1 && row.Pin?.Target != null)
            {
                e.StopPropagation();
                OpenPinMenu(row.Pin.Target);
                return;
            }
            if (e.pointerId == pressPointer) CancelLongPress();
        }

        private void CancelLongPress()
        {
            UnhookHolder();
            pressingRow = null;
            pressPointer = -1;
        }

        private void UnhookHolder()
        {
            if (pressHolder == null) return;
            pressHolder.UnregisterCallback(onPressMove);
            pressHolder.UnregisterCallback(onHolderUp);
            pressHolder.UnregisterCallback(onHolderOut);
            pressHolder = null;
        }

        /// Đủ giờ mà con trỏ chưa trượt, trang chưa cuộn: mở menu. Trang dựng lại nên nút đang giữ rời panel — cú nhả sau đó không còn là
        /// một lần bấm row.
        private void TickLongPress(float now)
        {
            if (pressingRow == null) return;
            if (pressingRow.panel == null || Mathf.Abs(scroll.scrollOffset.y - pressScroll) > 0.5f)
            {
                CancelLongPress();
                return;
            }
            if (now < pressDue) return;
            var target = pressingRow.Pin?.Target;
            // Nhả pointer của nút đang giữ ngay (Clickable huỷ cú bấm ở CaptureOut): cú nhấc tay sau đó không chạy row, và panel không
            // giữ capture cho một element sắp rời cây.
            var captor = pressingRow.panel.GetCapturingElement(pressPointer) as VisualElement;
            var id = pressPointer;
            var row = pressingRow;
            CancelLongPress();
            if (captor != null && row.Contains(captor)) captor.ReleasePointer(id);
            if (target != null) OpenPinMenu(target);
        }

        #endregion

        #region Kéo xếp

        internal void BeginPinDrag(int index)
        {
            EndPinDragState();
            if (index < 0 || index >= pinRows.Count) return;
            dragFrom = dragTarget = index;
            PaintDrop(dragTarget, true);
        }

        /// Con trỏ đang ở <paramref name="position"/> (toạ độ panel): ghim sẽ thả vào chỗ của row Đã ghim gần nhất.
        internal void DragPin(Vector2 position)
        {
            if (dragFrom < 0) return;
            pinCenters.Clear();
            foreach (var row in pinRows) pinCenters.Add(row.panel == null ? float.NaN : row.worldBound.center.y);
            var target = PinDropIndex(position.y, pinCenters);
            if (target < 0 || target == dragTarget) return;
            PaintDrop(dragTarget, false);
            dragTarget = target;
            PaintDrop(dragTarget, true);
        }

        /// Thả tay nắm: dời ghim tới chỗ đang tô.
        internal void EndPinDrag()
        {
            var from = dragFrom;
            var to = dragTarget;
            EndPinDragState();
            if (from >= 0 && to >= 0 && from != to) MovePin(from, to);
        }

        /// Mất pointer giữa chừng (bị giành, row rời panel): bỏ cú kéo, không dời gì.
        internal void CancelPinDrag() => EndPinDragState();

        /// Row gần <paramref name="y"/> nhất (tâm row, cùng trục dọc). -1 khi không có row.
        internal static int PinDropIndex(float y, IReadOnlyList<float> centers)
        {
            var best = -1;
            var distance = float.PositiveInfinity;
            for (var i = 0; i < centers.Count; i++)
            {
                if (float.IsNaN(centers[i])) continue;
                var d = Mathf.Abs(centers[i] - y);
                if (d >= distance) continue;
                distance = d;
                best = i;
            }
            return best;
        }

        /// Dời ghim rồi dựng lại trang. Kéo tay nắm thả ra gọi cái này; Alt+↑/↓ ở bước bàn phím cũng gọi.
        internal void MovePin(int from, int to)
        {
            if (!Pins.Move(from, to)) return;
            var index = Mathf.Clamp(to, 0, Pins.Count - 1);
            var pin = Pins.All[index];
            ShowResult($"Đã xếp lại: \"{Pins.LabelOf(pin.Name, pin.Arguments, false)}\" là ghim {index + 1}", false);
            Refresh();
        }

        private void EndPinDragState()
        {
            PaintDrop(dragTarget, false);
            dragFrom = dragTarget = -1;
        }

        private void PaintDrop(int index, bool on)
        {
            if (index < 0 || index >= pinRows.Count) return;
            pinRows[index].EnableInClassList("row--drop", on);
        }

        #endregion
    }

    /// Tay nắm đầu một row trong mục Đã ghim: kéo lên / xuống để xếp lại thứ tự ghim (thứ tự này là số 1–9 trên dock). Giữ pointer từ
    /// lúc nhấn và chặn move ở chính nó (gắn trước nên chạy trước callback ScrollView móc vào phần tử đang giữ): kéo bắt đầu trên tay nắm
    /// không cuộn trang; kéo ở chỗ khác của row vẫn cuộn như thường.
    internal sealed class PinGrip : PointerManipulator
    {
        private readonly DebugHubPanel panel;
        private int pointer = -1;

        /// Số thứ tự của ghim ở row này (lượt vá gán lại).
        internal int Index;

        internal PinGrip(DebugHubPanel panel)
        {
            this.panel = panel;
            activators.Add(new ManipulatorActivationFilter { button = MouseButton.LeftMouse });
        }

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

        private void OnDown(PointerDownEvent e)
        {
            if (pointer >= 0 || !CanStartManipulation(e)) return;
            pointer = e.pointerId;
            target.CapturePointer(e.pointerId);
            panel.BeginPinDrag(Index);
            e.StopPropagation();
        }

        private void OnMove(PointerMoveEvent e)
        {
            if (e.pointerId != pointer) return;
            panel.DragPin(e.position);
            e.StopImmediatePropagation();
        }

        private void OnUp(PointerUpEvent e)
        {
            if (e.pointerId != pointer) return;
            pointer = -1;
            if (target.HasPointerCapture(e.pointerId)) target.ReleasePointer(e.pointerId);
            e.StopPropagation();
            // Sau cùng: thả = dời ghim + dựng lại trang, tay nắm này rời panel.
            panel.EndPinDrag();
        }

        private void OnCaptureOut(PointerCaptureOutEvent e)
        {
            if (pointer < 0) return;
            pointer = -1;
            panel.CancelPinDrag();
        }
    }
}
