using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Loé sáng ngắn khi một row hay chip vừa chạy: lớp màu accent dưới chữ, mờ dần trong <see cref="SECONDS"/> giây rồi tự tắt. Một
    /// Image con riêng (như lớp lên cò) chứ không đổi màu nền: RowHover tô và trả màu nền theo chuột.
    [DisallowMultipleComponent]
    internal sealed class FlashOverlay : MonoBehaviour
    {
        internal const string NAME = "Flash";
        internal const float SECONDS = 0.5f;
        private const float ALPHA = 0.35f;

        private static readonly Color Accent = Palette.Accent.WithAlpha(ALPHA);

        private Image image;
        private float start;

        /// Loé <paramref name="host"/> (row, chip). Tạo lớp lần đầu, lần sau dùng lại.
        internal static void Play(Transform host)
        {
            if (!host) return;
            var found = host.Find(NAME) as RectTransform;
            FlashOverlay flash;
            if (!found)
            {
                var go = new GameObject(NAME, typeof(RectTransform));
                go.layer = host.gameObject.layer;
                found = (RectTransform)go.transform;
                found.SetParent(host, false);
                found.anchorMin = Vector2.zero;
                found.anchorMax = Vector2.one;
                found.offsetMin = found.offsetMax = Vector2.zero;
                var image = go.AddComponent<Image>();
                image.raycastTarget = false;
                // Chip của dock xếp con bằng layout group: lớp phủ không phải một ô trong hàng.
                go.AddComponent<LayoutElement>().ignoreLayout = true;
                flash = go.AddComponent<FlashOverlay>();
                flash.image = image;
            }
            else flash = found.GetComponent<FlashOverlay>();
            // Dưới chữ, trên nền của host (nền là Image của chính host).
            found.SetAsFirstSibling();
            flash.start = Time.unscaledTime;
            flash.image.color = Accent;
            found.gameObject.SetActive(true);
        }

        /// Tắt ngay (row về pool, chip dựng lại).
        internal static void Stop(Transform host)
        {
            var found = host ? host.Find(NAME) : null;
            if (found) found.gameObject.SetActive(false);
        }

        private void Update()
        {
            var t = (Time.unscaledTime - start) / SECONDS;
            if (t >= 1f)
            {
                gameObject.SetActive(false);
                return;
            }
            image.color = new Color(Accent.r, Accent.g, Accent.b, ALPHA * (1f - t));
        }
    }
}
