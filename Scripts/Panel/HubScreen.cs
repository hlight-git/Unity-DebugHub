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
    ///
    /// Cũng là **nguồn duy nhất** của cỡ màn, vùng an toàn và dpi cho code hub (không đọc thẳng `Screen.*`): test giả lập một màn cố
    /// định (<see cref="Simulate"/>) để kết quả không phụ thuộc cỡ Game view của editor đang mở. Thông tin máy (DeviceInfo) và trigger mở
    /// khoá vẫn đọc màn thật.
    internal static class HubScreen
    {
        private static Vector2Int? simulatedSize;
        private static Rect? simulatedSafe;
        private static float simulatedDpi;

        /// Đang giả lập (test): cỡ, vùng an toàn, dpi là số giả; HubScale bỏ hệ số Game view.
        internal static bool Simulated => simulatedSize.HasValue;

        internal static int Width => simulatedSize?.x ?? Screen.width;
        internal static int Height => simulatedSize?.y ?? Screen.height;
        internal static float Dpi => simulatedSize.HasValue ? simulatedDpi : Screen.dpi;

        /// Vùng an toàn chưa kẹp (gốc dưới-trái, pixel màn).
        internal static Rect RawSafeArea => simulatedSize.HasValue
            ? simulatedSafe ?? new Rect(0f, 0f, simulatedSize.Value.x, simulatedSize.Value.y)
            : Screen.safeArea;

        internal static Rect SafeArea => Clamp(RawSafeArea, Width, Height);

        /// Test: coi màn là <paramref name="size"/> pixel, vùng an toàn <paramref name="safeArea"/> (mặc định cả màn), dpi
        /// <paramref name="dpi"/>. Panel của test phải vẽ vào RenderTexture cùng cỡ (TestPanel) để layout khớp.
        internal static void Simulate(Vector2Int size, Rect? safeArea = null, float dpi = 420f)
        {
            if (simulatedSize != size) ReleaseTarget();
            simulatedSize = size;
            simulatedSafe = safeArea;
            simulatedDpi = dpi;
        }

        internal static void StopSimulating()
        {
            simulatedSize = null;
            simulatedSafe = null;
            ReleaseTarget();
        }

        private static RenderTexture target;

        /// Test gắn: buộc panel áp lại cỡ sau khi đổi targetTexture (EditMode không có player loop để UI Toolkit tự áp — hàm đó là
        /// internal của UI Toolkit nên test gọi bằng reflection, code hub không đụng).
        internal static System.Action<UnityEngine.UIElements.PanelSettings> ApplySimulated;

        /// RenderTexture cỡ màn giả lập: HubDocument vẽ vào đây khi đang giả lập, để UI Toolkit layout theo cỡ giả chứ không theo Game
        /// view. Dùng chung cho mọi hub dựng trong lúc giả lập (EditMode chỉ cần layout). null khi không giả lập.
        internal static RenderTexture SimulatedTarget
        {
            get
            {
                if (!simulatedSize.HasValue) return null;
                if (target) return target;
                target = new RenderTexture(simulatedSize.Value.x, simulatedSize.Value.y, 0) { name = "DebugHub simulated screen" };
                return target;
            }
        }

        private static void ReleaseTarget()
        {
            if (!target) return;
            target.Release();
            if (Application.isPlaying) Object.Destroy(target);
            else Object.DestroyImmediate(target);
            target = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            simulatedSize = null;
            simulatedSafe = null;
            target = null;
        }

        /// Đặt lề của <paramref name="element"/> (absolute, phủ cả lớp) bằng phần màn ngoài vùng an toàn <paramref name="area"/>, tính
        /// theo phần trăm màn — không phụ thuộc hệ số cỡ, đúng cả khi vẽ vào RenderTexture. Ô FPS, ô log nổi, bảng lệnh dùng.
        internal static void Inset(VisualElement element, Rect area)
        {
            float width = Mathf.Max(1f, Width), height = Mathf.Max(1f, Height);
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
