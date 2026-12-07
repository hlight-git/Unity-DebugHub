using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Mục nào của trang Lệnh đang thu gọn, nhớ theo máy (PlayerPrefs `DebugHub.CollapsedSections`, mỗi dòng một id).
    /// Id không phân biệt hoa thường, như cây lệnh gộp thư mục.
    ///
    /// Id có trong danh sách = mục **khác trạng thái mặc định** của nó. Mục mặc định mở (Đã ghim, Gần đây) thì có = thu gọn, như
    /// trước giờ; khối Nâng cao của một nhóm (`&lt;id nhóm&gt;#advanced`) mặc định thu gọn nên có = đang mở
    /// (<see cref="Collapsed(string, bool)"/>).
    ///
    /// Đọc PlayerPrefs một lần rồi giữ bộ id trong RAM (trang Lệnh hỏi mỗi mục mỗi lần dựng, trang Live 4 lần/giây); ghi thì cập
    /// nhật cả hai.
    internal static class CollapsedSections
    {
        internal const string KEY = "DebugHub.CollapsedSections";

        /// Bản trong RAM của kho này, giữ ở HubState (thay cả bộ là đọc lại HubStore).
        internal sealed class State
        {
            internal List<string> saved;
            internal HashSet<string> lookup;
        }

        private static State S => HubState.Current.Saved.collapsed;

        internal static bool Contains(string id)
        {
            Load();
            return id != null && S.lookup.Contains(id);
        }

        /// Mục đang thu gọn, theo mặc định của nó: <paramref name="collapsedByDefault"/> = mục thu gọn khi chưa ai bấm.
        internal static bool Collapsed(string id, bool collapsedByDefault) => Contains(id) != collapsedByDefault;

        internal static void Set(string id, bool collapsed)
        {
            Load();
            var removed = S.saved.RemoveAll(item => string.Equals(item, id, StringComparison.OrdinalIgnoreCase)) > 0;
            if (collapsed) S.saved.Add(id);
            else if (!removed) return;
            S.lookup = new HashSet<string>(S.saved, StringComparer.OrdinalIgnoreCase);
            HubStore.SetString(KEY, string.Join("\n", S.saved));
            HubPrefs.Save();
        }

        internal static void Toggle(string id) => Set(id, !Contains(id));

        /// Quên bản trong RAM: lần hỏi sau đọc lại PlayerPrefs. Cho test.
        internal static void Unload()
        {
            S.saved = null;
            S.lookup = null;
        }

        private static void Load()
        {
            if (S.saved != null) return;
            S.saved = new List<string>();
            foreach (var id in HubStore.GetString(KEY, string.Empty).Split('\n'))
                if (!string.IsNullOrWhiteSpace(id)) S.saved.Add(id);
            S.lookup = new HashSet<string>(S.saved, StringComparer.OrdinalIgnoreCase);
        }
    }
}
