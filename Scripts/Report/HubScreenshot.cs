using System;
using System.Collections;
using System.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hlight.Debug.Hub
{
    /// Ảnh màn game cho báo lỗi: ẩn gốc UI Toolkit của hub (<see cref="HubCanvases"/>: mọi lớp — panel, bong bóng, dock, dòng kết
    /// quả, ô FPS, ô log nổi) ngay lúc gọi, chụp ở cuối frame đó (UI Toolkit đã vẽ frame này không có hub), hiện lại — hub biến mất
    /// đúng một frame. Kết quả là PNG cỡ màn hình, null khi không chụp được (EditMode, hub chưa có, lỗi chụp).
    internal static class HubScreenshot
    {
        internal static Task<byte[]> Capture()
        {
            if (!Application.isPlaying) return Task.FromResult<byte[]>(null);
            // Chạy tiếp của người chờ không chạy lồng trong coroutine của hub: lỗi của họ không làm gãy lượt bật lại canvas.
            var done = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
            if (!DebugHub.Run(Run(done))) done.TrySetResult(null);
            return done.Task;
        }

        private static IEnumerator Run(TaskCompletionSource<byte[]> done)
        {
            var hidden = HubCanvases.HideAll();
            yield return new WaitForEndOfFrame();
            Texture2D texture = null;
            try
            {
                texture = ScreenCapture.CaptureScreenshotAsTexture();
                done.TrySetResult(texture ? texture.EncodeToPNG() : null);
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogWarning($"[DebugHub] Không chụp được màn hình cho báo lỗi: {exception.Message}");
                done.TrySetResult(null);
            }
            finally
            {
                if (texture) Object.Destroy(texture);
                HubCanvases.Restore(hidden);
            }
        }
    }
}
