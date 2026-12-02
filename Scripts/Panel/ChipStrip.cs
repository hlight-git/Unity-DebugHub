using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Dải chip trong row: nút đặt sẵn (`.Presets()`) và hàng chọn tham số cuối dưới nhãn, hoặc cả row là dải chip (bộ ghim). Chip xếp
    /// trái sang phải, hết chỗ thì xuống dòng (flex-wrap) — đọc được ở bề ngang điện thoại; row tự cao theo số dòng chip.
    ///
    /// Bản uGUI tự đo bề ngang và dời các con của row sau lượt layout đầu; ở đây flex lo hết. Chip gọi qua <see cref="onPress"/> nên
    /// lượt vá chỉ gán lại hành động và chữ, không đăng ký lại sự kiện.
    internal sealed class ChipStrip
    {
        internal const string NAME = "Chips";

        internal readonly VisualElement Root;
        internal readonly List<Button> Chips = new();

        /// Bấm chip thứ i. Lượt vá gán lại.
        internal Action<int> onPress;

        /// Số chip đang dùng (đầu danh sách <see cref="Chips"/>).
        internal int Count { get; private set; }

        internal ChipStrip()
        {
            Root = new VisualElement { name = NAME };
            Root.AddToClassList("row__chips");
        }

        /// Đặt <paramref name="labels"/> lên chip đầu, chip dư ẩn. false khi số chip đổi (lượt vá coi là cấu trúc đổi).
        internal bool Set(IReadOnlyList<string> labels)
        {
            var changed = labels.Count != Count;
            while (Chips.Count < labels.Count)
            {
                var index = Chips.Count;
                var chip = Ui.NewButton("Chip " + index, "row__chip", () => onPress?.Invoke(index));
                Chips.Add(chip);
                Root.Add(chip);
            }
            for (var i = 0; i < Chips.Count; i++)
            {
                var used = i < labels.Count;
                Chips[i].Show(used);
                if (used && Chips[i].text != labels[i]) Chips[i].text = labels[i];
            }
            Count = labels.Count;
            return !changed;
        }

        /// Chip đang chọn sáng (hàng chọn tham số cuối, bộ ghim); -1 = không chip nào.
        internal void Select(int selected)
        {
            for (var i = 0; i < Count; i++) Chips[i].EnableInClassList("row__chip--on", i == selected);
        }

        /// Chip đang sáng; -1 khi không có.
        internal int Selected
        {
            get
            {
                for (var i = 0; i < Count; i++)
                    if (Chips[i].ClassListContains("row__chip--on")) return i;
                return -1;
            }
        }
    }
}
