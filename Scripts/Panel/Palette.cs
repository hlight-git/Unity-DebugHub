using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Bảng màu của package. Trước đây mỗi trang info của game tự khai lại bộ này.
    public static class Palette
    {
        public const string GOOD = "#5FD068";
        public const string WARN = "#E8B04B";
        public const string BAD = "#E5484D";
        public const string DIM = "#A7B6CA";

        internal const string FAVORITE = "#F4C96B";
        internal const string MUTED = "#91A4BC";

        // Cùng bảng màu dạng Color, cho Graphic / màu chữ TMP: một nguồn cho mỗi giá trị thiết kế (trước mỗi file tự khai lại, lệch dần).
        // Color32 thay vì ToColor: đúng từng bit với mã hex ở trên và không gọi Unity API lúc khởi tạo static (Palette.Wrap chạy cả trên
        // thread log).
        internal static readonly Color GoodColor = new Color32(0x5F, 0xD0, 0x68, 0xFF);
        internal static readonly Color WarnColor = new Color32(0xE8, 0xB0, 0x4B, 0xFF);
        internal static readonly Color BadColor = new Color32(0xE5, 0x48, 0x4D, 0xFF);
        internal static readonly Color DimColor = new Color32(0xA7, 0xB6, 0xCA, 0xFF);
        internal static readonly Color MutedColor = new Color32(0x91, 0xA4, 0xBC, 0xFF);
        internal static readonly Color FavoriteColor = new Color32(0xF4, 0xC9, 0x6B, 0xFF);

        /// Ngọc: hành động (tên lệnh chạy ngay), lựa chọn đang bật, viền chọn, loé khi chạy.
        internal static readonly Color Accent = new(0.60f, 0.87f, 0.83f);

        /// Ngọc pha mờ: nền của nút chọn / chip đang bật, vùng thả khi kéo ghim.
        internal static readonly Color AccentWash = Accent.WithAlpha(0.2f);

        /// Chữ chính trên nền tối (tab đang mở).
        internal static readonly Color Text = new(0.949f, 0.961f, 0.98f);

        /// Icon của header, chữ tooltip: sáng nhưng dịu hơn chữ chính.
        internal static readonly Color TextSoft = new Color32(0xD9, 0xE4, 0xF1, 0xFF);

        /// Ô nhập sai, dòng kết quả lỗi.
        internal static readonly Color Invalid = new(1f, 0.42f, 0.42f);

        /// Mặt nổi trên nền panel: tab đang mở, dòng đang chọn của bảng lệnh, chip lọc đang bật của tab Log.
        internal static readonly Color Raised = new(0.157f, 0.208f, 0.282f);

        /// Mặt chìm: tab / nút chọn / chip không chọn.
        internal static readonly Color Sunken = new(0.11f, 0.15f, 0.21f);

        /// Nền của lớp nổi trên màn game (hộp bảng lệnh, chip dock), cộng alpha theo chỗ dùng.
        internal static readonly Color Surface = new(0.09f, 0.12f, 0.17f);

        /// Nền tối nhất: tooltip, ô FPS.
        internal static readonly Color Deep = new(0.05f, 0.07f, 0.10f);

        internal static Color WithAlpha(this Color color, float alpha) => new(color.r, color.g, color.b, alpha);

        public static string Wrap(string text, TextStyle style) => style switch
        {
            TextStyle.Note => $"<size=85%><color={DIM}>{text}</color></size>",
            TextStyle.Good => $"<color={GOOD}>{text}</color>",
            TextStyle.Warn => $"<color={WARN}>{text}</color>",
            TextStyle.Bad => $"<color={BAD}>{text}</color>",
            _ => text,
        };

        internal static Color ToColor(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var color);
            return color;
        }
    }
}
