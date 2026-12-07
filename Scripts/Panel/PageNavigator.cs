using System.Collections.Generic;

namespace Hlight.Debug.Hub
{
    /// Đường đi giữa các trang của panel: stack trang, từ khoá tìm của trang trên cùng (cả phần đang gõ chưa áp), và trạng thái lưu cho
    /// từng tầng (từ khoá, ô tìm mở, vị trí cuộn, trang của danh sách dài). Không đụng UI: panel đổi đường đi ở đây rồi tự dựng lại và
    /// đặt lại vị trí cuộn.
    ///
    /// Đáy stack là gốc một tab (Lệnh / Log); đổi tab = <see cref="Reset"/> rồi <see cref="Push"/>.
    internal sealed class PageNavigator
    {
        /// Trạng thái của một tầng. Là object (không phải struct): Keys giữ tham chiếu để biết trang còn là trang cũ không.
        internal sealed class PageState
        {
            public DebugPage Page;
            public string Query = string.Empty;
            public bool SearchOpen;

            /// Px từ đầu danh sách (UI Toolkit: 0 = đầu).
            public float Scroll;

            /// Trang của danh sách dài (DebugHubPanel.Rows: Trước / Sau).
            public int Offset;
        }

        private readonly Stack<PageState> stack = new();

        /// Số tầng đang mở.
        internal int Depth => stack.Count;

        /// Tầng trên cùng. Stack rỗng thì ném — chỗ gọi kiểm <see cref="Depth"/> trước.
        internal PageState Top => stack.Peek();

        /// Tầng trên cùng, null khi rỗng.
        internal PageState TopOrNull => stack.Count > 0 ? stack.Peek() : null;

        /// Từ khoá đang áp cho trang trên cùng.
        internal string Query { get; set; } = string.Empty;

        /// Chữ trong ô tìm chưa áp (gõ được gom 0,12 s rồi mới dựng lại); null = không có.
        internal string Pending { get; set; }

        /// Giờ thật mà <see cref="Pending"/> tới hạn áp.
        internal float PendingDue { get; private set; }

        /// Ô tìm vừa đổi chữ: hẹn áp sau <paramref name="due"/>.
        internal void Type(string text, float due)
        {
            Pending = text;
            PendingDue = due;
        }

        /// Ghi từ khoá (kể cả phần đang gõ) và vị trí cuộn vào tầng trên cùng trước khi rời nó.
        internal void Save(float scroll)
        {
            if (stack.Count == 0) return;
            var state = stack.Peek();
            state.Query = Pending ?? Query;
            state.Scroll = scroll;
            Pending = null;
        }

        /// Mở trang mới phía trên, từ khoá trống.
        internal void Push(DebugPage page, float scroll = 0f)
        {
            stack.Push(new PageState { Page = page, Scroll = scroll });
            Query = string.Empty;
        }

        /// Lùi một tầng; còn tầng thì về từ khoá đã lưu của nó. Trả về false khi stack đã rỗng (panel đóng).
        internal bool Pop()
        {
            Pending = null;
            if (stack.Count > 0) stack.Pop();
            if (stack.Count == 0) return false;
            Query = stack.Peek().Query;
            return true;
        }

        /// Thay tầng trên cùng (Trước / Sau ở trang chi tiết): đi qua mười log không chất mười tầng.
        internal void Replace(DebugPage page)
        {
            if (stack.Count > 0) stack.Pop();
            Push(page);
        }

        /// Bỏ hết đường đã đi.
        internal void Reset()
        {
            stack.Clear();
            Query = string.Empty;
            Pending = null;
        }

        /// Mở panel: chưa có gì thì bắt đầu ở <paramref name="root"/>; có rồi thì về đúng tầng đang xem lúc đóng.
        internal void Resume(DebugPage root)
        {
            if (stack.Count == 0) Push(root);
            Query = stack.Peek().Query;
        }
    }
}
