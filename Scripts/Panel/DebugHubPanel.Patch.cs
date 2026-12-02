using System;

namespace Hlight.Debug.Hub
{
    /// Vá trang đang hiện tại chỗ (spec ⑦): Refresh chạy lại hàm dựng, mỗi Add* lấy lại row ở con trỏ nếu cùng kind + key
    /// thay vì dựng mới — nhịp Live không tạo, không gỡ element nào. Lệch ở đâu là quay về dựng lại toàn bộ như cũ.
    public partial class DebugHubPanel
    {
        private bool patching;
        private bool patchFailed;
        private int patchCursor;
        private bool footerSet;

        /// Row Add* vừa lấy (dựng mới hoặc vá): Attach* gắn vào nó. Khi vá thì không phải row cuối của danh sách.
        private DebugHubRow lastRow;

        /// Số lượt vá được của panel này. Test và bộ đo đọc.
        internal int PatchCount { get; private set; }

        /// Một chỗ cho cả dựng mới lẫn vá: dựng → Spawn row mới; vá → row ở con trỏ nếu cùng kind + key. Lệch thì đánh dấu
        /// hỏng và trả row tạm (không gắn vào cây) để code của trang chạy tiếp mà không lỗi; Refresh sẽ dựng lại toàn bộ.
        private DebugHubRow Acquire(string kind, string cssKind, string key, out bool fresh)
        {
            Settle(lastRow);
            // Row hẹp chỉ là hẹp khi đang dựng lưới (Gọn, trang lưới, không phải kết quả tìm): ngoài lưới nhãn vẫn hai dòng.
            var narrow = nextNarrow && buildingGrid;
            nextNarrow = false;
            if (patching && !patchFailed && patchCursor < spawnedRows.Count)
            {
                var existing = spawnedRows[patchCursor];
                if (existing.kind == kind && existing.key == key && existing.Narrow == narrow)
                {
                    patchCursor++;
                    existing.fresh = false;
                    existing.moreSeen = false;
                    existing.swatchSeen = false;
                    fresh = false;
                    return lastRow = Prepare(existing);
                }
            }
            if (patching) patchFailed = true;
            var row = patching ? new DebugHubRow(cssKind) : Spawn(cssKind);
            row.kind = kind;
            row.key = key;
            row.Narrow = narrow;
            row.fresh = true;
            fresh = true;
            return lastRow = Prepare(row);
        }

        /// Phần chung của mọi row ở mỗi lượt (dựng hay vá): chủ, bậc thụt, cờ của lượt trước về mặc định — Add* / Attach* của lượt này
        /// gán lại.
        private DebugHubRow Prepare(DebugHubRow row)
        {
            row.owner = this;
            row.SetIndent(row.PairRight ? 0 : indentDepth);
            row.chipsSeen = false;
            row.pinSeen = false;
            row.gripSeen = false;
            row.noHover = false;
            if (row.MoreOnHover)
            {
                row.MoreOnHover = false;
                row.RefreshMore();
            }
            if (row.Lit && !HoverEnabled) row.Unlight();
            return row;
        }

        /// Row vừa đi qua còn phần gắn thêm (`…`, ô màu) mà lượt này không gắn nữa: cấu trúc đã đổi.
        private void Settle(DebugHubRow row)
        {
            if (!patching || row == null || row.fresh) return;
            if ((row.more != null && !row.moreSeen) || (row.swatch != null && !row.swatchSeen) ||
                (row.Chips != null && row.Chips.Count > 0 && !row.chipsSeen) || (row.Pin != null && !row.pinSeen) ||
                (row.grip != null && !row.gripSeen)) patchFailed = true;
        }

        /// Vá được thì không row nào bị gỡ — khỏi khôi phục vị trí cuộn. Trang Log, lệch, hay trang ném → false: Refresh dựng
        /// lại toàn bộ (lo cả dòng lỗi và log một lần). Không cần biết row đang hiện là của trang nào: lượt vá chạy lại hàm
        /// dựng của trang trên cùng và gán lại mọi chữ, mọi callback — cùng cấu trúc thì kết quả như dựng lại.
        private bool TryPatch()
        {
            var page = stack.Peek().Page;
            if (page.IsLog || logView.IsOpen) return false;
            // Lưới hai cột bật / tắt (đổi mật độ, qua ngưỡng bề ngang, tìm / thôi tìm): cặp row đổi, dựng lại.
            if (GridWanted(page) != gridBuilt) return false;
            refreshLater = false;
            BeginWidgets();
            ApplyHeader(page);
            patching = true;
            patchFailed = false;
            patchCursor = 0;
            footerSet = false;
            lastRow = null;
            // Tiêu đề mục ghi lại theo lượt này (cùng row nếu vá được); row Đã ghim cũng vậy.
            ClearSectionMarks();
            pinRows.Clear();
            buildingGrid = gridBuilt;
            try
            {
                BuildContent(page);
                Settle(lastRow);
                if (patchCursor != spawnedRows.Count) patchFailed = true;
            }
            catch (Exception exception)
            {
                // ponytail: lệch cấu trúc thì quay về dựng lại im lặng, không log — trang Live mà PatchCount đứng yên là
                // lượt vá nào cũng hỏng, đó là cách nhận ra. Ném thì log; ném chỉ ở đường vá mà dựng lại vẫn qua thì log
                // lại mỗi nhịp (dựng lại xong xoá lastBuildError) — thường là lỗi của chính code vá, ồn là có chủ đích.
                LogBuildError(exception);
                patchFailed = true;
            }
            finally
            {
                patching = false;
                buildingGrid = false;
                nextNarrow = false;
                lastRow = null;
            }
            if (patchFailed) return false;
            if (!footerSet) FooterShown = false;
            lastBuildError = null;
            EndWidgets();
            PatchCount++;
            builtHalf = SheetHalf;
            Builds++;
            return true;
        }
    }
}
