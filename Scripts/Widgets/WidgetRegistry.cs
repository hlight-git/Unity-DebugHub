using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Bảng kiểu → widget của DebugHub.Register. Không gắn owner: đăng ký một lần lúc khởi động, sống cả đời app; đăng ký
    /// lại cùng kiểu thì đè. Khớp đúng kiểu khai báo (ValueNode.Declared), không tính lớp con.
    internal static class WidgetRegistry
    {
        private static readonly Dictionary<Type, Func<ValueNode, DebugWidget>> widgets = new();

        /// Static giữ nguyên giữa các lần Play khi bật "Enter Play Mode without domain reload": không xoá thì lambda của
        /// lần chạy trước còn nằm trong bảng. Game đăng ký lại lúc khởi động như mọi lần.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => widgets.Clear();

        /// null = gỡ (test trả bảng về như cũ).
        internal static void Set(Type type, Func<ValueNode, DebugWidget> widget)
        {
            if (widget == null) widgets.Remove(type);
            else widgets[type] = widget;
        }

        internal static bool TryGet(Type type, out Func<ValueNode, DebugWidget> widget) =>
            widgets.TryGetValue(type, out widget);
    }
}
