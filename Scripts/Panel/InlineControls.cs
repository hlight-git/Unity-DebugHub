using System;
using UnityEngine;
using UnityEngine.UIElements;
using PointerType = UnityEngine.UIElements.PointerType;

namespace Hlight.Debug.Hub
{
    /// Điều khiển nhập ngay trên row: nút −/+ và ô giá trị (row số), nút chọn (enum / Node.Choice ít lựa chọn), ô đối số và ▶ (lệnh
    /// 1–2 tham số). Mỗi row inline chỉ dựng phần nó cần, một lần; lượt vá (spec ⑦) chỉ gán lại hành động và chữ — element gọi qua
    /// các field ở đây (<see cref="OnStep"/>, <see cref="OnPick"/>, <see cref="OnRun"/>, <see cref="OnArg"/>).
    ///
    /// Khối điều khiển (<see cref="Group"/>) nằm cạnh cột chữ trong một hàng flex-wrap: nhãn có bề ngang tối thiểu (xem
    /// DebugHubPanel.FitInline), không đủ chỗ thì cả khối xuống dòng dưới nhãn — thay cho StackInlineRows của bản uGUI.
    internal sealed class InlineControls
    {
        /// Kéo ngang trên nhãn: chừng này pixel một bước (như bản uGUI).
        internal const float PIXELS_PER_STEP = 6f;

        /// Kéo quá chừng này mới quyết định ngang (tua giá trị) hay dọc (cuộn trang). Nhỏ hơn ngưỡng 20 của MouseDragScroll: tua
        /// giành pointer trước khi trang kịp cuộn.
        private const float DECIDE = 12f;

        private readonly DebugHubPanel owner;
        private readonly StepHold hold = new();
        private int holdUnits;

        /// Hàng chứa cột chữ + khối điều khiển (+ dải chip dưới nhãn). Cử chỉ của Gọn (cuộn chuột, kéo ngang) gắn ở đây.
        internal readonly VisualElement Body;

        /// Khối điều khiển, mép phải hàng.
        internal readonly VisualElement Group;

        internal VisualElement Minus;
        internal VisualElement Plus;
        internal TextField Value;

        /// Chip số của dock ghim: giá trị chỉ đọc giữa −/+ (không gõ được trên chip); null ở row.
        internal Label Readout;

        /// Bắt đầu giữ −/+: ai đưa nhịp lặp vào (<see cref="Tick"/>). Null = panel chủ (row); dock ghim gắn hàm của nó — panel đóng
        /// lúc dock hiện, không có Update nào của panel chạy.
        internal Action<InlineControls> Held;

        /// Nút chọn (tối đa <see cref="DebugHubPanel.MAX_SEGMENTS"/>); null ở row không có.
        internal Button[] Segments;

        /// Ô đối số (1–2); null ở row không có.
        internal TextField[] Args;

        internal Button Run;

        /// Áp <c>units</c> bước (âm = giảm) lên node của row. Panel gán mỗi lượt.
        internal Action<int> OnStep;

        /// Chọn nút thứ i. Panel gán mỗi lượt.
        internal Action<int> OnPick;

        /// ▶ / Enter trong ô đối số. Panel gán mỗi lượt.
        internal Action OnRun;

        /// Ô đối số thứ i vừa đổi chữ. Panel gán mỗi lượt.
        internal Action<int, string> OnArg;

        /// Chữ đang hiện ở ô giá trị: lần gõ tay sau chỉ chạy khi khác nó (bước bằng −/+ cập nhật nó).
        internal string Shown { get; set; }

        /// Ô giá trị: kiểu và nhãn (lời lỗi) của lượt mới nhất; chốt bằng Enter / rời ô qua <see cref="OnSubmit"/>.
        internal Type ValueType;
        internal Action<string> OnSubmit;

        /// Stepper của panel: node / nhãn / hàm gán của lượt mới nhất (OnStep / OnSubmit tạo một lần, đọc từ đây).
        internal ValueNode StepNode;
        internal string StepLabel;
        internal Action<string> StepSubmit;

        /// Lần kiểm (tô đỏ) gần nhất của ô stepper: chữ, kiểu, kết quả.
        internal string StepCheckedText;
        internal Type StepCheckedType;
        internal bool StepCheckedValid;

        /// Nút chọn của panel: hàm gán và hàm đọc lại giá trị thật của lượt mới nhất (OnPick tạo một lần, đọc từ đây).
        internal Action<string> PickAction;
        internal Func<string> PickRead;

