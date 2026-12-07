using System;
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
        private const string ON = "row__flash--on";

        private readonly VisualElement overlay;
        private readonly Action fadeOut;
        private readonly Action stop;
        private IVisualElementScheduledItem fading;
        private IVisualElementScheduledItem ending;

        internal FlashOverlay(VisualElement host)
        {
            overlay = new VisualElement { name = NAME, pickingMode = PickingMode.Ignore };
            overlay.AddToClassList("row__flash");
            overlay.Show(false);
            // Dưới chữ, trên nền của host.
            host.Insert(0, overlay);
            fadeOut = () => overlay.RemoveFromClassList(ON);
            stop = Stop;
        }

        internal bool Playing => overlay.Shown();

        /// Rõ ngay rồi mờ dần bằng transition opacity của USS (Rows.uss), tắt hẳn khi hết <see cref="SECONDS"/>. Trước đây là một
        /// việc lặp mỗi frame gán opacity: nay không có code nào chạy mỗi frame.
        internal void Play()
        {
            overlay.AddToClassList(ON);
            overlay.Show(true);
            // Gỡ `--on` ở lượt sau, khi style đã tính bản rõ: cùng lượt thì transition không có điểm đầu.
            fading?.Pause();
            fading = overlay.schedule.Execute(fadeOut).StartingIn(20);
            ending?.Pause();
            ending = overlay.schedule.Execute(stop).StartingIn((long)(SECONDS * 1000f) + 20);
        }

        internal void Stop()
        {
            fading?.Pause();
            ending?.Pause();
            overlay.RemoveFromClassList(ON);
            overlay.Show(false);
        }
    }
}
