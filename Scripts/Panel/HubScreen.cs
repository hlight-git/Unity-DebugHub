using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Vùng an toàn đã kẹp vào trong màn hình. Trong Editor, Game view có lúc trả `Screen.safeArea` theo độ phân giải
    /// khác `Screen.width/height` (720×1600 mà safe area 1080×2204): bong bóng, dock ghim tính mép phải từ đó thì nằm
    /// ngoài màn. Trên máy thật hai số khớp nhau, kẹp không đổi gì.
    ///
    /// Phần logic của HubScreen bản uGUI. Hai hàm đổi toạ độ sang canvas của bản uGUI (`SafeAreaIn`, `BubbleIn`, RectTransform) không
    /// mang sang: ngăn kéo đặt vùng an toàn bằng phần trăm màn hình (DebugHubPanel.PlaceSafeArea); bong bóng tự đổi bằng tỉ lệ màn / panel.
    internal static class HubScreen
    {
        internal static Rect SafeArea => Clamp(Screen.safeArea, Screen.width, Screen.height);

        /// Đặt lề của <paramref name="element"/> (absolute, phủ cả lớp) bằng phần màn ngoài vùng an toàn <paramref name="area"/>, tính
        /// theo phần trăm màn — không phụ thuộc hệ số cỡ, đúng cả khi vẽ vào RenderTexture. Ô FPS, ô log nổi, bảng lệnh dùng.
        internal static void Inset(VisualElement element, Rect area)
        {
            float width = Mathf.Max(1f, Screen.width), height = Mathf.Max(1f, Screen.height);
            var style = element.style;
            style.left = Length.Percent(area.xMin / width * 100f);
            style.right = Length.Percent((width - area.xMax) / width * 100f);
            style.top = Length.Percent((height - area.yMax) / height * 100f);
            style.bottom = Length.Percent(area.yMin / height * 100f);
        }

        internal static Rect Clamp(Rect safe, float width, float height)
        {
            if (width <= 0f || height <= 0f) return safe;
            var xMin = Mathf.Clamp(safe.xMin, 0f, width);
            var yMin = Mathf.Clamp(safe.yMin, 0f, height);
            var xMax = Mathf.Clamp(safe.xMax, xMin, width);
            var yMax = Mathf.Clamp(safe.yMax, yMin, height);
            // Safe area hỏng hẳn (rỗng sau khi kẹp) thì lấy cả màn.
            if (xMax - xMin < 1f || yMax - yMin < 1f) return new Rect(0f, 0f, width, height);
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }
    }
}
