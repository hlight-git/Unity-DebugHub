using System;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Inline: ô bên phải nhãn (rộng tối đa ~45% row, không cao quá row). Block: dải rộng hết row, dưới nhãn.
    public enum WidgetLayout { Inline, Block }

    /// Một mẩu UI có sẵn cách hiện và cách cập nhật một loại dữ liệu, nằm trong một row của hub. Hub vẽ nhãn và mô tả;
    /// widget chỉ lấp phần nội dung và không tự đặt `absolute` ra ngoài phần đó (spec ⑥ §5).
    ///
    /// Vòng đời: Create một lần khi row xuất hiện lần đầu lúc mở trang, ngay sau đó một lần Update; Update mỗi nhịp Live
    /// (0.25 s) và mỗi lần trang làm mới; Release khi rời trang, đóng hub hay row biến mất (quay lại là Create lại). Qua
    /// các nhịp, element nằm yên trong row (hub vá row tại chỗ); khi cấu trúc trang đổi, hub dựng lại và gắn element vào
    /// row mới — vẫn đừng dọn dẹp trong DetachFromPanelEvent. Cần nhanh hơn 4 lần/giây thì tự hẹn
    /// trong Create bằng `element.schedule.Execute(…).Every(ms)`.
    ///
    /// Nhịp 0.25 s chỉ có ở trang Live: folder `live: true` (`AddFolder(…, live: true)`, `Node.Folder(…, live: true)`). Cây
    /// Commands không Live: widget của `DebugHub.AddWidget` ở đó chỉ cập nhật lúc trang dựng lại (mở trang, quay lại,
    /// tìm) — chạy lệnh xong không tự làm mới. Cần số sống thì đặt widget trong folder Live.
    ///
    /// Đặt lớp con vào trang: `Node.Widget("Heatmap", () => new HeatmapWidget(…))` trong folder, hoặc
    /// `DebugHub.AddWidget(owner, "stats.heatmap", "mô tả", () => new HeatmapWidget(…))` trong cây Commands.
    ///
    /// Dữ liệu: widget dựng sẵn (Status, Progress, Bars, Slider) theo getter của node mới nhất mỗi nhịp. Widget của project
    /// giữ nguyên trạng thái factory đã bắt ở lần dựng đầu — đọc trạng thái sống bên trong lambda / Update, đừng bắt giá
    /// trị vào factory. Nhãn của row là khoá giữ widget qua các nhịp: giữ nó ổn định (nhãn `$"FPS {x}"` là dựng lại widget
    /// mỗi nhịp); đổi loại widget dưới cùng nhãn thì widget dựng lại.
    ///
    /// Chữ của game trong element tự dựng: `label.enableRichText = false`. Widget dựng sẵn dùng helper nội bộ của package
    /// (escape rich text…) mà project không với tới — project viết widget thì tự dựng element, không chép từ bản dựng sẵn.
    public abstract class DebugWidget
    {
        /// Hub đọc một lần, lúc Create: đổi sau đó không có tác dụng.
        public virtual WidgetLayout Layout => WidgetLayout.Inline;

        /// Dựng khung. Dữ liệu để Update lo: hub gọi Update ngay sau Create.
        public abstract VisualElement Create();

        /// Đọc dữ liệu mới, sửa phần đã dựng. Ném exception thì row thành dòng lỗi, log một lần, hub thôi gọi tới lần
        /// mở trang sau.
        public virtual void Update() { }

        /// Hub bỏ widget: gỡ đăng ký sự kiện, giải phóng texture…
        public virtual void Release() { }

        /// Hub giữ instance qua các nhịp, nhưng node mỗi nhịp là node mới (con của folder Live dựng lại mỗi lần): widget dựng
        /// sẵn nhận getter/setter của node mới ở đây, khỏi đóng băng ở dữ liệu lượt đầu. Widget của project không có hook này —
        /// đọc trạng thái sống bên trong lambda (xem README).
        internal virtual bool Adopt(DebugWidget fresh) => false;

        /// Chỉ widget có `Adopt` mới đáng để hub gọi lại factory mỗi nhịp: factory của project chạy một lần, như hợp đồng.
        internal virtual bool Adopts => false;

        /// Bản đọc gọn một dòng cho chip ghim trên dock / chữ phụ của bảng lệnh (`DebugHub.AddWidget` ghim được như ô đọc). Đọc thẳng
        /// từ getter, không cần Create (chip không dựng element của widget). null = widget không có dạng chữ gọn (thanh nhiều hàng,
        /// UI tự dựng): chip chỉ có tên, chạm là mở panel ở mục Đã ghim — nơi widget hiện đủ. Chỉ widget dựng sẵn có bản này.
        internal virtual string Readout() => null;

        /// Chip ghim của widget là chip số −/+ (thay vì ô đọc). Chỉ widget dựng sẵn ghi được (Slider) có.
        internal virtual bool CanStep => false;

        /// Áp <paramref name="units"/> bước (âm = giảm) qua setter của widget, trả bản đọc gọn sau khi áp. false khi không đổi
        /// gì (chạm biên). Getter / setter ném thì ném ra cho người gọi.
        internal virtual bool TryStep(int units, out string shown)
        {
            shown = null;
            return false;
        }
    }

    /// Node.Custom: widget từ hai lambda, cho UI dùng một chỗ.
    internal sealed class CustomWidget : DebugWidget
    {
        private readonly Func<VisualElement> create;
        private readonly Action<VisualElement> update;
        private readonly bool block;
        private VisualElement element;

        internal CustomWidget(Func<VisualElement> create, Action<VisualElement> update, bool block)
        {
            this.create = create;
            this.update = update;
            this.block = block;
        }

        public override WidgetLayout Layout => block ? WidgetLayout.Block : WidgetLayout.Inline;

        public override VisualElement Create() => element = create();

        public override void Update() => update?.Invoke(element);
    }
}
