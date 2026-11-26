using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Dòng kết quả của command: một dòng chữ nhỏ nổi cạnh bong bóng, như bóng thoại của chat head.
    ///
    /// Nằm ngoài panel (con của root hub, không phải của Panel) vì command mặc định đóng panel sau khi chạy: để trong panel thì đóng
    /// xong là không thấy kết quả. **Không chặn chạm** (không phần tử nào là raycast target — chạm xuyên xuống game) và **không bấm
    /// được**: toàn văn nằm ở trang Log, nên ở đây chỉ cần cắt ngắn. Hiện khi nào là luật của <see cref="ResultLine"/>.
    ///
    /// Chỗ: cạnh bong bóng, phía trong màn hình, kẹp trong vùng an toàn; đứng ở phía **ngược** với dock ghim (dock mọc lên thì dòng này
    /// nằm từ đỉnh bong bóng xuống, mọc xuống thì từ đáy bong bóng lên) nên không đè dock. Bong bóng ẩn thì về giữa đáy màn hình như
    /// trước. Tự ẩn sau <see cref="SUCCESS_SECONDS"/> (thành công) / <see cref="ERROR_SECONDS"/> (lỗi).
    public class DebugHubToast : MonoBehaviour
    {
        internal const float SUCCESS_SECONDS = 1.5f;
        internal const float ERROR_SECONDS = 3f;

        /// Đơn vị canvas Thoáng (1080 ngang), như mọi hằng layout của hub; Gọn nhỏ theo CanvasScaler.
        internal const float GAP = 16f;
        internal const float EDGE = 8f;
        internal const float MAX_WIDTH = 560f;
        internal const float MIN_WIDTH = 180f;
        internal const float MIN_HEIGHT = 64f;
        internal const float MAX_HEIGHT = 220f;
        internal const float PAD_X = 22f;
        internal const float PAD_Y = 14f;

        /// Khi không có bong bóng: cách đáy vùng an toàn bấy nhiêu (như dòng kết quả cũ).
        internal const float FALLBACK_BOTTOM = 40f;

        private static readonly Color ErrorColor = new Color(1f, 0.42f, 0.42f);

        [SerializeField] private TMP_Text label;
        [Tooltip("Không dùng nữa (dòng kết quả không bấm được); giữ để prefab cũ không mất tham chiếu.")]
        [SerializeField] private Button button;
        [Tooltip("Dài hơn thì cắt; toàn văn xem ở trang log.")]
        [SerializeField] private int characterLimit = 120;

        private Color normalColor;
        private Coroutine hide;
        private bool configured;
        private Func<RectTransform> bubble;
        private Func<RectTransform, float?> floor;

        /// Hiện dòng này bao lâu theo loại.
        internal static float DurationOf(bool error) => error ? ERROR_SECONDS : SUCCESS_SECONDS;

        /// Bong bóng để dòng bám theo (hỏi mỗi lần hiện). null / bong bóng ẩn = vị trí cũ ở giữa đáy.
        internal void SetBubble(Func<RectTransform> source) => bubble = source;

        /// Mép dưới tối thiểu của dòng (toạ độ local của cha), hỏi mỗi lần hiện: window giữ mở đáy màn hình thì dòng đứng trên nó.
        /// Hàm trả null = không có giới hạn.
        internal void SetFloor(Func<RectTransform, float?> source) => floor = source;

        /// Chỗ dòng đang đứng, trong toạ độ local của cha. Test đọc.
        internal Rect PlacedRect { get; private set; }

        /// Tắt raycast của mọi thành phần và nút bấm. Làm bằng code, không chỉ ở prefab: prefab cũ / bản chép vẫn đúng. Gọi lại không hại.
        private void Configure()
        {
            if (configured) return;
            configured = true;
            normalColor = label.color;
            foreach (var graphic in GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            if (button)
            {
                button.interactable = false;
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
            }
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Ellipsis;
            var rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(PAD_X, PAD_Y);
            rect.offsetMax = new Vector2(-PAD_X, -PAD_Y);
        }

        public void Show(string text, bool error)
        {
            if (string.IsNullOrEmpty(text))
            {
                Hide();
                return;
            }

            // SetActive trước khi chạm field: prefab để object này tắt nên Awake chỉ chạy ở đây,
            // và StartCoroutine cũng chỉ chạy được khi object đang bật.
            gameObject.SetActive(true);
            Configure();

            label.text = Truncate(text, characterLimit);
            label.color = error ? ErrorColor : normalColor;
            Place();

            if (hide != null) StopCoroutine(hide);
            hide = null;

            // EditMode test không tick player loop nên coroutine không bao giờ resume sau yield.
            if (Application.isPlaying) hide = StartCoroutine(HideAfter(DurationOf(error)));
        }

        /// Cắt ở giới hạn nhưng không cắt giữa một tag `<…>` (lỗi được tô bằng `<color>`): nửa tag hiện ra
        /// thành chữ rác. Tag mở mà mất tag đóng thì TMP vẫn hiện đúng.
        internal static string Truncate(string text, int limit)
        {
            if (limit <= 0 || text.Length <= limit) return text;
            var cut = limit;
            var open = text.LastIndexOf('<', cut - 1);
            if (open >= 0 && text.IndexOf('>', open) >= cut) cut = open;
            if (cut > 0 && char.IsHighSurrogate(text[cut - 1])) cut--;
            return text.Substring(0, cut) + "…";
        }

        public void Hide()
        {
            if (hide != null) StopCoroutine(hide);
            hide = null;
            gameObject.SetActive(false);
        }

        #region Placement

        /// Bề rộng tối đa của dòng khi đứng cạnh bong bóng: chỗ trống phía trong màn hình, không quá <see cref="MAX_WIDTH"/>, không
        /// dưới <see cref="MIN_WIDTH"/> (hẹp hơn thì để kẹp vào vùng an toàn lo).
        internal static float AvailableWidth(Rect area, Rect bubbleRect)
        {
            var right = bubbleRect.center.x >= area.center.x;
            var room = right ? bubbleRect.xMin - GAP - (area.xMin + EDGE) : area.xMax - EDGE - (bubbleRect.xMax + GAP);
            return Mathf.Clamp(room, MIN_WIDTH, MAX_WIDTH);
        }

        /// Chỗ của dòng cạnh bong bóng, trong vùng an toàn <paramref name="area"/> (cùng hệ toạ độ). Bên trong bong bóng theo chiều ngang;
        /// theo chiều dọc ngược với dock (cùng luật hướng của <see cref="PinDock.Place"/>): bong bóng ở nửa dưới thì dock mọc lên, dòng
        /// này có đỉnh = đỉnh bong bóng và nằm xuống; nửa trên thì ngược lại. Luôn kẹp trong vùng an toàn cách mép <see cref="EDGE"/>.
        internal static Rect Place(Rect area, Rect bubbleRect, Vector2 size)
        {
            var right = bubbleRect.center.x >= area.center.x;
            var dockGrowsUp = bubbleRect.center.y < area.center.y;
            var width = Mathf.Min(size.x, Mathf.Max(0f, area.width - 2f * EDGE));
            var height = Mathf.Min(size.y, Mathf.Max(0f, area.height - 2f * EDGE));
            var x = right ? bubbleRect.xMin - GAP - width : bubbleRect.xMax + GAP;
            var y = dockGrowsUp ? bubbleRect.yMax - height : bubbleRect.yMin;
            x = Mathf.Clamp(x, area.xMin + EDGE, Mathf.Max(area.xMin + EDGE, area.xMax - EDGE - width));
            y = Mathf.Clamp(y, area.yMin + EDGE, Mathf.Max(area.yMin + EDGE, area.yMax - EDGE - height));
            return new Rect(x, y, width, height);
        }

        /// Không có bong bóng: giữa đáy vùng an toàn.
        internal static Rect PlaceAtBottom(Rect area, Vector2 size)
        {
            var width = Mathf.Min(size.x, Mathf.Max(0f, area.width - 2f * EDGE));
            return new Rect(area.center.x - width / 2f, area.yMin + FALLBACK_BOTTOM, width, size.y);
        }

        private void Place()
        {
            var rect = (RectTransform)transform;
            var parent = (RectTransform)rect.parent;
            var area = parent ? HubScreen.SafeAreaIn(parent) : new Rect(0f, 0f, Screen.width, Screen.height);
            if (parent && floor?.Invoke(parent) is { } above && above > area.yMin)
                area.yMin = Mathf.Min(above, area.yMax - MIN_HEIGHT - 2f * EDGE);
            var beside = false;
            Rect bubbleRect = default;
            if (parent) beside = HubScreen.BubbleIn(parent, bubble?.Invoke(), out bubbleRect);

            var maxWidth = beside ? AvailableWidth(area, bubbleRect) : Mathf.Min(MAX_WIDTH, area.width - 2f * EDGE);
            var inner = Mathf.Max(1f, maxWidth - 2f * PAD_X);
            var wanted = label.GetPreferredValues(label.text, inner, 0f);
            var size = new Vector2(Mathf.Clamp(Mathf.Min(wanted.x, inner) + 2f * PAD_X, MIN_WIDTH, maxWidth),
                Mathf.Clamp(wanted.y + 2f * PAD_Y, MIN_HEIGHT, MAX_HEIGHT));

            var placed = beside ? Place(area, bubbleRect, size) : PlaceAtBottom(area, size);
            PlacedRect = placed;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = placed.size;
            var center = parent ? parent.rect.center : Vector2.zero;
            rect.anchoredPosition = placed.center - center;
        }

        #endregion

        private IEnumerator HideAfter(float seconds)
        {
            // Realtime: cheat set time scale = 0 thì WaitForSeconds không bao giờ xong.
            yield return new WaitForSecondsRealtime(seconds);
            hide = null;
            gameObject.SetActive(false);
        }
    }
}
