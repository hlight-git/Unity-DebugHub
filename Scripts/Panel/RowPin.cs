using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Ghim của một row: biểu tượng ở cuối row, giữ row (Thoáng) và chuột phải (Gọn, cũng ăn ở Thoáng) mở menu ghim.
    ///
    /// Biểu tượng luôn hiện ở cả hai mật độ — ghim là thứ người ta phải thấy mới biết có: chưa ghim thì rỗng và mờ (rê chuột vào row
    /// thì rõ hơn), đã ghim thì đặc màu accent; bấm là ghim / bỏ ghim. Giữ row (Thoáng) và chuột phải vẫn mở menu ghim.
    ///
    /// Chừa cột bằng cách lùi mọi con neo mép phải của row (nhãn co lại; giá trị, `…`, công tắc, khối −/+ dời sang trái) và nhớ để
    /// trả lại đúng như cũ khi row về pool (<see cref="Detach"/>): template nào cũng chạy, không phải sửa layout từng loại row.
    [DisallowMultipleComponent]
    internal sealed class RowPin : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler,
        IPointerClickHandler
    {
        internal const string ICON = "Pin";

        /// Độ rõ của biểu tượng rỗng (chưa ghim) khi không rê chuột.
        internal const float IDLE_ALPHA = 0.45f;

        /// Con không lùi theo cột ghim: lớp phủ (lên cò, loé, thả) phủ cả row; icon đầu dòng và tay nắm neo mép trái.
        private static readonly HashSet<string> Fixed = new()
        {
            ICON, DebugHubPanel.ARM_OVERLAY, DebugHubPanel.DROP_OVERLAY, FlashOverlay.NAME, DebugHubPanel.LEAD_ICON,
            DebugHubPanel.GRIP, DebugHubPanel.FOCUS_RING,
        };

        private readonly List<(RectTransform Rect, Vector2 Min, Vector2 Max)> shifted = new();
        private DebugHubPanel panel;
        private Button icon;
        private DebugHubIcon glyph;
        private bool compact;
        private bool hovered;

        internal PinTarget Target { get; private set; }

        /// Nút ghim cuối row; null khi row chưa từng có.
        internal Button Icon => icon;

        /// Biểu tượng đang hiện (Gọn: đã ghim hoặc đang rê; Thoáng: đã ghim).
        internal bool IconShown => icon && icon.gameObject.activeSelf;

        internal bool Pinned { get; private set; }

        /// Lệnh đã ghim với đối số khác đối số đang gõ ở row (biểu tượng rỗng, màu accent).
        internal bool PinnedOther { get; private set; }

        internal void Attach(DebugHubPanel owner, PinTarget target, bool compactDensity)
        {
            Detach();
            panel = owner;
            Target = target;
            compact = compactDensity;
            Pinned = target.Pinned;
            PinnedOther = target.PinnedOtherArguments;
            ReserveColumn();
            EnsureIcon();
            if (TryGetComponent<RowHover>(out var hover))
            {
                hover.Pin = this;
                hovered = hover.Lit;
            }
            Paint();
        }

        /// Trả row về như trước khi gắn: cột ghim, biểu tượng, listener.
        internal void Detach()
        {
            foreach (var (rect, min, max) in shifted)
            {
                if (!rect) continue;
                rect.offsetMin = min;
                rect.offsetMax = max;
            }
            shifted.Clear();
            if (icon)
            {
                icon.onClick.RemoveAllListeners();
                icon.gameObject.SetActive(false);
            }
            if (TryGetComponent<RowHover>(out var hover) && hover.Pin == this) hover.Pin = null;
            Target = null;
            panel = null;
            hovered = false;
            Pinned = false;
            PinnedOther = false;
        }

        /// Đối số trên row vừa đổi (gõ, ↑/↓ trong ô): vẽ lại biểu tượng theo đối số mới, để biểu tượng đặc luôn nghĩa là "bấm = bỏ ghim
        /// đúng cái này". Cột chưa chừa (Thoáng, lúc dựng chưa ghim gì) thì không chèn biểu tượng giữa lúc gõ.
        internal void Repaint()
        {
            if (Target == null) return;
            Pinned = Target.Pinned;
            PinnedOther = Target.PinnedOtherArguments;
            Paint();
        }

        /// RowHover báo rê chuột vào / ra row.
        internal void Hover(bool lit)
        {
            hovered = lit;
            Paint();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (Target == null || !panel || compact || eventData.button != PointerEventData.InputButton.Left) return;
            panel.BeginLongPress(this, eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (panel) panel.CancelLongPress(this);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (panel) panel.CancelLongPress(this);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (Target == null || !panel || eventData.button != PointerEventData.InputButton.Right) return;
            panel.OpenPinMenu(Target);
        }

        private void ReserveColumn()
        {
            var offset = new Vector2(DebugHubPanel.PIN_COLUMN, 0f);
            foreach (Transform child in transform)
            {
                if (Fixed.Contains(child.name) || child is not RectTransform rect || rect.anchorMax.x < 0.999f) continue;
                shifted.Add((rect, rect.offsetMin, rect.offsetMax));
                // Neo hẳn mép phải (giá trị, `…`, công tắc, khối điều khiển): dời. Kéo giãn (nhãn, ô nhập): co mép phải.
                if (rect.anchorMin.x >= 0.999f) rect.offsetMin -= offset;
                rect.offsetMax -= offset;
            }
        }

        private void EnsureIcon()
        {
            if (!icon)
            {
                var go = new GameObject(ICON, typeof(RectTransform), typeof(Image), typeof(Button));
                go.layer = gameObject.layer;
                var rect = (RectTransform)go.transform;
                rect.SetParent(transform, false);
                rect.anchorMin = new Vector2(1f, 0f);
                rect.anchorMax = Vector2.one;
                rect.pivot = new Vector2(1f, 0.5f);
                rect.sizeDelta = new Vector2(DebugHubPanel.PIN_COLUMN, 0f);
                rect.anchoredPosition = new Vector2(-8f, 0f);
                // Nền trong suốt vẫn nhận chạm: cả ô cột là vùng bấm, không chỉ nét vẽ của icon.
                var image = go.GetComponent<Image>();
                image.color = Color.clear;
                icon = go.GetComponent<Button>();
                icon.targetGraphic = image;
                icon.transition = Selectable.Transition.None;

                var holder = new GameObject("Icon", typeof(RectTransform));
                holder.layer = gameObject.layer;
                var holderRect = (RectTransform)holder.transform;
                holderRect.SetParent(rect, false);
                holderRect.anchorMin = holderRect.anchorMax = holderRect.pivot = new Vector2(0.5f, 0.5f);
                holderRect.sizeDelta = new Vector2(56f, 56f);
                glyph = holder.AddComponent<DebugHubIcon>();
                glyph.raycastTarget = false;
            }
            icon.transform.SetAsLastSibling();
            icon.onClick.RemoveAllListeners();
            icon.onClick.AddListener(() =>
            {
                if (panel && Target != null) panel.TogglePin(Target);
            });
        }

        private void Paint()
        {
            if (!icon) return;
            var show = Target != null;
            icon.gameObject.SetActive(show);
            if (!show) return;
            glyph.symbol = Pinned ? DebugHubIcon.Symbol.PinFilled : DebugHubIcon.Symbol.Pin;
            if (Pinned || PinnedOther)
            {
                glyph.color = Palette.Accent;
                return;
            }
            var muted = Palette.MutedColor;
            // Chưa ghim: đủ thấy để biết bấm được, đủ nhạt để cả cột không thành một hàng icon chói. Rê chuột vào row thì rõ.
            muted.a = hovered ? 1f : IDLE_ALPHA;
            glyph.color = muted;
        }
    }
}
