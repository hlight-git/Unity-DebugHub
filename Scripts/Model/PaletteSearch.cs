using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Hlight.Debug.Hub
{
    /// Lệnh của chính hub trong bảng lệnh (mở Log, đổi mật độ, copy bộ ghim…). Không phải node đăng ký: không vào Gần đây,
    /// không ghim được.
    internal sealed class HubCommand
    {
        internal readonly string Name;
        internal readonly Action Run;

        /// Chữ phụ bên phải (vd. "đang dùng"); null = không có.
        internal readonly Func<string> Detail;

        internal HubCommand(string name, Action run, Func<string> detail = null)
        {
            Name = name;
            Run = run;
            Detail = detail;
        }
    }

    /// Một dòng của bảng lệnh: một lệnh đăng ký (kèm đối số gõ sau tên, hoặc của mục Gần đây / ghim) hoặc một lệnh của hub.
    internal sealed class PaletteItem
    {
        /// Nhóm của ô trống ("Gần đây", "Đã ghim"); null khi đang gõ.
        internal string Group;

        /// Lệnh đăng ký; null với lệnh của hub.
        internal DebugRegistry.Entry Entry;
        internal HubCommand Hub;

        /// Tên lá (segment cuối của path) hoặc tên lệnh hub.
        internal string Name;

        /// Nhóm của lệnh (`Cheat › Coin`), null khi không có nhóm.
        internal string Category;

        /// Đối số dạng chữ như ô nhập (chạy qua DebugRegistry). null = không gõ đối số.
        internal string[] Values;

        /// Đối số đã mã hoá của mục Gần đây / ghim (ghim lại đúng dòng đó). null = mã hoá từ <see cref="Values"/> khi cần.
        internal string Arguments;

        internal float Score;

        /// Vị trí các chữ khớp trong <see cref="Name"/>, để tô.
        internal int[] Marks = Array.Empty<int>();

        /// Thứ tự gốc (đăng ký / Gần đây / ghim): điểm bằng nhau thì giữ thứ tự này.
        internal int Order;

        internal bool HasValues => Values != null && Values.Length > 0;
    }

    /// Phần thuần của bảng lệnh: bỏ dấu, tìm mờ, tách đối số, xếp hạng. Không đụng UI — test gọi thẳng.
    internal static class PaletteSearch
    {
        internal const string RECENT_GROUP = "Gần đây";
        internal const string PINS_GROUP = "Đã ghim";

        /// Số dòng tối đa của kết quả (bảng hiện chừng 9, phần còn lại cuộn).
        internal const int MAX_RESULTS = 30;

        /// Điểm: chữ khớp ở đầu từ, chữ khớp thường, khớp liền chữ trước, phạt theo độ trải.
        private const float WORD_START = 8f;
        private const float LETTER = 1f;
        private const float CONTIGUOUS = 4f;
        private const float SPREAD = 0.05f;

        /// Khớp qua `nhóm tên` thay vì tên lá: thấp hơn một chút.
        private const float CATEGORY_PENALTY = 3f;

        /// Có đối số hợp lệ sau tên: cách tách này đúng hơn cách coi cả dòng là tên.
        private const float ARGUMENT_BONUS = 6f;

        /// Lệnh vừa chạy được cộng chút điểm, giảm dần theo vị trí trong Gần đây.
        private const float RECENT_BONUS = 3f;
        private const float RECENT_DECAY = 0.3f;

        /// Lệnh hub thấp hơn lệnh của game cùng điểm khớp.
        private const float HUB_PENALTY = 1f;

        /// Tên lá **đúng bằng** chữ gõ (bỏ dấu, hoa thường, khoảng trắng) lên đầu; tên lá **bắt đầu bằng** chữ gõ trên khớp giữa từ.
        /// Đủ lớn hơn mọi chênh lệch điểm chữ ở cùng một chữ gõ: `coin` ra `Coin` trước `+100 Coin`, `Coins` trước `Add Coin`.
        private const float EXACT_BONUS = 30f;
        private const float PREFIX_BONUS = 10f;

        private static readonly Dictionary<char, char> folded = new();

        #region Fold

        /// Chữ để so: thường, bỏ dấu tiếng Việt (tách dấu kết hợp rồi bỏ; đ → d). Mỗi ký tự ra đúng một ký tự (dấu rời thành
        /// '\0') nên vị trí trong chữ gốc giữ nguyên — tô được chữ khớp.
        internal static string Fold(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var builder = new StringBuilder(text.Length);
            foreach (var c in text) builder.Append(FoldChar(c));
            return builder.ToString();
        }

        internal static char FoldChar(char c)
        {
            if (c < 0x80) return c >= 'A' && c <= 'Z' ? (char)(c + 32) : c;
            if (c == 'đ' || c == 'Đ') return 'd';
            if (folded.TryGetValue(c, out var cached)) return cached;
            char result;
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) result = '\0';
            else
            {
                string decomposed;
                try { decomposed = c.ToString().Normalize(NormalizationForm.FormD); }
                catch (ArgumentException) { decomposed = c.ToString(); }
                result = char.ToLowerInvariant(decomposed.Length > 0 ? decomposed[0] : c);
            }
            folded[c] = result;
            return result;
        }

        /// Chữ gõ để tìm: đã Fold, bỏ khoảng trắng và dấu rời.
        private static string FoldQuery(string query)
        {
            var builder = new StringBuilder(query?.Length ?? 0);
            if (query == null) return string.Empty;
            foreach (var c in query)
            {
                if (char.IsWhiteSpace(c)) continue;
                var f = FoldChar(c);
                if (f != '\0') builder.Append(f);
            }
            return builder.ToString();
        }

        #endregion

        #region Fuzzy

        /// Tìm mờ: mọi chữ của <paramref name="query"/> (bỏ khoảng trắng, bỏ dấu) xuất hiện theo thứ tự trong <paramref name="text"/>,
        /// và **không được là khớp lỏng**. Luật duy nhất (không có ngưỡng điểm): mỗi chữ khớp phải thuộc một trong ba loại —
        /// (1) đầu từ (đầu chuỗi, sau dấu cách / `.` / `_` / `-`…, chữ hoa giữa camelCase, số đầu tiên); (2) liền ngay chữ khớp trước;
        /// (3) nằm **cùng từ** với chữ khớp trước (viết tắt trong một từ: `gt` → `goto`, `cfg` → `config`). Riêng chữ đầu tiên chưa có
        /// chữ trước: phải ở đầu từ, hoặc mở một đoạn liền ≥ 2 chữ (`oin` → `coin`). Nhờ vậy không nhảy từ một từ sang giữa từ khác:
        /// `coin` không còn khớp "Đưa mọi **co**ng tắc về mặc định" (`i`, `n` nằm giữa "đ**in**h").
        /// Điểm: đầu từ 8, chữ thường 1, liền chữ trước +4, trừ 0,05 mỗi ký tự trải từ chữ khớp đầu tới cuối. Khớp tham lam từ trái:
        /// chữ nào không đủ điều kiện thì bỏ qua và thử tiếp. <paramref name="marks"/> = vị trí chữ khớp trong text.
        internal static bool Fuzzy(string query, string text, out float score, out int[] marks)
        {
            score = 0f;
            marks = Array.Empty<int>();
            var q = FoldQuery(query);
            if (q.Length == 0) return true;
            if (string.IsNullOrEmpty(text)) return false;

            var hits = new int[q.Length];
            var qi = 0;
            var last = -2;
            for (var i = 0; i < text.Length && qi < q.Length; i++)
            {
                if (FoldChar(text[i]) != q[qi]) continue;
                var start = WordStart(text, i);
                if (!start && !Anchored(text, q, qi, i, last)) continue;
                score += start ? WORD_START : LETTER;
                if (last == i - 1) score += CONTIGUOUS;
                hits[qi++] = i;
                last = i;
            }
            if (qi < q.Length)
            {
                score = 0f;
                return false;
            }
            score -= (hits[hits.Length - 1] - hits[0]) * SPREAD;
            marks = hits;
            return true;
        }

        /// Chữ khớp không ở đầu từ: có chỗ tựa không (xem <see cref="Fuzzy"/>)? Liền chữ trước, hoặc cùng từ với nó, hoặc (chữ đầu tiên)
        /// mở đầu một đoạn liền.
        private static bool Anchored(string text, string q, int qi, int i, int last)
        {
            if (qi == 0) return i + 1 < text.Length && qi + 1 < q.Length && FoldChar(text[i + 1]) == q[qi + 1];
            if (last == i - 1) return true;
            for (var j = last + 1; j < i; j++)
            {
                if (WordStart(text, j)) return false;
            }
            return true;
        }

        /// Cộng cho tên lá đúng / bắt đầu bằng chữ gõ (so sau khi bỏ dấu, hoa thường, khoảng trắng — như <see cref="Fuzzy"/>).
        private static float LeafBonus(string query, string name)
        {
            var q = FoldQuery(query);
            if (q.Length == 0) return 0f;
            var leaf = FoldQuery(name);
            if (leaf == q) return EXACT_BONUS;
            return leaf.StartsWith(q, StringComparison.Ordinal) ? PREFIX_BONUS : 0f;
        }

        private static bool WordStart(string text, int i)
        {
            if (i == 0) return true;
            var previous = text[i - 1];
            var c = text[i];
            if (char.IsWhiteSpace(previous) || ".+-=_/:([{,#@$".IndexOf(previous) >= 0) return true;
            if (char.IsUpper(c) && char.IsLower(previous)) return true;
            return char.IsDigit(c) && !char.IsDigit(previous);
        }

        #endregion

        #region Arguments

        /// Đối số gõ sau tên, đọc theo node: lệnh — đúng số tham số, mỗi cái parse được theo kiểu; giá trị ghi được — một đối số: số,
        /// bool (`on/off/bật/tắt/1/0/true/false`), enum / Node.Choice theo tiền tố (`lo` → `Low`), chuỗi. Trả chữ để chạy (enum đủ tên,
        /// bool `true`/`false`); rỗng khi không có gì sau tên; null khi không hợp (sai số lượng, sai kiểu, chỉ đọc).
        internal static string[] ParseArgs(DebugNode node, IReadOnlyList<string> rest)
        {
            if (rest == null || rest.Count == 0) return Array.Empty<string>();
            switch (node)
            {
                case ActionNode action:
                {
                    if (rest.Count != action.Parameters.Length) return null;
                    var values = new string[rest.Count];
                    for (var i = 0; i < values.Length; i++)
                    {
                        if (!TryArgument(rest[i], action.Parameters[i].Type, null, out values[i])) return null;
                    }
                    return values;
                }
                case ValueNode value:
                {
                    if (value.Set == null || rest.Count != 1) return null;
                    IReadOnlyList<string> options = null;
                    if (value.Options != null)
                    {
                        try { options = value.Options() ?? Array.Empty<string>(); }
                        catch (Exception) { return null; }
                    }
                    return TryArgument(rest[0], value.Declared, options, out var text) ? new[] { text } : null;
                }
                default:
                    return null;
            }
        }

        private static bool TryArgument(string token, Type type, IReadOnlyList<string> options, out string value)
        {
            value = null;
            if (type == null || string.IsNullOrEmpty(token)) return false;
            if (options != null)
            {
                var picked = ByPrefix(token, options);
                if (picked == null) return false;
                value = DebugValues.Literal(picked);
                return true;
            }

            var shape = Nullable.GetUnderlyingType(type) ?? type;
            // Object Unity, list…: tìm theo tên trong scene ở mỗi phím gõ thì đắt, và gõ trên một dòng thì không ai dùng.
            if (!DebugValues.IsInlineValue(shape)) return false;

            if (shape == typeof(bool))
            {
                switch (Fold(token))
                {
                    case "on": case "bat": case "1": case "true": case "yes":
                        value = "true";
                        return true;
                    case "off": case "tat": case "0": case "false": case "no":
                        value = "false";
                        return true;
                    default:
                        return false;
                }
            }

            if (shape.IsEnum && !Attribute.IsDefined(shape, typeof(FlagsAttribute)))
            {
                value = ByPrefix(token, Enum.GetNames(shape));
                return value != null;
            }

            if (NumberStep.IsSteppable(shape)) token = token.Replace(',', '.');
            if (!DebugValues.TryParse(token, type, out _, out _, allowVars: true)) return false;
            value = token;
            return true;
        }

        /// Lựa chọn khớp đúng (bỏ dấu, không phân biệt hoa thường), không có thì lựa chọn đầu tiên bắt đầu bằng chữ gõ.
        private static string ByPrefix(string token, IReadOnlyList<string> options)
        {
            var wanted = Fold(token);
            string prefix = null;
            foreach (var option in options)
            {
                if (option == null) continue;
                var name = Fold(option);
                if (name == wanted) return option;
                if (prefix == null && name.StartsWith(wanted, StringComparison.Ordinal)) prefix = option;
            }
            return prefix;
        }

        #endregion

        #region Build

        /// Danh sách của bảng lệnh cho <paramref name="query"/>. Ô trống: Gần đây rồi Đã ghim. Có chữ: mọi lệnh và giá trị đăng ký
        /// khớp (thử tách dòng ở mọi chỗ giữa hai từ: phần đầu là tên, phần sau là đối số), cùng lệnh của hub; điểm cao trước, tối
        /// đa <see cref="MAX_RESULTS"/>.
        internal static List<PaletteItem> Build(string query, IReadOnlyList<HubCommand> hub)
        {
            var tokens = new List<string>();
            if (!string.IsNullOrEmpty(query)) DebugValues.SplitArguments(query, tokens);
            tokens.RemoveAll(string.IsNullOrWhiteSpace);
            return tokens.Count == 0 ? Defaults() : Search(tokens, hub);
        }

        /// Ô trống: Gần đây (đúng dòng đã chạy) rồi Đã ghim (ghim sống). Lệnh chưa đăng ký thì bỏ qua.
        private static List<PaletteItem> Defaults()
        {
            var items = new List<PaletteItem>();
            foreach (var (item, entry) in Recents.Available())
            {
                var values = item.Values();
                items.Add(Item(RECENT_GROUP, entry, values.Length > 0 ? values : null, item.Arguments, items.Count));
            }
            foreach (var pin in Pins.All)
            {
                if (!Pins.TryResolve(pin, out var entry) || !Pins.CanPin(entry.Node)) continue;
                var values = pin.Values();
                items.Add(Item(PINS_GROUP, entry, values.Length > 0 ? values : null, pin.Arguments, items.Count));
            }
            return items;
        }

        private static PaletteItem Item(string group, DebugRegistry.Entry entry, string[] values, string arguments, int order) =>
            new()
            {
                Group = group,
                Entry = entry,
                Name = CommandsPage.DisplayName(entry),
                Category = CategoryOf(entry.Path),
                Values = values,
                Arguments = arguments,
                Order = order,
            };

        private static List<PaletteItem> Search(List<string> tokens, IReadOnlyList<HubCommand> hub)
        {
            var items = new List<PaletteItem>();
            var recents = Recents.All;
            var all = DebugRegistry.All;
            for (var e = 0; e < all.Count; e++)
            {
                var entry = all[e];
                if (!Pins.CanPin(entry.Node)) continue;
                var best = Match(entry, tokens, recents);
                if (best == null) continue;
                best.Order = e;
                items.Add(best);
            }

            if (hub != null)
            {
                var line = string.Join(" ", tokens);
                for (var i = 0; i < hub.Count; i++)
                {
                    if (!Fuzzy(line, hub[i].Name, out var score, out var marks)) continue;
                    items.Add(new PaletteItem
                    {
                        Hub = hub[i], Name = hub[i].Name, Category = "hub", Score = score + LeafBonus(line, hub[i].Name) - HUB_PENALTY,
                        Marks = marks,
                        Order = all.Count + i,
                    });
                }
            }

            items.Sort((a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score) : a.Order.CompareTo(b.Order));
            if (items.Count > MAX_RESULTS) items.RemoveRange(MAX_RESULTS, items.Count - MAX_RESULTS);
            return items;
        }

        /// Cách tách tốt nhất của một lệnh: thử tên = k từ đầu (k từ nhiều tới ít), phần còn lại phải là đối số hợp của node.
        private static PaletteItem Match(DebugRegistry.Entry entry, List<string> tokens, IReadOnlyList<Recents.Item> recents)
        {
            // Tên hiện (Label, vd. "Tốc độ game") rồi segment cuối của path (`scale`): gõ kiểu nào cũng ra; hiện tên đã khớp.
            var shown = CommandsPage.DisplayName(entry);
            var leaf = CommandsPage.LastSegment(entry);
            var best = Match(entry, tokens, recents, shown);
            if (string.Equals(shown, leaf, StringComparison.OrdinalIgnoreCase)) return best;
            var byLeaf = Match(entry, tokens, recents, leaf);
            return byLeaf != null && (best == null || byLeaf.Score > best.Score) ? byLeaf : best;
        }

        private static PaletteItem Match(DebugRegistry.Entry entry, List<string> tokens, IReadOnlyList<Recents.Item> recents, string name)
        {
            var category = CategoryOf(entry.Path);
            var categoryWords = category == null ? null : category.Replace(" › ", " ");
            PaletteItem best = null;
            for (var k = tokens.Count; k >= 1; k--)
            {
                var values = ParseArgs(entry.Node, tokens.GetRange(k, tokens.Count - k));
                if (values == null) continue;
                var nameQuery = string.Join(" ", tokens.GetRange(0, k));

                if (Fuzzy(nameQuery, name, out var score, out var marks)) score += LeafBonus(nameQuery, name);
                else
                {
                    // Gõ cả nhóm (`coin add`): khớp trên `nhóm tên`, thấp hơn một chút; chỉ tô phần nằm trong tên.
                    if (categoryWords == null || !Fuzzy(nameQuery, categoryWords + " " + name, out score, out var wide)) continue;
                    score -= CATEGORY_PENALTY;
                    var offset = categoryWords.Length + 1;
                    var inName = new List<int>();
                    foreach (var mark in wide)
                    {
                        if (mark >= offset) inName.Add(mark - offset);
                    }
                    marks = inName.ToArray();
                }

                if (values.Length > 0) score += ARGUMENT_BONUS;
                score += RecentBonus(entry, recents);
                if (best != null && score <= best.Score) continue;
                best = new PaletteItem
                {
                    Entry = entry, Name = name, Category = category, Values = values.Length > 0 ? values : null, Score = score,
                    Marks = marks,
                };
            }
            return best;
        }

        private static float RecentBonus(DebugRegistry.Entry entry, IReadOnlyList<Recents.Item> recents)
        {
            for (var i = 0; i < recents.Count; i++)
            {
                if (string.Equals(recents[i].Path, entry.Path, StringComparison.OrdinalIgnoreCase))
                    return Math.Max(0f, RECENT_BONUS - i * RECENT_DECAY);
            }
            return 0f;
        }

        /// `Cheat › Coin` của `Cheat.Coin.Add`; null khi path không có nhóm.
        internal static string CategoryOf(string path)
        {
            var segments = path.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
            return segments.Length > 1 ? string.Join(" › ", segments, 0, segments.Length - 1) : null;
        }

        /// Chữ điền vào ô khi Enter / Tab trên một lệnh cần đối số: tên lá, hoặc cả nhóm (`cheat coin add`) khi tên lá trùng với
        /// lệnh khác — để lần tìm sau vẫn ra đúng lệnh này.
        internal static string FillText(PaletteItem item)
        {
            if (item.Entry == null) return item.Name;
            foreach (var other in DebugRegistry.All)
            {
                if (other == item.Entry || !Pins.CanPin(other.Node)) continue;
                if (string.Equals(other.Path, item.Entry.Path, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.Equals(CommandsPage.LastSegment(other), item.Name, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(CommandsPage.DisplayName(other), item.Name, StringComparison.OrdinalIgnoreCase)) continue;
                return string.Join(" ", item.Entry.Path.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries));
            }
            return item.Name;
        }

        #endregion
    }
}
