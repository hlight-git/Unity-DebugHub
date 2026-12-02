using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Refs của một row template. Phải nằm trên root của row: bản Instantiate ra sẽ trỏ vào
    /// con của chính nó, còn serialized ref của panel thì vẫn trỏ về template.
    public class DebugHubRow : MonoBehaviour
    {
        public TMP_Text label;
        public Button button;
        public Toggle toggle;
        public TMP_InputField input;

        /// Chữ phụ căn phải (số lượng command trong thư mục). Chỉ row nav có.
        public TMP_Text detail;

        /// Núm của switch: panel dịch sang phải khi bật. Không có núm thì trạng thái tắt chỉ là một
        /// thanh trống, nhìn không ra là switch.
        public RectTransform knob;

        /// Template sinh ra row này — pool trả nó về đúng ngăn của nó.
        [HideInInspector] public DebugHubRow Template;

        /// Nút `…` mở page Thao tác. Chỉ row của ValueNode bật nó.
        public Button more;

        /// Row hẹp được ghép cặp ở lượt dựng này (mật độ Gọn, trang lệnh). Property: không serialize, Spawn gán lại mỗi lần.
        internal bool Narrow { get; set; }

        /// Số bậc thụt lề ở lượt dựng này (row trong nhóm đang mở: 1, trong khối Nâng cao của nhóm: 2). Spawn gán lại mỗi lần.
        internal int Indent { get; set; }

        private InlineControls inline;

        /// Nhãn không kèm dòng phụ, và dòng phụ (mô tả / trạng thái) như Spawn nhận. Panel đo hai phần riêng để cắt dòng phụ còn một
        /// dòng (Gọn) / hai dòng (Thoáng). Property: không serialize, Spawn gán lại mỗi lần.
        internal string LabelOnly { get; set; }
        internal string Secondary { get; set; }

        /// Mô tả đầy đủ cho tooltip (Gọn) và dòng đầu của menu giữ dòng. NodeRenderer đặt mô tả của node (dòng phụ có thể là trạng thái).
        internal string Tooltip { get; set; }

        /// Tooltip có gì để nói: dòng phụ bị cắt `…`, hoặc khác mô tả (trạng thái `.Shows()`).
        internal bool TooltipNeeded { get; set; }

        /// Nút `…` chỉ hiện khi rê chuột lên row hoặc row được chọn bằng phím (Gọn). Cột của nó vẫn chừa chỗ: row không nhảy.
        internal bool MoreOnHover { get; set; }

        /// Chữ đã chốt của ô nhập của row (row giá trị: gán khi chốt). Esc trong ô trả về chữ này; null = ô nháp, Esc chỉ huỷ phần
        /// đang gõ. Property: không serialize; về pool thì xoá.
        internal string Committed { get; set; }

        /// Điều khiển nhập ngay trên row (−/+, nút chọn, ô đối số); null ở row thường. Chỉ row dựng từ template inline có.
        internal InlineControls Inline
        {
            get
            {
                if (!inline) TryGetComponent(out inline);
                return inline;
            }
        }
    }
}
