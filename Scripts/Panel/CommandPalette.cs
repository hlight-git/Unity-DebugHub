using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Bảng lệnh: ô gõ ở gần đỉnh màn hình, danh sách lệnh khớp bên dưới. Gõ tên (tìm mờ, bỏ dấu), gõ luôn đối số sau tên
    /// (`goto 30`, `fps off`), Enter là chạy. Mở bằng ô tìm của trang Lệnh, Ctrl/Cmd+K, `/` (HubKeyboard) — kể cả khi panel đóng:
    /// bảng nằm trên canvas của hub, không trong panel.
    ///
    /// Phím do HubKeyboard đọc rồi gọi <see cref="Move"/>, <see cref="Submit"/>, <see cref="Complete"/>, <see cref="Close"/>;
    /// chữ do ô nhập TMP tự nhận. Chạm vào một dòng = Enter trên dòng đó. Tìm và tách đối số ở <see cref="PaletteSearch"/>.
    ///
    /// Dựng bằng code lần đầu mở (DebugHubPanel.Palette), máy chưa mở khoá không có object này.
    internal sealed class CommandPalette : MonoBehaviour
    {
        /// Số dòng thấy cùng lúc; nhiều hơn thì cuộn.
        internal const int VISIBLE_ROWS = 9;

        internal const string FOOTER = "Enter chạy – Shift+Enter ghim – Tab điền tên – Esc đóng";
        internal const string ARMED_PREFIX = "Enter lần nữa: ";
        internal const string PLACEHOLDER = "Gõ tên lệnh, rồi tham số…";

        /// Đơn vị canvas Thoáng (1080 ngang) như mọi hằng layout của hub; Gọn nhỏ theo CanvasScaler.
        internal const float MAX_WIDTH = 1000f;
        internal const float TOP = 48f;
        internal const float PADDING = 16f;
        internal const float INPUT_HEIGHT = 132f;
        internal const float ITEM_HEIGHT = 112f;
        internal const float GROUP_HEIGHT = 60f;
        internal const float FOOTER_HEIGHT = 64f;
        internal const float SPACING = 4f;

        private static readonly Color SelectedColor = new(0.157f, 0.208f, 0.282f);
        private const string ARMED_TEXT = "#FFB3B5";

        private DebugHubPanel panel;
        private RectTransform root;
        private RectTransform box;
        private TMP_InputField input;
        private ScrollRect scroll;
        private RectTransform content;
        private LayoutElement listElement;
        private TMP_Text footer;
        private TMP_Text empty;
        private Func<Transform, PaletteRow> newRow;
        private Func<Transform, string, TMP_Text> newText;

        private readonly List<PaletteRow> rows = new();
        private readonly List<TMP_Text> headers = new();
        private List<PaletteItem> items = new();
        private List<HubCommand> hub;
        private Arming arming;
        private int selected;
        private DebugRegistry.Entry preferred;
        private Vector2 laidOut;
        private int keySubmitFrame = -1;
        private char swallow;
        private int swallowUntil;
        private bool refocus;

        /// Một dòng kết quả: nút phủ cả dòng, tên (trái) và chữ phụ (phải).
        internal sealed class PaletteRow
        {
            internal Button Button;
            internal TMP_Text Name;
            internal TMP_Text Detail;
            internal LayoutElement Layout;
        }

        internal bool IsOpen => gameObject.activeSelf;

        /// Chữ đang gõ. Gán = như gõ (dựng lại danh sách, gỡ lên cò).
        internal string Query
        {
            get => input.text;
            set => SetQuery(value ?? string.Empty, null);
        }

        internal IReadOnlyList<PaletteItem> Items => items;

        internal int Selected => selected;

        internal PaletteItem SelectedItem => selected >= 0 && selected < items.Count ? items[selected] : null;

        internal IReadOnlyList<HubCommand> HubCommands => hub;

        /// Lệnh đang lên cò (`.Confirms()`: Enter lần đầu), null khi không có.
        internal DebugRegistry.Entry ArmedEntry => arming.Armed as DebugRegistry.Entry;

        internal TMP_InputField Input => input;

        /// Chân bảng (gợi ý phím) đang hiện — chỉ ở mật độ Gọn.
        internal bool FooterShown => footer && footer.gameObject.activeSelf;

        /// Chữ trên dòng thứ <paramref name="index"/> của <see cref="Items"/> (test đọc).
        internal string LabelOf(int index) => index >= 0 && index < rows.Count ? rows[index].Name.text : null;

        internal string DetailOf(int index) => index >= 0 && index < rows.Count ? rows[index].Detail.text : null;

        internal void Init(DebugHubPanel owner, RectTransform frame, RectTransform window, TMP_InputField field, ScrollRect list,
            LayoutElement listLayout, TMP_Text hints, Func<Transform, PaletteRow> rowFactory, Func<Transform, string, TMP_Text> textFactory)
        {
            panel = owner;
            root = frame;
            box = window;
            input = field;
            scroll = list;
            content = list.content;
            listElement = listLayout;
            footer = hints;
            newRow = rowFactory;
            newText = textFactory;
            arming = new Arming((_, _) => Render());
            hub = BuildHubCommands();
            footer.text = FOOTER;
            input.onValueChanged.AddListener(OnTyped);
            // Bàn phím ảo (Done) không đi qua HubKeyboard. Enter của bàn phím thật thì HubKeyboard đã xử lý trong cùng frame, trước
            // EventSystem: bỏ qua lần thứ hai.
            input.onSubmit.AddListener(_ =>
            {
                if (keySubmitFrame == Time.frameCount || !IsOpen) return;
                Submit(HubKeys.ShiftHeld());
            });
        }

        #region Hub commands

        /// Lệnh của chính hub, tìm cùng lệnh của game (điểm thấp hơn một chút).
        private List<HubCommand> BuildHubCommands()
        {
            string Using(bool on) => on ? "đang dùng" : null;
            return new List<HubCommand>
            {
                new("Mở Log", () => panel.OpenTab(HubTab.Log)),
                new("Mở Công cụ dev", OpenTools),
                new("Mật độ Gọn (chuột)", () => DebugHub.Density = DebugHubDensity.Compact,
                    () => Using(DebugHub.Density == DebugHubDensity.Compact)),
                new("Mật độ Thoáng (chạm)", () => DebugHub.Density = DebugHubDensity.Comfy,
                    () => Using(DebugHub.Density == DebugHubDensity.Comfy)),
                new("Chữ to hơn (A+)", () => HubScale.Step(1), () => $"{Mathf.RoundToInt(HubScale.User * 100f)}%"),
                new("Chữ nhỏ hơn (A−)", () => HubScale.Step(-1), () => $"{Mathf.RoundToInt(HubScale.User * 100f)}%"),
                new("Dòng kết quả: chỉ lỗi", () => ResultLine.All = false, () => Using(!ResultLine.All)),
                new("Dòng kết quả: tất cả", () => ResultLine.All = true, () => Using(ResultLine.All)),
                new("Nửa màn", () => ShowSheet(DebugHubSheet.Half), () => Using(HubSheet.Half)),
                new("Toàn màn", () => ShowSheet(DebugHubSheet.Full), () => Using(!HubSheet.Half)),
                new("Đổi phía ngăn kéo", () => DebugHub.SheetFlipped = !DebugHub.SheetFlipped,
                    () => DebugHub.SheetFlipped ? "đang ở phía phụ" : null),
                new("Copy bộ ghim", panel.CopyPinSet, () => $"{Pins.Count} ghim"),
                new("Dán bộ ghim", panel.PastePinSet),
                new("Trợ giúp", () => panel.OpenPage(HelpPage.Build())),
            };
        }

        /// Công cụ dev không còn là tab: mở tab Lệnh rồi đẩy trang Công cụ dev lên.
        private void OpenTools()
        {
            panel.OpenTab(HubTab.Commands);
            panel.Push(AdvancedPage.Root());
        }

        /// Đổi nấc; panel đang đóng thì mở ở tab Lệnh để thấy ngay kết quả.
        private void ShowSheet(DebugHubSheet detent)
        {
            if (!panel.IsOpen) panel.OpenTab(HubTab.Commands);
            panel.SetDetent(detent);
        }

        #endregion

        #region Open / close

        /// Mở với ô trống (Gần đây, Đã ghim). <paramref name="typed"/>: phím vừa mở bảng (`/`, `k`) — nếu nó lọt vào ô nhập ở
        /// frame kế thì xoá đi.
        internal void Open(char typed = '\0')
        {
            if (!IsOpen) gameObject.SetActive(true);
            transform.SetAsLastSibling();
            arming.Forget();
            swallow = char.ToLowerInvariant(typed);
            swallowUntil = Time.frameCount + 2;
            SetQuery(string.Empty, null);
            Layout();
            Focus();
        }

        internal void Close()
        {
            if (!IsOpen) return;
            arming.Forget();
            refocus = false;
            if (input.isFocused) input.DeactivateInputField();
            var events = EventSystem.current;
            if (events && events.currentSelectedGameObject && events.currentSelectedGameObject.transform.IsChildOf(transform))
                events.SetSelectedGameObject(null);
            gameObject.SetActive(false);
        }

        /// HubKeyboard vừa xử lý Enter của bàn phím thật trong frame này: onSubmit của ô nhập (cùng frame) bỏ qua.
        internal void MarkKeySubmit() => keySubmitFrame = Time.frameCount;

        private void Focus()
        {
            refocus = false;
            if (!EventSystem.current || !input) return;
            CaretToEnd();
            if (input.isFocused) return;
            input.Select();
            input.ActivateInputField();
        }

        private void Update()
        {
            Tick(DebugHubPanel.Clock());
            if (root && root.rect.size != laidOut) Layout();
        }

        /// Hẹn giờ: gỡ lên cò quá hạn. Update gọi mỗi frame; test gọi với giờ tự chọn.
        internal void Tick(float now) => arming.Tick(now);

        /// Sau khi EventSystem xử lý phím: giữ con trỏ trong ô (Enter của TMP bỏ focus, ↑/↓ dời con trỏ về đầu). Mật độ Gọn (chuột,
        /// bàn phím) luôn giữ focus; Thoáng chỉ sau khi bảng tự điền chữ — không bật bàn phím ảo mỗi lần chạm ra ngoài ô.
        private void LateUpdate()
        {
            if (!input) return;
            if (refocus || (panel && panel.Density == DebugHubDensity.Compact && !input.isFocused)) Focus();
        }

        #endregion

        #region Query

        private void OnTyped(string value)
        {
            // Phím mở bảng (`/`, Ctrl+K) lọt vào ô ở frame ngay sau: bỏ.
            if (swallow != '\0' && Time.frameCount <= swallowUntil && value.Length == 1 &&
                (char.ToLowerInvariant(value[0]) == swallow || char.IsControl(value[0])))
            {
                swallow = '\0';
                input.SetTextWithoutNotify(string.Empty);
            }
            arming.Disarm();
            preferred = null;
            Rebuild();
        }

        private void SetQuery(string text, DebugRegistry.Entry prefer)
        {
            input.SetTextWithoutNotify(text);
            CaretToEnd();
            arming.Disarm();
            preferred = prefer;
            Rebuild();
            preferred = null;
        }

        /// Con trỏ về cuối chữ (theo vị trí trong chuỗi: không cần chữ đã vẽ lại).
        private void CaretToEnd() => input.stringPosition = input.text.Length;

        /// Dựng lại danh sách theo chữ đang gõ; dòng chọn về đầu (hoặc về lệnh vừa điền tên).
        internal void Rebuild()
        {
            items = PaletteSearch.Build(input.text, hub);
            selected = 0;
            if (preferred != null)
            {
                var index = items.FindIndex(item => item.Entry == preferred);
                if (index >= 0) selected = index;
            }
            Render();
        }

        #endregion

        #region Keys

        /// ↑/↓: dời dòng chọn, kẹp ở hai đầu.
        internal void Move(int delta)
        {
            if (items.Count == 0) return;
            selected = Mathf.Clamp(selected + delta, 0, items.Count - 1);
            Paint();
            Reveal(selected);
            // ↑/↓ của TMP (một dòng) dời con trỏ về đầu ô: đưa về cuối sau khi EventSystem xử lý phím.
            refocus = true;
        }

        /// Tab: điền tên lệnh đang chọn + dấu cách, chờ gõ đối số.
        internal void Complete()
        {
            var item = SelectedItem;
            if (item == null || item.Entry == null) return;
            Fill(item);
        }

        /// Chạm vào một dòng = Enter trên dòng đó (giữ Shift = ghim).
        internal void Choose(int index, bool pin)
        {
            if (index < 0 || index >= items.Count) return;
            selected = index;
            Submit(pin);
        }

        /// Enter (<paramref name="pin"/> = Shift+Enter: ghim / bỏ ghim). Lệnh: chạy (`.Confirms()`: lần đầu lên cò, lần hai chạy);
        /// lệnh cần đối số mà chưa gõ: điền tên rồi chờ. Giá trị: có đối số thì gán; bool thì bật/tắt; chỉ đọc thì copy; còn lại
        /// điền tên. Chạy đi qua đúng luồng của row (CommandsPage.RunNow: dòng kết quả, Gần đây, Dismiss / HidesHub).
        internal void Submit(bool pin)
        {
            SubmitSelected(pin);
            // Enter của TMP bỏ focus ô nhập: bảng còn mở (lên cò, ghim, điền tên) thì lấy lại.
            if (IsOpen) refocus = true;
        }

        private void SubmitSelected(bool pin)
        {
            var item = SelectedItem;
            if (item == null) return;
            if (item.Hub != null)
            {
                if (pin) return;
                Close();
                item.Hub.Run?.Invoke();
                return;
            }

            var entry = item.Entry;
            if (entry.Detached || !entry.Alive)
            {
                panel.ShowResult($"\"{item.Name}\" chưa có trong cảnh này", true);
                Rebuild();
                return;
            }
            if (pin)
            {
                TogglePin(item);
                return;
            }

            switch (entry.Node)
            {
                case ActionNode action:
                    if (action.Parameters.Length > 0 && !item.HasValues)
                    {
                        Fill(item);
                        return;
                    }
                    Run(item, item.Values ?? Array.Empty<string>(), action.Parameters.Length > 0);
                    return;

                case ValueNode value:
                    if (item.HasValues)
                    {
                        Run(item, item.Values, false);
                        return;
                    }
                    if (value.Set == null || !DebugValues.IsInlineValue(value.Declared))
                    {
                        Copy(item, value);
                        return;
                    }
                    if (value.Declared == typeof(bool) && value.Options == null)
                    {
                        string now;
                        try { now = DebugValues.ToText(value.Get()); }
                        catch (Exception exception)
                        {
                            panel.ShowResult($"{item.Name}: {LogText.Escape(exception.Unwrap().Message)}", true);
                            return;
                        }
                        Run(item, new[] { now == "true" ? "false" : "true" }, false);
                        return;
                    }
                    Fill(item);
                    return;
            }
        }

        private void Run(PaletteItem item, string[] values, bool rememberArgs)
        {
            var entry = item.Entry;
            if (!arming.Press(entry, entry.Node.Confirm, DebugHubPanel.Clock())) return;
            Close();
            if (rememberArgs && entry.Node is ActionNode action)
            {
                LastArgs.Set(action, values);
                DebugRegistry.StoreArgs(action, (string[])values.Clone());
            }
            var open = panel.IsOpen;
            CommandsPage.RunNow(panel, entry, values);
            // Panel bên dưới vẫn mở: giá trị, Gần đây trên row đổi theo.
            if (open && panel.IsOpen) panel.Refresh();
        }

        private void Copy(PaletteItem item, ValueNode node)
        {
            string text;
            try { text = DebugValues.ToText(node.Get()); }
            catch (Exception exception)
            {
                panel.ShowResult($"{item.Name}: {LogText.Escape(exception.Unwrap().Message)}", true);
                return;
            }
            Close();
            GUIUtility.systemCopyBuffer = text;
            panel.ShowResult($"đã copy {item.Name}: {LogText.Escape(text)}", false);
        }

        private void Fill(PaletteItem item)
        {
            SetQuery(PaletteSearch.FillText(item) + " ", item.Entry);
            refocus = true;
        }

        /// Ghim đúng dòng này: có đối số (gõ, Gần đây, ghim) thì ghim preset; lệnh có tham số mà chưa gõ thì ghim với đối số lần trước
        /// / `.Defaults()` (PinTarget.Live); còn lại ghim sống. Bảng vẫn mở, dòng hiện "đã ghim".
        private void TogglePin(PaletteItem item)
        {
            var arguments = ArgumentsOf(item);
            if (item.HasValues && arguments == null)
            {
                panel.ShowResult($"{item.Name}: tham số chưa hợp lệ (hoặc là object), không ghim được.", true);
                return;
            }
            var target = arguments != null
                ? PinTarget.WithArguments(item.Entry, item.Name, arguments)
                : PinTarget.Live(item.Entry, item.Name);
            panel.TogglePin(target);
            Render();
        }

        /// Đối số đã mã hoá của dòng: của mục Gần đây / ghim, hoặc mã hoá từ chữ đã gõ. null khi không có (hoặc không mã hoá được).
        private static string ArgumentsOf(PaletteItem item)
        {
            if (!item.HasValues) return item.Arguments is { Length: > 0 } ? item.Arguments : null;
            if (!string.IsNullOrEmpty(item.Arguments)) return item.Arguments;
            return DebugRegistry.TryEncode(item.Entry.Node, item.Values, out var encoded) ? encoded : null;
        }

        private static bool IsPinned(PaletteItem item)
        {
            if (item.Entry == null) return false;
            var path = item.Entry.Path;
            var arguments = ArgumentsOf(item);
            if (arguments != null) return Pins.Contains(path, arguments);
            if (item.Entry.Node is ActionNode action && action.Parameters.Length > 0)
                return Pins.ContainsPath(path, action.Parameters.Length);
            return Pins.Contains(path, string.Empty);
        }

        #endregion

        #region Render

        private void Render()
        {
            if (!content) return;
            var order = 0;
            var rowIndex = 0;
            var headerIndex = 0;
            string group = null;
            var height = 0f;
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item.Group != null && item.Group != group)
                {
                    group = item.Group;
                    var header = HeaderAt(headerIndex++);
                    header.text = item.Group;
                    header.transform.SetSiblingIndex(order++);
                    height += GROUP_HEIGHT + SPACING;
                }
                var row = RowAt(rowIndex++);
                row.Button.gameObject.SetActive(true);
                row.Button.transform.SetSiblingIndex(order++);
                row.Name.text = NameText(item, i);
                row.Detail.text = DetailText(item);
                var index = i;
                row.Button.onClick.RemoveAllListeners();
                row.Button.onClick.AddListener(() => Choose(index, HubKeys.ShiftHeld()));
                height += ITEM_HEIGHT + SPACING;
            }
            for (var i = rowIndex; i < rows.Count; i++)
            {
                rows[i].Button.onClick.RemoveAllListeners();
                rows[i].Button.gameObject.SetActive(false);
            }
            for (var i = headerIndex; i < headers.Count; i++) headers[i].gameObject.SetActive(false);

            empty ??= newText(content, "Empty");
            empty.gameObject.SetActive(items.Count == 0);
            if (items.Count == 0)
            {
                empty.text = string.IsNullOrWhiteSpace(input.text)
                    ? "Gõ tên lệnh. Lệnh vừa chạy và lệnh đã ghim hiện ở đây."
                    : $"Không có lệnh khớp \"{LogText.Escape(input.text.Trim())}\"";
                empty.transform.SetSiblingIndex(order);
                height = GROUP_HEIGHT * 1.5f;
            }

            listElement.preferredHeight = Mathf.Min(height, VISIBLE_ROWS * (ITEM_HEIGHT + SPACING));
            footer.gameObject.SetActive(panel.Density == DebugHubDensity.Compact);
            Paint();
            LayoutRebuilder.ForceRebuildLayoutImmediate(box);
            Reveal(selected);
        }

        private PaletteRow RowAt(int index)
        {
            while (rows.Count <= index) rows.Add(newRow(content));
            return rows[index];
        }

        private TMP_Text HeaderAt(int index)
        {
            while (headers.Count <= index) headers.Add(newText(content, "Group"));
            headers[index].gameObject.SetActive(true);
            return headers[index];
        }

        /// Dòng chọn sáng; dòng lên cò đỏ.
        private void Paint()
        {
            for (var i = 0; i < items.Count && i < rows.Count; i++)
            {
                var armed = items[i].Entry != null && ArmedEntry == items[i].Entry;
                rows[i].Button.image.color = armed ? Arming.Tint : i == selected ? SelectedColor : Color.clear;
            }
        }

        /// Tên (chữ khớp tô accent) + đối số đậm + nhóm mờ (`– đã ghim`). Tên và đối số là dữ liệu: qua Escape.
        private string NameText(PaletteItem item, int index)
        {
            var text = new StringBuilder();
            if (item.Entry != null && ArmedEntry == item.Entry)
                text.Append("<color=").Append(ARMED_TEXT).Append('>').Append(ARMED_PREFIX).Append("</color>");
            text.Append(Highlight(item.Name, item.Marks));
            if (item.HasValues)
            {
                var shown = !string.IsNullOrEmpty(item.Arguments) ? item.Arguments : string.Join(" ", item.Values);
                text.Append(item.Entry.Node is ValueNode ? " = " : " ").Append("<b>").Append(LogText.Escape(shown)).Append("</b>");
            }
            var tail = item.Hub != null ? "hub" : item.Category != null ? LogText.Escape(item.Category) : null;
            if (IsPinned(item)) tail = tail == null ? "đã ghim" : tail + " – đã ghim";
            if (tail != null) text.Append("  <size=80%><color=").Append(Palette.MUTED).Append('>').Append(tail).Append("</color></size>");
            return text.ToString();
        }

        /// Chữ phụ bên phải: tham số còn thiếu (`‹level›`), giá trị hiện tại, hoặc trạng thái của lệnh hub.
        private static string DetailText(PaletteItem item)
        {
            if (item.Hub != null)
            {
                var detail = item.Hub.Detail?.Invoke();
                return detail == null ? string.Empty : $"<color={Palette.MUTED}>{detail}</color>";
            }
            if (item.HasValues) return string.Empty;
            switch (item.Entry.Node)
            {
                case ActionNode action when action.Parameters.Length > 0:
                {
                    var names = new StringBuilder();
                    foreach (var parameter in action.Parameters)
                    {
                        if (names.Length > 0) names.Append(' ');
                        names.Append('‹').Append(parameter.Name).Append('›');
                    }
                    return $"<color={Palette.WARN}>{LogText.Escape(names.ToString())}</color>";
                }
                case ValueNode value:
                    try { return $"<color={Palette.DIM}>{LogText.Escape(DebugValues.ToText(value.Get()))}</color>"; }
                    catch (Exception) { return string.Empty; }
                default:
                    return string.Empty;
            }
        }

        /// Escape từng đoạn, đoạn khớp tô accent đậm (tag nằm ngoài noparse nên vẫn có tác dụng).
        internal static string Highlight(string name, IReadOnlyList<int> marks)
        {
            name ??= string.Empty;
            if (marks == null || marks.Count == 0) return LogText.Escape(name);
            var accent = "#" + ColorUtility.ToHtmlStringRGB(DebugHubPanel.Accent);
            var hit = new bool[name.Length];
            foreach (var mark in marks)
            {
                if (mark >= 0 && mark < hit.Length) hit[mark] = true;
            }
            var text = new StringBuilder();
            var start = 0;
            for (var i = 1; i <= name.Length; i++)
            {
                if (i < name.Length && hit[i] == hit[start]) continue;
                var run = LogText.Escape(name.Substring(start, i - start));
                if (hit[start]) text.Append("<color=").Append(accent).Append("><b>").Append(run).Append("</b></color>");
                else text.Append(run);
                start = i;
            }
            return text.ToString();
        }

        /// Cuộn danh sách cho dòng <paramref name="index"/> nằm trong khung.
        private void Reveal(int index)
        {
            if (index < 0 || index >= rows.Count || !rows[index].Button.gameObject.activeSelf) return;
            var viewport = scroll.viewport ? scroll.viewport : (RectTransform)scroll.transform;
            var scrollable = content.rect.height - viewport.rect.height;
            if (scrollable <= 0f) return;
            var rect = (RectTransform)rows[index].Button.transform;
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var top = content.rect.yMax - content.InverseTransformPoint(corners[1]).y;
            var bottom = top + rect.rect.height;
            var scrolled = (1f - scroll.verticalNormalizedPosition) * scrollable;
            if (top < scrolled) scrolled = top;
            else if (bottom > scrolled + viewport.rect.height) scrolled = bottom - viewport.rect.height;
            else return;
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(scrolled / scrollable);
        }

        /// Hộp rộng như window của panel (trần theo mật độ), cách mép trên vùng an toàn <see cref="TOP"/>.
        private void Layout()
        {
            if (!root || !box) return;
            laidOut = root.rect.size;
            var area = HubScreen.SafeAreaIn(root);
            var width = Mathf.Min(MAX_WIDTH / panel.UiScale, Mathf.Max(1f, root.rect.width - 64f));
            box.sizeDelta = new Vector2(width, box.sizeDelta.y);
            box.anchoredPosition = new Vector2(0f, -(root.rect.yMax - area.yMax) - TOP);
            LayoutRebuilder.ForceRebuildLayoutImmediate(box);
        }

        #endregion
    }
}
