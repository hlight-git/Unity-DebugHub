using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Dòng kết quả của command, nổi ở đáy màn hình.
    ///
    /// Nằm ngoài panel (con của root hub, không phải của Panel) vì command mặc định đóng panel sau khi
    /// chạy: để trong panel thì đóng xong là không thấy kết quả. Bấm vào nó = mở trang log tại vạch của
    /// lần chạy đã tạo dòng này (không do command thì ở cuối log), nơi có toàn văn kèm stack trace — nên ở đây
    /// chỉ cần cắt ngắn, không cần page "Result" riêng.
    public class DebugHubToast : MonoBehaviour
    {
        private static readonly Color ErrorColor = new Color(1f, 0.42f, 0.42f);

        [SerializeField] private TMP_Text label;
        [SerializeField] private Button button;
        [Tooltip("Tự ẩn sau bao nhiêu giây.")]
        [SerializeField] private float duration = 6f;
        [Tooltip("Dài hơn thì cắt; toàn văn xem ở trang log.")]
        [SerializeField] private int characterLimit = 240;

        private Color normalColor;
        private Coroutine hide;
        private float baseBottom;
        private bool wired;

        private void Awake()
        {
            normalColor = label.color;
            baseBottom = ((RectTransform)transform).anchoredPosition.y;
        }

        /// Gắn nút ở đây chứ không ở Awake: EditMode test không chắc gọi Awake. Gọi lại không gắn thêm.
        internal void Wire(Action clicked)
        {
            if (wired) return;
            wired = true;
            button.onClick.AddListener(() => clicked());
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
            PositionAboveSafeArea();

            label.text = Truncate(text, characterLimit);
            label.color = error ? ErrorColor : normalColor;

            if (hide != null) StopCoroutine(hide);
            hide = null;

            // EditMode test không tick player loop nên coroutine không bao giờ resume sau yield.
            if (Application.isPlaying && duration > 0f) hide = StartCoroutine(HideAfterDuration());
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

        private void PositionAboveSafeArea()
        {
            var rect = (RectTransform)transform;
            var canvas = GetComponentInParent<Canvas>();
            var canvasHeight = canvas ? ((RectTransform)canvas.transform).rect.height : Screen.height;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x,
                baseBottom + SafeBottomInset(canvasHeight, Screen.height, HubScreen.SafeArea.yMin));
        }

        internal static float SafeBottomInset(float canvasHeight, float screenHeight, float safeAreaYMin) =>
            safeAreaYMin / Mathf.Max(1f, screenHeight) * canvasHeight;

        private IEnumerator HideAfterDuration()
        {
            // Realtime: cheat set time scale = 0 thì WaitForSeconds không bao giờ xong.
            yield return new WaitForSecondsRealtime(duration);
            hide = null;
            gameObject.SetActive(false);
        }
    }
}
