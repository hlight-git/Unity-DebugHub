using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Nguồn node thứ hai, cạnh DebugRegistry: member của một object thật, sinh lúc mở trang.
    internal static class Reflect
    {
        public const int ELEMENT_LIMIT = 100;

        /// Đầu Key của node method do reflection sinh (<see cref="ActionFor"/>).
        private const string METHOD_KEY = "reflect:";

        /// Node là method do bộ Duyệt sinh (không phải lệnh đăng ký, không phải ô của form / trang dựng sẵn).
        internal static bool IsMethodNode(DebugNode node) =>
            node is ActionNode && node.Key != null && node.Key.StartsWith(METHOD_KEY, StringComparison.Ordinal);

        private const BindingFlags ALL = BindingFlags.Static | BindingFlags.Instance |
                                         BindingFlags.NonPublic | BindingFlags.Public |
                                         BindingFlags.DeclaredOnly;

        /// Collection thuần: mở ra là danh sách phần tử (mảng, List, Dictionary, HashSet, Queue…).
        public static bool IsCollection(object value) => value is ICollection || value != null && IsGenericCollection(value.GetType());

        /// Thứ chỉ implement IEnumerable — Transform duyệt con, Animation duyệt state, class tự viết — là
        /// object có member thật: mở ra trang member, phần tử nằm ở một row riêng.
        public static bool IsEnumerable(object value) => value is IEnumerable && value is not string;

        private static bool IsGenericCollection(Type type)
        {
            foreach (var contract in type.GetInterfaces())
            {
                if (contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(ICollection<>)) return true;
            }
            return false;
        }

        /// Hiện **hết** field và property dùng được, đi hết chuỗi kế thừa, public lẫn private, instance
        /// lẫn static. Ghi được thì node có Set, không thì Set = null và renderer ra dòng read-only.
        ///
        /// Mỗi lớp khai báo một dòng tiêu đề. Đây là cách giải phần ồn còn lại **mà không giấu gì**:
        /// `RootScope` có ~20 member đến từ MonoBehaviour/Component/Object, chúng dùng được thật
        /// (`enabled`, `name`, `tag`) nên không có cớ để lọc — nhưng gom vào một khối có tên thì mắt bỏ
        /// qua cả khối trong một nhịp.
        ///
        /// Lý do đi hết chuỗi kế thừa: `Harvest.Data.ProfileEntry` không khai một member nào (tất cả ở
        /// `DataEntry<T>`), luật cũ "chỉ lớp cuối" mở nó ra là một trang trống.
        public static IEnumerable<DebugNode> Members(Cursor cursor, string address)
        {
            var type = cursor.Value?.GetType() ?? cursor.Declared;
            var staticOnly = cursor.Value == null;
            var seen = new HashSet<string>(StringComparer.Ordinal);

            for (var level = type; level != null && level != typeof(object); level = level.BaseType)
            {
                var rows = new List<DebugNode>();

                foreach (var field in level.GetFields(ALL))
                {
                    if (Skip(field) || staticOnly && !field.IsStatic || !seen.Add(field.Name)) continue;
                    rows.Add(ValueFor(cursor, address, field.Name, field.FieldType));
                }
                foreach (var property in level.GetProperties(ALL))
                {
                    if (Skip(property) || property.GetIndexParameters().Length > 0) continue;
                    if (staticOnly && !IsStatic(property)) continue;
                    if (!seen.Add(property.Name)) continue;
                    rows.Add(ValueFor(cursor, address, property.Name, property.PropertyType));
                }

                // Lớp không có gì để hiện thì không có tiêu đề rỗng.
                if (rows.Count == 0) continue;

                yield return Node.Text(level == type ? level.Name : $"lớp cha {level.Name}", TextStyle.Note);
                foreach (var row in rows) yield return row;
            }
        }

        /// Method tách khỏi danh sách giá trị: `RootScope` có ~200, `Transform` ~300 — trộn chung thì
        /// mấy chục dòng giá trị chìm mất. Trang member có một row `Method  N ›` mở sang đây.
        public static IEnumerable<DebugNode> Methods(Cursor cursor, string address)
        {
            var type = cursor.Value?.GetType() ?? cursor.Declared;
            var staticOnly = cursor.Value == null;
            var seen = new HashSet<string>(StringComparer.Ordinal);

            // Đi tới tận `object` (khác Members): ToString/GetType là method gọi được thật — khi có instance.
            for (var level = type; level != null && !(staticOnly && level == typeof(object)); level = level.BaseType)
            {
                foreach (var method in level.GetMethods(ALL))
                {
                    if (!Keep(method) || staticOnly && !method.IsStatic || !seen.Add(Signature(method))) continue;
                    yield return ActionFor(cursor, address, method);
                }
            }
        }

        /// Đếm mà **không dựng node**: bản cũ gọi Methods() rồi bỏ đi, tức dựng vài trăm ActionNode
        /// kèm DebugParameter[], GetTypeReadableName và một Awaitables.IsAwaitable mỗi cái — 7,5 ms
        /// cho mỗi lần mở một trang member, chỉ để in một con số.
        /// Nhớ theo type: metadata method **không đổi lúc chạy**, mà trang member nào cũng hỏi con
        /// số này một lần. Không cache thì mỗi lần mở một trang tốn 4,5 ms chỉ để in một con số —
        /// duyệt hết method và dựng chuỗi chữ ký cho từng cái vẫn là phần đắt, kể cả khi đã thôi
        /// dựng ActionNode.
        private static readonly Dictionary<(Type, bool), int> methodCounts = new();

        internal static void ClearCaches() => methodCounts.Clear();

        /// Số lần MethodCount phải duyệt method của một type (không có trong cache) và số ActionNode method đã dựng (ActionFor). Test
        /// đọc để kiểm hành vi "đếm không dựng node, lần sau lấy cache" thay cho đo thời gian.
        internal static int MethodCountScans { get; private set; }
        internal static int MethodNodesBuilt { get; private set; }

        public static int MethodCount(Cursor cursor)
        {
            var type = cursor.Value?.GetType() ?? cursor.Declared;
            if (type == null) return 0;
            var staticOnly = cursor.Value == null;
            if (methodCounts.TryGetValue((type, staticOnly), out var cached)) return cached;

            MethodCountScans++;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var count = 0;

            for (var level = type; level != null && !(staticOnly && level == typeof(object)); level = level.BaseType)
            {
                foreach (var method in level.GetMethods(ALL))
                {
                    if (Keep(method) && (!staticOnly || method.IsStatic) && seen.Add(Signature(method))) count++;
                }
            }

            methodCounts[(type, staticOnly)] = count;
            return count;
        }

        /// Property static: accessor nào có thì xét accessor đó (property chỉ có setter vẫn có SetMethod).
        private static bool IsStatic(PropertyInfo property) => (property.GetMethod ?? property.SetMethod)?.IsStatic == true;

        /// Chữ ký đầy đủ, không phải `Tên#số-tham-số`: `GetComponent(String)` và `GetComponent(Type)`
        /// cùng arity, dedupe theo arity là **nuốt một cái** — đo trên Transform: 327 chữ ký thật chỉ
        /// ra 268 dòng. Cái bị nuốt không có đường nào gọi tới từ UI.
        private static string Signature(MethodInfo method)
        {
            var builder = new StringBuilder(method.Name).Append('`').Append(method.GetGenericArguments().Length).Append('(');
            var parameters = method.GetParameters();
            for (var i = 0; i < parameters.Length; i++)
            {
                if (i > 0) builder.Append(',');
                builder.Append(parameters[i].ParameterType.AssemblyQualifiedName ?? parameters[i].ParameterType.ToString());
            }
            return builder.Append(')').ToString();
        }

        private static bool Keep(MethodInfo method)
        {
            if (method.IsSpecialName || Skip(method)) return false;

            // Hai cái này thừa hưởng từ object, protected, và gọi thật thì hại: Finalize chạy destructor
            // sớm, MemberwiseClone đẻ ra một bản sao nông không ai quản.
            return method.Name != "Finalize" && method.Name != "MemberwiseClone";
        }

        public static IEnumerable<DebugNode> Elements(Cursor cursor, string address)
        {
            if (cursor.Value is IDictionary map)
            {
                var shown = 0;
                foreach (DictionaryEntry pair in map)
                {
                    if (shown++ >= ELEMENT_LIMIT) break;
                    var key = DebugValues.ToText(pair.Key);
                    // Nhãn là khoá của game (`"<size=400>x"` là phóng to cả row): qua Escape. Address giữ khoá gốc.
                    yield return Element(cursor, address, $"\"{key}\"", LogText.Escape(key), pair.Value);
                }
                if (map.Count > ELEMENT_LIMIT) yield return Rest(map.Count - ELEMENT_LIMIT);
                yield break;
            }

            // Mảng nhiều chiều cũng là IList nhưng list[i] ném — để nó rơi xuống nhánh IEnumerable.
            if (cursor.Value is IList list && cursor.Value is not Array { Rank: > 1 })
            {
                for (var i = 0; i < list.Count && i < ELEMENT_LIMIT; i++)
                    yield return Element(cursor, address, i.ToString(), $"[{i}]", list[i]);
                if (list.Count > ELEMENT_LIMIT) yield return Rest(list.Count - ELEMENT_LIMIT);
                yield break;
            }

            // IEnumerable thường: không index được nên phần tử không có address (không watch được),
            // và phải cắt — nguồn tự sinh vô hạn là chuyện có thật.
            var index = 0;
            var overflow = false;
            foreach (var item in (IEnumerable)cursor.Value)
            {
                if (index >= ELEMENT_LIMIT) { overflow = true; break; }
                var captured = item;
                // Element chứ không phải Node.Value<object>: Declared = object thì renderer cho mỗi số
                // trong HashSet<int> là một row nav phải bấm vào mới thấy. Address null — không index
                // được nên không ghim được.
                yield return Element(cursor, null, null, $"[{index++}]", captured);
            }
            if (overflow) yield return Node.Text("còn nữa — cắt ở 100 phần tử.", TextStyle.Note);
        }

        private static DebugNode Rest(int count) => Node.Text($"còn {count} phần tử nữa.", TextStyle.Note);

        /// Ghi luôn qua **address** (resolve lại ngay trước khi ghi) nên không bao giờ ghi vào bản copy cũ.
        private static ValueNode ValueFor(Cursor parent, string address, string name, Type declared)
        {
            var childAddress = address == null ? null : Address.Member(address, name);
            var node = new ValueNode
            {
                Label = name,
                Declared = declared,
                Address = childAddress,
                Dismiss = DismissMode.Stay,
            };

            // Lỗi phải nổi lên, không được nuốt: `Get` nuốt lỗi thì row hiện `null` cho một
            // property đang ném, và `Set` nuốt lỗi thì người dùng tưởng đã ghi xong. Renderer bắt
            // exception của Get để ra dòng lỗi, còn exception của Set thì DebugRegistry.Run bắt.
            if (childAddress != null)
            {
                // Lần đọc đầu (renderer dựng row ngay sau đây) đọc từ parent đã resolve cho cả trang:
                // resolve lại cả chuỗi cho từng row thì gốc `#Type[i]` là một lần quét scene mỗi row, gốc
                // `@path` là một lần gọi getter của game mỗi row. Lần đọc sau (mở trang con, copy) resolve
                // lại theo node.Address.
                var fresh = true;
                node.Get = () =>
                {
                    if (fresh)
                    {
                        fresh = false;
                        return Read(parent, name);
                    }
                    if (!Address.TryResolve(node.Address, out var resolved, out var error)) throw new Exception(error);
                    return resolved.Value;
                };
                node.Set = Writable(parent, name)
                    ? value =>
                    {
                        if (!Address.TryWrite(node.Address, value, out var error)) throw new Exception(error);
                    }
                    : null;
                return node;
            }

            // Không có address (con của một FolderNode do game dựng): đọc/ghi thẳng trên cursor này.
            var snapshot = parent;
            node.Get = () => Read(snapshot, name);
            node.Set = Writable(parent, name) ? value => Write(snapshot, name, value) : null;
            return node;
        }

        private static ActionNode ActionFor(Cursor parent, string address, MethodInfo method)
        {
            MethodNodesBuilt++;
            var parameters = method.GetParameters();
            var descriptors = new DebugParameter[parameters.Length];
            for (var i = 0; i < parameters.Length; i++)
                descriptors[i] = new DebugParameter(parameters[i].Name, parameters[i].ParameterType);

            var source = parent.Value;
            // Key ổn định qua các lần rebuild: ParamsPage giữ giá trị đã nhập ở DebugRegistry.ArgsByKey
            // theo Key này (không phải trong closure), nên thiếu nó thì chọn xong một tham số, back
            // ra rồi vào lại là mất — xem doc comment của DebugNode.Key. Ưu tiên address (định danh
            // đúng instance/static root đang đứng); không có address (con của FolderNode do game
            // dựng) thì lùi về FullName của type, đủ ổn định cho case đó.
            var owner = address ?? (parent.Value?.GetType() ?? parent.Declared)?.FullName;
            var awaitable = Awaitables.IsAwaitable(method.ReturnType);
            // Dựng node **trước** rồi mới gán Invoke: cờ chờ tra theo node.Key, mà object initializer
            // không tự tham chiếu được chính cái nó đang khởi tạo.
            var node = new ActionNode
            {
                // Nhãn kèm kiểu tham số: hai overload cùng tên phải phân biệt được bằng mắt.
                Label = parameters.Length == 0
                    ? method.Name
                    : $"{method.Name}({string.Join(", ", Array.ConvertAll(parameters, p => p.ParameterType.Name))})",
                Description = ReturnTypeName(method.ReturnType),
                Parameters = descriptors,
                // Theo chữ ký: hai overload cùng arity phải có hai ô nhớ tham số riêng.
                Key = $"{METHOD_KEY}{owner}.{Signature(method)}",
                Dismiss = DismissMode.Stay,
                Awaitable = awaitable,
            };
            // Gọi method qua bộ duyệt là để xem nó trả gì / in gì: luôn hiện dòng kết quả, không đợi cài đặt "Tất cả".
            node.showsResult = true;
            node.Invoke = args =>
            {
                var result = method.Invoke(method.IsStatic ? null : source, args);
                if (method.ReturnType == typeof(void)) return;

                // Gọi một method async rồi in "UniTask" ra màn hình là vô nghĩa — mặc định chờ.
                if (awaitable && DebugRegistry.AwaitEnabled(node))
                {
                    DebugHub.Await(result, method.Name);
                    return;
                }
                UnityEngine.Debug.Log(DebugValues.ToText(result));
            };
            return node;
        }

        private static ValueNode Element(Cursor parent, string address, string index, string label, object value)
        {
            var childAddress = address == null ? null : Address.Index(address, index);
            var snapshot = parent.Value;
            var node = new ValueNode
            {
                Label = label,
                Declared = value?.GetType() ?? typeof(object),
                Address = childAddress,
                Dismiss = DismissMode.Stay,
                Get = () => value,
            };
            // node.Address, không phải childAddress đã capture — cùng lý do với ValueFor: đổi
            // Address sau khi dựng node phải đổi luôn chỗ Set trỏ tới.
            //
            // Lỗi phải nổi lên (cùng luật với ValueFor ở trên): nuốt lỗi ở đây thì Set âm thầm
            // không ghi gì, người dùng tưởng đã ghi xong.
            node.Set = snapshot is IList && childAddress != null
                ? v =>
                {
                    if (!Address.TryWrite(node.Address, v, out var error)) throw new Exception(error);
                }
                : null;
            return node;
        }

        /// Những thứ **không dùng được**, khác với "ít dùng":
        /// - `[Obsolete]`: 13 property của mọi Component (`rigidbody`, `camera`…) đọc là ném "deprecated";
        /// - backing field của auto-property: đúng cùng một ô nhớ với property, chỉ khác cái tên;
        /// - `m_*` của engine (`m_CachedPtr`, `m_InstanceID`): con trỏ/handle phía C++, đọc ra số vô
        ///   nghĩa và ghi vào là hỏng object. 3–4 dòng mỗi object.
        ///
        /// Field viết tay (`_playerSave`) thì **giữ**, kể cả khi có property cùng tên: không có gì bảo
        /// đảm property trả về đúng field đó.
        private static bool Skip(MemberInfo member)
        {
            if (member.IsDefined(typeof(CompilerGeneratedAttribute), false)) return true;
            if (member.IsDefined(typeof(ObsoleteAttribute), true)) return true;
            if (member.Name.Contains("k__BackingField")) return true;
            // Explicit interface member (`System.IAsyncResult.AsyncWaitHandle`): tên có '.' nên address
            // của nó không bao giờ resolve được — mở, copy, ghim đều lỗi. Cùng luật TryIndexer.
            if (member.Name.IndexOf('.') >= 0) return true;
            // Chỉ `m_*` của engine/.NET (m_CachedPtr, Int32.m_value): field của game theo quy ước `m_`
            // vẫn là dữ liệu thật.
            if (member is not FieldInfo || !member.Name.StartsWith("m_", StringComparison.Ordinal)) return false;
            var ns = member.DeclaringType?.Namespace ?? string.Empty;
            return ns.StartsWith("UnityEngine", StringComparison.Ordinal) || ns.StartsWith("System", StringComparison.Ordinal);
        }

        private static bool Writable(Cursor parent, string name) => Address.CanWrite(parent, name);

        private static object Read(Cursor parent, string name)
        {
            if (!Address.TryMember(parent, name, out var child, out var error)) throw new Exception(error);
            return child.Value;
        }

        private static void Write(Cursor parent, string name, object value)
        {
            if (!Address.TryMember(parent, name, out var child, out var error)) throw new Exception(error);
            if (!child.CanWrite) throw new Exception($"'{name}' không ghi được.");
            child.Write(value);
        }

        private static string ReturnTypeName(Type type)
        {
            return type == typeof(void) ? null : DebugValues.ReadableName(type);
        }
    }
}
