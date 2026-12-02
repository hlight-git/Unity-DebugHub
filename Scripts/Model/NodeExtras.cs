using System;
using System.Collections.Generic;
using System.Globalization;

namespace Hlight.Debug.Hub
{
    /// Phần thêm của một row do game khai bằng hàm nối: nút đặt sẵn (`.Presets()`), trạng thái tại dòng (`.Shows()`). Hàm thuần trên
    /// node — panel chỉ vẽ cái ở đây trả về.
    internal static class NodeExtras
    {
        /// Nút đặt sẵn của một lệnh, khi row của nó nhập ngay trên dòng (InlineArgs) và tham số đầu là số. null = không có nút nào.
        internal static IReadOnlyList<NodePreset> PresetsOf(ActionNode node)
        {
            // Tham số cuối chọn bằng nút đã chiếm dải chip dưới nhãn: một row một dải.
            if (node.presets == null || node.presets.Count == 0 || !InlineArgs.Eligible(node) || InlineArgs.HasChoiceTail(node))
                return null;
            var first = Nullable.GetUnderlyingType(node.Parameters[0].Type) ?? node.Parameters[0].Type;
            return NumberStep.IsSteppable(first) ? node.presets : null;
        }

        /// Nút đặt sẵn của một giá trị số ghi được (không phải Node.Choice). null = không có nút nào.
        internal static IReadOnlyList<NodePreset> PresetsOf(ValueNode node)
        {
            if (node.presets == null || node.presets.Count == 0 || node.Set == null || node.Options != null) return null;
            var declared = Nullable.GetUnderlyingType(node.Declared) ?? node.Declared;
            return NumberStep.IsSteppable(declared) ? node.presets : null;
        }

        /// Nhãn của nút: game đặt thì giữ; không thì lệnh `+100` / `+1k` / `-5` (dấu của chính giá trị, số dương thêm `+` vì nút
        /// lệnh thường là "thêm"), giá trị `= 100`.
        internal static string LabelOf(NodePreset preset, bool isValue)
        {
            if (!string.IsNullOrEmpty(preset.Label)) return preset.Label;
            var shortText = Short(preset.Value);
            if (isValue) return "= " + shortText;
            return preset.Value > 0d ? "+" + shortText : shortText;
        }

        /// Số gọn: nghìn là `k`, triệu là `M` (1000 → 1k, 1500 → 1.5k, 2000000 → 2M), còn lại tối đa hai chữ số lẻ.
        internal static string Short(double value)
        {
            var abs = Math.Abs(value);
            string text;
            if (abs >= 1_000_000d) text = (abs / 1_000_000d).ToString("0.##", CultureInfo.InvariantCulture) + "M";
            else if (abs >= 1_000d) text = (abs / 1_000d).ToString("0.##", CultureInfo.InvariantCulture) + "k";
            else text = abs.ToString("0.##", CultureInfo.InvariantCulture);
            return value < 0d ? "-" + text : text;
        }

        /// Giá trị của nút thành đối số như ô nhập gõ: số nguyên làm tròn.
        internal static string ArgumentOf(double value, Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            if (NumberStep.IsInteger(type)) return Math.Round(value).ToString("0", CultureInfo.InvariantCulture);
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        /// Trạng thái của node (`.Shows()`) đã qua Escape (dữ liệu game); null khi không có, rỗng, hoặc getter ném (log một lần).
        internal static string StateOf(DebugNode node)
        {
            if (node?.shows == null) return null;
            string state;
            try { state = node.shows(); }
            catch (Exception exception)
            {
                if (!node.showsFailed)
                {
                    node.showsFailed = true;
                    UnityEngine.Debug.LogWarning($"[DebugHub] Shows() của '{node.Label}' ném: {exception.Unwrap().Message}");
                }
                return null;
            }
            return string.IsNullOrEmpty(state) ? null : LogText.Escape(state);
        }

        /// Dòng phụ của row: trạng thái nếu có, không thì mô tả.
        internal static string SecondaryOf(DebugNode node) => StateOf(node) ?? node.Description;
    }
}
