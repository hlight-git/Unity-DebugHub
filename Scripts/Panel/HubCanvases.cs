using System.Collections.Generic;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Mọi canvas của hub (prefab, dock ghim, ô FPS, ô log nổi): ảnh chụp cho báo lỗi tắt chúng trong một frame để ảnh là màn
    /// game sạch. Canvas tự đăng ký lúc dựng; canvas đã huỷ tự rụng.
    internal static class HubCanvases
    {
        private static readonly List<Canvas> canvases = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => canvases.Clear();

        internal static void Add(Canvas canvas)
        {
            if (canvas && !canvases.Contains(canvas)) canvases.Add(canvas);
        }

        /// Tắt mọi canvas đang bật; trả đúng những cái vừa tắt để <see cref="Restore"/> chỉ bật lại chúng.
        internal static List<Canvas> HideAll()
        {
            canvases.RemoveAll(canvas => !canvas);
            var hidden = new List<Canvas>();
            foreach (var canvas in canvases)
            {
                if (!canvas.enabled) continue;
                canvas.enabled = false;
                hidden.Add(canvas);
            }
            return hidden;
        }

        internal static void Restore(List<Canvas> hidden)
        {
            if (hidden == null) return;
            foreach (var canvas in hidden)
            {
                if (canvas) canvas.enabled = true;
            }
        }
    }
}
