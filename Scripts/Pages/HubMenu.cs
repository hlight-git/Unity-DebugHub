using System;

namespace Hlight.Debug.Hub
{
    /// Trang `⋯` ở header. Ở gốc tab: thao tác của trang đang xem (DebugPage.Menu) rồi mục của hub; trang sâu hơn chỉ có
    /// thao tác của trang.
    internal static class HubMenu
    {
        /// Mục của hub, theo thứ tự hiện. Thêm mục = thêm một hàm dựng row vào đây.
        private static readonly Action<DebugHubPanel>[] Items = { Scale, Density, Results, Half, Flip, Dock, Entry, Hide, CopyPins, PastePins, Tools, Help };

        internal static DebugPage Page(DebugPage context, bool hubItems)
        {
            return new DebugPage(hubItems ? "Thêm" : "Thao tác", panel =>
            {
                context.Menu?.Invoke(panel);
                if (!hubItems) return;
                foreach (var item in Items) item(panel);
            }, searchable: false);
        }

        /// Ô số −/+ của `hub.scale` (A−/A+).
        private static void Scale(DebugHubPanel panel) => Registered(panel, "hub.scale", "Cỡ chữ (%)");

        /// Công tắc `hub.pins`: dock ghim cạnh bong bóng.
        private static void Dock(DebugHubPanel panel) => Registered(panel, "hub.pins", "Dock ghim");

        /// Công tắc `hub.entry`: bong bóng mở hub.
        private static void Entry(DebugHubPanel panel) => Registered(panel, "hub.entry", "Bong bóng");

        /// `hub.hide`: ẩn cả hub để nhìn game.
        private static void Hide(DebugHubPanel panel) => Registered(panel, "hub.hide", "Ẩn hub");

        /// Row của một lệnh dựng sẵn (OffPage: chỗ của nó là đây), cùng row như ở trang Lệnh nên ghim được. Game gỡ lệnh thì không có row.
        private static void Registered(DebugHubPanel panel, string path, string label)
        {
            if (DebugRegistry.Find(path, 0, out var entry)) CommandsPage.Render(panel, entry, label);
        }

        /// Một công tắc thay vì trang chọn: chỉ có hai mật độ. Đổi xong panel dựng lại trang này theo mật độ mới.
        private static void Density(DebugHubPanel panel)
        {
            panel.AddToggle("Mật độ Gọn", DebugHub.Density == DebugHubDensity.Compact,
                on => DebugHub.Density = on ? DebugHubDensity.Compact : DebugHubDensity.Comfy,
                "Bật: cho chuột. Tắt: cho ngón tay.");
        }

        /// Công tắc cho `hub.results` (Lỗi / Tất cả): bật = lệnh thành công có in gì cũng hiện ở dòng kết quả. Tắt (mặc định) = chỉ lỗi,
        /// và lệnh `.Reports()`.
        private static void Results(DebugHubPanel panel)
        {
            panel.AddToggle("Hiện mọi kết quả", ResultLine.All, on => ResultLine.All = on,
                "Tắt: chỉ hiện lỗi.");
        }

        /// Công tắc nấc của ngăn kéo (cũng là nút ở header, bấm tay nắm, `hub.half`): bật = Nửa màn, tắt = Toàn màn.
        private static void Half(DebugHubPanel panel)
        {
            panel.AddToggle("Nửa màn", HubSheet.Half,
                on => panel.SetDetent(on ? DebugHubSheet.Half : DebugHubSheet.Full),
                "Vẫn chơi được. Tắt: toàn màn.");
        }

        /// `hub.flip`: phía phụ của hướng màn hình đang dùng.
        private static void Flip(DebugHubPanel panel) => Registered(panel, "hub.flip", "Đổi phía");

        /// Cả bộ ghim vào clipboard, mỗi ghim một dòng — dán sang máy khác bằng mục kế bên.
        private static void CopyPins(DebugHubPanel panel) =>
            panel.AddAction($"Copy bộ ghim ({Pins.Count})", panel.CopyPinSet, "Mỗi ghim một dòng lệnh.");

        /// Thêm các ghim trong clipboard vào cuối bộ hiện có; bỏ dòng không đọc được và dòng đã có.
        private static void PastePins(DebugHubPanel panel) =>
            panel.AddAction("Dán bộ ghim", panel.PastePinSet, "Thêm vào bộ hiện có, không thay.");

        private static void Tools(DebugHubPanel panel) =>
            panel.AddNavigation("Công cụ dev", AdvancedPage.Root(), "Objects, Duyệt, báo lỗi, gửi message.");

        private static void Help(DebugHubPanel panel) => panel.AddNavigation("Trợ giúp", HelpPage.Build());
    }
}
