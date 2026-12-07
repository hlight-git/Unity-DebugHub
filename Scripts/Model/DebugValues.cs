using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hlight.Debug.Hub
{
    /// Parser của hub (bảng parse ở DebugValues.Parse.cs, mang từ IngameDebugConsole) cộng hai câu hỏi
    /// mà parser không tự trả lời: "kiểu này có đường parse không" và "kiểu này có editor gõ tại chỗ không".
    internal static partial class DebugValues
    {
        /// Ghi các thành phần của một giá trị vào <c>into</c> (đủ <see cref="MAX_PARTS"/> chỗ), trả số thành phần.
        private delegate int PartsWriter(object value, float[] into);

        /// Nhiều nhất bao nhiêu thành phần (Bounds / BoundsInt: 6).
        private const int MAX_PARTS = 6;

        /// Kiểu có nhiều thành phần: ToText ghép bằng dấu cách, ParseVector tách lại bằng space/phẩy. Ghi vào bộ đệm của người gọi chứ
        /// không trả mảng mới: ô màu / vector đổi giá trị mỗi nhịp Live (plan 7.5).
        private static readonly Dictionary<Type, PartsWriter> VectorParts = new()
        {
            { typeof(Vector2), (v, p) => { var x = (Vector2)v; p[0] = x.x; p[1] = x.y; return 2; } },
            { typeof(Vector3), (v, p) => { var x = (Vector3)v; p[0] = x.x; p[1] = x.y; p[2] = x.z; return 3; } },
            { typeof(Vector4), (v, p) => { var x = (Vector4)v; p[0] = x.x; p[1] = x.y; p[2] = x.z; p[3] = x.w; return 4; } },
            { typeof(Quaternion), (v, p) => { var x = (Quaternion)v; p[0] = x.x; p[1] = x.y; p[2] = x.z; p[3] = x.w; return 4; } },
            { typeof(Color), (v, p) => { var x = (Color)v; p[0] = x.r; p[1] = x.g; p[2] = x.b; p[3] = x.a; return 4; } },
            { typeof(Color32), (v, p) => { var x = (Color32)v; p[0] = x.r; p[1] = x.g; p[2] = x.b; p[3] = x.a; return 4; } },
            { typeof(Rect), (v, p) => { var x = (Rect)v; p[0] = x.x; p[1] = x.y; p[2] = x.width; p[3] = x.height; return 4; } },
            { typeof(RectInt), (v, p) => { var x = (RectInt)v; p[0] = x.x; p[1] = x.y; p[2] = x.width; p[3] = x.height; return 4; } },
            { typeof(RectOffset), (v, p) => { var x = (RectOffset)v; p[0] = x.left; p[1] = x.right; p[2] = x.top; p[3] = x.bottom; return 4; } },
            { typeof(Vector2Int), (v, p) => { var x = (Vector2Int)v; p[0] = x.x; p[1] = x.y; return 2; } },
            { typeof(Vector3Int), (v, p) => { var x = (Vector3Int)v; p[0] = x.x; p[1] = x.y; p[2] = x.z; return 3; } },
            {
                typeof(Bounds), (v, p) =>
                {
                    var x = (Bounds)v;
                    p[0] = x.center.x; p[1] = x.center.y; p[2] = x.center.z; p[3] = x.size.x; p[4] = x.size.y; p[5] = x.size.z;
                    return 6;
                }
            },
            {
                typeof(BoundsInt), (v, p) =>
                {
                    var x = (BoundsInt)v;
                    p[0] = x.position.x; p[1] = x.position.y; p[2] = x.position.z; p[3] = x.size.x; p[4] = x.size.y; p[5] = x.size.z;
                    return 6;
                }
            },
        };

        /// Bộ đệm của ToText / ParseVector (mỗi thread một bộ: ToText có thể chạy ngoài main thread — log, thread nền của bảng lệnh).
        [ThreadStatic] private static float[] partsBuffer;
        [ThreadStatic] private static char[] textBuffer;

        /// Đủ cho 6 thành phần dạng "R" (dài nhất cỡ "-1.17549435E-38", 15 ký tự) + dấu cách.
        private const int TEXT_BUFFER = 128;

        /// Kiểu có đường parse. **Không** nói giá trị nào cũng biểu diễn được (xem TryToArgument).
        public static bool CanParse(Type type)
        {
            if (type == null) return false;
            type = Nullable.GetUnderlyingType(type) ?? type;
            if (Parsers.ContainsKey(type) || type.IsEnum) return true;
            if (typeof(Component).IsAssignableFrom(type)) return true;
            var element = ElementTypeOf(type);
            return element != null && (Parsers.ContainsKey(element) || element.IsEnum ||
                                       typeof(Component).IsAssignableFrom(element));
        }

        /// Kiểu được gõ thẳng trên row. Cố ý **hẹp hơn** CanParse: GameObject/Component và
        /// array/List có parser nhưng phải mở ra xem được, không nhét cả object vào một ô text.
        public static bool IsInlineValue(Type type)
        {
            if (type == null) return false;
            type = Nullable.GetUnderlyingType(type) ?? type;
            if (type.IsEnum) return true;
            return Parsers.ContainsKey(type) && type != typeof(GameObject);
        }

        /// Dạng chữ của một giá trị, đọc được và parse lại được. InvariantCulture vì máy đặt
        /// locale dấu phẩy thập phân thì "0,5" không parse lại được.
        public static string ToText(object value)
        {
            if (value == null) return string.Empty;
            if (value is bool flag) return flag ? "true" : "false";

            if (VectorParts.TryGetValue(value.GetType(), out var write))
            {
                var parts = partsBuffer ??= new float[MAX_PARTS];
                return JoinParts(parts, write(value, parts));
            }

            if (value is float f) return f.ToString("R", CultureInfo.InvariantCulture);
            if (value is double d) return d.ToString("R", CultureInfo.InvariantCulture);
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        /// Một đối số dùng được trong dòng lệnh (Gần đây, DebugHub.Execute). Khác ToText ở hai chỗ:
        /// từ chối thứ không có biểu diễn độc lập với session, và bọc quote khi có khoảng trắng —
        /// không bọc thì Vector3 "1 2 3" bị SplitArguments tách thành ba đối số.
        public static bool TryToArgument(object value, Type declared, out string text)
        {
            text = null;
            if (value is Object) return false;                 // reference Unity: tên không phải định danh

            // null reference types round-trip as "null"
            var nullable = !declared.IsValueType;
            if (value == null && nullable)
            {
                // Với string, "null" đọc lại là chữ "null" (TryParse không coi nó là null): không có cách viết, từ chối.
                if (declared == typeof(string)) return false;
                text = "null";
                return true;
            }

            if (value != null && !CanParse(value.GetType()) && !CanParse(declared)) return false;
            if (ElementTypeOf(declared) != null && typeof(Object).IsAssignableFrom(ElementTypeOf(declared))) return false;

            var raw = ToText(value);
            // Execute đọc `$x` là biến: chuỗi thật bắt đầu bằng `$` phải lưu thành `$$x`.
            if (value is string) raw = Literal(raw);

            // Bọc quote chỉ cứu được khoảng trắng. Chuỗi chứa chính dấu `"`, xuống dòng hay tab thì
            // SplitArguments không tách lại đúng, mà nó không có escape — từ chối hẳn còn
            // hơn lưu một dòng lệnh chạy ra giá trị khác.
            foreach (var bad in new[] { '"', '\n', '\r', '\t' })
            {
                if (raw.IndexOf(bad) >= 0) return false;
            }

            text = NeedsQuotes(raw, value is string || value is char) ? $"\"{raw}\"" : raw;
            return true;
        }

        /// SplitArguments tách theo dấu cách, bỏ khoảng trắng đầu, coi `" ' ( [ {` đầu đối số là vỏ (bóc đi) và bỏ `,` cuối.
        /// Chữ thật có những thứ đó phải bọc nháy kép, không thì chạy lại từ Gần đây / ghim ra giá trị khác (`[boss]` → `boss`).
        /// Chỉ áp phần vỏ cho chữ: list, vector dùng chính vỏ đó làm cú pháp.
        private static bool NeedsQuotes(string raw, bool text)
        {
            if (raw.Length == 0 || raw.IndexOf(' ') >= 0 || char.IsWhiteSpace(raw[0])) return true;
            return text && (IndexOfDelimiterGroup(raw[0]) >= 0 || raw[raw.Length - 1] == ',');
        }

        /// Chuỗi thật đưa qua TryParse(allowVars: true): `$` đầu chuỗi là biến nên viết `$$`. Ô nhập tại chỗ và Node.Choice
        /// không nhận biến (ô kiểm bằng allowVars: false) mà vẫn chạy qua DebugRegistry.Run.
        internal static string Literal(string text) => text.StartsWith("$") ? "$" + text : text;

        /// Parse một ô nhập. Trả false kèm lý do đọc được — ô nhập tô đỏ bằng chính cái này.
        ///
        /// allowVars = true chỉ ở page nhập tham số, page Gán và Execute. **Không** bật cho ô nhập
        /// tại chỗ của kiểu số: bật là mất bàn phím số trên điện thoại, đổi lấy một khả năng vô
        /// nghĩa (biến chứa số quy về đúng con số đó). `$$` = một dấu `$` thật, không phải biến.
        public static bool TryParse(string text, Type declared, out object value, out string error,
            bool allowVars = false)
        {
            value = null;
            error = null;
            if (declared == null)
            {
                error = "Không biết kiểu của giá trị này.";
                return false;
            }

            if (allowVars && text != null && text.StartsWith("$$")) text = text.Substring(1);
            else if (allowVars && !string.IsNullOrEmpty(text) && text.StartsWith("$"))
            {
                var name = text.Substring(1);
                if (!Vars.TryGet(name, out var bound))
                {
                    error = $"Biến '{name}' chưa được gán.";
                    return false;
                }
                if (bound is Object unityObject && !unityObject)
                {
                    error = $"Biến '{name}' trỏ vào object đã destroy.";
                    return false;
                }
                if (bound != null && !declared.IsInstanceOfType(bound))
                {
                    error = $"Biến '{name}' là {bound.GetType().Name}, không gán được vào {declared.Name}.";
                    return false;
                }
                value = bound;
                return true;
            }

            // int?/bool?…: rỗng hoặc "null" là null, còn lại parse theo kiểu bên trong.
            var underlying = Nullable.GetUnderlyingType(declared);
            if (underlying != null)
            {
                if (string.IsNullOrEmpty(text) || text == "null") return true;
                declared = underlying;
            }

            var nullable = !declared.IsValueType;
            if (nullable && declared != typeof(string) && text == "null") return true;

            if (!ParseArgument(text, declared, out value))
            {
                error = $"'{LogText.Inert(text)}' không phải {ReadableName(declared)}";
                return false;
            }

            // ParseGameObject/ParseComponent trả true kể cả khi Find không thấy gì.
            // Im lặng nhận null ở đây là ghi null vào field mà người dùng tưởng đã tìm thấy object.
            if (value == null && typeof(Object).IsAssignableFrom(declared))
            {
                error = $"Không tìm thấy object tên '{LogText.Inert(text)}'. Gõ 'null' nếu thật sự muốn xoá tham chiếu.";
                return false;
            }
            return true;
        }

        /// Tên kiểu đọc được: `SceneScope&lt;HomeSceneRoot&gt;` chứ không phải `SceneScope`1` — dạng
        /// backtick-arity của CLR không nói cho ai biết cái gì.
        public static string TypeName(Type type)
        {
            if (type == null) return string.Empty;
            if (!type.IsGenericType) return type.Name;

            var name = type.Name;
            var tick = name.IndexOf('`');
            if (tick >= 0) name = name.Substring(0, tick);
            return $"{name}<{string.Join(", ", Array.ConvertAll(type.GetGenericArguments(), TypeName))}>";
        }

        /// Giá trị khởi tạo parse được, để mở page nhập liệu ra là bấm Run được luôn. int? → rỗng (null).
        public static string DefaultValueFor(Type type)
        {
            if (type == null || Nullable.GetUnderlyingType(type) != null) return string.Empty;
            if (type == typeof(bool)) return "false";
            if (type.IsEnum)
            {
                var names = Enum.GetNames(type);
                return names.Length > 0 ? names[0] : "0";
            }
            if (type == typeof(string) || type == typeof(char)) return string.Empty;

            // Chỉ dựng instance cho kiểu trong VectorParts: Activator.CreateInstance(GameObject) thật sự
            // tạo một GameObject rỗng trong scene, còn Component/interface/abstract thì ném.
            if (VectorParts.ContainsKey(type))
                return ToText(Activator.CreateInstance(type));

            if (type.IsPrimitive || type == typeof(decimal)) return "0";
            return string.Empty;
        }

        /// Các thành phần dạng "R" (InvariantCulture) nối bằng dấu cách — đúng chữ của `string.Join(" ", part.ToString("R"))`, mà chỉ
        /// cấp phát chuỗi kết quả: TryFormat ghi thẳng vào bộ đệm.
        private static string JoinParts(float[] parts, int count)
        {
            var buffer = textBuffer ??= new char[TEXT_BUFFER];
            var span = buffer.AsSpan();
            var length = 0;
            for (var i = 0; i < count; i++)
            {
                if (i > 0) span[length++] = ' ';
                if (!parts[i].TryFormat(span.Slice(length), out var written, "R", CultureInfo.InvariantCulture))
                    return JoinPartsSlow(parts, count);
                length += written;
            }
            return new string(buffer, 0, length);
        }

        /// Đường cũ, phòng TryFormat không vừa bộ đệm.
        private static string JoinPartsSlow(float[] parts, int count)
        {
            var texts = new string[count];
            for (var i = 0; i < count; i++) texts[i] = parts[i].ToString("R", CultureInfo.InvariantCulture);
            return string.Join(" ", texts);
        }

        private static Type ElementTypeOf(Type type)
        {
            if (type == null) return null;
            if (type.IsArray) return type.GetElementType();
            return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)
                ? type.GetGenericArguments()[0]
                : null;
        }
    }
}
