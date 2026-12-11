using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Thanh kéo + số, Block. Mặc định kéo chỉ xem trước; `set` khi thả tay — một lần cho cả cú kéo, không mỗi frame (cho
    /// `set` tốn kém: dựng lại màn, đổi chất lượng…). `live: true` thì `set` mỗi lần giá trị đổi trong lúc kéo — cho `set` rẻ
    /// (gán một biến) mà người dùng cần thấy kết quả ngay khi kéo. Chạm vào số để gõ (kéo trên điện thoại khó chính xác). Nhịp
    /// Live không đè giá trị lúc đang kéo / đang gõ. Gắn class hub-drag: kéo-cuộn bằng chuột không giành cú kéo của nó. Chỉ
    /// float; giá trị nguyên thì làm tròn trong `set`.
    ///
    /// Ghim lên dock là chip số −/+ (giữ để lặp như chip số thường): mỗi bước <c>step</c>, mặc định 1% của [min, max].
    public sealed class SliderWidget : DebugWidget
    {
        private Func<float> get;
        private Action<float> set;
        private float min;
        private float max;
        private float step;
        private bool live;
        private Slider slider;
        private Button number;
        private TextField field;
        private bool dragging;
        private float committed;

        public SliderWidget(Func<float> get, Action<float> set, float min, float max)
            : this(get, set, min, max, 0f, false)
        {
        }

        /// <param name="step">Bước của −/+ trên chip ghim; ≤ 0 = 1% của [min, max].</param>
        /// <param name="live">true: `set` liên tục trong lúc kéo thay vì một lần khi thả tay.</param>
        public SliderWidget(Func<float> get, Action<float> set, float min, float max, float step, bool live = false)
        {
            this.get = get;
            this.set = set;
            this.min = min;
            this.max = max;
            this.step = step;
            this.live = live;
        }

        /// Bước của −/+ trên chip ghim, đã thay mặc định.
        internal float Step => step > 0f ? step : (max - min) / 100f;

        public override WidgetLayout Layout => WidgetLayout.Block;

        public override VisualElement Create()
        {
            var root = new VisualElement();
            root.AddToClassList("widget-slider");

            slider = new Slider(min, max);
            slider.AddToClassList("widget-slider__slider");
            slider.AddToClassList("hub-drag");
            slider.RegisterValueChangedCallback(e =>
            {
                number.text = ProgressWidget.Number(e.newValue);
                if (live && dragging) Apply(e.newValue);
            });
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
            step = other.step;
            live = other.live;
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
            Apply(slider.value);
        }

        /// `set` khi khác giá trị đã gửi gần nhất: kéo live gửi theo từng lần đổi, thả tay sau đó không gửi lại.
        private void Apply(float value)
        {
            if (Mathf.Approximately(value, committed)) return;
            committed = value;
            set(value);
        }

        internal override bool CanStep => true;

        /// −/+ của chip ghim: từ giá trị đang có (game có thể đã đổi nó), <paramref name="units"/> bước rồi bám lưới bước tính từ
        /// min (bấm từ 37,4 lên được 38, không 38,4), kẹp [min, max]. false khi không đổi (chạm biên, khoảng rỗng).
        internal override bool TryStep(int units, out string shown)
        {
            shown = null;
            var unit = Step;
            if (!(unit > 0f) || float.IsInfinity(unit)) return false;
            var current = get();
            var next = Mathf.Clamp(current + units * unit, min, max);
            next = Mathf.Clamp(min + Mathf.Round((next - min) / unit) * unit, min, max);
            if (Mathf.Approximately(next, current)) return false;
            set(next);
            shown = Readout();
            return true;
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
