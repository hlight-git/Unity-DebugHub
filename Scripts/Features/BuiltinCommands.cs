using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Command có sẵn của hub (prefs, time, sdk, hub.*). Trước đây là ConsoleController — GUID của .meta
    /// giữ nguyên để prefab không mất reference.
    public class BuiltinCommands : MonoBehaviour
    {
        [SerializeField] private DebugHubEntry entry;

        /// DebugHub gọi sau khi chắc mình là bản duy nhất — xem DebugHub.Awake.
        internal void Initialize()
        {
            // Mọi lệnh không phải `hub.*` vào nhóm Hệ thống cuối trang chủ (System). Path giữ nguyên để dòng lệnh, ghim, Gần đây
            // cũ vẫn chạy; tên hiện là Label tiếng Việt.
            //
            // Tốc độ game: chọn nhanh ×0.5 ×1 ×2 ×5 ngay trên dòng (Node.Choice). Dòng lệnh vẫn nhận số bất kỳ: `time.scale 0.25`.
            Builtin(DebugRegistry.Register(this, "time.scale", Node.Choice("Tốc độ game", ScaleText, SetTimeScale,
                () => SCALE_OPTIONS, "Time.timeScale. Số khác: gõ time.scale 0.25")));

            // Tua nhanh: hai nút +1 phút / +10 phút trên tham số giây; tốc độ mặc định 10 (1 phút game ≈ 6 giây thật).
            Builtin(DebugHub.Add<float, float>(this, "time.skip", "Cho game chạy nhanh qua một khoảng (giây, tốc độ).",
                    FastForward, "giây", "tốc độ")
                .Defaults("60", "10").Preset(60, "+1 phút").Preset(600, "+10 phút")).Label = "Tua nhanh";

            Builtin(DebugHub.AddValue(this, "view.fps", "FPS trung bình và khung chậm nhất, góc trên trái.",
                () => FpsOverlay.Enabled, v => FpsOverlay.Enabled = v)).Label = "Ô FPS";

            // Đọc/ghi dữ liệu thì Stays() + Reports(): người ta còn tra tiếp, và kết quả chính là thứ muốn đọc — hiện ở dòng kết quả
            // dù để chế độ "Lỗi". Hiếm dùng: Nâng cao.
            Builtin(DebugHub.Add<string>(this, "prefs.get", "Log giá trị của một key.", GetPlayerPrefsValue)
                .Stays().Reports().Advanced()).Label = "Đọc PlayerPrefs";
            Builtin(DebugHub.Add<string, string>(this, "prefs.set.str", "Ghi một key dạng chuỗi.", SetPlayerPrefsValue)
                .Stays().Reports().Advanced()).Label = "Ghi PlayerPrefs (chuỗi)";
            Builtin(DebugHub.Add<string, int>(this, "prefs.set.int", "Ghi một key dạng số nguyên.", SetPlayerPrefsValue)
                .Stays().Reports().Advanced()).Label = "Ghi PlayerPrefs (số nguyên)";
            Builtin(DebugHub.Add<string, float>(this, "prefs.set.float", "Ghi một key dạng số thực.", SetPlayerPrefsValue)
                .Stays().Reports().Advanced()).Label = "Ghi PlayerPrefs (số thực)";

            // Debugger của SDK là UI riêng: hub còn hiện thì che mất, phải bấm được vào nó. Tra bằng tên nên
            // package không tham chiếu SDK nào — project không cài SDK đó thì không có row. FlattenHierarchy vì
            // MaxSdk khai method static ở lớp cha theo platform (MaxSdkUnityEditor/Android/iOS).
            const BindingFlags STATIC = BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy;
            var maxDebugger = Type.GetType("MaxSdk, MaxSdk.Scripts")
                ?.GetMethod("ShowMediationDebugger", STATIC, null, Type.EmptyTypes, null);
            if (maxDebugger != null)
                Builtin(DebugHub.Add(this, "sdk.max", "Mở mediation debugger của MAX.", () => maxDebugger.Invoke(null, null))
                    .HidesHub().Advanced()).Label = "MAX debugger";

            var adInspector = Array.Find(
                Type.GetType("GoogleMobileAds.Api.MobileAds, GoogleMobileAds")?.GetMethods(STATIC) ?? Array.Empty<MethodInfo>(),
                method => method.Name == "OpenAdInspector" && method.GetParameters().Length == 1);
            if (adInspector != null)
                Builtin(DebugHub.Add(this, "sdk.admob", "Mở ad inspector của AdMob.",
                    () => adInspector.Invoke(null, new object[] { AdInspectorClosed })).HidesHub().Advanced()).Label = "AdMob inspector";

            if (ProximaFeature.Supported)
            {
                var proxima = new ProximaFeature();
                Builtin(DebugHub.AddValue(this, "console.proxima", $"Proxima Inspector. PIN kết nối: {proxima.Pin}",
                    () => proxima.Enabled, v => proxima.Enabled = v).Advanced()).Label = "Proxima";
            }

            // Cài đặt của hub: OffPage — không chiếm đầu trang Lệnh, chỗ của chúng là `⋯` (HubMenu); bảng lệnh, ghim,
            // Execute vẫn thấy. Mô tả ngắn vì `⋯` hiện mô tả dưới tên. Mọi cài đặt đều nhớ qua phiên.
            //
            // Enum có setter → row chọn giá trị. Getter chỉ chạy khi row được dựng: máy chưa mở hub không đọc PlayerPrefs/SystemInfo.
            DebugHub.AddValue(this, "hub.density", "Gọn: nhỏ, 2 cột, cho chuột. Thoáng: cho ngón tay.",
                () => DebugHub.Density, v => DebugHub.Density = v).OffPage();
            // Phần trăm nguyên cho dễ đọc và gõ; HubScale giữ hệ số. Hub tự giữ chữ đọc được, số này để chỉnh thêm.
            DebugHub.AddValue(this, "hub.scale", "Cỡ chữ của hub, %.",
                    () => Mathf.RoundToInt(HubScale.User * 100f), v => HubScale.User = v / 100f)
                .Range(HubScale.MIN_USER * 100f, HubScale.MAX_USER * 100f).Step(HubScale.USER_STEP * 100f).OffPage();
            DebugHub.AddValue(this, "hub.pins", "Dock ghim cạnh bong bóng.",
                () => PinDock.Enabled, v => PinDock.Enabled = v).OffPage();
            DebugHub.AddValue(this, "hub.half", "Bật: nửa màn, vẫn chơi được. Tắt: toàn màn.",
                () => DebugHub.Sheet == DebugHubSheet.Half,
                v => DebugHub.Sheet = v ? DebugHubSheet.Half : DebugHubSheet.Full).OffPage();
            DebugHub.AddValue(this, "hub.flip", "Màn dọc: neo trên thay vì dưới. Màn ngang: trái thay vì phải.",
                () => DebugHub.SheetFlipped, v => DebugHub.SheetFlipped = v).OffPage();
            // Chọn một chuỗi (Node.Choice) chứ không enum: tên lựa chọn là tiếng Việt có dấu cách.
            DebugRegistry.Register(this, "hub.results", Node.Choice("results", () => ResultLine.Mode, v => ResultLine.Mode = v,
                () => ResultLine.Options, "Dòng kết quả: chỉ lỗi, hay mọi lệnh có in gì.").OffPage());
            DebugHub.Add(this, "hub.hide", "Gọi lại bằng lắc hoặc gõ 4 góc.", () => { }).HidesHub().OffPage();

            // Root page cũ có toggle "Show entry button" — không qua Visible vì đó có side effect
            // đóng panel, chỉ set thẳng entry.
            DebugHub.AddValue(this, "hub.entry", "Bong bóng mở hub.", () => entry.Activating, value =>
            {
                entry.Activating = value;
                DebugHub.RememberEntry(value);
            }).OffPage();
        }

        #region Commands

        /// Đánh dấu lệnh của nhóm Hệ thống (xem DebugNode.system).
        private static T Builtin<T>(T node) where T : DebugNode
        {
            node.system = true;
            return node;
        }

        /// Lựa chọn của Tốc độ game. Chữ `×` để đọc ra ngay là hệ số; setter nhận cả số trơn (`2`, `0.25`).
        internal static readonly string[] SCALE_OPTIONS = { "×0.5", "×1", "×2", "×5" };

        internal static string ScaleText() => "×" + Time.timeScale.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        /// `×2`, `x2`, `2` → 2. Không đọc được hoặc âm: báo lỗi ở dòng kết quả, không đổi gì.
        internal static void SetTimeScale(string text)
        {
            var trimmed = (text ?? string.Empty).Trim().TrimStart('×', 'x', 'X').Trim();
            if (!float.TryParse(trimmed, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
                    out var speed) || speed < 0f || float.IsNaN(speed) || float.IsInfinity(speed))
                throw new ArgumentException($"\"{text}\" không phải tốc độ (số ≥ 0, vd. ×2 hoặc 0.25).");
            SetTimeScale(speed);
        }

        void GetPlayerPrefsValue(string key)
        {
            if (PlayerPrefs.HasKey(key))
            {
                UnityEngine.Debug.Log($"- As int: {PlayerPrefs.GetInt(key)}\n" +
                            $"- As float: {PlayerPrefs.GetFloat(key)}\n" +
                            $"- As string: {PlayerPrefs.GetString(key)}");
            }
            else
            {
                UnityEngine.Debug.LogError($"Không có key \"{key}\".");
            }
        }

        void SetPlayerPrefsValue(string key, string value)
        {
            PlayerPrefs.SetString(key, value);
            UnityEngine.Debug.Log($"PlayerPrefs string \"{key}\": {value}");
        }

        void SetPlayerPrefsValue(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            UnityEngine.Debug.Log($"PlayerPrefs int \"{key}\": {value}");
        }

        void SetPlayerPrefsValue(string key, float value)
        {
            PlayerPrefs.SetFloat(key, value);
            UnityEngine.Debug.Log($"PlayerPrefs float \"{key}\": {value}");
        }

        private static void SetTimeScale(float speed)
        {
            Time.timeScale = speed;
            UnityEngine.Debug.Log("Time scale: " + Time.timeScale);
        }

        private Coroutine timeSkip;
        private float timeScaleBeforeSkip;

        /// Tua sec giây game ở time scale speed, xong trả về time scale lúc trước. Chờ bằng giờ thật: game
        /// pause giữa chừng thì giờ game đứng im và time scale kẹt ở speed mãi.
        void FastForward(float sec, float speed)
        {
            if (timeSkip != null) StopCoroutine(timeSkip);
            else timeScaleBeforeSkip = Time.timeScale;

            Time.timeScale = speed;
            timeSkip = StartCoroutine(RestoreTimeScale(sec / Mathf.Max(Time.timeScale, 0.01f), sec));
        }

        private IEnumerator RestoreTimeScale(float realSeconds, float skipped)
        {
            yield return new WaitForSecondsRealtime(realSeconds);
            Time.timeScale = timeScaleBeforeSkip;
            timeSkip = null;
            UnityEngine.Debug.Log($"Đã tua {skipped}s.");
        }

        /// SDK đòi Action&lt;AdInspectorError&gt;; Action&lt;object&gt; vào được nhờ Action contravariant, nên khỏi
        /// tham chiếu kiểu lỗi của SDK.
        private static readonly Action<object> AdInspectorClosed = error =>
        {
            if (error == null) return;
            var message = error.GetType().GetMethod("GetMessage", Type.EmptyTypes)?.Invoke(error, null) ?? error;
            UnityEngine.Debug.LogError($"Ad Inspector: {message}");
        };

        #endregion
    }
}