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
    /// các nhịp, hub gắn lại đúng element cũ vào row mới — đừng dọn dẹp trong DetachFromPanelEvent: nó bắn mỗi nhịp.
    /// Cần nhanh hơn 4 lần/giây thì tự hẹn trong Create bằng `element.schedule.Execute(…).Every(ms)`.
    public abstract class DebugWidget
    {
        /// Hub đọc một lần lúc Create.
        public virtual WidgetLayout Layout => WidgetLayout.Inline;

        /// Dựng khung. Dữ liệu để Update lo: hub gọi Update ngay sau Create.
        public abstract VisualElement Create();

        /// Đọc dữ liệu mới, sửa phần đã dựng. Ném exception thì row thành dòng lỗi, log một lần, hub thôi gọi tới lần
        /// mở trang sau.
        public virtual void Update() { }

        /// Hub bỏ widget: gỡ đăng ký sự kiện, giải phóng texture…
        public virtual void Release() { }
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
