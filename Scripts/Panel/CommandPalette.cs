using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Bảng lệnh: ô gõ ở gần đỉnh màn hình, danh sách lệnh khớp bên dưới. Gõ tên (tìm mờ, bỏ dấu), gõ luôn đối số sau tên
    /// (`goto 30`, `fps off`), Enter là chạy. Mở bằng ô tìm của trang Lệnh (và Ctrl/Cmd+K, `/` — HubKeyboard), kể cả khi panel đóng: bảng nằm ở
    /// lớp riêng của HubDocument (<see cref="HubLayer.Palette"/>, trên panel, dưới dòng kết quả), không trong panel.
    ///
    /// Phím trong ô gõ (đang có focus): Enter / Shift+Enter (ghim), Tab, ↑↓, Esc — ô tự đọc (KeyDownEvent); phím toàn cục là việc của
    /// HubKeyboard, gọi cùng <see cref="Move"/>, <see cref="Submit"/>, <see cref="Complete"/>, <see cref="Close"/>. Chạm vào một
    /// dòng = Enter trên dòng đó; chạm ra ngoài hộp = đóng. Tìm và tách đối số ở <see cref="PaletteSearch"/>.
    ///
    /// Dựng bằng code lần đầu mở (DebugHubPanel.PaletteBox), máy chưa mở khoá không có element nào. Dòng là pool: gõ thêm chữ chỉ gán
    /// lại chữ / class cho dòng có sẵn.
    internal sealed class CommandPalette
    {
        /// Số dòng thấy cùng lúc; nhiều hơn thì cuộn.
        internal const int VISIBLE_ROWS = 9;

        internal const string FOOTER = "Enter chạy – Shift+Enter ghim – Tab điền tên – Esc đóng";
        internal const string ARMED_PREFIX = "Enter lần nữa: ";
        internal const string PLACEHOLDER = "Gõ tên lệnh, rồi tham số…";

        /// Đơn vị panel Thoáng (canvas 1080 cũ) như mọi hằng layout của hub; Gọn nhỏ theo PanelSettings.
        internal const float MAX_WIDTH = 1000f;
        internal const float TOP = 48f;
        internal const float SIDE = 32f;
        internal const float ITEM_HEIGHT = 112f;
        internal const float SPACING = 4f;

        private readonly DebugHubPanel panel;
        private readonly VisualElement root;
        private readonly VisualElement safe;
        private readonly VisualElement box;
        private readonly TextField input;
        private readonly ScrollView list;
        private readonly Label footer;
        private readonly Label empty;

        private readonly List<PaletteRow> rows = new();
        private readonly List<Label> headers = new();
        private readonly List<HubCommand> hub;
        private readonly Arming arming;
        private List<PaletteItem> items = new();
        private int selected;
        private DebugRegistry.Entry preferred;
        private Rect appliedSafe;
        private char swallow;
        private int swallowUntil;
        private bool refocus;

        /// Một dòng kết quả: nút phủ cả dòng, tên (trái) và chữ phụ (phải). Tạo một lần, chỉ số cố định (dòng i = mục i).
        internal sealed class PaletteRow
        {
            internal Button Button;
            internal Label Name;
            internal Label Detail;
        }

        internal CommandPalette(DebugHubPanel owner, VisualElement host)
        {
            panel = owner;
            arming = new Arming((_, _) => Render());
            hub = BuildHubCommands();

            root = new VisualElement { name = "Palette", pickingMode = PickingMode.Ignore };
            root.AddToClassList("hub-palette");
            root.Show(false);

            // Nền: bấm ra ngoài hộp là đóng. Con riêng (không phải gốc): chạm vào hộp không tới đây.
            var backdrop = new VisualElement { name = "Backdrop" };
            backdrop.AddToClassList("hub-palette__backdrop");
            backdrop.RegisterCallback<PointerDownEvent>(_ => Close());
            root.Add(backdrop);

            safe = new VisualElement { name = "Safe", pickingMode = PickingMode.Ignore };
            safe.AddToClassList("hub-palette__safe");
            root.Add(safe);

            box = new VisualElement { name = "Box" };
            box.AddToClassList("hub-palette__box");
            safe.Add(box);

            input = new TextField { name = "Input", selectAllOnFocus = false, selectAllOnMouseUp = false };
            input.AddToClassList("hub-palette__input");
            input.textEdition.placeholder = PLACEHOLDER;
            input.RegisterValueChangedCallback(e => OnTyped(e.newValue));
            input.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            // Điều hướng của UI Toolkit (Tab, mũi tên, Esc từ InputSystemUIInputModule) không được dời focus khỏi ô: phím đã xử lý ở trên.
            input.RegisterCallback<NavigationMoveEvent>(Swallow, TrickleDown.TrickleDown);
            input.RegisterCallback<NavigationCancelEvent>(Swallow, TrickleDown.TrickleDown);
            input.RegisterCallback<NavigationSubmitEvent>(Swallow, TrickleDown.TrickleDown);
            // Nút Xong của bàn phím ảo = Enter (onSubmit của TMP ở bản uGUI). Đóng bảng (Close → Blur), Huỷ, chạm ra ngoài: không chạy.
            SoftKeyboard.Attach(input, () =>
            {
                if (IsOpen) Submit(false);
            });
            box.Add(input);

            list = new ScrollView(ScrollViewMode.Vertical) { name = "List" };
            list.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            Ui.Scrollable(list);
            list.AddToClassList("hub-palette__list");
            list.style.maxHeight = VISIBLE_ROWS * (ITEM_HEIGHT + SPACING);
            box.Add(list);

            empty = Ui.NewLabel("hub-palette__empty");
            empty.name = "Empty";
            empty.pickingMode = PickingMode.Ignore;
            empty.enableRichText = true;
            list.Add(empty);

            footer = Ui.NewLabel("hub-palette__footer", FOOTER);
            footer.name = "Hints";
            footer.pickingMode = PickingMode.Ignore;
            box.Add(footer);

            host.Add(root);
        }

        internal bool IsOpen => root.Shown();

        /// Element gốc (lớp Palette của HubDocument). Test / bộ chụp đọc.
        internal VisualElement Root => root;

        /// Hộp nổi (ô gõ + danh sách + chân bảng).
        internal VisualElement Box => box;

        internal TextField Input => input;

        /// Chữ đang gõ. Gán = như gõ (dựng lại danh sách, gỡ lên cò).
        internal string Query
        {
            get => input.value;
            set => SetQuery(value ?? string.Empty, null);
        }

        internal IReadOnlyList<PaletteItem> Items => items;

        internal int Selected => selected;

        internal PaletteItem SelectedItem => selected >= 0 && selected < items.Count ? items[selected] : null;

        internal IReadOnlyList<HubCommand> HubCommands => hub;

        /// Lệnh đang lên cò (`.Confirms()`: Enter lần đầu), null khi không có.
        internal DebugRegistry.Entry ArmedEntry => arming.Armed as DebugRegistry.Entry;

        /// Chân bảng (gợi ý phím) đang hiện — chỉ ở mật độ Gọn.
        internal bool FooterShown => footer.Shown();

        /// Chữ trên dòng thứ <paramref name="index"/> của <see cref="Items"/> (test đọc).
        internal string LabelOf(int index) => index >= 0 && index < items.Count && index < rows.Count ? rows[index].Name.text : null;

        internal string DetailOf(int index) => index >= 0 && index < items.Count && index < rows.Count ? rows[index].Detail.text : null;

        /// Nút của dòng thứ <paramref name="index"/> (test bấm).
        internal Button RowButton(int index) => index >= 0 && index < rows.Count ? rows[index].Button : null;

        /// Tiêu đề nhóm đang hiện (Gần đây, Đã ghim), theo thứ tự.
        internal List<string> GroupHeaders()
        {
            var shown = new List<string>();
            foreach (var header in headers)
                if (header.Shown()) shown.Add(header.text);
            return shown;
        }

        #region Hub commands

        /// Lệnh của chính hub, tìm cùng lệnh của game (điểm thấp hơn một chút).
        private List<HubCommand> BuildHubCommands()
        {
            string Using(bool on) => on ? "đang dùng" : null;
            return new List<HubCommand>
            {
                new("Mở Log", () => panel.OpenTab(HubTab.Log, toRoot: true)),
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

        /// Công cụ dev không còn là tab: về gốc tab Lệnh rồi đẩy trang Công cụ dev lên. Về gốc trước: mỗi tab giữ chồng trang
        /// riêng, đẩy lên trang sâu đang cất là gọi vài lần thì phải bấm ‹ vài lần mới về.
        private void OpenTools()
        {
            panel.OpenTab(HubTab.Commands, toRoot: true);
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

        /// Mở với ô trống (Gần đây, Đã ghim). <paramref name="typed"/>: phím vừa mở bảng (`/`, `k`) — nếu nó lọt vào ô gõ ở frame kế
        /// thì xoá đi.
        internal void Open(char typed = '\0')
        {
            root.Show(true);
            root.BringToFront();
            arming.Forget();
            swallow = char.ToLowerInvariant(typed);
            swallowUntil = Time.frameCount + 2;
            SetQuery(string.Empty, null);
            Layout();
            // Ô vừa hiện chưa có style (display) nên chưa nhận focus được: thử ngay, và lấy lại ở nhịp kế (Tick).
            Focus();
            refocus = true;
        }

        internal void Close()
        {
            if (!IsOpen) return;
            arming.Forget();
            refocus = false;
            // display:none không lấy focus đi: ô ẩn còn giữ focus thì phím gõ tiếp vào ô vô hình, bàn phím ảo còn nằm đó.
            input.Blur();
            root.Show(false);
        }

        /// Ô gõ đang giữ focus: phím Enter / Tab / ↑↓ / Esc tới đây (OnKeyDown), HubKeyboard không đọc lại.
        internal bool InputFocused
        {
            get
            {
                var focused = input.focusController?.focusedElement as VisualElement;
                return focused != null && (focused == input || input.Contains(focused));
            }
        }

        private void Focus()
        {
            CaretToEnd();
            if (!InputFocused) input.Focus();
        }

        /// Một nhịp (DebugHub.Update khi bảng mở; test gọi tay với giờ tự chọn): gỡ lên cò quá hạn; xếp lại theo vùng an toàn; giữ con
        /// trỏ trong ô — Gọn (chuột, bàn phím) luôn giữ, Thoáng chỉ sau khi bảng tự điền chữ (không bật bàn phím ảo mỗi lần chạm ra ngoài).
        internal void Tick(float now)
        {
            arming.Tick(now);
            if (!IsOpen) return;
            if (HubScreen.SafeArea != appliedSafe) Layout();
            if (refocus || (panel.Density == DebugHubDensity.Compact && !InputFocused))
            {
                if (input.resolvedStyle.display != DisplayStyle.None) refocus = false;
                Focus();
            }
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
                input.SetValueWithoutNotify(string.Empty);
            }
            arming.Disarm();
            preferred = null;
            Rebuild();
        }

        private void SetQuery(string text, DebugRegistry.Entry prefer)
        {
            input.SetValueWithoutNotify(text);
            CaretToEnd();
            arming.Disarm();
            preferred = prefer;
            Rebuild();
            preferred = null;
        }

        private void CaretToEnd()
        {
            var end = input.value?.Length ?? 0;
            input.SelectRange(end, end);
        }

        /// Dựng lại danh sách theo chữ đang gõ; dòng chọn về đầu (hoặc về lệnh vừa điền tên).
        internal void Rebuild()
        {
            items = PaletteSearch.Build(input.value, hub);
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

        /// Phím trong ô gõ: Enter / Shift+Enter, Tab, ↑↓, Esc. Chặn ở pha trickle để TextField không xử lý (Tab không chèn / không dời
        /// focus, ↑↓ không dời con trỏ).
        private void OnKeyDown(KeyDownEvent evt)
        {
            switch (evt.keyCode)
            {
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    Submit(evt.shiftKey);
                    // Chạy / mở trang bằng Enter của bảng lệnh: người dùng đang ở bàn phím (Nửa màn: phím dòng về panel).
                    if (!IsOpen && panel.IsOpen) panel.Engage();
                    break;
                case KeyCode.Tab:
                    Complete();
                    break;
                case KeyCode.UpArrow:
                    Move(-1);
                    break;
                case KeyCode.DownArrow:
                    Move(1);
                    break;
                case KeyCode.Escape:
                    Close();
                    break;
                default:
                    // Ký tự đi kèm phím đã xử lý (`\n`, `\t`) tới như KeyDown riêng không keyCode: không cho vào ô.
                    if (evt.keyCode == KeyCode.None && evt.character is '\n' or '\r' or '\t' or (char)27) break;
                    return;
            }
            // HubKeyboard bỏ qua phím của frame này: không chạy / đóng hai lần (ô vừa đóng thì "ô đang focus" thôi chưa đủ).
            panel.TookKey();
            evt.StopImmediatePropagation();
            input.focusController?.IgnoreEvent(evt);
        }

        private void Swallow(EventBase evt)
        {
            evt.StopPropagation();
            input.focusController?.IgnoreEvent(evt);
        }

        /// ↑/↓: dời dòng chọn, kẹp ở hai đầu.
        internal void Move(int delta)
        {
            if (items.Count == 0) return;
            selected = Mathf.Clamp(selected + delta, 0, items.Count - 1);
            Paint();
            Reveal(selected);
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
            // Bảng còn mở (lên cò, ghim, điền tên): giữ con trỏ trong ô.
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

                case WidgetNode widget:
                    CopyWidget(item, widget);
                    return;
            }
        }

        /// Widget (`DebugHub.AddWidget`) không chạy được: Enter copy bản đọc gọn như ô chỉ đọc; widget không có bản gọn thì nói nó chỉ
        /// xem được trong panel (bảng vẫn mở).
        private void CopyWidget(PaletteItem item, WidgetNode node)
        {
            var text = WidgetReadout.Read(node);
            if (string.IsNullOrEmpty(text))
            {
                panel.ShowReport($"{item.Name}: widget, xem trong panel", false);
                return;
            }
            Close();
            GUIUtility.systemCopyBuffer = text;
            panel.ShowResult($"đã copy {item.Name}: {LogText.Escape(text)}", false);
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
            var order = 0;
            var rowIndex = 0;
            var headerIndex = 0;
            string group = null;
            var container = list.contentContainer;
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item.Group != null && item.Group != group)
                {
                    group = item.Group;
                    var header = HeaderAt(headerIndex++);
                    header.text = item.Group;
                    Place(container, header, order++);
                }
                var row = RowAt(rowIndex++);
                row.Button.Show(true);
                Place(container, row.Button, order++);
                row.Name.text = NameText(item);
                row.Detail.text = DetailText(item);
                row.Detail.Show(row.Detail.text.Length > 0);
            }
            for (var i = rowIndex; i < rows.Count; i++) rows[i].Button.Show(false);
            for (var i = headerIndex; i < headers.Count; i++) headers[i].Show(false);

            empty.Show(items.Count == 0);
            if (items.Count == 0)
            {
                empty.text = string.IsNullOrWhiteSpace(input.value)
                    ? "Gõ tên lệnh. Lệnh vừa chạy và lệnh đã ghim hiện ở đây."
                    : $"Không có lệnh khớp \"{LogText.Escape(input.value.Trim())}\"";
                Place(container, empty, order);
            }

            footer.Show(panel.Density == DebugHubDensity.Compact);
            Paint();
            Reveal(selected, false);
        }

        /// Đưa element tới vị trí <paramref name="index"/> trong danh sách; đã đúng chỗ thì không đụng (gõ thêm chữ không xếp lại cây).
        private static void Place(VisualElement container, VisualElement element, int index)
        {
            if (index < container.childCount && container[index] == element) return;
            element.RemoveFromHierarchy();
            container.Insert(Mathf.Min(index, container.childCount), element);
        }

        private PaletteRow RowAt(int index)
        {
            while (rows.Count <= index) rows.Add(NewRow(rows.Count));
            return rows[index];
        }

        /// Dòng i luôn ứng với mục i: closure tạo một lần ở đây, không mỗi lần dựng lại danh sách. Nút không nhận focus — chạm vào dòng
        /// không kéo focus khỏi ô gõ.
        private PaletteRow NewRow(int index)
        {
            var button = new Button { name = "Item", focusable = false };
            button.AddToClassList("hub-palette__item");
            button.clickable.clickedWithEventInfo += evt => Choose(index, ShiftOf(evt));
            var name = Ui.NewLabel("hub-palette__name");
            name.pickingMode = PickingMode.Ignore;
            name.enableRichText = true;
            var detail = Ui.NewLabel("hub-palette__detail");
            detail.pickingMode = PickingMode.Ignore;
            detail.enableRichText = true;
            button.Add(name);
            button.Add(detail);
            return new PaletteRow { Button = button, Name = name, Detail = detail };
        }

        private static bool ShiftOf(EventBase evt) => evt switch
        {
            IPointerEvent pointer => pointer.shiftKey,
            IMouseEvent mouse => mouse.shiftKey,
            IKeyboardEvent key => key.shiftKey,
            _ => HubKeys.ShiftHeld(),
        };

        private Label HeaderAt(int index)
        {
            while (headers.Count <= index)
            {
                var header = Ui.NewLabel("hub-palette__group");
                header.name = "Group";
                header.pickingMode = PickingMode.Ignore;
                headers.Add(header);
            }
            headers[index].Show(true);
            return headers[index];
        }

        /// Dòng chọn sáng; dòng lên cò đỏ.
        private void Paint()
        {
            for (var i = 0; i < items.Count && i < rows.Count; i++)
            {
                var armed = items[i].Entry != null && ArmedEntry == items[i].Entry;
                rows[i].Button.EnableInClassList("hub-palette__item--armed", armed);
                rows[i].Button.EnableInClassList("hub-palette__item--selected", !armed && i == selected);
            }
        }

        /// Tên (chữ khớp tô accent) + đối số đậm + nhóm mờ (`– đã ghim`). Tên và đối số là dữ liệu: qua Escape.
        private string NameText(PaletteItem item)
        {
            var text = new StringBuilder();
            if (item.Entry != null && ArmedEntry == item.Entry)
                text.Append("<color=").Append(Palette.BAD).Append('>').Append(ARMED_PREFIX).Append("</color>");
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
                case WidgetNode widget:
                {
                    var text = WidgetReadout.Read(widget);
                    return string.IsNullOrEmpty(text) ? string.Empty : $"<color={Palette.DIM}>{LogText.Escape(text)}</color>";
                }
                default:
                    return string.Empty;
            }
        }

        /// Escape từng đoạn, đoạn khớp tô accent đậm (tag nằm ngoài noparse nên vẫn có tác dụng).
        internal static string Highlight(string name, IReadOnlyList<int> marks)
        {
            name ??= string.Empty;
            if (marks == null || marks.Count == 0) return LogText.Escape(name);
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
                if (hit[start]) text.Append("<color=").Append(Palette.ACCENT).Append("><b>").Append(run).Append("</b></color>");
                else text.Append(run);
                start = i;
            }
            return text.ToString();
        }

        /// Cuộn danh sách cho dòng <paramref name="index"/> nằm trong khung. Dòng đầu: về đầu danh sách ngay (danh sách vừa dựng lại không giữ
        /// chỗ cuộn của chữ gõ trước). Dòng khác (↑↓, điền tên): cần layout — vừa dựng lại thì hẹn tới lượt cập nhật sau của panel (sau
        /// layout của frame này).
        private void Reveal(int index, bool laidOut = true)
        {
            if (index <= 0)
            {
                list.scrollOffset = Vector2.zero;
                return;
            }
            if (index >= rows.Count || !rows[index].Button.Shown()) return;
            if (!laidOut)
            {
                list.schedule.Execute(revealSelected ??= () => Reveal(selected));
                return;
            }
            if (float.IsNaN(list.contentViewport.layout.height)) return;
            list.ScrollTo(rows[index].Button);
        }

        private Action revealSelected;

        /// Vùng an toàn theo phần trăm màn (như ngăn kéo); hộp rộng như window của panel (trần theo hệ số cỡ — bản uGUI chia hằng cho
        /// hệ số), cách mép trên vùng an toàn <see cref="TOP"/>.
        private void Layout()
        {
            appliedSafe = HubScreen.SafeArea;
            HubScreen.Inset(safe, appliedSafe);
            box.style.maxWidth = MAX_WIDTH / Mathf.Max(0.01f, panel.UiScale);
        }

        #endregion
    }
}