        /// Số nút chọn đang dùng và nút đang sáng (-1 = không nút nào).
        internal int SegmentCount { get; set; }
        internal int Selected { get; private set; } = -1;

        /// Kiểu của từng ô đối số, và chữ đã kiểm (tô đỏ) lần cuối của từng ô: chữ không đổi thì lượt vá khỏi kiểm lại.
        internal Type[] ArgTypes { get; set; }
        internal string[] ArgChecked;

        /// Row đối số của panel: node / đối số / hàm chạy của lượt mới nhất (OnArg / OnRun / nút đặt sẵn / chip chọn tạo một lần, đọc từ
        /// đây). <see cref="ArgsSeeded"/>: <see cref="ArgsValues"/> là bộ mặc định chưa nhớ ở registry — lượt vá dùng lại thay vì xin
        /// mảng mới.
        internal ActionNode ArgsNode;
        internal string[] ArgsValues;
        internal bool ArgsSeeded;
        internal Action<DebugNode, string[]> ArgsRun;
        internal System.Collections.Generic.IReadOnlyList<NodePreset> ArgPresets;
        internal Action<int> ArgPresetPress;
        internal Type ArgChoiceType;
        internal string[] ArgChoiceNames;
        internal Action<int> ArgChoicePress;

        /// Dòng phụ đã ghép của row đối số và thứ nó ghép từ (danh sách tham số, số ô, mô tả).
        internal string ArgsText;
        internal DebugParameter[] ArgsTextParameters;
        internal int ArgsTextFields;
        internal string ArgsTextDescription;

        internal bool HasArgs => Args != null;
        internal bool HasStepper => Minus != null;

        /// Cuộn chuột / kéo ngang bước giá trị — chỉ Gọn (chuột). Panel gán mỗi lượt theo mật độ.
        internal bool GesturesEnabled { get; set; }

        /// Đang giữ nút −/+ (lặp bước). Trang Live không dựng lại lúc này.
        internal bool Holding => hold.Down;

        internal InlineControls(DebugHubPanel owner, VisualElement body)
        {
            this.owner = owner;
            Body = body;
            Group = new VisualElement { name = "Controls" };
            Group.AddToClassList("inline");
            Body.Add(Group);
        }

        #region Dựng (một lần mỗi row)

        internal void BuildStepper()
        {
            Minus = StepButton("Minus", DebugHubIcon.Symbol.Minus, -1);
            Value = NewField("Value");
            Group.Add(Value);
            Ui.OnSubmit(Value, value => OnSubmit?.Invoke(value));
            Plus = StepButton("Plus", DebugHubIcon.Symbol.Plus, 1);
            Group.Add(Plus);
            AttachGestures();
        }

        /// `[−] giá trị [+]` với giá trị chỉ đọc (chip số của dock ghim). Không có cử chỉ của Gọn: chip nhỏ, cuộn chuột là cuộn dock.
        internal void BuildReadout(Label readout)
        {
            Minus = StepButton("Minus", DebugHubIcon.Symbol.Minus, -1);
            Readout = readout;
            Group.Add(readout);
            Plus = StepButton("Plus", DebugHubIcon.Symbol.Plus, 1);
        }

        internal void BuildSegments()
        {
            Segments = new Button[DebugHubPanel.MAX_SEGMENTS];
            for (var i = 0; i < Segments.Length; i++)
            {
                var index = i;
                var segment = Ui.NewButton("Segment " + i, "inline__segment", () => OnPick?.Invoke(index));
                segment.Show(false);
                Segments[i] = segment;
                Group.Add(segment);
            }
        }

        internal void BuildArgs(int count)
        {
            Args = new TextField[count];
            for (var i = 0; i < count; i++)
            {
                var index = i;
                var field = NewField("Arg " + i);
                field.RegisterValueChangedCallback(e => OnArg?.Invoke(index, e.newValue));
                // Enter là một lần bấm ▶. Không chạy khi rời ô: rời ô chỉ là giữ chữ (như onSubmit của TMP, khác onEndEdit).
                field.RegisterCallback<KeyDownEvent>(e =>
                {
                    if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) OnRun?.Invoke();
                }, TrickleDown.TrickleDown);
                // Nút Xong của bàn phím ảo = Enter (onSubmit của TMP); Huỷ / chạm ra ngoài thì không chạy.
                SoftKeyboard.Attach(field, () => OnRun?.Invoke());
                Args[i] = field;
                Group.Add(field);
            }
            Run = Ui.NewButton("Run", "inline__button", () => OnRun?.Invoke());
            Run.Add(new DebugHubIcon(DebugHubIcon.Symbol.Play));
            Group.Add(Run);
        }

