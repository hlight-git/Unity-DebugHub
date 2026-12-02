using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Hlight.Debug.Hub
{
    /// Trang Trợ giúp (`⋯`, và Công cụ dev): cách dùng hub, ghi chú của game, rồi hai trang tra cứu — cú pháp address
    /// và mọi lệnh. Mỗi mục là một khối chữ: cả trang vài row, không phải một row mỗi dòng (~0,9 ms/row).
    internal static class HelpPage
    {
        /// Khoảng trống thấp giữa hai lệnh trong cùng một khối chữ: một dòng chỉ có dấu cách cỡ nhỏ.
        private const string GAP = "\n<size=35%> </size>\n";

        public static DebugPage Build() => Build(DebugHub.TriggerHints);

        /// <paramref name="openHints"/>: cách gọi lại hub, mỗi trigger đang gắn một dòng (DebugHub.TriggerHints).
        internal static DebugPage Build(IReadOnlyList<string> openHints)
        {
            return new DebugPage("Trợ giúp", panel =>
            {
                if (DebugHub.Notes.Count > 0) Section(panel, "Ghi chú của game", DebugHub.Notes);

                // Hai trang tra lên đầu: thứ hay mở nhất, không bắt cuộn qua cả trang chữ hướng dẫn.
                panel.AddNavigation("Tất cả lệnh", Commands(), "Cùng thứ tự với trang Lệnh.",
                    DebugRegistry.All.Count.ToString());
                panel.AddNavigation("Cú pháp address", AddressSyntax(), "Gõ ở Objects › Nhập address…; bấm một dòng để copy.");

                Section(panel, "Mở / ẩn hub", openHints.Concat(new[]
                {
                    "Kéo bong bóng vào nút X ở đáy để ẩn; gọi lại bằng các cách trên.",
                    "× để đóng (mở lại về đúng trang và nấc đang xem); ‹ để lùi một trang. Esc lùi trang / đóng ô tìm trước, ở gốc thì hạ một nấc.",
                }));

                Section(panel, "Đọc một dòng", new[]
                {
                    "› ở cuối: mở sang trang khác.",
                    "Tên màu xanh ngọc: bấm là chạy ngay.",
                    "Công tắc: bật / tắt ngay.",
                    "Ô nhập: gõ rồi Enter hoặc bấm ra ngoài là ghi; Esc huỷ chữ đang gõ, không ghi.",
                    "Nút …: copy giá trị, theo dõi ở Objects, lưu vào $biến.",
                    "Biểu tượng ghim cuối dòng: ghim / bỏ ghim ra màn hình (Gọn: rê chuột vào dòng mới hiện). Giữ dòng (Thoáng) hoặc chuột phải: menu Ghim, Ghim preset, Copy dòng lệnh, Copy giá trị.",
                    "Tiêu đề nhóm: bấm để thu gọn / mở (nhớ theo máy); sao đưa nhóm lên đầu trang Lệnh.",
                    "Dòng chữ nhỏ cạnh bong bóng báo lỗi (và kết quả của lệnh đòi báo); lệnh chạy được thì im, row / chip loé lên là xong. Dòng tự ẩn sau vài giây, không chặn chạm, không bấm được — xem đủ ở tab Log. Muốn thấy mọi kết quả: ⋯ › Dòng kết quả › Tất cả (hub.results).",
                });

                Section(panel, "Tab và header", new[]
                {
                    "Lệnh: Đã ghim, Gần đây, rồi danh sách nhóm thu gọn — bấm tên nhóm để mở (mỗi lúc một nhóm). Ô tìm ở đầu mở bảng lệnh.",
                    "Đã ghim: lệnh đã ghim, đầu trang Lệnh; kéo tay nắm bên trái để xếp. Ghim của cảnh khác mờ, gạch ngang, tự sáng lại khi lệnh có lại.",
                    "Dock ghim: các ghim thành nút cạnh bong bóng trên màn game (bật/tắt, −/+, bấm để đổi lựa chọn, bấm để copy giá trị). Nút \"Ghim ⌄\" ở đầu dock thu gọn / mở; dock tự mờ sau vài giây không chạm, chạm hay rê chuột vào là rõ lại. Ẩn khi panel mở, kéo bong bóng, hub ẩn; tắt hẳn bằng hub.pins.",
                    "Gần đây: 6 lệnh vừa chạy (kèm tham số), bấm là chạy lại. Công tắc bật/tắt không vào đây.",
                    "Log: log của phiên (kèm logcat Android, log hệ thống iOS); số đỏ là lỗi + cảnh báo chưa xem.",
                    "… › Công cụ dev: Objects (mục đang theo dõi, biến $), Duyệt (tìm type / instance rồi mở ra), báo lỗi, gửi message. Báo lỗi còn là nút cuối thanh lọc của tab Log.",
                    "Ngăn kéo: panel neo cạnh màn hình (dọc: dưới, ngang: phải; … › Đổi phía). Nửa màn: vẫn chơi được game, lệnh chạy xong không đóng panel. Toàn màn: đọc nhiều. Kéo tay nắm để đổi nấc (kéo về sát cạnh là đóng), bấm tay nắm hoặc nút cửa sổ cạnh … để đổi Nửa ↔ Toàn; Esc hạ một nấc; × hoặc ` đóng.",
                    "… ở header: thao tác của trang đang xem, rồi cài đặt của hub (cỡ chữ, mật độ, kết quả, nửa màn, đổi phía, dock ghim, bong bóng, ẩn hub), Copy / Dán bộ ghim, Trợ giúp.",
                    "Kính lúp (trang sâu hơn): tìm trong trang đang mở.",
                    "view.fps: ô FPS ở góc trên trái (FPS trung bình, khung chậm nhất ms), vẫn hiện khi hub ẩn.",
                    "hub.results: Lỗi (mặc định, chỉ báo lỗi) hoặc Tất cả (cả lệnh chạy được mà có in gì).",
                    "hub.density: Compact (chuột: nhỏ, lệnh và công tắc xếp 2 cột) hoặc Comfy (ngón tay: to, 1 cột).",
                });

                Section(panel, "Bảng lệnh", new[]
                {
                    "Mở bằng ô tìm của trang Lệnh, Ctrl K (Cmd K) hoặc /, cả khi panel đóng. Ô trống: Gần đây và Đã ghim.",
                    "Gõ vài chữ của tên, không cần dấu: gtl ra goto level, cfg ra config. Chữ gõ phải ở đầu từ, liền nhau hoặc trong cùng một từ — không nhảy vào giữa từ khác. Tên đúng chữ gõ lên đầu. Gõ cả nhóm cũng được: coin add.",
                    "Gõ tham số sau tên: goto 30, coin 50000, fps off (on/off/bật/tắt/1/0), quality lo (enum, lựa chọn theo chữ đầu).",
                    "Enter: chạy; lệnh cần tham số mà chưa gõ thì điền tên rồi chờ; giá trị bool thì bật/tắt; số thì điền tên; chỉ đọc thì copy. Lệnh cần xác nhận: Enter hai lần.",
                    "Shift+Enter: ghim / bỏ ghim đúng dòng đó. Tab: điền tên. Lên / Xuống: chọn dòng. Esc: đóng.",
                    "Có cả lệnh của hub: Mở Log, Mở Công cụ dev, mật độ Gọn / Thoáng, cỡ chữ, dòng kết quả, Nửa / Toàn màn, đổi phía, Copy / Dán bộ ghim, Trợ giúp.",
                });

                Section(panel, "Bàn phím (máy đã mở khoá)", new[]
                {
                    "` hoặc F1: mở / đóng panel (hub đang ẩn thì hiện lại).",
                    "Ctrl K / Cmd K, /: bảng lệnh. Alt 1–9: chạy ghim thứ N, panel mở hay đóng.",
                    "Esc: đóng bảng lệnh, rồi lùi trang (menu …), rồi hạ một nấc: Toàn màn → Nửa màn → đóng.",
                    "Trong panel: Lên / Xuống chọn dòng (viền xanh ngọc); Enter / Space chạy, bật/tắt, vào ô số, chạy ô tham số, đổi lựa chọn; Trái / Phải bước số (Shift ×10), đổi lựa chọn; P ghim / bỏ ghim; Alt+Lên / Xuống ở Đã ghim đổi chỗ ghim.",
                    "Trong ô số / ô tham số của hub: Lên / Xuống tăng giảm, Enter chốt (ô tham số: chạy), Esc huỷ chữ đang gõ và rời ô (không gán).",
                    "Nửa màn: phím dòng (Lên / Xuống, Enter, Trái / Phải, P) chỉ ăn sau khi bấm vào panel, mở panel bằng phím, hoặc Lên / Xuống lúc chuột nằm trên panel; bấm vào game là trả phím cho game.",
                    "Đang gõ ở ô nhập của game thì hub không nghe phím nào.",
                });
            }, searchable: false);
        }

        /// Thụt lề treo: dòng bị xuống hàng thẳng với chữ của mục, không dính lề trái như gạch đầu dòng — mới tách được
        /// từng mục khi đọc lướt.
        private static void Section(DebugHubPanel panel, string title, IEnumerable<string> lines)
        {
            panel.AddText($"<b>{title}</b>");
            panel.AddText("<size=90%>" + string.Join("\n", lines.Select(line => $"–<indent=1.1em>{line}</indent>")) + "</size>");
        }

        /// Bảng tra address (README › Advanced). Bấm một dòng là copy ví dụ để sửa rồi dán vào Objects › Nhập address….
        internal static DebugPage AddressSyntax()
        {
            return new DebugPage("Cú pháp address", panel =>
            {
                panel.AddCopyRow("Lệnh giá trị đã đăng ký", "@economy.coin");
                panel.AddCopyRow("Instance thứ i đang sống, kể cả inactive", "#UnityEngine.Camera[0].fieldOfView");
                panel.AddCopyRow("Member static, tên type đầy đủ", "Namespace.Type.Member");
                panel.AddCopyRow("Biến đã lưu ở … › Lưu vào $…", "$player.health");
                panel.AddCopyRow("Phần tử list, mảng; mảng nhiều chiều cách bằng dấu cách", "$board.Cells[1 2]");
                panel.AddCopyRow("Khoá dictionary có dấu chấm thì để trong nháy", "$save.Map[\"a.b\"]");
                panel.AddCopyRow("Gọi method, có type argument", "$go.GetComponent<UnityEngine.Light>()");
                panel.AddCopyRow("Nhiều overload cùng số tham số: chọn bằng {n}", "Namespace.Type.Pick{1}(5)");
                panel.AddCopyRow("Chữ thật bắt đầu bằng $ trong đối số: viết $$", "Namespace.Type.Say($$5)");
            }, searchable: false);
        }

        /// Mọi lệnh đã đăng ký, mỗi nhóm gốc một khối, cùng thứ tự với cây lệnh (CommandsPage.Rows, có priority).
        /// Không gọi getter: Help là chỗ tra, giá trị đã hiện trên chính row của nó — và getter của game có thể có side effect.
        internal static DebugPage Commands()
        {
            return new DebugPage("Tất cả lệnh", panel =>
            {
                var all = DebugRegistry.All;
                if (all.Count == 0)
                {
                    panel.AddText("Chưa có command nào.");
                    return;
                }

                foreach (var row in CommandsPage.Rows(all, Array.Empty<string>()))
                {
                    var entries = new List<DebugRegistry.Entry>();
                    Collect(all, row, Array.Empty<string>(), entries);
                    // Tên nhóm mờ, như tiêu đề mục ở trang Lệnh: khác hẳn đường dẫn lệnh in đậm bên dưới.
                    if (row.Folder != null) panel.AddText($"<color={Palette.MUTED}><b>{row.Folder}</b></color>");
                    panel.AddText(string.Join(GAP, entries.ConvertAll(Describe)));
                }
            }, searchable: false);
        }

        private static void Collect(IReadOnlyList<DebugRegistry.Entry> all, CommandsPage.Row row, string[] prefix,
            List<DebugRegistry.Entry> into)
        {
            if (row.Entry != null)
            {
                into.Add(row.Entry);
                return;
            }
            var inside = prefix.Append(row.Folder).ToArray();
            foreach (var child in CommandsPage.Rows(all, inside)) Collect(all, child, inside, into);
        }

        private static string Describe(DebugRegistry.Entry entry)
        {
            var line = new StringBuilder("<b>").Append(entry.Path).Append("</b>");
            switch (entry.Node)
            {
                case ActionNode action:
                    foreach (var parameter in action.Parameters)
                        line.Append(" [").Append(DebugValues.ReadableName(parameter.Type)).Append(' ').Append(parameter.Name).Append(']');
                    break;

                case ValueNode value:
                    line.Append(" : ").Append(DebugValues.ReadableName(value.Declared));
                    if (value.Set == null) line.Append(" (chỉ đọc)");
                    break;

                case FolderNode:
                    line.Append(" ›");
                    break;

                case WidgetNode:
                    line.Append(" (hiển thị)");
                    break;
            }
            if (!string.IsNullOrEmpty(entry.Node.Description))
                line.Append("\n<size=85%><color=").Append(Palette.DIM).Append('>').Append(entry.Node.Description).Append("</color></size>");
            return line.ToString();
        }
    }
}
