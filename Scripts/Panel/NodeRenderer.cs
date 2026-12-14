using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hlight.Debug.Hub
{
    /// Nơi **duy nhất** biết node nào ra row nào. Trang command, trang folder do game đăng ký,
    /// trang member của inspect và trang Watch đều đi qua đây — nếu không, cây quyết định
    /// khó nhất của package sẽ tồn tại hai bản.
    ///
    /// Xét từ trên xuống theo đúng thứ tự bảng "Row suy từ node" trong README.
    internal static class NodeRenderer
    {
        /// <paramref name="label"/> ghi đè chữ hiện trên row (mặc định <see cref="DebugNode.Label"/> —
        /// chỉ segment cuối). CommandsPage.SearchAll dùng để hiện full path thay vì tên lá, không thì
        /// kết quả search mất hết ngữ cảnh (nhiều node trùng tên lá ở path khác nhau).
        public static void Render(DebugHubPanel panel, DebugNode node, Action<DebugNode, string[]> run,
            string label = null)
        {
            label ??= node.Label;
            switch (node)
            {
                case TextNode text: RenderText(panel, text); return;
                case FolderNode folder: RenderFolder(panel, folder, run, label); return;
                case ActionNode action: RenderAction(panel, action, run, label); break;
                case ValueNode value: RenderValue(panel, value, run, label); break;
                case WidgetNode widget: panel.AddWidget(label, widget.Description, widget.Key, widget.Widget); break;
            }
            // Tooltip / menu giữ dòng đọc **mô tả** của node, kể cả khi dòng phụ là trạng thái `.Shows()`.
            panel.DescribeLastRow(node.Description);
        }

        /// Row "hẹp": một nhãn ngắn + một chạm, không có ô nhập hay giá trị để đọc — lệnh không tham số (row chạy ngay)
        /// và bool ghi được (switch). Trang lệnh ở mật độ Gọn xếp hai row hẹp liền nhau một hàng (panel ghép, xem
        /// DebugHubPanel.PairNarrowRows); mọi row khác giữ cả chiều ngang. Render chỉ báo cờ ở đúng nhánh dựng ra hai
        /// loại row này, nên node có getter ném (dòng lỗi) không bao giờ thành hẹp.
        internal static bool IsNarrow(DebugNode node) => node switch
        {
            ActionNode action => action.Parameters.Length == 0 && !action.Awaitable,
            ValueNode value => value.Declared == typeof(bool) && value.Set != null && value.Options == null,
            _ => false,
        };

        private static void RenderValue(DebugHubPanel panel, ValueNode node, Action<DebugNode, string[]> run,
            string label)
        {
            // Dòng phụ: trạng thái `.Shows()` nếu có, không thì mô tả.
            var secondary = NodeExtras.SecondaryOf(node);
            object current;
            try
            {
                current = node.Get();
            }
            catch (Exception exception)
            {
                // Getter của Unity ném khá thường (component đã chết, property obsolete).
                // Một row lỗi tốt hơn là cả trang không dựng được.
                panel.AddError(label, exception.Unwrap().Message);
                return;
            }

            if (node.Options != null && node.Set != null)
            {
                IReadOnlyList<string> options;
                // null = class con chưa tải xong danh sách (README bảo cache từ API): trang chọn trống, không phải lỗi.
                try { options = node.Options() ?? Array.Empty<string>(); }
                catch (Exception exception)
                {
                    panel.AddError(label, exception.Unwrap().Message);
                    return;
                }
                // Lựa chọn là dữ liệu, không phải biến (xem DebugValues.Literal).
                var selected = current as string ?? string.Empty;
                var runners = NodeRunners.Of(node, run);
                // Vài lựa chọn thì hiện cả ra trong row; nhiều thì trang chọn như trước.
                if (DebugHubPanel.CanSegment(options))
                    panel.AddSegments(label, options, selected, runners.Assign, runners.Read, secondary);
                else panel.AddChoice(label, options, selected, runners.Assign, secondary);
                return;
            }

            // Bậc 2: project đăng ký widget cho đúng kiểu này. Sau Node.Choice (khai báo rõ thắng), trước mọi row mặc định.
            if (node.Declared != null && WidgetRegistry.TryGet(node.Declared, out var widget))
            {
                panel.AddWidget(label, node.Description, node.Key, RegisteredWidget(widget, node));
                panel.AttachActions(node, current, run);
                return;
            }

            // string/int? đang null mà có setter vẫn là ô nhập: null là một giá trị hợp lệ của chúng.
            var nullIsAValue = node.Set != null &&
                               (node.Declared == typeof(string) || Nullable.GetUnderlyingType(node.Declared) != null);
            if (IsNull(current) && !nullIsAValue)
            {
                // Vẫn dựng row có nút … : một field object đang null chính là chỗ hay cần `Gán`
                // nhất, và địa chỉ của nó watch được như thường.
                panel.AddValueRow(label, "null", secondary);
                panel.AttachActions(node, null, run);
                return;
            }

            if (DebugValues.IsInlineValue(node.Declared))
            {
                var runners = NodeRunners.Of(node, run);
                var assign = runners.Assign;
                if (node.Set == null)
                {
                    var text = runners.Text(current);
                    panel.AddValueRow(label, text, secondary);
                }
                else if (IsSegmentEnum(node.Declared, out var names))
                {
                    // enum không Flags ít giá trị: nút chọn ngay trong row (nhiều giá trị: trang chọn qua AddField).
                    var shown = runners.Text(current);
                    panel.AddSegments(label, names, shown, assign, runners.Read, secondary);
                }
                else if (NumberStep.CanStep(node))
                {
                    panel.AddStepper(label, node, runners.Text(current), assign, secondary);
                    panel.AttachValuePresets(node, assign);
                }
                else
                {
                    panel.AddField(label, node.Declared, runners.Text(current), null, assign, secondary,
                        narrow: IsNarrow(node));
                    panel.AttachValuePresets(node, assign);
                }
                if (current is Color color) panel.AttachSwatch(color);
                panel.AttachActions(node, current, run);
                return;
            }

            // Có parser (GameObject/Component/List) nhưng vẫn phải mở ra xem được.
            panel.AddNavigation(label, MembersPage(node), secondary, Summary(current));
            panel.AttachActions(node, current, run);
        }

        /// enum không Flags đủ ít giá trị để thành nút chọn trong row.
        ///
        /// Kết quả nhớ theo kiểu (kiểu enum không đổi): Enum.GetNames dựng mảng mới mỗi lần gọi — mỗi row enum mỗi nhịp Live (plan 7.5).
        /// Mảng tên dùng chung: người nhận không được sửa (AddSegments chỉ đọc).
        private static bool IsSegmentEnum(Type declared, out string[] names)
        {
            names = null;
            if (!declared.IsEnum) return false;
            if (!SegmentEnums.TryGetValue(declared, out names))
            {
                if (!Attribute.IsDefined(declared, typeof(FlagsAttribute)))
                {
                    var all = Enum.GetNames(declared);
                    if (DebugHubPanel.CanSegment(all)) names = all;
                }
                SegmentEnums[declared] = names;
            }
            return names != null;
        }

        /// Tên nút chọn của từng kiểu enum; null = kiểu đó không thành nút chọn (Flags, nhiều / dài quá).
        private static readonly Dictionary<Type, string[]> SegmentEnums = new();

        private static Func<DebugWidget> RegisteredWidget(Func<ValueNode, DebugWidget> widget, ValueNode node) => () => widget(node);

        private static void RenderAction(DebugHubPanel panel, ActionNode node, Action<DebugNode, string[]> run,
            string label)
        {
            var secondary = NodeExtras.SecondaryOf(node);
            // Awaitable 0 tham số vẫn mở ParamsPage: không thì switch `Chờ kết quả` không tới được.
            if (IsNarrow(node))
            {
                // `.Confirms()`: bấm hai lần ngay trên row, không qua trang xác nhận.
                panel.AddAction(label, NodeRunners.Of(node, run).RunEmpty, secondary, narrow: true, confirm: node.Confirm);
                return;
            }
            // 1–2 tham số đơn giản: ô nhập + ▶ ngay trong row. Còn lại (nhiều tham số, object Unity, awaitable) mở trang nhập.
            if (InlineArgs.Eligible(node))
            {
                panel.AddArgsAction(label, node, run, secondary);
                return;
            }
            panel.AddNavigation(label, ParamsPage.For(node, run), secondary);
        }

        private static void RenderFolder(DebugHubPanel panel, FolderNode node, Action<DebugNode, string[]> run,
            string label)
        {
            var secondary = NodeExtras.SecondaryOf(node);
            if (!node.Inline)
            {
                // Không gọi Children ở đây: đếm con của một folder động = gọi side effect của game
                // ở thời điểm không ai yêu cầu.
                panel.AddNavigation(label, FolderPage(node, run), secondary);
                return;
            }

            panel.AddText($"<b>{label}</b>");
            foreach (var child in node.Children()) Render(panel, child, run);
        }

        private static void RenderText(DebugHubPanel panel, TextNode node)
        {
            var label = panel.AddText(Palette.Wrap(node.Text, node.Style));
            if (node.Style == TextStyle.Table) label.style.whiteSpace = UnityEngine.UIElements.WhiteSpace.NoWrap;
        }

        internal static DebugPage FolderPage(FolderNode node, Action<DebugNode, string[]> run)
        {
            return new DebugPage(node.Label, panel =>
            {
                foreach (var child in node.Children()) Render(panel, child, run);
            }, search: (panel, query) =>
            {
                var matches = new List<DebugNode>();
                foreach (var child in node.Children())
                {
                    var label = child is TextNode text ? text.Text : child.Label;
                    if ((!string.IsNullOrEmpty(label) && label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
                        (!string.IsNullOrEmpty(child.Description) && child.Description.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                        matches.Add(child);
                }
                if (matches.Count == 0) panel.AddText("Không có mục nào khớp trong trang này.");
                else panel.AddPaged(matches, child => Render(panel, child, run));
            }, live: node.Live, grid: true);
        }

        private static DebugPage MembersPage(ValueNode node)
        {
            var view = new MemberView();
            return new DebugPage(node.Label, panel =>
            {
                if (!TryCursor(panel, node, out var cursor)) return;
                RenderMembers(panel, cursor, node.Address, view);
                if (node.Address != null) AddWatchToggle(panel, node.Address);
            },
            search: (panel, query) =>
            {
                if (TryCursor(panel, node, out var cursor)) FilterMembers(panel, cursor, node.Address, query);
            },
            subtitle: node.Address);
        }

        /// Loại member đang xem của một trang member (chip Giá trị / Method).
        internal enum MemberKind { Values, Methods }

        /// Chip đang chọn của một trang member: sống cùng trang (closure của DebugPage), lùi về vẫn đúng chip. Trang mới mở theo lần chọn
        /// gần nhất trong phiên (<see cref="HubState.MemberKind"/>), đọc lúc trang dựng lần đầu chứ không lúc tạo trang: đang đi tìm
        /// method thì type kế tiếp cũng mở ở Method.
        internal sealed class MemberView
        {
            private MemberKind? kind;

            internal MemberKind Kind
            {
                get => kind ??= HubState.Current.MemberKind;
                set => kind = HubState.Current.MemberKind = value;
            }
        }

        /// Thân của một trang member. Có cả giá trị (field, property) lẫn method thì hàng chip **Giá trị N · Method N** ở đầu trang
        /// chọn xem loại nào — method không còn nằm ở một dòng cuối danh sách phải cuộn hết mới thấy. Chỉ có một loại thì hiện thẳng
        /// loại đó. Dùng bởi MembersPage (drill từ một row) và BrowsePage.At (đứng tại một address). <paramref name="view"/> null = không
        /// chip: giá trị + row Method dẫn sang trang riêng như cũ.
        internal static void RenderMembers(DebugHubPanel panel, Cursor cursor, string address, MemberView view = null)
        {
            if (Reflect.IsCollection(cursor.Value))
            {
                RenderElements(panel, cursor, address);
                return;
            }

            var members = new List<DebugNode>(Reflect.Members(cursor, address));
            var enumerable = Reflect.IsEnumerable(cursor.Value);
            var values = enumerable ? 1 : 0;
            foreach (var member in members)
                if (member is not TextNode) values++;
            var methods = Reflect.MethodCount(cursor);

            // Field / property đang null: không có instance để đọc member instance, chỉ còn member static của kiểu khai báo — nói ra,
            // không thì trang mang tên field trông như object rỗng. Trang không có gì thì một dòng chỉ cách, không phải trang trắng.
            if (cursor.Value == null && !cursor.Static)
                panel.AddText(Palette.Wrap("Đang là null: chưa có object. Bên dưới chỉ là member static của kiểu này.", TextStyle.Note));
            if (values == 0 && methods == 0)
            {
                if (cursor.Value != null)
                    panel.AddText(Palette.Wrap("Không có field, property hay method nào để hiện.", TextStyle.Note));
                else if (cursor.Static)
                    panel.AddText(Palette.Wrap("Kiểu này không có member static. Xem member instance: mở một object ở Objects, gõ " +
                        "#TênType[0], hoặc đi từ field của một object khác.", TextStyle.Note));
                return;
            }

            if (view == null)
            {
                RenderValues(panel, cursor, address, members, enumerable);
                if (methods > 0) panel.AddNavigation("Method", MethodsPage(cursor, address), null, methods.ToString());
                return;
            }

            var kind = values == 0 ? MemberKind.Methods : methods == 0 ? MemberKind.Values : view.Kind;
            if (values > 0 && methods > 0)
            {
                panel.AddChipRow(new[] { $"Giá trị {values}", $"Method {methods}" }, (int)kind, index =>
                {
                    view.Kind = (MemberKind)index;
                    panel.RebuildFromTop();
                });
            }

            if (kind == MemberKind.Values) RenderValues(panel, cursor, address, members, enumerable);
            else panel.AddPaged(new List<DebugNode>(Reflect.Methods(cursor, address)),
                child => Render(panel, child, (n, args) => RunInspect(panel, n, args)));
        }

        private static void RenderValues(DebugHubPanel panel, Cursor cursor, string address, List<DebugNode> members, bool enumerable)
        {
            foreach (var child in members)
                Render(panel, child, (n, values) => RunInspect(panel, n, values));

            if (enumerable)
                panel.AddNavigation("Phần tử", new DebugPage("Phần tử", page => RenderElements(page, cursor, address),
                    search: (page, query) => Filter(page, Reflect.Elements(cursor, address), query, "Không có phần tử nào khớp.")));
        }

        private static void RenderElements(DebugHubPanel panel, Cursor cursor, string address)
        {
            panel.AddPaged(new List<DebugNode>(Reflect.Elements(cursor, address)),
                child => Render(panel, child, (n, values) => RunInspect(panel, n, values)));
        }

        /// Theo dõi hai chiều ở cuối trang member: đang theo dõi thì bấm là bỏ. Address không theo dõi được
        /// (gốc `$`, có gọi method) thì không có nút, thay vì một nút bấm ra lỗi. Khác "ghim" (ghim ra màn hình, Pins).
        internal static void AddWatchToggle(DebugHubPanel panel, string address)
        {
            if (!Watches.CanPin(address)) return;
            var watched = Watches.Contains(address);
            panel.AddButton(watched ? "Bỏ theo dõi" : "+ Theo dõi ở Objects", () =>
            {
                if (watched) Watches.Remove(address);
                else if (!Watches.TryAdd(address, out var error)) panel.ShowResult(error, true);
                panel.Refresh();
            });
        }

        /// Phần `search` của một trang member: lọc chính danh sách này, không phải tìm command toàn cục. Tìm cả giá trị lẫn method
        /// (không theo chip): gõ tên là để tìm, không phải để nhớ nó thuộc loại nào. Hai nhóm, mỗi nhóm khớp rõ nhất trước.
        internal static void FilterMembers(DebugHubPanel panel, Cursor cursor, string address, string query)
        {
            if (Reflect.IsCollection(cursor.Value))
            {
                Filter(panel, Reflect.Elements(cursor, address), query, "Không có phần tử nào khớp.");
                return;
            }

            var values = Ranked(Reflect.Members(cursor, address), query);
            var methods = Reflect.MethodCount(cursor) > 0 ? Ranked(Reflect.Methods(cursor, address), query) : new List<DebugNode>();
            if (values.Count == 0 && methods.Count == 0)
            {
                panel.AddText("Không có member nào khớp.");
                return;
            }

            var rows = new List<DebugNode>(values.Count + methods.Count + 2);
            if (values.Count > 0 && methods.Count > 0) rows.Add(Node.Text($"Giá trị ({values.Count})", TextStyle.Note));
            rows.AddRange(values);
            if (methods.Count > 0 && values.Count > 0) rows.Add(Node.Text($"Method ({methods.Count})", TextStyle.Note));
            rows.AddRange(methods);
            panel.AddPaged(rows, child => Render(panel, child, (n, args) => RunInspect(panel, n, args)));
        }

        /// Resolve lại theo address mỗi lần dựng (method gọi lên đúng object đang ở đó, không phải bản
        /// lúc mở trang); không có address (con của FolderNode) thì dùng cursor đã có. Không đi qua
        /// TryCursor: root static có Value null mà vẫn có method gọi được.
        private static DebugPage MethodsPage(Cursor fallback, string address)
        {
            Cursor Current() => address != null && Address.TryResolve(address, out var fresh, out _) ? fresh : fallback;

            return new DebugPage("Method", panel =>
            {
                panel.AddPaged(new List<DebugNode>(Reflect.Methods(Current(), address)),
                    child => Render(panel, child, (n, values) => RunInspect(panel, n, values)));
            },
            search: (panel, query) => Filter(panel, Reflect.Methods(Current(), address), query, "Không có method nào khớp."));
        }

        private static bool TryCursor(DebugHubPanel panel, ValueNode node, out Cursor cursor)
        {
            cursor = default;
            object current;
            try { current = node.Get(); }
            catch (Exception exception) { panel.AddText($"<color={Palette.BAD}>{LogText.Escape(exception.Message)}</color>"); return false; }
            if (IsNull(current)) { panel.AddText("null"); return false; }

            cursor = new Cursor(node.Declared, current, node.Set);
            return true;
        }

        private static void Filter(DebugHubPanel panel, IEnumerable<DebugNode> children, string query, string none)
        {
            var matches = Ranked(children, query);
            if (matches.Count == 0) panel.AddText(none);
            else panel.AddPaged(matches, child => Render(panel, child, (n, values) => RunInspect(panel, n, values)));
        }

        /// Node khớp chữ gõ, khớp rõ nhất trước (SearchRank); cùng điểm thì giữ thứ tự gốc. Dòng chữ (tiêu đề lớp cha) không phải
        /// member: không vào kết quả.
        private static List<DebugNode> Ranked(IEnumerable<DebugNode> children, string query)
        {
            var tokens = SearchRank.Tokens(query);
            var found = new List<(int Score, int Order, DebugNode Node)>();
            foreach (var child in children)
            {
                if (child is TextNode || child.Label == null) continue;
                // Nhãn khoá dictionary đã qua Escape: so trên chữ nhìn thấy.
                var score = SearchRank.Score(LogText.Unescape(child.Label), tokens);
                if (score != SearchRank.NONE) found.Add((score, found.Count, child));
            }
            found.Sort((a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score) : a.Order.CompareTo(b.Order));
            return found.ConvertAll(item => item.Node);
        }

        /// Chạy một node do reflection sinh: không vào Gần đây (không có path để chạy lại).
        /// Cùng luật với CommandsPage.Dispatch: sửa một field thành công mà không log gì thì im,
        /// không bật một dòng kết quả rỗng. Internal (không private): AdvancedPage dùng lại đúng chính sách
        /// này ở Watch/Types/Instances thay vì tự lặp lambda `DebugRegistry.Run(n, values, out _)`
        /// nuốt lỗi.
        internal static void RunInspect(DebugHubPanel panel, DebugNode node, string[] values)
        {
            if (node.Confirm && !panel.IsConfirmed)
            {
                var snapshot = (string[])values.Clone();
                panel.Push(new DebugPage(node.Label, page =>
                {
                    page.AddText($"Xác nhận: <b>{LogText.Escape($"{node.Label} {string.Join(" ", snapshot)}")}</b>");
                    page.AddPrimary("Chạy", () => { page.Pop(); RunInspectNow(page, node, snapshot); });
                    page.AddButton("Huỷ", page.Pop);
                }, searchable: false));
                return;
            }
            RunInspectNow(panel, node, values);
        }

        private static void RunInspectNow(DebugHubPanel panel, DebugNode node, string[] values)
        {
            // Vạch trong dòng thời gian log như lệnh đã đăng ký (DebugRegistry.RunEntry): nút Log ở header nhảy tới đây, log của
            // method nằm ngay dưới. Chỉ method của bộ Duyệt: ô của form (báo lỗi, message), Thông tin máy, Objects cũng chạy qua đây —
            // gõ tiêu đề báo lỗi mà sinh vạch `› title …` là rác trong dòng thời gian và trong chính log gửi đi.
            if (Reflect.IsMethodNode(node))
                LogRecorder.Mark(values.Length == 0 ? node.Label : $"{node.Label} {string.Join(" ", values)}", user: true);
            var ok = DebugRegistry.Run(node, values, out var message);
            // Method void không in gì: vẫn báo đã chạy — không thì ngoài cái nháy của row chẳng có gì cho biết lần bấm đã tới.
            if (ok && node is ActionNode && node.ShowsResult && string.IsNullOrEmpty(message))
                message = $"Đã chạy {LogText.Escape(node.Label)}";
            if (!ok || (node.ShowsResult && !string.IsNullOrEmpty(message))) panel.ShowReport(message, !ok);
            else panel.HideResult();
            if (!ok) return;
            if (node.Dismiss == DismissMode.HideHub) DebugHub.Visible = false;
            // Nửa màn: ClosePanel coi như Stay, như CommandsPage.RunNow.
            if (node.Dismiss == DismissMode.HideHub || (node.Dismiss == DismissMode.ClosePanel && !panel.SheetHalf)) panel.Close();
            // Method vừa chạy có thể đổi giá trị đang hiện trên trang member (không Live): xin một nhịp vá lại, như CommandsPage.RunNow.
            else if (node is ActionNode) panel.RefreshLater();
        }

        /// Chữ phụ căn phải: đủ để biết bên trong có gì mà không phải mở ra. Tên object là dữ liệu game, tên kiểu generic
        /// có `<…>`: cả hai qua Escape.
        private static string Summary(object value)
        {
            if (value is ICollection collection)
                return LogText.Escape($"{DebugValues.TypeName(value.GetType())} ({collection.Count})");
            return LogText.Escape(value is Object unityObject ? unityObject.name : DebugValues.TypeName(value.GetType()));
        }

        /// Object đã Destroy không `== null` theo nghĩa C#, mà mở vào nó thì mọi getter ném.
        internal static bool IsNull(object value) => value is Object unityObject ? !unityObject : value == null;
    }
}
