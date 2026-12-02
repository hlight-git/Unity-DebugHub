namespace Hlight.Debug.Hub
{
    /// Tắt cả hub cho một build: thêm Scripting Define `DEBUG_HUB_DISABLE` vào Player Settings / Build Profile của build đó
    /// (thường là bản store). Khi bật:
    /// - lúc build, object DebugHub bị gỡ khỏi scene (<c>Hlight.Debug.Hub.Editor.HubBuildProcessor</c>): password hash và
    ///   trang tự mở khoá không vào build;
    /// - không ghi log, không hỏi nguồn cài, không gửi request mạng, không đổi handler os_log của iOS;
    /// - API (<c>DebugHub.Add</c>, <c>AddValue</c>, <c>GroupSummary</c>, <c>PinSet</c>…) vẫn compile và trả node như cũ nhưng
    ///   không đăng ký gì: code cheat của game khỏi bọc <c>#if</c>. <c>DebugHub.Execute</c> trả false.
    ///
    /// Không bật thì hub y như cũ. Define đi theo nền tảng / Build Profile đang chọn nên Play trong Editor cũng không có hub.
    internal static class HubBuild
    {
        /// Property chứ không const: `if (HubBuild.Disabled) return;` với const là cảnh báo "unreachable code" ở mọi chỗ.
#if DEBUG_HUB_DISABLE
        internal static bool Disabled => true;
#else
        internal static bool Disabled => false;
#endif
    }
}
