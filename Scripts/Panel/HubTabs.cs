namespace Hlight.Debug.Hub
{
    /// Hai tab ở header khi panel đứng ở gốc — hai việc thường làm nhất. Thứ tự = thứ tự nút trên header. Công cụ của dev (Objects,
    /// Duyệt…) ở `⋯` › Công cụ dev; báo lỗi ở tab Log.
    internal enum HubTab
    {
        Commands,
        Log,
    }

    internal static class HubTabs
    {
        internal static readonly string[] Names = { "Lệnh", "Log" };

        /// Trang gốc của tab. Dựng mới mỗi lần đổi tab: page không giữ danh sách (xem CommandsPage).
        internal static DebugPage PageOf(HubTab tab) => tab switch
        {
            HubTab.Log => LogPage.Build(),
            _ => CommandsPage.Root(),
        };
    }
}
