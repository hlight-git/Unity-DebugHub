using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Vùng an toàn đã kẹp vào trong màn hình. Trong Editor, Game view có lúc trả `Screen.safeArea` theo độ phân giải
    /// khác `Screen.width/height` (720×1600 mà safe area 1080×2204): bong bóng, dock ghim tính mép phải từ đó thì nằm
    /// ngoài màn. Trên máy thật hai số khớp nhau, kẹp không đổi gì.
    internal static class HubScreen
    {
        internal static Rect SafeArea => Clamp(Screen.safeArea, Screen.width, Screen.height);

        private static readonly Vector3[] Corners = new Vector3[4];

        /// Vùng an toàn của màn hình trong toạ độ local của canvas <paramref name="root"/> (cùng hệ với <see cref="BubbleIn"/>).
        /// Canvas rỗng / safe area hỏng thì trả cả canvas.
        internal static Rect SafeAreaIn(RectTransform root)
        {
            var rect = root.rect;
            var safe = SafeArea;
            var sx = rect.width / Mathf.Max(1f, Screen.width);
            var sy = rect.height / Mathf.Max(1f, Screen.height);
            var area = Rect.MinMaxRect(rect.xMin + safe.xMin * sx, rect.yMin + safe.yMin * sy,
                rect.xMin + safe.xMax * sx, rect.yMin + safe.yMax * sy);
            return area.width > 0f && area.height > 0f ? area : rect;
        }

        /// Bong bóng trong toạ độ local của canvas <paramref name="root"/>. Đi qua toạ độ màn hình nên không phụ thuộc thước của hai
        /// canvas. false khi không có bong bóng, nó đang ẩn hoặc rect hỏng.
        internal static bool BubbleIn(RectTransform root, RectTransform bubble, out Rect rect)
        {
            rect = default;
            if (!bubble || !bubble.gameObject.activeInHierarchy) return false;
            var canvas = bubble.GetComponentInParent<Canvas>();
            var camera = canvas && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            bubble.GetWorldCorners(Corners);
            var min = RectTransformUtility.WorldToScreenPoint(camera, Corners[0]);
            var max = RectTransformUtility.WorldToScreenPoint(camera, Corners[2]);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, min, null, out var a) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(root, max, null, out var b)) return false;
            rect = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            return rect.width > 0f && rect.height > 0f;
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
