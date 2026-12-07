using System;

namespace Hlight.Debug.Hub
{
    /// Bản đọc gọn của một widget đăng ký (`DebugHub.AddWidget`) cho chỗ không dựng widget: chữ phụ của bảng lệnh, chạm chip / phím
    /// trên ghim. Gọi factory một lần, đọc <see cref="DebugWidget.Readout"/>, Release — không Create, không element. Chip của dock giữ
    /// một instance qua các nhịp thay vì gọi đây mỗi lần (PinDock).
    internal static class WidgetReadout
    {
        /// null khi widget không có bản đọc gọn, factory / getter ném, hay node không có factory.
        internal static string Read(WidgetNode node)
        {
            DebugWidget widget = null;
            try
            {
                widget = node?.Widget?.Invoke();
                return widget?.Readout();
            }
            catch (Exception)
            {
                // Lỗi đầy đủ xem ở row trong panel (dòng lỗi + log một lần); ở đây chỉ là chữ phụ.
                return null;
            }
            finally
            {
                Release(widget);
            }
        }

        internal static void Release(DebugWidget widget)
        {
            if (widget == null) return;
            try { widget.Release(); }
            catch (Exception exception) { UnityEngine.Debug.LogException(exception.Unwrap()); }
        }
    }
}
