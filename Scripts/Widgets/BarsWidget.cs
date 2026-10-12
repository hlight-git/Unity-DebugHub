using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Mỗi mục một hàng: nhãn / thanh ngang / số, tỉ lệ theo số lớn nhất (thanh ngang đọc dễ hơn cột đứng trên màn dọc).
    /// Block. Tối đa 12 hàng, dư thì "… còn N". Số âm coi như 0. Hàng giữ lại qua các nhịp (ít mục thì ẩn bớt): trang Live
    /// không tạo element mỗi 0.25 s. Thay biểu đồ bằng chuỗi '█' của game.
    public sealed class BarsWidget : DebugWidget
    {
        internal const int MaxLines = 12;

        private Func<IReadOnlyList<(string label, float value)>> get;
        private readonly List<(VisualElement line, Label name, VisualElement bar, Label value)> lines = new();
        private VisualElement root;
        private Label more;

        public BarsWidget(Func<IReadOnlyList<(string label, float value)>> get) => this.get = get;

        public override WidgetLayout Layout => WidgetLayout.Block;

        public override VisualElement Create()
        {
            root = new VisualElement();
            root.AddToClassList("widget-bars");
            root.Add(more = Ui.NewLabel("widget-bars__more"));
            return root;
        }

        internal override bool Adopts => true;

        internal override bool Adopt(DebugWidget fresh)
        {
            if (fresh is not BarsWidget other) return false;
            get = other.get;
            return true;
        }

        public override void Update()
        {
            var items = get() ?? Array.Empty<(string, float)>();
            var shown = Mathf.Min(items.Count, MaxLines);
            var top = 0f;
            for (var i = 0; i < shown; i++) top = Mathf.Max(top, items[i].value);
            while (lines.Count < shown) lines.Add(NewLine());

            for (var i = 0; i < lines.Count; i++)
            {
                var (line, name, bar, value) = lines[i];
                line.Show(i < shown);
                if (i >= shown) continue;
                var amount = Mathf.Max(0f, items[i].value);
                name.text = LogText.Escape(items[i].label ?? string.Empty);
                bar.style.width = Length.Percent(top > 0f ? amount / top * 100f : 0f);
                value.text = ProgressWidget.Number(amount);
            }

            var overflow = items.Count > MaxLines;
            more.Show(overflow);
            // Trang Live gọi 4 lần/giây: không dựng chuỗi cho dòng đang ẩn.
            if (overflow) more.text = $"… còn {items.Count - MaxLines}";
        }

        private (VisualElement, Label, VisualElement, Label) NewLine()
        {
            var line = new VisualElement();
            line.AddToClassList("widget-bars__line");
            var name = Ui.NewLabel("widget-bars__name");
            var track = new VisualElement();
            track.AddToClassList("widget-bars__track");
            var bar = new VisualElement();
            bar.AddToClassList("widget-bars__bar");
            track.Add(bar);
            var value = Ui.NewLabel("widget-bars__value");
            line.Add(name);
            line.Add(track);
            line.Add(value);
            root.Insert(root.IndexOf(more), line);
            return (line, name, bar, value);
        }
    }
}
