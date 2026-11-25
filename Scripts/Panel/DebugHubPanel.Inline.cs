using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Row nhập ngay trên dòng: số có −/+, enum / Node.Choice ít lựa chọn thành nút chọn, lệnh 1–2 tham số thành ô nhập + ▶,
    /// và xác nhận hai lần bấm (`.Confirms()`) thay trang xác nhận khi chạy từ một row.
    ///
    /// Ba loại row đầu dựng từ **một** template tạo bằng code từ nhân bản row nút (không thêm vào prefab): bộ điều khiển
    /// nằm ở <see cref="InlineControls"/>, mỗi lần dựng chỉ bật phần cần. Mọi row vẫn sinh từ NodeRenderer.Render.
    public partial class DebugHubPanel
    {
        /// Nút chọn tối đa trong một row; enum / Node.Choice nhiều hơn vẫn là trang chọn.
        internal const int MAX_SEGMENTS = 4;

        /// Tổng độ dài chữ các lựa chọn tối đa để còn vừa một hàng; dài hơn (tên người nhận từ API…) quay về trang chọn.
        private const int SEGMENT_MAX_CHARS = 32;

        private const float CONTROL_GAP = 8f;
        private const float LABEL_GAP = 16f;
        private const float RIGHT_MARGIN = 24f;

        /// Bấm lần đầu một lệnh `.Confirms()` chỉ "lên cò": hết chừng này giây mà chưa bấm lần nữa thì tự gỡ.
        private const float ARM_SECONDS = 2.5f;
        private const string ARM_PREFIX = "Bấm lần nữa: ";
        private const string ARM_OVERLAY = "Armed";

        /// Bước bằng −/+ không ghi Gần đây từng bước: chờ người dùng dừng chừng này giây rồi ghi một lần.
        private const float STEP_RECORD_DELAY = 0.6f;

        private static readonly Color ArmedTint = new(0.90f, 0.28f, 0.30f, 0.32f);

        /// Đồng hồ của hẹn giờ (gỡ lên cò, ghi Gần đây). Test đổi cái này thay vì chờ thật.
        internal static Func<float> Clock = () => Time.unscaledTime;

        private DebugHubRow inlineTemplate;
        private DebugHubRow armedRow;
        private string armedLabel;
        private float armedUntil;
        private ValueNode stepRecordNode;
        private float stepRecordDue;
        private bool confirmedRun;

        /// Lệnh đang chạy là lần bấm thứ hai của xác nhận trên row: trang xác nhận không hiện nữa.
        internal bool IsConfirmed => confirmedRun;

        private readonly struct InlineSize
        {
            public readonly float Height;
            public readonly float Button;
            public readonly float Value;
            public readonly float Pad;

            public InlineSize(float height, float button, float value, float pad)
            {
                Height = height;
                Button = button;
                Value = value;
                Pad = pad;
            }
        }

        /// Thoáng: điều khiển cao đúng bằng row (132 = 44 px ở viewport 360), nút chạm vuông. Gọn: nhỏ hơn, cho chuột.
        private InlineSize InlineSizeOf() => density == DebugHubDensity.Compact
            ? new InlineSize(96f, 96f, 190f, 22f)
            : new InlineSize(ROW_HEIGHT, 132f, 220f, 28f);

        #region Timers

        /// Hẹn giờ của row inline: gỡ "lên cò" quá hạn, ghi Gần đây sau khi dừng bước. Update gọi mỗi frame; test gọi tay.
        internal void TickTimers()
        {
            var now = Clock();
            if (armedRow && now >= armedUntil) Disarm();
            if (stepRecordNode != null && now >= stepRecordDue) FlushStepRecord();
        }

        private void NoteStep(ValueNode node)
        {
            if (stepRecordNode != null && stepRecordNode != node) FlushStepRecord();
            stepRecordNode = node;
            stepRecordDue = Clock() + STEP_RECORD_DELAY;
        }

        /// Ghi ngay bước đang chờ (người dùng dừng, đổi trang, đóng panel).
        private void FlushStepRecord()
        {
            var node = stepRecordNode;
            stepRecordNode = null;
            if (node != null) DebugRegistry.RecordAssignment(node);
        }

        #endregion

        #region Confirm

        /// Chạy <paramref name="run"/> như đã qua bước xác nhận: CommandsPage.Run / NodeRenderer.RunInspect không mở trang xác
        /// nhận trong lúc này. Đồng bộ — cờ tắt ngay khi run xong.
        internal void RunConfirmed(Action run)
        {
            var was = confirmedRun;
            confirmedRun = true;
            try { run?.Invoke(); }
            finally { confirmedRun = was; }
        }

        /// Bấm một row chạy lệnh. Không cần xác nhận thì chạy ngay; cần (`.Confirms()`) thì bấm lần đầu "lên cò" row (nền đỏ, chữ
        /// "Bấm lần nữa: …", <see cref="ARM_SECONDS"/> giây), bấm lần hai trên cùng row mới chạy.
        internal void ArmOrRun(DebugHubRow row, bool confirm, Action run)
        {
            if (!confirm)
            {
                run?.Invoke();
                return;
            }
            if (armedRow == row)
            {
                Disarm();
                RunConfirmed(run);
                return;
            }
            Arm(row);
        }

        /// Row đang lên cò, null khi không có. Test đọc.
        internal DebugHubRow ArmedRow => armedRow;

        private void Arm(DebugHubRow row)
        {
            Disarm();
            armedRow = row;
            armedUntil = Clock() + ARM_SECONDS;
            armedLabel = row.label ? row.label.text : null;
            if (row.label) row.label.text = ARM_PREFIX + armedLabel;
            ArmOverlayOf(row).gameObject.SetActive(true);
        }

        private void Disarm()
        {
            var row = armedRow;
            armedRow = null;
            if (!row) return;
            if (row.label && armedLabel != null) row.label.text = armedLabel;
            var overlay = row.transform.Find(ARM_OVERLAY);
            if (overlay) overlay.gameObject.SetActive(false);
        }

        /// Lớp nền đỏ mờ dưới chữ, trên nền row. Một Image con riêng chứ không đổi màu nền row: RowHover tô và trả lại màu nền
        /// theo chuột, đè lên nhau thì mất màu.
        private static Image ArmOverlayOf(DebugHubRow row)
        {
            var found = row.transform.Find(ARM_OVERLAY) as RectTransform;
            if (!found)
            {
                found = NewRect(ARM_OVERLAY, row.transform);
                found.anchorMin = Vector2.zero;
                found.anchorMax = Vector2.one;
                found.offsetMin = found.offsetMax = Vector2.zero;
                var image = found.gameObject.AddComponent<Image>();
                image.raycastTarget = false;
                image.color = ArmedTint;
            }
            found.SetAsFirstSibling();
            return found.GetComponent<Image>();
        }

        #endregion

        #region Template

        /// Template của row inline: nhân bản row nút (nhãn, nút `…`, nền) cộng khối điều khiển ở mép phải. Tạo một lần ở row
        /// inline đầu tiên; từ đó pool như mọi template.
        private DebugHubRow EnsureInlineTemplate()
        {
            if (inlineTemplate) return inlineTemplate;

            var row = Instantiate(buttonTemplate, buttonTemplate.transform.parent, false);
            row.name = "InlineRow";
            row.gameObject.SetActive(false);
            row.Template = row;

            var controls = row.gameObject.AddComponent<InlineControls>();
            var group = NewRect("Controls", row.transform);
            controls.Group = group;
            controls.Minus = CloneIconButton("Minus", group, DebugHubIcon.Symbol.Minus);
            controls.Value = CloneInput("Value", group);
            controls.Plus = CloneIconButton("Plus", group, DebugHubIcon.Symbol.Plus);
            controls.Segments = new Button[MAX_SEGMENTS];
            for (var i = 0; i < MAX_SEGMENTS; i++) controls.Segments[i] = CloneBack("Segment " + i, group, string.Empty, CHIP_FONT);
            controls.Args = new[] { CloneInput("Arg 0", group), CloneInput("Arg 1", group) };
            controls.Run = CloneIconButton("Run", group, DebugHubIcon.Symbol.Play);

            AddStepButton(controls.Minus, controls, -1);
            AddStepButton(controls.Plus, controls, 1);
            controls.Gestures = row.gameObject.AddComponent<StepperGestures>();
            controls.Gestures.Controls = controls;

            // Ô giá trị là `input` của row, để mọi chỗ coi row số là "row có ô nhập" (Update không dựng lại khi đang gõ, Reset
            // trả kiểu nội dung) chạy đúng với row số mới.
            row.input = controls.Value;
            controls.Hide();
            inlineTemplate = row;
            return row;
        }

        private Button CloneIconButton(string name, Transform parent, DebugHubIcon.Symbol symbol)
        {
            var button = CloneBack(name, parent, string.Empty, CHIP_FONT);
            var holder = NewRect("Icon", button.transform);
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(0.5f, 0.5f);
            holder.sizeDelta = new Vector2(56f, 56f);
            var icon = holder.gameObject.AddComponent<DebugHubIcon>();
            icon.raycastTarget = false;
            icon.symbol = symbol;
            icon.color = AccentColor;
            return button;
        }

        private TMP_InputField CloneInput(string name, Transform parent)
        {
            var clone = Instantiate(inputTemplate.input.gameObject, parent, false);
            clone.name = name;
            clone.SetActive(true);
            var input = clone.GetComponent<TMP_InputField>();
            input.textComponent.alignment = TextAlignmentOptions.Center;
            return input;
        }

        /// Màu chữ hợp lệ của ô nhập inline: lấy từ template (chưa ai tô đỏ), không từ ô của row tái dùng.
        private Color InlineTextColor() => inlineTemplate.input.textComponent.color;

        private static void AddStepButton(Button button, InlineControls owner, int direction)
        {
            var step = button.gameObject.AddComponent<StepButton>();
            step.Owner = owner;
            step.Direction = direction;
        }

        /// Row inline mới, mọi điều khiển đang tắt. Nút bấm cả row không còn nghĩa (chạm vào điều khiển mới có việc): bỏ hiệu
        /// ứng nhấn; Reset trả lại khi row tái dùng.
        private DebugHubRow SpawnInline(string label, string description, out InlineControls controls)
        {
            var row = Spawn(EnsureInlineTemplate(), label, description);
            controls = row.Inline;
            controls.Hide();
            row.button.transition = Selectable.Transition.None;
            return row;
        }

        /// Đặt một điều khiển sát mép phải của khối, <paramref name="x"/> là khoảng đã dùng tính từ mép phải.
        private static void Place(Component control, float width, float height, ref float x)
        {
            control.gameObject.SetActive(true);
            var rect = (RectTransform)control.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(-x, 0f);
            x += width + CONTROL_GAP;
        }

        /// Đặt khối điều khiển ở mép phải row, chừa chỗ cho nút `…` nếu có, và thu nhãn lại cho khỏi đè lên khối.
        private static void PlaceControls(DebugHubRow row, InlineControls controls)
        {
            var right = row.more && row.more.gameObject.activeSelf ? MORE_COLUMN : RIGHT_MARGIN;
            var group = controls.Group;
            group.anchorMin = new Vector2(1f, 0f);
            group.anchorMax = Vector2.one;
            group.pivot = new Vector2(1f, 0.5f);
            group.offsetMin = new Vector2(-(right + controls.Width), 0f);
            group.offsetMax = new Vector2(-right, 0f);
            var label = row.label.rectTransform;
            label.offsetMax = new Vector2(-(right + controls.Width + LABEL_GAP), label.offsetMax.y);
        }

        #endregion

        #region Stepper

        /// Row số ghi được: `tên [−] giá trị [+]`. Bước một lần bấm; giữ thì lặp; Shift ×10; ở Gọn cuộn chuột và kéo ngang trên
        /// nhãn cũng bước. Bấm vào số để gõ tay (chốt bằng Enter / rời ô, qua <paramref name="onSubmit"/> như ô nhập thường).
        internal void AddStepper(string label, ValueNode node, string current, Action<string> onSubmit,
            string description = null)
        {
            var row = SpawnInline(label, description, out var controls);
            var size = InlineSizeOf();
            var x = 0f;
            Place(controls.Plus, size.Button, size.Height, ref x);
            Place(controls.Value, size.Value, size.Height, ref x);
            Place(controls.Minus, size.Button, size.Height, ref x);
            controls.Width = x - CONTROL_GAP;

            var type = node.Declared;
            var input = controls.Value;
            input.contentType = ContentTypeFor(type);
            input.characterLimit = 0;
            if (input.placeholder is TMP_Text placeholder) placeholder.text = DebugValues.ReadableName(type);
            controls.SetValueText(current);

            var validColor = InlineTextColor();
            input.textComponent.color = DebugValues.TryParse(current, type, out _, out _) ? validColor : InvalidColor;
            input.onValueChanged.AddListener(value =>
                input.textComponent.color = DebugValues.TryParse(value, type, out _, out _) ? validColor : InvalidColor);
            input.onEndEdit.AddListener(value =>
            {
                if (input.wasCanceled || value == controls.Shown) return;
                if (!DebugValues.TryParse(value, type, out _, out var error))
                {
                    ShowResult($"{label}: {error}", true);
                    return;
                }
                controls.Shown = value;
                onSubmit(value);
            });

            controls.OnStep = units => ApplyStep(node, label, controls, units);
            controls.Gestures.enabled = density == DebugHubDensity.Compact;
            PlaceControls(row, controls);
        }

        /// Áp <paramref name="units"/> bước lên node: tính từ giá trị đang có (game có thể đã đổi nó), ghi qua DebugRegistry.Run
        /// (không vạch log, không ghi Gần đây từng bước), đọc lại để hiện giá trị setter thật sự giữ. Gần đây ghi một lần sau khi
        /// dừng (<see cref="TickTimers"/>).
        private void ApplyStep(ValueNode node, string label, InlineControls controls, int units)
        {
            object current;
            try { current = node.Get(); }
            catch (Exception exception)
            {
                ShowResult($"{label}: {exception.Unwrap().Message}", true);
                return;
            }
            if (!NumberStep.TryNext(node, current, units, out var text)) return;
            if (!DebugRegistry.Run(node, new[] { text }, out var message))
            {
                ShowResult($"{label}: {message}", true);
                return;
            }

            string shown;
            try { shown = DebugValues.ToText(node.Get()); }
            catch (Exception) { shown = text; }
            controls.SetValueText(shown);
            NoteStep(node);
        }

        #endregion

        #region Segments

        /// Enum / Node.Choice vừa số lựa chọn và độ dài để nằm trong một row.
        internal static bool CanSegment(IReadOnlyList<string> options)
        {
            var count = 0;
            var chars = 0;
            foreach (var option in options)
            {
                if (option == null) continue;
                count++;
                chars += option.Length;
            }
            return count >= 1 && count <= MAX_SEGMENTS && chars <= SEGMENT_MAX_CHARS;
        }

        /// `tên [A][B][C]`: lựa chọn hiện tại sáng. Chọn xong áp ngay qua <paramref name="onPick"/>; <paramref name="read"/> đọc
        /// lại giá trị thật để tô (setter có thể từ chối). Lựa chọn là dữ liệu nên hiện qua Escape, so và trả về vẫn là chuỗi gốc.
        internal void AddSegments(string label, IReadOnlyList<string> options, string current, Action<string> onPick,
            Func<string> read, string description = null)
        {
            var values = new List<string>();
            foreach (var option in options)
            {
                if (option != null) values.Add(option);
            }

            var row = SpawnInline(label, description, out var controls);
            var size = InlineSizeOf();
            var buttons = new Button[values.Count];
            var x = 0f;
            for (var i = values.Count - 1; i >= 0; i--)
            {
                var button = controls.Segments[i];
                buttons[i] = button;
                var text = button.GetComponentInChildren<TMP_Text>(true);
                text.text = LogText.Escape(values[i]);
                var width = Mathf.Max(size.Button, text.preferredWidth + size.Pad * 2f);
                Place(button, width, size.Height, ref x);
            }
            controls.Width = x - CONTROL_GAP;

            void Paint(string now)
            {
                for (var i = 0; i < buttons.Length; i++)
                {
                    var on = values[i] == now;
                    buttons[i].image.color = on ? TabOn : TabOff;
                    var text = buttons[i].GetComponentInChildren<TMP_Text>(true);
                    text.color = on ? AccentColor : Palette.ToColor(Palette.MUTED);
                    text.fontStyle = on ? FontStyles.Bold : FontStyles.Normal;
                }
            }

            Paint(current);
            for (var i = 0; i < buttons.Length; i++)
            {
                var picked = values[i];
                buttons[i].onClick.AddListener(() =>
                {
                    // Node có Confirms() mở trang xác nhận: chưa gán gì thì chưa đổi chỗ sáng.
                    var depth = stack.Count;
                    onPick(picked);
                    if (stack.Count != depth) return;
                    string now;
                    try { now = read != null ? read() : picked; }
                    catch (Exception) { now = picked; }
                    Paint(now);
                });
            }
            PlaceControls(row, controls);
        }

        #endregion

        #region Args

        /// Lệnh 1–2 tham số đơn giản: `tên [ô] [ô] [▶]`. Enter trong ô hoặc ▶ chạy; đối số lần trước (rồi tới `.Defaults()`) điền
        /// sẵn và nhớ qua phiên (<see cref="LastArgs"/>). `.Confirms()` thì ▶ lần đầu chỉ lên cò row.
        internal void AddArgsAction(string label, ActionNode node, Action<DebugNode, string[]> run,
            string description = null)
        {
            LastArgs.Restore(node);
            var values = DebugRegistry.ArgsFor(node);
            var count = node.Parameters.Length;

            // Ô không có nhãn riêng: tên tham số nằm ở dòng phụ của row.
            var names = new string[count];
            for (var i = 0; i < count; i++) names[i] = node.Parameters[i].Name;
            var hint = string.Join(", ", names);
            var row = SpawnInline(label, string.IsNullOrEmpty(description) ? hint : $"{description} ({hint})",
                out var controls);

            var size = InlineSizeOf();
            var x = 0f;
            Place(controls.Run, size.Button, size.Height, ref x);
            for (var i = count - 1; i >= 0; i--) Place(controls.Args[i], size.Value, size.Height, ref x);
            controls.Width = x - CONTROL_GAP;

            void RunNow()
            {
                for (var i = 0; i < count; i++)
                {
                    if (DebugValues.TryParse(values[i], node.Parameters[i].Type, out _, out var error, allowVars: true))
                        continue;
                    ShowResult($"{node.Parameters[i].Name}: {error}", true);
                    return;
                }
                var snapshot = (string[])values.Clone();
                DebugRegistry.StoreArgs(node, values);
                ArmOrRun(row, node.Confirm, () =>
                {
                    LastArgs.Set(node, snapshot);
                    run(node, snapshot);
                });
            }

            for (var i = 0; i < count; i++)
            {
                var index = i;
                var type = node.Parameters[i].Type;
                var input = controls.Args[i];
                var shape = Nullable.GetUnderlyingType(type) ?? type;
                input.contentType = ContentTypeFor(shape);
                input.characterLimit = 0;
                if (input.placeholder is TMP_Text placeholder) placeholder.text = node.Parameters[i].Name;
                input.SetTextWithoutNotify(values[i]);

                var validColor = InlineTextColor();
                input.textComponent.color = DebugValues.TryParse(values[i], type, out _, out _, allowVars: true)
                    ? validColor : InvalidColor;
                input.onValueChanged.AddListener(value =>
                {
                    values[index] = value;
                    DebugRegistry.StoreArgs(node, values);
                    input.textComponent.color = DebugValues.TryParse(value, type, out _, out _, allowVars: true)
                        ? validColor : InvalidColor;
                });
                input.onSubmit.AddListener(_ => RunNow());
            }
            controls.Run.onClick.AddListener(RunNow);
            PlaceControls(row, controls);
        }

        #endregion
    }
}