        private VisualElement StepButton(string name, DebugHubIcon.Symbol symbol, int direction)
        {
            var button = new VisualElement { name = name };
            button.AddToClassList("inline__button");
            button.Add(new DebugHubIcon(symbol));
            button.AddManipulator(new StepPress(this, direction));
            Group.Add(button);
            return button;
        }

        private static TextField NewField(string name)
        {
            var field = new TextField { name = name };
            field.AddToClassList("inline__field");
            return field;
        }

        #endregion

        #region Bước

        /// Bấm nút −/+ (direction −1/+1): một bước ngay, rồi giữ thì lặp (xem StepHold). <paramref name="shift"/> = ×10 cả lần
        /// bấm lẫn các lần lặp.
        internal void BeginHold(int direction, bool shift, float now)
        {
            holdUnits = direction * (shift ? 10 : 1);
            OnStep?.Invoke(holdUnits);
            hold.Press(now);
            if (Held != null) Held(this);
            else owner?.HoldStarted(this);
        }

        internal void EndHold() => hold.Release();

        /// Đưa thời gian vào: bước lặp đến hạn thì áp. Panel gọi mỗi frame lúc đang giữ; test gọi với giờ tự chọn.
        internal void Tick(float now)
        {
            var due = hold.Due(now);
            if (due > 0) OnStep?.Invoke(Math.Sign(holdUnits) * due * (Math.Abs(holdUnits) >= 10 ? 10 : 1));
        }

        /// Một bước từ cuộn chuột / kéo ngang.
        internal void StepBy(int units) => OnStep?.Invoke(units);

        private float carried;

        /// Cộng dồn <paramref name="deltaX"/> pixel; đủ 6 là một bước (phần dư giữ cho lần sau).
        internal void Scrub(float deltaX, bool shift)
        {
            carried += deltaX;
            var steps = (int)(carried / PIXELS_PER_STEP);
            if (steps == 0) return;
            carried -= steps * PIXELS_PER_STEP;
            StepBy(steps * (shift ? 10 : 1));
        }

        /// Cập nhật chữ ô giá trị mà không bắn sự kiện (nút −/+ vừa đổi giá trị).
        internal void SetValueText(string text)
        {
            Shown = text;
            Value?.SetValueWithoutNotify(text ?? string.Empty);
            if (Readout != null) Readout.text = LogText.Escape(text ?? string.Empty);
        }

        #endregion

        #region Nút chọn

        /// Đặt chữ cho <paramref name="count"/> nút đầu, nút dư ẩn. false khi số nút đổi (lượt vá: cấu trúc đổi).
        internal bool SetSegments(System.Collections.Generic.IReadOnlyList<string> labels)
        {
            var same = labels.Count == SegmentCount;
            for (var i = 0; i < Segments.Length; i++)
            {
                var used = i < labels.Count;
                Segments[i].Show(used);
                if (used && Segments[i].text != labels[i]) Segments[i].text = labels[i];
            }
            SegmentCount = labels.Count;
            return same;
        }

        /// Lựa chọn (chuỗi gốc) mà chữ của nút đang hiện.
        internal System.Collections.Generic.List<string> Options;

        /// Lựa chọn lượt này (bỏ phần tử null) giống hệt danh sách đang hiện — so tại chỗ, không dựng danh sách mới.
        internal bool SameOptions(System.Collections.Generic.IReadOnlyList<string> options)
        {
            if (Options == null) return false;
            var n = 0;
            for (var i = 0; i < options.Count; i++)
            {
                var option = options[i];
                if (option == null) continue;
                if (n >= Options.Count || Options[n] != option) return false;
                n++;
            }
            return n == Options.Count;
        }

        internal void Select(int index)
        {
            Selected = index;
            for (var i = 0; i < SegmentCount; i++) Segments[i].EnableInClassList("inline__segment--on", i == index);
        }

        #endregion

        #region Cử chỉ của Gọn

        private bool pressing;
        private bool scrubbing;
        private Vector2 start;
        private float lastX;

