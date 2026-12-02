namespace Hlight.Debug.Hub
{
    /// Công cụ dev (`⋯` › Công cụ dev): **đồ nghề của chính hub**, không phải một category command. Ranh giới: cái gì đăng ký được
    /// thành node thì ở trang Lệnh; cái gì để soi/chỉnh bản thân runtime, gửi báo cáo, tra cách dùng thì ở đây. Không còn là tab:
    /// tester ít khi cần, dev mở qua `⋯` hoặc bảng lệnh.
    internal static class AdvancedPage
    {
        public static DebugPage Root()
        {
            return new DebugPage("Công cụ dev", panel =>
            {
                panel.AddNavigation("Objects", ObjectsPage.Root(), "Object và giá trị đang theo dõi.",
                    (Watches.All.Count + Vars.All.Count).ToString());
                panel.AddNavigation("Duyệt", BrowsePage.Assemblies(), "Tìm type/instance rồi mở ra.");
                panel.AddNavigation("Thông tin máy", DeviceInfo.Page(), "App, máy, đồ hoạ, màn hình. Copy để dán vào báo lỗi.");
                // Kênh gửi của project (Sending) chỉ có khi đã gán Reporter / Messenger. Vẫn là lệnh đã đăng ký (OffPage):
                // chạy qua đúng luồng của trang Lệnh.
                AddRegistered(panel, "hub.report", "Báo lỗi");
                AddRegistered(panel, "hub.message", "Gửi message");
                panel.AddNavigation("Trợ giúp", HelpPage.Build(), "Cách mở hub, đọc một dòng, mọi lệnh, cú pháp address.");
            });
        }

        private static void AddRegistered(DebugHubPanel panel, string path, string label)
        {
            foreach (var entry in DebugRegistry.All)
            {
                if (entry.Lookup != path) continue;
                CommandsPage.Render(panel, entry, label);
                return;
            }
        }
    }
}
