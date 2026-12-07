using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Khung chữ của row: nhãn + dòng phụ cắt `…` (Gọn một dòng, Thoáng tối đa hai), hover chỉ ở Gọn, tooltip mô tả đầy đủ.
    ///
    /// Tooltip (chỉ Gọn — chuột): rê chuột lên row ~0,45 s thì hiện một thẻ tối cạnh row, trong window. Chỉ row cần nó: dòng phụ bị
    /// cắt `…` hoặc bị trạng thái `.Shows()` thay. Ẩn khi chuột rời row, khi cuộn, khi bấm, khi dựng lại trang. Lúc không rê gì:
    /// TickTimers chỉ so một tham chiếu null.
    public partial class DebugHubPanel
    {
        internal const float TOOLTIP_DELAY = 0.45f;

        private const float TOOLTIP_GAP = 8f;
        private const float TOOLTIP_PAD = 24f;
        private const float TOOLTIP_MAX_WIDTH = 1100f;
        private const float TOOLTIP_INSET = 28f;

        /// Một bậc thụt (đơn vị canvas, ≈ một chữ của nhãn row) và chỗ vạch dọc của bậc đầu.
        internal const float INDENT_STEP = 48f;
        internal const float INDENT_GUIDE_INSET = 18f;

        /// Description là dòng thứ hai trong cùng nhãn, nhỏ hơn theo phần trăm cỡ chữ của row.
        private const string DescriptionSize = "90%";

        private Label tooltip;
        private DebugHubRow hoverRow;
        private float hoverDue;
        private bool tooltipShown;

        /// Row sáng khi rê chuột: chỉ ở Gọn (chuột). Thoáng là ngón tay: "enter" tới cùng lúc chạm, không có "leave" — sáng kẹt.
        internal bool HoverEnabled => density == DebugHubDensity.Compact;

        /// Tooltip đang hiện (test).
        internal bool TooltipShown => tooltipShown;

        /// Chữ của tooltip lần hiện cuối (test).
        internal string TooltipText => tooltip?.text;

        #region Nhãn

        /// Chữ của nhãn row (tên + dòng phụ) và phần đo được của nó. Một chỗ cho mọi Add*: nhớ tên / dòng phụ để đo, tooltip mặc định
        /// là dòng phụ (NodeRenderer đặt lại bằng mô tả, DescribeLastRow), row đang lên cò giữ tiền tố "Bấm lần nữa".
        private void SetLabel(DebugHubRow row, string label, string description)
        {
            row.LabelOnly = label;
            row.Secondary = description;
            row.Tooltip = description;
            // Row hẹp của lưới hai cột: nửa bề ngang, nên tên và mô tả chung **một dòng** cắt `…` — wrap trong nửa row là tên vỡ giữa
            // từ và hàng cao lệch với row bên cạnh.
            // Cờ hẹp không đổi trên một row (đổi là lượt vá lệch, dựng lại), nên chỉ cần bật.
            if (row.Narrow) row.label.AddToClassList("row__label--single");
            var text = Described(row, label, description);
            if (ReferenceEquals(rowArming?.Armed, row))
            {
                armedLabel = text;
                text = ArmedText(text);
            }
            var lines = density == DebugHubDensity.Compact ? 1 : 2;
            if (row.label.text == text && row.clampLines == lines) return;
            row.label.text = text;
            // Chữ đổi mà cỡ nhãn không đổi (đã bị kẹp) thì không có GeometryChanged: đo lại ngay nếu đã có bề ngang.
            if (row.label.panel != null) ClampLabel(row);
        }

        /// Nhãn + dòng phụ đã ghép của row: lượt vá cùng nhãn, cùng mô tả, cùng màu dòng phụ thì dùng lại chuỗi của lượt trước — ghép
        /// lại là một chuỗi mới mỗi row mỗi nhịp Live (plan 7.5: GC mỗi nhịp). So chuỗi theo nội dung (game hay dựng chuỗi mới cùng chữ).
        private static string Described(DebugHubRow row, string label, string description)
        {
            var cache = row.described;
            if (cache.Text != null && cache.Narrow == row.Narrow && string.Equals(cache.Dim, Palette.DIM) &&
                string.Equals(cache.Label, label) && string.Equals(cache.Description, description)) return cache.Text;
            var text = row.Narrow ? DescribeInline(label, description) : Describe(label, description);
            row.described = new DebugHubRow.DescribedText(label, description, row.Narrow, Palette.DIM, text);
            return text;
        }

        private static string Describe(string label, string description) => string.IsNullOrEmpty(description)
            ? label
            : string.Concat(label, DescribeOpen(false), description, "</color></size>");

        private static string DescribeInline(string label, string description) => string.IsNullOrEmpty(description)
            ? label
            : string.Concat(label, DescribeOpen(true), description, "</color></size>");

        private static string describeDim;
        private static string describeOpen;
        private static string describeOpenInline;

        /// Phần mở của dòng phụ (cỡ chữ + màu mờ của theme), ghép sẵn: dòng phụ đổi mỗi nhịp thì mỗi lần ghép chỉ một chuỗi (Concat bốn
        /// đoạn không cần mảng tham số), không phải mảng + chuỗi (plan 7.5).
        private static string DescribeOpen(bool inline)
        {
            if (describeOpen == null || !string.Equals(describeDim, Palette.DIM))
            {
                describeDim = Palette.DIM;
                describeOpen = $"\n<size={DescriptionSize}><color={Palette.DIM}>";
                describeOpenInline = $"  <size={DescriptionSize}><color={Palette.DIM}>";
            }
            return inline ? describeOpenInline : describeOpen;
        }

        /// Đuôi mẫu để đo chiều cao "nhãn + n dòng phụ" (cùng cỡ chữ với dòng phụ thật). Chữ mẫu có dấu chồng trên và chân dưới: dòng
        /// cao theo chữ cao nhất, mẫu thấp hơn chữ thật thì mô tả ngắn có dấu cũng bị coi là tràn.
        private static string DescriptionSample(int lines) => lines <= 1 ? SAMPLE_ONE_LINE : SAMPLE_TWO_LINES;

        private const string SAMPLE_ONE_LINE = "\n<size=" + DescriptionSize + ">Ặgỷ</size>";
        private const string SAMPLE_TWO_LINES = "\n<size=" + DescriptionSize + ">Ặgỷ\nẶgỷ</size>";

        /// Nhãn đo lại mỗi khi đổi cỡ (layout đầu, xoay máy, đổi mật độ). Gắn một lần lúc tạo nhãn.
        private void WatchLabel(DebugHubRow row) =>
            row.label.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                ClampLabel(row);
                FitInline(row);
            });

        /// Dòng phụ không bao giờ dài cả đoạn: Gọn **một** dòng, Thoáng tối đa **hai**, phần thừa cắt `…` (max-height + text-overflow
        /// của nhãn). Mô tả đầy đủ ở tooltip (Gọn) và menu giữ dòng. Đo bằng chính nhãn (font, cỡ đã resolve) ở bề ngang hiện có.
        internal void ClampLabel(DebugHubRow row)
        {
            var label = row.label;
            if (label == null) return;
            var width = label.contentRect.width;
            if (row.Narrow)
            {
                // Một dòng (nowrap + `…` của USS): chỉ cần biết có bị cắt không, cho tooltip.
                if (width > 1f && !string.IsNullOrEmpty(row.Secondary))
                    row.Clamped = label.MeasureTextSize(label.text, 0f, VisualElement.MeasureMode.Undefined, 0f,
                        VisualElement.MeasureMode.Undefined).x > width + 1f;
                return;
            }
            var clamp = false;
            var limit = 0f;
            if (!string.IsNullOrEmpty(row.Secondary) && row.LabelOnly != null && width > 1f)
            {
                var lines = density == DebugHubDensity.Compact ? 1 : 2;
                var full = label.MeasureTextSize(label.text, width, VisualElement.MeasureMode.Exactly, 0f,
                    VisualElement.MeasureMode.Undefined).y;
                limit = Mathf.Ceil(label.MeasureTextSize(row.LabelOnly + DescriptionSample(lines), width,
                    VisualElement.MeasureMode.Exactly, 0f, VisualElement.MeasureMode.Undefined).y);
                clamp = full > limit + 1f;
            }
            row.clampLines = density == DebugHubDensity.Compact ? 1 : 2;
            var was = label.style.maxHeight;
            if (clamp == row.Clamped && (!clamp || (was.keyword == StyleKeyword.Undefined && Mathf.Abs(was.value.value - limit) < 1f)))
                return;
            row.Clamped = clamp;
            label.EnableInClassList("row__label--clamped", clamp);
            label.style.maxHeight = clamp ? limit : StyleKeyword.Null;
        }

        /// Mô tả đầy đủ của row vừa dựng (tooltip ở Gọn, dòng đầu của menu giữ dòng).
        internal void DescribeLastRow(string description)
        {
            if (lastRow != null) lastRow.Tooltip = description;
        }

        #endregion

        #region Thụt lề

        /// Bậc thụt của row đang dựng (xem <see cref="Indented"/>).
        private int indentDepth;

        /// Dựng <paramref name="build"/> thụt vào một bậc: row của một nhóm đang mở nằm dưới tiêu đề nhóm, row Nâng cao thêm một bậc.
        internal void Indented(System.Action build)
        {
            indentDepth++;
            try { build?.Invoke(); }
            finally { indentDepth--; }
        }

        #endregion

        #region Tooltip

        /// Row báo chuột vào / ra. Vào row cần tooltip: hẹn <see cref="TOOLTIP_DELAY"/> giây; ra: ẩn.
        internal void HoverRow(DebugHubRow row, bool on)
        {
            if (!on)
            {
                if (hoverRow == row) HideTooltip();
                return;
            }
            HideTooltip();
            if (row == null || !row.TooltipNeeded) return;
            hoverRow = row;
            hoverDue = Clock() + TOOLTIP_DELAY;
        }

        /// Đủ giờ rê thì hiện.
        private void TickTooltip(float now)
        {
            if (hoverRow == null || tooltipShown || now < hoverDue) return;
            if (hoverRow.panel == null)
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
            tooltip?.Show(false);
        }

        /// Thẻ dưới row nếu đủ chỗ, không thì trên row; ngang theo mép trái row, kẹp trong window.
        private void ShowTooltip(DebugHubRow row)
        {
            EnsureTooltip();
            tooltipShown = true;
            tooltip.text = row.Tooltip;
            tooltip.Show(true);
            tooltip.BringToFront();

            var area = window.layout;
            var maxWidth = Mathf.Min(TOOLTIP_MAX_WIDTH, area.width - TOOLTIP_INSET * 2f);
            if (!(maxWidth > 0f)) maxWidth = TOOLTIP_MAX_WIDTH;
            tooltip.style.maxWidth = maxWidth;
            var size = tooltip.MeasureTextSize(row.Tooltip, maxWidth - TOOLTIP_PAD * 2f, VisualElement.MeasureMode.AtMost, 0f,
                VisualElement.MeasureMode.Undefined);
            var height = (float.IsNaN(size.y) ? 0f : size.y) + TOOLTIP_PAD * 2f;
            var width = Mathf.Min(maxWidth, (float.IsNaN(size.x) ? 0f : size.x) + TOOLTIP_PAD * 2f);

            var bounds = window.WorldToLocal(row.worldBound);
            var y = bounds.yMax + TOOLTIP_GAP;
            if (y + height > area.height - TOOLTIP_INSET) y = bounds.yMin - TOOLTIP_GAP - height;
            y = Mathf.Max(TOOLTIP_INSET, y);
            var x = Mathf.Clamp(bounds.xMin + TOOLTIP_INSET, TOOLTIP_INSET, Mathf.Max(TOOLTIP_INSET, area.width - TOOLTIP_INSET - width));
            tooltip.style.left = float.IsNaN(x) ? TOOLTIP_INSET : x;
            tooltip.style.top = float.IsNaN(y) ? TOOLTIP_INSET : y;
        }

        /// Thẻ tooltip: con cuối của window (trên mọi row), không nhận chạm. Tạo lần đầu cần; cuộn là ẩn.
        private void EnsureTooltip()
        {
            if (tooltip != null) return;
            tooltip = Ui.NewLabel("hub-tooltip");
            tooltip.name = "Tooltip";
            tooltip.pickingMode = PickingMode.Ignore;
            tooltip.Show(false);
            window.Add(tooltip);
            scroll.verticalScroller.valueChanged += _ => HideTooltip();
        }

        #endregion
    }
}
