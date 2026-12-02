using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Row nhập ngay trên dòng: số có −/+, enum / Node.Choice ít lựa chọn thành nút chọn, lệnh 1–2 tham số thành ô nhập + ▶, dải chip
    /// (nút đặt sẵn, hàng chọn tham số cuối, bộ ghim), và xác nhận hai lần bấm (`.Confirms()`) thay trang xác nhận khi chạy từ một row.
    ///
    /// Cả ba loại row inline vá được tại chỗ (D3, spec ⑦): khoá kind + nhãn như row thường; số nút chọn / số ô / có-không dải chip đổi
    /// là cấu trúc đổi, dựng lại. Ô đang gõ và nút −/+ đang giữ không bị lượt vá đè chữ.
    public partial class DebugHubPanel
    {
        /// Số nút chọn tối đa trong một row (enum / Node.Choice ít lựa chọn).
        internal const int MAX_SEGMENTS = 4;

        /// Tổng số ký tự của mọi lựa chọn để còn nằm vừa một row; dài hơn (tên người nhận từ API…) quay về trang chọn.
        private const int SEGMENT_MAX_CHARS = 32;

        /// Nhãn của row inline hẹp hơn chừng này (đơn vị canvas, ~10 chữ của nhãn row) thì khối điều khiển xuống dòng dưới nhãn — để
        /// cạnh nhau ở cửa sổ hẹp là nhãn bị bẻ từng vài chữ (`Sele / ct / Leve / l`). Rộng hơn mà tên vẫn không vừa một dòng cũng
        /// xuống dòng (xem FitInline).
        internal const float MIN_LABEL_WIDTH = 320f;

        /// Giờ thật dùng cho lên cò / giữ dòng / hẹn giờ. Test thay bằng đồng hồ giả.
        internal static Func<float> Clock = () => Time.unscaledTime;

        private Arming rowArming;
        private string armedLabel;

        /// Chỗ trong row đang lên cò (null = nút chạy / cả row; `preset:i` = nút đặt sẵn thứ i) và chữ của nó trên nhãn lên cò.
        private string armedKey;
        private string armingNote;
        private string armedNote;
        private readonly StepRecord stepRecord = new();
        private bool confirmedRun;

        /// Khối −/+ đang giữ (một con trỏ một lúc): panel đưa nhịp lặp vào mỗi frame.
        private InlineControls holding;

        /// Xác nhận hai lần bấm trên row; cùng một lớp với chip của dock.
        private Arming RowArming => rowArming ??= new Arming(PaintArmed);

        /// Lệnh đang chạy là lần bấm thứ hai của xác nhận trên row: trang xác nhận không hiện nữa.
        internal bool IsConfirmed => confirmedRun;

        /// Row đang lên cò, null khi không có. Test đọc.
        internal DebugHubRow ArmedRow => rowArming?.Armed as DebugHubRow;

        #region Timers

        /// Hẹn giờ của row: gỡ "lên cò" quá hạn, ghi Gần đây sau khi dừng bước, lặp bước khi giữ −/+, tooltip. Update gọi mỗi frame;
        /// test gọi tay.
        internal void TickTimers()
        {
            var now = Clock();
            rowArming?.Tick(now);
            stepRecord.Tick(now);
            if (holding != null)
            {
                if (holding.Holding) holding.Tick(now);
                else holding = null;
            }
            TickTooltip(now);
            TickLongPress(now);
        }

        /// Ghi ngay bước đang chờ (người dùng dừng, đổi trang, đóng panel).
        private void FlushStepRecord() => stepRecord.Flush();

        internal void HoldStarted(InlineControls controls) => holding = controls;

        /// Đang lên cò hoặc đang giữ −/+: trang Live bỏ nhịp dựng lại (mất cò = bấm lần hai thành lần đầu; dựng lại nhả nút).
        private bool InlineBusy => rowArming?.Armed != null || (holding != null && holding.Holding);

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
        /// "Bấm lần nữa: …", <see cref="Arming.SECONDS"/> giây), bấm lần hai trên cùng row mới chạy. Chạy thì row loé.
        ///
        /// <paramref name="key"/>: chỗ bấm trong row (nút đặt sẵn). Lần hai phải đúng chỗ đã lên cò: bấm `+1k` rồi `+10k` là lên cò
        /// lại cho `+10k`, không chạy. <paramref name="note"/> đứng sau "Bấm lần nữa:" trên nhãn.
        internal void ArmOrRun(DebugHubRow row, bool confirm, Action run, string key = null, string note = null)
        {
            if (confirm && row != null && ReferenceEquals(RowArming.Armed, row) && armedKey != key) RowArming.Disarm();
            armingNote = note;
            if (!RowArming.Press(row, confirm, Clock()))
            {
                armedKey = key;
                return;
            }
            armedKey = null;
            // Loé trước khi chạy: lệnh đóng panel thì row rời panel theo, không sao.
            row?.Flash();
            if (confirm) RunConfirmed(run);
            else run?.Invoke();
        }

        private void PaintArmed(object target, bool armed)
        {
            if (target is not DebugHubRow row) return;
            if (armed)
            {
                armedNote = armingNote;
                armedLabel = row.label?.text;
                if (row.label != null) row.label.text = ArmedText(armedLabel);
                row.SetArmed(true);
                return;
            }
            if (row.label != null && armedLabel != null) row.label.text = armedLabel;
            armedLabel = null;
            row.SetArmed(false);
        }

        private string ArmedText(string label) =>
            Arming.PREFIX + (string.IsNullOrEmpty(armedNote) ? string.Empty : armedNote + " · ") + label;

        #endregion

        #region Row inline

        /// Row inline: hàng (Body) gồm cột chữ + khối điều khiển, `…` (nếu có) ở mép phải ngoài hàng. Nút bấm cả row không có — chạm
        /// vào điều khiển mới có việc.
        private DebugHubRow AcquireInline(string kind, string label, string description, out InlineControls controls,
            out bool fresh)
        {
            var row = Acquire(kind, "inline", label, out fresh);
            if (fresh)
            {
                var body = new VisualElement { name = "Body" };
                body.AddToClassList("row__body");
                row.Add(body);
                Column(body, row);
                WatchLabel(row);
                row.Inline = new InlineControls(this, body);
            }
            controls = row.Inline;
            SetLabel(row, label, description);
            return row;
        }

        /// Cột chữ của row inline giữ ít nhất bề ngang của tên (một dòng, không kể mô tả) và <see cref="MIN_LABEL_WIDTH"/>: hàng
        /// flex-wrap đặt khối điều khiển cạnh nhãn khi đủ chỗ, không thì cả khối xuống dòng và nhãn lấy lại cả bề ngang. Tên chỉ đo
        /// được khi nhãn đã có style (sau layout) — chạy ở GeometryChanged của nhãn.
        private static void FitInline(DebugHubRow row)
        {
            if (row.Inline == null || row.label == null || row.column == null) return;
            var name = string.IsNullOrEmpty(row.LabelOnly)
                ? 0f
                : row.label.MeasureTextSize(row.LabelOnly, 0f, VisualElement.MeasureMode.Undefined, 0f,
                    VisualElement.MeasureMode.Undefined).x;
            if (float.IsNaN(name)) return;
            var basis = Mathf.Ceil(Mathf.Max(MIN_LABEL_WIDTH, name + 2f));
            var current = row.column.style.flexBasis;
            if (current.keyword == StyleKeyword.Undefined && Mathf.Abs(current.value.value - basis) < 1f) return;
            row.column.style.flexBasis = basis;
        }

        #endregion

        #region Stepper

        /// Row số ghi được: `tên [−] giá trị [+]`. Bước một lần bấm; giữ thì lặp; Shift ×10; ở Gọn cuộn chuột và kéo ngang trên nhãn
        /// cũng bước. Bấm vào số để gõ tay (chốt bằng Enter / rời ô, qua <paramref name="onSubmit"/> như ô nhập thường).
        internal void AddStepper(string label, ValueNode node, string current, Action<string> onSubmit,
            string description = null)
        {
            var row = AcquireInline("stepper", label, description, out var controls, out var fresh);
            var type = node.Declared;
            if (fresh)
            {
                controls.BuildStepper();
                var input = row.input = controls.Value;
                input.keyboardType = KeyboardFor(type);
                // Giá trị trước placeholder (xem AddField).
                controls.SetValueText(current);
                input.textEdition.placeholder = DebugValues.ReadableName(type);
                input.RegisterValueChangedCallback(e =>
                    input.EnableInClassList("inline__field--invalid",
                        !DebugValues.TryParse(e.newValue, row.Inline.ValueType, out _, out _)));
            }
            else if (controls.Value == null || controls.ValueType != type) patchFailed = true;

            controls.ValueType = type;
            controls.GesturesEnabled = density == DebugHubDensity.Compact;
            controls.OnStep = units => ApplyStep(node, label, controls, units);
            controls.OnSubmit = value =>
            {
                if (clearing || controls.Value.panel == null || value == controls.Shown) return;
                if (!DebugValues.TryParse(value, type, out _, out var error))
                {
                    ShowResult($"{label}: {error}", true);
                    return;
                }
                controls.Shown = value;
                onSubmit(value);
            };
            // Ô đang gõ hay nút đang giữ: không đè chữ (lượt vá chỉ đổi callback). Còn lại luôn theo game.
            if (!fresh && !Focused(controls.Value) && !controls.Holding && controls.Shown != current)
            {
                if (string.IsNullOrEmpty(current) || string.IsNullOrEmpty(controls.Value.value)) patchFailed = true;
                else controls.SetValueText(current);
            }
            controls.Value.EnableInClassList("inline__field--invalid",
                !DebugValues.TryParse(controls.Value.value, type, out _, out _));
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
            controls.Value?.RemoveFromClassList("inline__field--invalid");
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
            var values = new List<string>(options.Count);
            foreach (var option in options)
            {
                if (option != null) values.Add(option);
            }

            var row = AcquireInline("segments", label, description, out var controls, out var fresh);
            if (fresh) controls.BuildSegments();
            else if (controls.Segments == null) patchFailed = true;
            if (controls.Segments == null) return;

            // Chữ của nút chỉ dựng lại khi lựa chọn đổi (Escape cấp phát): nhịp Live thường chỉ đổi chỗ sáng.
            if (fresh || !controls.SameOptions(values))
            {
                var shown = new string[values.Count];
                for (var i = 0; i < shown.Length; i++) shown[i] = LogText.Escape(values[i]);
                if (!controls.SetSegments(shown) && !fresh) patchFailed = true;
                controls.Options = values;
            }
            controls.Select(values.IndexOf(current));
            controls.OnPick = index =>
            {
                if (index < 0 || index >= values.Count) return;
                var picked = values[index];
                // Node có Confirms() mở trang xác nhận: chưa gán gì thì chưa đổi chỗ sáng. Lựa chọn dựng lại trang (mật độ, nấc
                // ngăn kéo): row này đã rời panel, trang mới đã tô đúng.
                var depth = stack.Count;
                onPick(picked);
                if (stack.Count != depth || row.panel == null) return;
                string now;
                try { now = read != null ? read() : picked; }
                catch (Exception) { now = picked; }
                controls.Select(values.IndexOf(now));
            };
        }

        #endregion

        #region Args

        /// Lệnh 1–2 tham số đơn giản: `tên [ô] [ô] [▶]`. Enter trong ô hoặc ▶ chạy; đối số lần trước (rồi tới `.Defaults()`) điền
        /// sẵn và nhớ qua phiên (<see cref="LastArgs"/>). `.Confirms()` thì ▶ lần đầu chỉ lên cò row. ▶ là icon vẽ (DebugHubIcon),
        /// không phải ký tự: font hệ thống có thể thiếu glyph U+25B6.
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
            var row = AcquireInline("args", label, string.IsNullOrEmpty(description) ? hint : $"{description} ({hint})",
                out var controls, out var fresh);

            if (fresh)
            {
                controls.BuildArgs(fields);
                controls.ArgTypes = new Type[fields];
                for (var i = 0; i < fields; i++)
                {
                    var type = node.Parameters[i].Type;
                    controls.ArgTypes[i] = type;
                    var input = controls.Args[i];
                    input.keyboardType = KeyboardFor(Nullable.GetUnderlyingType(type) ?? type);
                    input.SetValueWithoutNotify(values[i] ?? string.Empty);
                    input.textEdition.placeholder = node.Parameters[i].Name;
                }
            }
            else if (controls.Args == null || controls.Args.Length != fields) patchFailed = true;
            if (controls.Args == null || controls.Args.Length != fields) return;

            for (var i = 0; i < fields; i++)
            {
                var input = controls.Args[i];
                var type = node.Parameters[i].Type;
                if (!fresh && !Focused(input) && input.value != (values[i] ?? string.Empty))
                {
                    if (string.IsNullOrEmpty(values[i]) || input.value.Length == 0) patchFailed = true;
                    else input.SetValueWithoutNotify(values[i]);
                }
                input.EnableInClassList("inline__field--invalid",
                    !DebugValues.TryParse(input.value, type, out _, out _, allowVars: true));
            }

            controls.OnArg = (index, value) =>
            {
                values[index] = value;
                DebugRegistry.StoreArgs(node, values);
                // Biểu tượng ghim theo đối số đang gõ: đặc = đúng bộ này đã ghim.
                row.Pin?.Repaint();
                controls.Args[index].EnableInClassList("inline__field--invalid",
                    !DebugValues.TryParse(value, node.Parameters[index].Type, out _, out _, allowVars: true));
            };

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

            controls.OnRun = () => RunNow();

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
                first.SetValueWithoutNotify(text);
                first.RemoveFromClassList("inline__field--invalid");
                RunNow("preset:" + index, NodeExtras.LabelOf(presets[index], false));
            });
        }

        /// Tham số cuối chọn bằng nút: hàng chip dưới nhãn (`String | Int | Float`), chip đang chọn sáng. Bấm chỉ đổi lựa chọn — chạy
        /// vẫn là ▶ / Enter. Lựa chọn nhớ như ô nhập (ArgsFor, LastArgs sau khi chạy); chưa có hoặc không đọc được thì lấy giá trị đầu.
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

            var strip = AttachChips(row, () => Array.ConvertAll(names, LogText.Escape));
            strip.Root.AddToClassList("row__chips--choice");
            strip.Select(current);
            strip.onPress = index =>
            {
                values[last] = names[index];
                DebugRegistry.StoreArgs(node, values);
                strip.Select(index);
            };
        }

        #endregion

        #region Chips

        /// Dải chip của row (dưới nhãn; row inline: trong hàng của nó, dòng riêng). Tạo lần đầu; lượt vá dùng lại, chỉ dựng chữ khi
        /// row mới (<paramref name="labels"/> gọi lười — nhãn của preset không đổi giữa các nhịp, khỏi cấp phát mỗi nhịp Live).
        private ChipStrip AttachChips(DebugHubRow row, Func<IReadOnlyList<string>> labels, bool always = false)
        {
            row.chipsSeen = true;
            if (row.Chips == null)
            {
                // Row cũ chưa có dải mà lượt này gắn: cấu trúc đổi.
                if (!row.fresh) patchFailed = true;
                row.Chips = new ChipStrip();
                var host = row.Inline != null ? row.Inline.Body : (VisualElement)row;
                host.Add(row.Chips.Root);
                row.Chips.Set(labels());
            }
            else if (row.fresh || always) row.Chips.Set(labels());
            return row.Chips;
        }

        /// Nút đặt sẵn dưới nhãn của row vừa dựng. Bấm chip <c>i</c> gọi <paramref name="press"/>(i).
        private void AttachPresets(DebugHubRow row, IReadOnlyList<NodePreset> presets, bool isValue, Action<int> press)
        {
            var strip = AttachChips(row, () =>
            {
                var labels = new string[presets.Count];
                // Nhãn do code đặt (như mô tả): rich text dùng được.
                for (var i = 0; i < labels.Length; i++) labels[i] = NodeExtras.LabelOf(presets[i], isValue);
                return labels;
            });
            if (strip.Count != presets.Count && !row.fresh) patchFailed = true;
            strip.onPress = press;
        }

        /// Nút đặt sẵn của một giá trị số (row vừa dựng: −/+ hoặc ô nhập): bấm là gán qua đúng đường của ô giá trị
        /// (<paramref name="submit"/>), rồi ô hiện lại giá trị setter thật sự giữ.
        internal void AttachValuePresets(ValueNode node, Action<string> submit)
        {
            var presets = NodeExtras.PresetsOf(node);
            var row = lastRow;
            if (presets == null || row == null) return;
            AttachPresets(row, presets, true, index =>
            {
                var text = NodeExtras.ArgumentOf(presets[index].Value, node.Declared);
                var depth = stack.Count;
                row.Flash();
                submit(text);
                // `.Confirms()` mở trang xác nhận; lệnh dựng lại trang: row này đã rời panel.
                if (stack.Count != depth || row.panel == null) return;
                string now;
                try { now = DebugValues.ToText(node.Get()); }
                catch (Exception) { now = text; }
                if (row.Inline != null && row.Inline.HasStepper) row.Inline.SetValueText(now);
                else if (row.input != null)
                {
                    row.input.SetValueWithoutNotify(now);
                    if (row.field != null) row.field.current = now;
                }
            });
        }

        /// Hàng chip chọn một trong vài lựa chọn (bộ ghim): chip đang chọn sáng, bấm chip khác gọi <paramref name="pick"/>. Không phải
        /// một dòng bấm được: không nền, không sáng khi rê chuột.
        internal void AddChipRow(IReadOnlyList<string> labels, int selected, Action<int> pick)
        {
            var row = Acquire("chiprow", "chips", null, out var fresh);
            row.noHover = true;
            var strip = AttachChips(row, () =>
            {
                var escaped = new string[labels.Count];
                for (var i = 0; i < escaped.Length; i++) escaped[i] = LogText.Escape(labels[i]);
                return escaped;
            }, true);
            if (!fresh && strip.Count != labels.Count) patchFailed = true;
            // Chip chưa chọn mờ như hàng chọn tham số cuối (ảnh mốc 03a/03b): chỉ bộ đang xem sáng ngọc.
            strip.Root.AddToClassList("row__chips--choice");
            strip.Select(selected);
            strip.onPress = index =>
            {
                if (index != selected) pick(index);
            };
        }

        #endregion
    }
}
