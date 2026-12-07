using System;

namespace Hlight.Debug.Hub
{
    /// Hàm chạy mà NodeRenderer gắn vào row của một node (chạy không đối số, gán một giá trị), tạo một lần cho mỗi cặp (node, hàm chạy)
    /// rồi giữ trên node. Node đăng ký sống qua các nhịp Live và trang Lệnh đưa cùng một hàm chạy (DebugRegistry.Entry.Dispatch): row vá
    /// tại chỗ không cấp phát closure mới mỗi nhịp (plan 7.5). Node con của folder là node mới mỗi nhịp — tạo mới như trước.
    internal sealed class NodeRunners
    {
        private readonly DebugNode node;
        private readonly Action<DebugNode, string[]> run;

        /// Chạy node không đối số (lệnh chạy ngay).
        internal readonly Action RunEmpty;

        /// Gán một giá trị: `run(node, [Literal(value)])` — lựa chọn là dữ liệu, không phải biến (DebugValues.Literal).
        internal readonly Action<string> Assign;

        /// Đọc lại giá trị thật dạng chữ (nút chọn tô lại sau khi gán; getter ném thì người gọi giữ lựa chọn vừa bấm). null với node
        /// không phải giá trị.
        internal readonly Func<string> Read;

        private NodeRunners(DebugNode node, Action<DebugNode, string[]> run)
        {
            this.node = node;
            this.run = run;
            RunEmpty = () => this.run(this.node, Array.Empty<string>());
            Assign = value => this.run(this.node, new[] { DebugValues.Literal(value) });
            if (node is ValueNode value) Read = () => DebugValues.ToText(value.Get());
        }

        /// Giá trị (đã đóng hộp) và chữ của lượt trước: <see cref="Text"/> trả lại chữ cũ khi giá trị bằng nó — ToText dựng chuỗi mới
        /// mỗi lần (Color, Vector: vài chuỗi một lần), mỗi row mỗi nhịp Live.
        private object lastValue;
        private string lastText;

        /// <see cref="DebugValues.ToText"/> của <paramref name="current"/>, dùng lại chữ của lượt trước khi giá trị bằng nó (Equals: kiểu
        /// giá trị và chuỗi so theo nội dung; object khác so theo instance — chữ của nó có thể đổi theo trạng thái thì vẫn dựng lại).
        internal string Text(object current)
        {
            if (lastText != null && current != null && (current is ValueType || current is string) && Equals(lastValue, current))
                return lastText;
            lastValue = current;
            return lastText = DebugValues.ToText(current);
        }

        internal static NodeRunners Of(DebugNode node, Action<DebugNode, string[]> run)
        {
            var runners = node.runners;
            if (runners == null || runners.run != run) node.runners = runners = new NodeRunners(node, run);
            return runners;
        }
    }
}
