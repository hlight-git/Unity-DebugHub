using System;

namespace Hlight.Debug.Hub
{
    /// Trang `⋯` ở header. Ở gốc tab: thao tác của trang đang xem (DebugPage.Menu) rồi mục của hub; trang sâu hơn chỉ có
    /// thao tác của trang.
    internal static class HubMenu
    {
        /// Mục của hub, theo thứ tự hiện. Thêm mục = thêm một hàm dựng row vào đây.
        private static readonly Action<DebugHubPanel>[] Items = { Scale, Density, Results, Keep, CopyPins, PastePins, Help };

        internal static DebugPage Page(DebugPage context, bool hubItems)
        {
            return new DebugPage(hubItems ? "Thêm" : "Thao tác", panel =>
            {
                context.Menu?.Invoke(panel);
                if (!hubItems) return;
                foreach (var item in Items) item(panel);
            }, searchable: false);
        }

        /// Ô số −/+ của `hub.scale` (A−/A+), cùng row như ở trang Lệnh. Game gỡ lệnh dựng sẵn thì không có row.
        private static void Scale(DebugHubPanel panel)
        {
            if (DebugRegistry.Find("hub.scale", 0, out var entry)) CommandsPage.Render(panel, entry, "Cỡ chữ (%)");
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

        /// Công tắc "Giữ mở khi chơi" (cũng là nút ở header và `hub.keep`): bật = panel hạ xuống đáy, nền không tối, chạm ra ngoài không đóng.
        private static void Keep(DebugHubPanel panel)
        {
            panel.AddToggle("Giữ mở khi chơi", HubKeepOpen.On, panel.SetKeepOpen,
                "Bật: panel hạ xuống đáy (~52% màn hình), không nền tối, chạm ra ngoài không đóng — nửa trên vẫn chơi được. × / Esc / ` vẫn đóng.");
        }

        /// Cả bộ ghim vào clipboard, mỗi ghim một dòng — dán sang máy khác bằng mục kế bên.
        private static void CopyPins(DebugHubPanel panel) =>
            panel.AddAction($"Copy bộ ghim ({Pins.Count})", panel.CopyPinSet, "Mỗi ghim một dòng lệnh.");

        /// Thêm các ghim trong clipboard vào cuối bộ hiện có; bỏ dòng không đọc được và dòng đã có.
        private static void PastePins(DebugHubPanel panel) =>
            panel.AddAction("Dán bộ ghim", panel.PastePinSet, "Thêm vào bộ hiện có, không thay.");

        private static void Help(DebugHubPanel panel) => panel.AddNavigation("Trợ giúp", HelpPage.Build());
    }
}
