using System;

namespace Hlight.Debug.Hub
{
    /// Một page không phải object: chỉ là tiêu đề + cách dựng nội dung vào panel.
    internal readonly struct DebugPage
    {
        public readonly string Title;
        public readonly Action<DebugHubPanel> Build;

        /// Lọc nội dung của chính trang này. null = không có tìm kiếm.
        public readonly Action<DebugHubPanel, string> Search;

        /// false thì header ẩn nút Tìm — page nhập tham số và page xác nhận không có gì để tìm.
        public readonly bool Searchable;

        /// Tự dựng lại 4 lần/giây (bỏ nhịp khi đang gõ).
        public readonly bool Live;

        /// Dòng nhỏ dưới tiêu đề — address của trang inspect. Drill 4 tầng thì tiêu đề chỉ còn tên lá,
        /// dòng này nói mình đang ở đâu; bấm vào là copy.
        public readonly string Subtitle;

        /// Trang gốc của một tab (Lệnh / Log / Công cụ). Nằm ở đáy stack thì header hiện ba tab thay cho tiêu đề;
        /// mở sâu hơn (hoặc trang được đẩy lên stack như trang log mở từ dòng kết quả) thì header như mọi trang khác.
        public readonly HubTab? Tab;

        /// Thao tác của cả trang, dựng vào trang `⋯` (Log: Copy tất cả, Gửi qua message, Xoá). Ở gốc tab, `⋯` luôn có
        /// (thêm mục của hub, xem HubMenu); trang khác chỉ có `⋯` khi có cái này.
        public readonly Action<DebugHubPanel> Menu;

        /// Trang log: panel cao tối đa cố định (không co theo nội dung), chừa chỗ thanh lọc dưới header.
        public readonly bool IsLog;

        /// Window luôn cao tối đa thay vì co theo nội dung: trang có footer ghim đáy (chi tiết log) thì footer
        /// mới đứng yên khi chuyển trang. Trang log tự tính là cố định.
        public readonly bool FixedHeight;

        /// Trang lệnh: ở mật độ Gọn, các row "hẹp" liền nhau (lệnh chạy ngay, công tắc — xem NodeRenderer.IsNarrow)
        /// xếp hai row một hàng. Thoáng và kết quả tìm (nhãn là full path) vẫn một cột.
        public readonly bool Grid;

        /// Header có ô tìm (bấm là mở tìm) và dải chip nhảy tới từng mục (DebugHubPanel.AddSection) thay cho kính lúp:
        /// trang Lệnh. Cả hai nằm ngoài vùng cuộn nên luôn thấy.
        public readonly bool CommandBar;

        public DebugPage(string title, Action<DebugHubPanel> build,
            Action<DebugHubPanel, string> search = null, bool searchable = true, bool live = false,
            string subtitle = null, HubTab? tab = null, Action<DebugHubPanel> menu = null, bool isLog = false,
            bool fixedHeight = false, bool grid = false, bool commandBar = false)
        {
            Title = title;
            Build = build;
            Search = search;
            Searchable = searchable && search != null;
            Live = live;
            Subtitle = subtitle;
            Tab = tab;
            Menu = menu;
            IsLog = isLog;
            FixedHeight = fixedHeight || isLog;
            Grid = grid;
            CommandBar = commandBar;
        }
    }
}
