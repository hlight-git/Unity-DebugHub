using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Hlight.Debug.Hub
{
    /// Password của hub lưu dạng hash, không lưu chữ: bóc asset của build chỉ thấy hash. PBKDF2-SHA256 có salt ngẫu nhiên và
    /// nhiều vòng lặp để thử từng password đoán được cũng chậm. Định dạng một chuỗi: `pbkdf2-sha256$vòng$salt$hash` (hex).
    ///
    /// Password ngắn vẫn dò được nếu đủ kiên nhẫn: chọn password dài. Bản store không muốn có hub thì bật `DEBUG_HUB_DISABLE`.
    internal static class HubPassword
    {
        private const string SCHEME = "pbkdf2-sha256";

        /// ponytail: ~vài chục ms trên điện thoại tầm trung (IL2CPP), chỉ tính khi gõ password. Tăng khi đo thấy rẻ.
        internal const int ITERATIONS = 20000;

        /// Password ngắn hơn chừng này thì Inspector không cho đặt: hash nằm trong build, bóc ra là dò offline được, và 20 000 vòng
        /// PBKDF2 chỉ làm chậm chứ không chặn được password ngắn hay theo mẫu (tên + năm).
        internal const int MIN_LENGTH = 12;

        /// Vì sao không nên dùng password này; null = dùng được. Chỉ là sàn tối thiểu, không đo độ mạnh thật.
        internal static string Weakness(string password)
        {
            if (string.IsNullOrEmpty(password)) return null;
            if (password.Length < MIN_LENGTH) return $"Password cần ít nhất {MIN_LENGTH} ký tự (đang {password.Length}).";
            var distinct = new System.Collections.Generic.HashSet<char>(password).Count;
            if (distinct < 5) return "Password lặp quá ít ký tự khác nhau.";
            return null;
        }

        private const int SALT_BYTES = 16;
        private const int HASH_BYTES = 32;

        /// Hash mới cho <paramref name="password"/>, salt ngẫu nhiên. Rỗng thì trả rỗng (= chưa đặt password).
        internal static string Hash(string password, int iterations = ITERATIONS)
        {
            if (string.IsNullOrEmpty(password)) return string.Empty;
            var salt = new byte[SALT_BYTES];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(salt);
            return Format(iterations, salt, Derive(password, salt, iterations));
        }

        /// <paramref name="input"/> có đúng password đã hash thành <paramref name="stored"/> không. Hash hỏng / rỗng = sai.
        internal static bool Matches(string stored, string input)
        {
            if (string.IsNullOrEmpty(stored) || string.IsNullOrEmpty(input)) return false;
            if (!TryParse(stored, out var iterations, out var salt, out var expected)) return false;
            var actual = Derive(input, salt, iterations);
            var diff = 0;
            for (var i = 0; i < expected.Length; i++) diff |= expected[i] ^ actual[i];
            return diff == 0;
        }

        /// Chuỗi đúng định dạng hash của hub (để biết ô đã đặt password hay còn chữ của bản cũ).
        internal static bool IsHash(string stored) => TryParse(stored, out _, out _, out _);

        /// PBKDF2 (RFC 8018) với HMAC-SHA256, một khối 32 byte. Viết tay thay vì Rfc2898DeriveBytes: overload chọn SHA-256 không
        /// chắc có trong mọi bản BCL của Mono / IL2CPP.
        internal static byte[] Derive(string password, byte[] salt, int iterations)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(password));
            var block = new byte[salt.Length + 4];
            Buffer.BlockCopy(salt, 0, block, 0, salt.Length);
            block[block.Length - 1] = 1;   // chỉ số khối, big-endian: khối 1
            var u = hmac.ComputeHash(block);
            var result = (byte[])u.Clone();
            for (var i = 1; i < iterations; i++)
            {
                u = hmac.ComputeHash(u);
                for (var j = 0; j < result.Length; j++) result[j] ^= u[j];
            }
            return result;
        }

        private static string Format(int iterations, byte[] salt, byte[] hash) =>
            $"{SCHEME}${iterations.ToString(CultureInfo.InvariantCulture)}${Hex(salt)}${Hex(hash)}";

        private static bool TryParse(string stored, out int iterations, out byte[] salt, out byte[] hash)
        {
            iterations = 0;
            salt = hash = null;
            if (string.IsNullOrEmpty(stored)) return false;
            var parts = stored.Split('$');
            if (parts.Length != 4 || parts[0] != SCHEME) return false;
            if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out iterations) || iterations <= 0) return false;
            salt = FromHex(parts[2]);
            hash = FromHex(parts[3]);
            return salt != null && salt.Length > 0 && hash != null && hash.Length == HASH_BYTES;
        }

        internal static string Hex(byte[] bytes)
        {
            var text = new StringBuilder(bytes.Length * 2);
            foreach (var b in bytes) text.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            return text.ToString();
        }

        private static byte[] FromHex(string text)
        {
            if (text.Length % 2 != 0) return null;
            var bytes = new byte[text.Length / 2];
            for (var i = 0; i < bytes.Length; i++)
            {
                if (!byte.TryParse(text.AsSpan(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out bytes[i]))
                    return null;
            }
            return bytes;
        }
    }
}
