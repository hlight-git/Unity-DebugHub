using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Loé sáng ngắn khi một row vừa chạy: lớp màu accent dưới chữ, mờ dần trong <see cref="SECONDS"/> giây rồi tự tắt. Lớp con
    /// riêng (như lớp lên cò) chứ không đổi màu nền row: nền đã đổi theo hover.
    ///
    /// Màu là `--hub-flash`, màu ĐẶC đã trộn sẵn trên nền row (Linear color space trộn alpha tuyến tính, xem Tokens.uss); mờ dần
    /// bằng opacity. Tạo lần đầu cần, lần sau dùng lại; nhịp mờ là một việc hẹn của element, dừng khi tắt.
    internal sealed class FlashOverlay
    {
        internal const string NAME = "Flash";
        internal const float SECONDS = 0.5f;

        private readonly VisualElement overlay;
        private IVisualElementScheduledItem fade;
        private float start;

        internal FlashOverlay(VisualElement host)
        {
            overlay = new VisualElement { name = NAME, pickingMode = PickingMode.Ignore };
            overlay.AddToClassList("row__flash");
            overlay.Show(false);
            // Dưới chữ, trên nền của host.
            host.Insert(0, overlay);
        }

        /// Đang hiện (chưa mờ hết).
        internal bool Playing => overlay.Shown();

        internal void Play()
        {
            start = Time.unscaledTime;
            overlay.style.opacity = 1f;
            overlay.Show(true);
            fade ??= overlay.schedule.Execute(Step).Every(0);
            fade.Resume();
        }

        internal void Stop()
        {
            fade?.Pause();
            overlay.Show(false);
        }

        private void Step()
        {
            var t = (Time.unscaledTime - start) / SECONDS;
            if (t >= 1f)
            {
                Stop();
                return;
            }
            overlay.style.opacity = 1f - t;
        }
    }
}
