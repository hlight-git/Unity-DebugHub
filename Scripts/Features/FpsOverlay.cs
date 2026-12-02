using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Ô FPS nhỏ ở góc trên trái (trong safe area), bật bằng `view.fps`. Đứng riêng khỏi panel: vẫn hiện khi panel đóng, bong bóng ẩn
    /// hay `hub.hide` — tester bật nó là để nhìn trong lúc chơi; muốn màn hình sạch thì tắt lệnh.
    ///
    /// Bản UI Toolkit: element trong lớp <see cref="HubLayer.Overlay"/> của HubDocument (dưới dock, bong bóng, panel — như canvas 32766
    /// của bản uGUI: panel mở thì che ô này), cùng PanelSettings nên cùng thước với hub (mật độ, sàn chữ, A−/A+). Mọi element
    /// `pickingMode = Ignore`: không bao giờ chặn chạm của game. Dựng lúc bật lần đầu, nên máy chưa từng bật (mọi người chơi) không có
    /// element nào. DebugHub.Update gọi <see cref="Tick"/> mỗi frame.
    ///
    /// GC: chữ đổi mỗi 0,5 s nhưng không cấp phát sau lượt đầu — số FPS / ms lấy từ bảng chuỗi dựng sẵn, màu đổi bằng class.
    internal sealed class FpsOverlay
    {
        private const string ENABLED_KEY = "DebugHub.FpsOverlay";

        /// Số trong bảng chuỗi dựng sẵn (0…999): FPS và ms nằm trong khoảng này gần như luôn luôn.
        private const int CACHED_NUMBERS = 1000;

        private static FpsOverlay instance;
        private static string[] numbers;

        private readonly FpsMeter meter = new();
        private readonly VisualElement safe;
        private readonly VisualElement box;
        private readonly Label fps;
        private readonly Label ms;
        private Rect appliedSafe;
        private TextStyle grade = TextStyle.Normal;

        /// Lưu qua phiên như mật độ, bong bóng: đo hiệu năng thường kéo dài nhiều lần mở app.
        internal static bool Enabled
        {
            get => HubStore.GetInt(ENABLED_KEY) == 1;
            set
            {
                HubStore.SetInt(ENABLED_KEY, value ? 1 : 0);
                HubPrefs.Save();
                Refresh();
            }
        }

        /// Ô đang hiện (test, bộ chụp).
        internal static bool Shown => instance != null && instance.safe.Shown();

        /// Element gốc của ô (vùng an toàn), null khi chưa dựng.
        internal static VisualElement Root => instance?.safe;

        /// Chữ đang hiện, ví dụ `60 fps 18 ms` (test).
        internal static string Text => instance == null ? null : $"{instance.fps.text} fps {instance.ms.text} ms";

        /// DebugHub gọi lúc khởi động khi máy đã mở khoá: lần trước bật thì hiện lại ngay. Không có hub (EditMode test) thì không dựng gì.
        internal static void Refresh()
        {
            if (!Application.isPlaying) return;
            if (Enabled && (instance == null || instance.safe.panel == null)) instance = Create(DebugHub.OverlayLayer());
            instance?.safe.Show(Enabled);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        /// Dựng ô trong <paramref name="layer"/>; null khi không có lớp (không có hub).
        internal static FpsOverlay Create(VisualElement layer)
        {
            return layer == null ? null : new FpsOverlay(layer);
        }

        private FpsOverlay(VisualElement layer)
        {
            safe = new VisualElement { name = "FpsOverlay", pickingMode = PickingMode.Ignore };
            safe.AddToClassList("hub-overlay-safe");
            box = new VisualElement { name = "Box", pickingMode = PickingMode.Ignore };
            box.AddToClassList("hub-fps");
            safe.Add(box);
            box.Add(fps = Part("hub-fps__value", "—"));
            box.Add(Part("hub-fps__unit", "fps"));
            box.Add(ms = Part("hub-fps__ms", "—"));
            box.Add(Part("hub-fps__unit", "ms"));
            layer.Add(safe);
            ApplySafeArea(HubScreen.SafeArea);
        }

        private static Label Part(string className, string text)
        {
            var label = Ui.NewLabel(className, text);
            label.pickingMode = PickingMode.Ignore;
            return label;
        }

        /// DebugHub.Update gọi mỗi frame với giờ thật của frame (time.scale = 0 hay tua nhanh không làm sai số khung hình).
        internal static void Tick(float unscaledDeltaTime)
        {
            if (instance == null || !instance.safe.Shown()) return;
            instance.Update(unscaledDeltaTime);
        }

        private void Update(float deltaTime)
        {
            // Đổi xoay màn hình / notch thì dời theo; so Rect mỗi frame rẻ hơn dựng lại layout.
            var area = HubScreen.SafeArea;
            if (area != appliedSafe) ApplySafeArea(area);
            if (!meter.Add(deltaTime)) return;
            Show(meter.Fps, meter.WorstMs, Grade(meter.Fps, TargetFps()));
        }

        /// Gán số và màu. Tách ra để test / bộ chụp đưa số tự chọn.
        internal void Show(int framesPerSecond, float worstMs, TextStyle style)
        {
            fps.text = NumberText(framesPerSecond);
            ms.text = NumberText(Mathf.RoundToInt(worstMs));
            if (style == grade) return;
            grade = style;
            fps.EnableInClassList("hub-fps__value--good", style == TextStyle.Good);
            fps.EnableInClassList("hub-fps__value--warn", style == TextStyle.Warn);
            fps.EnableInClassList("hub-fps__value--bad", style == TextStyle.Bad);
        }

        /// Chuỗi của số, từ bảng dựng sẵn (một lần mỗi phiên, lúc ô hiện lần đầu): gán Label.text cùng chuỗi không cấp phát gì.
        internal static string NumberText(int value)
        {
            if (value < 0 || value >= CACHED_NUMBERS) return value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            numbers ??= new string[CACHED_NUMBERS];
            return numbers[value] ??= value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// Vùng an toàn theo phần trăm màn (như ngăn kéo): không phụ thuộc hệ số cỡ.
        private void ApplySafeArea(Rect area)
        {
            appliedSafe = area;
            HubScreen.Inset(safe, area);
        }

        /// Editor bỏ qua vSyncCount: Game view mặc định không chờ vSync nên targetFrameRate quyết, vSyncCount của
        /// quality desktop làm ô tô vàng dù game chạy đúng FPS đã đặt.
        private static int TargetFps() => TargetFps(Application.targetFrameRate,
            Application.isEditor ? 0 : QualitySettings.vSyncCount,
            Application.isMobilePlatform, Screen.currentResolution.refreshRateRatio.value);

        /// FPS game nhắm tới, để tô màu. Unity: vSyncCount > 0 thắng targetFrameRate (trừ mobile, nơi vSync luôn bật và
        /// targetFrameRate quyết); targetFrameRate ≤ 0 thì mobile mặc định 30, máy khác chạy theo tần số màn hình.
        internal static int TargetFps(int targetFrameRate, int vSyncCount, bool mobile, double refreshRate)
        {
            var refresh = refreshRate > 0 ? Mathf.RoundToInt((float)refreshRate) : 60;
            if (!mobile && vSyncCount > 0) return Mathf.Max(1, refresh / vSyncCount);
            if (targetFrameRate > 0) return mobile ? Mathf.Min(targetFrameRate, refresh) : targetFrameRate;
            return mobile ? 30 : refresh;
        }

        /// Xanh khi đạt ≥ 90% FPS nhắm tới, vàng ≥ 60%, dưới nữa đỏ. So số nguyên: 60 * 0.6f ra 36.000002, 36 fps thành đỏ.
        internal static TextStyle Grade(int fps, int target)
        {
            if (fps * 10 >= target * 9) return TextStyle.Good;
            if (fps * 10 >= target * 6) return TextStyle.Warn;
            return TextStyle.Bad;
        }
    }

    /// Đếm khung hình theo cửa sổ <see cref="Window"/> giây: FPS trung bình và khung chậm nhất trong cửa sổ — trung bình
    /// che mất giật, khung chậm nhất mới cho thấy giật.
    internal sealed class FpsMeter
    {
        internal const float Window = 0.5f;

        private float elapsed;
        private int frames;
        private float worst;

        internal int Fps { get; private set; }
        internal float WorstMs { get; private set; }

        /// Thêm một khung; true khi vừa xong một cửa sổ (Fps, WorstMs vừa đổi).
        internal bool Add(float deltaTime)
        {
            elapsed += deltaTime;
            frames++;
            if (deltaTime > worst) worst = deltaTime;
            if (elapsed < Window) return false;

            Fps = Mathf.RoundToInt(frames / elapsed);
            WorstMs = worst * 1000f;
            elapsed = 0f;
            frames = 0;
            worst = 0f;
            return true;
        }
    }
}
