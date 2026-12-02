using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Trang log (spec ① §5), gốc của tab Log. Model sống suốt phiên (LogModel.Shared) nên lọc / gộp / xoá giữ nguyên
    /// qua các lần mở. Tìm dùng ô tìm của header như mọi trang khác; thao tác của cả trang nằm trong `⋯`.
    internal static class LogPage
    {
        /// <paramref name="focusSeq"/>: vạch log để nhảy tới lần dựng đầu; 0 = mở ở cuối. Dòng kết quả không còn bấm được (P3f), nên hiện
        /// không đường nào của hub truyền vạch — giữ cho trang Log (P3h) quyết.
        internal static DebugPage Build(long focusSeq = 0)
        {
            var model = LogModel.Shared;
            return new DebugPage("Log",
                panel =>
                {
                    model.Query = string.Empty;
                    panel.ShowLog(model, focusSeq);
                    // Chỉ nhảy lần đầu; lùi từ trang chi tiết về thì giữ chỗ đang đọc.
                    focusSeq = 0;
                },
                (panel, query) =>
                {
                    model.Query = query;
                    panel.ShowLog(model);
                },
                tab: HubTab.Log,
                menu: panel => AddActions(panel, model),
                isLog: true);
        }

        /// Row của trang `⋯` (HubMenu): mỗi thao tác xong thì Pop về trang log.
        private static void AddActions(DebugHubPanel panel, LogModel model)
        {
            panel.AddAction("Copy tất cả", () =>
            {
                GUIUtility.systemCopyBuffer = model.CopyAll(out var kept);
                panel.ShowResult($"đã copy {LogText.Count(kept)} log", false);
                panel.Pop();
            }, "Theo bộ lọc đang bật. Quá dài thì giữ phần mới nhất.");
            if (Sending.CanMessage && model.EntryRowCount > 0)
            {
                panel.AddAction("Gửi qua message", () => panel.Replace(Sending.ForLogs(model)),
                    "Theo bộ lọc đang bật, kèm vào một message. Quá dài thì giữ phần mới nhất.");
            }
            panel.AddAction("Xoá", () =>
            {
                model.Clear();
                panel.Pop();
            }, "Ẩn mọi log tới lúc này. Bấm dòng đầu danh sách để hiện lại.");
        }
    }
}
