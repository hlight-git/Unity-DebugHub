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
        internal sealed class Entry
        {
            public string Path;          // nguyên văn lúc đăng ký, để hiển thị
            public string Lookup;        // ToLowerInvariant, để tra cứu
            public DebugNode Node;
            public Object Owner;
            public bool Owned;
            public bool Alive => !Owned || Owner;

            /// Đã rời registry (DebugHub.Remove, hoặc owner chết và entry bị dọn). Ghim giữ entry để khỏi tra lại mỗi nhịp: cờ này
            /// (cùng Alive) nói khi nào phải tra lại.
            public bool Detached;

            /// Trang Lệnh dựng row của entry này mỗi nhịp (vá): hàm chạy (CommandsPage.Dispatch theo panel) và đích ghim sống tạo
            /// một lần, khỏi cấp phát mỗi row mỗi nhịp Live (plan 7.5). Panel / tên khác lần trước thì tạo lại.
            internal object DispatchOwner;
            internal Action<DebugNode, string[]> Dispatch;
            internal PinTarget LivePin;
        }

        private static readonly List<Entry> entries = new();

        /// Tóm tắt của một nhóm (`DebugHub.GroupSummary`): chữ ngắn sau tên nhóm trên trang chủ. Cùng luật owner như entry.
        private sealed class Summary
        {
            public string Lookup;
            public Func<string> Get;
            public Object Owner;
            public bool Owned;
            public bool Failed;
            public bool Alive => !Owned || Owner;
        }

        private static readonly List<Summary> summaries = new();
        private static readonly Dictionary<string, string[]> argsByKey = new();
        private static readonly List<string> arguments = new();

        /// Node awaitable mà người dùng đã tắt `Chờ kết quả`. Mặc định **bật**; lưu chiều "tắt" để
        /// cờ mới không phải migration cho state cũ.
        private static readonly HashSet<string> noAwait = new();

        /// Một node vừa đăng ký / vừa rời registry. Ghim chết sáng lại và chip mờ đi theo hai sự kiện này, khỏi quét cả
        /// registry mỗi frame. Removed của entry có owner chết chỉ bắn khi entry bị dọn (lúc đọc All hoặc đăng ký lại cùng
        /// path): người giữ entry tự hỏi Alive cho chắc.
        internal static event Action<Entry> Added;
        internal static event Action<Entry> Removed;

        /// Tăng mỗi lần registry đổi (Added / Removed). Rẻ để so: người giữ kết quả tra cứu biết khi nào phải tra lại.
        internal static int Version { get; private set; }

        /// Static giữ nguyên giữa các lần Play khi bật "Enter Play Mode without domain reload":
        /// không clear thì node của lần chạy trước còn nguyên và trỏ vào object đã chết.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            entries.Clear();
            summaries.Clear();
            argsByKey.Clear();
            noAwait.Clear();
            Added = null;
            Removed = null;
            Version = 0;
        }

        /// Cho test: cất mọi entry đang đăng ký để test chỉ thấy node của chính nó. Project tắt domain reload khi vào Play thì
        /// cheat của game (owner null) còn trong registry sau khi thoát Play; trang Lệnh vẽ mọi mục nên test sẽ gọi getter của
        /// game ngoài Play mode. Trả lại bằng <see cref="RestoreEntries"/>. Không đụng tham số / cờ await đã nhớ.
        internal static List<Entry> StashEntries()
        {
            var saved = new List<Entry>(entries);
            entries.Clear();
            Version++;
            return saved;
        }

        internal static void RestoreEntries(List<Entry> saved)
        {
            entries.Clear();
            if (saved != null) entries.AddRange(saved);
            Version++;
        }

        public static IReadOnlyList<Entry> All
        {
            get
            {
                Prune(entry => !entry.Alive);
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
        internal static T Register<T>(Object owner, string path, T node) where T : DebugNode
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("Path rỗng.", nameof(path));

            var segments = path.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
            node.Label ??= segments.Length > 0 ? segments[segments.Length - 1] : path;

            var lookup = path.ToLowerInvariant();
            node.Key = KeyFor(lookup, node);

            // DEBUG_HUB_DISABLE: trả node như thường (nối .Stays(), .Presets()… không NRE) nhưng không giữ — delegate của game
            // không bị registry giữ sống, không ai chạy được.
            if (HubBuild.Disabled) return node;

            // Dọn entry chết cùng path TRƯỚC khi xét trùng: entry chỉ rụng lúc All được đọc, mà
            // scene load lại thì Register() chạy trước khi ai đọc All — không dọn thì object mới
            // bị chính bản cũ của nó chặn.
            Prune(entry => !entry.Alive && entry.Lookup == lookup);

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

            // Địa chỉ `@path` của ValueNode đăng ký: nhờ nó mà nút … trên một row cheat theo dõi được ở Objects.
            // Không gán ở đây thì `@economy.coin` chỉ resolve được khi gõ tay.
            if (node is ValueNode registered) registered.Address = "@" + lookup;

            // ReferenceEquals chứ không `owner` (bool): owner đã Destroy thì `(bool)owner` = false, node
            // bị coi là "không có owner" và sống mãi.
            var added = new Entry
            {
                Path = path, Lookup = lookup, Node = node, Owner = owner, Owned = !ReferenceEquals(owner, null),
            };
            entries.Add(added);
            Version++;
            Added?.Invoke(added);
            return node;
        }

        /// Đặt (hoặc gỡ, <paramref name="get"/> null) tóm tắt của nhóm ở <paramref name="path"/> (`Cheat.Level`, không phân biệt hoa
        /// thường). Đặt lại cùng path là thay. Owner đã huỷ thì tóm tắt rụng như entry.
        internal static void SetSummary(Object owner, string path, Func<string> get)
        {
            if (HubBuild.Disabled || string.IsNullOrEmpty(path)) return;
            var lookup = path.Trim('.').ToLowerInvariant();
            summaries.RemoveAll(item => item.Lookup == lookup || !item.Alive);
            if (get == null) return;
            summaries.Add(new Summary { Lookup = lookup, Get = get, Owner = owner, Owned = !ReferenceEquals(owner, null) });
        }

        /// Tóm tắt của nhóm ở <paramref name="path"/>: chữ của game (chưa Escape), null khi không có, rỗng, owner đã huỷ, hoặc getter
        /// ném (log một lần mỗi tóm tắt).
        internal static string SummaryOf(string path)
        {
            if (string.IsNullOrEmpty(path) || summaries.Count == 0) return null;
            var lookup = path.ToLowerInvariant();
            foreach (var item in summaries)
            {
                if (item.Lookup != lookup || !item.Alive) continue;
                try
                {
                    var text = item.Get();
                    return string.IsNullOrEmpty(text) ? null : text;
                }
                catch (Exception exception)
                {
                    if (!item.Failed)
                    {
                        item.Failed = true;
                        UnityEngine.Debug.LogWarning($"[DebugHub] GroupSummary của '{path}' ném: {exception.Unwrap().Message}");
                    }
                    return null;
                }
            }
            return null;
        }

        /// Gỡ các entry khớp điều kiện, đánh dấu Detached và báo Removed. Không có entry nào khớp thì không cấp phát gì.
        private static void Prune(Predicate<Entry> match)
        {
            List<Entry> gone = null;
            for (var i = entries.Count - 1; i >= 0; i--)
            {
                if (!match(entries[i])) continue;
                (gone ??= new List<Entry>()).Add(entries[i]);
                entries.RemoveAt(i);
            }
            if (gone == null) return;
            Version++;
            foreach (var entry in gone)
            {
                entry.Detached = true;
                Removed?.Invoke(entry);
            }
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
            Prune(entry => entry.Node == node);
            // Bỏ luôn args đã lưu: node bị gỡ tay (DebugHub.Remove, hoặc TearDown của test) coi như
            // xong hẳn — không để lại default rác cho một node KHÁC lỡ đăng ký cùng path sau này.
            // Khác với path "owner chết", path đó không qua đây (chỉ lọc entry chết trong Register/All)
            // nên chuyện "giữ giá trị đã gõ qua reload scene" ở Defaults() không bị ảnh hưởng.
            if (node.Key != null) argsByKey.Remove(node.Key);
            // …và cho lần đăng ký sau ở cùng path đọc lại đối số đã lưu qua phiên, thay vì `.Defaults()` tới hết phiên.
            LastArgs.Forget(node.Key);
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
            // Giá trị và lỗi là chữ của game, đi vào dòng kết quả cạnh markup của hub: LogText.Inert.
            if (values == null || values.Length == 0)
            {
                try { message = LogText.Inert(DebugValues.ToText(value.Get())); }
                catch (Exception exception)
                {
                    message = LogText.Inert(exception.Unwrap().Message);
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
        ///
        /// Chữ log và exception là của game: LogText.Inert để `<color>`, `<size=0>`… trong đó hiện nguyên chữ, không đổi
        /// màu hay giấu dòng kết quả. Chỉ tag tô lỗi là của hub.
        private static bool Capture(Action run, out string message)
        {
            var captured = new StringBuilder();
            Application.LogCallback capture = (condition, _, type) =>
            {
                if (captured.Length > 0) captured.Append('\n');
                var text = LogText.Inert(condition);
                if (type == LogType.Log || type == LogType.Warning) captured.Append(text);
                else captured.Append("<color=").Append(Palette.BAD).Append('>').Append(text).Append("</color>");
            };

            Exception failure = null;
            Application.logMessageReceived += capture;
            try { run(); }
            catch (Exception exception) { failure = exception.Unwrap(); }
            finally { Application.logMessageReceived -= capture; }

            if (failure != null)
            {
                UnityEngine.Debug.LogException(failure);
                message = LogText.Inert(failure.Message);
                return false;
            }
            message = captured.ToString();
            return true;
        }

        /// Chạy bằng một dòng lệnh: "level.goto 5" — đường của DebugHub.Execute (code game, test). Tách tham số
        /// bằng DebugValues.SplitArguments nên quote xử lý y như ô nhập tham số.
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

            return RunEntry(entry, values, out message);
        }

        /// Một đường chạy duy nhất cho node đã đăng ký — panel, Gần đây và Execute đều qua đây nên luật ghi vào
        /// Gần đây chỉ có một bản: ActionNode chạy xong là ghi (kể cả 0 tham số), ValueNode chỉ ghi khi gán, đọc
        /// thì không (xem <see cref="Record"/>). <paramref name="user"/>: người dùng bấm trong hub (CommandsPage.RunNow), không phải
        /// `DebugHub.Execute` từ code — vạch của nó là đích nút Log (LogRecorder.LastMark).
        internal static bool RunEntry(Entry entry, string[] values, out string message, bool user = false)
        {
            // Trang Params/Xác nhận giữ entry qua lần đóng panel; owner bị Destroy (đổi scene) trong lúc
            // đó thì delegate trỏ vào object đã chết — ném MissingReference, hoặc tệ hơn, ghi vào state
            // của scope cũ rồi báo thành công.
            if (!entry.Alive)
            {
                message = "command đã bị gỡ (owner không còn).";
                return false;
            }
            // Gỡ tay (DebugHub.Remove) khi node không có owner: Alive vẫn true, chỉ Detached nói được là nó đã rụng.
            if (entry.Detached)
            {
                message = "command đã bị gỡ.";
                return false;
            }
            // Vạch trong trang log: log nào in ra sau thao tác nào. Cùng luật với Record bên dưới — đọc một
            // ValueNode không phải thao tác.
            if (entry.Node is ActionNode || values.Length > 0)
                LogRecorder.Mark(values.Length == 0 ? entry.Path : $"{entry.Path} {string.Join(" ", values)}", user);
            var ok = Run(entry.Node, values, out message);
            if (ok && (entry.Node is ActionNode || values.Length > 0)) Record(entry, values);
            return ok;
        }

        /// Tách khỏi Execute: hỏi "dòng lệnh này là node nào" (để biết nó có Confirms() không) mà **không** chạy nó.
        internal static bool Find(string line, out Entry found)
        {
            found = null;
            var values = ArgumentsOf(line);
            return values != null && Find(PathOf(line), values.Length, out found);
        }

        /// Node đăng ký ở path này nhận được chừng này đối số. Gần đây tra theo path và số đối số đã lưu riêng, không
        /// tách lại một dòng lệnh.
        internal static bool Find(string path, int argumentCount, out Entry found)
        {
            found = null;
            if (string.IsNullOrEmpty(path)) return false;
            var lookup = path.ToLowerInvariant();
            foreach (var entry in All)
            {
                if (entry.Lookup != lookup) continue;
                if (entry.Node is ActionNode action && action.Parameters.Length != argumentCount) continue;
                if (entry.Node is ValueNode && argumentCount > 1) continue;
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

        /// Ghi giá trị **hiện tại** của một ValueNode đăng ký vào Gần đây, như một lần gán. Row số bấm −/+ liên tục: panel gọi
        /// cái này một lần sau khi người dùng dừng, không phải mỗi bước. Node không đăng ký (reflection) thì không có path nên bỏ qua.
        internal static void RecordAssignment(ValueNode node)
        {
            foreach (var entry in All)
            {
                if (entry.Node != node) continue;
                string text;
                try { text = DebugValues.ToText(node.Get()); }
                catch (Exception) { return; }
                Record(entry, new[] { text });
                return;
            }
        }

        /// Ghi vào Gần đây. Encode từ **giá trị đã parse sau khi chạy thành công** (có `$var`), không nối thô chuỗi
        /// nhập. Không ghi:
        /// - công tắc bool: bật/tắt ngay trên dòng của nó, một mục Gần đây chỉ đẩy lệnh khác ra khỏi danh sách;
        /// - đối số không có biểu diễn độc lập với phiên (reference Unity): chạy lại sẽ ra object khác hoặc lỗi.
        /// Mục cũ giữ nguyên trong cả hai trường hợp.
        private static void Record(Entry entry, string[] values)
        {
            if (entry.Node is ValueNode value && value.Declared == typeof(bool)) return;
            if (TryEncode(entry.Node, values, out var encoded)) Recents.Record(entry.Path, encoded, entry.Node is ValueNode);
        }

        /// Đối số (chữ như ô nhập, có thể là `$var`) thành phần đối số của một dòng lệnh chạy lại được về sau: parse theo kiểu
        /// tham số rồi mã hoá lại bằng DebugValues.TryToArgument. false khi một đối số không parse được hoặc không có biểu diễn
        /// độc lập với phiên (reference Unity). Gần đây và ghim cùng dùng.
        internal static bool TryEncode(DebugNode node, string[] values, out string encoded)
        {
            encoded = null;
            Type[] types;
            if (node is ActionNode action) types = Array.ConvertAll(action.Parameters, p => p.Type);
            else if (node is ValueNode valueNode) types = new[] { valueNode.Declared };
            else return false;
            values ??= Array.Empty<string>();
            if (values.Length > types.Length) return false;
            var text = new StringBuilder();
            for (var i = 0; i < values.Length; i++)
            {
                if (!DebugValues.TryParse(values[i], types[i], out var parsed, out _, allowVars: true)) return false;
                if (!DebugValues.TryToArgument(parsed, types[i], out var argument)) return false;
                if (i > 0) text.Append(' ');
                text.Append(argument);
            }
            encoded = text.ToString();
            return true;
        }

        #endregion
    }
}
