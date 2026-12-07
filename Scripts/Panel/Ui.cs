using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Mấy viên gạch dựng element bằng code. Tên element là chỗ test tra; class là chỗ USS bám vào.
    internal static class Ui
    {
        internal static Button NewButton(string name, string className, Action onClick, string text = null)
        {
            var button = new Button(onClick) { name = name, text = text ?? string.Empty };
            button.AddToClassList(className);
            return button;
        }

        internal static Button NewIconButton(string name, DebugHubIcon.Symbol symbol, Action onClick)
        {
            var button = NewButton(name, "hub-tool", onClick);
            button.Add(new DebugHubIcon(symbol));
            return button;
        }

        internal static Label NewLabel(string className, string text = null)
        {
            var label = new Label(text ?? string.Empty);
            label.AddToClassList(className);
            return label;
        }

        /// Ẩn/hiện bằng display chứ không opacity: element ẩn không chiếm chỗ, không nhận chạm.
        internal static void Show(this VisualElement element, bool shown) =>
            element.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;

        internal static bool Shown(this VisualElement element) => element.style.display.value != DisplayStyle.None;

        /// Ngưỡng "ngón đã trượt" của Android (ViewConfiguration touch slop), dp. Ngón thật rung chừng 1–2 mm khi giữ yên: ngưỡng tính
        /// bằng pixel tham chiếu (8–12 đơn vị panel ≈ dưới 1 mm trên điện thoại) làm giữ row bị huỷ, vuốt hơi chéo thành tua giá trị.
        internal const float TOUCH_SLOP_DP = 8f;

        /// DPI giả định khi máy không báo (Screen.dpi = 0): mdpi.
        private const float FALLBACK_DPI = 160f;

        /// Ngưỡng trượt cho <paramref name="element"/>, đơn vị panel. Chuột / bút: <paramref name="floor"/> (ngưỡng cũ, trỏ chính xác).
        /// Chạm: lớn hơn giữa <paramref name="floor"/> và <paramref name="dp"/> dp quy ra pixel thật rồi ra đơn vị panel (một đơn vị
        /// panel = PanelSettings.scale pixel).
        internal static float Slop(VisualElement element, string pointerType, float floor, float dp = TOUCH_SLOP_DP)
        {
            if (pointerType != UnityEngine.UIElements.PointerType.touch) return floor;
            var dpi = HubScreen.Dpi > 1f ? HubScreen.Dpi : FALLBACK_DPI;
            var scale = (element?.panel as IRuntimePanel)?.panelSettings?.scale ?? 1f;
            if (scale <= 0f) scale = 1f;
            return Mathf.Max(floor, dp * dpi / 160f / scale);
        }

        /// Một nấc lăn = WheelEvent.scrollDeltaPerTick (3) × mouseWheelScrollSize. 96 → 288, đúng một nấc của ScrollRect
        /// bản uGUI (ScrollSensitivity 48 × scrollDeltaPerTick 6 của InputSystemUIInputModule), khoảng hai row. Không đặt
        /// thì ScrollView lấy chiều cao dòng của theme (36): 108, chậm gần ba lần.
        internal const float WHEEL_STEP = 96f;

        /// ScrollRect của bản uGUI (prefab cũ): Elastic 0.12, quán tính giảm 0.08. ScrollView dùng cùng nghĩa (lò xo
        /// SmoothDamp, đà nhân Pow(rate, dt)) nhưng mặc định 0.1 / 0.135.
        internal const float ELASTICITY = 0.12f;
        internal const float DECELERATION = 0.08f;

        /// Cuộn như ScrollRect bản uGUI: kéo lố rồi bật về, thả ra trôi theo đà (vị trí đặt bằng code phải tự kẹp —
        /// ScrollClamped), lăn chuột cùng tốc độ, kéo bằng chuột được.
        internal static void Scrollable(ScrollView view)
        {
            view.touchScrollBehavior = ScrollView.TouchScrollBehavior.Elastic;
            view.elasticity = ELASTICITY;
            view.scrollDecelerationRate = DECELERATION;
            view.mouseWheelScrollSize = WHEEL_STEP;
            view.contentViewport.AddManipulator(new MouseDragScroll(view));
            // Thanh cuộn nổi đè mép phải nội dung (USS): chỉ con trượt nhận chạm, chạm vào rãnh phải tới row bên dưới (nút …,
            // sao) chứ không nhảy trang.
            var slider = view.verticalScroller.slider;
            view.verticalScroller.pickingMode = PickingMode.Ignore;
            slider.pickingMode = PickingMode.Ignore;
            slider.Q(className: BaseSlider<float>.dragContainerUssClassName).pickingMode = PickingMode.Ignore;
            slider.Q(className: BaseSlider<float>.trackerUssClassName).pickingMode = PickingMode.Ignore;
        }

        /// ScrollView Elastic (như ScrollRect bản uGUI) bỏ kẹp của Scroller để kéo lố được khi chạm: vị trí đặt bằng code
        /// phải tự kẹp về [0, cuối].
        internal static void ScrollClamped(this ScrollView view, float y) =>
            view.scrollOffset = new Vector2(0f, Mathf.Clamp(y, 0f, view.MaxScroll()));

        /// highValue âm khi nội dung lọt thỏm trong khung.
        internal static float MaxScroll(this ScrollView view) => Mathf.Max(0f, view.verticalScroller.highValue);

        /// Element là, hoặc nằm trong, một ô nhập chữ. TextField, IntegerField, FloatField… đều mang class gốc
        /// unity-base-text-field của TextInputBaseField — chỗ chung để nhận ra mọi kiểu ô nhập, không đếm từng lớp.
        internal static bool InTextInput(this VisualElement element)
        {
            for (; element != null; element = element.parent)
                if (element.ClassListContains(TextInputBaseField<string>.ussClassName)) return true;
            return false;
        }

        /// "Chốt" ô nhập như onEndEdit của TMP: Enter, hoặc rời ô (nút Xong / Huỷ của bàn phím ảo, chạm ra ngoài đều là rời ô; Huỷ thì
        /// UI Toolkit trả chữ lúc vào ô trước). Enter rồi rời ô là hai lần chốt — chỗ gọi tự bỏ lần trùng giá trị. Gắn luôn
        /// <see cref="SoftKeyboard"/> (chữ từ bàn phím ảo không bị bôi).
        internal static void OnSubmit(TextField field, Action<string> submit)
        {
            field.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) submit(field.value);
            }, TrickleDown.TrickleDown);
            field.RegisterCallback<FocusOutEvent>(_ => submit(field.value));
            SoftKeyboard.Attach(field);
        }

        /// Đặt tâm element (absolute, left/top 0) tại `center` trong hệ "gốc giữa cha, y hướng lên" — đúng hệ
        /// anchoredPosition của bản uGUI, để toán của bubble giữ nguyên. Dùng translate: không layout lại. Chưa có layout
        /// thì bỏ qua; chỗ gọi đặt lại ở GeometryChangedEvent.
        internal static void PlaceCentered(VisualElement element, Vector2 center)
        {
            var parent = element.parent.layout.size;
            var size = element.layout.size;
            if (float.IsNaN(parent.x) || float.IsNaN(size.x)) return;
            element.style.translate = new Translate(
                parent.x * 0.5f + center.x - size.x * 0.5f,
                parent.y * 0.5f - center.y - size.y * 0.5f);
        }
    }
}
