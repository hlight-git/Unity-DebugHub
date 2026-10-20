using System;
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

        /// Mô tả của node: dòng chữ nhỏ ngay dưới nhãn, Label riêng (không nối vào chữ của nhãn). Chỉ có khi node có mô tả.
        public Label desc;

        /// Chữ phụ: giá trị / số đếm cùng dòng bên phải khi ngắn, dưới nhãn khi dài (giá trị dài, tên object).
        public Label detail;

        /// Ô đầu row: icon loại (chạy, thư mục…) nằm trong nút chính, hoặc nút sao yêu thích nằm trước nút chính.
        public VisualElement lead;

        /// Núm của switch, con của checkmark; USS dời nó theo trạng thái :checked.
        public VisualElement knob;

        /// Dòng lỗi dưới ô nhập (ô rộng, giá trị gõ không parse được). Chỉ có khi đã từng sai.
        public Label error;

        /// Nút `…` mở page Thao tác, hoặc nút icon (sao yêu thích) — chỉ có khi được gắn.
        public Button more;

        /// Cột chữ (nhãn + chữ phụ dưới nhãn).
        internal VisualElement column;

        // Vá tại chỗ (spec ⑦): khoá để lượt vá nhận ra row cũ, và hành động hiện tại — element gọi qua các field này nên
        // lượt vá chỉ gán lại, không đăng ký lại sự kiện.
        internal string kind;
        internal string key;

        /// Vừa tạo trong lượt này (dựng mới, hoặc row tạm của lượt vá đã lệch): chưa có phần gắn thêm nào để so.
        internal bool fresh;

        internal Action onClick;
        internal Action<bool> onToggle;
        internal Action onMore;
        internal Action onLead;
        internal FieldState field;

        /// Ô màu (AttachSwatch) và ô chứa widget (AddWidget) — chỉ có ở row tương ứng.
        internal VisualElement swatch;
        internal VisualElement widgetContent;

        /// Chữ phụ ngắn cùng dòng (true) hay dài dưới nhãn: đổi kiểu là cấu trúc đổi.
        internal bool detailCompact;

        /// Lượt vá có gắn lại `…` / ô màu cho row này không — có ở lượt trước mà lượt này không gắn là cấu trúc đổi.
        internal bool moreSeen;
        internal bool swatchSeen;
        internal bool leadSeen;

        /// Trạng thái ô nhập: giá trị đang chốt (khỏi chốt trùng), kiểu, callback mới nhất.
        internal sealed class FieldState
        {
            public string label;
            public Type type;
            public string current;
            public bool allowVars;
            public bool liveCheck;
            public Action<string> onChanged;
            public Action<string> onSubmit;
        }

        internal DebugHubRow(string kind)
        {
            AddToClassList("row");
            if (kind != null) AddToClassList("row--" + kind);
        }
    }
}
