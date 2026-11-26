using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Bàn phím trong panel (HubKeyboard đọc phím, gọi vào đây): dòng đang chọn có viền accent, ↑/↓ đi giữa các dòng bấm được,
    /// Enter/Space dùng dòng, ←/→ bước số / đổi lựa chọn, P ghim, Alt+↑/↓ đổi chỗ ghim.
    ///
    /// Dòng chọn nhớ theo **khoá** của dòng (path + đối số của ghim, hoặc chữ của dòng), không theo object: trang dựng lại (ghim, bật
    /// tắt, Live 4 lần/giây) thì row từ pool đổi chỗ, khoá thì không. Không tìm thấy khoá (dòng vừa mất) thì giữ số thứ tự.
    public partial class DebugHubPanel
    {
        /// Tên con của row mang viền chọn. Reset tắt nó khi row về pool; RowPin không lùi nó theo cột ghim.
        internal const string FOCUS_RING = "Focus";

        /// Độ dày viền chọn, đơn vị canvas Thoáng (Gọn nhỏ theo CanvasScaler).
        private const float FOCUS_WIDTH = 5f;

        private int focusIndex = -1;
        private string focusKey;
        private int focusOccurrence;
        private object focusState;
        private bool keyboardUsed;

        /// Dòng đang chọn bằng bàn phím; null khi chưa dùng phím (hoặc trang không có dòng nào bấm được).
        internal DebugHubRow FocusedRow { get; private set; }

        /// Ô tìm trong header (không thuộc row nào).
        internal TMP_InputField SearchField => searchInput;

        #region Rows

        /// Dòng bấm được theo thứ tự trên trang (hàng hai cột: trái rồi phải): có nút, công tắc, ô nhập hoặc điều khiển inline.
        internal List<DebugHubRow> FocusableRows()
        {
            var rows = new List<DebugHubRow>();
            foreach (var row in spawnedRows)
            {
                if (row && row.gameObject.activeInHierarchy && Focusable(row)) rows.Add(row);
            }
            return rows;
        }

        private static bool Focusable(DebugHubRow row)
        {
            var inline = row.Inline;
            if (inline && (inline.HasStepper || inline.HasArgs || inline.SegmentCount > 0)) return true;
            if (row.toggle && row.toggle.interactable) return true;
            if (row.input && row.input.gameObject.activeInHierarchy && row.input.interactable) return true;
            return row.button && row.button.interactable && row.button.enabled;
        }

        /// Khoá của một dòng: ghim / lệnh theo path + đối số (dòng trong Đã ghim khác dòng của cùng lệnh ở mục khác), còn lại theo
        /// chữ của dòng.
        private string KeyOf(DebugHubRow row)
        {
            if (row.TryGetComponent<RowPin>(out var pin) && pin.Target != null)
                return (pinRows.Contains(row) ? "pin:" : "row:") + pin.Target.Path + "|" + (pin.Target.Fixed ?? "\u0001");
            return "text:" + (row.label ? row.label.text : row.name);
        }

        #endregion

        #region Focus

        /// Chọn dòng thứ <paramref name="index"/> trong <paramref name="rows"/>, vẽ viền, nhớ khoá. <paramref name="reveal"/>: cuộn
        /// cho dòng vào khung (chỉ khi người dùng vừa bấm phím — trang Live dựng lại không giành quyền cuộn).
        private void SetFocus(List<DebugHubRow> rows, int index, bool reveal)
        {
            var row = index >= 0 && index < rows.Count ? rows[index] : null;
            if (FocusedRow && FocusedRow != row) PaintFocus(FocusedRow, false);
            FocusedRow = row;
            focusIndex = row ? index : -1;
            if (!row)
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
            PaintFocus(row, true);
            if (reveal) Reveal(row);
        }

        /// Chọn đúng <paramref name="row"/> (Esc rời ô nhập của nó, Enter chốt ô số).
        internal void FocusRow(DebugHubRow row)
        {
            if (!row) return;
            keyboardUsed = true;
            focusState = stack.Count > 0 ? stack.Peek() : null;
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
            var index = FocusedRow ? rows.IndexOf(FocusedRow) : -1;
            index = index < 0 ? 0 : Mathf.Clamp(index + delta, 0, rows.Count - 1);
            SetFocus(rows, index, true);
        }

        /// Gọi cuối Rebuild: trang dựng lại thì chọn lại đúng dòng (theo khoá); sang trang khác thì về dòng đầu nếu đang dùng phím.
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

        /// Đóng panel: thôi chọn. Mở lại bằng chuột thì không có viền tới khi bấm phím.
        private void ForgetFocus()
        {
            if (FocusedRow) PaintFocus(FocusedRow, false);
            FocusedRow = null;
            focusIndex = -1;
            focusKey = null;
            keyboardUsed = false;
            Engaged = false;
        }

        /// Viền accent bốn cạnh, phủ cả row, không nhận chạm. Tạo lần đầu, lần sau bật / tắt.
        private static void PaintFocus(DebugHubRow row, bool on)
        {
            if (!row) return;
            var ring = row.transform.Find(FOCUS_RING) as RectTransform;
            if (!on)
            {
                if (ring) ring.gameObject.SetActive(false);
                RefreshMore(row);
                return;
            }
            if (!ring)
            {
                ring = NewRect(FOCUS_RING, row.transform);
                ring.anchorMin = Vector2.zero;
                ring.anchorMax = Vector2.one;
                ring.offsetMin = ring.offsetMax = Vector2.zero;
                // Hàng hai cột xếp row bằng layout group; viền không phải một ô trong row.
                ring.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                Edge(ring, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -FOCUS_WIDTH), Vector2.zero);
                Edge(ring, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, FOCUS_WIDTH));
                Edge(ring, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(FOCUS_WIDTH, 0f));
                Edge(ring, new Vector2(1f, 0f), Vector2.one, new Vector2(-FOCUS_WIDTH, 0f), Vector2.zero);
            }
            ring.gameObject.SetActive(true);
            ring.SetAsLastSibling();
            RefreshMore(row);
        }

        private static void Edge(RectTransform ring, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            var edge = NewRect("Edge", ring);
            edge.anchorMin = min;
            edge.anchorMax = max;
            edge.offsetMin = offsetMin;
            edge.offsetMax = offsetMax;
            var image = edge.gameObject.AddComponent<Image>();
            image.color = AccentColor;
            image.raycastTarget = false;
        }

        /// Cuộn vùng nội dung cho <paramref name="row"/> nằm trọn trong khung.
        private void Reveal(DebugHubRow row)
        {
            var viewport = scrollRect.viewport ? scrollRect.viewport : (RectTransform)scrollRect.transform;
            var scrollable = content.rect.height - viewport.rect.height;
            if (scrollable <= 0f) return;
            var rect = (RectTransform)row.transform;
            var top = content.rect.yMax - LocalTop(rect);
            var bottom = top + rect.rect.height;
            var scrolled = (1f - scrollRect.verticalNormalizedPosition) * scrollable;
            if (top < scrolled) scrolled = top;
            else if (bottom > scrolled + viewport.rect.height) scrolled = bottom - viewport.rect.height;
            else return;
            RestoreScroll(1f - Mathf.Clamp01(scrolled / scrollable));
        }

        #endregion

        #region Engagement

        /// Nửa màn: bàn phím đang thuộc panel (người dùng vừa làm việc với panel). Chưa thì phím dòng (↑/↓, Enter/Space, ←/→, P,
        /// Alt+↑/↓) để cho game — panel nằm đó trong lúc chơi, game có thể dùng chính các phím ấy. Bật khi: mở panel bằng phím
        /// (backquote, F1, Enter ở bảng lệnh), mở bảng lệnh bằng phím lúc panel đang mở, bấm / chạm trong window, hoặc ↑/↓ lúc con trỏ
        /// nằm trên window. Tắt khi: bấm / chạm ra ngoài window (vào game), đóng panel. Toàn màn thì không cần (panel che game).
        internal bool Engaged { get; private set; }

        /// Phím dòng có tác dụng không: Toàn màn thì luôn có, Nửa màn thì chỉ khi <see cref="Engaged"/>.
        internal bool RowKeysActive => !SheetHalf || Engaged;

        internal void Engage()
        {
            if (IsOpen) Engaged = true;
        }

        /// Trả bàn phím cho game: thôi chọn dòng (viền tắt), như lúc đóng panel.
        internal void Disengage() => ForgetFocus();

        /// Điểm màn hình <paramref name="screen"/> nằm trong window của panel; null (không có thiết bị trỏ) = không.
        internal bool OverWindow(Vector2? screen)
        {
            if (!screen.HasValue || !window) return false;
            var canvas = window.GetComponentInParent<Canvas>();
            canvas = canvas ? canvas.rootCanvas : null;
            var camera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint(window, screen.Value, camera);
        }

        #endregion

        #region Actions

        /// Enter / Space trên dòng chọn: số → vào ô số; ô đối số → chạy; nút chọn → lựa chọn kế; công tắc → bật/tắt; ô nhập → vào ô;
        /// còn lại bấm như chuột (chạy, mở trang, thu gọn mục; `.Confirms()` lần đầu lên cò). false khi không có dòng chọn.
        internal bool ActivateFocused()
        {
            var row = FocusedRow;
            if (!row) return false;
            var inline = row.Inline;
            if (inline && inline.HasStepper)
            {
                EnterField(inline.Value);
                return true;
            }
            if (inline && inline.HasArgs)
            {
                inline.Run.onClick.Invoke();
                return true;
            }
            if (inline && inline.SegmentCount > 0)
            {
                PickSegment(inline, (inline.Selected + 1) % inline.SegmentCount);
                return true;
            }
            if (row.toggle)
            {
                row.toggle.isOn = !row.toggle.isOn;
                return true;
            }
            if (row.input && row.input.gameObject.activeInHierarchy)
            {
                EnterField(row.input);
                return true;
            }
            if (row.button)
            {
                row.button.onClick.Invoke();
                return true;
            }
            return false;
        }

        /// ←/→ trên dòng chọn: số bước (Shift ×10), nút chọn sang trái / phải (kẹp hai đầu), công tắc → tắt / bật.
        internal bool StepFocused(int direction, bool shift)
        {
            var row = FocusedRow;
            if (!row) return false;
            var inline = row.Inline;
            if (inline && inline.HasStepper)
            {
                inline.StepBy(direction * (shift ? 10 : 1));
                return true;
            }
            if (inline && inline.SegmentCount > 0)
            {
                var next = Mathf.Clamp((inline.Selected < 0 ? 0 : inline.Selected) + direction, 0, inline.SegmentCount - 1);
                if (next != inline.Selected) PickSegment(inline, next);
                return true;
            }
            if (row.toggle)
            {
                var on = direction > 0;
                if (row.toggle.isOn != on) row.toggle.isOn = on;
                return true;
            }
            return false;
        }

        private static void PickSegment(InlineControls inline, int index)
        {
            if (index < 0 || index >= inline.SegmentCount) return;
            inline.Segments[index].onClick.Invoke();
        }

        /// P: ghim / bỏ ghim dòng chọn (như bấm biểu tượng ghim). false khi dòng không ghim được.
        internal bool PinFocused()
        {
            var row = FocusedRow;
            if (!row || !row.TryGetComponent<RowPin>(out var pin) || pin.Target == null) return false;
            TogglePin(pin.Target);
            return true;
        }

        /// Alt+↑/↓ trên một dòng của Đã ghim: đổi chỗ với ghim kề bên; dòng chọn đi theo ghim. false khi dòng không phải ghim.
        internal bool MoveFocusedPin(int delta)
        {
            var row = FocusedRow;
            var from = row ? pinRows.IndexOf(row) : -1;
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

        /// Esc trong panel: lùi một trang (menu `⋯`, menu ghim, trang sâu hơn), đóng ô tìm, rồi hạ một nấc: Toàn màn → Nửa màn → đóng
        /// (còn dock ghim cạnh bong bóng).
        internal void Back()
        {
            if (stack.Count > 1)
            {
                Pop();
                return;
            }
            if (stack.Count == 1 && stack.Peek().SearchOpen)
            {
                CloseSearch();
                return;
            }
            if (!SheetHalf)
            {
                SetDetent(DebugHubSheet.Half);
                return;
            }
            Close();
        }

        #endregion

        #region Fields

        /// Ô nhập vừa vào bằng Enter / Space (test đọc).
        internal TMP_InputField EnteredField { get; private set; }

        /// Vào một ô nhập của hub (ô số, ô nhập của row): chọn hết chữ để gõ đè.
        internal void EnterField(TMP_InputField field)
        {
            EnteredField = field;
            if (!field || !EventSystem.current) return;
            field.Select();
            field.ActivateInputField();
        }

        /// Esc trong một ô nhập của row: huỷ chữ đang gõ rồi rời ô về dòng, **không gán gì**. Ô số / ô giá trị về chữ đã chốt
        /// (<see cref="DebugHubRow.Committed"/>, ô số theo giá trị đang hiện); ô khác (ô đối số, ô nhập của trang tham số) về chữ lúc
        /// vào ô (TMP tự trả khi huỷ).
        ///
        /// Không dùng <see cref="LeaveField"/> trơn: tắt ô bằng DeactivateInputField thì TMP bắn onEndEdit(chữ đang gõ) với
        /// wasCanceled = false, row coi là chốt. OnCancel của TMP đánh dấu huỷ trước (wasCanceled = true, chữ về như lúc vào ô); sau
        /// đó mới trả chữ đã chốt, để lần onEndEdit nào tới sau cũng chỉ thấy chữ không đổi.
        internal void CancelField(TMP_InputField field)
        {
            if (!field) return;
            if (field.isFocused) field.OnCancel(new BaseEventData(EventSystem.current));
            var row = field.GetComponentInParent<DebugHubRow>();
            var committed = CommittedText(row, field);
            // Gán qua text (không WithoutNotify): màu hợp lệ / sai của ô đi theo chữ trả lại.
            if (committed != null && field.text != committed) field.text = committed;
            LeaveField(field, true);
        }

        /// Chữ đã chốt của ô: ô số inline theo giá trị đang hiện, ô giá trị thường theo Committed; null = ô nháp (không có gì để trả).
        private static string CommittedText(DebugHubRow row, TMP_InputField field)
        {
            if (!row || row.input != field) return null;
            var inline = row.Inline;
            if (inline && inline.HasStepper && inline.Value == field) return inline.Shown;
            return row.Committed;
        }

        /// Rời ô nhập đang gõ; <paramref name="selectRow"/>: dòng chứa ô thành dòng chọn.
        internal void LeaveField(TMP_InputField field, bool selectRow)
        {
            if (!field) return;
            if (field.isFocused) field.DeactivateInputField();
            var events = EventSystem.current;
            if (events && events.currentSelectedGameObject == field.gameObject) events.SetSelectedGameObject(null);
            if (!selectRow) return;
            var row = field.GetComponentInParent<DebugHubRow>();
            if (row) FocusRow(row);
        }

        /// Nút / công tắc của hub đang giữ selection của EventSystem (sau một cú bấm chuột) thì nhả ra: không thì Enter / mũi tên của
        /// bàn phím vừa chạy qua đây vừa bấm hộ nút đó (Submit / Move của EventSystem). Ô nhập thì giữ.
        internal void ReleaseButtonSelection()
        {
            var events = EventSystem.current;
            var selected = events ? events.currentSelectedGameObject : null;
            if (!selected || selected.TryGetComponent<TMP_InputField>(out _)) return;
            var hub = transform.parent ? transform.parent : transform;
            if (selected.transform.IsChildOf(hub)) events.SetSelectedGameObject(null);
        }

        #endregion
    }
}
