using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Thứ ngăn kéo cần từ panel chứa nó: biết panel có mở không, báo nấc đổi (panel làm mới trang nếu luật theo nấc đổi), xin đóng.
    internal interface ISheetHost
    {
        bool IsOpen { get; }

        /// Nấc vừa đổi (hoặc hạ tạm): làm mới trang nếu cần, rồi xếp lại ngăn (<see cref="SheetController.Place"/>).
        void DetentChanged();

        /// Ngăn trượt ra xong, hoặc đóng ngay ngoài Play: đóng panel thật.
        void CloseFromSheet();
    }

    /// Ngăn kéo (xem <see cref="HubSheet"/>): window neo vào một cạnh của vùng an toàn, rộng hết cạnh đó, sâu theo nấc — Nửa màn (độ sâu
    /// người dùng kéo tới, nhớ theo máy: <see cref="HubSheet.Fraction"/>) hoặc Toàn màn. Không còn nền tối: Nửa màn chạm ra ngoài xuyên xuống game, Toàn màn thì chẳng còn "ngoài". Tay nắm là một dải ở mép
    /// phía game: kéo để đổi độ sâu — thả ở đâu đứng ở đó (kéo về sát cạnh = đóng, còn dock ghim cạnh bong bóng; gần hết màn = Toàn màn),
    /// bấm để đổi Nửa ↔ Toàn. Kéo header, hoặc kéo
    /// xuống khi danh sách đang ở đầu, cũng là kéo ngăn (<see cref="SheetPull"/>).
    ///
    /// Cỡ theo nấc đặt bằng phần trăm của vùng an toàn (Yoga tự tính, không phải đo cỡ màn hình ở đây); lúc kéo thì đặt số đơn vị
    /// panel. Vùng an toàn là element "Safe" có lề theo <see cref="HubScreen.SafeArea"/> tính bằng phần trăm màn hình: đúng cả khi
    /// panel vẽ vào RenderTexture, và không phụ thuộc hệ số cỡ của PanelSettings.
    ///
    /// Chuyển động: trượt vào khi mở, trượt ra khi đóng bằng cử chỉ (thả / hất tay nắm, nút ×), đổi độ sâu bằng lò xo khi đổi nấc. Trạng
    /// thái (nấc, IsOpen của lần đóng thường) đổi ngay; chỉ phần vẽ đi sau. Trượt vào / ra là `translate` theo phần trăm cỡ của chính
    /// ngăn (không layout lại); đổi độ sâu thì đặt số đơn vị panel mỗi frame trong lúc chạy, rồi trả về phần trăm của nấc. Chỉ chạy
    /// trong Play (<see cref="Animates"/>): EditMode test không tick, nên mọi thứ về đích ngay — test chuyển động bật cờ và gọi
    /// <see cref="Tick"/>.
    ///
    /// Không biết gì về trang, stack hay row: panel lo phần đó qua <see cref="ISheetHost"/>.
    internal sealed class SheetController
    {
        /// Dải tay nắm, đơn vị panel: dày chừng này ở phía game của window.
        internal const float HANDLE_THICKNESS = 64f;

        /// Tần số góc của lò xo cản tới hạn (rad/s): ~95% quãng đường trong 4.7 / ω ≈ 0.22 s.
        internal const float SPRING = 21f;

        /// Giây đà khi thả tay nắm: nấc được chọn theo điểm "độ sâu lúc thả + vận tốc × chừng này", như bong bóng chiếu điểm dừng.
        internal const float PROJECTION = 0.2f;

        private static bool? animatesOverride;

        /// Có chạy chuyển động không: Play thì có, EditMode (test) thì về đích ngay. Test chuyển động đặt bằng <see cref="AnimateForTests"/>.
        internal static bool Animates => animatesOverride ?? Application.isPlaying;

        internal static void AnimateForTests(bool? value) => animatesOverride = value;

        private readonly ISheetHost host;
        private readonly VisualElement safe;
        private readonly VisualElement sheet;
        private readonly SheetGrip grip;
        private SheetPull pull;

        /// Tay nắm (test, bàn phím).
        internal VisualElement Handle { get; }

        /// Độ sâu của ngăn (dọc trục kéo, gồm cả dải tay nắm) trong lúc kéo; null = theo nấc.
        private float? dragExtent;

        /// Esc / Back ở gốc tab đã hạ Toàn màn xuống Nửa màn trong lần mở này.
        private bool loweredByBack;

        /// Vùng an toàn và cỡ màn lúc xếp ngăn lần cuối: <see cref="KeepPlaced"/> so mỗi frame, khác (xoay máy, ẩn / hiện status bar,
        /// đổi Game view) thì xếp lại.
        private Rect placedSafeArea;
        private Vector2Int placedScreen;

        /// Độ sâu đang chạy tới nấc (đơn vị panel, dọc trục kéo); null = theo phần trăm của nấc.
        private float? motionExtent;
        private float motionVelocity;
        private float motionTarget;

        /// Phần cỡ ngăn đang trượt ra ngoài mép (0 = đúng chỗ, 1 = khuất hẳn); null = không trượt.
        private float? slide;
        private float slideVelocity;

        /// Đang trượt ra để đóng: tới 1 thì đóng thật.
        private bool closingOut;

        /// <paramref name="sheet"/> nằm trong <paramref name="safe"/>; tay nắm được thêm làm con đầu của nó.
        internal SheetController(ISheetHost host, VisualElement safe, VisualElement sheet)
        {
            this.host = host;
            this.safe = safe;
            this.sheet = sheet;
            Handle = new VisualElement { name = "SheetHandle" };
            Handle.AddToClassList("hub-handle");
            var pill = new VisualElement { name = "Pill", pickingMode = PickingMode.Ignore };
            pill.AddToClassList("hub-handle__pill");
            Handle.Add(pill);
            grip = new SheetGrip(this);
            Handle.AddManipulator(grip);
            sheet.Add(Handle);
            // Không nhận chạm trong lúc trượt ra: bấm vào row đang đi mất là chạy lệnh mà không thấy gì. Chặn ở pha trickle-down của
            // ngăn (SetEnabled(false) thì theme làm mờ cả ngăn).
            sheet.RegisterCallback<PointerDownEvent>(BlockWhileClosing, TrickleDown.TrickleDown);
        }

        /// Kéo ngăn từ header và từ đầu danh sách, không chỉ từ tay nắm (xem <see cref="SheetPull"/>). <paramref name="content"/>: danh
        /// sách đang hiện (trang hoặc log).
        internal void PullFrom(VisualElement window, VisualElement header, System.Func<ScrollView> content)
        {
            pull = new SheetPull(this, header, content);
            window.AddManipulator(pull);
        }

        /// Đang ở Nửa màn: cờ lưu theo máy, hoặc Esc vừa hạ Toàn → Nửa cho lần mở này (không ghi đè lựa chọn đã lưu; đóng là quên).
        internal bool Half => loweredByBack || HubSheet.Half;

        /// Cạnh đang neo (tính lại mỗi lần xếp chỗ, theo hướng của vùng an toàn).
        internal SheetEdge Edge { get; private set; }

        /// Đang có chuyển động (test, và để biết còn cần tick).
        internal bool Moving => motionExtent.HasValue || slide.HasValue;

        /// Đang trượt ra để đóng (panel còn mở tới khi khuất hẳn).
        internal bool Closing => closingOut;

        #region Nấc

        /// Hạ Toàn → Nửa cho lần mở này, không lưu (Esc / Back ở gốc tab).
        internal void LowerForNow()
        {
            if (Half) return;
            var from = MotionStart();
            loweredByBack = true;
            host.DetentChanged();
            AnimateExtentFrom(from, 0f);
        }

        /// Đổi nấc: lưu, rồi áp ngay lên panel đang mở. DebugHub cũng nghe <see cref="HubSheet.Changed"/> (cho lệnh `hub.half`) và gọi
        /// lại panel — lần gọi sau thấy trang đã dựng theo nấc mới thì chỉ xếp lại chỗ.
        internal void SetDetent(DebugHubSheet value) => SetDetent(value, MotionStart(), 0f);

        /// Bấm tay nắm / nút nấc ở header: Nửa ↔ Toàn.
        internal void ToggleDetent() => SetDetent(Half ? DebugHubSheet.Full : DebugHubSheet.Half);

        /// Đổi nấc, rồi cho độ sâu chạy từ <paramref name="from"/> (độ sâu đang vẽ) tới nấc mới với vận tốc ban đầu
        /// <paramref name="velocity"/>.
        private void SetDetent(DebugHubSheet value, float from, float velocity)
        {
            loweredByBack = false;
            HubSheet.Detent = value;
            host.DetentChanged();
            AnimateExtentFrom(from, velocity);
        }

        #endregion

        #region Mở / đóng

        /// Panel vừa hiện (<paramref name="fromClosed"/>: trước đó đang đóng). Mở lại giữa lúc trượt ra: quay đầu từ chỗ đang đứng. Mở từ
        /// đóng: trượt vào từ ngoài mép.
        internal void Opened(bool fromClosed)
        {
            Place();
            if (closingOut)
            {
                var from = MotionStart();
                closingOut = false;
                ForgetDrag();
                Place();
                AnimateExtentFrom(from, 0f);
            }
            else if (fromClosed) SlideIn();
        }

        /// Panel đóng thật: quên cú kéo dở, mọi chuyển động, nấc hạ tạm.
        internal void Closed()
        {
            ForgetDrag();
            StopMotion();
            loweredByBack = false;
        }

        /// Đóng bằng cử chỉ (nút ×, thả / hất tay nắm về mép): trượt ra rồi mới đóng. Ngoài Play thì đóng ngay.
        internal void Dismiss()
        {
            if (!host.IsOpen) return;
            if (!Animates)
            {
                host.CloseFromSheet();
                return;
            }
            // Nhả tay nắm nhưng giữ dragExtent: thả tay nắm về mép thì ngăn trượt ra từ độ sâu lúc thả.
            grip.Forget();
            closingOut = true;
            // Đang chạy về nấc: giữ độ sâu đang vẽ trong lúc trượt ra.
            if (motionExtent.HasValue) dragExtent ??= motionExtent;
            motionExtent = null;
            slide ??= 0f;
        }

        private void BlockWhileClosing(PointerDownEvent e)
        {
            if (closingOut) e.StopImmediatePropagation();
        }

        /// Quên cú kéo dở (đóng panel giữa lúc kéo: ×, HidesHub, ngón khác bấm Back).
        private void ForgetDrag()
        {
            dragExtent = null;
            grip.Forget();
            pull?.Forget();
        }

        #endregion

        #region Xếp chỗ

        /// Vùng an toàn trong toạ độ của lớp phủ (đơn vị panel, gốc trên-trái, y xuống). Chưa layout lần nào thì rỗng.
        internal Rect DockArea()
        {
            var rect = safe.layout;
            return float.IsNaN(rect.width) ? Rect.zero : rect;
        }

        /// Mép trên của ngăn Nửa màn neo Dưới (toạ độ thế giới của panel); null trong mọi trường hợp khác. Dòng kết quả không được
        /// nằm dưới mép này (DebugHubPanel.ShowReport).
        internal float? DockedTop()
        {
            if (!host.IsOpen || !Half || Edge != SheetEdge.Bottom) return null;
            var top = sheet.worldBound.yMin;
            return float.IsNaN(top) ? null : top;
        }

        /// Độ sâu đầy đủ của ngăn ở nấc <paramref name="half"/> (gồm dải tay nắm), dọc trục kéo, đơn vị panel.
        private static float ExtentOf(Rect area, SheetEdge edge, bool half)
        {
            if (HubSheet.Spans(edge)) return half ? area.height * HubSheet.Fraction(true) : area.height;
            if (!half) return area.width;
            return Mathf.Min(area.width, Mathf.Max(area.width * HubSheet.Fraction(false), HubSheet.MIN_SIDE_WIDTH));
        }

        /// Hướng màn để chọn cạnh: theo vùng an toàn đã layout, chưa có thì theo vùng an toàn của màn hình (cùng tỉ lệ).
        private SheetEdge EdgeNow()
        {
            var area = DockArea();
            return HubSheet.EdgeOf(area.width > 0f && area.height > 0f ? area : HubScreen.SafeArea);
        }

        /// Xếp ngăn theo vùng an toàn, cạnh và nấc (hoặc độ sâu đang kéo / đang chạy). Mọi lần mở / dựng / đổi nấc / đổi phía / đổi vùng
        /// an toàn đều qua đây; chỉ gán style, Yoga lo phần còn lại ở lượt layout kế.
        internal void Place()
        {
            PlaceSafeArea();
            Edge = EdgeNow();
            var edge = Edge;
            var spans = HubSheet.Spans(edge);
            var style = sheet.style;
            style.left = Pin(edge != SheetEdge.Right);
            style.right = Pin(edge != SheetEdge.Left);
            style.top = Pin(edge != SheetEdge.Bottom);
            style.bottom = Pin(edge != SheetEdge.Top);
            // Tay nắm luôn ở phía game: Dưới → trên window, Trên → dưới, Phải → trái, Trái → phải.
            style.flexDirection = edge switch
            {
                SheetEdge.Top => FlexDirection.ColumnReverse,
                SheetEdge.Right => FlexDirection.Row,
                SheetEdge.Left => FlexDirection.RowReverse,
                _ => FlexDirection.Column,
            };
            var half = Half;
            StyleLength depth;
            StyleLength min = StyleKeyword.Auto;
            StyleLength max = StyleKeyword.None;
            if (dragExtent.HasValue) depth = dragExtent.Value;
            else if (motionExtent.HasValue) depth = motionExtent.Value;
            else if (spans) depth = Length.Percent(half ? HubSheet.Fraction(true) * 100f : 100f);
            else if (!half) depth = Length.Percent(100f);
            else
            {
                // Nửa màn cạnh bên: bề ngang đã kéo (mặc định 46%) nhưng không hẹp hơn một row nhãn + điều khiển, và không quá cả vùng.
                depth = Length.Percent(HubSheet.Fraction(false) * 100f);
                min = HubSheet.MIN_SIDE_WIDTH;
                max = Length.Percent(100f);
            }
            if (spans)
            {
                style.width = StyleKeyword.Auto;
                style.minWidth = StyleKeyword.Auto;
                style.maxWidth = StyleKeyword.None;
                style.height = depth;
                style.minHeight = min;
                style.maxHeight = max;
            }
            else
            {
                style.height = StyleKeyword.Auto;
                style.minHeight = StyleKeyword.Auto;
                style.maxHeight = StyleKeyword.None;
                style.width = depth;
                style.minWidth = min;
                style.maxWidth = max;
            }
            sheet.EnableInClassList("hub-sheet--bottom", edge == SheetEdge.Bottom);
            sheet.EnableInClassList("hub-sheet--top", edge == SheetEdge.Top);
            sheet.EnableInClassList("hub-sheet--right", edge == SheetEdge.Right);
            sheet.EnableInClassList("hub-sheet--left", edge == SheetEdge.Left);
            Handle.EnableInClassList("hub-handle--side", !spans);
        }

        /// Neo sát mép (0) hoặc để trống (auto).
        private static StyleLength Pin(bool pinned) => pinned ? new StyleLength(0f) : new StyleLength(StyleKeyword.Auto);

        /// Lề của "Safe" = phần màn ngoài vùng an toàn, phần trăm của màn (trái / phải theo bề ngang, trên / dưới theo chiều cao).
        private void PlaceSafeArea()
        {
            float width = Mathf.Max(1, HubScreen.Width), height = Mathf.Max(1, HubScreen.Height);
            var area = HubScreen.SafeArea;
            placedSafeArea = HubScreen.RawSafeArea;
            placedScreen = new Vector2Int(HubScreen.Width, HubScreen.Height);
            var style = safe.style;
            style.left = Length.Percent(area.xMin / width * 100f);
            style.right = Length.Percent((width - area.xMax) / width * 100f);
            // Screen.safeArea gốc dưới-trái, panel gốc trên-trái.
            style.top = Length.Percent((height - area.yMax) / height * 100f);
            style.bottom = Length.Percent(area.yMin / height * 100f);
        }

        /// Gọi mỗi frame lúc panel mở: hai phép so, xếp lại khi màn / vùng an toàn đổi.
        internal void KeepPlaced()
        {
            if (HubScreen.RawSafeArea == placedSafeArea && HubScreen.Width == placedScreen.x && HubScreen.Height == placedScreen.y) return;
            // Đích của chuyển động đo theo vùng cũ: bỏ, về thẳng nấc theo vùng mới.
            motionExtent = null;
            motionVelocity = 0f;
            Place();
        }

        #endregion

        #region Kéo

        /// Độ sâu của ngăn lúc này (gồm dải tay nắm), dọc trục kéo.
        private float CurrentExtent()
        {
            var rect = sheet.layout;
            var extent = HubSheet.Spans(Edge) ? rect.height : rect.width;
            return float.IsNaN(extent) ? ExtentOf(DockArea(), Edge, Half) : extent;
        }

        internal void BeginDrag()
        {
            // Nắm lại giữa lúc ngăn đang chạy: bắt lấy đúng chỗ đang vẽ, thôi chạy; đang trượt vào / ra thì về chỗ.
            dragExtent = CurrentExtent();
            motionExtent = null;
            motionVelocity = 0f;
            if (slide.HasValue)
            {
                slide = null;
                slideVelocity = 0f;
                closingOut = false;
                sheet.style.translate = StyleKeyword.Null;
            }
        }

        /// <paramref name="delta"/>: dịch chuyển của con trỏ trong toạ độ panel (y xuống). Kéo về phía game là sâu thêm.
        internal void Drag(Vector2 delta)
        {
            dragExtent ??= CurrentExtent();
            var grow = GrowOf(Edge, delta);
            // Kẹp ngay ở đây (không chỉ lúc vẽ): kéo quá Toàn màn rồi kéo ngược thì ngăn đi theo tay ngay.
            var area = DockArea();
            var full = HubSheet.Spans(Edge) ? area.height : area.width;
            dragExtent = Mathf.Clamp(dragExtent.Value + grow, HANDLE_THICKNESS + 1f, Mathf.Max(HANDLE_THICKNESS + 1f, full));
            Place();
        }

        /// Thả: chiếu điểm dừng = độ sâu lúc thả + vận tốc × <see cref="PROJECTION"/> (hất nhanh là đi tiếp theo đà, như bong bóng).
        /// Điểm chiếu nông hơn <see cref="HubSheet.CLOSE_FRACTION"/> cả vùng thì đóng (về dock ghim), sâu hơn <see cref="HubSheet.FULL_SNAP"/>
        /// thì Toàn màn, ở giữa thì Nửa màn **đứng đúng điểm đó** (không nông hơn <see cref="HubSheet.MIN_FRACTION"/>) và nhớ độ sâu này
        /// cho các lần mở sau.
        /// <paramref name="velocity"/>: vận tốc con trỏ lúc nhấc tay, toạ độ panel (y xuống), đơn vị panel / giây.
        internal void EndDrag(Vector2 velocity = default)
        {
            if (dragExtent == null) return;
            var extent = dragExtent.Value;
            dragExtent = null;
            var area = DockArea();
            var edge = EdgeNow();
            var full = ExtentOf(area, edge, false);
            // Cú hất cực mạnh chiếu không quá một lần cả vùng (đơn vị panel tuỳ cỡ màn, nên kẹp theo vùng chứ không theo số cố định).
            var grow = Mathf.Clamp(GrowOf(edge, velocity), -full / PROJECTION, full / PROJECTION);
            var projected = extent + grow * PROJECTION;
            var fraction = full > 0f ? projected / full : 1f;
            if (fraction < HubSheet.CLOSE_FRACTION)
            {
                // Trượt ra từ chỗ đang đứng: giữ độ sâu lúc thả (dragExtent) tới khi đóng hẳn — Closed quên nó.
                if (Animates) dragExtent = extent;
                Dismiss();
                return;
            }
            var target = fraction >= HubSheet.FULL_SNAP ? DebugHubSheet.Full : DebugHubSheet.Half;
            if (target == DebugHubSheet.Half) HubSheet.SetFraction(HubSheet.Spans(edge), fraction);
            // Thả về đúng nấc đang có (kể cả nấc hạ tạm bằng Esc): chỉ chạy về chỗ.
            if ((target == DebugHubSheet.Half) == Half)
            {
                Place();
                AnimateExtentFrom(extent, grow);
            }
            else SetDetent(target, extent, grow);
        }

        /// Thành phần "sâu thêm" của một vector trong toạ độ panel (y xuống), theo cạnh neo.
        private static float GrowOf(SheetEdge edge, Vector2 delta) => edge switch
        {
            SheetEdge.Bottom => -delta.y,
            SheetEdge.Top => delta.y,
            SheetEdge.Right => -delta.x,
            _ => delta.x,
        };

        #endregion

        #region Chuyển động

        /// Độ sâu đang vẽ, làm điểm xuất phát của chuyển động (NaN = chưa có layout, không chạy).
        private float MotionStart()
        {
            if (!host.IsOpen) return float.NaN;
            if (motionExtent.HasValue) return motionExtent.Value;
            var rect = sheet.layout;
            return HubSheet.Spans(Edge) ? rect.height : rect.width;
        }

        /// Mở từ trạng thái đóng: bắt đầu khuất ngoài mép rồi trượt vào.
        private void SlideIn()
        {
            if (!Animates) return;
            slide = 1f;
            slideVelocity = 0f;
            ApplySlide();
        }

        /// Chạy độ sâu từ <paramref name="from"/> tới độ sâu của nấc đang dùng, mang theo <paramref name="velocity"/> (đơn vị panel / giây,
        /// dương = sâu thêm). Không có layout (chưa xếp lần nào) hoặc ngoài Play thì thôi: Place đặt thẳng phần trăm.
        private void AnimateExtentFrom(float from, float velocity)
        {
            if (!Animates || !host.IsOpen) return;
            var area = DockArea();
            if (area.width <= 0f || area.height <= 0f || float.IsNaN(from)) return;
            motionTarget = ExtentOf(area, Edge, Half);
            if (Mathf.Abs(motionTarget - from) < 0.5f && Mathf.Abs(velocity) < 1f) return;
            motionExtent = from;
            motionVelocity = velocity;
            Place();
        }

        /// Quên mọi chuyển động, về đúng chỗ (đóng thật).
        private void StopMotion()
        {
            motionExtent = null;
            motionVelocity = 0f;
            slide = null;
            slideVelocity = 0f;
            closingOut = false;
            sheet.style.translate = StyleKeyword.Null;
        }

        /// Gọi mỗi frame lúc panel mở (test gọi tay). Trả về true khi còn chạy.
        internal bool Tick(float deltaTime)
        {
            if (!Moving) return false;
            var dt = Mathf.Min(deltaTime, 1f / 30f);
            if (dt <= 0f) return true;

            if (motionExtent.HasValue)
            {
                var extent = motionExtent.Value;
                var done = Spring(ref extent, ref motionVelocity, motionTarget, dt, 0.5f, 20f);
                // Không cho lố quá cả vùng hay mỏng hơn tay nắm (cú hất mạnh vào Toàn màn).
                var area = DockArea();
                var full = HubSheet.Spans(Edge) ? area.height : area.width;
                extent = Mathf.Clamp(extent, HANDLE_THICKNESS + 1f, Mathf.Max(HANDLE_THICKNESS + 1f, full));
                motionExtent = done ? null : extent;
                Place();
            }

            if (slide.HasValue)
            {
                var value = slide.Value;
                var done = Spring(ref value, ref slideVelocity, closingOut ? 1f : 0f, dt, 0.002f, 0.05f);
                if (done)
                {
                    var close = closingOut;
                    slide = null;
                    slideVelocity = 0f;
                    sheet.style.translate = StyleKeyword.Null;
                    if (close)
                    {
                        closingOut = false;
                        host.CloseFromSheet();
                        return false;
                    }
                }
                else
                {
                    slide = value;
                    ApplySlide();
                }
            }
            return Moving;
        }

        /// Lò xo cản tới hạn, một bước Euler bán ẩn. Trả về true khi đã về đích (gán đúng đích).
        private static bool Spring(ref float x, ref float v, float target, float dt, float epsilon, float restSpeed)
        {
            var accel = SPRING * SPRING * (target - x) - 2f * SPRING * v;
            v += accel * dt;
            x += v * dt;
            if (Mathf.Abs(target - x) > epsilon || Mathf.Abs(v) > restSpeed) return false;
            x = target;
            v = 0f;
            return true;
        }

        /// Dịch ngăn ra phía mép mà nó neo, theo phần cỡ của chính nó.
        private void ApplySlide()
        {
            var amount = Mathf.Clamp01(slide ?? 0f) * 100f;
            sheet.style.translate = Edge switch
            {
                SheetEdge.Bottom => new Translate(0f, Length.Percent(amount)),
                SheetEdge.Top => new Translate(0f, Length.Percent(-amount)),
                SheetEdge.Right => new Translate(Length.Percent(amount), 0f),
                _ => new Translate(Length.Percent(-amount), 0f),
            };
        }

        #endregion
    }

    /// Tay nắm của ngăn kéo: bấm = đổi Nửa ↔ Toàn, kéo (quá <see cref="THRESHOLD"/> đơn vị panel dọc trục của cạnh) = đổi độ sâu, thả
    /// ở đâu đứng ở đó (xem <see cref="SheetController.EndDrag"/>). Giữ pointer suốt cú kéo; mất pointer giữa chừng (panel đóng, element rời cây) thì thả như nhấc tay.
    internal sealed class SheetGrip : PointerManipulator
    {
        /// Như ngưỡng kéo của EventSystem: run tay khi bấm không thành kéo.
        internal const float THRESHOLD = 12f;

        private readonly SheetController sheet;
        private readonly VelocityTracker velocity = new();
        private int pointerId = -1;
        private Vector2 start;
        private Vector2 last;
        private bool dragging;

        internal SheetGrip(SheetController owner) => sheet = owner;

        protected override void RegisterCallbacksOnTarget()
        {
            target.RegisterCallback<PointerDownEvent>(OnDown);
            target.RegisterCallback<PointerMoveEvent>(OnMove);
            target.RegisterCallback<PointerUpEvent>(OnUp);
            target.RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
        }

        protected override void UnregisterCallbacksFromTarget()
        {
            target.UnregisterCallback<PointerDownEvent>(OnDown);
            target.UnregisterCallback<PointerMoveEvent>(OnMove);
            target.UnregisterCallback<PointerUpEvent>(OnUp);
            target.UnregisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
        }

        /// Quên cú bấm / kéo dở mà không đổi nấc (panel đóng).
        internal void Forget()
        {
            dragging = false;
            var id = pointerId;
            pointerId = -1;
            if (id >= 0 && target != null && target.HasPointerCapture(id)) target.ReleasePointer(id);
        }

        private void OnDown(PointerDownEvent e)
        {
            if (pointerId >= 0 || e.button != 0) return;
            pointerId = e.pointerId;
            start = last = e.position;
            dragging = false;
            velocity.Reset();
            velocity.Sample(start, Time.realtimeSinceStartup);
            target.CapturePointer(pointerId);
            e.StopPropagation();
        }

        private void OnMove(PointerMoveEvent e)
        {
            if (e.pointerId != pointerId) return;
            Vector2 position = e.position;
            velocity.Sample(position, Time.realtimeSinceStartup);
            if (!dragging)
            {
                var moved = position - start;
                var along = HubSheet.Spans(sheet.Edge) ? Mathf.Abs(moved.y) : Mathf.Abs(moved.x);
                // Bấm tay nắm là đổi nấc: rung tay khi bấm (dưới touch slop 8 dp) không được thành kéo, cũng không được nuốt cú bấm.
                if (along < Ui.Slop(target, e.pointerType, THRESHOLD)) return;
                dragging = true;
                sheet.BeginDrag();
                last = start;
            }
            sheet.Drag(position - last);
            last = position;
            e.StopPropagation();
        }

        private void OnUp(PointerUpEvent e)
        {
            if (e.pointerId != pointerId) return;
            var dragged = dragging;
            var speed = velocity.VelocityAt(e.position, Time.realtimeSinceStartup);
            Forget();
            if (dragged) sheet.EndDrag(speed);
            else sheet.ToggleDetent();
            e.StopPropagation();
        }

        private void OnCaptureOut(PointerCaptureOutEvent e)
        {
            if (e.pointerId != pointerId) return;
            var dragged = dragging;
            dragging = false;
            pointerId = -1;
            if (dragged) sheet.EndDrag();
        }
    }
}
