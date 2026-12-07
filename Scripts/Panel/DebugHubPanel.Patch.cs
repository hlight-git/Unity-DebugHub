using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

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
                    fresh = false;
                    return lastRow = Prepare(existing);
                }
            }
            var row = patching ? new DebugHubRow(cssKind) : Spawn(cssKind);
            row.kind = kind;
            row.key = key;
            row.Narrow = narrow;
            if (patching) FailPatch(row, reason: "thứ tự / số row đổi");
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
            row.touched = RowPart.None;
            row.noHover = false;
            if (row.MoreOnHover)
            {
                row.MoreOnHover = false;
                row.RefreshMore();
            }
            if (row.Lit && !HoverEnabled) row.Unlight();
            return row;
        }

        /// Row vừa đi qua còn phần gắn thêm (`…`, ô màu, chip, ghim, tay nắm) mà lượt này không gắn nữa: cấu trúc đã đổi.
        private void Settle(DebugHubRow row)
        {
            if (!patching || row == null || row.fresh) return;
            var stale = row.Present & ~row.touched;
            if (stale != RowPart.None) FailPatch(row, stale);
        }

        /// Lượt vá này không vá được: Refresh sẽ dựng lại toàn bộ. Ghi chỗ lệch đầu tiên để cảnh báo trang Live dựng lại mãi
        /// (<see cref="WarnLiveMisses"/>). Tên hàm / file / dòng là hằng lúc biên dịch: không tốn gì trên đường vá.
        private void FailPatch(DebugHubRow row = null, RowPart stale = RowPart.None, string reason = null,
            [CallerMemberName] string member = null, [CallerFilePath] string file = null, [CallerLineNumber] int line = 0)
        {
            if (patching && !patchFailed)
            {
                miss = new PatchMiss(row ?? lastRow, stale, reason, member, file, line);
            }
            patchFailed = true;
        }

        /// Chỗ lượt vá gần nhất bị lệch. Chuỗi mô tả chỉ ghép khi cảnh báo (hay test hỏi).
        private readonly struct PatchMiss
        {
            private readonly string kind;
            private readonly string key;
            private readonly RowPart stale;
            private readonly string reason;
            private readonly string member;
            private readonly string file;
            private readonly int line;

            internal PatchMiss(DebugHubRow row, RowPart stale, string reason, string member, string file, int line)
            {
                kind = row?.kind;
                key = row?.key;
                this.stale = stale;
                this.reason = reason;
                this.member = member;
                this.file = file;
                this.line = line;
            }

            public override string ToString()
            {
                var where = kind == null ? "cuối trang" : $"row {kind} \"{key}\"";
                var why = stale != RowPart.None ? $"lượt này không gắn lại {stale} (lượt trước có)" : reason ?? "cấu trúc row đổi";
                var at = string.IsNullOrEmpty(file) ? member : $"{member} ({System.IO.Path.GetFileName(file)}:{line})";
                return $"{where}: {why} — {at}";
            }
        }

        private PatchMiss miss;

        /// Chỗ lệch của lượt vá hỏng gần nhất (test đọc).
        internal string LastPatchMiss => miss.ToString();

        /// Trang Live hỏng vá chừng này nhịp liền thì cảnh báo (bản dev): mỗi nhịp đều dựng lại toàn bộ — tốn GC, mất trạng thái
        /// element (cuộn ngang, chữ đang chọn). Một hai nhịp hỏng là bình thường (cấu trúc đổi thật).
        internal const int LIVE_MISS_WARN = 3;

        private int liveMisses;
        private string liveMissTitle;
        private readonly HashSet<string> liveMissWarned = new();

        /// Đếm nhịp Live hỏng vá liền nhau của cùng trang; tới <see cref="LIVE_MISS_WARN"/> thì cảnh báo một lần cho trang đó.
        private void WarnLiveMisses(DebugPage page, bool failed)
        {
            if (!page.Live || !failed)
            {
                liveMisses = 0;
                return;
            }
            if (page.Title != liveMissTitle)
            {
                liveMissTitle = page.Title;
                liveMisses = 0;
            }
            if (++liveMisses < LIVE_MISS_WARN || !(Application.isEditor || UnityEngine.Debug.isDebugBuild)) return;
            if (!liveMissWarned.Add(page.Title ?? string.Empty)) return;
            var message = $"[DebugHub] Trang Live \"{page.Title}\" dựng lại {liveMisses} nhịp liền thay vì vá tại chỗ (tốn GC mỗi nhịp). " +
                $"Chỗ lệch: {miss}. Giữ cùng số row, cùng thứ tự và cùng phần gắn thêm qua các nhịp thì trang vá được.";
            LogRecorder.Unrecorded(() => UnityEngine.Debug.LogWarning(message));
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
            miss = default;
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
                if (patchCursor != spawnedRows.Count) FailPatch(reason: "trang ít row hơn lượt trước");
            }
            catch (Exception exception)
            {
                // Lệch cấu trúc thì quay về dựng lại, không log mỗi lần (trang Live hỏng mãi có WarnLiveMisses). Ném thì log;
                // ném chỉ ở đường vá mà dựng lại vẫn qua thì log lại mỗi nhịp (dựng lại xong xoá lastBuildError) — thường là
                // lỗi của chính code vá, ồn là có chủ đích.
                LogBuildError(exception);
                FailPatch(reason: "hàm dựng ném " + exception.GetType().Name);
            }
            finally
            {
                patching = false;
                buildingGrid = false;
                nextNarrow = false;
                lastRow = null;
            }
            WarnLiveMisses(page, patchFailed);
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
