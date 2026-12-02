using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Điều khiển nhập ngay trên row (nút −/+ và ô giá trị, các nút chọn, ô đối số và ▶). Mỗi row inline mang đủ bộ, mỗi lần dựng
    /// chỉ bật phần cần (<see cref="Hide"/> tắt hết trước). Ref phải nằm trên root của row, như DebugHubRow: bản Instantiate ra
    /// trỏ vào con của chính nó. Panel dựng template một lần (DebugHubPanel.Inline.cs) và điều khiển qua class này.
    [DisallowMultipleComponent]
    internal sealed class InlineControls : MonoBehaviour
    {
        /// Khối bên phải row chứa mọi điều khiển, neo mép phải; panel đặt chiều rộng theo phần đang bật.
        public RectTransform Group;

        public Button Minus;
        public Button Plus;
        public TMP_InputField Value;

        /// Tối đa <see cref="DebugHubPanel.MAX_SEGMENTS"/> nút chọn.
        public Button[] Segments;

        /// Tối đa 2 ô đối số.
        public TMP_InputField[] Args;

        public Button Run;
        public StepperGestures Gestures;

        private readonly StepHold hold = new();
        private int holdUnits;

        /// Chiều rộng khối điều khiển đang bật (panel tính lúc dựng, dùng lại khi nút `…` bật thêm).
        internal float Width { get; set; }

        /// Khối điều khiển đã xuống dòng dưới nhãn (row hẹp: để cạnh nhau thì nhãn bị bẻ từng chữ). Xem DebugHubPanel.StackInlineRows.
        internal bool Stacked { get; set; }

        /// Phần row đã cao thêm khi xuống dòng.
        internal float StackedBy { get; set; }

        /// Chữ đang hiện ở ô giá trị: lần gõ tay sau chỉ chạy khi khác nó (bước bằng −/+ cập nhật nó).
        internal string Shown { get; set; }

        /// Panel gắn: áp <c>units</c> bước (âm = giảm) lên node của row này.
        internal Action<int> OnStep { get; set; }

        /// Số nút chọn đang bật và nút đang sáng (-1 = không nút nào): phím ←/→, Enter trên row đổi lựa chọn.
        internal int SegmentCount { get; set; }
        internal int Selected { get; set; } = -1;

        /// Kiểu của từng ô đối số đang bật (↑/↓ trong ô số tăng/giảm). null khi row không có ô đối số.
        internal Type[] ArgTypes { get; set; }

        /// Row có ô đối số (lệnh 1–2 tham số).
        internal bool HasArgs => ArgTypes != null && ArgTypes.Length > 0;

        /// Row số có −/+.
        internal bool HasStepper => OnStep != null;

        /// Chỉ số ô đối số của <paramref name="field"/>; -1 khi không phải.
        internal int ArgIndexOf(TMP_InputField field)
        {
            if (Args == null || ArgTypes == null || !field) return -1;
            for (var i = 0; i < Args.Length && i < ArgTypes.Length; i++)
            {
                if (Args[i] == field) return i;
            }
            return -1;
        }

        internal bool IsFocused
        {
            get
            {
                if (Value && Value.isFocused) return true;
                if (Args == null) return false;
                foreach (var field in Args)
                {
                    if (field && field.isFocused) return true;
                }
                return false;
            }
        }

        /// Bấm nút −/+ (direction −1/+1): một bước ngay, rồi giữ thì lặp (xem StepHold). <paramref name="shift"/> = ×10 cả lần
        /// bấm lẫn các lần lặp.
        internal void BeginHold(int direction, bool shift, float now)
        {
            holdUnits = direction * (shift ? 10 : 1);
            OnStep?.Invoke(holdUnits);
            hold.Press(now);
        }

        internal void EndHold() => hold.Release();

        /// Đang giữ nút −/+ (lặp bước). Trang Live không dựng lại lúc này.
        internal bool Holding => hold.Down;

        /// Đưa thời gian vào: bước lặp đến hạn thì áp. Update gọi với Time.unscaledTime; test gọi với giờ tự chọn.
        internal void Tick(float now)
        {
            var due = hold.Due(now);
            if (due > 0) OnStep?.Invoke(Math.Sign(holdUnits) * due * (Math.Abs(holdUnits) >= 10 ? 10 : 1));
        }

        /// Một bước từ cuộn chuột / kéo ngang.
        internal void StepBy(int units) => OnStep?.Invoke(units);

        private void Update()
        {
            if (hold.Down) Tick(Time.unscaledTime);
        }

        private void OnDisable() => hold.Release();

        /// Cập nhật chữ ô giá trị mà không bắn onValueChanged (nút −/+ vừa đổi giá trị).
        internal void SetValueText(string text)
        {
            Shown = text;
            if (Value) Value.SetTextWithoutNotify(text);
        }

        /// Tắt mọi điều khiển, gỡ listener và trạng thái giữ. Gọi trước khi cấu hình lại hoặc khi row về pool.
        internal void Hide()
        {
            ReleaseListeners();
            if (Group)
            {
                foreach (Transform child in Group) child.gameObject.SetActive(false);
            }
            if (Gestures) Gestures.enabled = false;
            Width = 0f;
            Stacked = false;
            StackedBy = 0f;
            Shown = null;
            SegmentCount = 0;
            Selected = -1;
            ArgTypes = null;
        }

        /// Row về pool: không giữ closure của trang cũ (node, run) và không giữ nút −/+ đang bị giữ.
        internal void ReleaseListeners()
        {
            hold.Release();
            OnStep = null;
            if (Minus) Minus.onClick.RemoveAllListeners();
            if (Plus) Plus.onClick.RemoveAllListeners();
            if (Run) Run.onClick.RemoveAllListeners();
            if (Value) ReleaseInput(Value);
            if (Segments != null)
            {
                foreach (var segment in Segments)
                {
                    if (segment) segment.onClick.RemoveAllListeners();
                }
            }
            if (Args != null)
            {
                foreach (var field in Args)
                {
                    if (field) ReleaseInput(field);
                }
            }
        }

        private static void ReleaseInput(TMP_InputField field)
        {
            field.onValueChanged.RemoveAllListeners();
            field.onEndEdit.RemoveAllListeners();
            field.onSubmit.RemoveAllListeners();
        }
    }
}
