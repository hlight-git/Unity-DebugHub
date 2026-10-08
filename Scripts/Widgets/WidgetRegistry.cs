using System;
using System.Collections.Generic;

namespace Hlight.Debug.Hub
{
    /// Bảng kiểu → widget của DebugHub.Register. Không gắn owner: đăng ký một lần lúc khởi động, sống cả đời app; vào Play
    /// không reload domain thì đăng ký lại chỉ là đè. Khớp đúng kiểu khai báo (ValueNode.Declared), không tính lớp con.
    internal static class WidgetRegistry
    {
        private static readonly Dictionary<Type, Func<ValueNode, DebugWidget>> widgets = new();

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
