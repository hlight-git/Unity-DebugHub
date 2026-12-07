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

        /// Bản trong RAM của kho này, giữ ở HubState (thay cả bộ là đọc lại HubStore).
        internal sealed class State
        {
            internal string id;
            internal bool loaded;
        }

        private static State S => HubState.Current.Saved.openGroup;

        internal static string Id
        {
            get
            {
                if (!S.loaded)
                {
                    S.loaded = true;
                    S.id = HubStore.GetString(KEY, string.Empty);
                }
                return S.id;
            }
            private set
            {
                S.loaded = true;
                S.id = value ?? string.Empty;
                HubStore.SetString(KEY, S.id);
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
            S.loaded = false;
            S.id = null;
        }
    }
}
