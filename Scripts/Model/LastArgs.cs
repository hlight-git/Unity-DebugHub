using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Lệnh nhận đối số nào được nhập ngay trên row (ô nhập + ▶ thay cho trang nhập tham số).
    internal static class InlineArgs
    {
        /// 1–2 ô nhập kiểu đơn giản (số, chuỗi, bool, enum không Flags), không awaitable: awaitable cần switch `Chờ kết quả`
        /// của trang nhập. Thêm được một tham số cuối là enum ít lựa chọn (<see cref="HasChoiceTail"/>): nó thành hàng nút chọn dưới
        /// nhãn, không phải ô gõ. Nhiều tham số hơn, hoặc tham số là object Unity / vector / list, vẫn mở trang nhập.
        internal static bool Eligible(ActionNode node)
        {
            var fields = FieldCount(node);
            if (node.Awaitable || fields < 1 || fields > 2) return false;
            for (var i = 0; i < fields; i++)
            {
                if (!Simple(node.Parameters[i].Type)) return false;
            }
            return true;
        }

        /// Tham số cuối (sau ít nhất một ô nhập) là enum không Flags có ≤ DebugHubPanel.MAX_SEGMENTS giá trị tên ngắn: chọn bằng nút,
        /// như `prefs.set key value String|Int|Float`.
        internal static bool HasChoiceTail(ActionNode node)
        {
            var parameters = node.Parameters;
            if (parameters.Length < 2) return false;
            var type = parameters[parameters.Length - 1].Type;
            return type.IsEnum && !Attribute.IsDefined(type, typeof(FlagsAttribute)) && DebugHubPanel.CanSegment(Enum.GetNames(type));
        }

        /// Số ô nhập trên row: mọi tham số, trừ tham số cuối chọn bằng nút.
        internal static int FieldCount(ActionNode node) => node.Parameters.Length - (HasChoiceTail(node) ? 1 : 0);

        private static bool Simple(Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            return type == typeof(string) || type == typeof(bool) || NumberStep.IsSteppable(type) ||
                   (type.IsEnum && !Attribute.IsDefined(type, typeof(FlagsAttribute)));
        }
    }

    /// Đối số lần chạy gần nhất của từng lệnh nhập ngay trên row, nhớ qua phiên (PlayerPrefs `DebugHub.LastArgs`), mỗi
    /// path + số tham số một mục (chính là <see cref="DebugNode.Key"/>). Lần đầu chưa dùng thì lấy giá trị `.Defaults()`.
    ///
    /// Chỉ ghi khi người dùng chạy từ panel (row, trang nhập tham số). Chưa ai đọc thì không đụng PlayerPrefs.
    internal static class LastArgs
    {
        internal const string KEY = "DebugHub.LastArgs";

        [Serializable]
        private sealed class Saved
        {
            public List<SavedItem> items = new();
        }

        [Serializable]
        private sealed class SavedItem
        {
            public string key;
            public string[] args;
        }

        /// Bản trong RAM của kho này, giữ ở HubState (thay cả bộ là đọc lại HubStore).
        internal sealed class State
        {
            internal readonly Dictionary<string, string[]> map = new();
            internal readonly HashSet<string> restored = new();
            internal bool loaded;
        }

        private static State S => HubState.Current.Saved.lastArgs;

        /// Quên bản đã đọc: lần hỏi kế tiếp đọc lại PlayerPrefs. Cho test.
        internal static void Unload()
        {
            S.loaded = false;
            S.map.Clear();
            S.restored.Clear();
        }

        /// Đưa đối số đã lưu vào DebugRegistry.ArgsFor — một lần mỗi phiên cho mỗi lệnh. Sau đó trang nhập và row cùng đọc một
        /// chỗ: gõ ở trang nhập (chưa lưu đĩa) không bị lần dựng row sau ghi đè bằng bản cũ.
        internal static void Restore(ActionNode node)
        {
            if (node.Key == null || !S.restored.Add(node.Key)) return;
            Load();
            if (S.map.TryGetValue(node.Key, out var saved) && saved.Length == node.Parameters.Length)
                DebugRegistry.StoreArgs(node, (string[])saved.Clone());
        }

        /// Node bị gỡ (DebugHub.Remove đã xoá đối số của nó ở registry): lần Restore sau ở cùng key đọc lại bản đã lưu.
        internal static void Forget(string key)
        {
            if (key != null) S.restored.Remove(key);
        }

        /// Ghi đối số vừa chạy. Y hệt bản đã lưu thì không ghi đĩa lại.
        internal static void Set(ActionNode node, string[] args)
        {
            if (node.Key == null || args.Length != node.Parameters.Length) return;
            Load();
            if (S.map.TryGetValue(node.Key, out var old) && SameArgs(old, args)) return;
            S.map[node.Key] = (string[])args.Clone();
            Save();
        }

        internal static bool TryGet(ActionNode node, out string[] args)
        {
            args = null;
            if (node.Key == null) return false;
            Load();
            return S.map.TryGetValue(node.Key, out args);
        }

        private static bool SameArgs(string[] a, string[] b)
        {
            if (a.Length != b.Length) return false;
            for (var i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }

        private static void Load()
        {
            if (S.loaded) return;
            S.loaded = true;
            S.map.Clear();
            var json = HubStore.GetString(KEY, string.Empty);
            if (json.Length == 0) return;

            Saved saved = null;
            // Bản lưu hỏng (sửa tay, bản sau đổi định dạng) thì coi như chưa có gì.
            try { saved = JsonUtility.FromJson<Saved>(json); }
            catch (ArgumentException) { }
            if (saved?.items == null) return;
            foreach (var item in saved.items)
            {
                if (!string.IsNullOrEmpty(item?.key) && item.args != null) S.map[item.key] = item.args;
            }
        }

        /// Lưu ngay như các cờ khác của hub: vuốt tắt app trên Android không có OnApplicationQuit.
        private static void Save()
        {
            var saved = new Saved();
            foreach (var pair in S.map) saved.items.Add(new SavedItem { key = pair.Key, args = pair.Value });
            HubStore.SetString(KEY, JsonUtility.ToJson(saved));
            HubPrefs.Save();
        }
    }
}
