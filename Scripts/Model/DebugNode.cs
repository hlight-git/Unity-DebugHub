using System;
using System.Collections.Generic;

namespace Hlight.Debug.Hub
{
    /// Làm gì với hub sau khi command chạy xong.
    public enum DismissMode
    {
        /// Giữ nguyên panel — cho row bật/tắt liên tiếp.
        Stay,

        /// Đóng panel, entry vẫn còn.
        ClosePanel,

        /// Ẩn cả entry để nhìn game không bị hub che. Gọi lại bằng trigger (lắc/gõ góc); panel mở lại
        /// đúng page đang xem vì DebugHubPanel.Close() giữ stack.
        HideHub,
    }

    /// Một tham số của command.
    public sealed class DebugParameter
    {
        public readonly string Name;
        public readonly Type Type;

        public DebugParameter(string name, Type type)
        {
            Name = name;
            Type = type;
        }
    }

    /// Kiểu chữ của TextNode. Table = monospace + tắt wrap, để cột không lệch.
    public enum TextStyle { Normal, Note, Good, Warn, Bad, Table }

    /// Một dòng hiện được trên panel. Năm loại con, và NodeRenderer là nơi duy nhất
    /// biết loại nào ra row nào.
    public abstract class DebugNode
    {
        public string Label;
        public string Description;

        /// Id ổn định để nhớ state (tham số đã nhập). Registry cấp cho node đăng ký,
        /// Reflect cấp cho node reflection. Khác Address (địa chỉ resolve lại được).
        public string Key { get; internal set; }

        /// Chỉ ValueNode/ActionNode dùng. Để ở base vì thêm một tầng abstract chỉ để chứa
        /// ba field thì đắt hơn ba field không dùng trên hai loại kia.
        public DismissMode Dismiss;
        public bool Confirm;
        internal bool? showsResult;

        /// Thứ tự trong cây Commands (xem DebugNodeExtensions.Priority). Chỉ node đăng ký dùng.
        internal int priority;

        /// Không hiện ở trang Lệnh (xem DebugNodeExtensions.OffPage); vẫn tìm, ghim, Execute được.
        internal bool offPage;

        /// Vào khối "Nâng cao (n)" thu gọn cuối nhóm (xem DebugNodeExtensions.Advanced); tìm, bảng lệnh, ghim, Execute vẫn thấy.
        internal bool advanced;

        /// Lệnh có sẵn của hub (BuiltinCommands, trừ `hub.*`): trang chủ gom vào nhóm **Hệ thống** cuối trang, tên nhóm mờ — không lẫn
        /// với cheat của game. Path giữ nguyên (Execute, ghim, Gần đây).
        internal bool system;

        /// Hàm chạy row tạo sẵn cho node này (NodeRunners): node đăng ký sống qua các nhịp Live, row vá tại chỗ dùng lại.
        internal NodeRunners runners;

        /// Nút đặt sẵn trên row (xem DebugNodeExtensions.Presets): giá trị và nhãn (null = tự định dạng). null = không có.
        internal List<NodePreset> presets;

        /// Trạng thái ngắn hiện ở dòng phụ của row (xem DebugNodeExtensions.Shows). null = không có.
        internal Func<string> shows;

        /// Getter của <see cref="shows"/> đã ném và đã log một lần: không log lại mỗi lần dựng.
        internal bool showsFailed;

        /// Lệnh chạy **thành công** có hiện dòng kết quả không (lỗi thì luôn hiện). `.Reports()` = luôn, `.Silent()` = không bao giờ;
        /// không gọi thì theo cài đặt "Tất cả" của người dùng (`hub.results`) — mặc định chỉ lỗi — và giá trị gán từ row không bao giờ in.
        public bool ShowsResult => showsResult ?? (this is not ValueNode && ResultLine.All);
    }

    /// Một giá trị đọc được; Set != null thì thay được **chính giá trị này**
    /// (không liên quan tới việc mở vào trong nó).
    public sealed class ValueNode : DebugNode
    {
        public Type Declared;
        public Func<object> Get;
        public Action<object> Set;

        /// Địa chỉ resolve lại được, để theo dõi ở Objects. null = không theo dõi được.
        public string Address;

        /// Có thì row là trang chọn trong danh sách này (lấy lúc dựng trang), không phải ô nhập. Xem Node.Choice.
        public Func<IReadOnlyList<string>> Options;

        /// Khoảng cho phép của giá trị số (xem `.Range`). Chỉ nút −/+, cuộn chuột và kéo ngang trên row kẹp theo nó; ô gõ
        /// và setter của game vẫn tự quyết. null = không giới hạn phía đó.
        public double? RangeMin;
        public double? RangeMax;

        /// Bước của nút −/+ (xem `.Step`). null = 1 cho số nguyên, 0,1 cho số thực.
        public double? StepBy;
    }

    /// Một việc chạy được.
    public sealed class ActionNode : DebugNode
    {
        public DebugParameter[] Parameters = Array.Empty<DebugParameter>();
        public Action<object[]> Invoke;

        /// Kiểu trả về await được — ParamsPage hiện switch `Chờ kết quả`.
        public bool Awaitable;
    }

    /// Có con. Con liệt kê lúc mở (hoặc lúc dựng inline), không giữ sẵn: object có thể chết,
    /// list có thể đổi.
    public sealed class FolderNode : DebugNode
    {
        public Func<IEnumerable<DebugNode>> Children;

        /// Dựng thẳng trong trang cha dưới một dòng tiêu đề, không phải row nav.
        public bool Inline;

        /// Trang tự làm mới 4 lần/giây. Giữ nhãn ổn định (nhãn là khoá): nhãn đổi mỗi nhịp là dựng lại cả trang mỗi nhịp.
        public bool Live;
    }

    /// Một nút đặt sẵn của row (`.Presets()` / `.Preset()`): bấm là chạy row với giá trị này.
    internal readonly struct NodePreset
    {
        public readonly double Value;

        /// Nhãn do game đặt (`+1 phút`); null = tự định dạng (`+1k`, `= 100`).
        public readonly string Label;

        public NodePreset(double value, string label)
        {
            Value = value;
            Label = label;
        }
    }

    /// Chữ: mô tả, ghi chú, bảng đã format.
    public sealed class TextNode : DebugNode
    {
        public string Text;
        public TextStyle Style;
    }

    /// Row mà phần nội dung là widget (Node.Status, Node.Custom…). Label/Description do hub vẽ. Không chạy được.
    ///
    /// Nhãn (hoặc Key của node đăng ký) là khoá giữ widget qua các nhịp Live: giữ nó ổn định. <see cref="Widget"/> là
    /// factory — hub gọi lúc row xuất hiện lần đầu, và chỉ gọi lại mỗi nhịp để widget dựng sẵn nhận getter mới; factory của
    /// project (lớp con DebugWidget) chạy một lần, nên trạng thái sống đọc trong lambda của widget. Đổi loại widget dưới
    /// cùng nhãn thì widget dựng lại. Nhịp chỉ có ở trang Live; xem <see cref="DebugWidget"/>.
    public sealed class WidgetNode : DebugNode
    {
        public Func<DebugWidget> Widget;
    }
}
