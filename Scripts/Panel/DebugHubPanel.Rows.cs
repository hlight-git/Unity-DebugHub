using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Row của panel: các hàm Add* mà page gọi. Dựng lại toàn bộ là element mới (xem Clear); lượt vá lấy lại row cũ (xem
    /// Acquire).
    public partial class DebugHubPanel
    {
        /// Chữ phụ từ chừng này ký tự trở xuống nằm cùng dòng bên phải nhãn (số đếm, giá trị số, enum); dài hơn thì xuống
        /// dưới nhãn — cắt `…` một giá trị dài là mất đúng phần cần đọc.
        private const int INLINE_DETAIL = 16;

        private readonly List<DebugHubRow> spawnedRows = new();

        /// Đang gỡ row cũ: ô nhập đang focus bị gỡ khỏi cây thì bắn FocusOut — lúc đó không được chốt giá trị.
        private bool clearing;

        /// ponytail: không pool — dựng lại toàn bộ tạo element mới; nhịp Live thì vá tại chỗ (spec ⑦), dựng lại chỉ khi
        /// cấu trúc đổi.
        private void Clear()
        {
            Build();
            FooterShown = false;
            clearing = true;
            try { scroll.Clear(); }
            finally { clearing = false; }
            spawnedRows.Clear();
            lastRow = null;
        }

        #region Elements

        /// Bound the number of expensive UI rows while keeping every result reachable.
        internal void AddPaged<T>(IReadOnlyList<T> items, Action<T> render, int pageSize = 40)
        {
            var state = stack.Peek();
            state.Offset = items.Count == 0 ? 0 : Mathf.Min(state.Offset, (items.Count - 1) / pageSize * pageSize);
            var end = Mathf.Min(state.Offset + pageSize, items.Count);
            if (items.Count > pageSize) AddText($"{state.Offset + 1}–{end} / {items.Count}");
            for (var i = state.Offset; i < end; i++) render(items[i]);
            if (state.Offset > 0) AddButton("‹ Trang trước", () => ChangePage(-pageSize));
            if (end < items.Count) AddButton("Trang tiếp ›", () => ChangePage(pageSize));
        }

        private void ChangePage(int delta)
        {
            stack.Peek().Offset = Mathf.Max(0, stack.Peek().Offset + delta);
            Rebuild();
            RestoreScroll(0f);
        }

        /// Row trung tính, không ngụ ý sẽ đi đâu hay chạy gì.
        internal void AddButton(string label, Action onClick, string description = null) =>
            Clickable("button", null, label, label, description, onClick, out _);

        /// Row có chevron: bấm là mở page khác. <paramref name="detail"/> nằm dưới nhãn để tên và giá trị không tranh
        /// chiều rộng trên màn hình hẹp; ngắn (số command) thì cùng dòng bên phải.
        internal void AddNavigation(string label, DebugPage page, string description = null, string detail = null) =>
            Navigation("nav", label, label, page, description, detail, detail != null && detail.Length <= 4);

        /// Khoá là nhãn gốc: giá trị của row chọn nằm ở chữ phụ, đổi mà vẫn vá được.
        private void Navigation(string kind, string key, string text, DebugPage page, string description, string detail,
            bool compactDetail)
        {
            var row = Clickable(kind, "nav", key, text, description, () => Push(page), out var fresh);
            // Nhãn một dòng, cắt `…`: để wrap là tên dài vỡ giữa từ (`AllIn1SpriteShaderAss` / `embly`) và row cao gấp
            // ba. Mô tả là Label riêng bên dưới nên không bị cắt theo.
            row.label.AddToClassList("row__label--single");
            var hasDetail = !string.IsNullOrEmpty(detail);
            if (fresh)
            {
                if (hasDetail) Detail(row, detail, compactDetail);
                row.button.Add(Ui.NewLabel("row__chevron", "›"));
                return;
            }
            // Có/không chữ phụ, hay chữ phụ đổi chỗ (ngắn cùng dòng ↔ dài dưới nhãn): cấu trúc đổi, dựng lại.
            if ((row.detail != null) != hasDetail || (hasDetail && row.detailCompact != compactDetail)) patchFailed = true;
            else if (hasDetail) row.detail.text = detail;
        }

        /// Ô đầu là nút bật/tắt riêng (sao yêu thích ở gốc Commands — ở đó mọi row là thư mục nên icon loại thừa): vùng bấm
        /// riêng trước nút chính, không vô tình mở row.
        internal void AttachLeadingToggle(DebugHubIcon.Symbol symbol, Color color, Action action)
        {
            var row = lastRow;
            if (row == null) return;
            row.leadSeen = true;
            if (row.lead == null)
            {
                if (!row.fresh) patchFailed = true;
                var button = Ui.NewButton("Lead", "row__lead-toggle", () => row.onLead?.Invoke());
                button.Add(new DebugHubIcon(symbol) { color = color });
                row.lead = button;
                row.Insert(0, button);
                row.AddToClassList("row--lead-toggle");
            }
            row.onLead = action;
            var icon = row.lead.Q<DebugHubIcon>();
            icon.symbol = symbol;
            icon.color = color;
        }

        /// Ô đầu là icon loại, nằm trong nút chính (chạm vào vẫn là chạm row): ▶ chạy, thùng rác cho lệnh phải xác nhận,
        /// thư mục. Nhận ra loại row không cần đọc màu chữ.
        internal void AttachLead(DebugHubIcon.Symbol symbol, string variant = null)
        {
            var row = lastRow;
            if (row == null || row.button == null) return;
            row.leadSeen = true;
            if (row.lead == null)
            {
                if (!row.fresh) patchFailed = true;
                row.lead = new VisualElement { name = "Lead", pickingMode = PickingMode.Ignore };
                row.lead.AddToClassList("row__lead");
                row.lead.Add(new DebugHubIcon(symbol));
                row.button.Insert(0, row.lead);
            }
            row.lead.Q<DebugHubIcon>().symbol = symbol;
            row.lead.EnableInClassList("row__lead--folder", symbol == DebugHubIcon.Symbol.Folder);
            row.EnableInClassList("row--danger", variant == "danger");
        }

        /// Row tối, tên màu accent: bấm là chạy ngay. Không tô nền accent — một page toàn row nền accent thì thành tường
        /// màu, và description trên nền đó đọc không nổi.
        internal void AddAction(string label, Action onClick, string description = null) =>
            Clickable("action", null, label, label, description, onClick, out _).label.AddToClassList("row__label--accent");

        /// Row nền accent: hành động chính của page (nút Run). Mỗi page chỉ nên có một cái.
        internal void AddPrimary(string label, Action onClick) =>
            Clickable("primary", "primary", label, label, null, onClick, out _);

        /// Footer ghim đáy window (ngoài vùng cuộn, không phải một row): nút chính ở giữa, hai nút phụ hai bên
        /// (action null = mờ). Rebuild tắt nó trước khi dựng trang kế, nên trang nào cần thì tự gọi lại.
        internal void ShowBar(string previous, Action onPrevious, string primary, Action onPrimary, string next, Action onNext,
            bool danger = false)
        {
            footerSet = true;
            FooterShown = true;
            footer.Set(previous, onPrevious, primary, onPrimary, next, onNext, danger);
        }

        internal void SetBarPrimaryEnabled(bool enabled) => footer.SetPrimaryEnabled(enabled);

        /// Footer là anh em của vùng cuộn trong window: hiện là vùng cuộn tự co, khỏi chỉnh lề.
        private bool FooterShown
        {
            get => footer.Root.Shown();
            set
            {
                if (FooterShown == value) return;
                footer.Root.Show(value);
                if (!value) footer.Release();
            }
        }

        internal void AddToggle(string label, bool value, Action<bool> onChanged, string description = null)
        {
            var row = Acquire("toggle", "toggle", label, out var fresh);
            if (fresh)
            {
                Column(row, row);
                row.toggle = new Toggle { name = "Switch" };
                row.toggle.AddToClassList("hub-switch");
                row.knob = new VisualElement { name = "Knob" };
                row.knob.AddToClassList("hub-switch__knob");
                row.toggle.Q(className: Toggle.checkmarkUssClassName).Add(row.knob);
                row.toggle.RegisterValueChangedCallback(e => row.onToggle?.Invoke(e.newValue));
                row.Add(row.toggle);
                // Chạm vào tên cũng gạt, như bản cũ; switch và nút `…` nằm ngoài cột chữ nên tự lo phần của chúng. Clickable
                // chứ không ClickEvent: nó giữ pointer lúc nhấn nên trang Live bỏ nhịp dựng lại tới khi nhả — ClickEvent trần
                // thì nhịp dựng lại giữa nhấn và nhả gỡ row, mất cú gạt.
                row.column.AddManipulator(new Clickable(() => row.toggle.value = !row.toggle.value));
            }
            row.label.text = label;
            SetDescription(row, description);
            row.onToggle = onChanged;
            // Không bắn sự kiện: giá trị đến từ game, không phải người dùng gạt.
            if (row.toggle.value != value) row.toggle.SetValueWithoutNotify(value);
        }

        /// Dòng lỗi của **một mục**, không phải của cả trang: có nền row như mọi dòng khác, chỉ khác màu chữ. Nhãn và lời
        /// lỗi là dữ liệu: qua Escape.
        internal void AddError(string label, string message) =>
            Clickable("error", null, label, $"<color={Palette.BAD}>{LogText.Escape(label)}</color>", LogText.Escape(message),
                null, out _);

        internal Label AddText(string content)
        {
            // Khoá theo vị trí: nội dung của dòng chữ thường chính là dữ liệu (bảng, trạng thái), cho vào khoá là nhịp nào
            // cũng lệch.
            var row = Acquire("text", "text", null, out var fresh);
            if (fresh)
            {
                row.label = Ui.NewLabel("row__label");
                row.Add(row.label);
            }
            row.label.text = content;
            // Bảng (NodeRenderer.RenderText) đặt NoWrap sau khi lấy Label: trả về mặc định trước, row vá lại không giữ kiểu cũ.
            row.label.style.whiteSpace = StyleKeyword.Null;
            row.Show(!string.IsNullOrEmpty(content));
            return row.label;
        }

        /// Tiêu đề mục ("Yêu thích", "Giá trị", "Stack trace"…): chữ nhỏ đậm trên một nhóm row, không có nền. Thay row chữ
        /// `<b>…</b>` — nhóm row bên dưới tự liền khối (Regroup).
        internal void AddSection(string title)
        {
            var row = Acquire("section", "section", title, out var fresh);
            if (fresh)
            {
                row.label = Ui.NewLabel("row__label");
                row.Add(row.label);
            }
            row.label.text = title;
        }

        /// Row chỉ đọc, bấm là copy. Giá trị ngắn nằm cùng dòng bên phải nhãn, dài thì dưới nhãn. Giá trị là dữ liệu của
        /// game: qua LogText.Escape.
        internal void AddCopyRow(string label, string value, string description = null)
        {
            var row = Clickable("copy", null, label, label, description, () =>
            {
                GUIUtility.systemCopyBuffer = value;
                ShowResult($"đã copy {label}", false);
            }, out var fresh);
            var text = LogText.Escape(value);
            var compact = Fits(value);
            if (compact) row.label.AddToClassList("row__label--single");
            if (fresh) Detail(row, text, compact);
            else if (row.detailCompact != compact) patchFailed = true;
            else row.detail.text = text;
        }

        /// Ô màu cho row Color vừa dựng (bậc 0): cạnh ô nhập nếu sửa được, trước cột chữ nếu chỉ đọc. Không phải widget:
        /// sửa màu vẫn đi đúng luồng chạy của node (Confirm, dòng kết quả) qua ô nhập. Project Register<Color> thì không
        /// tới đây.
        internal void AttachSwatch(Color color)
        {
            var row = lastRow;
            if (row == null) return;
            row.swatchSeen = true;
            if (row.swatch == null)
            {
                // Row cũ chưa có ô màu mà lượt này gắn: cấu trúc đổi.
                if (!row.fresh) patchFailed = true;
                row.swatch = new VisualElement { name = "Swatch" };
                row.swatch.AddToClassList("row__swatch");
                if (row.input != null) row.input.parent.Insert(0, row.swatch);
                else row.column.parent.Insert(row.column.parent.IndexOf(row.column), row.swatch);
            }
            row.swatch.style.backgroundColor = color;
        }

        /// Gắn nút `…` (page Thao tác) cho row vừa dựng. `run` đi kèm vì page Thao tác có thao tác `Gán` — nó phải đi
        /// qua đúng luồng chạy của node (Confirm, Dismiss, dòng kết quả), không được gọi thẳng node.Set.
        internal void AttachActions(ValueNode node, object current, Action<DebugNode, string[]> run)
        {
            if (lastRow == null) return;
            AttachIcon(DebugHubIcon.Symbol.More, () => Push(ActionsPage.For(node, current, run)));
        }

        /// Nút icon cùng màu với chữ của cột `…`. Hình vẽ chứ không phải ký tự: dấu "…" nằm ở chân dòng chữ nên lệch xuống
        /// so với nhãn, và font của game có thể không có ✓.
        private void AttachIcon(DebugHubIcon.Symbol symbol, Action action, string className = null)
        {
            var more = More(lastRow, action, string.Empty);
            if (more.Q<DebugHubIcon>() != null) return;
            var icon = new DebugHubIcon(symbol);
            if (className != null) icon.AddToClassList(className);
            more.Add(icon);
        }

        /// Chọn một giá trị trong danh sách: row hiện giá trị hiện tại, bấm vào thì mở page liệt kê lựa chọn, chọn xong
        /// tự back. Lựa chọn là dữ liệu (Node.Choice lấy từ API) nên hiện qua Escape; so và trả về vẫn là chuỗi gốc.
        internal void AddChoice(string label, IReadOnlyList<string> options, string current, Action<string> onChanged,
            string description = null)
        {
            Navigation("choice", label, label, new DebugPage(label, page =>
            {
                var any = false;
                foreach (var option in options)
                {
                    // Phần tử null trong danh sách lấy từ API: không có gì để hiện, cũng không có gì để chọn.
                    if (option == null) continue;
                    any = true;
                    var picked = option;
                    if (picked == current)
                    {
                        page.AddAction(LogText.Escape(picked), page.Pop);
                        // Không chỉ khác màu chữ: người khó phân biệt màu vẫn thấy cái đang chọn.
                        page.AttachIcon(DebugHubIcon.Symbol.Check, page.Pop, "icon--accent");
                        continue;
                    }
                    page.AddButton(LogText.Escape(picked), () =>
                    {
                        // Pop sau onChanged (ParamsPage phải StoreArgs trước khi dựng lại), nhưng chỉ khi onChanged không
                        // mở trang mới: node có Confirms() push trang xác nhận, Pop mù là gỡ luôn trang đó.
                        var depth = stack.Count;
                        onChanged?.Invoke(picked);
                        if (stack.Count == depth) page.Pop();
                    });
                }
                if (!any) page.AddText("Chưa có lựa chọn nào.");
            }), description, LogText.Escape(current), Fits(current));
        }

        /// Field cho một giá trị kiểu <paramref name="type"/>: enum ra page chọn, bool ra switch, còn lại là ô nhập. Mọi
        /// giá trị được validate bằng DebugValues.ParseArgument nên không có kiểu nào lọt qua mà không kiểm.
        ///
        /// <paramref name="onChanged"/> bắn theo từng lần sửa (page nhập liệu dùng để giữ giá trị),
        /// <paramref name="onSubmit"/> chỉ bắn khi người dùng chốt giá trị — row chạy ngay tại chỗ dùng cái này, không thì
        /// gõ "0.5" sẽ áp lần lượt "0" rồi "0.5". Switch và page chọn thì chốt luôn lúc đổi nên bắn cả hai.
        internal void AddField(string label, Type type, string current, Action<string> onChanged,
            Action<string> onSubmit = null, string description = null, bool allowVars = false)
        {
            if (type == typeof(bool))
            {
                bool.TryParse(current, out var on);
                AddToggle(label, on, value =>
                {
                    var text = value ? "true" : "false";
                    onChanged?.Invoke(text);
                    onSubmit?.Invoke(text);
                }, description);
                return;
            }

            if (type.IsEnum && !Attribute.IsDefined(type, typeof(FlagsAttribute)))
            {
                AddChoice(label, Enum.GetNames(type), current, value =>
                {
                    onChanged?.Invoke(value);
                    onSubmit?.Invoke(value);
                }, description);
                return;
            }

            var row = Acquire("input", "input", label, out var fresh);
            var field = row.field ??= new DebugHubRow.FieldState();
            if (fresh)
            {
                Column(row, row);
                // Ô chạy ngay tại chỗ (giá trị của game) mà là số/ký tự: cùng dòng bên phải nhãn, row cao như row thường.
                // Trang tác vụ (tham số, Gán…) chốt bằng nút chính nên giữ ô rộng dưới nhãn; chuỗi cần bề ngang cũng vậy.
                row.EnableInClassList("row--inline", onSubmit != null && IsShortInput(type));
                var line = new VisualElement();
                line.AddToClassList("row__line");
                row.Add(line);
                var input = row.input = new TextField { name = "Input" };
                input.AddToClassList("row__input");
                line.Add(input);

                var shape = Nullable.GetUnderlyingType(type) ?? type;
                // ponytail: chỉ đổi bàn phím ảo, không lọc ký tự như contentType của TMP — gõ sai thì chữ đỏ và không chốt.
                input.keyboardType = KeyboardFor(shape);
                input.maxLength = shape == typeof(char) ? 1 : -1;
                // Giá trị trước placeholder: class --placeholder (chữ mờ, nhỏ) chỉ được tính lúc gán placeholder, gán giá
                // trị bằng code sau đó không gỡ nó.
                input.SetValueWithoutNotify(current ?? string.Empty);
                input.textEdition.placeholder = DebugValues.ReadableName(shape);

                input.RegisterValueChangedCallback(e =>
                {
                    var state = row.field;
                    // GameObject/Component parse bằng GameObject.Find: tô màu theo từng phím là quét scene theo từng phím.
                    // Kiểu đó chỉ kiểm lúc chốt hoặc lúc bấm Run.
                    if (state.liveCheck)
                        ShowFieldError(row,
                            DebugValues.TryParse(e.newValue, state.type, out _, out var typingError, state.allowVars)
                                ? null
                                : typingError);
                    state.onChanged?.Invoke(e.newValue);
                });
                // ponytail: không có Esc-huỷ như wasCanceled của TMP — máy không có phím Esc; PC gõ lại là được.
                Ui.OnSubmit(input, value =>
                {
                    var state = row.field;
                    if (state.onSubmit == null || clearing || input.panel == null || value == state.current) return;
                    if (!DebugValues.TryParse(value, state.type, out _, out var error, state.allowVars))
                    {
                        ShowResult($"{state.label}: {error}", true);
                        return;
                    }
                    state.current = value;
                    state.onSubmit(value);
                });
            }

            row.label.text = label;
            SetDescription(row, description);
            // Khoá chỉ có nhãn (không nối tên kiểu: tốn chuỗi mỗi nhịp). Cùng nhãn mà đổi kiểu là ô khác (bàn phím,
            // placeholder, cách parse): dựng lại.
            if (!fresh && field.type != type) patchFailed = true;
            field.label = label;
            field.type = type;
            field.allowVars = allowVars;
            field.liveCheck = DebugValues.IsInlineValue(type);
            field.onChanged = onChanged;
            field.onSubmit = onSubmit;
            // Ô đang gõ: không đè chữ, không đổi giá trị đang chốt — lượt vá chỉ đổi callback.
            if (!fresh && Focused(row.input)) return;
            // Ô không focus luôn theo game, kể cả khi giá trị của game không đổi: gõ dở rồi chạm ra ngoài mà chốt hỏng thì
            // field.current vẫn là giá trị cũ, chữ đỏ không được sống qua các nhịp sau.
            field.current = current;
            var text = current ?? string.Empty;
            if (!fresh && row.input.value != text)
            {
                // Class --placeholder chỉ được tính lúc gán placeholder (xem trên): rỗng ↔ có chữ mà vá giá trị thì class
                // sai — dựng lại ô để gán giá trị trước placeholder.
                if (text.Length == 0 || row.input.value.Length == 0) patchFailed = true;
                else row.input.SetValueWithoutNotify(text);
            }
            ShowFieldError(row,
                !field.liveCheck || DebugValues.TryParse(current, type, out _, out var parseError, allowVars) ? null : parseError);
        }

        /// Ô sai: chữ đỏ, và ở ô rộng (trang tác vụ, chuỗi) thêm một dòng nói sai gì ngay dưới ô — lỗi cạnh chỗ nhập, không
        /// chỉ ở dòng kết quả đáy màn hình. Ô cùng dòng với nhãn không còn chỗ: chỉ đỏ chữ.
        private static void ShowFieldError(DebugHubRow row, string error)
        {
            var invalid = error != null;
            row.input.EnableInClassList("row__input--invalid", invalid);
            if (row.ClassListContains("row--inline")) return;
            if (row.error == null)
            {
                if (!invalid) return;
                row.error = Ui.NewLabel("row__error");
                row.Add(row.error);
            }
            row.error.text = invalid ? LogText.Escape(error) : string.Empty;
            row.error.Show(invalid);
        }

        private static bool Focused(VisualElement element) =>
            element.focusController?.focusedElement is VisualElement focused &&
            (focused == element || element.Contains(focused));

        /// Giá trị đủ ngắn để nằm cùng dòng với nhãn mà không bị cắt. Nhãn và giá trị không đủ chỗ thì UI Toolkit cắt
        /// phía giá trị (nhãn giữ bề rộng chữ), nên luật theo độ dài chứ không để layout tự co.
        private static bool Fits(string value) =>
            value != null && value.Length <= INLINE_DETAIL && value.IndexOf('\n') < 0;

        private static bool IsShortInput(Type type)
        {
            var shape = Nullable.GetUnderlyingType(type) ?? type;
            return shape == typeof(char) || KeyboardFor(shape) != TouchScreenKeyboardType.Default;
        }

        private static TouchScreenKeyboardType KeyboardFor(Type type)
        {
            if (type == typeof(int) || type == typeof(uint) || type == typeof(long) || type == typeof(ulong) ||
                type == typeof(short) || type == typeof(ushort) || type == typeof(byte) || type == typeof(sbyte))
                return TouchScreenKeyboardType.NumberPad;
            if (type == typeof(float) || type == typeof(double) || type == typeof(decimal))
                return TouchScreenKeyboardType.DecimalPad;
            return TouchScreenKeyboardType.Default;
        }

        private DebugHubRow Spawn(string kind)
        {
            var row = new DebugHubRow(kind);
            scroll.Add(row);
            spawnedRows.Add(row);
            return row;
        }

        /// Row bấm được: nút chính chiếm hết bề ngang (cột chữ, chữ phụ ngắn, chevron); cột `…` gắn sau nếu cần. Nút gọi
        /// qua row.onClick để lượt vá chỉ cần gán hành động mới.
        private DebugHubRow Clickable(string kind, string cssKind, string key, string text, string description, Action onClick,
            out bool fresh)
        {
            var row = Acquire(kind, cssKind, key, out fresh);
            if (fresh)
            {
                row.button = Ui.NewButton("Main", "row__main", () => row.onClick?.Invoke());
                Column(row.button, row);
                row.Add(row.button);
            }
            row.label.text = text;
            SetDescription(row, description);
            row.onClick = onClick;
            return row;
        }

        /// Cột chữ: nhãn (chữ gán sau, ở phần "điền"), chữ phụ dài nằm dưới.
        private static void Column(VisualElement parent, DebugHubRow row)
        {
            row.column = new VisualElement();
            row.column.AddToClassList("row__text");
            row.label = Ui.NewLabel("row__label");
            row.column.Add(row.label);
            parent.Add(row.column);
        }

        /// Mô tả ngay dưới nhãn, cùng cột chữ. Tạo lười và ẩn khi rỗng: node đổi mô tả giữa hai nhịp vẫn vá được.
        private static void SetDescription(DebugHubRow row, string description)
        {
            var has = !string.IsNullOrEmpty(description);
            if (row.desc == null)
            {
                if (!has) return;
                row.desc = Ui.NewLabel("row__desc");
                row.column.Insert(row.column.IndexOf(row.label) + 1, row.desc);
            }
            row.desc.text = description ?? string.Empty;
            row.desc.Show(has);
        }

        /// Row liền nhau thành một khối nền chung (bo góc ở đầu/cuối khối, vạch ngăn giữa): chỉ là class, cây element vẫn
        /// phẳng — lượt vá (Acquire theo thứ tự) và RowCount không đổi. Tiêu đề mục, chữ, nút chính tách khối.
        private void Regroup()
        {
            for (var i = 0; i < spawnedRows.Count; i++)
            {
                var row = spawnedRows[i];
                var grouped = Groupable(row);
                row.EnableInClassList("row--grouped", grouped);
                row.EnableInClassList("row--group-start", grouped && (i == 0 || !Groupable(spawnedRows[i - 1])));
                row.EnableInClassList("row--group-end",
                    grouped && (i == spawnedRows.Count - 1 || !Groupable(spawnedRows[i + 1])));
            }
        }

        private static bool Groupable(DebugHubRow row) =>
            row.kind != "text" && row.kind != "section" && row.kind != "primary";

        /// Chữ phụ: dưới nhãn (giá trị, tên object), hoặc cùng dòng bên phải khi ngắn (số command trong thư mục).
        private static void Detail(DebugHubRow row, string text, bool compact)
        {
            row.detailCompact = compact;
            row.detail = Ui.NewLabel("row__detail", text);
            if (!compact)
            {
                row.column.Add(row.detail);
                row.AddToClassList("row--value");
                return;
            }
            row.detail.AddToClassList("row__detail--compact");
            var parent = row.column.parent;
            parent.Insert(parent.IndexOf(row.column) + 1, row.detail);
        }

        /// Cột `…` / nút icon ở mép phải: vùng bấm riêng. Row nhập liệu đặt nó cạnh ô nhập. Nút gọi qua row.onMore để lượt
        /// vá chỉ cần gán hành động mới.
        private Button More(DebugHubRow row, Action action, string text)
        {
            row.moreSeen = true;
            if (row.more == null)
            {
                // Row cũ chưa có `…` mà lượt này gắn: cấu trúc đổi.
                if (!row.fresh) patchFailed = true;
                row.more = Ui.NewButton("More", "row__more", () => row.onMore?.Invoke());
                (row.input != null ? row.input.parent : row).Add(row.more);
            }
            row.onMore = action;
            row.more.text = text;
            return row.more;
        }

        #endregion
    }
}
