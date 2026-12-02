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
            return panel;
        }

        public static void Destroy(DebugHubPanel panel)
        {
            if (panel && roots.TryGetValue(panel, out var root)) Object.DestroyImmediate(root);
            roots.Remove(panel);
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

        /// Row tiêu đề của mục có id hoặc tên này. P3c: tiêu đề mục là row tạm (kind "section", khoá "section:id") — khi trang Lệnh
        /// có tiêu đề thật (DebugHubPanel.SectionHeaderRow) thì đổi một chỗ này.
        public static DebugHubRow SectionHeaderRow(DebugHubPanel panel, string title)
        {
            foreach (var row in Rows(panel))
            {
                if (row.kind != "section") continue;
                var id = row.key.Substring("section:".Length);
                if (string.Equals(id, title, System.StringComparison.OrdinalIgnoreCase) ||
                    (row.label != null && Plain(row.label.text).Contains(title)))
                    return row;
            }
            Assert.Fail($"không có mục \"{title}\"");
            return null;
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
                if (row.kind == "section") break;
                rows.Add(row);
            }
            return rows;
        }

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

        /// Dòng kết quả đang hiện (bật) hay không.
        public static bool ResultShown(DebugHubPanel panel) => ToastOf(panel).activeSelf;

        /// Gõ vào ô (bắn sự kiện đổi giá trị như người gõ) rồi Enter.
        public static void Type(TextField field, string value) => field.value = value;

        /// Phím Enter trong ô (không đổi chữ).
        public static void Enter(TextField field)
        {
            using var enter = KeyDownEvent.GetPooled('\n', KeyCode.Return, EventModifiers.None);
            enter.target = field;
            field.SendEvent(enter);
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
