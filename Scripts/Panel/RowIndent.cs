using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Thụt lề của một row nằm trong nhóm đang mở (và thêm một bậc trong khối Nâng cao): nhãn và mọi thứ neo mép trái dời vào
    /// <see cref="STEP"/> mỗi bậc, một vạch dọc mờ ở phần lề để mắt thấy row thuộc tiêu đề phía trên. Nền row giữ cả hàng — chỉ đổi
    /// phần bên trong, không đụng layout của Content.
    ///
    /// Như RowPin: chỉ dời trục ngang của con neo trái và nhớ đã dời bao nhiêu, <see cref="Release"/> trả đúng phần đó khi row về
    /// pool. Con neo phải (giá trị, công tắc, −/+, ghim) không đụng; RowPin chỉ đụng mép phải, nên hai cái không giẫm lên nhau.
    [DisallowMultipleComponent]
    internal sealed class RowIndent : MonoBehaviour
    {
        internal const string GUIDE = "IndentGuide";

        /// Một bậc thụt, đơn vị canvas (≈ một chữ của nhãn row).
        internal const float STEP = 48f;

        private const float GUIDE_WIDTH = 5f;
        private const float GUIDE_INSET = 18f;

        /// Con không dời: lớp phủ cả row, dải chip (dời qua ChipStrip.Left), vạch của chính nó.
        private static readonly HashSet<string> Fixed = new()
        {
            GUIDE, DebugHubPanel.ARM_OVERLAY, DebugHubPanel.DROP_OVERLAY, FlashOverlay.NAME, DebugHubPanel.FOCUS_RING, ChipStrip.NAME,
            RowPin.ICON,
        };

        private readonly List<(RectTransform Rect, float Min, float Max)> shifted = new();
        private LayoutGroup group;
        private int padded;
        private RectTransform guide;

        /// Số bậc đang thụt (0 = không).
        internal int Depth { get; private set; }

        internal void Apply(int depth)
        {
            Release();
            if (depth <= 0) return;
            Depth = depth;
            var dx = STEP * depth;

            // Row xếp dọc bằng layout group (ô nhập: tên → ô → …): con do layout đặt chỗ, thụt bằng padding.
            if (TryGetComponent(out group))
            {
                padded = Mathf.RoundToInt(dx);
                group.padding.left += padded;
                LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
            }
            else
            {
                foreach (Transform child in transform)
                {
                    if (Fixed.Contains(child.name) || child is not RectTransform rect || rect.anchorMin.x > 0.001f) continue;
                    shifted.Add((rect, rect.offsetMin.x, rect.offsetMax.x));
                    rect.offsetMin += new Vector2(dx, 0f);
                    // Neo hẳn mép trái (icon đầu dòng, tay nắm): dời cả khối. Kéo giãn (nhãn): chỉ co mép trái.
                    if (rect.anchorMax.x <= 0.001f) rect.offsetMax += new Vector2(dx, 0f);
                }
            }
            if (TryGetComponent<ChipStrip>(out var strip)) strip.Left += dx;
            ShowGuide(depth);
        }

        /// Trả row về như trước khi thụt.
        internal void Release()
        {
            foreach (var (rect, min, max) in shifted)
            {
                if (!rect) continue;
                rect.offsetMin = new Vector2(min, rect.offsetMin.y);
                rect.offsetMax = new Vector2(max, rect.offsetMax.y);
            }
            shifted.Clear();
            if (group && padded != 0) group.padding.left -= padded;
            group = null;
            padded = 0;
            if (guide) guide.gameObject.SetActive(false);
            Depth = 0;
        }

        /// Vạch dọc mờ ở bậc sâu nhất: thẳng hàng giữa các row cùng nhóm, đọc như một nhánh cây.
        private void ShowGuide(int depth)
        {
            if (!guide)
            {
                var go = new GameObject(GUIDE, typeof(RectTransform), typeof(Image));
                go.layer = gameObject.layer;
                guide = (RectTransform)go.transform;
                guide.SetParent(transform, false);
                var image = go.GetComponent<Image>();
                image.raycastTarget = false;
                var color = Palette.MutedColor;
                color.a = 0.35f;
                image.color = color;
            }
            guide.gameObject.SetActive(true);
            guide.SetAsFirstSibling();
            guide.anchorMin = Vector2.zero;
            guide.anchorMax = new Vector2(0f, 1f);
            guide.pivot = new Vector2(0f, 0.5f);
            var x = GUIDE_INSET + STEP * (depth - 1);
            guide.offsetMin = new Vector2(x, 14f);
            guide.offsetMax = new Vector2(x + GUIDE_WIDTH, -14f);
        }
    }
}
