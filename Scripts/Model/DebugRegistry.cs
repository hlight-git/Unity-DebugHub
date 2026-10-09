using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hlight.Debug.Hub
{
    /// Storage node của hub. Cái gì hiện lên panel
    /// thì hub tự giữ để có description, hình thái, owner.
    internal static class DebugRegistry
    {
        private const string LAST_KEY = "DebugHub.LastCommand";

        internal sealed class Entry
        {
            public string Path;          // nguyên văn lúc đăng ký, để hiển thị
            public string Lookup;        // ToLowerInvariant, để tra cứu
            public DebugNode Node;
            public Object Owner;
            public bool Owned;
            public bool Alive => !Owned || Owner;
        }

        private static readonly List<Entry> entries = new();
        private static readonly Dictionary<string, string[]> argsByKey = new();
        private static readonly List<string> arguments = new();

        /// Node awaitable mà người dùng đã tắt `Chờ kết quả`. Mặc định **bật**; lưu chiều "tắt" để
        /// cờ mới không phải migration cho state cũ.
        private static readonly HashSet<string> noAwait = new();

        /// Static giữ nguyên giữa các lần Play khi bật "Enter Play Mode without domain reload":
        /// không clear thì node của lần chạy trước còn nguyên và trỏ vào object đã chết.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            entries.Clear();
            argsByKey.Clear();
            noAwait.Clear();
        }

        public static IReadOnlyList<Entry> All
        {
            get
            {
                entries.RemoveAll(entry => !entry.Alive);
                return entries;
            }
        }

        /// Path lúc đăng ký của node, null nếu node không đăng ký (con của folder). Không dọn entry chết như All: được gọi
        /// giữa lúc trang Commands đang duyệt All.
        internal static string PathOf(DebugNode node)
        {
            foreach (var entry in entries)
                if (entry.Node == node) return entry.Path;
            return null;
        }

        public static string LastCommand => PlayerPrefs.GetString(LAST_KEY, string.Empty);

        public static void ClearLastCommand()
        {
            // Đã không có thì thôi: lệnh không lưu được chạy lặp lại (Execute trong vòng lặp) không ghi đĩa mỗi lần.
            if (!PlayerPrefs.HasKey(LAST_KEY)) return;
            PlayerPrefs.DeleteKey(LAST_KEY);
            PlayerPrefs.Save();
            LastCommandChanged?.Invoke();
        }

        internal static T Register<T>(Object owner, string path, T node) where T : DebugNode
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("Path rỗng.", nameof(path));

            var segments = path.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
            node.Label ??= segments.Length > 0 ? segments[segments.Length - 1] : path;

            var lookup = path.ToLowerInvariant();
            node.Key = KeyFor(lookup, node);

            // Dọn entry chết cùng path TRƯỚC khi xét trùng: entry chỉ rụng lúc All được đọc, mà
            // scene load lại thì Register() chạy trước khi ai đọc All — không dọn thì object mới
            // bị chính bản cũ của nó chặn.
            entries.RemoveAll(entry => !entry.Alive && entry.Lookup == lookup);

            foreach (var entry in entries)
            {
                if (entry.Lookup != lookup) continue;

                // Chỉ ActionNode được trùng path khi khác arity. ValueNode/FolderNode chiếm riêng
                // exact path của mình: `Execute("view.fps true")` không được phép lưỡng lự giữa
                // một ValueNode và một ActionNode một tham số ở cùng path.
                var sameShape = entry.Node.Key == node.Key;
                var exclusive = entry.Node is ValueNode || entry.Node is FolderNode || entry.Node is WidgetNode ||
                                node is ValueNode || node is FolderNode || node is WidgetNode;
                if (!sameShape && !exclusive) continue;

                // LogError chứ không throw: một cheat không có quyền làm sập game. Vẫn trả node
                // (chưa đăng ký) để .Stays() nối tiếp không NRE; bỏ Key để .Defaults() không ghi đè
                // tham số của node đang giữ đúng key đó.
                UnityEngine.Debug.LogError($"[DebugHub] '{path}' đụng một node đã đăng ký " +
                                           $"({entry.Node.Key} vs {node.Key}). Bỏ qua lần đăng ký này.");
                node.Key = null;
                return node;
            }

            // Địa chỉ `@path` của ValueNode đăng ký: nhờ nó mà nút … trên một row cheat ghim được.
            // Không gán ở đây thì `@economy.coin` chỉ resolve được khi gõ tay.
            if (node is ValueNode registered) registered.Address = "@" + lookup;

            // ReferenceEquals chứ không `owner` (bool): owner đã Destroy thì `(bool)owner` = false, node
            // bị coi là "không có owner" và sống mãi.
            entries.Add(new Entry
            {
                Path = path, Lookup = lookup, Node = node, Owner = owner, Owned = !ReferenceEquals(owner, null),
            });
            return node;
        }

        /// Key cố định ngay khi đăng ký, kể cả khi chỉ có một node ở path đó: thêm overload sau
        /// không được làm dời tham số người dùng đã nhập.
        private static string KeyFor(string lookup, DebugNode node)
        {
            return node switch
            {
                ActionNode action => $"cmd:{lookup}#{action.Parameters.Length}",
                ValueNode => $"cmd:{lookup}#value",
                FolderNode => $"cmd:{lookup}#folder",
                WidgetNode => $"cmd:{lookup}#widget",
                _ => $"cmd:{lookup}#text",
            };
        }

        internal static void Remove(DebugNode node)
        {
            entries.RemoveAll(entry => entry.Node == node);
            // Bỏ luôn args đã lưu: node bị gỡ tay (DebugHub.Remove, hoặc TearDown của test) coi như
            // xong hẳn — không để lại default rác cho một node KHÁC lỡ đăng ký cùng path sau này.
            // Khác với path "owner chết", path đó không qua đây (chỉ lọc entry chết trong Register/All)
            // nên chuyện "giữ giá trị đã gõ qua reload scene" ở Defaults() không bị ảnh hưởng.
            if (node.Key != null) argsByKey.Remove(node.Key);
        }

        internal static string[] ArgsFor(DebugNode node)
        {
            if (node is not ActionNode action) return Array.Empty<string>();
            if (node.Key != null && argsByKey.TryGetValue(node.Key, out var stored) &&
                stored.Length == action.Parameters.Length) return stored;

            var seed = new string[action.Parameters.Length];
            for (var i = 0; i < seed.Length; i++) seed[i] = DebugValues.DefaultValueFor(action.Parameters[i].Type);
            return seed;
        }

        internal static void StoreArgs(DebugNode node, string[] args)
        {
            if (node.Key != null) argsByKey[node.Key] = args;
        }

        internal static bool HasArgs(DebugNode node) => node.Key != null && argsByKey.ContainsKey(node.Key);

        internal static bool AwaitEnabled(DebugNode node) => node.Key == null || !noAwait.Contains(node.Key);

        internal static void SetAwait(DebugNode node, bool enabled)
        {
            if (node.Key == null) return;
            if (enabled) noAwait.Remove(node.Key);
            else noAwait.Add(node.Key);
        }

        #region Địa chỉ

        /// ValueNode đăng ký ở đúng path này — root `@path` của address.
        internal static bool TryFindValue(string path, out ValueNode node)
        {
            var lookup = path.ToLowerInvariant();
            foreach (var entry in All)
            {
                if (entry.Lookup == lookup && entry.Node is ValueNode value) { node = value; return true; }
            }
            node = null;
            return false;
        }

        /// Prefix dài nhất của `text` khớp path một ValueNode. `@economy.coin.Amount` →
        /// path "economy.coin", rest "Amount". Path command chứa dấu '.' nên không tách mù được.
        internal static bool LongestValuePath(string text, out string path, out string rest)
        {
            var cut = text.IndexOfAny(new[] { '[', '(' });
            var head = cut < 0 ? text : text.Substring(0, cut);

            while (head.Length > 0)
            {
                if (TryFindValue(head, out _))
                {
                    path = head;
                    rest = text.Substring(head.Length).TrimStart('.');
                    return true;
                }
                var dot = head.LastIndexOf('.');
                if (dot < 0) break;
                head = head.Substring(0, dot);
            }
            path = null;
            rest = null;
            return false;
        }

        #endregion

        #region Chạy

        /// Chạy một node với giá trị dạng string theo đúng thứ tự tham số. Thành công thì
        /// message là log node in ra lúc chạy, thất bại thì là lý do.
        internal static bool Run(DebugNode node, string[] values, out string message)
        {
            switch (node)
            {
                case ActionNode action: return RunAction(action, values, out message);
                case ValueNode value: return RunValue(value, values, out message);
                case WidgetNode:
                    message = $"{node.Label} chỉ để xem, không chạy được.";
                    return false;
                default:
                    message = $"{node.Label} là thư mục, không chạy trực tiếp được.";
                    return false;
            }
        }

        private static bool RunAction(ActionNode action, string[] values, out string message)
        {
            var args = new object[action.Parameters.Length];
            for (var i = 0; i < args.Length; i++)
            {
                var parameter = action.Parameters[i];
                var text = values != null && i < values.Length ? values[i] : string.Empty;
                // allowVars: page nhập tham số nhận `$var`, nên lúc chạy cũng phải nhận — không thì
                // ô nhập báo hợp lệ rồi bấm Run lại báo sai.
                if (DebugValues.TryParse(text, parameter.Type, out args[i], out var error, allowVars: true)) continue;
                message = $"{parameter.Name}: {error}";
                return false;
            }

            return Capture(() => action.Invoke(args), out message);
        }

        private static bool RunValue(ValueNode value, string[] values, out string message)
        {
            if (values == null || values.Length == 0)
            {
                try { message = DebugValues.ToText(value.Get()); }
                catch (Exception exception)
                {
                    message = exception.Unwrap().Message;
                    return false;
                }
                return true;
            }
            if (value.Set == null)
            {
                message = $"{value.Label} là read-only.";
                return false;
            }
            if (!DebugValues.TryParse(values[0], value.Declared, out var parsed, out var error, allowVars: true))
            {
                message = error;
                return false;
            }
            return Capture(() => value.Set(parsed), out message);
        }

        /// Kết quả của node = log nó in ra trong lúc chạy. Invoke là đồng bộ nên log bắt được ở
        /// đây chắc chắn là của nó, và mọi cheat đang Debug.Log sẵn là tự nhiên có kết quả để hiện.
        private static bool Capture(Action run, out string message)
        {
            var captured = new StringBuilder();
            Application.LogCallback capture = (condition, _, type) =>
            {
                if (captured.Length > 0) captured.Append('\n');
                if (type == LogType.Log || type == LogType.Warning) captured.Append(condition);
                else captured.Append("<color=").Append(Palette.BAD).Append('>').Append(condition).Append("</color>");
            };

            Exception failure = null;
            Application.logMessageReceived += capture;
            try { run(); }
            catch (Exception exception) { failure = exception.Unwrap(); }
            finally { Application.logMessageReceived -= capture; }

            if (failure != null)
            {
                UnityEngine.Debug.LogException(failure);
                message = failure.Message;
                return false;
            }
            message = captured.ToString();
            return true;
        }

        /// Ghi lại dòng lệnh cho nút repeat. Encode từ **giá trị đã parse sau khi chạy thành công**,
        /// không nối thô chuỗi nhập. Giá trị nào không có biểu diễn độc lập với session (reference
        /// Unity) thì xoá hẳn bản lưu, không để nút trỏ vào lệnh cũ.
        internal static void RecordLastCommand(string path, DebugNode node, object[] parsed)
        {
            var line = new StringBuilder(path);
            var types = node is ActionNode action
                ? Array.ConvertAll(action.Parameters, p => p.Type)
                : new[] { ((ValueNode)node).Declared };

            for (var i = 0; i < parsed.Length; i++)
            {
                if (!DebugValues.TryToArgument(parsed[i], types[i], out var text))
                {
                    ClearLastCommand();
                    return;
                }
                line.Append(' ').Append(text);
            }
            // Lệnh y hệt lần trước (nút repeat, Execute trong vòng lặp của game): không ghi đĩa lại, nút cũng không đổi gì.
            var recorded = line.ToString();
            if (recorded == LastCommand) return;
            PlayerPrefs.SetString(LAST_KEY, recorded);
            PlayerPrefs.Save();
            LastCommandChanged?.Invoke();
        }

        /// Nút repeat sống ngoài panel nên không thấy được lúc nào có lệnh mới; không có event này
        /// thì nhãn của nó đứng im tới lần bật/tắt sau.
        internal static event Action LastCommandChanged;

        /// Chạy bằng một dòng lệnh: "level.goto 5" — đường của DebugHub.Execute (code game, test). Tách tham số
        /// bằng DebugValues.SplitArguments nên quote xử lý y như ô nhập tham số và dòng lệnh nút repeat lưu.
        internal static bool Execute(string line, out string message)
        {
            var values = ArgumentsOf(line);
            if (values == null)
            {
                message = "Câu lệnh rỗng.";
                return false;
            }
            if (!Find(line, out var entry))
            {
                message = $"Không có command '{PathOf(line)}' nhận {values.Length} tham số.";
                return false;
            }

            return RunEntry(entry, values, out message, out _);
        }

        /// Một đường chạy duy nhất cho node đã đăng ký — panel, Execute và nút repeat đều qua đây nên
        /// luật ghi lệnh cuối chỉ có một bản: ActionNode chạy xong là ghi (kể cả 0 tham số), ValueNode
        /// chỉ ghi khi gán, đọc thì không.
        ///
        /// <paramref name="mark"/>: seq vạch log của chính lần chạy này (0 = không vạch). Trả ra đây chứ không đọc
        /// "vạch cuối" sau đó: lệnh khác (Execute từ code game, Await) có thể đã vạch chen vào.
        internal static bool RunEntry(Entry entry, string[] values, out string message, out long mark)
        {
            mark = 0;
            // Trang Params/Xác nhận giữ entry qua lần đóng panel; owner bị Destroy (đổi scene) trong lúc
            // đó thì delegate trỏ vào object đã chết — ném MissingReference, hoặc tệ hơn, ghi vào state
            // của scope cũ rồi báo thành công.
            if (!entry.Alive)
            {
                message = "command đã bị gỡ (owner không còn).";
                return false;
            }
            // Vạch trong trang log: log nào in ra sau thao tác nào. Cùng luật với Record bên dưới — đọc một
            // ValueNode không phải thao tác.
            if (entry.Node is ActionNode || values.Length > 0)
                mark = LogRecorder.Mark(values.Length == 0 ? entry.Path : $"{entry.Path} {string.Join(" ", values)}");
            var ok = Run(entry.Node, values, out message);
            if (ok && (entry.Node is ActionNode || values.Length > 0)) Record(entry, values);
            return ok;
        }

        /// Tách khỏi Execute vì nút repeat phải hỏi "lệnh này là node nào" (để biết nó có
        /// Confirms() không) mà **không** được chạy nó.
        internal static bool Find(string line, out Entry found)
        {
            found = null;
            var values = ArgumentsOf(line);
            if (values == null) return false;

            var path = PathOf(line).ToLowerInvariant();
            foreach (var entry in All)
            {
                if (entry.Lookup != path) continue;
                if (entry.Node is ActionNode action && action.Parameters.Length != values.Length) continue;
                if (entry.Node is ValueNode && values.Length > 1) continue;
                found = entry;
                return true;
            }
            return false;
        }

        /// Đối số sau path. null = dòng lệnh rỗng. Tách bằng DebugValues.SplitArguments: quote và ngoặc xử lý như mọi ô nhập khác.
        internal static string[] ArgumentsOf(string line)
        {
            arguments.Clear();
            if (!string.IsNullOrEmpty(line)) DebugValues.SplitArguments(line, arguments);
            if (arguments.Count == 0) return null;

            var values = new string[arguments.Count - 1];
            for (var i = 0; i < values.Length; i++) values[i] = arguments[i + 1];
            return values;
        }

        private static string PathOf(string line)
        {
            arguments.Clear();
            if (!string.IsNullOrEmpty(line)) DebugValues.SplitArguments(line, arguments);
            return arguments.Count > 0 ? arguments[0] : string.Empty;
        }

        /// Parse lại đúng như lúc chạy (có `$var`) rồi mới mã hoá: reference thì RecordLastCommand xoá bản
        /// lưu thay vì để nút repeat trỏ vào lệnh trước đó.
        private static void Record(Entry entry, string[] values)
        {
            var types = entry.Node is ActionNode action
                ? Array.ConvertAll(action.Parameters, p => p.Type)
                : new[] { ((ValueNode)entry.Node).Declared };
            var parsed = new object[values.Length];
            for (var i = 0; i < values.Length; i++)
            {
                if (DebugValues.TryParse(values[i], types[i], out parsed[i], out _, allowVars: true)) continue;
                ClearLastCommand();
                return;
            }
            RecordLastCommand(entry.Path, entry.Node, parsed);
        }

        #endregion
    }
}
