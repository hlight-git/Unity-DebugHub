using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Mục **Gần đây** của trang Lệnh: 6 dòng lệnh khác nhau chạy gần nhất, mới nhất trước, nhớ qua phiên (PlayerPrefs
    /// `DebugHub.Recents`). Thay nút repeat (chỉ nhớ một lệnh, chiếm một chỗ nổi riêng).
    ///
    /// Mỗi mục giữ **path và đối số tách riêng**, không giữ một dòng `path args`: tra lại lệnh theo đúng path đã chạy,
    /// không phụ thuộc vào việc tách lại một dòng lệnh (path của game có thể mang ký tự lạ — iKit.Cheat đổi dấu cách
    /// thành no-break space). Đối số vẫn là chuỗi đã mã hoá, tách lại bằng SplitArguments như ô nhập và Execute.
    ///
    /// Luật ghi nằm ở DebugRegistry.RunEntry (một đường chạy cho panel và Execute); ở đây chỉ còn khử trùng và giới hạn.
    /// Chưa ai đọc thì không đụng PlayerPrefs: máy chưa mở hub không tốn gì ngoài lần ghi khi có lệnh chạy.
    internal static class Recents
    {
        internal const string KEY = "DebugHub.Recents";

        /// Khoá của nút repeat cũ. Đọc một lần làm mục đầu rồi xoá.
        internal const string LEGACY_KEY = "DebugHub.LastCommand";

        /// Cờ bật nút repeat cũ: không còn nút, xoá cùng lúc chuyển khoá.
        internal const string LEGACY_BUTTON_KEY = "DebugHub.RepeatButton";

        internal const int MAX = 6;

        internal readonly struct Item
        {
            /// Path nguyên văn lúc chạy (entry.Path).
            public readonly string Path;

            /// Đối số đã mã hoá (DebugValues.TryToArgument), nối bằng dấu cách; rỗng = không đối số.
            public readonly string Arguments;

            /// Mục của một ValueNode: mỗi path chỉ một mục, gán lần sau thay mục cũ.
            public readonly bool IsValue;

            public Item(string path, string arguments, bool isValue)
            {
                Path = path;
                Arguments = arguments ?? string.Empty;
                IsValue = isValue;
            }

            /// Đối số tách lại đúng như ô nhập và Execute (quote, ngoặc). Tách mỗi lần gọi: mảng trả ra là của người gọi.
            public string[] Values()
            {
                var split = new List<string>();
                if (Arguments.Length > 0) DebugValues.SplitArguments(Arguments, split);
                return split.ToArray();
            }

            /// Dòng lệnh để hiện (vạch log, trang xác nhận). Không dùng để tra lại: xem ghi chú đầu lớp.
            public string Line => Arguments.Length == 0 ? Path : $"{Path} {Arguments}";
        }

        [Serializable]
        private sealed class Saved
        {
            public List<SavedItem> items = new();
        }

        [Serializable]
        private sealed class SavedItem
        {
            public string path;
            public string args;
            public bool value;
        }

        /// Bản trong RAM của kho này, giữ ở HubState (thay cả bộ là đọc lại HubStore).
        internal sealed class State
        {
            internal readonly List<Item> items = new();
            internal bool loaded;
        }

        private static State S => HubState.Current.Saved.recents;

        /// Mọi mục đã lưu, kể cả mục mà lệnh của nó đang không đăng ký (ẩn, không xoá: vào lại scene là có lại).
        internal static IReadOnlyList<Item> All
        {
            get
            {
                Load();
                return S.items;
            }
        }

        /// Mục chạy được ngay lúc này, kèm entry đang đăng ký. Mục không tra được thì bỏ qua — chỉ ẩn.
        internal static List<(Item Item, DebugRegistry.Entry Entry)> Available()
        {
            var available = new List<(Item, DebugRegistry.Entry)>();
            foreach (var item in All)
            {
                if (DebugRegistry.Find(item.Path, item.Values().Length, out var entry)) available.Add((item, entry));
            }
            return available;
        }

        /// Ghi một lần chạy. <paramref name="arguments"/> đã mã hoá. Mục y hệt đã có (action: cùng path và đối số; value:
        /// cùng path) thì dời lên đầu thay vì thêm bản thứ hai. Lệnh y hệt mục đầu (Execute trong vòng lặp của game)
        /// thì không ghi đĩa lại.
        internal static void Record(string path, string arguments, bool isValue)
        {
            Load();
            var item = new Item(path, arguments, isValue);
            if (S.items.Count > 0 && Same(S.items[0], item) && S.items[0].Arguments == item.Arguments) return;

            S.items.RemoveAll(old => Same(old, item));
            S.items.Insert(0, item);
            if (S.items.Count > MAX) S.items.RemoveRange(MAX, S.items.Count - MAX);
            Save();
        }

        /// Quên bản đã đọc: lần hỏi kế tiếp đọc lại PlayerPrefs (và chuyển khoá cũ nếu còn). Cho test.
        internal static void Unload()
        {
            S.loaded = false;
            S.items.Clear();
        }

        /// Cùng chỗ trong danh sách: value theo path, action theo path + đối số. Path không phân biệt hoa thường như
        /// lúc tra lệnh.
        private static bool Same(Item a, Item b)
        {
            if (!string.Equals(a.Path, b.Path, StringComparison.OrdinalIgnoreCase)) return false;
            return (a.IsValue && b.IsValue) || a.Arguments == b.Arguments;
        }

        private static void Load()
        {
            if (S.loaded) return;
            S.loaded = true;
            S.items.Clear();

            var json = HubStore.GetString(KEY, string.Empty);
            if (json.Length > 0)
            {
                Saved saved = null;
                // Bản lưu hỏng (sửa tay, bản sau đổi định dạng) thì coi như chưa có gì, không làm vỡ trang Lệnh.
                try { saved = JsonUtility.FromJson<Saved>(json); }
                catch (ArgumentException) { }
                if (saved?.items != null)
                {
                    foreach (var item in saved.items)
                    {
                        if (string.IsNullOrEmpty(item?.path) || S.items.Count >= MAX) continue;
                        // Đối số cú pháp cũ của lệnh có sẵn (`time.scale ×2`) đổi sang cú pháp hiện tại; lần ghi kế tiếp lưu bản mới.
                        var upgraded = new Item(item.path, LegacyArguments.Upgrade(item.path, item.args), item.value);
                        if (!S.items.Exists(old => Same(old, upgraded))) S.items.Add(upgraded);
                    }
                }
            }

            Migrate();
        }

        /// Lần đầu chạy bản có Gần đây: lệnh cuối của nút repeat thành mục đầu, rồi xoá khoá cũ. Khoá cũ chỉ là một dòng
        /// `path args` nên tách bằng SplitArguments như nút repeat đã làm; không biết là value hay action — tra registry
        /// nếu lệnh đang đăng ký, không thì coi là action (chỉ ảnh hưởng luật khử trùng).
        private static void Migrate()
        {
            if (HubStore.HasKey(LEGACY_BUTTON_KEY))
            {
                HubStore.DeleteKey(LEGACY_BUTTON_KEY);
                HubPrefs.Save();
            }
            if (!HubStore.HasKey(LEGACY_KEY)) return;
            var line = HubStore.GetString(LEGACY_KEY, string.Empty);
            HubStore.DeleteKey(LEGACY_KEY);

            var split = new List<string>();
            if (line.Length > 0) DebugValues.SplitArguments(line, split);
            if (split.Count > 0)
            {
                var path = split[0];
                var arguments = line.Substring(line.IndexOf(path, StringComparison.Ordinal) + path.Length).Trim();
                var isValue = DebugRegistry.Find(path, split.Count - 1, out var entry) && entry.Node is ValueNode;
                var item = new Item(path, arguments, isValue);
                S.items.RemoveAll(old => Same(old, item));
                S.items.Insert(0, item);
                if (S.items.Count > MAX) S.items.RemoveRange(MAX, S.items.Count - MAX);
            }
            Save();
        }

        /// Lưu ngay như các cờ khác của hub: vuốt tắt app trên Android không có OnApplicationQuit.
        private static void Save()
        {
            var saved = new Saved();
            foreach (var item in S.items)
                saved.items.Add(new SavedItem { path = item.Path, args = item.Arguments, value = item.IsValue });
            HubStore.SetString(KEY, JsonUtility.ToJson(saved));
            HubPrefs.Save();
        }
    }
}
