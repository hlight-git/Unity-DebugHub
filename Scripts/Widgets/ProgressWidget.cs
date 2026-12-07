using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Thanh + "3 / 5", Block. max <= 0: thanh rỗng, chữ vẫn hiện. Đợt 2 (gửi ảnh/video) dùng cho tiến độ upload.
    public sealed class ProgressWidget : DebugWidget
    {
        private Func<(float value, float max)> get;
        private VisualElement fill;
        private Label text;

        /// Cặp số đang hiện: cùng cặp thì Update khỏi định dạng lại chữ (mỗi nhịp Live, plan 7.5). NaN = chưa hiện lần nào.
        private float shownValue = float.NaN;
        private float shownMax = float.NaN;

        public ProgressWidget(Func<(float value, float max)> get) => this.get = get;

        public override WidgetLayout Layout => WidgetLayout.Block;

        public override VisualElement Create()
        {
            var root = new VisualElement();
            root.AddToClassList("widget-progress");
            var track = new VisualElement();
            track.AddToClassList("widget-progress__track");
            fill = new VisualElement();
            fill.AddToClassList("widget-progress__fill");
            track.Add(fill);
            root.Add(track);
            root.Add(text = Ui.NewLabel("widget-progress__text"));
            return root;
        }

        internal override bool Adopts => true;

        internal override bool Adopt(DebugWidget fresh)
        {
            if (fresh is not ProgressWidget other) return false;
            get = other.get;
            return true;
        }

        internal override string Readout()
        {
            var (value, max) = get();
            return Pair(value, max);
        }

        public override void Update()
        {
            var (value, max) = get();
            var ratio = max > 0f ? Mathf.Clamp01(value / max) : 0f;
            fill.style.width = Length.Percent(ratio * 100f);
            if (value.Equals(shownValue) && max.Equals(shownMax)) return;
            shownValue = value;
            shownMax = max;
            text.text = Pair(value, max);
        }

        /// Số gọn cho chữ của widget: tối đa hai chữ số lẻ, dấu chấm bất kể locale máy.
        internal static string Number(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        private const string NUMBER_FORMAT = "0.##";
        private const string SEPARATOR = " / ";

        /// Bộ đệm của Pair (Update chạy trên main thread).
        private static readonly char[] PairBuffer = new char[96];

        /// `$"{Number(value)} / {Number(max)}"`, chỉ cấp phát chuỗi kết quả: hai số ghi thẳng vào bộ đệm (Update mỗi nhịp Live, plan 7.5).
        internal static string Pair(float value, float max)
        {
            var span = PairBuffer.AsSpan();
            if (!value.TryFormat(span, out var first, NUMBER_FORMAT, CultureInfo.InvariantCulture) ||
                first + SEPARATOR.Length > span.Length)
                return $"{Number(value)}{SEPARATOR}{Number(max)}";
            SEPARATOR.AsSpan().CopyTo(span.Slice(first));
            var at = first + SEPARATOR.Length;
            if (!max.TryFormat(span.Slice(at), out var second, NUMBER_FORMAT, CultureInfo.InvariantCulture))
                return $"{Number(value)}{SEPARATOR}{Number(max)}";
            return new string(PairBuffer, 0, at + second);
        }
    }
}
