using System;
using System.Globalization;

namespace Hlight.Debug.Hub
{
    /// Đối số đã lưu trên máy tester (ghim, bộ ghim, Gần đây) theo cú pháp cũ của một lệnh có sẵn, đổi sang cú pháp hiện tại lúc đọc.
    /// Đổi trong bộ nhớ — lần lưu kế tiếp ghi bản mới; đọc lại bản chưa lưu thì đổi lại, kết quả như nhau.
    ///
    /// Thêm một luật mỗi khi đổi kiểu đối số của một lệnh có sẵn: không có luật thì ghim / dòng Gần đây cũ chạy ra lỗi parse.
    internal static class LegacyArguments
    {
        internal static string Upgrade(string path, string arguments)
        {
            if (string.IsNullOrEmpty(arguments) || path == null) return arguments;
            // 4.0: Tốc độ game là bốn nút chọn (Node.Choice), đối số `×2`. Nay là ô số: `2`.
            if (string.Equals(path, BuiltinCommands.TIME_SCALE, StringComparison.OrdinalIgnoreCase))
                return WithoutMultiplierSign(arguments);
            return arguments;
        }

        /// `×2` / `x2` → `2`. Không phải đúng dạng đó (đã là số, hay chữ khác) thì để nguyên: parse của lệnh báo lỗi như mọi đối số sai.
        private static string WithoutMultiplierSign(string arguments)
        {
            var trimmed = arguments.Trim();
            if (trimmed.Length < 2 || (trimmed[0] != '×' && trimmed[0] != 'x' && trimmed[0] != 'X')) return arguments;
            var number = trimmed.Substring(1).Trim();
            return float.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? number : arguments;
        }
    }
}
