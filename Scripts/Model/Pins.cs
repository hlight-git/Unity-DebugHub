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
    ///
    /// **Bộ ghim**: ngoài bộ của người dùng ("Của tôi", <see cref="KEY"/>) game đặt sẵn vài bộ theo việc test
    /// (`DebugHub.PinSet`, <see cref="DefineSet"/>). Một lúc một bộ đang xem (<see cref="ActiveSet"/>, nhớ ở <see cref="SET_KEY"/>):
    /// <see cref="All"/> là bộ đó, nên mục Đã ghim, dock và Alt+1–9 đổi theo. Bộ đặt sẵn chỉ đọc: thêm / bỏ / dán là sửa "Của tôi" và
    /// chuyển sang nó; xếp lại thì không làm gì.
    internal static class Pins
    {
        internal const string KEY = "DebugHub.Pins";

        /// Bộ đang xem; không có khoá / rỗng = "Của tôi".
        internal const string SET_KEY = "DebugHub.PinSet";

        /// Tên hiện của bộ người dùng.
        internal const string MINE = "Của tôi";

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

        /// Bản trong RAM của kho này, giữ ở HubState (thay cả bộ là đọc lại HubStore).
        internal sealed class State
        {
            internal readonly List<Pin> items = new();
            internal bool loaded;
            internal string activeSaved;
        }

        private static State S => HubState.Current.Saved.pins;

        /// Bộ đặt sẵn của game theo thứ tự đặt. Code đặt nên không lưu, không Unload.
        private static readonly List<(string Name, List<Pin> Pins)> sets = new();

        /// Tên bộ đang xem như đã lưu (có thể là bộ game chưa đặt ở cảnh này); null = chưa đọc PlayerPrefs.

        /// Bắn sau mỗi lần bộ ghim đổi (thêm, bỏ, xếp lại, dán). Dock và DebugHub nghe.
        internal static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            sets.Clear();
            Changed = null;
        }

        /// Mọi ghim **của bộ đang xem** theo thứ tự (thứ tự này là số 1–9 trên dock), kể cả ghim mà lệnh của nó đang không đăng ký.
        internal static IReadOnlyList<Pin> All
        {
            get
            {
                var set = ActiveIndex();
                if (set >= 0) return sets[set].Pins;
                Load();
                return S.items;
            }
        }

        #region Bộ ghim

        /// Tên các bộ đặt sẵn của game, theo thứ tự đặt (không gồm "Của tôi").
        internal static List<string> SetNames => sets.ConvertAll(set => set.Name);

        /// Bộ đặt sẵn đang xem; null = "Của tôi" (kể cả khi bộ đã nhớ chưa được game đặt ở cảnh này — đặt rồi là tự về bộ đó).
        internal static string ActiveSet
        {
            get
            {
                var index = ActiveIndex();
                return index >= 0 ? sets[index].Name : null;
            }
        }

        /// Đang xem một bộ đặt sẵn (chỉ đọc).
        internal static bool ReadOnly => ActiveIndex() >= 0;

        private static int ActiveIndex()
        {
            if (sets.Count == 0) return -1;
            S.activeSaved ??= HubStore.GetString(SET_KEY, string.Empty);
            if (S.activeSaved.Length == 0) return -1;
            return sets.FindIndex(set => string.Equals(set.Name, S.activeSaved, StringComparison.OrdinalIgnoreCase));
        }

        /// Chọn bộ để xem: tên một bộ đặt sẵn, hoặc null / rỗng / "Của tôi" = bộ của người dùng. Nhớ qua phiên.
        internal static void SelectSet(string name)
        {
            if (string.Equals(name, MINE, StringComparison.Ordinal)) name = null;
            name ??= string.Empty;
            S.activeSaved ??= HubStore.GetString(SET_KEY, string.Empty);
            if (string.Equals(S.activeSaved, name, StringComparison.OrdinalIgnoreCase)) return;
            S.activeSaved = name;
            HubStore.SetString(SET_KEY, name);
            HubPrefs.Save();
            Changed?.Invoke();
        }

        /// Đặt (thay) bộ ghim <paramref name="name"/> của game; không có dòng hợp lệ nào thì gỡ bộ. Dòng như `Execute`; dòng không đọc
        /// được bỏ qua.
        internal static void DefineSet(string name, IEnumerable<string> lines)
        {
            if (HubBuild.Disabled) return;
            if (string.IsNullOrWhiteSpace(name) || string.Equals(name, MINE, StringComparison.OrdinalIgnoreCase))
            {
                UnityEngine.Debug.LogError($"[DebugHub] PinSet: tên bộ \"{name}\" không dùng được. Bỏ qua.");
                return;
            }
            var pins = new List<Pin>();
            foreach (var line in lines ?? Array.Empty<string>())
            {
                if (!TryParse(line, out var pin)) continue;
                if (!pins.Exists(other => other.Same(pin.Path, pin.Arguments))) pins.Add(pin);
            }
            var index = sets.FindIndex(set => string.Equals(set.Name, name, StringComparison.OrdinalIgnoreCase));
            if (pins.Count == 0)
            {
                if (index >= 0) sets.RemoveAt(index);
            }
            else if (index >= 0) sets[index] = (name, pins);
            else sets.Add((name, pins));
            Changed?.Invoke();
        }

        /// Gỡ mọi bộ đặt sẵn. Cho test.
        internal static void ClearSets()
        {
            sets.Clear();
            S.activeSaved = null;
        }

        /// Sửa bộ ghim khi đang xem bộ đặt sẵn: về "Của tôi" trước. true khi vừa chuyển.
        private static bool LeavePreset()
        {
            if (ActiveIndex() < 0) return false;
            S.activeSaved = string.Empty;
            HubStore.SetString(SET_KEY, string.Empty);
            return true;
        }

        #endregion

        internal static int Count => All.Count;

        /// Quên bản đã đọc: lần hỏi kế tiếp đọc lại PlayerPrefs. Cho test.
        internal static void Unload()
        {
            S.loaded = false;
            S.items.Clear();
            S.activeSaved = null;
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

        /// Thêm vào cuối bộ "Của tôi" (đang xem bộ đặt sẵn thì chuyển sang "Của tôi"). false khi không đổi gì: dòng không hợp lệ
        /// (path rỗng, có xuống dòng), hoặc đã có mà không phải chuyển bộ.
        internal static bool Add(string path, string arguments)
        {
            var pin = new Pin(path, arguments);
            if (!Valid(pin)) return false;
            var switched = LeavePreset();
            if (Contains(pin.Path, pin.Arguments))
            {
                if (switched) Save();
                return switched;
            }
            S.items.Add(pin);
            Save();
            return true;
        }

        /// Bỏ khỏi bộ "Của tôi" (đang xem bộ đặt sẵn thì chuyển sang "Của tôi"). false khi không đổi gì.
        internal static bool Remove(string path, string arguments)
        {
            var switched = LeavePreset();
            var index = IndexOf(path, arguments);
            if (index < 0)
            {
                if (switched) Save();
                return switched;
            }
            S.items.RemoveAt(index);
            Save();
            return true;
        }

        /// Ghim nếu bộ đang xem chưa có, bỏ ghim nếu đã có — luôn sửa bộ "Của tôi" (xem Add / Remove). Trả trạng thái sau khi đổi
        /// (true = đang ghim).
        internal static bool Toggle(string path, string arguments)
        {
            if (Contains(path, arguments)) Remove(path, arguments);
            else Add(path, arguments);
            return Contains(path, arguments);
        }

        /// Dời ghim ở <paramref name="from"/> tới chỗ <paramref name="to"/> (kéo trong mục Đã ghim, Alt+↑/↓ ở bước sau). Bộ đặt sẵn
        /// chỉ đọc: false.
        internal static bool Move(int from, int to)
        {
            if (ReadOnly) return false;
            var all = All;
            if (from < 0 || from >= all.Count) return false;
            to = Mathf.Clamp(to, 0, all.Count - 1);
            if (from == to) return false;
            var pin = S.items[from];
            S.items.RemoveAt(from);
            S.items.Insert(to, pin);
            Save();
            return true;
        }

        /// Cả bộ ghim **đang xem** thành chữ, mỗi ghim một dòng lệnh — để copy sang máy khác.
        internal static string Export() => TextOf(All);

        /// Bộ "Của tôi", bất kể bộ đang xem.
        private static List<Pin> Mine
        {
            get
            {
                Load();
                return S.items;
            }
        }

        private static string TextOf(IReadOnlyList<Pin> pins)
        {
            var text = new StringBuilder();
            foreach (var pin in pins)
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

            var switched = LeavePreset();
            Load();
            if (replace) S.items.Clear();
            var added = 0;
            foreach (var pin in parsed)
            {
                if (IndexOf(pin.Path, pin.Arguments) >= 0) continue;
                S.items.Add(pin);
                added++;
            }
            if (added > 0 || replace || switched) Save();
            return added;
        }

        /// Một dòng lệnh thành ghim: path là chữ tới dấu cách đầu tiên (như SplitArguments — path của iKit.Cheat dùng no-break
        /// space nên vẫn là một khối), phần còn lại là đối số. Path trong nháy/ngoặc thì không đọc: Execute cũng không tra được.
        /// Mọi đường vào bộ ghim (đọc PlayerPrefs, dán, bộ đặt sẵn) qua đây, nên đối số cú pháp cũ đổi ở đây (LegacyArguments).
        internal static bool TryParse(string line, out Pin pin)
        {
            pin = default;
            if (line == null) return false;
            line = line.Trim();
            if (line.Length == 0 || "\"'{([".IndexOf(line[0]) >= 0) return false;
            var space = line.IndexOf(' ');
            if (space < 0) pin = new Pin(line, string.Empty);
            else
            {
                var path = line.Substring(0, space);
                pin = new Pin(path, LegacyArguments.Upgrade(path, line.Substring(space + 1)));
            }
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

        /// Ghim được: lệnh, giá trị và widget đã đăng ký (thư mục, chữ thì không). Widget (`DebugHub.AddWidget`) ghim như ô đọc
        /// (<see cref="PinKind.Readout"/>): ở Đã ghim là cả widget, chip trên dock là bản đọc gọn của nó (WidgetReadout). Riêng widget
        /// ghi được (<see cref="DebugWidget.CanStep"/>, Slider) thì chip là <see cref="PinKind.Number"/> — PinDock đổi khi đã có instance.
        internal static bool CanPin(DebugNode node) => node is ActionNode || node is ValueNode || node is WidgetNode;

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
            if (S.loaded) return;
            S.loaded = true;
            S.items.Clear();
            foreach (var line in HubStore.GetString(KEY, string.Empty).Split('\n'))
            {
                if (!TryParse(line, out var pin)) continue;
                if (IndexOf(pin.Path, pin.Arguments) < 0) S.items.Add(pin);
            }
        }

        /// Lưu ngay như các cờ khác của hub: vuốt tắt app trên Android không có OnApplicationQuit.
        private static void Save()
        {
            HubStore.SetString(KEY, TextOf(Mine));
            HubPrefs.Save();
            Changed?.Invoke();
        }
    }
}
