namespace Hlight.Debug.Hub
{
    /// Bảng lệnh (<see cref="CommandPalette"/>) ở lớp Palette của HubDocument: cạnh panel chứ không trong panel — mở được khi panel đóng.
    public partial class DebugHubPanel
    {
        private CommandPalette palette;

        /// Bảng lệnh; dựng lần đầu có người hỏi.
        internal CommandPalette PaletteBox => palette ??= new CommandPalette(this, document.Layer(HubLayer.Palette));

        internal bool PaletteOpen => palette != null && palette.IsOpen;

        /// Mở bảng lệnh (ô tìm của trang Lệnh; Ctrl/Cmd+K, `/` của HubKeyboard). <paramref name="typed"/>: phím vừa mở nó (`/`, `k`), để không
        /// lọt vào ô gõ. Mật độ / cỡ của hub áp trước (bong bóng có thể chưa hiện lần nào trong phiên). Panel giữ nguyên (đóng thì vẫn đóng).
        internal void OpenPalette(char typed = '\0')
        {
            Preparing?.Invoke();
            PaletteBox.Open(typed);
        }

        internal void ClosePalette() => palette?.Close();

        /// Nhịp của bảng lệnh (lên cò hết hạn, giữ con trỏ trong ô, vùng an toàn): DebugHub.Update gọi mỗi frame — bảng sống cả khi
        /// panel đóng nên không nhờ Update của panel.
        internal void TickPalette(float now)
        {
            if (palette != null && palette.IsOpen) palette.Tick(now);
        }
    }
}
