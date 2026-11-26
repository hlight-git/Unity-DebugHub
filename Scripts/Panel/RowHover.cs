using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Row sáng lên khi rê chuột — chỉ ở mật độ Gọn. Thoáng (ngón tay) thì tắt: trên màn chạm "pointer enter" đến cùng
    /// lúc nhấn và không có "exit" tới lần chạm sau, row sẽ sáng kẹt.
    ///
    /// Đi qua IPointerEnterHandler/IPointerExitHandler của EventSystem nên chạy với cả InputSystemUIInputModule lẫn
    /// StandaloneInputModule (xem EmbeddedEventSystem). Tô bằng Graphic.color của nền row, không đụng ColorBlock của
    /// Button/Toggle (Selectable tô qua CanvasRenderer, hai thứ nhân với nhau).
    ///
    /// Gắn lúc row được dựng ở Gọn lần đầu (panel gọi <see cref="Attach"/>); row chưa từng dựng ở Gọn không có component.
    [DisallowMultipleComponent]
    internal sealed class RowHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler
    {
        /// Pha trắng chừng này vào nền: #253246 → ~#2E3B50, gần `--row-hi` của bản mẫu.
        private const float LIGHTEN = 0.05f;

        private Graphic background;
        private DebugHubRow row;
        private DebugHubPanel panel;
        private Color normal;
        private bool lit;

        internal bool Lit => lit;

        /// Ghim của row (Gọn: biểu tượng ghim chỉ hiện khi rê chuột vào row chưa ghim). RowPin gắn / gỡ.
        internal RowPin Pin { get; set; }

        /// Bật/tắt hover cho một row. Chỉ row có nền (Image ở root) — row chữ không có gì để tô. Tắt thì không thêm
        /// component.
        internal static void Attach(DebugHubRow row, bool on, DebugHubPanel owner = null)
        {
            if (!row.TryGetComponent<RowHover>(out var hover))
            {
                if (!on || !row.TryGetComponent<Image>(out var image)) return;
                hover = row.gameObject.AddComponent<RowHover>();
                hover.background = image;
                hover.row = row;
            }
            hover.panel = owner;
            hover.enabled = on;
        }

        public void OnPointerEnter(PointerEventData eventData) => Light();

        public void OnPointerExit(PointerEventData eventData) => Unlight();

        /// Tắt component (đổi sang Thoáng) hoặc row về pool: trả màu ngay. Exit gửi tới object đã tắt bị EventSystem bỏ
        /// qua, không trả ở đây thì row tái dùng mang màu sáng sang chỗ khác.
        private void OnDisable() => Unlight();

        internal void Light()
        {
            if (lit || !background) return;
            normal = background.color;
            background.color = Color.Lerp(normal, Color.white, LIGHTEN);
            lit = true;
            if (Pin) Pin.Hover(true);
            // `…` chỉ hiện khi rê (Gọn) và tooltip mô tả đầy đủ sau một nhịp.
            DebugHubPanel.RefreshMore(row);
            if (panel) panel.HoverRow(row, true);
        }

        internal void Unlight()
        {
            if (!lit) return;
            lit = false;
            if (background) background.color = normal;
            if (Pin) Pin.Hover(false);
            DebugHubPanel.RefreshMore(row);
            if (panel) panel.HoverRow(row, false);
        }

        /// Bấm xuống row: tooltip ẩn (đang làm việc với row, không cần đọc thêm).
        public void OnPointerDown(PointerEventData eventData)
        {
            if (panel && enabled) panel.HideTooltip();
        }
    }
}
