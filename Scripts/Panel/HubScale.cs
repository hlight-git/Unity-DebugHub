using System;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Cỡ của cả hub: hệ số nhân lên đơn vị panel (<see cref="ScreenUnit"/>: canvas tham chiếu 1080×1920, trung bình nhân hai chiều,
    /// khung không thấp hơn <see cref="MIN_CANVAS_HEIGHT"/>). Gồm ba phần:
    ///
    /// 1. Mật độ (<see cref="HubDensity.ScaleOf"/>): Gọn 0,6, Thoáng 1.
    /// 2. Sàn theo màn hình: nhãn dòng lệnh không nhỏ hơn <see cref="MIN_LABEL_PIXELS"/> pixel **thật trên màn người xem**.
    ///    Khung game trên PC (Game view, Device Simulator, giả lập Android) thường bị thu nhỏ để vừa cửa sổ, nên một pixel
    ///    buffer nhỏ hơn một pixel màn hình: Gọn trên khung điện thoại ~400 px của Game view từng chỉ còn nhãn ~13 px, chip ~9 px.
    /// 3. Hệ số người dùng (<see cref="User"/>, A−/A+ trong `⋯`, `hub.scale`): phần không đo được, nhất là cửa sổ giả lập.
    ///
    /// Không đọc PlayerPrefs / SystemInfo tới lần đầu có người hỏi — máy chưa mở khoá không tốn gì.
    internal static class HubScale
    {
        internal const string KEY = "DebugHub.Scale";

        internal const float MIN_USER = 0.7f;
        internal const float MAX_USER = 1.6f;
        internal const float USER_STEP = 0.1f;

        /// Cỡ chữ nhãn của row lệnh, đơn vị canvas Thoáng (prefab: m_fontSize 54).
        internal const float LABEL_UNITS = 54f;

        /// Nhãn không nhỏ hơn chừng này pixel thật. 15 px là cỡ chữ thân của ứng dụng desktop; chữ phụ ở 0,8–0,9 lần nhãn.
        internal const float MIN_LABEL_PIXELS = 15f;

        /// Sàn không đẩy hệ số quá mức này: canvas hẹp quá thì bố cục panel chật. Muốn to hơn thì A+.
        internal const float MAX_FLOOR = 1.25f;

        /// Chiều dài cạnh lớn của cửa sổ giả lập Android trên PC khi không đo được (từ trong máy ảo không thấy cửa sổ):
        /// giả lập thường mở vừa chiều cao màn PC 1080p.
        internal const float ASSUMED_EMULATOR_WINDOW_PIXELS = 900f;

        /// Editor mới chiếu lại kích thước cửa sổ Game view / Simulator sau chừng này giây (Update hỏi mỗi frame).
        private const float VIEW_POLL_SECONDS = 0.5f;

        private static readonly Vector2 Reference = new(1080f, 1920f);

        /// Khung hub không thấp hơn chừng này đơn vị (75% chiều cao 1920 của khung tham chiếu). Chỉ màn ngang của điện thoại chạm
        /// trần: trung bình nhân giữ chữ cùng cỡ khi xoay máy, nhưng màn ngang chỉ cao ~960 đơn vị — panel còn ~3 dòng. Trần kéo chữ
        /// ngang về ~2/3 chữ dọc, ~7–8 dòng Thoáng. Màn dọc không chạm; máy tính bảng ngang chạm nhẹ (iPad 2048×1536: 1,07 thay 1,23).
        internal const float MIN_CANVAS_HEIGHT = 1440f;

        /// Bản trong RAM của kho này, giữ ở HubState (thay cả bộ là đọc lại HubStore).
        internal sealed class State
        {
            internal float? user;
        }

        private static State S => HubState.Current.Saved.scale;
        private static Vector2 viewPixels;
        private static float nextViewPoll;

        /// Editor gắn hàm này (Hlight.Debug.Hub.Editor.GameViewDisplay): vùng mà Game view / Device Simulator vẽ khung game lên
        /// màn PC, pixel thật. Zero = không biết. Null ngoài Editor.
        internal static Func<Vector2> EditorViewPixels;

        /// Bắn khi hệ số người dùng đổi (không bắn khi gán lại đúng giá trị đang dùng).
        internal static event Action Changed;

        /// Hệ số người dùng, <see cref="MIN_USER"/>–<see cref="MAX_USER"/>, mặc định 1. Gán = làm tròn theo
        /// <see cref="USER_STEP"/>, lưu ngay (vuốt tắt app trên Android không có OnApplicationQuit).
        internal static float User
        {
            get => S.user ??= Normalize(HubStore.GetFloat(KEY, 1f));
            set
            {
                var was = User;
                var now = Normalize(value);
                if (Mathf.Approximately(was, now)) return;
                S.user = now;
                HubStore.SetFloat(KEY, now);
                HubPrefs.Save();
                Changed?.Invoke();
            }
        }

        /// Một nấc A− (-1) / A+ (+1).
        internal static void Step(int direction) => User += direction * USER_STEP;

        /// Hệ số áp cho CanvasScaler lúc này: mật độ, sàn theo màn hình đang chiếu, rồi nhân hệ số người dùng.
        internal static float Effective(DebugHubDensity density)
        {
            PollView(true);
            return Compute(HubDensity.ScaleOf(density), User, HubScreen.Width, HubScreen.Height, DisplayFactor());
        }

        /// Đổi khi màn hình / cửa sổ chiếu game đổi cỡ: ai áp <see cref="Effective"/> giữ bản cũ, khác thì áp lại. Rẻ, gọi mỗi frame.
        internal static Vector4 Signature()
        {
            PollView(false);
            return new Vector4(HubScreen.Width, HubScreen.Height, Mathf.Round(viewPixels.x), Mathf.Round(viewPixels.y));
        }

        /// <paramref name="display"/>: pixel thật trên một pixel buffer (≤ 1 khi khung game bị thu nhỏ).
        internal static float Compute(float densityScale, float userScale, float width, float height, float display)
        {
            var screen = ScreenUnit(width, height);
            var floor = MIN_LABEL_PIXELS / (LABEL_UNITS * screen * Mathf.Max(0.05f, display));
            return Mathf.Max(densityScale, Mathf.Min(floor, MAX_FLOOR)) * Normalize(userScale);
        }

        /// Pixel buffer của một đơn vị panel ở hệ số 1 trên màn <paramref name="width"/>×<paramref name="height"/>: căn(W·H / 1080·1920)
        /// (trung bình nhân của tỉ lệ ngang và dọc — không đổi khi xoay máy), nhưng không quá H / <see cref="MIN_CANVAS_HEIGHT"/>.
        /// Dọc 1080×2160: 1,06; ngang 2658×960: 0,67 (không trần 1,11). Bản uGUI dùng CanvasScaler Expand (min(W/1080, H/1920)): dọc
        /// 1,0 nhưng ngang 0,5 — chữ ngang chỉ bằng nửa chữ dọc trên cùng máy. PanelSettings "Scale With Screen Size" của UI Toolkit
        /// không có kiểu này, nên HubDocument dùng "Constant Pixel Size" và tự đặt scale = cái này × hệ số cỡ.
        internal static float ScreenUnit(float width, float height)
        {
            float w = Mathf.Max(1f, width), h = Mathf.Max(1f, height);
            return Mathf.Min(Mathf.Sqrt(w * h / (Reference.x * Reference.y)), h / MIN_CANVAS_HEIGHT);
        }

        /// Tỉ lệ khung game được vẽ lên màn hình: Editor đo cửa sổ chiếu game, giả lập Android đoán theo cửa sổ thường gặp, máy thật
        /// và bản PC là 1.
        internal static float DisplayFactor()
        {
            // Màn giả lập (test): không có Game view nào đứng sau nó.
            if (HubScreen.Simulated) return 1f;
            float width = Mathf.Max(1f, HubScreen.Width), height = Mathf.Max(1f, HubScreen.Height);
            if (viewPixels.x > 0f && viewPixels.y > 0f) return Mathf.Min(1f, viewPixels.x / width, viewPixels.y / height);
            if (Application.isMobilePlatform &&
                HubDensity.LooksLikeEmulator(SystemInfo.deviceModel, SystemInfo.graphicsDeviceName))
                return Mathf.Min(1f, ASSUMED_EMULATOR_WINDOW_PIXELS / Mathf.Max(width, height));
            return 1f;
        }

        /// Quên bản đã đọc: lần hỏi kế tiếp đọc lại PlayerPrefs. Cho test.
        internal static void Unload() => S.user = null;

        private static float Normalize(float value)
        {
            if (float.IsNaN(value) || value <= 0f) return 1f;
            return Mathf.Clamp(Mathf.Round(value / USER_STEP) * USER_STEP, MIN_USER, MAX_USER);
        }

        private static void PollView(bool force)
        {
            if (EditorViewPixels == null) return;
            var now = Time.realtimeSinceStartup;
            if (!force && now < nextViewPoll) return;
            nextViewPoll = now + VIEW_POLL_SECONDS;
            viewPixels = EditorViewPixels();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Changed = null;
            nextViewPoll = 0f;
        }
    }
}
