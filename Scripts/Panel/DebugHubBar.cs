using System;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Footer ghim đáy window, ngoài vùng cuộn: nút chính ở giữa, hai nút phụ hai bên. Trang chi tiết log dùng cho
    /// Trước / Copy / Sau. Một bản duy nhất trong panel (DebugHubPanel.ShowBar).
    internal sealed class DebugHubBar
    {
        internal readonly VisualElement Root = new() { name = "Footer" };
        private readonly Button previous;
        private readonly Button primary;
        private readonly Button next;
        private Action onPrevious;
        private Action onPrimary;
        private Action onNext;

        internal DebugHubBar()
        {
            Root.AddToClassList("hub-footer");
            previous = Ui.NewButton("Previous", "hub-footer__side", () => onPrevious?.Invoke());
            primary = Ui.NewButton("Primary", "hub-footer__primary", () => onPrimary?.Invoke());
            next = Ui.NewButton("Next", "hub-footer__side", () => onNext?.Invoke());
            Root.Add(previous);
            Root.Add(primary);
            Root.Add(next);
        }

        internal void Set(string previousText, Action previousAction, string primaryText, Action primaryAction,
            string nextText, Action nextAction)
        {
            onPrevious = previousAction;
            onPrimary = primaryAction;
            onNext = nextAction;
            previous.text = previousText;
            primary.text = primaryText;
            next.text = nextText;
            // Không có log kế bên thì nút mờ đi chứ không biến mất: nút chính giữ nguyên chỗ, ngón tay khỏi hụt.
            previous.SetEnabled(previousAction != null);
            next.SetEnabled(nextAction != null);
            // Trang không có Trước / Sau (xem đủ giá trị: chỉ Copy): chữ null thì ẩn hẳn nút phụ.
            previous.Show(previousText != null);
            next.Show(nextText != null);
        }

        /// Bỏ hành động khi footer tắt: nút giữ closure của trang (model, item) nếu để nguyên.
        internal void Release()
        {
            onPrevious = null;
            onPrimary = null;
            onNext = null;
        }
    }
}
