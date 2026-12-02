using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Màu dùng TRONG chuỗi rich text (`<color=…>`, `<mark=…>`) — thứ USS không tô được. Giá trị lấy từ chính các biến
    /// `--hub-*` của Tokens.uss (và Theme Override của project) mỗi lần style của gốc hub resolve, nên đổi theme là đổi cả
    /// chữ màu. Trước lần resolve đầu (EditMode chưa layout, chuỗi dựng trước khi panel có style) dùng mặc định dưới đây —
    /// giữ khớp Tokens.uss.
    public static class Palette
    {
        private const string DEFAULT_GOOD = "#6BD873";
        private const string DEFAULT_WARN = "#F0B44C";
        private const string DEFAULT_BAD = "#FF7A7E";
        private const string DEFAULT_DIM = "#A9B6C8";
        private const string DEFAULT_FAVORITE = "#F4C96B";
        private const string DEFAULT_MUTED = "#8A9AB0";
        private const string DEFAULT_ENGINE_FRAME = "#7A8AA0";
        private const string DEFAULT_MARK = "#F0B44C66";
        private const string DEFAULT_ACCENT = "#7FD8CB";

        private static readonly CustomStyleProperty<Color> GoodProperty = new("--hub-good");
        private static readonly CustomStyleProperty<Color> WarnProperty = new("--hub-warn");
        private static readonly CustomStyleProperty<Color> BadProperty = new("--hub-bad");
        private static readonly CustomStyleProperty<Color> DimProperty = new("--hub-dim");
        private static readonly CustomStyleProperty<Color> FavoriteProperty = new("--hub-favorite");
        private static readonly CustomStyleProperty<Color> MutedProperty = new("--hub-muted");
        private static readonly CustomStyleProperty<Color> EngineFrameProperty = new("--hub-engine-frame");
        private static readonly CustomStyleProperty<Color> MarkProperty = new("--hub-mark");
        private static readonly CustomStyleProperty<Color> AccentProperty = new("--hub-accent");

        public static string GOOD { get; private set; } = DEFAULT_GOOD;
        public static string WARN { get; private set; } = DEFAULT_WARN;
        public static string BAD { get; private set; } = DEFAULT_BAD;
        public static string DIM { get; private set; } = DEFAULT_DIM;

        internal static string FAVORITE { get; private set; } = DEFAULT_FAVORITE;
        internal static string MUTED { get; private set; } = DEFAULT_MUTED;

        /// Frame của Unity/.NET trong stack trace: mờ hơn frame của game.
        internal static string ENGINE_FRAME { get; private set; } = DEFAULT_ENGINE_FRAME;

        /// Nền tô đoạn khớp tìm kiếm trong log — có alpha.
        internal static string MARK { get; private set; } = DEFAULT_MARK;

        /// Xanh ngọc của hub: chữ khớp trong bảng lệnh.
        internal static string ACCENT { get; private set; } = DEFAULT_ACCENT;

        /// Màu vừa đổi so với lần trước: chuỗi rich text đã dựng mang màu cũ, panel đang mở dựng lại.
        internal static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ResetColors();
            Changed = null;
        }

        /// Về mặc định (Tokens.uss). Test dùng sau khi thử theme riêng: màu là static, không thì rỉ sang test sau.
        internal static void ResetColors()
        {
            GOOD = DEFAULT_GOOD;
            WARN = DEFAULT_WARN;
            BAD = DEFAULT_BAD;
            DIM = DEFAULT_DIM;
            FAVORITE = DEFAULT_FAVORITE;
            MUTED = DEFAULT_MUTED;
            ENGINE_FRAME = DEFAULT_ENGINE_FRAME;
            MARK = DEFAULT_MARK;
            ACCENT = DEFAULT_ACCENT;
        }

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

        /// HubDocument gọi khi style của gốc hub resolve. Biến nào gốc không có thì về mặc định: mỗi lần đọc đủ cả bộ, không
        /// giữ màu của một theme cũ.
        internal static void Apply(ICustomStyle style)
        {
            var changed = false;
            GOOD = Read(style, GoodProperty, DEFAULT_GOOD, GOOD, ref changed);
            WARN = Read(style, WarnProperty, DEFAULT_WARN, WARN, ref changed);
            BAD = Read(style, BadProperty, DEFAULT_BAD, BAD, ref changed);
            DIM = Read(style, DimProperty, DEFAULT_DIM, DIM, ref changed);
            FAVORITE = Read(style, FavoriteProperty, DEFAULT_FAVORITE, FAVORITE, ref changed);
            MUTED = Read(style, MutedProperty, DEFAULT_MUTED, MUTED, ref changed);
            ENGINE_FRAME = Read(style, EngineFrameProperty, DEFAULT_ENGINE_FRAME, ENGINE_FRAME, ref changed);
            MARK = Read(style, MarkProperty, DEFAULT_MARK, MARK, ref changed);
            ACCENT = Read(style, AccentProperty, DEFAULT_ACCENT, ACCENT, ref changed);
            if (changed) Changed?.Invoke();
        }

        private static string Read(ICustomStyle style, CustomStyleProperty<Color> property, string fallback, string current,
            ref bool changed)
        {
            var value = style.TryGetValue(property, out var color) ? Hex(color) : fallback;
            if (value != current) changed = true;
            return value;
        }

        /// Đục thì #RRGGBB như các hằng cũ (chuỗi ngắn hơn, test so được); có alpha thì #RRGGBBAA.
        private static string Hex(Color color) => color.a >= 1f
            ? "#" + ColorUtility.ToHtmlStringRGB(color)
            : "#" + ColorUtility.ToHtmlStringRGBA(color);
    }
}
