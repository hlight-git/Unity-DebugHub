using System;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Mật độ của hub. Cùng một cấu trúc, hai cỡ: chọn theo **cách trỏ** (chuột / ngón tay), không theo kích thước màn
    /// — giả lập Android trên PC có màn hình như điện thoại mà tester dùng chuột.
    public enum DebugHubDensity
    {
        /// Gọn, cho chuột: cả hub nhỏ lại (<see cref="HubDensity.COMPACT_SCALE"/>), lệnh chạy ngay và công tắc xếp lưới
        /// 2 cột, dòng sáng lên khi rê chuột.
        Compact,

        /// Thoáng, cho ngón tay: cỡ như trước khi có mật độ (canvas tham chiếu 1080×1920), một cột.
        Comfy,
    }

    /// Mật độ đang dùng, lưu và tự chọn. Không đụng PlayerPrefs / SystemInfo tới lần đầu có người hỏi
    /// <see cref="Current"/> (hub hiện, ô FPS dựng, lệnh `hub.density` dựng row) — máy người chơi không tốn gì.
    ///
    /// Chỉ lưu khi **chọn tay** (`hub.density`, <see cref="DebugHub.Density"/>). Chưa chọn thì mỗi lần mở app đoán lại
    /// bằng <see cref="AutoPick"/>: cắm chuột vào máy thật ở phiên sau là tự sang Gọn.
    internal static class HubDensity
    {
        internal const string KEY = "DebugHub.Density";

        /// Hệ số cỡ của Gọn so với Thoáng, áp **một chỗ**: CanvasScaler của hub (và của ô FPS) lấy canvas tham chiếu
        /// chia cho số này. Mọi hằng layout của panel, bong bóng, dòng kết quả đều tính theo đơn vị canvas
        /// nên nhỏ lại cùng tỉ lệ mà không phải sửa từng hằng — rải hệ số vào từng hằng là mỗi lần thêm UI lại quên một
        /// chỗ. Đánh đổi: chữ nhỏ cùng tỉ lệ với dòng (bản mẫu HTML co chữ ít hơn dòng); trên cửa sổ giả lập ~540×960
        /// chữ vẫn ~14–16 px, đọc tốt bằng chuột.
        ///
        /// 0,6: cửa sổ ~540×960 thấy ~1,8 lần số dòng (header cũng nhỏ lại), cộng lưới 2 cột thì trang lệnh thấy hơn
        /// gấp đôi số lệnh.
        internal const float COMPACT_SCALE = 0.6f;

        /// Vùng bắt thật tối thiểu của thanh cuộn, pixel màn hình. Ngón tay cần 44; chuột trỏ chính xác, chỉ cần không
        /// mảnh tới mức phải nhắm.
        private const float COMFY_HIT_PIXELS = 44f;
        private const float COMPACT_HIT_PIXELS = 24f;

        /// Dấu hiệu máy ảo trong <see cref="SystemInfo.deviceModel"/> (máy ảo của Android Studio, Genymotion, vài bản
        /// BlueStacks/LDPlayer/MuMu giữ tên thật). Giả lập thường đổi chuột thành chạm nên không thấy chuột — phải đoán
        /// bằng tên máy.
        private static readonly string[] EmulatorModels =
        {
            "sdk_gphone", "Android SDK built for", "google_sdk", "Emulator", "Genymotion", "vbox86", "BlueStacks",
            "LDPlayer", "MuMu",
        };

        /// Dấu hiệu máy ảo trong <see cref="SystemInfo.graphicsDeviceName"/>: giả lập vẽ bằng GPU của PC (GeForce, Radeon,
        /// Intel) hoặc bằng phần mềm (SwiftShader, llvmpipe). Điện thoại thật là Adreno/Mali/PowerVR/Xclipse… Không dùng
        /// chữ "NVIDIA" trơn: máy Tegra (Shield) là máy thật.
        private static readonly string[] EmulatorGpus =
        {
            "GeForce", "Radeon", "Intel", "SwiftShader", "llvmpipe", "Emulator", "Translator",
        };

        /// Bản trong RAM của kho này, giữ ở HubState (thay cả bộ là đọc lại HubStore).
        internal sealed class State
        {
            internal bool loaded;
            internal DebugHubDensity current;
        }

        private static State S => HubState.Current.Saved.density;

        /// Bắn khi mật độ đổi (không bắn khi gán lại đúng giá trị đang dùng).
        internal static event Action<DebugHubDensity> Changed;

        internal static DebugHubDensity Current
        {
            get
            {
                if (!S.loaded) Load();
                return S.current;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            hover = null;
            Changed = null;
        }

        /// Chọn tay: lưu ngay (như các cờ khác của hub — vuốt tắt app trên Android không có OnApplicationQuit).
        internal static void Set(DebugHubDensity value)
        {
            // Đọc trước khi ghi: đọc sau thì Load thấy chính giá trị vừa ghi và không bao giờ bắn Changed.
            var was = Current;
            HubStore.SetString(KEY, value.ToString());
            HubPrefs.Save();
            S.current = value;
            if (was != value) Changed?.Invoke(value);
        }

        /// Quên giá trị đã đọc: lần hỏi kế tiếp đọc lại PlayerPrefs / đoán lại. Cho test.
        internal static void Unload() => S.loaded = false;

        private static void Load()
        {
            S.loaded = true;
            S.current = Resolve(HubStore.GetString(KEY, string.Empty),
                () => AutoPick(Application.isMobilePlatform, MousePresent(), SystemInfo.deviceModel,
                    SystemInfo.graphicsDeviceName));
        }

        /// Bản đã lưu thắng; chưa lưu hoặc hỏng (bản sau đổi tên giá trị) thì đoán.
        internal static DebugHubDensity Resolve(string saved, Func<DebugHubDensity> autoPick)
        {
            return !string.IsNullOrEmpty(saved) && Enum.TryParse(saved, false, out DebugHubDensity value) &&
                   Enum.IsDefined(typeof(DebugHubDensity), value)
                ? value
                : autoPick();
        }

        /// Editor, PC, Mac → Gọn. Android/iOS → Gọn khi có chuột hoặc mang dấu hiệu máy ảo, còn lại Thoáng. Chỉ là mặc
        /// định: đoán sai thì tester đổi bằng `hub.density`.
        internal static DebugHubDensity AutoPick(bool mobile, bool mousePresent, string deviceModel, string graphicsDevice)
        {
            if (!mobile || mousePresent || LooksLikeEmulator(deviceModel, graphicsDevice)) return DebugHubDensity.Compact;
            return DebugHubDensity.Comfy;
        }

        internal static bool LooksLikeEmulator(string deviceModel, string graphicsDevice)
        {
            return ContainsAny(deviceModel, EmulatorModels) || ContainsAny(graphicsDevice, EmulatorGpus);
        }

        private static bool ContainsAny(string text, string[] markers)
        {
            if (string.IsNullOrEmpty(text)) return false;
            foreach (var marker in markers)
            {
                if (text.IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        /// Cùng luật chọn backend với các trigger: chỉ Input System thì hỏi Mouse.current, còn lại hỏi Input cũ (có cả
        /// hai backend thì Input cũ vẫn chạy). Input.mousePresent dò chuột thật trên Android/Windows.
        private static bool MousePresent()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            return UnityEngine.InputSystem.Mouse.current != null;
#else
            return Input.mousePresent;
#endif
        }

        private static bool? hover;

        /// Có con trỏ rê được (chuột thật): `…` chỉ hiện khi rê và tooltip dựa vào nó. Giả lập Android dùng Gọn nhưng đổi chuột
        /// thành chạm — không rê được, nên `…` luôn hiện. Đọc một lần (máy chưa mở hub không hỏi). Test gán thẳng.
        internal static bool HoverAvailable
        {
            get => hover ??= !Application.isMobilePlatform ||
                             (MousePresent() && !LooksLikeEmulator(SystemInfo.deviceModel, SystemInfo.graphicsDeviceName));
            set => hover = value;
        }

        /// Hệ số cỡ: canvas tham chiếu của hub chia cho số này.
        internal static float ScaleOf(DebugHubDensity density) => density == DebugHubDensity.Compact ? COMPACT_SCALE : 1f;

        internal static float HitPixelsOf(DebugHubDensity density) =>
            density == DebugHubDensity.Compact ? COMPACT_HIT_PIXELS : COMFY_HIT_PIXELS;
    }
}
