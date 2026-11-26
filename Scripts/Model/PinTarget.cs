using System;

namespace Hlight.Debug.Hub
{
    /// Một dòng của panel ghim được thành gì: path, tên hiện, node (null = ghim chết) và đối số. Row lệnh có ô đối số lấy đối số
    /// **lúc bấm ghim** (đang gõ gì thì ghim nấy); row Gần đây, row preset trong Đã ghim mang đối số cố định.
    internal sealed class PinTarget
    {
        internal readonly string Path;
        internal readonly string Name;
        internal readonly DebugNode Node;

        /// Đối số cố định của dòng (Gần đây, preset); null = đối số của chính row (rỗng, hoặc ô đối số đang gõ).
        internal readonly string Fixed;

        /// Số tham số của lệnh (row có ô đối số); 0 với mọi dòng khác.
        internal readonly int Arity;

        /// Row có ô đối số: mã hoá đối số đang gõ; null khi chưa hợp lệ.
        private readonly Func<string> current;

        private PinTarget(string path, string name, DebugNode node, string fixedArguments, int arity, Func<string> current)
        {
            Path = path;
            Name = name;
            Node = node;
            Fixed = fixedArguments;
            Arity = arity;
            this.current = current;
        }

        internal bool IsValue => Node is ValueNode;

        /// Row của một lệnh đăng ký, đúng như nó dựng: giá trị và lệnh không tham số ghim "sống"; lệnh có tham số ghim kèm đối số
        /// đang có (ô đối số trên row, trang nhập tham số, `.Defaults()`).
        internal static PinTarget Live(DebugRegistry.Entry entry, string name)
        {
            if (entry.Node is ActionNode action && action.Parameters.Length > 0)
            {
                return new PinTarget(entry.Path, name, entry.Node, null, action.Parameters.Length, () =>
                {
                    LastArgs.Restore(action);
                    return DebugRegistry.TryEncode(action, DebugRegistry.ArgsFor(action), out var encoded) ? encoded : null;
                });
            }
            return new PinTarget(entry.Path, name, entry.Node, null, 0, null);
        }

        /// Dòng mang sẵn đối số (Gần đây, preset trong Đã ghim).
        internal static PinTarget WithArguments(DebugRegistry.Entry entry, string name, string arguments) =>
            new(entry.Path, name, entry.Node, arguments ?? string.Empty, 0, null);

        /// Ghim mà lệnh chưa đăng ký: chỉ bỏ ghim và copy dòng lệnh được.
        internal static PinTarget Dead(Pins.Pin pin) => new(pin.Path, pin.Name, null, pin.Arguments, 0, null);

        /// Đối số sẽ ghim nếu bấm ghim bây giờ; null = đối số đang gõ chưa hợp lệ (hoặc là reference, không lưu được).
        internal string Arguments()
        {
            if (Fixed != null) return Fixed;
            return current == null ? string.Empty : current();
        }

        /// Biểu tượng ghim đặc: **đúng** đối số của dòng lúc này đã ghim — bấm là bỏ ghim đúng cái đó (TogglePin dùng cùng đối số).
        /// Row có ô đối số: theo chữ đang có trong ô; chữ chưa hợp lệ thì không.
        internal bool Pinned
        {
            get
            {
                if (Fixed != null || Arity == 0) return Pins.Contains(Path, Fixed ?? string.Empty);
                var arguments = current?.Invoke();
                return arguments != null && Pins.Contains(Path, arguments);
            }
        }

        /// Row có ô đối số mà lệnh đã ghim với đối số **khác** (biểu tượng rỗng màu accent: bấm là ghim thêm đối số đang gõ).
        internal bool PinnedOtherArguments => Arity > 0 && Fixed == null && !Pinned && Pins.ContainsPath(Path, Arity);

        /// Dòng lệnh của dòng này (Copy dòng lệnh).
        internal string Line(string arguments) => string.IsNullOrEmpty(arguments) ? Path : $"{Path} {arguments}";
    }
}
