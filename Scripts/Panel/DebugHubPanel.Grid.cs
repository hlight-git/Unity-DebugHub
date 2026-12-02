using System;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Lưới hai cột của mật độ Gọn (P3c): trên trang lưới (trang Lệnh, trang thư mục, trang của FolderNode — không phải kết quả tìm),
    /// mỗi cặp row hẹp **liền nhau** (NodeRenderer.IsNarrow: lệnh chạy ngay, công tắc) vào một hàng chung, chia đôi bề ngang. Row hẹp lẻ
    /// giữ cả hàng; tiêu đề mục và row rộng cắt mạch. Chỉ khi window rộng ≥ <see cref="GRID_MIN_WINDOW_WIDTH"/> đơn vị panel.
    ///
    /// Ghép lúc dựng lại (một VisualElement "Pair" mỗi cặp); lượt vá giữ nguyên cặp — cờ hẹp của row là một phần của khoá vá, và lưới
    /// bật / tắt thì TryPatch trả false (dựng lại).
    public partial class DebugHubPanel
    {
        /// Window hẹp hơn chừng này (đơn vị panel, cùng thước với nhãn row 54) thì lưới Gọn về một cột: mỗi cột cần ~18 ký tự nhãn
        /// cộng công tắc. Đo theo đơn vị panel chứ không theo pixel: đơn vị panel theo cỡ chữ thật (PanelSettings.scale = HubScale), nên đây là số
        /// chữ vừa một cột.
        internal const float GRID_MIN_WINDOW_WIDTH = 1400f;

        /// Ngưỡng đang dùng; test đặt 0 (lưới luôn bật) hoặc rất lớn (luôn một cột).
        internal float GridMinWindowWidth { get; set; } = GRID_MIN_WINDOW_WIDTH;

        /// Đang dựng một trang lưới: Acquire đánh dấu row hẹp (<see cref="nextNarrow"/>) để PairNarrowRows ghép. Chỉ đúng trong lượt dựng.
        private bool buildingGrid;

        /// Trang đang hiện được dựng thành lưới (lượt vá phải giữ đúng như vậy).
        private bool gridBuilt;

        /// Add* vừa báo row sắp lấy là row hẹp (AddAction / AddToggle). Acquire đọc rồi xoá.
        private bool nextNarrow;

        /// Bề ngang window lần đo gần nhất (đơn vị panel); 0 = chưa đo.
        private float knownWindowWidth;

        /// Trang này lúc này có dựng thành lưới không: Gọn, trang lưới, đang duyệt (không tìm), window đủ rộng.
        private bool GridWanted(DebugPage page) =>
            density == DebugHubDensity.Compact && page.Grid && (string.IsNullOrEmpty(query) || !page.Searchable) &&
            WideEnoughForGrid();

        /// Window đủ rộng cho hai cột. Chưa đo được bề ngang (chưa layout lần nào) thì một cột: lần layout đầu đo ra rộng thì
        /// OnWindowSized dựng lại thành lưới.
        private bool WideEnoughForGrid()
        {
            if (GridMinWindowWidth <= 0f) return true;
            var width = window?.layout.width ?? float.NaN;
            if (width > 0f) knownWindowWidth = width;
            return knownWindowWidth >= GridMinWindowWidth;
        }

        /// Bề ngang window đổi (xoay máy, đổi cỡ Game view, đổi cỡ chữ / mật độ, nấc ngăn kéo): qua ngưỡng lưới thì dựng lại trang (giữ
        /// stack, vị trí cuộn). Hẹn sang lượt sau: không dựng lại giữa lượt layout.
        private void OnWindowSized(GeometryChangedEvent e)
        {
            if (e.newRect.width > 0f) knownWindowWidth = e.newRect.width;
            if (!GridStale()) return;
            window.schedule.Execute(() =>
            {
                if (GridStale()) Refresh();
            });
        }

        private bool GridStale() =>
            IsOpen && stack.Count > 0 && !logView.IsOpen && GridWanted(stack.Peek().Page) != gridBuilt;

        /// Dựng <paramref name="build"/> mà không ghép row hẹp thành hai cột (mục Đã ghim: row có tay nắm và số thứ tự).
        internal void WithoutGrid(Action build)
        {
            var was = buildingGrid;
            buildingGrid = false;
            try { build?.Invoke(); }
            finally { buildingGrid = was; }
        }

        /// Mỗi cặp row hẹp liền nhau vào một hàng chung. Row ẩn (AddText rỗng) không cắt mạch.
        private void PairNarrowRows()
        {
            DebugHubRow waiting = null;
            foreach (var row in spawnedRows)
            {
                if (!row.Shown()) continue;
                if (!row.Narrow)
                {
                    waiting = null;
                    continue;
                }
                if (waiting == null)
                {
                    waiting = row;
                    continue;
                }
                Pair(waiting, row);
                waiting = null;
            }
        }

        /// Hàng lấy đúng chỗ của row trái; hai cột bằng nhau bất kể chữ dài ngắn (USS: flex-basis 0, grow 1). Row phải không thụt.
        private void Pair(DebugHubRow left, DebugHubRow right)
        {
            var content = scroll.contentContainer;
            var pair = new VisualElement { name = "Pair" };
            pair.AddToClassList("row-pair");
            content.Insert(content.IndexOf(left), pair);
            pair.Add(left);
            pair.Add(right);
            left.AddToClassList("row--pair-left");
            right.AddToClassList("row--pair-right");
            right.PairRight = true;
            right.SetIndent(0);
        }

        /// Hàng hai cột chứa row này; null khi row giữ cả hàng. Test đọc.
        internal static VisualElement PairOf(DebugHubRow row) =>
            row?.parent != null && row.parent.ClassListContains("row-pair") ? row.parent : null;
    }
}
