using System;

namespace Hlight.Debug.Hub
{
    /// P3g: vỏ UI Toolkit của bàn phím hub (`` ` ``/F1, Ctrl/Cmd+K, `/`, Alt+1–9, Esc theo tầng, phím dòng trong panel). DebugHub
    /// tạo nó lúc mở khoá như bản uGUI; chưa đọc phím nào.
    internal sealed class HubKeyboard
    {
        /// Máy đã mở khoá chưa (DebugHub gắn).
        internal Func<bool> Unlocked { get; set; } = () => true;

        /// P3g: nghe phím cho <paramref name="panel"/>.
        internal HubKeyboard(DebugHubPanel panel) { }

        /// P3g: đọc phím mỗi frame (DebugHub.Update gọi).
        internal void Tick(float now) { }
    }
}
