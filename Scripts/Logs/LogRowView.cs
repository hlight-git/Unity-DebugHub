using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Một hàng của trang log. ListView giữ ~15 cái và gán lại khi cuộn — Bind chỉ gán chuỗi đã tính sẵn ở LogItem,
    /// không dựng gì mới. Màu theo class (USS), không gán màu trong code.
    internal sealed class LogRowView : VisualElement
    {
        /// Hàng mô hình đang hiện ở ô này, cùng Version và trạng thái chọn lúc gán: trùng hết thì khỏi gán lại.
        internal int Index = -1;
        internal int Version = -1;
        internal bool Selected;

        internal readonly Button button;
        private readonly VisualElement selected;
        private readonly VisualElement level;
        private readonly VisualElement entryGroup;
        private readonly VisualElement repeatGroup;
        private readonly VisualElement markerGroup;
        private readonly VisualElement markerLeft;
        private readonly VisualElement markerRight;
        private readonly DebugHubIcon icon;
        private readonly Label message;
        private readonly Label meta;
        private readonly Label repeat;
        private readonly Label marker;

        internal LogRowView(System.Action<LogRowView> clicked)
        {
            AddToClassList("log-row");
            button = Ui.NewButton("Row", "log-row__main", () => clicked(this));
            Add(button);
            selected = Part(button, "log-row__selected");
            // Vạch màu mức ở mép trái (cảnh báo / lỗi): lướt danh sách dài thấy ngay chỗ có chuyện, không cần đọc icon.
            level = Part(button, "log-row__level");
            Part(button, "log-row__divider");

            entryGroup = Part(button, "log-row__entry");
            icon = new DebugHubIcon(DebugHubIcon.Symbol.Info);
            icon.AddToClassList("log-row__icon");
            entryGroup.Add(icon);
            var text = Part(entryGroup, "log-row__text");
            text.Add(message = Ui.NewLabel("log-row__message"));
            var line = Part(text, "log-row__meta-line");
            line.Add(meta = Ui.NewLabel("log-row__meta"));
            repeatGroup = Part(line, "log-row__repeat");
            repeatGroup.Add(repeat = Ui.NewLabel("log-row__repeat-label"));

            markerGroup = Part(button, "log-row__marker");
            markerLeft = Part(markerGroup, "log-row__rule");
            markerGroup.Add(marker = Ui.NewLabel("log-row__marker-label"));
            markerRight = Part(markerGroup, "log-row__rule");
        }

        private static VisualElement Part(VisualElement parent, string className)
        {
            var part = new VisualElement { pickingMode = PickingMode.Ignore };
            part.AddToClassList(className);
            parent.Add(part);
            return part;
        }

        internal void BindEntry(LogItem item, string query, bool isSelected, bool showRepeat)
        {
            entryGroup.Show(true);
            markerGroup.Show(false);
            var error = item.Group == LogGroup.Error;
            var warning = item.Group == LogGroup.Warning;
            EnableInClassList("log-row--error", error);
            EnableInClassList("log-row--warning", warning);
            icon.symbol = error ? DebugHubIcon.Symbol.Error : warning ? DebugHubIcon.Symbol.Warning : DebugHubIcon.Symbol.Info;
            icon.EnableInClassList("icon--bad", error);
            icon.EnableInClassList("icon--warn", warning);
            message.EnableInClassList("log-row__message--error", error);
            // Không tìm: gán chuỗi đã cache ở LogItem, cuộn không cấp phát. Đang tìm thì tô cả nơi gọi — log khớp chỉ
            // nhờ nơi gọi mà không tô gì thì đọc như lọc sai.
            if (query.Length == 0)
            {
                message.text = item.EscapedPreview;
                meta.text = item.Meta;
            }
            else
            {
                message.text = LogText.Render(item.Rich, query, LogText.ROW_CHARS);
                meta.text = item.Caller.Length == 0 ? item.Time : $"{item.Time} – {LogText.Highlight(item.Caller, query)}";
            }
            var repeated = showRepeat && item.Repeat > 1;
            repeatGroup.Show(repeated);
            if (repeated) repeat.text = "×" + LogText.Count(item.Repeat);
            selected.Show(isSelected);
        }

        /// Vạch command (mint, có hai đường kẻ) hoặc dòng ghi chú đầu danh sách (xám, không kẻ).
        /// <paramref name="line"/> đã escape sẵn — vạch command lấy LogItem.MarkerLine đã cache.
        internal void BindMarker(string line, bool command, bool isSelected)
        {
            entryGroup.Show(false);
            markerGroup.Show(true);
            EnableInClassList("log-row--error", false);
            EnableInClassList("log-row--warning", false);
            markerLeft.Show(command);
            markerRight.Show(command);
            marker.EnableInClassList("log-row__marker-label--command", command);
            marker.text = line;
            selected.Show(isSelected);
        }
    }
}
