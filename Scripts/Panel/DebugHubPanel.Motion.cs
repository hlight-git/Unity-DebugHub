using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Chuyển động của ngăn kéo: trượt vào khi mở, trượt ra khi đóng bằng cử chỉ (thả / hất tay nắm, nút ×), và đổi độ sâu bằng lò
    /// xo khi đổi nấc (thả tay nắm, bấm tay nắm, nút nấc, Esc hạ nấc). Trạng thái (nấc, IsOpen của lần đóng thường) đổi ngay; chỉ phần
    /// vẽ đi sau.
    ///
    /// Trượt vào / ra là `translate` theo phần trăm cỡ của chính ngăn: không cần layout, không làm Yoga tính lại. Đổi độ sâu thì phải
    /// đặt chiều cao / bề ngang (số đơn vị panel) mỗi frame trong lúc chạy, rồi trả về phần trăm của nấc.
    ///
    /// Chỉ chạy trong Play (<see cref="SheetAnimates"/>): EditMode test không tick Update, nên mọi thứ về đích ngay — test riêng của chuyển
    /// động bật cờ và gọi <see cref="TickSheetMotion"/>.
    public partial class DebugHubPanel
    {
        /// Tần số góc của lò xo cản tới hạn (rad/s): ~95% quãng đường trong 4.7 / ω ≈ 0.22 s.
        internal const float SHEET_SPRING = 21f;

        /// Giây đà khi thả tay nắm: nấc được chọn theo điểm "độ sâu lúc thả + vận tốc × chừng này", như bong bóng chiếu điểm dừng.
        internal const float SHEET_PROJECTION = 0.2f;

        private static bool? animatesOverride;

        /// Có chạy chuyển động không: Play thì có, EditMode (test) thì về đích ngay. Test chuyển động đặt bằng <see cref="AnimateSheetForTests"/>.
        internal static bool SheetAnimates => animatesOverride ?? Application.isPlaying;

        internal static void AnimateSheetForTests(bool? value) => animatesOverride = value;

        /// Độ sâu đang chạy tới nấc (đơn vị panel, dọc trục kéo); null = theo phần trăm của nấc.
        private float? motionExtent;
        private float motionVelocity;
        private float motionTarget;

        /// Phần cỡ ngăn đang trượt ra ngoài mép (0 = đúng chỗ, 1 = khuất hẳn); null = không trượt.
        private float? slide;
        private float slideVelocity;

        /// Đang trượt ra để đóng: tới 1 thì Close thật.
        private bool closingOut;

        /// Đang có chuyển động (test, và để biết còn cần tick).
        internal bool SheetMoving => motionExtent.HasValue || slide.HasValue;

        /// Đang trượt ra để đóng (IsOpen còn true tới khi khuất hẳn).
        internal bool SheetClosing => closingOut;

        /// Đóng bằng cử chỉ (nút ×, thả / hất tay nắm về mép): trượt ra rồi mới đóng. Ngoài Play thì đóng ngay như <see cref="Close"/>.
        internal void Dismiss()
        {
            if (!IsOpen) return;
            if (!SheetAnimates)
            {
                Close();
                return;
            }
            // Nhả tay nắm nhưng giữ dragExtent: thả tay nắm về mép thì ngăn trượt ra từ độ sâu lúc thả.
            grip?.Forget();
            closingOut = true;
            // Đang chạy về nấc: giữ độ sâu đang vẽ trong lúc trượt ra.
            if (motionExtent.HasValue) dragExtent ??= motionExtent;
            motionExtent = null;
            slide ??= 0f;
            // Không nhận chạm trong lúc trượt ra: bấm vào row đang đi mất là chạy lệnh mà không thấy gì. Chặn ở pha trickle-down của
            // ngăn (SetEnabled(false) thì theme làm mờ cả ngăn).
            if (!closeBlockerWired)
            {
                closeBlockerWired = true;
                sheet.RegisterCallback<PointerDownEvent>(BlockWhileClosing, TrickleDown.TrickleDown);
            }
        }

        private bool closeBlockerWired;

        private void BlockWhileClosing(PointerDownEvent e)
        {
            if (closingOut) e.StopImmediatePropagation();
        }

        /// Mở từ trạng thái đóng: bắt đầu khuất ngoài mép rồi trượt vào.
        private void SlideIn()
        {
            if (!SheetAnimates) return;
            slide = 1f;
            slideVelocity = 0f;
            ApplySlide();
        }

        /// Mở lại trong lúc đang trượt ra: quay đầu trượt vào từ chỗ đang đứng.
        private void CancelClosing() => closingOut = false;

        /// Chạy độ sâu từ <paramref name="from"/> tới độ sâu của nấc đang dùng, mang theo <paramref name="velocity"/> (đơn vị panel / giây,
        /// dương = sâu thêm). Không có layout (chưa xếp lần nào) hoặc ngoài Play thì thôi: PlaceSheet đặt thẳng phần trăm.
        private void AnimateExtentFrom(float from, float velocity)
        {
            if (!SheetAnimates || !IsOpen) return;
            var area = DockArea();
            if (area.width <= 0f || area.height <= 0f || float.IsNaN(from)) return;
            motionTarget = ExtentOf(area, DockedEdge, SheetHalf);
            if (Mathf.Abs(motionTarget - from) < 0.5f && Mathf.Abs(velocity) < 1f) return;
            motionExtent = from;
            motionVelocity = velocity;
            PlaceSheet();
        }

        /// Quên mọi chuyển động, về đúng chỗ (đóng thật, đổi vùng an toàn giữa chừng).
        private void StopSheetMotion()
        {
            motionExtent = null;
            motionVelocity = 0f;
            slide = null;
            slideVelocity = 0f;
            if (sheet == null) return;
            CancelClosing();
            sheet.style.translate = StyleKeyword.Null;
        }

        /// Update gọi mỗi frame lúc panel mở (test gọi tay). Trả về true khi còn chạy.
        internal bool TickSheetMotion(float deltaTime)
        {
            if (!SheetMoving || sheet == null) return false;
            var dt = Mathf.Min(deltaTime, 1f / 30f);
            if (dt <= 0f) return true;

            if (motionExtent.HasValue)
            {
                var extent = motionExtent.Value;
                var done = Spring(ref extent, ref motionVelocity, motionTarget, dt, 0.5f, 20f);
                // Không cho lố quá cả vùng hay mỏng hơn tay nắm (cú hất mạnh vào Toàn màn).
                var area = DockArea();
                var full = HubSheet.Spans(DockedEdge) ? area.height : area.width;
                extent = Mathf.Clamp(extent, HANDLE_THICKNESS + 1f, Mathf.Max(HANDLE_THICKNESS + 1f, full));
                motionExtent = done ? null : extent;
                PlaceSheet();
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
                        CancelClosing();
                        Close();
                        return false;
                    }
                }
                else
                {
                    slide = value;
                    ApplySlide();
                }
            }
            return SheetMoving;
        }

        /// Lò xo cản tới hạn, một bước Euler bán ẩn. Trả về true khi đã về đích (gán đúng đích).
        private static bool Spring(ref float x, ref float v, float target, float dt, float epsilon, float restSpeed)
        {
            var accel = SHEET_SPRING * SHEET_SPRING * (target - x) - 2f * SHEET_SPRING * v;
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
            sheet.style.translate = DockedEdge switch
            {
                SheetEdge.Bottom => new Translate(0f, Length.Percent(amount)),
                SheetEdge.Top => new Translate(0f, Length.Percent(-amount)),
                SheetEdge.Right => new Translate(Length.Percent(amount), 0f),
                _ => new Translate(Length.Percent(-amount), 0f),
            };
        }
    }
}
