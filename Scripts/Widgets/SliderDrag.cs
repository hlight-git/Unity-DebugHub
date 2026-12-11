using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Cú kéo của một <see cref="Slider"/>, dùng chung cho row slider (SliderWidget) và khay slider của dock ghim (SliderTray): chỉ nút
    /// chính là kéo; `set` khi thả tay, hoặc mỗi lần đổi khi <see cref="Live"/>; không gửi lại giá trị đã gửi.
    internal sealed class SliderDrag
    {
        private readonly Slider slider;
        private float committed;

        /// Hỏi mỗi lần giá trị đổi lúc kéo: true thì `set` ngay.
        internal Func<bool> Live;

        internal Action<float> Set;

        /// Mỗi lần giá trị trên thanh đổi (kéo, chạm rãnh), kể cả khi chưa `set`: để chỗ hiện số theo tay.
        internal Action<float> Preview;

        internal bool Dragging { get; private set; }

        internal SliderDrag(Slider slider)
        {
            this.slider = slider;
            slider.RegisterValueChangedCallback(e =>
            {
                // Live: `set` trước, để chỗ hiện số đọc được giá trị game vừa nhận.
                if (Dragging && Live != null && Live()) Apply(e.newValue);
                Preview?.Invoke(e.newValue);
            });
            // Chỉ nút chính: Dragger của Slider chỉ nhận nút trái, nhấn nút phải / giữa không có cú kéo nào để thả — cờ bật thì Commit
            // sau đó `set` với giá trị chưa ai kéo.
            slider.RegisterCallback<PointerDownEvent>(e => { if (e.button == 0) Dragging = true; }, TrickleDown.TrickleDown);
            // Dragger của Slider giữ pointer: PointerUp chỉ tới đúng drag container, tổ tiên không thấy. Capture-out thì nổi lên — đủ cho
            // lúc mất pointer giữa chừng (vuốt back của Android).
            slider.Q(className: BaseSlider<float>.dragContainerUssClassName).RegisterCallback<PointerUpEvent>(_ => Commit());
            slider.RegisterCallback<PointerCaptureOutEvent>(_ => Commit());
        }

        /// Kết thúc cú kéo đang dở (thả tay, hoặc chỗ chứa thanh sắp đóng): `set` giá trị đang ở trên thanh.
        internal void Commit()
        {
            if (!Dragging) return;
            Dragging = false;
            Apply(slider.value);
        }

        /// Đặt thanh theo giá trị của game (không `set`), coi nó là giá trị đã gửi.
        internal void Show(float value)
        {
            committed = value;
            slider.SetValueWithoutNotify(value);
        }

        /// `set` khi khác giá trị đã gửi gần nhất.
        internal void Apply(float value)
        {
            if (Mathf.Approximately(value, committed)) return;
            committed = value;
            Set?.Invoke(value);
        }

        internal float Committed => committed;
    }
}
