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

        private readonly List<DebugHubRow> spawnedRows = new();

        /// Đang gỡ row cũ: ô nhập đang focus bị gỡ khỏi cây thì bắn FocusOut — lúc đó không được chốt giá trị.
        private bool clearing;

        /// ponytail: không pool — dựng lại toàn bộ tạo element mới; nhịp Live thì vá tại chỗ (spec ⑦), dựng lại chỉ khi
        /// cấu trúc đổi.
        private void Clear()
        {
            Build();
            FooterShown = false;
            HideTooltip();
            // Bước −/+ đang chờ ghi Gần đây thì ghi luôn: đổi trang / đóng panel không làm mất. Row lên cò rời panel cùng trang cũ.
            FlushStepRecord();
            rowArming?.Forget();
            armedLabel = null;
            holding = null;
            clearing = true;
            try { scroll.Clear(); }
            finally { clearing = false; }
            spawnedRows.Clear();
            ClearSectionMarks();
            ForgetPinRows();
            lastRow = null;
        }

        #region Elements

        /// Bound the number of expensive UI rows while keeping every result reachable.
        internal void AddPaged<T>(IReadOnlyList<T> items, Action<T> render, int pageSize = 40)
        {
            var state = nav.Top;
            state.Offset = items.Count == 0 ? 0 : Mathf.Min(state.Offset, (items.Count - 1) / pageSize * pageSize);
            var end = Mathf.Min(state.Offset + pageSize, items.Count);
            if (items.Count > pageSize) AddText($"{state.Offset + 1}–{end} / {items.Count}");
            for (var i = state.Offset; i < end; i++) render(items[i]);
            if (state.Offset > 0) AddButton("‹ Trang trước", () => ChangePage(-pageSize));
            if (end < items.Count) AddButton("Trang tiếp ›", () => ChangePage(pageSize));
        }

        /// Dựng lại trang trên cùng từ đầu: trang 1 của danh sách dài, cuộn về đầu. Đổi bộ lọc của chính trang (chip Giá trị / Method):
        /// danh sách khác hẳn, giữ trang và chỗ cuộn cũ là đứng giữa một danh sách lạ.
        internal void RebuildFromTop()
        {
            if (nav.Depth == 0 || !IsOpen) return;
            nav.Top.Offset = 0;
            Rebuild();
            RestoreScroll(0f);
        }

        private void ChangePage(int delta)
        {
            nav.Top.Offset = Mathf.Max(0, nav.Top.Offset + delta);
            Rebuild();
            RestoreScroll(0f);
        }

        /// Row trung tính, không ngụ ý sẽ đi đâu hay chạy gì.
        internal void AddButton(string label, Action onClick, string description = null) =>
            Clickable("button", null, label, label, description, onClick, out _);

        /// Row có chevron: bấm là mở page khác. <paramref name="detail"/> nằm dưới nhãn để tên và giá trị không tranh
        /// chiều rộng trên màn hình hẹp; ngắn (số command) thì cùng dòng bên phải.
        internal void AddNavigation(string label, DebugPage page, string description = null, string detail = null) =>
            Navigation("nav", label, label, page, description, detail);

        /// Khoá là nhãn gốc, chữ hiện có thể chứa giá trị (row chọn): giá trị đổi mà vẫn vá được.
        private void Navigation(string kind, string key, string text, DebugPage page, string description, string detail)
        {
            var row = Acquire(kind, "nav", key, out var fresh);
            if (fresh) BuildClickable(row);
            FillNavigation(row, fresh, text, page, description, detail);
        }

        /// Phần "điền" của row chevron. Hàm bấm tạo một lần mỗi row, mở trang của lượt mới nhất (plan 7.5: lượt vá không cấp phát).
        private void FillNavigation(DebugHubRow row, bool fresh, string text, DebugPage page, string description, string detail)
        {
            SetLabel(row, text, description);
            row.navPage = page;
            row.onClick = row.navClick ??= NavigationHandler(row);
            // Không có mô tả thì nhãn vốn là một dòng: để nó wrap là tên dài vỡ giữa từ (`AllIn1SpriteShaderAss` /
            // `embly`) và row cao gấp ba. Cắt bằng `…` đọc được hơn hẳn.
            row.label.EnableInClassList("row__label--single", string.IsNullOrEmpty(description));
            var hasDetail = !string.IsNullOrEmpty(detail);
            if (fresh)
            {
                if (hasDetail) Detail(row, detail, detail.Length <= 4);
                row.button.Add(Ui.NewLabel("row__chevron", "›"));
                return;
            }
            // Có/không chữ phụ, hay chữ phụ đổi chỗ (ngắn cùng dòng ↔ dài dưới nhãn): cấu trúc đổi, dựng lại.
            if ((row.detail != null) != hasDetail || (hasDetail && row.detailCompact != detail.Length <= 4)) FailPatch();
            else if (hasDetail) row.detail.text = detail;
        }

        private Action NavigationHandler(DebugHubRow row) => () => Push(row.navPage);

        /// Nút icon ở mép phải của row vừa dựng (sao yêu thích). Là một vùng bấm riêng nên không vô tình mở/chạy row.
        internal void AttachTrailingAction(DebugHubIcon.Symbol symbol, Color color, Action action)
        {
            var row = lastRow;
            if (row == null) return;
            var more = More(row, action, string.Empty);
            var icon = IconOf(more);
            if (icon == null)
            {
                more.Add(new DebugHubIcon(symbol) { color = color });
                return;
            }
            icon.symbol = symbol;
            icon.color = color;
        }

        /// Row tối, tên màu accent: bấm là chạy ngay. Không tô nền accent — một page toàn row nền accent thì thành tường
        /// màu, và description trên nền đó đọc không nổi.
        ///
        /// <paramref name="narrow"/>: row hẹp (NodeRenderer.IsNarrow), ghép hai cột ở Gọn. <paramref name="confirm"/> (node
        /// `.Confirms()`): bấm lần đầu chỉ lên cò row, lần hai mới chạy (xem ArmOrRun).
        internal void AddAction(string label, Action onClick, string description = null, bool narrow = false,
            bool confirm = false)
        {
            nextNarrow = narrow;
            var row = Clickable("action", null, label, label, description, null, out _);
            ArmOnClick(row, confirm, onClick);
            row.label.AddToClassList("row__label--accent");
        }

        /// Bấm row = ArmOrRun với hành động của lượt này. Hàm bấm tạo một lần mỗi row (đọc cò / hành động từ field của row): lượt vá
        /// không cấp phát closure mới.
        private void ArmOnClick(DebugHubRow row, bool confirm, Action onClick)
        {
            row.armConfirm = confirm;
            row.armAction = onClick;
            row.onClick = row.armClick ??= ArmHandler(row);
        }

        private Action ArmHandler(DebugHubRow row) => () => ArmOrRun(row, row.armConfirm, row.armAction);

        /// Row nền accent: hành động chính của page (nút Run). Mỗi page chỉ nên có một cái.
        internal void AddPrimary(string label, Action onClick) =>
            Clickable("primary", "primary", label, label, null, onClick, out _);

        /// Footer ghim đáy window (ngoài vùng cuộn, không phải một row): nút chính ở giữa, hai nút phụ hai bên
        /// (action null = mờ). Rebuild tắt nó trước khi dựng trang kế, nên trang nào cần thì tự gọi lại.
        internal void ShowBar(string previous, Action onPrevious, string primary, Action onPrimary, string next, Action onNext)
        {
            footerSet = true;
            FooterShown = true;
            footer.Set(previous, onPrevious, primary, onPrimary, next, onNext);
        }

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

        /// <paramref name="narrow"/>: row hẹp (NodeRenderer.IsNarrow), ghép hai cột ở Gọn (xem PairNarrowRows).
        internal void AddToggle(string label, bool value, Action<bool> onChanged, string description = null,
            bool narrow = false)
        {
            nextNarrow = narrow;
            var row = Acquire("toggle", "toggle", label, out var fresh);
            if (fresh) BuildToggle(row);
            SetLabel(row, label, description);
            row.onToggle = onChanged;
            // Không bắn sự kiện: giá trị đến từ game, không phải người dùng gạt.
            if (row.toggle.value != value) row.toggle.SetValueWithoutNotify(value);
        }

        /// Phần dựng một lần của row công tắc (hàm riêng: xem BuildClickable).
        private void BuildToggle(DebugHubRow row)
        {
            Column(row, row);
            WatchLabel(row);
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

        /// Dòng lỗi của **một mục**, không phải của cả trang: có nền row như mọi dòng khác, chỉ khác màu chữ. Nhãn và lời
        /// lỗi là dữ liệu: qua Escape.
        /// Lời lỗi dài (getter ném kèm cả giá trị, như ConfigValue của Firebase) bị cắt `…` trong row: bấm mở trang xem đủ
        /// (<see cref="ValueDetailPage"/>, có Copy).
        internal void AddError(string label, string message)
        {
            var row = Clickable("error", null, label, $"<color={Palette.BAD}>{LogText.Escape(label)}</color>",
                LogText.Escape(message), null, out _);
            row.copyLabel = label;
            row.copyValue = message;
            row.onClick = row.copyClick ??= DetailHandler(row, true);
        }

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
            row.noHover = true;
            row.label.text = content;
            // Bảng (NodeRenderer.RenderText) đặt NoWrap sau khi lấy Label: trả về mặc định trước, row vá lại không giữ kiểu cũ.
            row.label.style.whiteSpace = StyleKeyword.Null;
            row.Show(!string.IsNullOrEmpty(content));
            return row.label;
        }

        /// Row chỉ đọc: nhãn trên, giá trị dưới, bấm là copy. Giá trị là dữ liệu của game: qua LogText.Escape.
        internal void AddCopyRow(string label, string value, string description = null)
        {
            var row = Acquire("copy", null, label, out var fresh);
            if (fresh) BuildClickable(row);
            SetLabel(row, label, description);
            // Hàm bấm tạo một lần mỗi row, đọc nhãn / giá trị của lượt mới nhất; chữ giá trị escape lại chỉ khi giá trị đổi (plan 7.5).
            row.copyLabel = label;
            row.onClick = row.copyClick ??= CopyHandler(row);
            if (fresh) Detail(row, LogText.Escape(value), false);
            else if (!string.Equals(row.copyValue, value)) row.detail.text = LogText.Escape(value);
            row.copyValue = value;
        }

        private Action CopyHandler(DebugHubRow row) => () =>
        {
            GUIUtility.systemCopyBuffer = row.copyValue;
            ShowResult($"đã copy {row.copyLabel}", false);
        };

        /// Row giá trị chỉ đọc (member ở trang duyệt / Objects): như <see cref="AddCopyRow"/> — nhãn trên, giá trị dưới một dòng cắt
        /// `…` — nhưng bấm là mở trang xem đủ giá trị (<see cref="ValueDetailPage"/>, Copy ở footer), vì giá trị dài (JSON của remote
        /// config, đường dẫn) không đọc được trong một dòng. Dòng mẫu cú pháp (Trợ giúp) vẫn dùng AddCopyRow: bấm là copy.
        internal void AddValueRow(string label, string value, string description = null)
        {
            var row = Acquire("value", null, label, out var fresh);
            if (fresh) BuildClickable(row);
            SetLabel(row, label, description);
            row.copyLabel = label;
            row.onClick = row.copyClick ??= DetailHandler(row, false);
            if (fresh) Detail(row, LogText.Escape(value), false);
            else if (!string.Equals(row.copyValue, value)) row.detail.text = LogText.Escape(value);
            row.copyValue = value;
        }

        // Đọc nhãn / giá trị của lượt dựng mới nhất lúc bấm (hàm tạo một lần mỗi row, như CopyHandler).
        private Action DetailHandler(DebugHubRow row, bool error) => () =>
            Push(ValueDetailPage.For(row.copyLabel, row.copyValue, error));

        /// Ô màu cho row Color vừa dựng (bậc 0): cạnh ô nhập nếu sửa được, trước cột chữ nếu chỉ đọc. Không phải widget:
        /// sửa màu vẫn đi đúng luồng chạy của node (Confirm, dòng kết quả) qua ô nhập. Project Register<Color> thì không
        /// tới đây.
        internal void AttachSwatch(Color color)
        {
            var row = lastRow;
            if (row == null) return;
            row.Touch(RowPart.Swatch);
            if (row.swatch == null)
            {
                // Row cũ chưa có ô màu mà lượt này gắn: cấu trúc đổi.
                if (!row.fresh) FailPatch();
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
            if (lastRow == null || withoutRowActions) return;
            var row = lastRow;
            row.actionsNode = node;
            row.actionsCurrent = current;
            row.actionsRun = run;
            AttachIcon(DebugHubIcon.Symbol.More, row.openActions ??= ActionsHandler(row));
            HideMoreUntilHover(row);
        }

        /// Hàm của `…` tạo một lần mỗi row, đọc node / giá trị / hàm chạy của lượt mới nhất từ field của row.
        private Action ActionsHandler(DebugHubRow row) =>
            () => Push(ActionsPage.For(row.actionsNode, row.actionsCurrent, row.actionsRun));

        /// Gọn, có chuột thật: `…` của row chỉ hiện khi rê chuột lên row (cột vẫn chừa chỗ). Không rê được (giả lập đổi chuột thành
        /// chạm) thì `…` luôn hiện. Dòng chọn bằng phím cũng hiện (DebugHubRow.KeyFocused).
        private void HideMoreUntilHover(DebugHubRow row)
        {
            if (density != DebugHubDensity.Compact || !HubDensity.HoverAvailable) return;
            row.MoreOnHover = true;
            row.RefreshMore();
        }

        /// Icon con của nút `…` (null khi chưa có). Duyệt con trực tiếp thay cho Q: Q dựng truy vấn mỗi lần gọi — mỗi row mỗi nhịp Live.
        private static DebugHubIcon IconOf(VisualElement more)
        {
            for (var i = 0; i < more.childCount; i++)
                if (more[i] is DebugHubIcon icon) return icon;
            return null;
        }

        /// Nút icon cùng màu với chữ của cột `…`. Hình vẽ chứ không phải ký tự: dấu "…" nằm ở chân dòng chữ nên lệch xuống
        /// so với nhãn, và font của game có thể không có ✓.
        private void AttachIcon(DebugHubIcon.Symbol symbol, Action action, string className = null)
        {
            var more = More(lastRow, action, string.Empty);
            if (IconOf(more) != null) return;
            var icon = new DebugHubIcon(symbol);
            if (className != null) icon.AddToClassList(className);
            more.Add(icon);
        }

        /// Chọn một giá trị trong danh sách: row hiện giá trị hiện tại, bấm vào thì mở page liệt kê lựa chọn, chọn xong
        /// tự back. Lựa chọn là dữ liệu (Node.Choice lấy từ API) nên hiện qua Escape; so và trả về vẫn là chuỗi gốc.
        internal void AddChoice(string label, IReadOnlyList<string> options, string current, Action<string> onChanged,
            string description = null)
        {
            var row = Acquire("choice", "nav", label, out var fresh);
            if (fresh) BuildClickable(row);
            // Lượt vá không cấp phát (plan 7.5): trang chọn tạo một lần mỗi row, đọc lựa chọn / giá trị / hàm đổi của lượt mới nhất lúc
            // dựng; chữ "nhãn: giá trị" ghép lại chỉ khi giá trị đổi.
            row.choiceOptions = options;
            row.choiceCurrent = current;
            row.choiceChanged = onChanged;
            if (row.choiceText == null || !string.Equals(row.choiceTextLabel, label) || !string.Equals(row.choiceTextCurrent, current))
            {
                row.choiceTextLabel = label;
                row.choiceTextCurrent = current;
                // = `{label}:  <b>{Escape(current)}</b>`, một chuỗi thay vì chuỗi Escape rồi chuỗi ghép.
                row.choiceText = string.Concat(label, ":  <b>" + LogText.NOPARSE, LogText.EscapeInner(current), LogText.NOPARSE_END + "</b>");
            }
            FillNavigation(row, fresh, row.choiceText, row.choicePage ??= ChoicePage(row, label), description, null);
        }

        /// Trang chọn của row chọn: lựa chọn đọc từ row lúc dựng (row còn được vá thì là lượt mới nhất).
        private DebugPage ChoicePage(DebugHubRow row, string label) => new(label, page =>
        {
            var options = row.choiceOptions;
            var current = row.choiceCurrent;
            var onChanged = row.choiceChanged;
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
                    var depth = nav.Depth;
                    onChanged?.Invoke(picked);
                    if (nav.Depth == depth) page.Pop();
                });
            }
            if (!any) page.AddText("Chưa có lựa chọn nào.");
        });

        /// Field cho một giá trị kiểu <paramref name="type"/>: enum ra page chọn, bool ra switch, còn lại là ô nhập. Mọi
        /// giá trị được validate bằng DebugValues.ParseArgument nên không có kiểu nào lọt qua mà không kiểm.
        ///
        /// <paramref name="onChanged"/> bắn theo từng lần sửa (page nhập liệu dùng để giữ giá trị),
        /// <paramref name="onSubmit"/> chỉ bắn khi người dùng chốt giá trị — row chạy ngay tại chỗ dùng cái này, không thì
        /// gõ "0.5" sẽ áp lần lượt "0" rồi "0.5". Switch và page chọn thì chốt luôn lúc đổi nên bắn cả hai.
        internal void AddField(string label, Type type, string current, Action<string> onChanged,
            Action<string> onSubmit = null, string description = null, bool allowVars = false, bool narrow = false)
        {
            if (type == typeof(bool))
            {
                bool.TryParse(current, out var on);
                AddToggle(label, on, null, description, narrow);
                // Hàm gạt tạo một lần mỗi row, đọc hai callback của lượt mới nhất từ FieldState (lượt vá không cấp phát closure).
                var toggleRow = lastRow;
                var state = toggleRow.field ??= new DebugHubRow.FieldState();
                state.onChanged = onChanged;
                state.onSubmit = onSubmit;
                toggleRow.onToggle = toggleRow.fieldToggle ??= FieldToggle(toggleRow);
                return;
            }

            if (type.IsEnum && !Attribute.IsDefined(type, typeof(FlagsAttribute)))
            {
                AddChoice(label, Enum.GetNames(type), current, Both(onChanged, onSubmit), description);
                return;
            }

            var row = Acquire("input", "input", label, out var fresh);
            var field = row.field ??= new DebugHubRow.FieldState();
            if (fresh) BuildInput(row, type, current);

            SetLabel(row, label, description);
            // Khoá chỉ có nhãn (không nối tên kiểu: tốn chuỗi mỗi nhịp). Cùng nhãn mà đổi kiểu là ô khác (bàn phím,
            // placeholder, cách parse): dựng lại.
            if (!fresh && field.type != type) FailPatch();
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
                if (text.Length == 0 || row.input.value.Length == 0) FailPatch();
                else row.input.SetValueWithoutNotify(text);
            }
            // Kiểm chữ chỉ khi chữ / kiểu đổi (TryParse cấp phát: giá trị đóng hộp, Color / Vector tách chuỗi); chữ là biến (`$tên`) thì
            // kiểm mỗi lượt — biến được gán / gỡ mà chữ không đổi.
            if (field.liveCheck && (field.checkedType != type || field.checkedVars != allowVars ||
                                    !string.Equals(field.checkedText, current) || (current != null && current.StartsWith("$"))))
            {
                field.checkedText = current;
                field.checkedType = type;
                field.checkedVars = allowVars;
                field.checkedValid = DebugValues.TryParse(current, type, out _, out _, allowVars);
            }
            row.input.EnableInClassList("row__input--invalid", field.liveCheck && !field.checkedValid);
        }

        /// Phần dựng một lần của ô nhập (hàm riêng: xem BuildClickable).
        private void BuildInput(DebugHubRow row, Type type, string current)
        {
            row.label = Ui.NewLabel("row__label");
            row.Add(row.label);
            WatchLabel(row);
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
                    input.EnableInClassList("row__input--invalid",
                        !DebugValues.TryParse(e.newValue, state.type, out _, out _, state.allowVars));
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

        /// Hai callback của ô (đổi, chốt) cho trang chọn của enum: một lần chọn là cả hai.
        private static Action<string> Both(Action<string> onChanged, Action<string> onSubmit) => value =>
        {
            onChanged?.Invoke(value);
            onSubmit?.Invoke(value);
        };

        /// Công tắc của ô bool: gạt = đổi + chốt "true" / "false", đọc callback của lượt mới nhất từ FieldState.
        private static Action<bool> FieldToggle(DebugHubRow row) => value =>
        {
            var text = value ? "true" : "false";
            row.field.onChanged?.Invoke(text);
            row.field.onSubmit?.Invoke(text);
        };

        private static bool Focused(VisualElement element) =>
            element.focusController?.focusedElement is VisualElement focused &&
            (focused == element || element.Contains(focused));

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
            if (fresh) BuildClickable(row);
            SetLabel(row, text, description);
            row.onClick = onClick;
            return row;
        }

        /// Phần dựng một lần của row bấm được. Hàm riêng (không nằm trong nhánh `fresh` của Clickable): lambda bắt `row` làm C# cấp
        /// phát vùng bắt ngay đầu hàm chứa biến — cả ở lượt vá không dựng gì (plan 7.5).
        private void BuildClickable(DebugHubRow row)
        {
            row.button = Ui.NewButton("Main", "row__main", () => row.onClick?.Invoke());
            Column(row.button, row);
            WatchLabel(row);
            row.Add(row.button);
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
            row.Touch(RowPart.More);
            if (row.more == null)
            {
                // Row cũ chưa có `…` mà lượt này gắn: cấu trúc đổi.
                if (!row.fresh) FailPatch();
                row.more = Ui.NewButton("More", "row__more", () => row.onMore?.Invoke());
                // Row inline: `…` ở mép phải ngoài hàng điều khiển (hàng xuống dòng thì `…` vẫn ở mép phải). Row ô nhập: cạnh ô.
                (row.Inline == null && row.input != null ? row.input.parent : row).Add(row.more);
            }
            row.onMore = action;
            row.more.text = text;
            return row.more;
        }

        #endregion
    }
}
