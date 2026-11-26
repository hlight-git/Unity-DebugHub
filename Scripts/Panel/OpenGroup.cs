using System;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Nhóm lệnh đang mở ở trang Lệnh: **mỗi lúc một nhóm** (mở nhóm này là thu nhóm kia), nhớ theo máy (PlayerPrefs
    /// `DebugHub.OpenGroup`). Mặc định mọi nhóm thu gọn: trang chủ chỉ là danh sách tên nhóm, nhiều lệnh mấy cũng không dài.
    /// Id không phân biệt hoa thường, như cây lệnh gộp thư mục.
    internal static class OpenGroup
    {
        internal const string KEY = "DebugHub.OpenGroup";

        private static string id;
        private static bool loaded;

        internal static string Id
        {
            get
            {
                if (!loaded)
                {
                    loaded = true;
                    id = PlayerPrefs.GetString(KEY, string.Empty);
                }
                return id;
            }
            private set
            {
                loaded = true;
                id = value ?? string.Empty;
                PlayerPrefs.SetString(KEY, id);
                HubPrefs.Save();
            }
        }

        internal static bool Is(string group) => group != null && string.Equals(Id, group, StringComparison.OrdinalIgnoreCase);

        /// Mở nhóm này (thu nhóm đang mở); bấm lại nhóm đang mở là thu nó.
        internal static void Toggle(string group) => Id = Is(group) ? string.Empty : group;

        internal static void Open(string group) => Id = group;

        /// Quên bản trong RAM: lần hỏi sau đọc lại PlayerPrefs. Cho test.
        internal static void Unload()
        {
            loaded = false;
            id = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Unload();
    }
}
