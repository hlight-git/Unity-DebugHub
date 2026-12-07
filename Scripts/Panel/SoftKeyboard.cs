using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Bàn phím ảo (Android / iOS) với ô nhập UI Toolkit của hub. Hai việc mà TMP_InputField của bản uGUI tự làm, UI Toolkit thì không:
    ///
    /// 1. **Nút Xong = Enter.** TMP gọi onSubmit khi bàn phím báo <see cref="TouchScreenKeyboard.Status.Done"/>; UI Toolkit (6000.3,
    ///    TouchScreenTextEditorEventHandler) chỉ đóng bàn phím rồi Blur — Xong, Huỷ, chạm ra ngoài đều thành một FocusOut như nhau, và
    ///    nó bỏ tham chiếu bàn phím (<see cref="TextInputBaseField{T}.touchScreenKeyboard"/> = null) trước khi bắn FocusOut. Vì vậy đọc
    ///    trạng thái mỗi frame từ DebugHub.Update (<see cref="Tick"/>, chạy trước lượt cập nhật panel của UI Toolkit ở PreLateUpdate, nơi
    ///    nó thấy Xong và đóng bàn phím) và giữ tham chiếu bàn phím tới lúc rời ô; FocusOut quyết định bằng <see cref="Submits"/>.
    ///    Huỷ / chạm ra ngoài / không có bàn phím (Editor, desktop): không gọi gì — hành vi cũ giữ nguyên.
    /// 2. **Chữ gõ không bị bôi.** SelectAll của UI Toolkit đặt selectIndex = int.MaxValue (kẹp theo độ dài chữ lúc đọc). Ô vào bằng
    ///    selectAllOnFocus / selectAllOnMouseUp khi còn trống mang sẵn "chọn hết" đó; chữ từ bàn phím ảo tới bằng UpdateText (không dời
    ///    con trỏ như gõ phím thật) nên mỗi chữ mới đều nằm trong vùng chọn — cả ô nền ngọc. TMP thì đặt con trỏ cuối chữ. Ở đây: chữ đổi
    ///    lúc ô có bàn phím ảo thì con trỏ về cuối, không vùng chọn. Chọn hết lúc vào ô (như onFocusSelectAll của TMP) vẫn giữ.
    ///
    /// Gắn một lần mỗi ô qua <see cref="Attach"/> (Ui.OnSubmit gắn sẵn cho ô chốt-khi-rời-ô). Một lúc chỉ một ô giữ focus nên trạng thái là
    /// static. Không cấp phát mỗi frame: Tick là một phép so null khi không ô nào đang gõ.
    internal static class SoftKeyboard
    {
        /// Trạng thái bàn phím ảo của ô; null = ô không có bàn phím ảo (Editor, desktop, chưa mở). Mặc định đọc bàn phím UI Toolkit mở
        /// cho ô, và với ô đang gõ thì giữ tham chiếu tới lúc rời ô. Test thay hàm này để giả lập máy thật.
        internal static Func<TextField, TouchScreenKeyboard.Status?> Status = DeviceStatus;

        private static TextField current;
        private static TouchScreenKeyboard.Status? seen;
        private static TouchScreenKeyboard held;

        /// Ô đang gõ (đã FocusIn, chưa FocusOut) trong các ô đã gắn; null khi không có. Test đọc.
        internal static TextField Current => current;

        /// Gắn vào ô: theo dõi bàn phím ảo của ô, chữ từ bàn phím ảo không bị bôi; <paramref name="done"/> (có thể null) chạy khi ô rời
        /// focus vì nút Xong — như onSubmit của TMP (ô đối số: ▶, bảng lệnh: Enter). Ô chốt khi rời ô (Ui.OnSubmit) không cần
        /// <paramref name="done"/>: Xong cũng là rời ô.
        internal static void Attach(TextField field, Action done = null)
        {
            field.RegisterCallback<FocusInEvent>(_ =>
            {
                if (current == field) return;
                current = field;
                seen = null;
                held = null;
            });
            field.RegisterCallback<FocusOutEvent>(_ =>
            {
                if (current != field) return;
                var submit = Submits(seen, Status(field));
                current = null;
                seen = null;
                held = null;
                if (submit) done?.Invoke();
            });
            field.RegisterValueChangedCallback(_ =>
            {
                if (Status(field) == null) return;
                var end = field.value?.Length ?? 0;
                field.SelectRange(end, end);
            });
        }

        /// Một nhịp (DebugHub.Update): ghi trạng thái bàn phím của ô đang gõ trước khi UI Toolkit kịp đóng nó.
        internal static void Tick()
        {
            if (current == null) return;
            var status = Status(current);
            if (status != null) seen = status;
        }

        /// Ô rời focus có phải vì nút Xong không. <paramref name="seen"/>: trạng thái ghi được ở nhịp cuối khi ô còn focus (null = chưa
        /// thấy bàn phím nào); <paramref name="atFocusOut"/>: trạng thái của bàn phím đã giữ, đọc lúc FocusOut (UI Toolkit vừa đóng nó).
        /// Xong ghi được trước là chắc. Chưa ghi được (bàn phím đổi trạng thái giữa Update và lượt của UI Toolkit trong cùng frame) thì
        /// tin trạng thái lúc rời ô — trừ khi đã thấy Huỷ / mất focus trước đó.
        internal static bool Submits(TouchScreenKeyboard.Status? seen, TouchScreenKeyboard.Status? atFocusOut)
        {
            if (seen == TouchScreenKeyboard.Status.Done) return true;
            if (seen is TouchScreenKeyboard.Status.Canceled or TouchScreenKeyboard.Status.LostFocus) return false;
            return atFocusOut == TouchScreenKeyboard.Status.Done;
        }

        /// Quên ô đang gõ và đọc lại bàn phím thật (test dọn giữa các ca).
        internal static void Reset()
        {
            current = null;
            seen = null;
            held = null;
            Status = DeviceStatus;
        }

        private static TouchScreenKeyboard.Status? DeviceStatus(TextField field)
        {
            var keyboard = field.touchScreenKeyboard;
            if (field != current) return keyboard?.status;
            if (keyboard != null) held = keyboard;
            return held?.status;
        }
    }
}
