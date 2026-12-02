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

        /// Cheat hiếm dùng hoặc phá dữ liệu: vào khối **Nâng cao (n)** thu gọn ở cuối nhóm (trang chủ và trang thư mục). Ô tìm, bảng
        /// lệnh, ghim, Gần đây và `DebugHub.Execute` vẫn thấy như thường.
        public static T Advanced<T>(this T node) where T : DebugNode
        {
            node.advanced = true;
            return node;
        }

        /// Nút đặt sẵn trên row: một dòng "Thêm coin" + `+100 +1k +10k` thay cho bốn dòng. `ActionNode` nhập ngay trên row có tham số
        /// đầu là số: nút chạy lệnh với tham số đầu = giá trị đó (tham số sau giữ chữ đang có trên row), nhãn `+100`, `+1k`, `-5`.
        /// `ValueNode` số ghi được: nút gán, nhãn `= 100`. Bấm nút đi đúng đường của nút chạy / ô giá trị của row (Gần đây, dòng
        /// kết quả, `.Confirms()` bấm hai lần, đối số lần trước). Node khác: báo lỗi, bỏ qua.
        public static T Presets<T>(this T node, params double[] values) where T : DebugNode
        {
            if (values == null) return node;
            foreach (var value in values) node.Preset(value);
            return node;
        }

        /// Một nút đặt sẵn với nhãn tự đặt (`.Preset(60, "+1 phút")`); <paramref name="label"/> null = nhãn tự định dạng như Presets.
        public static T Preset<T>(this T node, double value, string label = null) where T : DebugNode
        {
            if (node is not ActionNode && node is not ValueNode)
            {
                UnityEngine.Debug.LogError($"[DebugHub] Presets chỉ dùng cho lệnh hoặc giá trị số ('{node.Label}'). Bỏ qua.");
                return node;
            }
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                UnityEngine.Debug.LogError($"[DebugHub] Preset({value}) của '{node.Label}' không phải số hữu hạn. Bỏ qua.");
                return node;
            }
            (node.presets ??= new System.Collections.Generic.List<NodePreset>()).Add(new NodePreset(value, label));
            return node;
        }

        /// Trạng thái ngắn của node ("đang ở 12", "2.450 coin") ở dòng phụ của row, thay cho mô tả (mô tả vẫn đọc được ở tooltip /
        /// menu giữ dòng). Đọc lúc dựng row (trang Live: mỗi lần làm mới). Getter ném thì không hiện gì thêm, log một lần.
        public static T Shows<T>(this T node, System.Func<string> state) where T : DebugNode
        {
            node.shows = state;
            node.showsFailed = false;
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
