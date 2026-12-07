using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Thanh kéo + số, Block. Kéo chỉ xem trước; `set` khi thả tay — một lần cho cả cú kéo, không mỗi frame. Chạm vào số
    /// để gõ (kéo trên điện thoại khó chính xác). Nhịp Live không đè giá trị lúc đang kéo / đang gõ. Gắn class hub-drag:
    /// kéo-cuộn bằng chuột không giành cú kéo của nó. Chỉ float; giá trị nguyên thì làm tròn trong `set`.
    public sealed class SliderWidget : DebugWidget
    {
        private Func<float> get;
        private Action<float> set;
        private float min;
        private float max;
        private Slider slider;
        private Button number;
        private TextField field;
        private bool dragging;
        private float committed;

        public SliderWidget(Func<float> get, Action<float> set, float min, float max)
        {
            this.get = get;
            this.set = set;
            this.min = min;
            this.max = max;
        }

        public override WidgetLayout Layout => WidgetLayout.Block;

        public override VisualElement Create()
        {
            var root = new VisualElement();
            root.AddToClassList("widget-slider");

            slider = new Slider(min, max);
            slider.AddToClassList("widget-slider__slider");
            slider.AddToClassList("hub-drag");
            slider.RegisterValueChangedCallback(e => number.text = ProgressWidget.Number(e.newValue));
            // Chỉ nút chính: Dragger của Slider chỉ nhận nút trái, nhấn nút phải / giữa không có cú kéo nào để thả — cờ bật
            // thì Commit sau đó `set` với giá trị chưa ai kéo.
            slider.RegisterCallback<PointerDownEvent>(e => { if (e.button == 0) dragging = true; }, TrickleDown.TrickleDown);
            // Dragger của Slider giữ pointer: PointerUp chỉ tới đúng drag container, tổ tiên không thấy. Capture-out thì
            // nổi lên — đủ cho lúc mất pointer giữa chừng (vuốt back của Android).
            slider.Q(className: BaseSlider<float>.dragContainerUssClassName).RegisterCallback<PointerUpEvent>(_ => Commit());
            slider.RegisterCallback<PointerCaptureOutEvent>(_ => Commit());
            root.Add(slider);

            number = Ui.NewButton("Number", "widget-slider__number", Edit);
            root.Add(number);

            field = new TextField { name = "Edit" };
            field.AddToClassList("widget-slider__field");
            field.keyboardType = TouchScreenKeyboardType.DecimalPad;
            field.Show(false);
            Ui.OnSubmit(field, Submit);
            root.Add(field);
            return root;
        }

        internal override bool Adopts => true;

        internal override bool Adopt(DebugWidget fresh)
        {
            if (fresh is not SliderWidget other) return false;
            get = other.get;
            set = other.set;
            min = other.min;
            max = other.max;
            if (!Mathf.Approximately(slider.lowValue, min)) slider.lowValue = min;
            if (!Mathf.Approximately(slider.highValue, max)) slider.highValue = max;
            return true;
        }

        internal override string Readout() => ProgressWidget.Number(get());

        public override void Update()
        {
            if (dragging || field.Shown()) return;
            committed = get();
            slider.SetValueWithoutNotify(committed);
            number.text = ProgressWidget.Number(committed);
        }

        private void Commit()
        {
            if (!dragging) return;
            dragging = false;
            if (Mathf.Approximately(slider.value, committed)) return;
            committed = slider.value;
            set(committed);
        }

        private void Edit()
        {
            number.Show(false);
            field.Show(true);
            field.SetValueWithoutNotify(ProgressWidget.Number(committed));
            field.Focus();
        }

        /// Ui.OnSubmit chốt cả Enter lẫn rời ô: lần sau thấy ô đã ẩn thì bỏ.
        private void Submit(string text)
        {
            if (!field.Shown()) return;
            field.Show(false);
            number.Show(true);
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) return;
            // "NaN" và "Infinity" parse được nhưng không phải giá trị: Clamp để NaN nguyên là NaN.
            if (float.IsNaN(value) || float.IsInfinity(value)) return;
            value = Mathf.Clamp(value, min, max);
            slider.SetValueWithoutNotify(value);
            number.text = ProgressWidget.Number(value);
            if (Mathf.Approximately(value, committed)) return;
            committed = value;
            set(value);
        }
    }
}
