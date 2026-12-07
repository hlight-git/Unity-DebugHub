using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Widget của trang đang mở, giữ qua các lần làm mới (spec ⑥ §6). Lượt vá (spec ⑦): element widget nằm yên trong row
    /// cũ, chỉ Update. Dựng lại toàn bộ: row là element mới, widget gắn lại đúng element cũ rồi Update. Đổi trang, đóng
    /// hub là Release hết.
    public partial class DebugHubPanel
    {
        private sealed class WidgetSlot
        {
            public DebugWidget Widget;
            public VisualElement Element;

            /// Hàm factory đã dựng widget này. Lượt sau cùng khoá mà factory khác = game đổi loại widget: dựng cái mới.
            public MethodInfo Factory;

            /// Delegate factory của lượt gần nhất (đã dựng / Adopt). Lượt sau đưa đúng delegate đó (node đăng ký) thì widget dựng sẵn đã
            /// có getter của nó: khỏi Adopt — mỗi lần Adopt là một widget mới để lấy getter (plan 7.5: GC mỗi nhịp).
            public Func<DebugWidget> Create;

            /// Đọc một lần lúc Create (trong try): getter ném thì chỉ row này lỗi, và mỗi lần dựng khỏi gọi lại getter.
            public WidgetLayout Layout;

            /// Lượt dựng gần nhất có row này. Cuối lượt mà khác lượt hiện tại = row đã biến mất.
            public int Pass;

            /// Vừa Create (đã Update đầu) trong lượt này: cuối lượt khỏi Update lần nữa.
            public bool Fresh;

            /// Create/Update đã ném: row là dòng lỗi này tới lần mở trang sau, không gọi lại.
            public string Error;
        }

        private readonly Dictionary<string, WidgetSlot> widgets = new();
        private readonly Dictionary<string, int> widgetSeen = new();
        private readonly List<string> widgetGone = new();
        private object widgetsPage;
        private int widgetPass;

        /// Số widget đang giữ. Test đọc để biết đã Release hết chưa.
        internal int WidgetCount => widgets.Count;

        internal void AddWidget(string label, string description, string key, Func<DebugWidget> create)
        {
            key = WidgetKey(key ?? label ?? string.Empty);
            if (widgets.TryGetValue(key, out var slot) && !ReferenceEquals(slot.Create, create) && !Equals(slot.Factory, create.Method))
            {
                // Cùng nhãn mà game đổi loại widget (Progress hôm qua, Status hôm nay): giữ cái cũ là hiện sai loại, và
                // Update của nó đọc getter của loại cũ. Bỏ cái cũ rồi đi tiếp như khoá mới.
                ReleaseWidget(key);
                slot = null;
            }
            if (slot == null)
            {
                slot = widgets[key] = new WidgetSlot { Fresh = true, Factory = create.Method, Create = create };
                try
                {
                    // Biên cô lập lỗi của callback do game viết: null hay getter ném đều chỉ làm hỏng row này.
                    slot.Widget = create() ?? throw new InvalidOperationException("widget factory trả null");
                    slot.Element = slot.Widget.Create() ?? throw new InvalidOperationException("Create trả null");
                    slot.Layout = slot.Widget.Layout;
                    slot.Widget.Update();
                }
                catch (Exception exception)
                {
                    Fail(slot, exception);
                }
            }
            else if (slot.Error == null && slot.Widget.Adopts && !ReferenceEquals(slot.Create, create))
            {
                // Node mỗi nhịp là node mới: widget dựng sẵn lấy getter của nó, khỏi đóng băng ở dữ liệu lượt đầu. Factory
                // của project không gọi lại — nó chạy một lần như hợp đồng, project tự đọc trạng thái sống trong lambda.
                try
                {
                    slot.Widget.Adopt(create());
                    slot.Create = create;
                }
                catch (Exception exception)
                {
                    Fail(slot, exception);
                }
            }
            slot.Pass = widgetPass;
            if (slot.Error != null)
            {
                AddError(label, slot.Error);
                return;
            }

            var css = slot.Layout == WidgetLayout.Block ? "widget-block" : "widget";
            var row = Acquire(css, css, key, out var fresh);
            // Lượt vá đã lệch: row là row tạm, Refresh sắp dựng lại. Đừng kéo element widget ra khỏi row đang hiện sang row
            // tạm — mỗi nhịp lệch là một cặp Detach/Attach vô ích cho widget.
            if (patching && patchFailed) return;
            if (fresh)
            {
                Column(row, row);
                row.widgetContent = new VisualElement();
                row.widgetContent.AddToClassList("row__widget");
                row.Add(row.widgetContent);
            }
            // Chữ ghép giữ ở row (Described): lượt vá cùng nhãn, cùng mô tả khỏi ghép lại.
            var text = Described(row, label, description);
            if (row.label.text != text) row.label.text = text;
            // Khe vừa dựng lại (factory đổi) thì element mới: thay vào. Cùng element thì để yên — không tháo ra gắn lại.
            if (slot.Element.parent != row.widgetContent)
            {
                row.widgetContent.Clear();
                row.widgetContent.Add(slot.Element);
            }
        }

        /// node.Key (node đăng ký) hoặc nhãn, cộng thứ tự xuất hiện trong lượt: hai row trùng nhãn vẫn là hai widget. Con
        /// của folder là node mới mỗi lần gọi nên không so theo instance.
        private string WidgetKey(string name)
        {
            widgetSeen.TryGetValue(name, out var count);
            widgetSeen[name] = count + 1;
            return count == 0 ? name : $"{name}#{count}";
        }

        /// Một lỗi = một dòng log cho cả lần mở trang: trang Live dựng 4 lần/giây.
        private static void Fail(WidgetSlot slot, Exception exception)
        {
            exception = exception.Unwrap();
            slot.Error = exception.Message;
            UnityEngine.Debug.LogException(exception);
        }

        /// Đầu mỗi lần dựng. Trang trên cùng khác trang đang giữ (Push, Pop, Replace, ShowFromRoot) thì Release hết trước.
        private void BeginWidgets()
        {
            var top = stack.Count > 0 ? stack.Peek() : null;
            if (top != widgetsPage) ReleaseWidgets();
            widgetsPage = top;
            widgetPass++;
            widgetSeen.Clear();
        }

        /// Cuối mỗi lần dựng: row không còn thì Release, còn thì Update (trừ cái vừa Create).
        private void EndWidgets()
        {
            widgetGone.Clear();
            foreach (var pair in widgets)
            {
                var slot = pair.Value;
                if (slot.Pass != widgetPass)
                {
                    widgetGone.Add(pair.Key);
                    continue;
                }
                if (slot.Fresh)
                {
                    slot.Fresh = false;
                    continue;
                }
                if (slot.Error != null) continue;
                try
                {
                    slot.Widget.Update();
                }
                catch (Exception exception)
                {
                    Fail(slot, exception);
                    // Row của lượt này vẫn là widget: xin một nhịp để nó thành dòng lỗi (trang không Live cũng vậy).
                    refreshLater = true;
                }
            }
            foreach (var key in widgetGone) ReleaseWidget(key);
        }

        private void ReleaseWidgets()
        {
            widgetGone.Clear();
            widgetGone.AddRange(widgets.Keys);
            foreach (var key in widgetGone) ReleaseWidget(key);
            widgetsPage = null;
        }

        private void ReleaseWidget(string key)
        {
            var slot = widgets[key];
            widgets.Remove(key);
            try
            {
                slot.Widget?.Release();
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogException(exception.Unwrap());
            }
        }
    }
}
