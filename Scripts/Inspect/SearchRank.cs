using System;

namespace Hlight.Debug.Hub
{
    /// Điểm khớp của chữ gõ với một tên — một luật cho mọi ô tìm của bộ duyệt (assembly, type, member, method). Lọc chuỗi con rồi xếp
    /// theo chữ cái thì gõ "Wallet" ra cả chục type chỉ trùng ở namespace đứng trước `WalletService`; ở đây cái khớp rõ nhất đứng đầu.
    ///
    /// Mỗi từ gõ (cách bởi khoảng trắng) phải khớp, điểm cộng dồn. Một từ, từ cao xuống thấp:
    /// trùng cả tên › đầu tên › đầu một từ trong tên (`Coin` trong `AddCoin`, `_coin`, `Wallet.Coin`) › chữ đầu các từ (`ws` →
    /// `WalletService`) › có trong tên › có trong ngữ cảnh (namespace / full name). Từ có dấu '.' so với ngữ cảnh như so với tên
    /// (`UnityEngine.App` khớp đầu của `UnityEngine.Application`). Không phân biệt hoa thường. Thuần, không cấp phát ngoài lúc tách từ:
    /// Suggester gọi trên thread nền với hàng chục nghìn type.
    internal static class SearchRank
    {
        internal const int NONE = -1;
        internal const int EXACT = 100;
        internal const int PREFIX = 80;
        internal const int WORD = 60;
        internal const int INITIALS = 50;
        internal const int CONTAINS = 30;
        internal const int CONTEXT = 10;

        private static readonly char[] Spaces = { ' ', '\t' };

        /// Từ khoá đã tách; rỗng = không lọc. Tách một lần cho cả lượt quét.
        internal static string[] Tokens(string query) =>
            string.IsNullOrWhiteSpace(query) ? Array.Empty<string>() : query.Split(Spaces, StringSplitOptions.RemoveEmptyEntries);

        /// Điểm của <paramref name="name"/> với query; <see cref="NONE"/> = không khớp. Không có từ nào thì mọi tên khớp với điểm 0.
        internal static int Score(string name, string query, string context = null) => Score(name, Tokens(query), context);

        internal static int Score(string name, string[] tokens, string context = null)
        {
            if (name == null) return NONE;
            var total = 0;
            foreach (var token in tokens)
            {
                var score = TokenScore(name, token, context);
                if (score == NONE) return NONE;
                total += score;
            }
            return total;
        }

        private static int TokenScore(string name, string token, string context)
        {
            // Gõ có dấu chấm là gõ theo full name / namespace: so với ngữ cảnh bằng cùng luật.
            if (token.IndexOf('.') >= 0 && context != null)
            {
                var full = Within(context, token);
                return full == NONE ? Within(name, token) : full;
            }
            var own = Within(name, token);
            if (own != NONE) return own;
            return context != null && context.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0 ? CONTEXT : NONE;
        }

        private static int Within(string name, string token)
        {
            if (name.Length == token.Length && string.Equals(name, token, StringComparison.OrdinalIgnoreCase)) return EXACT;
            if (name.StartsWith(token, StringComparison.OrdinalIgnoreCase)) return PREFIX;

            var at = name.IndexOf(token, StringComparison.OrdinalIgnoreCase);
            var contains = at >= 0;
            while (at > 0)
            {
                if (IsWordStart(name, at)) return WORD;
                at = name.IndexOf(token, at + 1, StringComparison.OrdinalIgnoreCase);
            }
            if (token.Length >= 2 && Initials(name, token)) return INITIALS;
            return contains ? CONTAINS : NONE;
        }

        /// Ký tự thứ <paramref name="i"/> mở đầu một từ: sau dấu phân cách, chỗ thường→Hoa (`addCoin`), chữ→số, hoặc chữ Hoa cuối
        /// của một cụm viết tắt (`HTTPServer` → `Server`).
        internal static bool IsWordStart(string name, int i)
        {
            if (i <= 0) return true;
            var c = name[i];
            var before = name[i - 1];
            if (!char.IsLetterOrDigit(before)) return char.IsLetterOrDigit(c);
            if (char.IsUpper(c) && char.IsLower(before)) return true;
            if (char.IsDigit(c) && !char.IsDigit(before)) return true;
            return char.IsUpper(c) && char.IsUpper(before) && i + 1 < name.Length && char.IsLower(name[i + 1]);
        }

        /// Chữ của token lần lượt là chữ đầu của các từ trong tên, theo thứ tự (`ws`, `wsa` → `WalletServiceAdapter`).
        private static bool Initials(string name, string token)
        {
            var next = 0;
            for (var i = 0; i < name.Length && next < token.Length; i++)
            {
                if (!IsWordStart(name, i)) continue;
                if (char.ToLowerInvariant(name[i]) == char.ToLowerInvariant(token[next])) next++;
            }
            return next == token.Length;
        }

        /// Thứ tự trong kết quả: điểm cao trước, rồi tên ngắn hơn (khớp sát hơn), rồi theo chữ cái.
        internal static int Compare(int scoreA, string nameA, int scoreB, string nameB)
        {
            if (scoreA != scoreB) return scoreB.CompareTo(scoreA);
            if (nameA.Length != nameB.Length) return nameA.Length.CompareTo(nameB.Length);
            return string.Compare(nameA, nameB, StringComparison.OrdinalIgnoreCase);
        }
    }
}
