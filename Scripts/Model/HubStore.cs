using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Mọi trạng thái của hub (mở khoá, ghim, Gần đây, cài đặt…) trong **một** key PlayerPrefs, <see cref="STATE_KEY"/>, dạng JSON:
    /// PlayerPrefs của game chỉ có một dòng của hub thay vì ~20 key `DebugHub.*`.
    ///
    /// API như PlayerPrefs (cùng tên key, cùng luật kiểu: đọc sai kiểu ra giá trị mặc định) để chỗ gọi chỉ đổi tên lớp. Ghi là
    /// cập nhật bản trong RAM rồi ghi lại JSON vào PlayerPrefs ngay (chưa ép xuống đĩa — <see cref="HubPrefs.Save"/> như trước).
    ///
    /// Lần đọc đầu chuyển các key riêng của bản ≤ 4.0 vào đây rồi xoá chúng. `PlayerPrefs.DeleteAll()` của game vẫn xoá cả key
    /// này (cùng PlayerPrefs).
    internal static class HubStore
    {
        internal const string STATE_KEY = "DebugHub.State";

        [Serializable]
        private sealed class State
        {
            public List<Item> items = new();
        }

        /// k = key, t = kiểu (s chuỗi, i số nguyên, f số thực), v = giá trị dạng chữ (số theo InvariantCulture).
        [Serializable]
        private sealed class Item
        {
            public string k;
            public string t;
            public string v;
        }

        private const string STRING = "s";
        private const string INT = "i";
        private const string FLOAT = "f";

        /// Key riêng của bản ≤ 4.0 và kiểu PlayerPrefs của nó (đọc sai kiểu trên Android không chắc ra mặc định, nên không dò).
        /// Cờ mở khoá cũ `DebugHub.AuthenticationState` không chuyển: HubAccess xoá thẳng, nó không còn được tin.
        ///
        /// Gồm cả mọi key mà bản 4.0.0 UI Toolkit ghi (đọc từ code của nó: EntryVisible, BubbleEdge, BubbleAlong, Watches,
        /// CommandCategoryFavorites, LastCommand, RepeatButton) — máy đang chạy bản đó lên 5.0.0 không mất cài đặt. Thêm key
        /// mới vào hub thì không cần ở đây: code mới ghi thẳng vào state.
        private static readonly (string Key, string Type)[] Legacy =
        {
            ("DebugHub.EntryVisible", INT), ("DebugHub.Unlock", STRING),
            ("DebugHub.PinDock", INT), ("DebugHub.PinDockCollapsed", INT), ("DebugHub.FpsOverlay", INT),
            ("DebugHub.BubbleEdge", INT), ("DebugHub.BubbleAlong", FLOAT),
            ("DebugHub.CommandCategoryFavorites", STRING), ("DebugHub.Watches", STRING), ("DebugHub.CollapsedSections", STRING),
            ("DebugHub.LastArgs", STRING), ("DebugHub.Pins", STRING), ("DebugHub.PinSet", STRING), ("DebugHub.Recents", STRING),
            ("DebugHub.LastCommand", STRING), ("DebugHub.RepeatButton", INT),
            ("DebugHub.Sheet", STRING), ("DebugHub.SheetFlipPortrait", INT), ("DebugHub.SheetFlipLandscape", INT),
            ("DebugHub.Scale", FLOAT), ("DebugHub.Density", STRING), ("DebugHub.OpenGroup", STRING), ("DebugHub.ResultLine", STRING),
        };

        private static Dictionary<string, Item> items;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            items = null;
            Reading = null;
        }

        /// Bỏ bản trong RAM: lần hỏi sau đọc lại từ PlayerPrefs. Cho test và code ghi thẳng key <see cref="STATE_KEY"/>.
        internal static void Reload() => items = null;

        /// Test của máy chưa mở khoá (F27) nghe mọi lần đọc: không đọc gì ngoài cờ mở khoá. null ngoài test — một phép so null mỗi lần đọc.
        internal static Action<string> Reading;

        internal static bool HasKey(string key)
        {
            Reading?.Invoke(key);
            return Items.ContainsKey(key);
        }

        internal static void DeleteKey(string key)
        {
            if (Items.Remove(key)) Write();
        }

        internal static string GetString(string key, string defaultValue = "") =>
            Find(key, out var item) && item.t == STRING ? item.v : defaultValue;

        internal static int GetInt(string key, int defaultValue = 0) =>
            Find(key, out var item) && item.t == INT &&
            int.TryParse(item.v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? value
                : defaultValue;

        internal static float GetFloat(string key, float defaultValue = 0f) =>
            Find(key, out var item) && item.t == FLOAT &&
            float.TryParse(item.v, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                ? value
                : defaultValue;

        private static bool Find(string key, out Item item)
        {
            Reading?.Invoke(key);
            return Items.TryGetValue(key, out item);
        }

        internal static void SetString(string key, string value) => Set(key, STRING, value ?? string.Empty);
        internal static void SetInt(string key, int value) => Set(key, INT, value.ToString(CultureInfo.InvariantCulture));
        internal static void SetFloat(string key, float value) => Set(key, FLOAT, value.ToString("R", CultureInfo.InvariantCulture));

        private static void Set(string key, string type, string value)
        {
            if (Items.TryGetValue(key, out var item) && item.t == type && item.v == value) return;
            Items[key] = new Item { k = key, t = type, v = value };
            Write();
        }

        private static Dictionary<string, Item> Items => items ??= Load();

        private static Dictionary<string, Item> Load()
        {
            var loaded = new Dictionary<string, Item>();
            var json = PlayerPrefs.GetString(STATE_KEY, string.Empty);
            if (json.Length > 0)
            {
                try
                {
                    var state = JsonUtility.FromJson<State>(json);
                    if (state?.items != null)
                    {
                        foreach (var item in state.items)
                        {
                            if (!string.IsNullOrEmpty(item?.k)) loaded[item.k] = item;
                        }
                    }
                }
                catch (Exception exception)
                {
                    // Hỏng thì bắt đầu lại từ trống (mất ghim / cài đặt, phải mở khoá lại), không làm sập game.
                    UnityEngine.Debug.LogWarning($"[DebugHub] {STATE_KEY} hỏng, bỏ qua: {exception.Message}");
                }
            }
            if (MigrateLegacy(loaded))
            {
                items = loaded;
                Write();
                HubPrefs.Save();
            }
            return loaded;
        }

        /// Key riêng của bản cũ → bản ghi trong state (không đè giá trị state đã có), rồi xoá key cũ. true khi có chuyển gì.
        private static bool MigrateLegacy(Dictionary<string, Item> into)
        {
            var moved = false;
            foreach (var (key, type) in Legacy)
            {
                if (!PlayerPrefs.HasKey(key)) continue;
                if (!into.ContainsKey(key))
                {
                    var value = type switch
                    {
                        INT => PlayerPrefs.GetInt(key).ToString(CultureInfo.InvariantCulture),
                        FLOAT => PlayerPrefs.GetFloat(key).ToString("R", CultureInfo.InvariantCulture),
                        _ => PlayerPrefs.GetString(key, string.Empty),
                    };
                    into[key] = new Item { k = key, t = type, v = value };
                }
                PlayerPrefs.DeleteKey(key);
                moved = true;
            }
            return moved;
        }

        private static void Write()
        {
            var state = new State();
            foreach (var item in Items.Values) state.items.Add(item);
            PlayerPrefs.SetString(STATE_KEY, JsonUtility.ToJson(state));
        }
    }
}
