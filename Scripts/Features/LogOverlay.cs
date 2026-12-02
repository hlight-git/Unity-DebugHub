namespace Hlight.Debug.Hub
{
    /// P3f: vỏ UI Toolkit của ô log nổi (`view.logs`). Cài đặt đã lưu thật; ô chưa vẽ.
    internal static class LogOverlay
    {
        private const string ENABLED_KEY = "DebugHub.LogOverlay";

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
