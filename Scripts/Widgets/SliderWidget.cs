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
    /// Ghim lên dock: chip là ô đọc (số), chạm chip mở khay slider dùng chung của dock cạnh chip (SliderTray) — cùng `live`.
    public sealed class SliderWidget : DebugWidget
    {
        private Func<float> get;
        private Action<float> set;
        private float min;
        private float max;
        private bool live;
        private Slider slider;
        private SliderDrag drag;
        private Button number;
        private TextField field;

        public SliderWidget(Func<float> get, Action<float> set, float min, float max)
            : this(get, set, min, max, false)
        {
        }

        /// <param name="live">true: `set` liên tục trong lúc kéo thay vì một lần khi thả tay.</param>
        public SliderWidget(Func<float> get, Action<float> set, float min, float max, bool live)
        {
            this.get = get;
            this.set = set;
            this.min = min;
            this.max = max;
            this.live = live;
        }

        internal float Min => min;
        internal float Max => max;
        internal bool Live => live;
        internal float Read() => get();
        internal void Write(float value) => set(value);

        public override WidgetLayout Layout => WidgetLayout.Block;

        public override VisualElement Create()
        {
            var root = new VisualElement();
            root.AddToClassList("widget-slider");

            slider = new Slider(min, max);
            slider.AddToClassList("widget-slider__slider");
            slider.AddToClassList("hub-drag");
            drag = new SliderDrag(slider)
            {
                Live = () => live,
                Set = value => set(value),
                Preview = value => number.text = ProgressWidget.Number(value),
            };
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
            live = other.live;
            if (!Mathf.Approximately(slider.lowValue, min)) slider.lowValue = min;
            if (!Mathf.Approximately(slider.highValue, max)) slider.highValue = max;
            return true;
        }

        internal override string Readout() => ProgressWidget.Number(get());

        public override void Update()
        {
            if (drag.Dragging || field.Shown()) return;
            var value = get();
            drag.Show(value);
            number.text = ProgressWidget.Number(value);
        }

        private void Edit()
        {
            number.Show(false);
            field.Show(true);
            field.SetValueWithoutNotify(ProgressWidget.Number(drag.Committed));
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
            drag.Apply(value);
        }
    }
}
