using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Bàn phím trong panel (HubKeyboard đọc phím, gọi vào đây): dòng đang chọn có viền accent, ↑/↓ đi giữa các dòng bấm được,
    /// Enter/Space dùng dòng, ←/→ bước số / đổi lựa chọn, P ghim, Alt+↑/↓ đổi chỗ ghim. Ô nhập của hub (TextField) tự đọc phím của
    /// nó ở KeyDownEvent: Esc huỷ chữ đang gõ, ↑/↓ bước, Enter chốt / chạy.
    ///
    /// Dòng chọn là của panel, không phải focus của UI Toolkit: focus của UI Toolkit chỉ nằm ở ô nhập (ô giữ phím), dòng chọn chỉ là
    /// viền vẽ. Nhớ theo **khoá** của dòng (path + đối số của ghim, hoặc khoá vá của dòng), không theo element: trang dựng lại (ghim,
    /// bật tắt, lưới đổi) thì element mới, khoá thì không. Lượt vá giữ nguyên element nên giữ luôn viền. Không tìm thấy khoá (dòng vừa
    /// mất) thì giữ số thứ tự.
    public partial class DebugHubPanel
    {
        /// Tên element viền chọn trong row (con cuối, absolute, không nhận chạm).
        internal const string FOCUS_RING = "Focus";

        /// Frame hiện tại cho dấu "ô đã xử lý phím" (test thay bằng bộ đếm: EditMode không chạy frame).
        internal static Func<int> Frame = () => Time.frameCount;

        private int focusIndex = -1;
        private string focusKey;
        private int focusOccurrence;
        private object focusState;
        private bool keyboardUsed;
        private int keyTakenFrame = -1;

        /// Ô nhập của hub vừa nhận focus và chữ lúc đó: Esc trong ô đối số trả về chữ này (như TMP huỷ về chữ lúc vào ô).
        private TextField typingField;
        private string typingText;

        /// Dòng đang chọn bằng bàn phím; null khi chưa dùng phím (hoặc trang không có dòng nào bấm được).
        internal DebugHubRow FocusedRow { get; private set; }

        /// Ô tìm trong header (không thuộc row nào).
        internal TextField SearchField => searchInput;

        #region Dấu phím đã dùng

        /// Một ô của hub (bảng lệnh, ô số, ô đối số…) vừa xử lý phím ở KeyDownEvent: HubKeyboard bỏ qua phím của frame này. Thay cho
        /// MarkKeySubmit của bản uGUI — UI Toolkit có thể chạy trước HubKeyboard trong frame (không có EventSystem), và ô có thể đã rời
        /// focus (Esc, Enter), nên "ô đang focus" thôi chưa đủ.
        internal void TookKey() => keyTakenFrame = Frame();

        internal bool KeyTakenThisFrame => keyTakenFrame == Frame();

        #endregion

        #region Rows

        /// Dòng bấm được theo thứ tự trên trang (lưới hai cột: trái rồi phải): có nút chạy / mở, công tắc, ô nhập hoặc điều khiển
        /// inline. Tiêu đề mục là dòng bấm được (thu / mở).
        internal List<DebugHubRow> FocusableRows()
        {
            var rows = new List<DebugHubRow>();
            foreach (var row in spawnedRows)
            {
                if (Focusable(row)) rows.Add(row);
            }
            return rows;
        }

        private static bool Focusable(DebugHubRow row)
        {
            if (row == null || row.panel == null || !row.Shown()) return false;
            var inline = row.Inline;
            if (inline != null) return inline.HasStepper || inline.HasArgs || inline.SegmentCount > 0;
            if (row.toggle != null) return row.toggle.enabledInHierarchy;
            if (row.input != null) return row.input.enabledInHierarchy && row.input.Shown() && !row.input.isReadOnly;
            // Dòng lỗi có nút nhưng không có việc gì để làm.
            return row.button != null && row.onClick != null && row.button.enabledInHierarchy;
        }

        /// Khoá của một dòng: ghim / lệnh theo path + đối số (dòng trong Đã ghim khác dòng của cùng lệnh ở mục khác), còn lại theo khoá
        /// vá (nhãn gốc — không theo chữ đang hiện: lên cò, số 1–9 của Gọn đổi chữ).
        private string KeyOf(DebugHubRow row)
        {
            var target = row.Pin?.Target;
            if (target != null)
                return (pinRows.Contains(row) ? "pin:" : "row:") + target.Path + "|" + (target.Fixed ?? "\u0001");
            return row.kind + ":" + (row.key ?? row.label?.text);
        }

        #endregion

        #region Focus

        /// Chọn dòng thứ <paramref name="index"/> trong <paramref name="rows"/>, vẽ viền, nhớ khoá. <paramref name="reveal"/>: cuộn
        /// cho dòng vào khung (chỉ khi người dùng vừa bấm phím — trang dựng lại không giành quyền cuộn).
        private void SetFocus(List<DebugHubRow> rows, int index, bool reveal)
        {
            var row = index >= 0 && index < rows.Count ? rows[index] : null;
            if (FocusedRow != null && FocusedRow != row) FocusedRow.SetKeyFocus(false);
            FocusedRow = row;
            focusIndex = row != null ? index : -1;
            if (row == null)
            {
                focusKey = null;
                return;
            }
            focusKey = KeyOf(row);
            focusOccurrence = 0;
            for (var i = 0; i < index; i++)
            {
                if (KeyOf(rows[i]) == focusKey) focusOccurrence++;
            }
            row.SetKeyFocus(true);
            if (reveal) Reveal(row);
        }

        /// Chọn đúng <paramref name="row"/> (Esc rời ô nhập của nó, Enter chốt ô số).
        internal void FocusRow(DebugHubRow row)
        {
            if (row == null || stack.Count == 0) return;
            keyboardUsed = true;
            focusState = stack.Peek();
            var rows = FocusableRows();
            var index = rows.IndexOf(row);
            if (index >= 0) SetFocus(rows, index, true);
        }

        /// ↑/↓: dòng kế / trước (kẹp hai đầu); chưa chọn gì thì dòng đầu.
        internal void MoveFocus(int delta)
        {
            if (!IsOpen || stack.Count == 0) return;
            keyboardUsed = true;
            focusState = stack.Peek();
            var rows = FocusableRows();
            if (rows.Count == 0) return;
            var index = FocusedRow != null ? rows.IndexOf(FocusedRow) : -1;
            index = index < 0 ? 0 : Mathf.Clamp(index + delta, 0, rows.Count - 1);
            SetFocus(rows, index, true);
        }

        /// Gọi cuối Rebuild: trang dựng lại thì chọn lại đúng dòng (theo khoá); sang trang khác thì về dòng đầu nếu đang dùng phím.
        /// Chưa dùng phím thì không làm gì (không cấp phát). Lượt vá không qua đây: element giữ nguyên, viền giữ nguyên.
        private void ReapplyFocus()
        {
            var state = stack.Count > 0 ? stack.Peek() : null;
            if (!ReferenceEquals(state, focusState))
            {
                focusState = state;
                focusKey = null;
                focusIndex = keyboardUsed ? 0 : -1;
            }
            FocusedRow = null;
            if (focusIndex < 0) return;
            var rows = FocusableRows();
            var index = focusKey != null ? FindByKey(rows, focusKey, focusOccurrence) : -1;
            if (index < 0) index = Mathf.Clamp(focusIndex, 0, rows.Count - 1);
            SetFocus(rows, index, false);
        }

        private int FindByKey(List<DebugHubRow> rows, string key, int occurrence)
        {
            var found = -1;
            var seen = 0;
            for (var i = 0; i < rows.Count; i++)
            {
                if (KeyOf(rows[i]) != key) continue;
                found = i;
                if (seen++ == occurrence) return i;
            }
            return found;
        }

        /// Đóng panel / trả bàn phím cho game: thôi chọn. Mở lại bằng chuột thì không có viền tới khi bấm phím.
        private void ForgetFocus()
        {
            FocusedRow?.SetKeyFocus(false);
            FocusedRow = null;
            focusIndex = -1;
            focusKey = null;
            keyboardUsed = false;
            Engaged = false;
        }

        /// Cuộn vùng nội dung cho <paramref name="row"/> nằm trọn trong khung. Chưa có layout (row vừa dựng) thì thôi.
        private void Reveal(DebugHubRow row)
        {
            var bounds = row.worldBound;
            var content = scroll.contentContainer.worldBound;
            var viewport = scroll.contentViewport.layout.height;
            if (float.IsNaN(bounds.height) || float.IsNaN(content.height) || float.IsNaN(viewport) || viewport <= 0f) return;
            // worldBound của nội dung đã gồm phần cuộn: hiệu hai cái là vị trí của row trong nội dung.
            var top = bounds.yMin - content.yMin;
            var bottom = bounds.yMax - content.yMin;
            var scrolled = scroll.scrollOffset.y;
            if (top < scrolled) scrolled = top;
            else if (bottom > scrolled + viewport) scrolled = bottom - viewport;
            else return;
            // Lượt khôi phục cuộn đang chờ layout (vừa dựng lại) không được kéo về chỗ cũ sau đó.
            keepAnchor = null;
            scroll.contentContainer.UnregisterCallback<GeometryChangedEvent>(OnContentSized);
            scroll.ScrollClamped(scrolled);
        }

        #endregion

        #region Engagement

        /// Nửa màn: bàn phím đang thuộc panel (người dùng vừa làm việc với panel). Chưa thì phím dòng (↑/↓, Enter/Space, ←/→, P,
        /// Alt+↑/↓) để cho game — panel nằm đó trong lúc chơi, game có thể dùng chính các phím ấy. Bật khi: mở panel bằng phím
        /// (backquote, F1, Enter ở bảng lệnh), mở bảng lệnh bằng phím lúc panel đang mở, bấm / chạm trong ngăn (window hoặc tay nắm),
        /// hoặc ↑/↓ lúc con trỏ nằm trên ngăn. Tắt khi: bấm / chạm ra ngoài ngăn (vào game), đóng panel. Toàn màn thì không cần (panel
        /// che game).
        internal bool Engaged { get; private set; }

        /// Phím dòng có tác dụng không: Toàn màn thì luôn có, Nửa màn thì chỉ khi <see cref="Engaged"/>.
        internal bool RowKeysActive => !SheetHalf || Engaged;

        internal void Engage()
        {
            if (IsOpen) Engaged = true;
        }

        /// Trả bàn phím cho game: thôi chọn dòng (viền tắt), như lúc đóng panel.
        internal void Disengage() => ForgetFocus();

        /// Điểm màn hình <paramref name="screen"/> (gốc dưới-trái, như Input / Pointer) nằm trong ngăn của panel — window hoặc tay nắm;
        /// null (không có thiết bị trỏ) = không. Lớp phủ của panel không nhận chạm (chạm ra ngoài ngăn đi thẳng xuống game), nên không
        /// nghe được cú bấm ngoài ngăn bằng sự kiện UI Toolkit: hỏi hình học của ngăn.
        internal bool OverWindow(Vector2? screen)
        {
            if (!screen.HasValue || !built || !IsOpen || sheet.panel == null) return false;
            var point = RuntimePanelUtils.ScreenToPanel(sheet.panel,
                new Vector2(screen.Value.x, HubScreen.Height - screen.Value.y));
            return OverSheet(point);
        }

        /// Điểm <paramref name="point"/> (toạ độ panel, gốc trên-trái) nằm trong ngăn. Chưa layout thì không.
        internal bool OverSheet(Vector2 point)
        {
            if (!built) return false;
            var bounds = sheet.worldBound;
            return !float.IsNaN(bounds.width) && bounds.Contains(point);
        }

        #endregion

        #region Actions

        /// Enter / Space trên dòng chọn: số → vào ô số; ô đối số → chạy; nút chọn → lựa chọn kế; công tắc → bật/tắt; ô nhập → vào ô;
        /// còn lại bấm như chuột (chạy, mở trang, thu gọn mục; `.Confirms()` lần đầu lên cò). false khi không có dòng chọn.
        internal bool ActivateFocused()
        {
            var row = FocusedRow;
            if (row == null) return false;
            var inline = row.Inline;
            if (inline != null && inline.HasStepper)
            {
                EnterField(inline.Value);
                return true;
            }
            if (inline != null && inline.HasArgs)
            {
                inline.OnRun?.Invoke();
                return true;
            }
            if (inline != null && inline.SegmentCount > 0)
            {
                inline.OnPick?.Invoke((inline.Selected + 1) % inline.SegmentCount);
                return true;
            }
            if (row.toggle != null)
            {
                row.toggle.value = !row.toggle.value;
                return true;
            }
            if (row.input != null)
            {
                EnterField(row.input);
                return true;
            }
            if (row.onClick != null)
            {
                row.onClick();
                return true;
            }
            return false;
        }

        /// ←/→ trên dòng chọn: số bước (Shift ×10), nút chọn sang trái / phải (kẹp hai đầu), công tắc → tắt / bật.
        internal bool StepFocused(int direction, bool shift)
        {
            var row = FocusedRow;
            if (row == null) return false;
            var inline = row.Inline;
            if (inline != null && inline.HasStepper)
            {
                inline.StepBy(direction * (shift ? 10 : 1));
                return true;
            }
            if (inline != null && inline.SegmentCount > 0)
            {
                var next = Mathf.Clamp((inline.Selected < 0 ? 0 : inline.Selected) + direction, 0, inline.SegmentCount - 1);
                if (next != inline.Selected) inline.OnPick?.Invoke(next);
                return true;
            }
            if (row.toggle != null)
            {
                var on = direction > 0;
                if (row.toggle.value != on) row.toggle.value = on;
                return true;
            }
            return false;
        }

        /// P: ghim / bỏ ghim dòng chọn (như bấm biểu tượng ghim). false khi dòng không ghim được.
        internal bool PinFocused()
        {
            var target = FocusedRow?.Pin?.Target;
            if (target == null) return false;
            TogglePin(target);
            return true;
        }

        /// Alt+↑/↓ trên một dòng của Đã ghim: đổi chỗ với ghim kề bên; dòng chọn đi theo ghim. false khi dòng không phải ghim.
        internal bool MoveFocusedPin(int delta)
        {
            var row = FocusedRow;
            var from = row != null ? pinRows.IndexOf(row) : -1;
            if (from < 0) return false;
            var to = from + delta;
            if (to < 0 || to >= Pins.Count) return true;
            MovePin(from, to);
            var rows = FocusableRows();
            if (to < pinRows.Count)
            {
                var index = rows.IndexOf(pinRows[to]);
                if (index >= 0) SetFocus(rows, index, true);
            }
            return true;
        }

        #endregion

        #region Fields

        /// Ô nhập vừa vào bằng Enter / Space (test đọc).
        internal TextField EnteredField { get; private set; }

        /// Vào một ô nhập của hub (ô số, ô nhập của row): chọn hết chữ để gõ đè.
        internal void EnterField(TextField field)
        {
            EnteredField = field;
            if (field == null) return;
            field.Focus();
            field.SelectAll();
        }

        /// Ô chữ của hub đang giữ focus (ô gõ của bảng lệnh, ô số, ô đối số, ô giá trị, ô tìm); null khi không có.
        internal VisualElement FocusedTextInput()
        {
            var root = document ? document.Root : null;
            var focused = root?.panel?.focusController?.focusedElement as VisualElement;
            return focused != null && focused.InTextInput() ? focused : null;
        }

        /// Esc trong một ô nhập của row: huỷ chữ đang gõ rồi rời ô về dòng, **không gán gì**. Ô số về giá trị đang hiện, ô giá trị về
        /// chữ đã chốt (<see cref="DebugHubRow.FieldState.current"/>), ô khác (ô đối số, ô nhập của trang tham số) về chữ lúc vào ô.
        /// Trả chữ trước khi rời ô: rời ô là chốt (Ui.OnSubmit nghe FocusOut), chốt chữ không đổi thì không gán.
        internal void CancelField(TextField field)
        {
            if (field == null) return;
            var committed = CommittedText(RowOf(field), field) ?? (field == typingField ? typingText : null);
            // Gán qua value (không WithoutNotify): màu hợp lệ / sai của ô và đối số đã nhớ (ArgsFor) đi theo chữ trả lại.
            if (committed != null && field.value != committed) field.value = committed;
            LeaveField(field, true);
        }

        /// Chữ đã chốt của ô: ô số inline theo giá trị đang hiện, ô giá trị thường theo FieldState; null = ô nháp.
        private static string CommittedText(DebugHubRow row, TextField field)
        {
            if (row == null) return null;
            var inline = row.Inline;
            if (inline != null && inline.HasStepper && inline.Value == field) return inline.Shown ?? string.Empty;
            return row.input == field && row.field != null ? row.field.current ?? string.Empty : null;
        }

        /// Rời ô nhập đang gõ; <paramref name="selectRow"/>: dòng chứa ô thành dòng chọn.
        internal void LeaveField(TextField field, bool selectRow)
        {
            if (field == null) return;
            field.Blur();
            if (field == typingField) typingField = null;
            if (!selectRow) return;
            var row = RowOf(field);
            if (row != null) FocusRow(row);
        }

        private static DebugHubRow RowOf(VisualElement element) => element?.GetFirstAncestorOfType<DebugHubRow>();

        /// Element giữ focus trong hub là một nút / công tắc (sau một cú bấm chuột) thì nhả ra: không thì Enter / mũi tên của bàn phím
        /// vừa chạy qua đây vừa bấm hộ nút đó (NavigationSubmit / Move của UI Toolkit). Ô nhập thì giữ. Panel của hub đang là selection
        /// của EventSystem (PanelEventHandler) thì bỏ chọn luôn: không thì phím điều hướng vẫn tới panel của hub.
        internal void ReleaseButtonSelection()
        {
            var root = document ? document.Root : null;
            var panel = root?.panel;
            if (panel == null) return;
            var focused = panel.focusController?.focusedElement as VisualElement;
            if (focused != null && focused.InTextInput()) return;
            focused?.Blur();
            var events = EventSystem.current;
            var selected = events ? events.currentSelectedGameObject : null;
            if (selected && selected.TryGetComponent<PanelEventHandler>(out var handler) && handler.panel == panel)
                events.SetSelectedGameObject(null);
        }

        /// Phím trong ô nhập của panel (KeyDownEvent, pha trickle ở window: trước phần xử lý của chính ô). Phím đã dùng thì chặn, không
        /// tới ô (↑/↓ không dời con trỏ chữ, Esc không làm gì thêm) và đánh dấu cho HubKeyboard.
        private void OnFieldKey(KeyDownEvent e)
        {
            var key = e.keyCode;
            if (key is not (KeyCode.Escape or KeyCode.UpArrow or KeyCode.DownArrow or KeyCode.Return or KeyCode.KeypadEnter)) return;
            var field = FieldOf(e.target as VisualElement);
            if (field == null || !FieldKey(field, key, e.shiftKey)) return;
            TookKey();
            e.StopImmediatePropagation();
            field.focusController?.IgnoreEvent(e);
        }

        /// Điều hướng của UI Toolkit từ ô đã tự đọc ↑/↓ / Esc (InputSystemUIInputModule gửi sau KeyDown) không được dời focus khỏi ô.
        private void OnFieldNavigation(EventBase e)
        {
            if (keyTakenFrame != Frame() || FieldOf(e.target as VisualElement) == null) return;
            e.StopPropagation();
            (e.target as Focusable)?.focusController?.IgnoreEvent(e);
        }

        /// Ô nhận focus: nhớ chữ lúc vào ô (Esc trả về).
        private void OnFieldFocus(FocusInEvent e)
        {
            var field = FieldOf(e.target as VisualElement);
            if (field == null || field == typingField) return;
            typingField = field;
            typingText = field.value;
        }

        private static TextField FieldOf(VisualElement element) =>
            element as TextField ?? element?.GetFirstAncestorOfType<TextField>();

        /// Phím trong ô <paramref name="field"/> của panel; true = đã dùng. Esc: ô tìm thì rời ô (giữ từ khoá), ô của row thì huỷ chữ
        /// đang gõ (<see cref="CancelField"/>). Ô số: ↑/↓ bước (Shift ×10), Enter chốt rồi về dòng. Ô đối số: ↑/↓ cộng trừ số (tham số
        /// số), Enter về dòng rồi chạy như ▶. Ô tìm: Enter / ↓ xuống dòng đầu của kết quả.
        internal bool FieldKey(TextField field, KeyCode key, bool shift)
        {
            if (key == KeyCode.Escape)
            {
                if (field == searchInput) LeaveField(field, false);
                else CancelField(field);
                return true;
            }
            var up = key == KeyCode.UpArrow;
            var down = key == KeyCode.DownArrow;
            var enter = key is KeyCode.Return or KeyCode.KeypadEnter;
            var units = (up ? 1 : -1) * (shift ? 10 : 1);

            var row = RowOf(field);
            var inline = row?.Inline;
            if (inline != null && inline.HasStepper && inline.Value == field)
            {
                if (up || down) inline.StepBy(units);
                else if (enter)
                {
                    // Chốt như Enter của ô (Ui.OnSubmit), rồi về dòng. Rời ô chốt lần nữa: bỏ vì chữ không đổi.
                    inline.OnSubmit?.Invoke(field.value);
                    LeaveField(field, true);
                }
                else return false;
                return true;
            }

            var arg = inline?.Args != null ? Array.IndexOf(inline.Args, field) : -1;
            if (arg >= 0)
            {
                if (up || down) StepArgument(field, inline.ArgTypes[arg], units);
                else if (enter)
                {
                    LeaveField(field, true);
                    inline.OnRun?.Invoke();
                }
                else return false;
                return true;
            }

            // Ô tìm của trang (kính lúp): Enter / ↓ xuống dòng đầu của kết quả (áp từ khoá đang chờ trước).
            if (field == searchInput && (down || enter))
            {
                if (pendingQuery != null) Query = pendingQuery;
                LeaveField(field, false);
                MoveFocus(1);
                return true;
            }
            return false;
        }

        /// ↑/↓ trong ô đối số kiểu số: cộng / trừ <paramref name="units"/> (Shift ×10) vào số đang gõ. Chữ không phải số thì thôi.
        private static void StepArgument(TextField field, Type type, int units)
        {
            var shape = Nullable.GetUnderlyingType(type) ?? type;
            if (!NumberStep.IsSteppable(shape)) return;
            var text = string.IsNullOrWhiteSpace(field.value) ? "0" : field.value.Trim().Replace(',', '.');
            if (!decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) return;
            var next = value + units;
            if (NumberStep.IsInteger(shape)) next = Math.Round(next);
            field.value = next.ToString(NumberStep.IsInteger(shape) ? "0" : "0.############################",
                CultureInfo.InvariantCulture);
        }

        /// Nghe phím của mọi ô nhập trong window (ô tìm ở header, ô của row): một lần lúc dựng, không theo từng row (row vá / dựng lại
        /// không phải đăng ký lại).
        private void WireFieldKeys(VisualElement host)
        {
            host.RegisterCallback<KeyDownEvent>(OnFieldKey, TrickleDown.TrickleDown);
            host.RegisterCallback<NavigationMoveEvent>(OnFieldNavigation, TrickleDown.TrickleDown);
            host.RegisterCallback<NavigationCancelEvent>(OnFieldNavigation, TrickleDown.TrickleDown);
            host.RegisterCallback<FocusInEvent>(OnFieldFocus, TrickleDown.TrickleDown);
            host.RegisterCallback<FocusOutEvent>(e =>
            {
                if (typingField != null && FieldOf(e.target as VisualElement) == typingField) typingField = null;
            }, TrickleDown.TrickleDown);
        }

        #endregion
    }
}
