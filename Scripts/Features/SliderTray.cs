using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Khay slider của dock ghim: **một** thanh kéo dùng chung cho mọi chip slider (ghim của SliderWidget). Chip vẫn là ô đọc (tên + số);
    /// chạm chip thì khay mở sát chip, chạm lại thì đóng. Khay chỉ có thanh kéo — số là của chip, chạy theo tay lúc kéo — nên không lặp
    /// nhãn hay số.
    ///
    /// **Chỗ đặt**: cùng hàng với chip, phía trong màn (dock bám mép trái thì khay ở bên phải chip và ngược lại), cao bằng chip: ngón tay
    /// đi ngang từ chip sang là tới, không che các chip khác, không che bong bóng. Dài tối đa <see cref="MAX_WIDTH"/> (rãnh dài = chỉnh mịn),
    /// ngắn lại theo chỗ còn tới mép vùng an toàn. Chip dài quá, bên trong không còn đủ <see cref="MIN_WIDTH"/> thì khay sang hàng kế bên
    /// chip, về phía cột mọc ra (xa bong bóng), thẳng mép với dock — đè tạm lên chip hàng đó.
    ///
    /// **Không xô dưới tay**: lúc khay mở, ô số của chip giữ sẵn bề ngang của số rộng nhất trong khoảng (PinDock.ReserveValueWidth) nên
    /// chip không co giãn theo số; đang kéo thì khay không đặt lại chỗ.
    ///
    /// **Đóng** khi: chạm lại chip; chạm chip khác (khay chuyển sang chip đó nếu cũng là slider); dock rảnh <see cref="PinDock.IDLE_SECONDS"/>
    /// giây như lúc dock mờ (giống thanh âm lượng của điện thoại — đang giữ thanh thì không tính là rảnh); dock ẩn, dựng lại hay thu gọn.
    /// Không bắt chạm ra ngoài: chạm vào game vẫn đi thẳng xuống game.
    internal sealed class SliderTray
    {
        /// Đơn vị panel như mọi hằng của dock.
        internal const float MAX_WIDTH = 640f;
        internal const float MIN_WIDTH = 360f;
        internal const float GAP = 12f;

        private readonly VisualElement root;
        private readonly Slider slider;
        private readonly SliderDrag drag;
        private SliderWidget widget;
        private Rect placed;

        /// Chip đang mở khay; null khi đóng.
        internal PinChip Chip { get; private set; }

        internal bool IsOpen => Chip != null;

        internal bool Dragging => drag.Dragging;

        internal VisualElement Root => root;

        internal Slider Slider => slider;

        /// Giá trị trên thanh đổi (kéo, chạm rãnh): dock ghi chữ này lên chip. Slider live: bản đọc của game sau khi `set` (đúng số game
        /// giữ, vd. đã làm tròn); không live: số trên thanh.
        internal Action<PinChip, string> Previewed;

        /// <paramref name="wake"/>: chạm vào khay là dock thôi đếm rảnh.
        internal SliderTray(VisualElement layer, Action wake)
        {
            root = new VisualElement { name = "SliderTray" };
            root.AddToClassList("hub-dock-tray");
            root.RegisterCallback<PointerDownEvent>(_ => wake?.Invoke(), TrickleDown.TrickleDown);
            root.RegisterCallback<PointerMoveEvent>(_ => wake?.Invoke(), TrickleDown.TrickleDown);
            slider = new Slider(0f, 1f) { name = "Slider" };
            slider.AddToClassList("hub-dock-tray__slider");
            slider.AddToClassList("hub-drag");
            drag = new SliderDrag(slider)
            {
                Live = () => widget != null && widget.Live,
                Set = value => widget?.Write(value),
                Preview = value =>
                {
                    if (Chip != null) Previewed?.Invoke(Chip, PreviewText(value));
                },
            };
            root.Add(slider);
            root.Show(false);
            layer.Add(root);
        }

        private string PreviewText(float value)
        {
            if (widget == null || !widget.Live) return ProgressWidget.Number(value);
            try { return widget.Readout(); }
            catch (Exception) { return ProgressWidget.Number(value); }
        }

        internal void Open(PinChip chip, SliderWidget slid)
        {
            Close();
            Chip = chip;
            widget = slid;
            slider.lowValue = slid.Min;
            slider.highValue = slid.Max;
            placed = default;
            Refresh();
            root.Show(true);
        }

        /// Đóng; cú kéo đang dở thì `set` giá trị trên thanh trước (không mất cú kéo khi khay đóng giữa chừng).
        internal void Close()
        {
            if (Chip == null) return;
            try { drag.Commit(); }
            catch (Exception exception) { UnityEngine.Debug.LogException(exception.Unwrap()); }
            Chip = null;
            widget = null;
            root.Show(false);
        }

        /// Đọc lại giá trị game (nhịp 4 Hz của dock). Đang kéo thì thanh là của tay, không đè.
        internal void Refresh()
        {
            if (widget == null || drag.Dragging) return;
            float value;
            try { value = widget.Read(); }
            catch (Exception) { return; }
            if (float.IsNaN(value)) return;
            drag.Show(value);
        }

        /// Đặt khay theo chip, trong hệ toạ độ của lớp dock (y xuống). <paramref name="area"/>: vùng an toàn trong cùng hệ;
        /// <paramref name="right"/>: dock bám mép phải; <paramref name="up"/>: cột chip mọc lên.
        internal void Place(Rect chip, Rect area, bool right, bool up)
        {
            var rect = Fit(chip, area, right, up);
            if (rect == placed) return;
            placed = rect;
            var style = root.style;
            style.left = rect.x;
            style.top = rect.y;
            style.width = rect.width;
            style.height = rect.height;
        }

        /// Chỗ của khay (xem chú thích lớp). Tách riêng để test hình học không cần layout.
        internal static Rect Fit(Rect chip, Rect area, bool right, bool up)
        {
            var edge = PinDock.EDGE;
            var height = chip.height;
            var room = right ? chip.xMin - GAP - (area.xMin + edge) : area.xMax - edge - (chip.xMax + GAP);
            if (room >= MIN_WIDTH)
            {
                var width = Mathf.Min(MAX_WIDTH, room);
                var x = right ? chip.xMin - GAP - width : chip.xMax + GAP;
                var y = Mathf.Clamp(chip.center.y - height / 2f, area.yMin, Mathf.Max(area.yMin, area.yMax - height));
                return new Rect(x, y, width, height);
            }
            var wide = Mathf.Max(0f, Mathf.Min(MAX_WIDTH, area.width - 2f * edge));
            var left = right ? chip.xMax - wide : chip.xMin;
            left = Mathf.Clamp(left, area.xMin + edge, Mathf.Max(area.xMin + edge, area.xMax - edge - wide));
            var top = up ? chip.yMin - GAP - height : chip.yMax + GAP;
            top = Mathf.Clamp(top, area.yMin, Mathf.Max(area.yMin, area.yMax - height));
            return new Rect(left, top, wide, height);
        }

        internal void Release()
        {
            Close();
            root.RemoveFromHierarchy();
        }
    }
}
