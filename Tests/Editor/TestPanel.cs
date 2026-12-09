using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Dựng panel từ prefab thật cho test. "Row đang hiện" = spawnedRows (dựng lại là row mới, vá là row cũ). UI
    /// Toolkit trong EditMode không có vòng lặp player: test cần chiều cao/vị trí thì gọi Layout trước khi đọc.
    internal static class TestPanel
    {
        private const string PREFAB_PATH = "Packages/com.hlight.debug-hub/Prefabs/DebugHub.prefab";
        private const BindingFlags ANY = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly Dictionary<DebugHubPanel, GameObject> roots = new();

        public static DebugHubPanel Build()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH);
            Assert.IsNotNull(prefab, "DebugHub prefab not found");
            var instance = Object.Instantiate(prefab);
            var panel = instance.GetComponentInChildren<DebugHubPanel>(true);
            Assert.IsNotNull(panel, "DebugHubPanel component missing on prefab");
            roots[panel] = instance;
            // Panel dựng cho test chạy theo luật Toàn màn (lệnh đóng panel, phím dòng); test của ngăn kéo tự Unload để lấy mặc định.
            HubSheet.Assume(DebugHubSheet.Full);
            // Chip Giá trị / Method nhớ theo phiên: test trước chọn Method thì trang member của test sau mở ở Method.
            HubState.Current.MemberKind = NodeRenderer.MemberKind.Values;
            return panel;
        }

        public static void Destroy(DebugHubPanel panel)
        {
            if (panel && roots.TryGetValue(panel, out var root)) Object.DestroyImmediate(root);
            roots.Remove(panel);
        }

        /// Object gốc (prefab DebugHub) của panel dựng cho test.
        public static GameObject RootOf(DebugHubPanel panel) => roots[panel];

        /// Bong bóng của hub (element của DebugHubEntry) — dock ghim bám theo nó.
        public static VisualElement BubbleOf(DebugHubPanel panel) =>
            RootOf(panel).GetComponentInChildren<DebugHubEntry>(true).View;

        /// Một nút chuột bất kỳ (0 trái, 1 phải) xuống / lên tại giữa element, gửi như dispatcher (element đang giữ pointer nhận).
        public static void MouseButton(VisualElement target, EventType type, int button)
        {
            Layout(target);
            var source = new Event { type = type, mousePosition = target.worldBound.center, button = button };
            using var pointer = type == EventType.MouseDown ? (EventBase)PointerDownEvent.GetPooled(source) : PointerUpEvent.GetPooled(source);
            SendMouse(target, pointer);
        }

        public static List<DebugHubRow> Rows(DebugHubPanel panel) => (List<DebugHubRow>)Field(panel, "spawnedRows");

        public static List<string> LabelsOf(DebugHubPanel panel)
        {
            var labels = new List<string>();
            foreach (var row in Rows(panel))
            {
                if (row.label != null) labels.Add(row.label.text);
            }
            return labels;
        }

        public static void ClickRowContaining(DebugHubPanel panel, string fragment)
        {
            foreach (var row in Rows(panel))
            {
                if (row.label == null || !row.label.text.Contains(fragment) || row.button == null) continue;
                Click(row.button);
                return;
            }
            Assert.Fail($"không thấy row nào chứa \"{fragment}\"");
        }

        /// Nhãn bỏ vỏ `<noparse>` của dữ liệu đã Escape (đối số ở dòng Gần đây, nút chọn): so trên chữ nhìn thấy.
        public static string Plain(string label) =>
            label.Replace("<noparse>", string.Empty).Replace("</noparse>", string.Empty).Replace("​", string.Empty);

        /// Row tiêu đề của mục có id hoặc tên này (DebugHubPanel.SectionHeaderRow); test hỏng khi trang không có mục đó.
        public static DebugHubRow SectionHeaderRow(DebugHubPanel panel, string title)
        {
            var row = panel.SectionHeaderRow(title);
            if (row == null) Assert.Fail($"không có mục \"{title}\"");
            return row;
        }

        /// Row nằm trong một mục: sau tiêu đề của nó, trước tiêu đề mục kế tiếp. Trang Lệnh có lệnh của mọi nhóm (kể cả của test
        /// khác còn đăng ký): tìm trong đúng mục thì không bấm nhầm. Nhóm lệnh thu gọn sẵn (mỗi lúc một nhóm mở): mặc định mở nhóm đó
        /// trước, như người dùng bấm vào tên nhóm; <paramref name="open"/> = false để xem đúng trạng thái đang có.
        public static List<DebugHubRow> SectionRows(DebugHubPanel panel, string title, bool open = true)
        {
            if (open) panel.OpenSection(title);
            var header = SectionHeaderRow(panel, title);
            var rows = new List<DebugHubRow>();
            var inside = false;
            foreach (var row in Rows(panel))
            {
                if (row == header) { inside = true; continue; }
                if (!inside || row.label == null) continue;
                if (panel.IsSectionHeader(row)) break;
                rows.Add(row);
            }
            return rows;
        }

        /// Hàng hai cột chứa row (lưới Gọn); null khi row giữ cả hàng.
        public static VisualElement PairOf(DebugHubRow row) => DebugHubPanel.PairOf(row);

        /// Chevron của tiêu đề mục đang chỉ xuống (mục mở).
        public static bool ChevronOpen(DebugHubRow row) => DebugHubPanel.ChevronOpen(row);

        public static List<string> SectionLabels(DebugHubPanel panel, string title, bool open = true) =>
            SectionRows(panel, title, open).ConvertAll(row => row.label.text);

        public static void ClickRowInSection(DebugHubPanel panel, string title, string fragment)
        {
            foreach (var row in SectionRows(panel, title))
            {
                if (!Plain(row.label.text).Contains(fragment) || row.button == null) continue;
                Click(row.button);
                return;
            }
            Assert.Fail($"mục \"{title}\" không có row nào chứa \"{fragment}\"");
        }

        /// Row nút chọn có nhãn mở đầu bằng <paramref name="label"/>: lựa chọn đang sáng (null khi không có row đó).
        public static string SelectedSegment(DebugHubPanel panel, string label)
        {
            var inline = SegmentsRow(panel, label);
            if (inline == null || inline.Selected < 0) return null;
            return Plain(inline.Segments[inline.Selected].text);
        }

        /// Bấm lựa chọn <paramref name="option"/> của row nút chọn có nhãn mở đầu bằng <paramref name="label"/>.
        public static void PickSegment(DebugHubPanel panel, string label, string option)
        {
            var inline = SegmentsRow(panel, label);
            Assert.IsNotNull(inline, $"không thấy row nút chọn \"{label}\"");
            for (var i = 0; i < inline.SegmentCount; i++)
            {
                if (Plain(inline.Segments[i].text) != option) continue;
                Click(inline.Segments[i]);
                return;
            }
            Assert.Fail($"row \"{label}\" không có lựa chọn \"{option}\"");
        }

        private static InlineControls SegmentsRow(DebugHubPanel panel, string label)
        {
            foreach (var row in Rows(panel))
            {
                if (row.label != null && row.label.text.StartsWith(label) && row.Inline != null && row.Inline.SegmentCount > 0)
                    return row.Inline;
            }
            return null;
        }

        /// Nút chọn / chip đang sáng.
        public static bool On(Button segment) =>
            segment.ClassListContains("inline__segment--on") || segment.ClassListContains("row__chip--on");

        /// Chữ trên các chip đang dùng của row (nút đặt sẵn, hàng chọn tham số cuối).
        public static List<string> ChipLabels(DebugHubRow row)
        {
            var labels = new List<string>();
            if (row.Chips == null) return labels;
            for (var i = 0; i < row.Chips.Count; i++) labels.Add(Plain(row.Chips.Chips[i].text));
            return labels;
        }

        /// Bấm chip có chữ chứa <paramref name="fragment"/> ở bất kỳ row nào (hàng chip Giá trị / Method của trang member, bộ ghim).
        public static void PickChip(DebugHubPanel panel, string fragment)
        {
            foreach (var row in Rows(panel))
            {
                if (row.Chips == null) continue;
                for (var i = 0; i < row.Chips.Count; i++)
                {
                    if (!Plain(row.Chips.Chips[i].text).Contains(fragment)) continue;
                    Click(row.Chips.Chips[i]);
                    return;
                }
            }
            Assert.Fail($"không thấy chip nào chứa \"{fragment}\"");
        }

        /// Dòng kết quả đang hiện (object bật và element hiện) hay không.
        public static bool ResultShown(DebugHubPanel panel) => panel.Toast.Shown;

        /// Chữ của dòng kết quả (đã cắt, còn rich text).
        public static string ResultText(DebugHubPanel panel) => panel.Toast.View.text;

        /// Gõ vào ô (bắn sự kiện đổi giá trị như người gõ) rồi Enter.
        public static void Type(TextField field, string value) => field.value = value;

        /// Phím Enter trong ô (không đổi chữ).
        public static void Enter(TextField field)
        {
            using var enter = KeyDownEvent.GetPooled('\n', KeyCode.Return, EventModifiers.None);
            enter.target = field;
            field.SendEvent(enter);
        }

        /// Một phím trong ô / element đang giữ focus (KeyDownEvent gửi thẳng tới nó, như PanelEventHandler gửi cho element có focus).
        public static void Key(VisualElement target, KeyCode code, EventModifiers modifiers = EventModifiers.None)
        {
            using var down = KeyDownEvent.GetPooled(default(char), code, modifiers);
            down.target = target;
            target.SendEvent(down);
        }

        /// Ô rời focus (FocusOut tới ô như khi người dùng chạm ra chỗ khác) mà không cần ô đang giữ focus thật.
        public static void FocusOut(TextField field)
        {
            using var e = FocusOutEvent.GetPooled(field, null, FocusChangeDirection.unspecified, field.focusController);
            field.SendEvent(e);
        }

        /// Ô nhận focus (FocusIn tới ô) mà không đổi focus thật — cặp với <see cref="FocusOut"/>.
        public static void FocusIn(TextField field)
        {
            using var e = FocusInEvent.GetPooled(field, null, FocusChangeDirection.unspecified, field.focusController);
            field.SendEvent(e);
        }

        /// Đọc một field private của panel mà không mở nó ra public chỉ vì test.
        public static object Field(DebugHubPanel panel, string name) =>
            typeof(DebugHubPanel).GetField(name, ANY).GetValue(panel);

        /// Dòng address dưới tiêu đề. Nó nằm trong Header nên không có trong spawnedRows.
        public static string SubtitleOf(DebugHubPanel panel)
        {
            var subtitle = (Button)Field(panel, "subtitle");
            return subtitle == null || !subtitle.Shown() ? string.Empty : subtitle.text;
        }

        /// Trang bộ chọn lấy gợi ý từ thread nền: dựng lại tới khi điều kiện đúng hoặc quá hạn.
        public static void PumpUntil(DebugHubPanel panel, System.Func<bool> done, float seconds = 3f)
        {
            var deadline = System.DateTime.UtcNow.AddSeconds(seconds);
            while (!done() && System.DateTime.UtcNow < deadline)
            {
                System.Threading.Thread.Sleep(10);
                panel.Refresh();
            }
            Assert.IsTrue(done(), "quá hạn chờ gợi ý");
        }

        public static ScrollView ScrollOf(DebugHubPanel panel) => (ScrollView)Field(panel, "scroll");

        /// Khung panel (ngăn kéo trừ tay nắm): header + vùng cuộn + footer.
        public static VisualElement WindowOf(DebugHubPanel panel) => (VisualElement)Field(panel, "window");

        /// Nút nấc ở header (Nửa ↔ Toàn), nút `⋯`, nút ×.
        public static Button KeepButtonOf(DebugHubPanel panel) => (Button)Field(panel, "keepButton");
        public static Button MoreButtonOf(DebugHubPanel panel) => (Button)Field(panel, "moreButton");
        public static Button CloseButtonOf(DebugHubPanel panel) => (Button)Field(panel, "closeButton");

        /// Hai tab của header (gốc tab) và dải chứa chúng.
        public static Button TabOf(DebugHubPanel panel, HubTab tab) => ((Button[])Field(panel, "tabs"))[(int)tab];
        public static VisualElement TabStripOf(DebugHubPanel panel) => (VisualElement)Field(panel, "tabStrip");

        /// Chấm đếm lỗi + cảnh báo chưa xem (trên tab Log).
        public static Label LogBadgeOf(DebugHubPanel panel) => (Label)Field(panel, "logBadge");

        /// Tiêu đề trang ở header (trang sâu hơn gốc tab).
        public static Label TitleOf(DebugHubPanel panel) => (Label)Field(panel, "title");

        /// Ô tìm của trang Lệnh (nút mở bảng lệnh) dưới tab.
        public static Button SearchBarOf(DebugHubPanel panel) => (Button)Field(panel, "searchBar");

        /// Element đã bị ẩn bằng display: none — chính nó hoặc một cha (header hai tab ẩn cả dải).
        public static bool Visible(VisualElement element)
        {
            for (; element != null; element = element.parent)
                if (element.resolvedStyle.display == DisplayStyle.None || !element.Shown()) return false;
            return true;
        }

        /// Bấm như người bằng chuột vào giữa element: PointerDown rồi PointerUp tại chỗ (manipulator giữ pointer nhận cả hai).
        public static void Tap(VisualElement target)
        {
            Layout(target);
            var at = target.worldBound.center;
            using (var down = MouseEvent(EventType.MouseDown, at)) SendMouse(target, down);
            Mouse(target, EventType.MouseUp, at);
        }

        /// Kéo chuột từ giữa element đi <paramref name="delta"/> (toạ độ panel, y xuống) qua <paramref name="steps"/> bước; không nhả.
        public static Vector2 Press(VisualElement target, Vector2 delta, int steps = 4)
        {
            Layout(target);
            var at = target.worldBound.center;
            using (var down = MouseEvent(EventType.MouseDown, at)) SendMouse(target, down);
            for (var i = 1; i <= steps; i++) Mouse(target, EventType.MouseDrag, at + delta * i / steps);
            return at + delta;
        }

        public static void Layout(VisualElement any)
        {
            var panel = any.panel;
            panel.GetType().GetMethod("ApplyStyles", ANY, null, System.Type.EmptyTypes, null)?.Invoke(panel, null);
            panel.GetType().GetMethod("ValidateLayout", ANY, null, System.Type.EmptyTypes, null).Invoke(panel, null);
        }

        public static Button SearchButtonOf(DebugHubPanel panel) => (Button)Field(panel, "searchButton");

        public static GameObject ToastOf(DebugHubPanel panel) => ((DebugHubToast)Field(panel, "toast")).gameObject;

        /// Element có tên trong cây của hub (BG, Next, ChipError…).
        public static T Find<T>(DebugHubPanel panel, string name) where T : VisualElement =>
            panel.GetComponentInParent<UIDocument>(true).rootVisualElement.Q<T>(name);

        /// Hàng của trang log đang gắn dữ liệu.
        public static List<LogRowView> LogRows(DebugHubPanel panel)
        {
            var rows = new List<LogRowView>();
            ((LogView)Field(panel, "logView")).ScrollView.Query<LogRowView>().ForEach(row =>
            {
                if (row.Index >= 0) rows.Add(row);
            });
            return rows;
        }

        /// Bấm như người: Button nhận NavigationSubmitEvent và chạy clicked ngay (đồng bộ).
        public static void Click(Button button)
        {
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        /// Sự kiện pointer chuột từ Event của IMGUI, gửi vào element (đồng bộ, không qua hit test). MouseDrag/MouseMove là
        /// PointerMove. Lúc chạy thật sự kiện không gán sẵn target nên element đang giữ pointer nhận thay; gán sẵn target
        /// khác thì UI Toolkit bỏ qua capture (UUM-99628) — vì thế gửi thẳng cho element đang giữ, như dispatcher.
        public static void Mouse(VisualElement target, EventType type, Vector2 position)
        {
            using var pointer = MouseEvent(type, position);
            SendMouse(target, pointer);
        }

        /// Tạo MouseDown là PointerDeviceState ghi nút đang bấm ngay (GetPooled), trước cả lúc gửi.
        public static EventBase MouseEvent(EventType type, Vector2 position)
        {
            var source = new Event { type = type, mousePosition = position, button = 0 };
            return type switch
            {
                EventType.MouseDown => PointerDownEvent.GetPooled(source),
                EventType.MouseUp => PointerUpEvent.GetPooled(source),
                _ => PointerMoveEvent.GetPooled(source),
            };
        }

        public static void SendMouse(VisualElement target, EventBase pointer)
        {
            pointer.target = target.panel.GetCapturingElement(PointerId.mousePointerId) as VisualElement ?? target;
            target.SendEvent(pointer);
        }

        /// Cú bấm như InputSystemUIInputModule gửi trên Editor (đọc từ log thật): PointerMove đã-bấm tới TRƯỚC
        /// PointerDown, cùng một frame.
        public static void EditorClick(VisualElement at)
        {
            var position = at.worldBound.center;
            using var down = MouseEvent(EventType.MouseDown, position);
            Mouse(at, EventType.MouseDrag, position);
            SendMouse(at, down);
            Mouse(at, EventType.MouseUp, position);
        }

        /// Gõ rồi Enter, như onEndEdit của TMP: đổi giá trị (bắn onChanged) rồi chốt.
        public static void Submit(TextField field, string value)
        {
            field.value = value;
            using var enter = KeyDownEvent.GetPooled('\n', KeyCode.Return, EventModifiers.None);
            enter.target = field;
            field.SendEvent(enter);
        }

        /// Ép panel tính style + layout ngay (reflection — API công khai không có; đã thử ở Unity 6000.3). Callback
        /// GeometryChanged (danh sách log, khôi phục cuộn) chạy trong lần này.
        public static void Layout(Component any)
        {
            var panel = any.GetComponentInParent<UIDocument>(true).rootVisualElement.panel;
            panel.GetType().GetMethod("ApplyStyles", ANY, null, System.Type.EmptyTypes, null)?.Invoke(panel, null);
            panel.GetType().GetMethod("ValidateLayout", ANY, null, System.Type.EmptyTypes, null).Invoke(panel, null);
        }

        /// Áp PanelSettings (hệ số cỡ) lên panel ngay — vòng lặp player làm việc này mỗi frame, EditMode thì không (reflection, Unity
        /// 6000.3).
        public static void ApplyPanelSettings(Component any)
        {
            var settings = any.GetComponentInParent<UIDocument>(true).panelSettings;
            typeof(PanelSettings).GetMethod("ApplyPanelSettings", ANY, null, System.Type.EmptyTypes, null).Invoke(settings, null);
        }

        /// Bắn sự kiện ngay (DispatchMode.Immediate, internal). SendEvent thường chỉ xếp hàng khi đang xử lý một sự kiện
        /// khác (như DetachFromPanel), rồi bị bỏ vì element đã rời panel.
        public static void SendNow(VisualElement target, EventBase e)
        {
            var mode = typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.DispatchMode");
            typeof(VisualElement).GetMethod("SendEvent", ANY, null, new[] { typeof(EventBase), mode }, null)
                .Invoke(target, new[] { e, System.Enum.Parse(mode, "Immediate") });
        }

        /// Chạy việc UI Toolkit hẹn sang lượt cập nhật sau — ListView gán lại hàng sau khi cuộn theo lịch, không ngay
        /// trong valueChanged. EditMode không có vòng lặp player nên không ai chạy hộ (reflection như Layout).
        public static void RunScheduled(Component any)
        {
            var panel = any.GetComponentInParent<UIDocument>(true).rootVisualElement.panel;
            var scheduler = panel.GetType().GetProperty("scheduler", ANY).GetValue(panel);
            scheduler.GetType().GetMethod("UpdateScheduledEvents", ANY, null, System.Type.EmptyTypes, null).Invoke(scheduler, null);
        }
    }
}
