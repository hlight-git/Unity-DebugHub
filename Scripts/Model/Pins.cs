using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Ghim xuất hiện thế nào trên dock và trong mục Đã ghim — suy từ node đang đăng ký và việc ghim có đối số cố định hay không.
    internal enum PinKind
    {
        /// Lệnh không tham số: bấm là chạy.
        Run,

        /// Lệnh có tham số với đối số cố định lúc ghim, hoặc gán một giá trị cố định (`tên = giá trị`): bấm là chạy.
        Preset,

        /// bool ghi được: công tắc.
        Switch,

        /// Số ghi được (−/+ như row, xem NumberStep.CanStep).
        Number,

        /// enum không Flags hoặc Node.Choice ghi được: bấm là sang lựa chọn kế tiếp.
        Cycle,

        /// Chỉ đọc (hoặc kiểu không sửa được trên chip): hiện giá trị, bấm là copy.
        Readout,
    }

    /// Bộ ghim: lệnh tester muốn bấm ngay trên màn game (dock cạnh bong bóng) và ở đầu trang Lệnh (mục Đã ghim). Lưu PlayerPrefs
    /// `DebugHub.Pins`, **mỗi ghim một dòng lệnh** `path đối số` — đúng cú pháp DebugHub.Execute, nên copy bộ ghim từ máy này dán
    /// sang máy khác là xong (<see cref="Export"/> / <see cref="Import"/>).
    ///
    /// Ghim giữ path, không giữ node: lệnh của scene khác (owner đã huỷ, iKit gỡ cheat) vẫn còn trong bộ, chỉ "chết" tới khi lệnh
    /// đăng ký lại (<see cref="TryResolve"/>). Không trùng: cùng path (không phân biệt hoa thường) và cùng đối số là một ghim.
    ///
    /// Chưa ai hỏi thì không đọc PlayerPrefs: hub chỉ chạm tới đây sau khi đã mở khoá (bong bóng hiện, trang Lệnh dựng).
    internal static class Pins
    {
        internal const string KEY = "DebugHub.Pins";

        internal readonly struct Pin
        {
            /// Path như lúc ghim (entry.Path) hoặc như dòng đã dán.
            public readonly string Path;

            /// Đối số đã mã hoá (DebugValues.TryToArgument), nối bằng dấu cách; rỗng = ghim "sống" (lệnh không tham số, điều khiển giá trị).
            public readonly string Arguments;

            public Pin(string path, string arguments)
            {
                Path = path ?? string.Empty;
                Arguments = (arguments ?? string.Empty).Trim();
            }

            public bool HasArguments => Arguments.Length > 0;

            /// Dòng lệnh lưu và copy: `path đối số`.
            public string Line => Arguments.Length == 0 ? Path : $"{Path} {Arguments}";

            /// Đối số tách lại như ô nhập và Execute. Mảng mới mỗi lần gọi.
            public string[] Values()
            {
                var split = new List<string>();
                if (Arguments.Length > 0) DebugValues.SplitArguments(Arguments, split);
                return split.ToArray();
            }

            /// Tên lá: segment cuối của path.
            public string Name
            {
                get
                {
                    var dot = Path.LastIndexOf('.');
                    return dot >= 0 && dot < Path.Length - 1 ? Path.Substring(dot + 1) : Path;
                }
            }

            public bool Same(string path, string arguments) =>
                string.Equals(Path, path, StringComparison.OrdinalIgnoreCase) &&
                Arguments == (arguments ?? string.Empty).Trim();
        }

        private static readonly List<Pin> items = new();
        private static bool loaded;

        /// Bắn sau mỗi lần bộ ghim đổi (thêm, bỏ, xếp lại, dán). Dock và DebugHub nghe.
        internal static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Unload();
            Changed = null;
        }

        /// Mọi ghim theo thứ tự (thứ tự này là số 1–9 trên dock), kể cả ghim mà lệnh của nó đang không đăng ký.
        internal static IReadOnlyList<Pin> All
        {
            get
            {
                Load();
                return items;
            }
        }

        internal static int Count => All.Count;

        /// Quên bản đã đọc: lần hỏi kế tiếp đọc lại PlayerPrefs. Cho test.
        internal static void Unload()
        {
            loaded = false;
            items.Clear();
        }

        internal static int IndexOf(string path, string arguments)
        {
            var all = All;
            for (var i = 0; i < all.Count; i++)
            {
                if (all[i].Same(path, arguments)) return i;
            }
            return -1;
        }

        internal static bool Contains(string path, string arguments) => IndexOf(path, arguments) >= 0;

        /// Có ghim nào của path này với đúng chừng này đối số (row lệnh có ô đối số: biểu tượng ghim đặc khi đã ghim một bộ đối số
        /// bất kỳ).
        internal static bool ContainsPath(string path, int argumentCount)
        {
            foreach (var pin in All)
            {
                if (string.Equals(pin.Path, path, StringComparison.OrdinalIgnoreCase) && pin.Values().Length == argumentCount)
                    return true;
            }
            return false;
        }

        /// Thêm vào cuối. false khi đã có (không trùng) hoặc dòng không hợp lệ (path rỗng, có xuống dòng).
        internal static bool Add(string path, string arguments)
        {
            var pin = new Pin(path, arguments);
            if (!Valid(pin) || Contains(pin.Path, pin.Arguments)) return false;
            items.Add(pin);
            Save();
            return true;
        }

        internal static bool Remove(string path, string arguments)
        {
            var index = IndexOf(path, arguments);
            if (index < 0) return false;
            items.RemoveAt(index);
            Save();
            return true;
        }

        /// Ghim nếu chưa có, bỏ ghim nếu đã có. Trả trạng thái sau khi đổi (true = đang ghim).
        internal static bool Toggle(string path, string arguments)
        {
            if (Remove(path, arguments)) return false;
            return Add(path, arguments);
        }

        /// Dời ghim ở <paramref name="from"/> tới chỗ <paramref name="to"/> (kéo trong mục Đã ghim, Alt+↑/↓ ở bước sau).
        internal static bool Move(int from, int to)
        {
            var all = All;
            if (from < 0 || from >= all.Count) return false;
            to = Mathf.Clamp(to, 0, all.Count - 1);
            if (from == to) return false;
            var pin = items[from];
            items.RemoveAt(from);
            items.Insert(to, pin);
            Save();
            return true;
        }

        /// Cả bộ ghim thành chữ, mỗi ghim một dòng lệnh — để copy sang máy khác.
        internal static string Export()
        {
            var text = new StringBuilder();
            foreach (var pin in All)
            {
                if (text.Length > 0) text.Append('\n');
                text.Append(pin.Line);
            }
            return text.ToString();
        }

        /// Dán bộ ghim: mỗi dòng một lệnh. Bỏ dòng không đọc được (rỗng, path trong nháy/ngoặc) và dòng đã có; **giữ** dòng mà
        /// lệnh chưa đăng ký — scene khác có thể có. <paramref name="replace"/> = thay cả bộ thay vì thêm vào cuối. Trả số ghim
        /// đã thêm; <paramref name="skipped"/> = số dòng không đọc được.
        internal static int Import(string text, bool replace, out int skipped)
        {
            skipped = 0;
            var parsed = new List<Pin>();
            foreach (var line in (text ?? string.Empty).Split('\n'))
            {
                if (line.Trim().Length == 0) continue;
                if (TryParse(line, out var pin)) parsed.Add(pin);
                else skipped++;
            }

            Load();
            if (replace) items.Clear();
            var added = 0;
            foreach (var pin in parsed)
            {
                if (IndexOf(pin.Path, pin.Arguments) >= 0) continue;
                items.Add(pin);
                added++;
            }
            if (added > 0 || replace) Save();
            return added;
        }

        /// Một dòng lệnh thành ghim: path là chữ tới dấu cách đầu tiên (như SplitArguments — path của iKit.Cheat dùng no-break
        /// space nên vẫn là một khối), phần còn lại là đối số. Path trong nháy/ngoặc thì không đọc: Execute cũng không tra được.
        internal static bool TryParse(string line, out Pin pin)
        {
            pin = default;
            if (line == null) return false;
            line = line.Trim();
            if (line.Length == 0 || "\"'{([".IndexOf(line[0]) >= 0) return false;
            var space = line.IndexOf(' ');
            pin = space < 0 ? new Pin(line, string.Empty) : new Pin(line.Substring(0, space), line.Substring(space + 1));
            return Valid(pin);
        }

        private static bool Valid(Pin pin) =>
            pin.Path.Length > 0 && pin.Path.IndexOfAny(new[] { ' ', '\n', '\r', '\t' }) < 0 &&
            pin.Arguments.IndexOfAny(new[] { '\n', '\r' }) < 0;

        /// Lệnh của ghim đang đăng ký: cùng path và nhận đúng số đối số. false = ghim "chết" (chưa có trong cảnh này).
        internal static bool TryResolve(Pin pin, out DebugRegistry.Entry entry) =>
            DebugRegistry.Find(pin.Path, pin.Values().Length, out entry);

        /// Ghim hiện ra thành gì. Ghim có đối số luôn là nút chạy; ghim sống theo kiểu của node.
        internal static PinKind KindOf(DebugNode node, bool hasArguments)
        {
            if (node is ActionNode) return hasArguments ? PinKind.Preset : PinKind.Run;
            if (node is not ValueNode value) return PinKind.Readout;
            if (hasArguments) return PinKind.Preset;
            if (value.Set == null) return PinKind.Readout;
            if (value.Declared == typeof(bool) && value.Options == null) return PinKind.Switch;
            if (NumberStep.CanStep(value)) return PinKind.Number;
            if (value.Options != null) return PinKind.Cycle;
            var declared = value.Declared;
            if (declared != null && declared.IsEnum && !Attribute.IsDefined(declared, typeof(FlagsAttribute))) return PinKind.Cycle;
            return PinKind.Readout;
        }

        /// Ghim được: lệnh và giá trị đã đăng ký (thư mục, chữ thì không).
        internal static bool CanPin(DebugNode node) => node is ActionNode || node is ValueNode;

        /// Nhãn của một ghim / dòng lệnh: `tên đối số`, giá trị cố định là `tên = giá trị`. Đối số là chữ người dùng gõ: qua Escape.
        internal static string LabelOf(string name, string arguments, bool isValue)
        {
            if (string.IsNullOrEmpty(arguments)) return name;
            var shown = LogText.Escape(arguments);
            return isValue ? $"{name} = {shown}" : $"{name} {shown}";
        }

        /// Lựa chọn kế tiếp của một ghim Cycle: enum theo thứ tự khai báo, Node.Choice theo danh sách; hết thì quay về đầu.
        internal static bool TryNextOption(ValueNode node, out string next)
        {
            next = null;
            IReadOnlyList<string> options;
            if (node.Options != null) options = node.Options() ?? Array.Empty<string>();
            else if (node.Declared != null && node.Declared.IsEnum) options = Enum.GetNames(node.Declared);
            else return false;

            var values = new List<string>();
            foreach (var option in options)
            {
                if (option != null) values.Add(option);
            }
            if (values.Count == 0) return false;
            string current;
            try { current = DebugValues.ToText(node.Get()); }
            catch (Exception) { current = null; }
            var index = values.IndexOf(current);
            next = values[(index + 1) % values.Count];
            return true;
        }

        private static void Load()
        {
            if (loaded) return;
            loaded = true;
            items.Clear();
            foreach (var line in PlayerPrefs.GetString(KEY, string.Empty).Split('\n'))
            {
                if (!TryParse(line, out var pin)) continue;
                if (IndexOf(pin.Path, pin.Arguments) < 0) items.Add(pin);
            }
        }

        /// Lưu ngay như các cờ khác của hub: vuốt tắt app trên Android không có OnApplicationQuit.
        private static void Save()
        {
            PlayerPrefs.SetString(KEY, Export());
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
