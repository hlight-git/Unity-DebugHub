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

        /// Lớp nền đỏ của row đang lên cò (xem <see cref="Arming"/>).
        internal const string ARM_OVERLAY = "Armed";

        /// Đồng hồ của hẹn giờ (gỡ lên cò, ghi Gần đây, giữ để mở menu; dock ghim dùng chung). Test đổi cái này thay vì chờ thật.
        internal static Func<float> Clock = () => Time.unscaledTime;

        private DebugHubRow inlineTemplate;
        private Arming rowArming;
        private string armedLabel;

        /// Chỗ trong row đang lên cò (null = nút chạy / cả row; `preset:i` = nút đặt sẵn thứ i) và chữ của nó trên nhãn lên cò.
        private string armedKey;
        private string armingNote;
        private readonly StepRecord stepRecord = new();
        private bool confirmedRun;

        /// Xác nhận hai lần bấm trên row; cùng một lớp với chip của dock.
        private Arming RowArming => rowArming ??= new Arming(PaintArmed);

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
            RowArming.Tick(now);
            stepRecord.Tick(now);
            TickLongPress(now);
            TickTooltip(now);
        }

        /// Ghi ngay bước đang chờ (người dùng dừng, đổi trang, đóng panel).
        private void FlushStepRecord() => stepRecord.Flush();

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
        /// "Bấm lần nữa: …", <see cref="Arming.SECONDS"/> giây), bấm lần hai trên cùng row mới chạy.
        ///
        /// <paramref name="key"/>: chỗ bấm trong row (nút đặt sẵn). Lần hai phải đúng chỗ đã lên cò: bấm `+1k` rồi `+10k` là lên cò
        /// lại cho `+10k`, không chạy. <paramref name="note"/> đứng sau "Bấm lần nữa:" trên nhãn.
        internal void ArmOrRun(DebugHubRow row, bool confirm, Action run, string key = null, string note = null)
        {
            if (confirm && ReferenceEquals(RowArming.Armed, row) && armedKey != key) RowArming.Disarm();
            armingNote = note;
            if (!RowArming.Press(row, confirm, Clock()))
            {
                armedKey = key;
                return;
            }
            armedKey = null;
            // Loé trước khi chạy: lệnh đóng panel thì row tắt theo, không sao.
            FlashOverlay.Play(row.transform);
            if (confirm) RunConfirmed(run);
            else run?.Invoke();
        }

        /// Row đang lên cò, null khi không có. Test đọc.
        internal DebugHubRow ArmedRow => RowArming.Armed as DebugHubRow;

        private void PaintArmed(object target, bool armed)
        {
            var row = target as DebugHubRow;
            if (!row) return;
            if (armed)
            {
                armedLabel = row.label ? row.label.text : null;
                if (row.label) row.label.text = Arming.PREFIX + (string.IsNullOrEmpty(armingNote) ? "" : armingNote + " · ") + armedLabel;
                ArmOverlayOf(row).gameObject.SetActive(true);
                return;
            }
            if (row.label && armedLabel != null) row.label.text = armedLabel;
            var overlay = row.transform.Find(ARM_OVERLAY);
            if (overlay) overlay.gameObject.SetActive(false);
        }

        /// Lớp nền đỏ mờ dưới chữ, trên nền row. Một Image con riêng chứ không đổi màu nền row: RowHover tô và trả lại màu nền
        /// theo chuột, đè lên nhau thì mất màu.
        private static Image ArmOverlayOf(DebugHubRow row) => OverlayOf(row, ARM_OVERLAY, Arming.Tint);

        /// Lớp màu phủ cả row, dưới chữ, trên nền (lên cò, chỗ thả khi kéo xếp ghim). Tạo lần đầu, lần sau dùng lại; Reset tắt.
        private static Image OverlayOf(DebugHubRow row, string name, Color color)
        {
            var found = row.transform.Find(name) as RectTransform;
            if (!found)
            {
                found = NewRect(name, row.transform);
                found.anchorMin = Vector2.zero;
                found.anchorMax = Vector2.one;
                found.offsetMin = found.offsetMax = Vector2.zero;
                var image = found.gameObject.AddComponent<Image>();
                image.raycastTarget = false;
            }
            found.SetAsFirstSibling();
            var overlay = found.GetComponent<Image>();
            overlay.color = color;
            return overlay;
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
            icon.color = Palette.Accent;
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
            input.textComponent.color = DebugValues.TryParse(current, type, out _, out _) ? validColor : Palette.Invalid;
            input.onValueChanged.AddListener(value =>
                input.textComponent.color = DebugValues.TryParse(value, type, out _, out _) ? validColor : Palette.Invalid);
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
            if (!NumberStep.Apply(node, units, out var shown, out var error))
            {
                if (error != null) ShowResult($"{label}: {error}", true);
                return;
            }
            controls.SetValueText(shown);
            stepRecord.Note(node, Clock());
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
            controls.SegmentCount = buttons.Length;

            void Paint(string now)
            {
                controls.Selected = values.IndexOf(now);
                for (var i = 0; i < buttons.Length; i++)
                {
                    var on = values[i] == now;
                    // Đang chọn: nền ngả ngọc như chip bật. Palette.Raised gần trùng nền row nên nút đang chọn trông phẳng, nút không chọn (Palette.Sunken,
                    // tối hơn) lại nổi như một nút — đọc ngược.
                    buttons[i].image.color = on ? Palette.AccentWash : Palette.Sunken;
                    var text = buttons[i].GetComponentInChildren<TMP_Text>(true);
                    text.color = on ? Palette.Accent : Palette.MutedColor;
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
                    var builds = Builds;
                    onPick(picked);
                    // Lựa chọn dựng lại trang (mật độ, nấc ngăn kéo): nút của row này đã về pool, trang mới đã tô đúng — tô nữa là tô
                    // nhầm row khác vừa lấy chúng.
                    if (stack.Count != depth || Builds != builds) return;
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
            // Ô nhập cho mọi tham số trừ tham số cuối chọn bằng nút (enum ít lựa chọn, xem InlineArgs.HasChoiceTail).
            var fields = InlineArgs.FieldCount(node);

            // Ô không có nhãn riêng: tên tham số nằm ở dòng phụ của row (và placeholder của ô).
            var names = new string[fields];
            for (var i = 0; i < fields; i++) names[i] = node.Parameters[i].Name;
            var hint = string.Join(", ", names);
            var row = SpawnInline(label, string.IsNullOrEmpty(description) ? hint : $"{description} ({hint})",
                out var controls);

            var size = InlineSizeOf();
            var x = 0f;
            Place(controls.Run, size.Button, size.Height, ref x);
            for (var i = fields - 1; i >= 0; i--) Place(controls.Args[i], size.Value, size.Height, ref x);
            controls.Width = x - CONTROL_GAP;
            controls.ArgTypes = new Type[fields];
            for (var i = 0; i < fields; i++) controls.ArgTypes[i] = node.Parameters[i].Type;

            void RunNow(string key = null, string note = null)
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
                }, key, note);
            }

            for (var i = 0; i < fields; i++)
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
                    ? validColor : Palette.Invalid;
                input.onValueChanged.AddListener(value =>
                {
                    values[index] = value;
                    DebugRegistry.StoreArgs(node, values);
                    input.textComponent.color = DebugValues.TryParse(value, type, out _, out _, allowVars: true)
                        ? validColor : Palette.Invalid;
                    // Biểu tượng ghim theo đối số đang gõ (đặc = đúng bộ này đã ghim).
                    if (row.TryGetComponent<RowPin>(out var pin)) pin.Repaint();
                });
                input.onSubmit.AddListener(_ => RunNow());
            }
            controls.Run.onClick.AddListener(() => RunNow());
            PlaceControls(row, controls);

            if (fields < count)
            {
                AttachArgChoice(row, node, values);
                return;
            }

            // Nút đặt sẵn: tham số đầu = giá trị của nút (ô đầu hiện luôn giá trị đó), rồi chạy như ▶ — đối số lần trước, lên cò.
            var presets = NodeExtras.PresetsOf(node);
            if (presets == null) return;
            AttachPresets(row, presets, false, index =>
            {
                var text = NodeExtras.ArgumentOf(presets[index].Value, node.Parameters[0].Type);
                values[0] = text;
                var first = controls.Args[0];
                first.SetTextWithoutNotify(text);
                first.textComponent.color = InlineTextColor();
                if (row.TryGetComponent<RowPin>(out var pin)) pin.Repaint();
                RunNow("preset:" + index, NodeExtras.LabelOf(presets[index], false));
            });
        }

        /// Tham số cuối chọn bằng nút: hàng nút dưới nhãn (`String | Int | Float`), nút đang chọn sáng. Bấm chỉ đổi lựa chọn — chạy vẫn
        /// là ▶ / Enter. Lựa chọn nhớ như ô nhập (ArgsFor, LastArgs sau khi chạy); chưa có hoặc không đọc được thì lấy giá trị đầu.
        private void AttachArgChoice(DebugHubRow row, ActionNode node, string[] values)
        {
            var last = node.Parameters.Length - 1;
            var names = Enum.GetNames(node.Parameters[last].Type);
            var current = Array.FindIndex(names, name => string.Equals(name, values[last], StringComparison.OrdinalIgnoreCase));
            if (current < 0)
            {
                current = 0;
                values[last] = names[0];
                DebugRegistry.StoreArgs(node, values);
            }

            var strip = AttachChips(row, Array.ConvertAll(names, LogText.Escape), false);
            void Paint()
            {
                for (var i = 0; i < names.Length; i++)
                {
                    var on = i == current;
                    var text = strip.TextOf(i);
                    strip.Chips[i].image.color = on ? Palette.AccentWash : Palette.Sunken;
                    text.color = on ? Palette.Accent : Palette.MutedColor;
                    text.fontStyle = on ? FontStyles.Bold : FontStyles.Normal;
                }
            }
            Paint();
            for (var i = 0; i < names.Length; i++)
            {
                var index = i;
                strip.Chips[i].onClick.AddListener(() =>
                {
                    current = index;
                    values[last] = names[index];
                    DebugRegistry.StoreArgs(node, values);
                    if (row.TryGetComponent<RowPin>(out var pin)) pin.Repaint();
                    Paint();
                });
            }
        }

        #endregion

        #region Stack

        /// Nhãn của row inline hẹp hơn chừng này (đơn vị canvas, ~10 chữ của nhãn row) thì khối điều khiển luôn xuống dòng dưới nhãn —
        /// để cạnh nhau ở cửa sổ hẹp là nhãn bị bẻ từng vài chữ (`Sele / ct / Leve / l`). Rộng hơn mà tên vẫn không vừa một dòng
        /// (`Đọc / PlayerPrefs`) cũng xuống dòng.
        internal const float MIN_LABEL_WIDTH = 320f;

        private const float UNBOUNDED = 100000f;

        /// Sau lượt layout đầu (biết bề ngang thật): row inline nào nhãn quá hẹp thì cho khối điều khiển xuống một dòng riêng ở đáy
        /// row, nhãn lấy lại cả bề ngang; đủ rộng lại (xoay máy, đổi nấc) thì về một dòng. Trước khi xếp dải chip: dải lùi mọi thứ
        /// neo đáy, kể cả khối đã xuống dòng.
        private void StackInlineRows()
        {
            foreach (var row in spawnedRows)
            {
                if (!row || !row.label || !row.gameObject.activeInHierarchy) continue;
                var controls = row.Inline;
                if (!controls || controls.Width <= 0f) continue;
                var label = row.label.rectTransform;
                var beside = controls.Stacked ? label.rect.width - controls.Width - LABEL_GAP : label.rect.width;
                // Bề ngang tên (dòng đầu, không mô tả) nếu không xuống hàng. Bề ngang đo phải "không giới hạn": TMP coi 0 là giới hạn
                // 0, bẻ từng chữ và trả bề ngang của một chữ.
                var name = string.IsNullOrEmpty(row.LabelOnly)
                    ? 0f
                    : row.label.GetPreferredValues(row.LabelOnly, UNBOUNDED, UNBOUNDED).x;
                var wanted = beside < MIN_LABEL_WIDTH || name > beside + 1f;
                if (wanted == controls.Stacked) continue;
                // Dải chip đang lùi các con theo vị trí cũ: trả trước, FlowStrips xếp lại ngay sau.
                if (row.TryGetComponent<ChipStrip>(out var strip)) strip.Unflow();
                SetStacked(row, controls, wanted);
            }
        }

        private void SetStacked(DebugHubRow row, InlineControls controls, bool stacked)
        {
            var group = controls.Group;
            var label = row.label.rectTransform;
            var rect = (RectTransform)row.transform;
            if (stacked)
            {
                var line = InlineSizeOf().Height;
                var added = line + ChipStrip.GAP;
                // Neo hẳn đáy, cao đúng một hàng điều khiển; ngang giữ nguyên (sát mép phải, chừa `…` và ghim).
                group.anchorMax = new Vector2(1f, 0f);
                group.offsetMin = new Vector2(group.offsetMin.x, ChipStrip.GAP);
                group.offsetMax = new Vector2(group.offsetMax.x, ChipStrip.GAP + line);
                label.offsetMin += new Vector2(0f, added);
                label.offsetMax += new Vector2(controls.Width + LABEL_GAP, 0f);
                rect.sizeDelta += new Vector2(0f, added);
                controls.StackedBy = added;
            }
            else
            {
                group.anchorMax = Vector2.one;
                group.offsetMin = new Vector2(group.offsetMin.x, 0f);
                group.offsetMax = new Vector2(group.offsetMax.x, 0f);
                label.offsetMin -= new Vector2(0f, controls.StackedBy);
                label.offsetMax -= new Vector2(controls.Width + LABEL_GAP, 0f);
                rect.sizeDelta -= new Vector2(0f, controls.StackedBy);
                controls.StackedBy = 0f;
            }
            controls.Stacked = stacked;
        }

        #endregion
    }
}
