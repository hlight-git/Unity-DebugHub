namespace Hlight.Debug.Hub
{
    /// Hàm nối giữ đúng tên cũ của package. Generic để `Node.Value(...).Confirms()` vẫn
    /// trả về ValueNode chứ không tụt về DebugNode.
    public static class DebugNodeExtensions
    {
        /// Node đọc/ghi dữ liệu: ở lại page để tra tiếp.
        public static T Stays<T>(this T node) where T : DebugNode
        {
            node.Dismiss = DismissMode.Stay;
            return node;
        }

        /// Muốn xem kết quả thì hub phải biến mất (ẩn UI game, mở debugger SDK, chụp ảnh).
        public static T HidesHub<T>(this T node) where T : DebugNode
        {
            node.Dismiss = DismissMode.HideHub;
            return node;
        }

        /// Thứ tự trong cây Commands, như MenuItem của Unity: số nhỏ lên trước (mặc định 0, âm để lên đầu). Thư mục
        /// đứng ở priority nhỏ nhất trong nó; trùng thì thư mục trước, thư mục theo tên, lá theo thứ tự đăng ký.
        public static T Priority<T>(this T node, int priority) where T : DebugNode
        {
            node.priority = priority;
            return node;
        }

        /// Không hiện ở trang Lệnh (cả thư mục của nó, nếu mọi lệnh trong đó đều OffPage); bảng lệnh, ghim, Gần đây và
        /// `DebugHub.Execute` vẫn thấy. Cho lệnh cài đặt đã có chỗ khác (lệnh `hub.*` nằm trong `⋯`).
        public static T OffPage<T>(this T node) where T : DebugNode
        {
            node.offPage = true;
            return node;
        }

        public static T Confirms<T>(this T node) where T : DebugNode
        {
            node.Confirm = true;
            return node;
        }

        /// Luôn hiện dòng kết quả khi chạy thành công (nếu có in gì), kể cả khi người dùng để chế độ "Lỗi". Dùng cho lệnh mà kết quả chính là
        /// thứ người ta muốn đọc (tra dữ liệu, "Đang gửi…").
        public static T Reports<T>(this T node) where T : DebugNode
        {
            node.showsResult = true;
            return node;
        }

        /// Không bao giờ hiện dòng kết quả, kể cả khi node in log.
        public static T Silent<T>(this T node) where T : DebugNode
        {
            node.showsResult = false;
            return node;
        }

        /// Khoảng của ValueNode số: nút −/+, cuộn chuột và kéo ngang trên row kẹp vào [min, max]. Không chặn ô gõ tay.
        public static ValueNode Range(this ValueNode node, double min, double max)
        {
            if (max < min)
            {
                UnityEngine.Debug.LogError($"[DebugHub] Range({min}, {max}) của '{node.Label}' có max < min. Bỏ qua.");
                return node;
            }
            node.RangeMin = min;
            node.RangeMax = max;
            return node;
        }

        /// Bước một lần bấm −/+ của ValueNode số (mặc định 1 cho số nguyên, 0,1 cho số thực). Số nguyên làm tròn, tối thiểu 1.
        public static ValueNode Step(this ValueNode node, double step)
        {
            if (!(step > 0d))
            {
                UnityEngine.Debug.LogError($"[DebugHub] Step({step}) của '{node.Label}' phải > 0. Bỏ qua.");
                return node;
            }
            node.StepBy = step;
            return node;
        }

        /// Giá trị mặc định của page nhập liệu. Chỉ seed khi chưa có gì — không ghi đè cái người
        /// dùng vừa gõ, kể cả khi node được đăng ký lại.
        public static T Defaults<T>(this T node, params string[] args) where T : DebugNode
        {
            if (!DebugRegistry.HasArgs(node)) DebugRegistry.StoreArgs(node, args);
            return node;
        }
    }
}
