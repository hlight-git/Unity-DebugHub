using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Dòng kết quả của command, nổi ở đáy màn hình.
    ///
    /// Nằm ngoài panel (lớp Toast, không phải lớp Panel) vì command mặc định đóng panel sau khi chạy: để trong panel thì
    /// đóng xong là không thấy kết quả. Bấm vào nó = mở trang log tại vạch của lần chạy đã tạo dòng này (không do command
    /// thì ở cuối log), nơi có toàn văn kèm stack trace — nên ở đây chỉ cần cắt ngắn.
    public class DebugHubToast : MonoBehaviour
    {
        private const float BOTTOM = 40f;

        [SerializeField] private HubDocument document;
        [Tooltip("Tự ẩn sau bao nhiêu giây.")]
        [SerializeField] private float duration = 6f;
        [Tooltip("Dài hơn thì cắt; toàn văn xem ở trang log.")]
        [SerializeField] private int characterLimit = 240;

        private Button view;
        private DebugHubIcon icon;
        private Label text;
        private Action clicked;
        private Coroutine hide;

        /// Dựng lười: prefab để object này tắt (Awake chỉ chạy ở lần Show đầu), EditMode test không gọi Awake.
        internal Button View
        {
            get
            {
                if (view != null) return view;
                view = Ui.NewButton("Toast", "hub-toast", () => clicked?.Invoke());
                // Icon trạng thái (✓ / ✕) · kết quả · "Log ›": bấm vào toast là mở log tại lần chạy đó — trước đây không có gì
                // cho biết điều này.
                var badge = new VisualElement { name = "ToastIcon", pickingMode = PickingMode.Ignore };
                badge.AddToClassList("hub-toast__badge");
                badge.Add(icon = new DebugHubIcon(DebugHubIcon.Symbol.Check));
                view.Add(badge);
                view.Add(text = Ui.NewLabel("hub-toast__text"));
                view.Add(Ui.NewLabel("hub-toast__open", "Log ›"));
                view.Show(false);
                document.Layer(HubLayer.Toast).Add(view);
                return view;
            }
        }

        /// Chữ kết quả đang hiện (đã cắt). Test đọc cái này.
        internal string Text => text?.text ?? string.Empty;

        /// Gán, không cộng dồn: gọi lại vẫn chỉ một người nghe.
        internal void Wire(Action onClicked) => clicked = onClicked;

        public void Show(string text, bool error)
        {
            if (string.IsNullOrEmpty(text))
            {
                Hide();
                return;
            }

            // Bật object trước: StartCoroutine chỉ chạy khi object đang bật.
            gameObject.SetActive(true);
            View.EnableInClassList("hub-toast--error", error);
            this.text.text = Truncate(text, characterLimit);
            icon.symbol = error ? DebugHubIcon.Symbol.Close : DebugHubIcon.Symbol.Check;
            View.style.bottom = BOTTOM + SafeBottomInset(PanelHeight(), Screen.height, Screen.safeArea.yMin);
            View.Show(true);

            if (hide != null) StopCoroutine(hide);
            hide = null;
            // EditMode test không tick player loop nên coroutine không bao giờ resume sau yield.
            if (Application.isPlaying && duration > 0f) hide = StartCoroutine(HideAfterDuration());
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
            view?.Show(false);
            gameObject.SetActive(false);
        }

        internal static float SafeBottomInset(float canvasHeight, float screenHeight, float safeAreaYMin) =>
            safeAreaYMin / Mathf.Max(1f, screenHeight) * canvasHeight;

        /// Chưa có layout (lần Show đầu trước frame đầu) thì coi panel cao bằng màn hình — lệch vài px tới lần sau.
        private float PanelHeight()
        {
            var height = View.panel?.visualTree.layout.height ?? float.NaN;
            return float.IsNaN(height) ? Screen.height : height;
        }

        private IEnumerator HideAfterDuration()
        {
            // Realtime: cheat set time scale = 0 thì WaitForSeconds không bao giờ xong.
            yield return new WaitForSecondsRealtime(duration);
            hide = null;
            view.Show(false);
            gameObject.SetActive(false);
        }
    }
}
