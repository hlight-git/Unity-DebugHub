using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Phần của panel nối với ngăn kéo (<see cref="SheetController"/>): nấc đổi thì làm mới trang (luật lệnh theo nấc, nút nấc ở header),
    /// Esc lùi trang trước rồi mới hạ nấc. Hình học, kéo và chuyển động nằm ở SheetController.
    ///
    /// Nửa màn giữ luật của "giữ mở khi chơi": lệnh đóng panel coi như ở lại (NodeRenderer, CommandsPage đọc <see cref="SheetHalf"/>);
    /// phím dòng chỉ ăn khi bàn phím thuộc panel (DebugHubPanel.Engaged).
    public partial class DebugHubPanel : ISheetHost
    {
        private VisualElement safe;
        private VisualElement sheet;
        private SheetController drawer;

        /// Nấc mà trang đang hiện được dựng theo; null = chưa dựng. ApplySheet chỉ dựng lại khi khác.
        private bool? builtHalf;

        /// Ngăn kéo (dựng panel nếu chưa).
        internal SheetController Sheet
        {
            get
            {
                Build();
                return drawer;
            }
        }

        /// Đang ở Nửa màn (xem <see cref="SheetController.Half"/>). Chưa dựng thì theo cờ đã lưu.
        internal bool SheetHalf => drawer?.Half ?? HubSheet.Half;

        /// Cạnh đang neo.
        internal SheetEdge DockedEdge => drawer?.Edge ?? default;

        /// Số lần dựng trang — dựng lại hoặc vá (test đếm: đổi nấc chỉ dựng lại một lần).
        internal int Builds { get; private set; }

        /// Đổi nấc và lưu (menu `⋯`, bảng lệnh).
        internal void SetDetent(DebugHubSheet value) => Sheet.SetDetent(value);

        /// Bấm nút nấc ở header: Nửa ↔ Toàn.
        internal void ToggleDetent() => Sheet.ToggleDetent();

        /// Đóng bằng cử chỉ (nút ×): trượt ra rồi mới đóng.
        internal void Dismiss() => Sheet.Dismiss();

        /// Mép trên của ngăn Nửa màn neo Dưới (xem <see cref="SheetController.DockedTop"/>).
        internal float? DockedTop() => drawer?.DockedTop();

        /// Nấc hoặc phía đổi khi panel mở: nấc khác thì làm mới trang đang xem (luật lệnh theo nấc; nút nấc ở header đổi màu), giữ
        /// stack và vị trí cuộn; chỉ đổi phía thì xếp lại chỗ.
        internal void ApplySheet()
        {
            if (!IsOpen) return;
            if (builtHalf != SheetHalf) Refresh();
            drawer.Place();
        }

        void ISheetHost.DetentChanged() => ApplySheet();

        void ISheetHost.CloseFromSheet() => Close();

        /// Esc trong panel (HubKeyboard gọi): lùi một trang (menu `⋯`, menu ghim, trang sâu hơn), đóng ô tìm, rồi hạ một nấc: Toàn màn →
        /// Nửa màn → đóng (còn dock ghim cạnh bong bóng).
        internal void Back()
        {
            if (stack.Count > 1)
            {
                Pop();
                return;
            }
            if (stack.Count == 1 && stack.Peek().SearchOpen)
            {
                CloseSearch();
                return;
            }
            if (!SheetHalf)
            {
                Sheet.LowerForNow();
                return;
            }
            Sheet.Dismiss();
        }

        /// Nút nấc ở header: chỉ ở gốc tab (cạnh `⋯`); accent khi đang Nửa màn.
        private void PaintKeep(bool shown)
        {
            keepButton.Show(shown);
            keepButton.EnableInClassList("hub-tool--on", SheetHalf);
        }
    }
}
