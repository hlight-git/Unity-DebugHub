namespace Hlight.Debug.Hub
{
    /// P3f: vỏ UI Toolkit của ô FPS (`view.fps`). Cài đặt đã lưu thật; ô chưa vẽ.
    internal static class FpsOverlay
    {
        private const string ENABLED_KEY = "DebugHub.FpsOverlay";

        /// Lưu qua phiên như mật độ, bong bóng: đo hiệu năng thường kéo dài nhiều lần mở app.
        internal static bool Enabled
        {
            get => HubStore.GetInt(ENABLED_KEY) == 1;
            set
            {
                HubStore.SetInt(ENABLED_KEY, value ? 1 : 0);
                HubPrefs.Save();
                Refresh();
            }
        }

        /// P3f: hiện / ẩn ô theo <see cref="Enabled"/>. DebugHub gọi lúc khởi động khi máy đã mở khoá.
        internal static void Refresh() { }
    }
}
