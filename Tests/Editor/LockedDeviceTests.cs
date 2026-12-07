using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// F27 (plan 7.6, P4 uitk-mainline): máy chưa mở khoá (mọi người chơi) — Awake, Update mỗi frame và các đường mới của bản bus-go (dock
    /// ghim, Alt+N, ô FPS / ô log nổi, bàn phím, mật độ / cỡ) không dựng VisualElement nào ngoài gốc rỗng của UIDocument và không đọc
    /// HubStore ngoài cờ mở khoá — kể cả khi state còn "mồi" của một phiên mở khoá cũ (bong bóng hiện, ô FPS bật, ghim, dock thu gọn…).
    ///
    /// Awake chạy thật (gọi bằng reflection — EditMode không tự gọi); registry, state của hub và static của các lớp nó chạm được cất rồi
    /// trả lại.
    public class LockedDeviceTests
    {
        private const string PREFAB_PATH = "Packages/com.hlight.debug-hub/Prefabs/DebugHub.prefab";
        private const BindingFlags ANY = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly List<string> reads = new();
        private List<DebugRegistry.Entry> registry;
        private bool hadState;
        private string state;
        private object savedInstance;
        private readonly Dictionary<FieldInfo, object> sending = new();
        private GameObject instance;
        private DebugHub hub;

        [SetUp]
        public void SetUp()
        {
            hadState = PlayerPrefs.HasKey(HubStore.STATE_KEY);
            state = PlayerPrefs.GetString(HubStore.STATE_KEY, string.Empty);
            registry = DebugRegistry.StashEntries();
            savedInstance = typeof(DebugHub).GetField("instance", ANY).GetValue(null);
            foreach (var field in typeof(Sending).GetFields(ANY))
                if (field.IsStatic && !field.IsLiteral && !field.IsInitOnly) sending[field] = field.GetValue(null);

            // Mồi: trạng thái của một máy từng mở khoá ở bản trước (cờ mở khoá không còn hợp lệ — đổi version / máy khác).
            PlayerPrefs.DeleteKey(HubStore.STATE_KEY);
            HubStore.Reload();
            HubStore.SetInt(DebugHub.ENTRY_VISIBLE_KEY, 1);
            HubStore.SetInt("DebugHub.FpsOverlay", 1);
            HubStore.SetInt("DebugHub.LogOverlay", 1);
            HubStore.SetInt(PinDock.COLLAPSED_KEY, 1);
            HubStore.SetString(Pins.KEY, "time.scale");
            HubStore.SetString(HubDensity.KEY, "Compact");
            HubStore.SetString(HubAccess.UNLOCK_KEY, "chữ ký của máy khác");
            UnloadCaches();
            LogRecorder.Reset();

            instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH));
            hub = instance.GetComponent<DebugHub>();
            // Prefab của package không có password (Awake sẽ báo lỗi): đặt một cái như project thật.
            hub.SetPassword("mật khẩu");
            HubStore.Reading = key => reads.Add(key);
        }

        [TearDown]
        public void TearDown()
        {
            HubStore.Reading = null;
            Object.DestroyImmediate(instance);
            typeof(DebugHub).GetField("instance", ANY).SetValue(null, savedInstance);
            foreach (var pair in sending) pair.Key.SetValue(null, pair.Value);
            DebugRegistry.RestoreEntries(registry);
            if (hadState) PlayerPrefs.SetString(HubStore.STATE_KEY, state);
            else PlayerPrefs.DeleteKey(HubStore.STATE_KEY);
            HubStore.Reload();
            UnloadCaches();
            LogRecorder.Reset();
        }

        private static void UnloadCaches()
        {
            Pins.Unload();
            PinDock.Unload();
            HubDensity.Unload();
        }

        private void Call(string method) => typeof(DebugHub).GetMethod(method, ANY).Invoke(hub, null);

        private object Field(string name) => typeof(DebugHub).GetField(name, ANY).GetValue(hub);

        [Test]
        public void Locked_AwakeAndFrames_BuildNoHubElement_AndReadOnlyTheUnlockFlag()
        {
            Call("Awake");
            for (var frame = 0; frame < 5; frame++) Call("Update");
            // Mọi cửa của code game / phím vào hub khi chưa mở khoá: không cửa nào được mở.
            DebugHub.Visible = true;
            DebugHub.Visible = false;
            Assert.IsFalse(DebugHub.RunPin(0), "Alt+1: chưa mở khoá thì không chạy ghim");
            FpsOverlay.Tick(0.016f);
            LogOverlay.Tick();
            Call("Update");

            var ui = instance.GetComponent<UIDocument>();
            Assert.AreEqual(0, ui.rootVisualElement?.childCount ?? 0, "gốc UIDocument rỗng: không lớp nào của hub");
            var layers = (VisualElement[])typeof(HubDocument).GetField("layers", ANY).GetValue(instance.GetComponent<HubDocument>());
            Assert.IsNull(layers[0], "HubDocument chưa dựng cây element");
            Assert.IsFalse(instance.GetComponentInChildren<DebugHubEntry>(true).Activating, "bong bóng không hiện");
            Assert.IsNull(Field("keyboard"), "không có bàn phím");
            Assert.IsNull(Field("dock"), "không có dock ghim");
            Assert.IsFalse((bool)Field("densityWired"), "không đọc / nghe mật độ, cỡ chữ");
            Assert.IsFalse((bool)Field("pinsWired"), "không đọc bộ ghim");
            Assert.IsNull(FpsOverlay.Root, "không có ô FPS");
            Assert.IsNull(LogOverlay.Root, "không có ô log nổi");
            Assert.IsFalse(LogRecorder.Recording, "không ghi log");

            CollectionAssert.IsNotEmpty(reads, "đọc cờ mở khoá");
            foreach (var key in reads) Assert.AreEqual(HubAccess.UNLOCK_KEY, key, "chỉ đọc cờ mở khoá");
        }
    }
}
