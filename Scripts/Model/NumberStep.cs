using System;
using System.Globalization;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace Hlight.Debug.Hub
{
    /// Phép tính của nút −/+ trên row số: bước, kẹp khoảng, định dạng lại thành chuỗi mà DebugValues.TryParse nhận.
    /// Tính bằng decimal để 0,1 + 0,1 + 0,1 ra đúng 0,3 chứ không phải 0,30000000000000004.
    internal static class NumberStep
    {
        /// Kiểu số có nút −/+: mọi số nguyên và số thực, không nullable (int? có thể là null — vẫn là ô nhập).
        internal static bool IsSteppable(Type type) =>
            IsInteger(type) || type == typeof(float) || type == typeof(double) || type == typeof(decimal);

        internal static bool IsInteger(Type type) =>
            type == typeof(int) || type == typeof(long) || type == typeof(short) || type == typeof(byte) ||
            type == typeof(uint) || type == typeof(ulong) || type == typeof(ushort) || type == typeof(sbyte);

        /// Row số có nút −/+ khi ghi được, không Confirms() (mỗi lần bấm một trang xác nhận thì −/+ vô nghĩa) và không phải
        /// Node.Choice.
        internal static bool CanStep(ValueNode node) =>
            node.Set != null && !node.Confirm && node.Options == null && IsSteppable(node.Declared);

        /// Bước của node, đã đổi sang đơn vị của kiểu: số nguyên làm tròn và tối thiểu 1.
        internal static decimal StepOf(ValueNode node)
        {
            var integer = IsInteger(node.Declared);
            decimal step;
            try { step = (decimal)(node.StepBy ?? (integer ? 1d : 0.1d)); }
            catch (OverflowException) { step = integer ? 1m : 0.1m; }
            if (integer) step = Math.Max(1m, Math.Round(step));
            return step > 0m ? step : (integer ? 1m : 0.1m);
        }

        /// Giá trị sau <paramref name="units"/> bước (âm = giảm), kẹp theo khoảng của node và theo kiểu. false khi giá trị
        /// hiện tại không đọc được thành số (NaN, ngoài tầm decimal) hoặc không đổi (đã chạm biên).
        internal static bool TryNext(ValueNode node, object current, int units, out string text)
        {
            text = null;
            if (!decimal.TryParse(DebugValues.ToText(current), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
                return false;

            decimal next;
            try
            {
                next = value + units * StepOf(node);
                if (node.RangeMin.HasValue) next = Math.Max(next, (decimal)node.RangeMin.Value);
                if (node.RangeMax.HasValue) next = Math.Min(next, (decimal)node.RangeMax.Value);
                if (TryLimits(node.Declared, out var min, out var max)) next = Math.Min(Math.Max(next, min), max);
                if (IsInteger(node.Declared)) next = Math.Round(next);
            }
            catch (OverflowException) { return false; }

            if (next == value) return false;
            if (next == 0m) next = 0m;   // bỏ dấu và số mũ thừa của -0,0
            text = next.ToString(IsInteger(node.Declared) ? "0" : "0.############################", CultureInfo.InvariantCulture);
            return true;
        }

        /// Áp <paramref name="units"/> bước lên node: tính từ giá trị đang có (game có thể đã đổi nó), ghi qua DebugRegistry.Run
        /// (không vạch log, không ghi Gần đây từng bước — người gọi ghi một lần sau khi dừng, xem <see cref="StepRecord"/>), đọc lại
        /// để hiện giá trị setter thật sự giữ. Row số của panel và chip số của dock cùng đi qua đây. false + <paramref name="error"/>
        /// khi đọc/ghi lỗi; false + error null khi không đổi gì (chạm biên).
        internal static bool Apply(ValueNode node, int units, out string shown, out string error)
        {
            shown = null;
            error = null;
            object current;
            try { current = node.Get(); }
            catch (Exception exception)
            {
                error = exception.Unwrap().Message;
                return false;
            }
            if (!TryNext(node, current, units, out var text)) return false;
            if (!DebugRegistry.Run(node, new[] { text }, out var message))
            {
                error = message;
                return false;
            }
            try { shown = DebugValues.ToText(node.Get()); }
            catch (Exception) { shown = text; }
            return true;
        }

        private static bool TryLimits(Type type, out decimal min, out decimal max)
        {
            min = max = 0m;
            if (type == typeof(int)) { min = int.MinValue; max = int.MaxValue; }
            else if (type == typeof(long)) { min = long.MinValue; max = long.MaxValue; }
            else if (type == typeof(short)) { min = short.MinValue; max = short.MaxValue; }
            else if (type == typeof(sbyte)) { min = sbyte.MinValue; max = sbyte.MaxValue; }
            else if (type == typeof(byte)) { min = byte.MinValue; max = byte.MaxValue; }
            else if (type == typeof(ushort)) { min = ushort.MinValue; max = ushort.MaxValue; }
            else if (type == typeof(uint)) { min = uint.MinValue; max = uint.MaxValue; }
            else if (type == typeof(ulong)) { min = ulong.MinValue; max = ulong.MaxValue; }
            else return false;
            return true;
        }
    }

    /// Nhịp lặp của một nút −/+ đang giữ: bấm là một bước ngay (người gọi làm), giữ quá 380 ms thì lặp mỗi 65 ms, sau 12 lần
    /// lặp mỗi lần nhảy ×10. Thuần thời gian, không biết Unity — Update của row đưa `Time.unscaledTime` vào.
    internal sealed class StepHold
    {
        internal const float DELAY = 0.38f;
        internal const float INTERVAL = 0.065f;
        internal const int BOOST_AFTER = 12;
        internal const int BOOST = 10;

        private float next;
        private int repeats;

        internal bool Down { get; private set; }

        internal void Press(float now)
        {
            Down = true;
            repeats = 0;
            next = now + DELAY;
        }

        internal void Release() => Down = false;

        /// Tổng số "bước" đến hạn tới lúc <paramref name="now"/>: mỗi lần lặp tính 1, từ lần lặp thứ 13 tính 10.
        internal int Due(float now)
        {
            if (!Down) return 0;
            var units = 0;
            // Editor đứng hình vài giây thì không xả hàng trăm bước một lúc.
            for (var guard = 0; now >= next && guard < 20; guard++)
            {
                repeats++;
                units += repeats > BOOST_AFTER ? BOOST : 1;
                next += INTERVAL;
            }
            if (now >= next) next = now + INTERVAL;
            return units;
        }
    }

    /// Ghi Gần đây cho bước −/+: bấm liên tục không ghi từng bước, chờ người dùng dừng <see cref="DELAY"/> giây rồi ghi giá trị
    /// hiện tại một lần (DebugRegistry.RecordAssignment). Bước sang node khác thì ghi node cũ ngay. Panel và dock mỗi bên một bản.
    internal sealed class StepRecord
    {
        internal const float DELAY = 0.6f;

        private ValueNode node;
        private float due;

        internal void Note(ValueNode stepped, float now)
        {
            if (node != null && node != stepped) Flush();
            node = stepped;
            due = now + DELAY;
        }

        internal void Tick(float now)
        {
            if (node != null && now >= due) Flush();
        }

        /// Ghi ngay bước đang chờ (dừng, đổi trang, đóng panel, dock ẩn).
        internal void Flush()
        {
            var stepped = node;
            node = null;
            if (stepped != null) DebugRegistry.RecordAssignment(stepped);
        }
    }

    /// Phím Shift đang giữ (×10 bước), đọc theo backend nhập đang bật như KeyPressDebuggerAuthenticationTrigger: chỉ Input
    /// System thì UnityEngine.Input ném, phải hỏi Keyboard.
    internal static class HubKeys
    {
        internal static bool ShiftHeld()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var keyboard = Keyboard.current;
            return keyboard != null && keyboard.shiftKey.isPressed;
#else
            return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif
        }
    }
}
