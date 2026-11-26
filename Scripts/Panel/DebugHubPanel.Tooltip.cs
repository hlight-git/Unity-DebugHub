using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Tooltip mô tả đầy đủ của một row (chỉ Gọn — chuột): rê chuột lên row ~0,45 s thì hiện một thẻ tối cạnh row, trong window
    /// (window đã nằm trong vùng an toàn). Chỉ row cần nó: mô tả bị cắt `…` hoặc bị trạng thái `.Shows()` thay. Ẩn khi chuột rời row,
    /// khi cuộn, khi bấm, khi dựng lại trang. Lúc không rê gì: Update chỉ so một tham chiếu null, không cấp phát.
    public partial class DebugHubPanel
    {
        internal const float TOOLTIP_DELAY = 0.45f;

        private const float TOOLTIP_PAD = 24f;
        private const float TOOLTIP_GAP = 8f;
        private const float TOOLTIP_MAX_WIDTH = 1100f;
        private static readonly Color TooltipColor = new(0.05f, 0.07f, 0.10f, 0.97f);

        private RectTransform tooltip;
        private TMP_Text tooltipText;
        private DebugHubRow hoverRow;
        private float hoverDue;
        private bool tooltipShown;

        /// Tooltip đang hiện (test).
        internal bool TooltipShown => tooltipShown;

        /// Chữ của tooltip lần hiện cuối (test).
        internal string TooltipText => tooltipText ? tooltipText.text : null;

        /// RowHover báo chuột vào / ra một row. Vào row cần tooltip: hẹn <see cref="TOOLTIP_DELAY"/> giây; ra: ẩn.
        internal void HoverRow(DebugHubRow row, bool on)
        {
            if (!on)
            {
                if (hoverRow == row) HideTooltip();
                return;
            }
            HideTooltip();
            if (!row || !row.TooltipNeeded || string.IsNullOrEmpty(row.Tooltip)) return;
            hoverRow = row;
            hoverDue = Clock() + TOOLTIP_DELAY;
        }

        /// Đủ giờ rê thì hiện. Update gọi mỗi frame (qua TickTimers); test gọi với giờ tự chọn.
        private void TickTooltip(float now)
        {
            if (!hoverRow || tooltipShown || now < hoverDue) return;
            if (!hoverRow.gameObject.activeInHierarchy)
            {
                HideTooltip();
                return;
            }
            ShowTooltip(hoverRow);
        }

        internal void HideTooltip()
        {
            hoverRow = null;
            if (!tooltipShown) return;
            tooltipShown = false;
            if (tooltip) tooltip.gameObject.SetActive(false);
        }

        private void ShowTooltip(DebugHubRow row)
        {
            EnsureTooltip();
            tooltipShown = true;
            tooltip.gameObject.SetActive(true);
            tooltip.SetAsLastSibling();
            tooltipText.text = row.Tooltip;

            var area = window.rect;
            var maxWidth = Mathf.Min(TOOLTIP_MAX_WIDTH, area.width - INSET * 2f);
            var size = tooltipText.GetPreferredValues(row.Tooltip, maxWidth - TOOLTIP_PAD * 2f, 0f);
            var width = Mathf.Min(maxWidth, size.x + TOOLTIP_PAD * 2f);
            var textHeight = tooltipText.GetPreferredValues(row.Tooltip, width - TOOLTIP_PAD * 2f, 0f).y;
            var height = textHeight + TOOLTIP_PAD * 2f;
            tooltip.sizeDelta = new Vector2(width, height);

            // Góc của row trong toạ độ window: dưới row nếu đủ chỗ, không thì trên row; ngang theo mép trái row, kẹp trong window.
            var rect = (RectTransform)row.transform;
            rect.GetWorldCorners(corners);
            var bottomLeft = window.InverseTransformPoint(corners[0]);
            var topLeft = window.InverseTransformPoint(corners[1]);
            var y = bottomLeft.y - TOOLTIP_GAP;
            if (y - height < area.yMin + INSET) y = topLeft.y + TOOLTIP_GAP + height;
            y = Mathf.Clamp(y, area.yMin + INSET + height, area.yMax - INSET);
            var x = Mathf.Clamp(bottomLeft.x + INSET, area.xMin + INSET, area.xMax - INSET - width);
            tooltip.anchoredPosition = new Vector2(x, y) - area.center;
        }

        /// Thẻ tooltip: con cuối của window (trên mọi row), không nhận chạm. Tạo lần đầu cần.
        private void EnsureTooltip()
        {
            if (tooltip) return;
            tooltip = NewRect("Tooltip", window);
            // Neo tâm window: anchoredPosition = toạ độ local của window trừ tâm rect của nó.
            tooltip.anchorMin = tooltip.anchorMax = new Vector2(0.5f, 0.5f);
            tooltip.pivot = new Vector2(0f, 1f);
            var background = tooltip.gameObject.AddComponent<Image>();
            background.color = TooltipColor;
            background.raycastTarget = false;
            tooltip.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            tooltipText = Instantiate(textTemplate.label, tooltip, false);
            tooltipText.name = "Text";
            tooltipText.gameObject.SetActive(true);
            foreach (var component in tooltipText.GetComponents<Component>())
            {
                if (component is LayoutElement element) element.ignoreLayout = true;
            }
            tooltipText.raycastTarget = false;
            tooltipText.textWrappingMode = TextWrappingModes.Normal;
            tooltipText.overflowMode = TextOverflowModes.Overflow;
            tooltipText.alignment = TextAlignmentOptions.TopLeft;
            tooltipText.fontSize = CHIP_FONT;
            tooltipText.color = Palette.ToColor("#D9E4F1");
            var textRect = tooltipText.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(TOOLTIP_PAD, TOOLTIP_PAD);
            textRect.offsetMax = new Vector2(-TOOLTIP_PAD, -TOOLTIP_PAD);
            tooltip.gameObject.SetActive(false);

            scrollRect.onValueChanged.AddListener(_ => HideTooltip());
        }
    }
}
