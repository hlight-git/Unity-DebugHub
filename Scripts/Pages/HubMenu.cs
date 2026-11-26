using System;

namespace Hlight.Debug.Hub
{
    /// Trang `⋯` ở header. Ở gốc tab: thao tác của trang đang xem (DebugPage.Menu) rồi mục của hub; trang sâu hơn chỉ có
    /// thao tác của trang.
    internal static class HubMenu
    {
        /// Mục của hub, theo thứ tự hiện. Thêm mục = thêm một hàm dựng row vào đây.
        private static readonly Action<DebugHubPanel>[] Items = { Density, Results, Help };

        internal static DebugPage Page(DebugPage context, bool hubItems)
        {
            return new DebugPage(hubItems ? "Thêm" : "Thao tác", panel =>
            {
                context.Menu?.Invoke(panel);
                if (!hubItems) return;
                foreach (var item in Items) item(panel);
            }, searchable: false);
        }

        /// Một công tắc thay vì trang chọn: chỉ có hai mật độ. Đổi xong panel dựng lại trang này theo mật độ mới.
        private static void Density(DebugHubPanel panel)
        {
            panel.AddToggle("Mật độ Gọn", DebugHub.Density == DebugHubDensity.Compact,
                on => DebugHub.Density = on ? DebugHubDensity.Compact : DebugHubDensity.Comfy,
                "Bật: nhỏ, lệnh và công tắc xếp 2 cột — cho chuột. Tắt: Thoáng, to, 1 cột — cho ngón tay.");
        }

        /// Công tắc cho `hub.results` (Lỗi / Tất cả): bật = lệnh thành công có in gì cũng hiện ở dòng kết quả. Tắt (mặc định) = chỉ lỗi,
        /// và lệnh `.Reports()`.
        private static void Results(DebugHubPanel panel)
        {
            panel.AddToggle("Hiện mọi kết quả", ResultLine.All, on => ResultLine.All = on,
                "Bật: lệnh chạy được mà có in gì cũng hiện thành dòng nhỏ cạnh bong bóng. Tắt: chỉ hiện lỗi (và lệnh đòi báo kết quả).");
        }

        private static void Help(DebugHubPanel panel) => panel.AddNavigation("Trợ giúp", HelpPage.Build());
    }
}
