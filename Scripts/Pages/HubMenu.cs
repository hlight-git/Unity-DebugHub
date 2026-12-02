using System;

namespace Hlight.Debug.Hub
{
    /// Trang `⋯` ở header. Ở gốc tab: thao tác của trang đang xem (DebugPage.Menu) rồi mục của hub; trang sâu hơn chỉ có
    /// thao tác của trang.
    internal static class HubMenu
    {
        /// Mục của hub, theo thứ tự hiện, chia nhóm bằng tiêu đề mờ: 12 mục liền một mạch (cài đặt, thao tác, trang) thì phải đọc
        /// hết mới thấy cái cần. Thêm mục = thêm một hàm dựng row vào đúng nhóm.
        private static readonly Action<DebugHubPanel>[] Items =
        {
            Heading("Hiển thị"), Scale, Density, Results,
            Heading("Vị trí panel"), Half, Flip,
            Heading("Trên màn game"), Dock, Entry, Hide,
            Heading("Bộ ghim"), CopyPins, PastePins,
            Heading("Khác"), Tools, Help,
        };

        /// Tiêu đề nhóm: chữ mờ đậm như tiêu đề mục Đã ghim / Gần đây, không nền, không bấm được.
        private static Action<DebugHubPanel> Heading(string title) =>
            panel => panel.AddText($"<color={Palette.MUTED}><b>{title}</b></color>");

        internal static DebugPage Page(DebugPage context, bool hubItems)
        {
            return new DebugPage(hubItems ? "Thêm" : "Thao tác", panel =>
            {
                context.Menu?.Invoke(panel);
                if (!hubItems) return;
                // Không `…` trên row cài đặt: công tắc / ô số cùng một cột, mô tả có chỗ (ghim vẫn có).
                panel.WithoutRowActions(() =>
                {
                    foreach (var item in Items) item(panel);
                });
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

        /// Cài đặt hai lựa chọn là **hai nút chọn** chứ không phải công tắc: công tắc "Mật độ Gọn" tắt là gì thì phải đọc dòng
        /// "Tắt: …" mới biết, còn `[Gọn][Thoáng]` nói luôn cả hai phía.
        internal const string COMPACT = "Gọn";
        internal const string COMFY = "Thoáng";
        internal const string HALF = "Nửa màn";
        internal const string FULL = "Toàn màn";

        /// Mật độ: Gọn (chuột) / Thoáng (ngón tay). Đổi xong panel dựng lại trang này theo mật độ mới.
        private static void Density(DebugHubPanel panel)
        {
            string Now() => DebugHub.Density == DebugHubDensity.Compact ? COMPACT : COMFY;
            panel.AddSegments("Mật độ", new[] { COMPACT, COMFY }, Now(),
                value => DebugHub.Density = value == COMPACT ? DebugHubDensity.Compact : DebugHubDensity.Comfy, Now,
                "Gọn cho chuột, Thoáng cho ngón tay.");
        }

        /// Dòng kết quả (`hub.results`): Lỗi (mặc định) = chỉ lỗi và lệnh `.Reports()`; Tất cả = lệnh thành công có in gì cũng hiện.
        private static void Results(DebugHubPanel panel)
        {
            panel.AddSegments("Dòng kết quả", ResultLine.Options, ResultLine.Mode, value => ResultLine.Mode = value,
                () => ResultLine.Mode, "Lỗi: lệnh chạy được thì im.");
        }

        /// Nấc của ngăn kéo (cũng là nút ở header, bấm tay nắm, `hub.half`).
        private static void Half(DebugHubPanel panel)
        {
            string Now() => HubSheet.Half ? HALF : FULL;
            panel.AddSegments("Cỡ panel", new[] { HALF, FULL }, Now(),
                value => panel.SetDetent(value == HALF ? DebugHubSheet.Half : DebugHubSheet.Full), Now,
                "Nửa màn: vẫn chơi được.");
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
