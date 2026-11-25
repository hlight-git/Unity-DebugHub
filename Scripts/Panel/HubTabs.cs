namespace Hlight.Debug.Hub
{
    /// Ba tab ở header khi panel đứng ở gốc. Thứ tự = thứ tự nút trên header.
    internal enum HubTab
    {
        Commands,
        Log,
        Tools,
    }

    internal static class HubTabs
    {
        internal static readonly string[] Names = { "Lệnh", "Log", "Công cụ" };

        /// Trang gốc của tab. Dựng mới mỗi lần đổi tab: page không giữ danh sách (xem CommandsPage).
        internal static DebugPage PageOf(HubTab tab) => tab switch
        {
            HubTab.Log => LogPage.Build(),
            HubTab.Tools => AdvancedPage.Root(),
            _ => CommandsPage.Root(),
        };
    }
}
