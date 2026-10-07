using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Một row của panel: element nền + tham chiếu tới phần con, để panel và test khỏi tra theo tên. Phần nào row không
    /// có thì null (row text không có button, row nav không có input…).
    public sealed class DebugHubRow : VisualElement
    {
        public Label label;
        public Button button;
        public Toggle toggle;
        public TextField input;

        /// Chữ phụ: dưới nhãn (giá trị, tên object), hoặc cùng dòng bên phải khi ngắn (số command trong thư mục).
        public Label detail;

        /// Núm của switch, con của checkmark; USS dời nó theo trạng thái :checked.
        public VisualElement knob;

        /// Nút `…` mở page Thao tác, hoặc nút icon (sao yêu thích) — chỉ có khi được gắn.
        public Button more;

        /// Cột chữ (nhãn + chữ phụ dưới nhãn).
        internal VisualElement column;

        internal DebugHubRow(string kind)
        {
            AddToClassList("row");
            if (kind != null) AddToClassList("row--" + kind);
        }
    }
}