        /// Cuộn chuột trên row = một bước; kéo ngang trên nhãn = tua giá trị. Kéo dọc, hoặc kéo bắt đầu trên điều khiển, để nguyên
        /// cho vùng cuộn (MouseDragScroll) — không mất kéo-cuộn bằng chuột.
        private void AttachGestures()
        {
            Body.RegisterCallback<WheelEvent>(e =>
            {
                if (!GesturesEnabled || e.delta.y == 0f) return;
                // UI Toolkit: lăn lên là delta âm (bản uGUI: scrollDelta dương) — lăn lên tăng.
                StepBy((e.delta.y < 0f ? 1 : -1) * (e.shiftKey ? 10 : 1));
                e.StopPropagation();
            });
            Body.RegisterCallback<PointerDownEvent>(e =>
            {
                pressing = GesturesEnabled && e.button == 0 && e.pointerType == PointerType.mouse &&
                           !(e.target is VisualElement hit && Group.Contains(hit));
                scrubbing = false;
                start = e.position;
            });
            Body.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!pressing) return;
                if ((e.pressedButtons & 1) == 0)
                {
                    EndScrub(e.pointerId);
                    return;
                }
                if (!scrubbing)
                {
                    var delta = (Vector2)e.position - start;
                    // Sàn DECIDE (chuột); điện thoại: touch slop 8 dp, để rung tay lúc chạm không thành tua giá trị.
                    var decide = Ui.Slop(Body, e.pointerType, DECIDE);
                    if (Mathf.Abs(delta.x) < decide && Mathf.Abs(delta.y) < decide) return;
                    if (Mathf.Abs(delta.x) <= Mathf.Abs(delta.y))
                    {
                        pressing = false;
                        return;
                    }
                    scrubbing = true;
                    carried = 0f;
                    lastX = start.x;
                    // hub-drag: MouseDragScroll thấy row đang giữ pointer là phần tử tự kéo, không giành lại để cuộn.
                    Body.AddToClassList("hub-drag");
                    Body.CapturePointer(e.pointerId);
                }
                Scrub(e.position.x - lastX, e.shiftKey);
                lastX = e.position.x;
                e.StopPropagation();
            });
            Body.RegisterCallback<PointerUpEvent>(e => EndScrub(e.pointerId));
            Body.RegisterCallback<PointerCaptureOutEvent>(_ => EndScrub(-1));
        }

        private void EndScrub(int pointerId)
        {
            pressing = false;
            scrubbing = false;
            Body.RemoveFromClassList("hub-drag");
            if (pointerId >= 0 && Body.HasPointerCapture(pointerId)) Body.ReleasePointer(pointerId);
        }

        #endregion

        /// Nút −/+: bước đầu chạy lúc đè chứ không lúc nhả, nên giữ lặp được; nhả, mất pointer (vùng cuộn giành khi kéo) là thôi lặp.
        private sealed class StepPress : PointerManipulator
        {
            private readonly InlineControls owner;
            private readonly int direction;

            internal StepPress(InlineControls owner, int direction)
            {
                this.owner = owner;
                this.direction = direction;
                activators.Add(new ManipulatorActivationFilter { button = MouseButton.LeftMouse });
            }

            protected override void RegisterCallbacksOnTarget()
            {
                target.RegisterCallback<PointerDownEvent>(OnDown);
                target.RegisterCallback<PointerUpEvent>(OnUp);
                target.RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
            }

            protected override void UnregisterCallbacksFromTarget()
            {
                target.UnregisterCallback<PointerDownEvent>(OnDown);
                target.UnregisterCallback<PointerUpEvent>(OnUp);
                target.UnregisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
            }

            private void OnDown(PointerDownEvent e)
            {
                if (!CanStartManipulation(e)) return;
                target.CapturePointer(e.pointerId);
                target.AddToClassList("inline__button--down");
                owner.BeginHold(direction, e.shiftKey, DebugHubPanel.Clock());
                e.StopPropagation();
            }

            private void OnUp(PointerUpEvent e)
            {
                End();
                if (target.HasPointerCapture(e.pointerId)) target.ReleasePointer(e.pointerId);
            }

            private void OnCaptureOut(PointerCaptureOutEvent _) => End();

            private void End()
            {
                target.RemoveFromClassList("inline__button--down");
                owner.EndHold();
            }
        }
    }
}
