using System.Collections.Generic;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// P3f: ảnh chụp cho báo lỗi phải ẩn mọi lớp của hub đúng một frame. Bản uGUI tắt các Canvas của hub; bản UI Toolkit sẽ ẩn
    /// rootVisualElement của HubDocument. Chưa làm: ảnh chụp còn dính hub.
    internal static class HubCanvases
    {
        /// P3f: ẩn hub; trả những gì vừa ẩn để <see cref="Restore"/> bật lại.
        internal static List<Canvas> HideAll() => new();

        internal static void Restore(List<Canvas> hidden) { }
    }
}
