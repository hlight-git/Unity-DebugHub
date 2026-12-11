using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Lối tắt cho widget (spec ⑥ §2): bậc 1 là widget dựng sẵn, bậc 3 là Custom / Widget.
    public static partial class Node
    {
        /// Widget tự viết (lớp con DebugWidget), dùng lại nhiều chỗ.
        public static WidgetNode Widget(string label, Func<DebugWidget> widget, string description = null) =>
            new WidgetNode { Label = label, Description = description, Widget = widget };

        /// UI dùng một chỗ: create dựng một lần, update chạy mỗi nhịp. block = dải rộng dưới nhãn thay vì ô bên phải.
        public static WidgetNode Custom(string label, Func<VisualElement> create, Action<VisualElement> update = null,
            bool block = false, string description = null) =>
            Widget(label, () => new CustomWidget(create, update, block), description);

        /// Bậc 1: chấm màu + chữ ngắn. `get` trả Status.Good/Warn/Bad/Off("…").
        public static WidgetNode Status(string label, Func<Hlight.Debug.Hub.Status> get, string description = null) =>
            Widget(label, () => new StatusWidget(get), description);

        /// Bậc 1: thanh tiến độ + "value / max".
        public static WidgetNode Progress(string label, Func<(float value, float max)> get, string description = null) =>
            Widget(label, () => new ProgressWidget(get), description);

        /// Bậc 1: biểu đồ thanh ngang, mỗi mục (nhãn, số) một hàng; tối đa 12 hàng.
        public static WidgetNode Bars(string label, Func<IReadOnlyList<(string label, float value)>> get,
            string description = null) =>
            Widget(label, () => new BarsWidget(get), description);

        /// Bậc 1: thanh kéo trong [min, max]; `set` khi thả tay, chạm số để gõ. Ghim lên dock là chip −/+ (bước 1% khoảng).
        public static WidgetNode Slider(string label, Func<float> get, Action<float> set, float min, float max,
            string description = null) =>
            Widget(label, () => new SliderWidget(get, set, min, max), description);

        /// Bậc 1: thanh kéo trong [min, max]. <paramref name="step"/>: bước −/+ khi ghim lên dock (≤ 0 = 1% khoảng);
        /// <paramref name="live"/>: `set` liên tục trong lúc kéo (setter rẻ) thay vì một lần khi thả tay.
        public static WidgetNode Slider(string label, Func<float> get, Action<float> set, float min, float max, float step,
            bool live = false, string description = null) =>
            Widget(label, () => new SliderWidget(get, set, min, max, step, live), description);
    }
}
