using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Dải chip ở đáy một row: nút đặt sẵn (`.Presets()`) dưới nhãn, hoặc cả row là dải chip (bộ ghim). Chip xếp trái sang phải, hết
    /// chỗ thì xuống dòng — đọc được ở bề ngang điện thoại. Bề ngang chỉ biết sau lượt layout đầu, nên panel dựng chip lúc dựng row
    /// (<see cref="DebugHubPanel"/>.AttachChips) rồi mới xếp (<see cref="Flow"/>) trong FitWindowToContent.
    ///
    /// Row có dải thì cao thêm đúng phần dải chiếm; mọi con neo đáy row (nhãn, khối điều khiển, `…`, ghim) lùi lên chừng đó, con neo
    /// giữa lùi nửa chừng đó. Chỉ đổi trục dọc và nhớ đã đổi bao nhiêu: <see cref="Unflow"/> trả đúng phần đó, trước khi RowPin trả
    /// cột ghim của nó (row về pool).
    [DisallowMultipleComponent]
    internal sealed class ChipStrip : MonoBehaviour
    {
        internal const string NAME = "Chips";

        /// Khoảng giữa hai chip, giữa hai dòng chip, và từ dải tới mép dưới row.
        internal const float GAP = 12f;

        /// Con của row không lùi theo dải: lớp phủ cả row.
        private static readonly HashSet<string> Fixed = new()
        {
            NAME, DebugHubPanel.ARM_OVERLAY, DebugHubPanel.DROP_OVERLAY, FlashOverlay.NAME, DebugHubPanel.FOCUS_RING,
        };

        internal RectTransform Rect;
        internal readonly List<Button> Chips = new();
        private readonly List<float> widths = new();
        /// Con đã lùi và cách lùi: <see cref="Shift.Stretch"/> co mép dưới, <see cref="Shift.Centered"/> dời nửa phần dải,
        /// <see cref="Shift.Moved"/> dời cả khối (khối neo hẳn đáy row, như cụm điều khiển đã xuống dòng).
        private readonly List<(RectTransform Rect, Shift How)> shifted = new();

        private enum Shift
        {
            Stretch,
            Centered,
            Moved,
        }

        /// Số chip đang dùng (đầu danh sách <see cref="Chips"/>).
        internal int Count { get; private set; }

        internal float ChipHeight;
        internal float Left;
        internal float Right;

        /// Cả row là dải chip (không nhãn): row cao đúng bằng dải.
        internal bool Alone;

        /// Phần row đã cao thêm cho dải (0 = chưa xếp).
        internal float Applied { get; private set; }

        /// Số dòng chip của lần xếp cuối (test đọc).
        internal int Lines { get; private set; }

        internal void Begin(int count, float chipHeight, float left, float right, bool alone)
        {
            Unflow();
            Count = count;
            ChipHeight = chipHeight;
            Left = left;
            Right = right;
            Alone = alone;
            widths.Clear();
            Rect.gameObject.SetActive(count > 0);
            for (var i = 0; i < Chips.Count; i++) Chips[i].gameObject.SetActive(i < count);
        }

        internal void SetWidth(int index, float width)
        {
            while (widths.Count <= index) widths.Add(0f);
            widths[index] = width;
        }

        /// Xếp chip theo bề ngang row hiện có, cao row thêm phần dải chiếm. Gọi lại được (đổi cỡ window): trả phần cũ trước.
        internal void Flow()
        {
            Unflow();
            if (Count == 0) return;
            var row = (RectTransform)transform;
            var available = Mathf.Max(ChipHeight, row.rect.width - Left - Right);
            var x = 0f;
            var lines = 1;
            for (var i = 0; i < Count; i++)
            {
                var width = Mathf.Min(i < widths.Count ? widths[i] : ChipHeight, available);
                if (x > 0f && x + width > available)
                {
                    lines++;
                    x = 0f;
                }
                var chip = (RectTransform)Chips[i].transform;
                chip.anchorMin = chip.anchorMax = chip.pivot = new Vector2(0f, 1f);
                chip.sizeDelta = new Vector2(width, ChipHeight);
                chip.anchoredPosition = new Vector2(x, -(lines - 1) * (ChipHeight + GAP));
                x += width + GAP;
            }
            Lines = lines;
            var height = lines * ChipHeight + (lines - 1) * GAP;
            Rect.anchorMin = Vector2.zero;
            Rect.anchorMax = new Vector2(1f, 0f);
            Rect.pivot = Vector2.zero;
            Rect.offsetMin = new Vector2(Left, GAP);
            Rect.offsetMax = new Vector2(-Right, GAP + height);

            if (Alone)
            {
                Applied = height + GAP * 2f - row.sizeDelta.y;
                row.sizeDelta = new Vector2(row.sizeDelta.x, height + GAP * 2f);
                return;
            }

            var space = height + GAP;
            foreach (Transform child in transform)
            {
                if (Fixed.Contains(child.name) || child is not RectTransform rect || !child.gameObject.activeSelf) continue;
                if (rect.anchorMax.y <= 0.001f)
                {
                    rect.anchoredPosition += new Vector2(0f, space);
                    shifted.Add((rect, Shift.Moved));
                }
                else if (rect.anchorMin.y <= 0.001f)
                {
                    rect.offsetMin += new Vector2(0f, space);
                    shifted.Add((rect, Shift.Stretch));
                }
                else if (Mathf.Approximately(rect.anchorMin.y, rect.anchorMax.y))
                {
                    rect.anchoredPosition += new Vector2(0f, space * 0.5f);
                    shifted.Add((rect, Shift.Centered));
                }
            }
            Applied = space;
            row.sizeDelta = new Vector2(row.sizeDelta.x, row.sizeDelta.y + space);
        }

        /// Trả row về như trước lần xếp: chiều cao và vị trí dọc của các con đã lùi.
        internal void Unflow()
        {
            if (Applied == 0f && shifted.Count == 0) return;
            var space = Alone ? 0f : Applied;
            foreach (var (rect, how) in shifted)
            {
                if (!rect) continue;
                switch (how)
                {
                    case Shift.Moved: rect.anchoredPosition -= new Vector2(0f, space); break;
                    case Shift.Centered: rect.anchoredPosition -= new Vector2(0f, space * 0.5f); break;
                    default: rect.offsetMin -= new Vector2(0f, space); break;
                }
            }
            shifted.Clear();
            var row = (RectTransform)transform;
            row.sizeDelta = new Vector2(row.sizeDelta.x, row.sizeDelta.y - Applied);
            Applied = 0f;
        }

        /// Row về pool: trả chỗ, gỡ listener, tắt dải.
        internal void Release()
        {
            Unflow();
            foreach (var chip in Chips)
            {
                if (chip) chip.onClick.RemoveAllListeners();
            }
            Count = 0;
            Alone = false;
            if (Rect) Rect.gameObject.SetActive(false);
        }

        /// Chữ của chip thứ <paramref name="index"/>.
        internal TMP_Text TextOf(int index) => Chips[index].GetComponentInChildren<TMP_Text>(true);
    }
}
