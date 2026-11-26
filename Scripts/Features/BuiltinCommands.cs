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
            // Đọc/ghi dữ liệu thì Stays() + Reports(): người ta còn tra tiếp, và kết quả chính là thứ muốn đọc — hiện ở dòng kết quả
            // dù để chế độ "Lỗi".
            DebugHub.Add<string>(this, "prefs.get", "Log giá trị đang lưu trong PlayerPrefs.", GetPlayerPrefsValue)
                .Stays().Reports();
            DebugHub.Add<string, string>(this, "prefs.set.str", "Ghi PlayerPrefs dạng string.", SetPlayerPrefsValue)
                .Stays().Reports();
            DebugHub.Add<string, int>(this, "prefs.set.int", "Ghi PlayerPrefs dạng int.", SetPlayerPrefsValue)
                .Stays().Reports();
            DebugHub.Add<string, float>(this, "prefs.set.float", "Ghi PlayerPrefs dạng float.", SetPlayerPrefsValue)
                .Stays().Reports();

            DebugHub.AddValue(this, "time.scale", "Time scale hiện tại.", () => Time.timeScale, SetTimeScale);

            // Các overload cũ chỉ tồn tại để đặt sẵn một tham số (speed = 100, assembly =
            // Assembly-CSharp). Page nhập liệu prefill được nên gộp về một command, đỡ hai row trùng tên.
            DebugHub.Add<float, float>(this, "time.skip", "Tua nhanh sec giây với time scale speed.", FastForward)
                .Defaults("1", "100");

            // Debugger của SDK là UI riêng: hub còn hiện thì che mất, phải bấm được vào nó. Tra bằng tên nên
            // package không tham chiếu SDK nào — project không cài SDK đó thì không có row. FlattenHierarchy vì
            // MaxSdk khai method static ở lớp cha theo platform (MaxSdkUnityEditor/Android/iOS).
            const BindingFlags STATIC = BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy;
            var maxDebugger = Type.GetType("MaxSdk, MaxSdk.Scripts")
                ?.GetMethod("ShowMediationDebugger", STATIC, null, Type.EmptyTypes, null);
            if (maxDebugger != null)
                DebugHub.Add(this, "sdk.max", "Mở mediation debugger của MAX.", () => maxDebugger.Invoke(null, null))
                    .HidesHub();

            var adInspector = Array.Find(
                Type.GetType("GoogleMobileAds.Api.MobileAds, GoogleMobileAds")?.GetMethods(STATIC) ?? Array.Empty<MethodInfo>(),
                method => method.Name == "OpenAdInspector" && method.GetParameters().Length == 1);
            if (adInspector != null)
                DebugHub.Add(this, "sdk.admob", "Mở ad inspector của AdMob.",
                    () => adInspector.Invoke(null, new object[] { AdInspectorClosed })).HidesHub();

            if (ProximaFeature.Supported)
            {
                var proxima = new ProximaFeature();
                DebugHub.AddValue(this, "console.proxima", $"Bật Proxima Inspector. PIN kết nối: {proxima.Pin}",
                    () => proxima.Enabled, v => proxima.Enabled = v);
            }

            DebugHub.AddValue(this, "view.fps", "Ô FPS ở góc trên trái: FPS trung bình và khung chậm nhất (ms) mỗi 0,5 s. Nhớ qua phiên.",
                () => FpsOverlay.Enabled, v => FpsOverlay.Enabled = v);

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
            DebugRegistry.Register(this, "hub.results", Node.Choice("hub.results", () => ResultLine.Mode, v => ResultLine.Mode = v,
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

        void SetTimeScale(float speed)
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