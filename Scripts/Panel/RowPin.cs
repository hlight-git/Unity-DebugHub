using System;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Biểu tượng ghim cuối một row (P3e): chưa ghim thì rỗng và mờ (row sáng khi rê chuột thì rõ hơn), đã ghim thì đặc màu ngọc; lệnh
    /// đã ghim với đối số khác thì rỗng màu ngọc. Bấm là ghim / bỏ ghim (DebugHubPanel.TogglePin). Luôn hiện ở cả hai mật độ.
    ///
    /// Một cột riêng ở mép phải row (sau `…`, sau cột sao chừa trống): là một vùng bấm riêng như `…`, không vô tình chạy row. Màu theo
    /// class (USS): `row__pin--on` = ngọc; không có thì mờ (màu đặc trộn sẵn `--hub-pin-idle`), `row--lit` (rê chuột, Gọn) thì rõ.
    /// Dựng một lần mỗi row; lượt vá chỉ gán lại <see cref="Target"/> rồi vẽ lại.
    internal sealed class RowPin
    {
        internal const string NAME = "Pin";

        private readonly DebugHubRow row;
        private readonly DebugHubIcon glyph;

        /// Nút ghim (cả ô cột là vùng bấm, không chỉ nét vẽ).
        internal readonly Button Icon;

        internal PinTarget Target { get; private set; }

        /// Đúng đối số của dòng lúc này đã ghim (biểu tượng đặc).
        internal bool Pinned { get; private set; }

        /// Lệnh đã ghim với đối số khác đối số đang gõ ở row (biểu tượng rỗng, màu ngọc).
        internal bool PinnedOther { get; private set; }

        /// Biểu tượng đang hiện (luôn, khi row có ghim).
        internal bool IconShown => Icon.Shown() && Icon.parent != null;

        /// Biểu tượng rõ: ngọc (đã ghim / ghim đối số khác) hoặc row đang sáng vì rê chuột. Không thì mờ.
        internal bool Bright => Pinned || PinnedOther || row.Lit;

        internal RowPin(DebugHubRow row, VisualElement host, Action<RowPin> toggle)
        {
            this.row = row;
            Icon = Ui.NewButton(NAME, "row__pin", () => toggle?.Invoke(this));
            glyph = new DebugHubIcon(DebugHubIcon.Symbol.Pin);
            Icon.Add(glyph);
            host.Add(Icon);
        }

        /// Gắn đích của lượt này (dựng hay vá) rồi vẽ.
        internal void Attach(PinTarget target)
        {
            Target = target;
            Repaint();
        }

        /// Đối số trên row vừa đổi (gõ trong ô đối số): vẽ lại theo đối số mới — biểu tượng đặc luôn nghĩa là "bấm = bỏ ghim đúng cái này".
        internal void Repaint()
        {
            if (Target == null) return;
            Pinned = Target.Pinned;
            PinnedOther = Target.PinnedOtherArguments;
            glyph.symbol = Pinned ? DebugHubIcon.Symbol.PinFilled : DebugHubIcon.Symbol.Pin;
            Icon.EnableInClassList("row__pin--on", Pinned || PinnedOther);
        }
    }
}
