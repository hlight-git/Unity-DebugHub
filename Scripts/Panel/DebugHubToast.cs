using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Dòng kết quả của command: một dòng chữ nhỏ nổi cạnh bong bóng, như bóng thoại của chat head.
    ///
    /// Nằm ngoài panel (lớp Toast của HubDocument, trên cùng) vì command mặc định đóng panel sau khi chạy: để trong panel thì đóng xong
    /// là không thấy kết quả. **Không chặn chạm** (mọi element `pickingMode = Ignore` — chạm xuyên xuống game) và **không bấm được**:
    /// toàn văn nằm ở trang Log, nên ở đây chỉ cần cắt ngắn. Hiện khi nào là luật của <see cref="ResultLine"/> (DebugHubPanel.ShowResult).
    ///
    /// Chỗ: cạnh bong bóng, phía trong màn hình, kẹp trong vùng an toàn; đứng ở phía **ngược** với dock ghim (cùng luật hướng của
    /// <see cref="PinDock.Place"/>: dock mọc lên thì dòng này nằm từ đỉnh bong bóng xuống, mọc xuống thì từ đáy bong bóng lên) nên không đè
    /// dock. Bong bóng ẩn thì về giữa đáy vùng an toàn. Ngăn Nửa màn neo Dưới đang mở thì dòng đứng trên mép ngăn (<see cref="SetFloor"/>).
    /// Tự ẩn sau <see cref="SUCCESS_SECONDS"/> (thành công) / <see cref="ERROR_SECONDS"/> (lỗi), cộng thời gian đọc phần chữ dài hơn
    /// <see cref="GLANCE_CHARS"/> ký tự, giờ thật (<see cref="DurationOf(bool, string)"/>). Hiện / ẩn mờ dần <see cref="FADE_SECONDS"/>.
    ///
    /// Toán chỗ đứng giữ hệ y-lên của bản uGUI (Place, test port nguyên); đổi sang toạ độ panel (gốc trên-trái, y xuống) lúc gán style.
    /// Cỡ theo PanelSettings của hub như mọi lớp: hằng dưới đây là đơn vị panel (canvas 1080 cũ).
    public class DebugHubToast : MonoBehaviour
    {
        internal const float SUCCESS_SECONDS = 1.5f;
        internal const float ERROR_SECONDS = 3f;

        /// Chừng này ký tự đọc kịp trong thời gian gốc; mỗi ký tự thêm cộng <see cref="SECONDS_PER_CHAR"/> (~25 ký tự / giây).
        internal const int GLANCE_CHARS = 24;
        internal const float SECONDS_PER_CHAR = 0.04f;

        /// Trần: thành công / lỗi dài cỡ nào cũng không đứng quá chừng này (toàn văn ở trang Log).
        internal const float MAX_SUCCESS_SECONDS = 4f;
        internal const float MAX_ERROR_SECONDS = 6f;

        /// Mờ dần lúc hiện / ẩn (USS `hub-toast--faded`, transition opacity cùng số).
        internal const float FADE_SECONDS = 0.12f;
        private const string FADED = "hub-toast--faded";

        internal const float GAP = 16f;
        internal const float EDGE = 8f;
        internal const float MAX_WIDTH = 560f;
        internal const float MIN_WIDTH = 180f;
        internal const float MIN_HEIGHT = 64f;
        internal const float MAX_HEIGHT = 220f;
        internal const float PAD_X = 22f;
        internal const float PAD_Y = 14f;

        /// Khi không có bong bóng: cách đáy vùng an toàn bấy nhiêu.
        internal const float FALLBACK_BOTTOM = 40f;

        [SerializeField] private HubDocument document;
        [Tooltip("Dài hơn thì cắt; toàn văn xem ở trang log.")]
        [SerializeField] private int characterLimit = 120;

        private Label view;
        private Coroutine hide;
        private Func<VisualElement> bubble;
        private Func<float?> floor;

        /// Hiện dòng này bao lâu theo loại và độ dài chữ thấy được (không đếm tag `<…>`).
        internal static float DurationOf(bool error, string text = null)
        {
            var extra = Mathf.Max(0, VisibleLength(text) - GLANCE_CHARS) * SECONDS_PER_CHAR;
            return error
                ? Mathf.Min(ERROR_SECONDS + extra, MAX_ERROR_SECONDS)
                : Mathf.Min(SUCCESS_SECONDS + extra, MAX_SUCCESS_SECONDS);
        }

        /// Số ký tự ngoài tag rich text.
        internal static int VisibleLength(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            var count = 0;
            var inTag = false;
            foreach (var c in text)
            {
                if (c == '<') inTag = true;
                else if (c == '>' && inTag) inTag = false;
                else if (!inTag) count++;
            }
            return count;
        }

        /// Dựng lười: prefab để object này tắt (Awake chỉ chạy ở lần Show đầu), EditMode test không gọi Awake.
        internal Label View
        {
            get
            {
                if (view != null) return view;
                view = new Label { name = "Toast", pickingMode = PickingMode.Ignore, enableRichText = true };
                view.AddToClassList("hub-toast");
                view.Show(false);
                document.Layer(HubLayer.Toast).Add(view);
                return view;
            }
        }

        /// Dòng đang hiện (element và object cùng bật).
        internal bool Shown => gameObject.activeSelf && view != null && view.Shown();

        /// Bong bóng để dòng bám theo (hỏi mỗi lần hiện). null / bong bóng ẩn = giữa đáy.
        internal void SetBubble(Func<VisualElement> source) => bubble = source;

        /// Mép dưới tối thiểu của dòng (toạ độ panel, y xuống), hỏi mỗi lần hiện: ngăn kéo Nửa màn neo đáy thì dòng đứng trên nó. Hàm trả
        /// null = không giới hạn.
        internal void SetFloor(Func<float?> source) => floor = source;

        /// Chỗ dòng đang đứng, toạ độ panel (gốc trên-trái, y xuống — cùng hệ worldBound). Test đọc.
        internal Rect PlacedRect { get; private set; }

        public void Show(string text, bool error)
        {
            if (string.IsNullOrEmpty(text))
            {
                Hide();
                return;
            }

            // Bật object trước: StartCoroutine chỉ chạy khi object đang bật.
            gameObject.SetActive(true);
            var shown = View.text = Truncate(text, characterLimit);
            View.EnableInClassList("hub-toast--error", error);
            var appearing = !View.Shown() || View.ClassListContains(FADED);
            View.Show(true);
            Place();

            if (hide != null) StopCoroutine(hide);
            hide = null;
            // EditMode test không tick player loop nên coroutine không bao giờ resume sau yield; không mờ dần luôn.
            if (!Application.isPlaying) return;
            // Mới hiện (hoặc đang mờ đi): bắt đầu trong suốt, frame sau gỡ class để transition chạy tới rõ. Đang hiện thì chỉ đổi chữ.
            if (appearing)
            {
                View.AddToClassList(FADED);
                // Trễ một chút: cùng lượt cập nhật với lúc bật thì style chưa kịp tính bản trong suốt, transition không có điểm đầu.
                View.schedule.Execute(() => View.RemoveFromClassList(FADED)).StartingIn(20);
            }
            hide = StartCoroutine(HideAfter(DurationOf(error, shown)));
        }

        /// Cắt ở giới hạn nhưng không cắt giữa một tag `<…>` (lỗi được tô bằng `<color>`): nửa tag hiện ra thành chữ
        /// rác. Tag mở mà mất tag đóng thì vẫn hiện đúng.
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
            view?.RemoveFromClassList(FADED);
            view?.Show(false);
            gameObject.SetActive(false);
        }

        #region Chỗ đứng

        /// Bề rộng tối đa của dòng khi đứng cạnh bong bóng: chỗ trống phía trong màn hình, không quá <see cref="MAX_WIDTH"/>, không
        /// dưới <see cref="MIN_WIDTH"/> (hẹp hơn thì để kẹp vào vùng an toàn lo).
        internal static float AvailableWidth(Rect area, Rect bubbleRect)
        {
            var right = bubbleRect.center.x >= area.center.x;
            var room = right ? bubbleRect.xMin - GAP - (area.xMin + EDGE) : area.xMax - EDGE - (bubbleRect.xMax + GAP);
            return Mathf.Clamp(room, MIN_WIDTH, MAX_WIDTH);
        }

        /// Chỗ của dòng cạnh bong bóng, trong vùng an toàn <paramref name="area"/> (cùng hệ toạ độ, y hướng lên). Bên trong bong bóng theo
        /// chiều ngang; theo chiều dọc ngược với dock (cùng luật hướng của <see cref="PinDock.Place"/>): bong bóng ở nửa dưới thì dock mọc
        /// lên, dòng này có đỉnh = đỉnh bong bóng và nằm xuống; nửa trên thì ngược lại. Luôn kẹp trong vùng an toàn cách mép <see cref="EDGE"/>.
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

        /// Không có bong bóng: giữa đáy vùng an toàn (y hướng lên).
        internal static Rect PlaceAtBottom(Rect area, Vector2 size)
        {
            var width = Mathf.Min(size.x, Mathf.Max(0f, area.width - 2f * EDGE));
            return new Rect(area.center.x - width / 2f, area.yMin + FALLBACK_BOTTOM, width, size.y);
        }

        /// Đặt trần bề ngang theo chỗ trống, rồi chỗ (left/top) của dòng theo cỡ của nó. Cỡ do Yoga lo (chữ xuống dòng trong trần, như
        /// GetPreferredValues của TMP ở bản uGUI); lượt hiện đầu chưa có layout của chữ mới thì ước bằng MeasureTextSize, và
        /// GeometryChanged đặt lại theo cỡ thật ngay sau lượt layout (<see cref="OnSized"/>).
        private void Place()
        {
            Frame(out var size, out var area, out var beside, out var bubbleRect);
            var maxWidth = beside ? AvailableWidth(area, bubbleRect) : Mathf.Min(MAX_WIDTH, area.width - 2f * EDGE);
            var style = view.style;
            style.maxWidth = maxWidth;
            style.minWidth = MIN_WIDTH;
            style.maxHeight = MAX_HEIGHT;
            style.minHeight = MIN_HEIGHT;
            var inner = Mathf.Max(1f, maxWidth - 2f * PAD_X);
            var wanted = view.MeasureTextSize(view.text, inner, VisualElement.MeasureMode.AtMost, 0f,
                VisualElement.MeasureMode.Undefined);
            if (float.IsNaN(wanted.x) || float.IsNaN(wanted.y)) wanted = Vector2.zero;
            var box = new Vector2(Mathf.Clamp(Mathf.Min(wanted.x, inner) + 2f * PAD_X, MIN_WIDTH, maxWidth),
                Mathf.Clamp(wanted.y + 2f * PAD_Y, MIN_HEIGHT, MAX_HEIGHT));
            Apply(beside ? Place(area, bubbleRect, box) : PlaceAtBottom(area, box), size.y);
            view.UnregisterCallback<GeometryChangedEvent>(OnSized);
            view.RegisterCallback<GeometryChangedEvent>(OnSized);
        }

        /// Sau layout: cỡ thật của dòng — đặt lại chỗ nếu khác lượt ước. Đặt lại chỉ đổi left/top nên lượt layout kế không đổi cỡ, và chỗ
        /// tính ra giống hệt: dừng.
        private void OnSized(GeometryChangedEvent evt)
        {
            if (!view.Shown()) return;
            var actual = view.layout.size;
            if (float.IsNaN(actual.x) || actual.x < 1f) return;
            Frame(out var size, out var area, out var beside, out var bubbleRect);
            var placed = beside ? Place(area, bubbleRect, actual) : PlaceAtBottom(area, actual);
            var rect = new Rect(placed.x, size.y - placed.yMax, placed.width, placed.height);
            if (Mathf.Abs(rect.x - PlacedRect.x) < 0.5f && Mathf.Abs(rect.y - PlacedRect.y) < 0.5f &&
                Mathf.Abs(rect.width - PlacedRect.width) < 0.5f && Mathf.Abs(rect.height - PlacedRect.height) < 0.5f) return;
            Apply(placed, size.y);
        }

        /// Lớp, vùng an toàn (y lên; trên mép ngăn Nửa màn neo Dưới) và bong bóng của lượt đặt này.
        private void Frame(out Vector2 size, out Rect area, out bool beside, out Rect bubbleRect)
        {
            size = LayerSize(view.parent);
            // Vùng an toàn theo phần trăm màn (như ngăn kéo, dock): không phụ thuộc hệ số cỡ. Safe area gốc dưới-trái, y lên.
            var safe = HubScreen.SafeArea;
            float sw = Mathf.Max(1f, HubScreen.Width), sh = Mathf.Max(1f, HubScreen.Height);
            area = Rect.MinMaxRect(safe.xMin / sw * size.x, safe.yMin / sh * size.y, safe.xMax / sw * size.x,
                safe.yMax / sh * size.y);
            if (floor?.Invoke() is { } top && !float.IsNaN(top))
            {
                var above = size.y - top;
                if (above > area.yMin) area.yMin = Mathf.Min(above, area.yMax - MIN_HEIGHT - 2f * EDGE);
            }
            beside = TryBubble(size, out bubbleRect);
        }

        /// Gán chỗ (y lên → toạ độ panel, y xuống). Cỡ để Yoga: chỉ left/top.
        private void Apply(Rect placed, float height)
        {
            PlacedRect = new Rect(placed.x, height - placed.yMax, placed.width, placed.height);
            view.style.left = PlacedRect.x;
            view.style.top = PlacedRect.y;
        }

        /// Cỡ lớp Toast (đơn vị panel). Chưa layout (lần hiện đầu trước frame đầu, EditMode) thì lấy cỡ panel, rồi tới màn hình.
        private static Vector2 LayerSize(VisualElement layer)
        {
            var size = layer.layout.size;
            if (!float.IsNaN(size.x) && size.x >= 1f && size.y >= 1f) return size;
            var tree = layer.panel?.visualTree.layout.size ?? new Vector2(float.NaN, float.NaN);
            if (!float.IsNaN(tree.x) && tree.x >= 1f && tree.y >= 1f) return tree;
            return new Vector2(Mathf.Max(1f, HubScreen.Width), Mathf.Max(1f, HubScreen.Height));
        }

        /// Bong bóng (hệ y-lên của lớp) nếu đang hiện và đã có layout.
        private bool TryBubble(Vector2 size, out Rect rect)
        {
            rect = default;
            var element = bubble?.Invoke();
            if (element == null || element.panel == null) return false;
            for (var e = element; e != null; e = e.parent)
                if (!e.Shown()) return false;
            var bounds = element.worldBound;
            if (float.IsNaN(bounds.x) || bounds.width <= 0f) return false;
            rect = new Rect(bounds.x, size.y - bounds.yMax, bounds.width, bounds.height);
            return true;
        }

        #endregion

        private IEnumerator HideAfter(float seconds)
        {
            // Realtime: cheat set time scale = 0 thì WaitForSeconds không bao giờ xong.
            yield return new WaitForSecondsRealtime(seconds);
            view.AddToClassList(FADED);
            yield return new WaitForSecondsRealtime(FADE_SECONDS);
            hide = null;
            view.RemoveFromClassList(FADED);
            view.Show(false);
            gameObject.SetActive(false);
        }
    }
}
