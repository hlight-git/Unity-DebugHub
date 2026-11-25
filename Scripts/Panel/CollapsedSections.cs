using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Mục nào của trang Lệnh đang thu gọn, nhớ theo máy (PlayerPrefs `DebugHub.CollapsedSections`, mỗi dòng một id).
    /// Mặc định mọi mục mở. Id không phân biệt hoa thường, như cây lệnh gộp thư mục.
    internal static class CollapsedSections
    {
        internal const string KEY = "DebugHub.CollapsedSections";

        internal static bool Contains(string id)
        {
            foreach (var saved in Read())
            {
                if (string.Equals(saved, id, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        internal static void Set(string id, bool collapsed)
        {
            var items = Read();
            var removed = items.RemoveAll(saved => string.Equals(saved, id, StringComparison.OrdinalIgnoreCase)) > 0;
            if (collapsed) items.Add(id);
            else if (!removed) return;
            PlayerPrefs.SetString(KEY, string.Join("\n", items));
            PlayerPrefs.Save();
        }

        internal static void Toggle(string id) => Set(id, !Contains(id));

        private static List<string> Read()
        {
            var result = new List<string>();
            foreach (var id in PlayerPrefs.GetString(KEY, string.Empty).Split('\n'))
                if (!string.IsNullOrWhiteSpace(id)) result.Add(id);
            return result;
        }
    }
}
