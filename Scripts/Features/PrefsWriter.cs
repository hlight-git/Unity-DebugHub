using System;
using System.Globalization;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Kiểu ghi của `prefs.set`: đúng tên hàm của PlayerPrefs (SetString / SetInt / SetFloat) để dev đọc ra ngay. Trên row là hàng nút
    /// chọn dưới nhãn (InlineArgs.HasChoiceTail).
    internal enum PrefsType
    {
        String,
        Int,
        Float,
    }

    /// Đọc / ghi một key PlayerPrefs cho `prefs.get` / `prefs.set`. Người dùng chọn kiểu ghi; kiểu đang lưu chỉ để báo (đổi kiểu
    /// của một key game đang đọc bằng kiểu khác là lý do hay gặp của "ghi rồi mà game không thấy").
    internal static class PrefsWriter
    {
        internal enum Kind
        {
            None,
            Int,
            Float,
            String,
        }

        /// Kiểu đang lưu của key. PlayerPrefs không có API hỏi kiểu, nhưng Get sai kiểu trả giá trị mặc định: hỏi hai lần với hai mặc
        /// định khác nhau, ra cùng một giá trị là key đó đúng kiểu ấy (kể cả khi giá trị lưu trùng một trong hai mặc định).
        ///
        /// Hỏi chuỗi **trước**: trên Windows chuỗi ≤ 3 ký tự nằm trong 4 byte nên GetInt đọc nó ra một số (`abc` → 6513249) thay vì
        /// trả mặc định; GetString trên key số thì luôn trả mặc định.
        internal static Kind KindOf(string key)
        {
            if (string.IsNullOrEmpty(key) || !PlayerPrefs.HasKey(key)) return Kind.None;
            if (PlayerPrefs.GetString(key, "\u0001") == PlayerPrefs.GetString(key, "\u0002")) return Kind.String;
            if (PlayerPrefs.GetInt(key, 0) == PlayerPrefs.GetInt(key, 1)) return Kind.Int;
            return Kind.Float;
        }

        /// Ghi theo <paramref name="type"/> và trả câu báo cho dòng kết quả (kèm cảnh báo khi đổi kiểu của key đang có). Ném khi key
        /// rỗng hoặc chữ gõ không phải số của kiểu đã chọn — không ghi gì.
        internal static string Write(string key, string value, PrefsType type)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("Chưa có key.");
            value ??= string.Empty;
            var before = KindOf(key);
            string shown;
            switch (type)
            {
                case PrefsType.Int:
                    if (!int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
                        throw new ArgumentException($"\"{value}\" không phải số nguyên.");
                    PlayerPrefs.SetInt(key, number);
                    shown = number.ToString(CultureInfo.InvariantCulture);
                    break;

                case PrefsType.Float:
                    if (!TryFloat(value, out var real)) throw new ArgumentException($"\"{value}\" không phải số.");
                    PlayerPrefs.SetFloat(key, real);
                    shown = real.ToString("R", CultureInfo.InvariantCulture);
                    break;

                default:
                    PlayerPrefs.SetString(key, value);
                    shown = value;
                    break;
            }

            var report = $"PlayerPrefs \"{key}\" ({type}): {shown}";
            var after = KindOf(key);
            return before != Kind.None && before != after ? $"{report}\nĐổi kiểu: trước là {before}." : report;
        }

        /// `1.5` và `1,5` đều là số thực (bàn phím số của máy Việt có dấu phẩy).
        private static bool TryFloat(string value, out float result) =>
            float.TryParse((value ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture,
                out result) && !float.IsNaN(result) && !float.IsInfinity(result);
    }
}
