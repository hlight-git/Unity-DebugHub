using System;

namespace Hlight.Debug.Hub
{
    /// P3e: vỏ UI Toolkit của dock ghim (cột chip cạnh bong bóng trên màn game). Chưa dựng gì: <see cref="Create"/> trả null nên
    /// DebugHub không có dock, Alt+N không chạy ghim. Hai cài đặt (`hub.pins`, thu gọn) là dữ liệu nên đã lưu / đọc thật.
    internal sealed class PinDock
    {
        internal const string ENABLED_KEY = "DebugHub.PinDock";
        internal const string COLLAPSED_KEY = "DebugHub.PinDockCollapsed";

        private static bool? savedEnabled;
        private static bool? savedCollapsed;

        /// `hub.pins`: dock có hiện hay không (mặc định có). Lưu `DebugHub.PinDock` trong HubStore, đọc lần đầu có người hỏi.
        internal static bool Enabled
        {
            get => savedEnabled ??= HubStore.GetInt(ENABLED_KEY, 1) == 1;
            set
            {
                savedEnabled = value;
                HubStore.SetInt(ENABLED_KEY, value ? 1 : 0);
                HubPrefs.Save();
            }
        }

        /// Dock thu gọn còn chip "N ghim". Lưu `DebugHub.PinDockCollapsed`. Ghim thêm một lệnh thì mở ra.
        internal static bool Collapsed
        {
            get => savedCollapsed ??= HubStore.GetInt(COLLAPSED_KEY, 0) == 1;
            set
            {
                if (Collapsed == value) return;
                savedCollapsed = value;
                HubStore.SetInt(COLLAPSED_KEY, value ? 1 : 0);
                HubPrefs.Save();
            }
        }

        /// Quên bản đã đọc của hai cờ trên. Cho test.
        internal static void Unload()
        {
            savedEnabled = null;
            savedCollapsed = null;
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Unload();

        /// P3e: dựng dock trong lớp riêng của HubDocument. Chưa có: null.
        internal static PinDock Create(DebugHubPanel panel, Func<bool> hubVisible, Func<bool> bubbleDragging) => null;

        /// P3e: dựng lại chip ở nhịp kế.
        internal void MarkDirty() { }

        /// P3e: chạy ghim thứ <paramref name="index"/> như bấm chip (Alt+1–9).
        internal bool Activate(int index) => false;

        /// P3e: gỡ dock khỏi HubDocument.
        internal void Release() { }
    }
}
