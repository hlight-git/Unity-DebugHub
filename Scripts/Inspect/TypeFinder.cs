using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Tên → Type. **Không có index toàn cục**: dựng nó trên project này mất 4142 ms và 135.358
    /// key, mà bộ chọn ở BrowsePage đã thu hẹp phạm vi theo từng bước nên không ai cần tra cả
    /// domain nữa.
    ///
    /// `Find` với full name là một tra cứu hash bên trong từng assembly (`Assembly.GetType`), không
    /// phải quét — 496 lần tra cứu vẫn là micro-giây. Chỉ tên ngắn (không có dấu '.') mới phải quét,
    /// và kết quả được cache theo tên.
    internal static class TypeFinder
    {
        private static readonly Dictionary<string, Type> resolved = new(StringComparer.Ordinal);

        /// Khoá bằng lock: Suggester gọi Search (→ TypesOf) từ thread nền trong lúc main thread gọi Find.
        private static readonly Dictionary<Assembly, Type[]> typesOf = new();

        /// Số lần Find phải quét type của mọi assembly (tên ngắn chưa có trong cache). Test đọc: full name là tra cứu, không quét.
        internal static int ShortNameScans { get; private set; }

        public static Type Find(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (resolved.TryGetValue(name, out var cached)) return cached;

            var found = Resolve(name);
            resolved[name] = found;
            return found;
        }

        private static Type Resolve(string name)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var direct = assembly.GetType(name, false);
                if (direct != null) return direct;
            }

            // Tên ngắn: không tra cứu được, phải quét. Chỉ xảy ra với address gõ tay — address do
            // BrowsePage sinh ra luôn mang full name.
            if (name.IndexOf('.') >= 0) return null;

            ShortNameScans++;
            Type match = null;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                foreach (var type in TypesOf(assembly))
                {
                    if (type.Name != name) continue;
                    if (match != null && match != type) return null;   // trùng tên ngắn ở hai namespace
                    match = type;
                }
            }
            return match;
        }

        /// Assembly khớp chữ gõ, khớp rõ nhất trước (SearchRank); chưa gõ gì thì mọi assembly theo chữ cái. 496 cái, micro-giây — đây
        /// là bước đầu của bộ chọn.
        public static IReadOnlyList<Assembly> Assemblies(string fragment)
        {
            var tokens = SearchRank.Tokens(fragment);
            // GetName() dựng AssemblyName mới mỗi lần gọi — lấy tên một lần, không gọi trong comparer.
            var found = new List<(int Score, string Name, Assembly Assembly)>();
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var name = assembly.GetName().Name;
                var score = SearchRank.Score(name, tokens, name);
                if (score == SearchRank.NONE) continue;
                found.Add((score, name, assembly));
            }
            if (tokens.Length == 0) found.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            else found.Sort((a, b) => SearchRank.Compare(a.Score, a.Name, b.Score, b.Name));
            return found.ConvertAll(entry => entry.Assembly);
        }

        public const int SEARCH_LIMIT = 200;
        public const int SEARCH_ALL_LIMIT = 100;

        /// Type trong **một** assembly khớp chữ gõ: N cái khớp rõ nhất (SearchRank — tên ngắn, không phải full name, là thứ được so;
        /// namespace chỉ là ngữ cảnh). Một assembly của game có vài trăm–vài nghìn type, dưới một mili-giây.
        public static IReadOnlyList<Type> Search(Assembly assembly, string fragment, int limit = SEARCH_LIMIT)
        {
            var tokens = SearchRank.Tokens(fragment);
            var found = new TopByScore(limit);
            foreach (var type in TypesOf(assembly)) Offer(found, type, tokens);
            return found.ToList();
        }

        /// Mọi type mở được của một assembly, theo tên ngắn (không phân biệt hoa thường) — danh sách của trang assembly khi chưa gõ gì.
        /// Nhớ theo assembly: type không đổi lúc chạy.
        public static IReadOnlyList<Type> Listed(Assembly assembly)
        {
            lock (listed)
            {
                if (listed.TryGetValue(assembly, out var cached)) return cached;
                var types = new List<Type>();
                foreach (var type in TypesOf(assembly))
                    if (Browsable(type)) types.Add(type);
                types.Sort((a, b) =>
                {
                    var byName = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                    return byName != 0 ? byName : string.CompareOrdinal(a.FullName, b.FullName);
                });
                listed[assembly] = types;
                return types;
            }
        }

        private static readonly Dictionary<Assembly, List<Type>> listed = new();

        /// Tìm type trên **mọi** assembly. Đắt (80k type) nên chỉ gọi từ worker của Suggester, và có
        /// trần kết quả. Đây là đường cho trường hợp thường gặp nhất: biết tên type, không biết nó nằm ở
        /// assembly nào — `RootScope` ở `Assembly-CSharp` chứ không phải ở "Harvest", `Application` ở
        /// `UnityEngine.CoreModule` chứ không phải ở `UnityEngine` (assembly đó chỉ chuyển tiếp type,
        /// `GetTypes()` không trả chúng).
        public static IReadOnlyList<Type> SearchAll(string fragment, int limit = SEARCH_ALL_LIMIT)
        {
            var tokens = SearchRank.Tokens(fragment);
            if (tokens.Length == 0) return new List<Type>();

            // Giữ N cái tốt nhất trong lúc quét, không gom hết rồi sắp: chuỗi ngắn ("e") khớp gần hết 80k type.
            var found = new TopByScore(limit);
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                foreach (var type in TypesOf(assembly)) Offer(found, type, tokens);
            }
            return found.ToList();
        }

        /// Type do compiler sinh (`<>c`, `<Start>d__5`, anonymous type) đều có '<' trong tên: không ai
        /// mở chúng, và chúng chiếm chỗ trong trần kết quả.
        private static bool Browsable(Type type) => type.Name.IndexOf('<') < 0;

        private static void Offer(TopByScore found, Type type, string[] tokens)
        {
            if (!Browsable(type)) return;
            var full = type.FullName ?? type.Name;
            var score = SearchRank.Score(type.Name, tokens, full);
            if (score == SearchRank.NONE) return;
            found.Offer(score, type.Name, full, type);
        }

        /// N type tốt nhất đã gặp (SearchRank.Compare, rồi full name cho hai type trùng tên ngắn), giữ sẵn thứ tự. Cái mới không hơn
        /// cái cuối khi đã đủ N thì bỏ ngay, không chèn.
        private sealed class TopByScore
        {
            private readonly int limit;
            private readonly List<(int Score, string Name, string Full, Type Type)> items = new();

            internal TopByScore(int limit) => this.limit = Math.Max(0, limit);

            private static int Order((int Score, string Name, string Full, Type Type) a, (int Score, string Name, string Full, Type Type) b)
            {
                var order = SearchRank.Compare(a.Score, a.Name, b.Score, b.Name);
                return order != 0 ? order : string.CompareOrdinal(a.Full, b.Full);
            }

            internal void Offer(int score, string name, string full, Type type)
            {
                if (limit == 0) return;
                var item = (score, name, full, type);
                var count = items.Count;
                if (count == limit && Order(item, items[count - 1]) >= 0) return;
                // Chỗ chèn sau mọi cái bằng nó: hai type trùng hết (hai assembly) giữ thứ tự gặp.
                int low = 0, high = count;
                while (low < high)
                {
                    var middle = (low + high) / 2;
                    if (Order(items[middle], item) <= 0) low = middle + 1;
                    else high = middle;
                }
                items.Insert(low, item);
                if (items.Count > limit) items.RemoveAt(limit);
            }

            internal List<Type> ToList() => items.ConvertAll(item => item.Type);
        }

        /// Ranh giới root/step của address: lấy **prefix dài nhất** phân giải được thành một
        /// type, phần còn lại là step. `Game.Board.Slots` với type `Game.Board` → root `Game.Board`,
        /// rest `Slots`. Tra cứu xác định nên không còn trường hợp mơ hồ.
        public static Type LongestPrefix(string path, out string rest)
        {
            rest = string.Empty;
            if (string.IsNullOrEmpty(path)) return null;

            var cut = path.Length;
            while (cut > 0)
            {
                var candidate = path.Substring(0, cut);
                var type = Find(candidate);
                if (type != null)
                {
                    rest = cut < path.Length ? path.Substring(cut + 1) : string.Empty;
                    return type;
                }
                cut = candidate.LastIndexOf('.');
            }
            return null;
        }

        /// Cache theo assembly: một assembly hỏng không được làm chết cả bộ chọn.
        internal static Type[] TypesOf(Assembly assembly)
        {
            lock (typesOf)
            {
                if (typesOf.TryGetValue(assembly, out var cached)) return cached;

                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException exception) { types = Array.FindAll(exception.Types, t => t != null); }
                catch (Exception) { types = Array.Empty<Type>(); }

                typesOf[assembly] = types;
                return types;
            }
        }
    }
}
