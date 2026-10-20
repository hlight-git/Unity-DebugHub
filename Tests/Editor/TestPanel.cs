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
            // Lệnh vừa chạy là static: test trước chạy lệnh thì gốc Commands của test sau có thêm mục "Vừa chạy".
            RecentCommands.Clear();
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

        /// Chữ nhìn thấy của mỗi row: nhãn, mô tả, chữ phụ — mỗi phần một dòng. Mô tả và giá trị là Label riêng (spec ⑧),
        /// test đọc như người đọc cả row.
        public static List<string> LabelsOf(DebugHubPanel panel)
        {
            var labels = new List<string>();
            foreach (var row in Rows(panel))
            {
                if (row.label != null) labels.Add(TextOf(row));
            }
            return labels;
        }

        public static string TextOf(DebugHubRow row)
        {
            var text = row.label?.text ?? string.Empty;
            if (row.desc != null && row.desc.Shown()) text += "\n" + row.desc.text;
            if (row.detail != null) text += "\n" + row.detail.text;
            return text;
        }

        /// Bấm row có chữ chứa <paramref name="fragment"/>; không row nào thì bấm nút footer đang hiện có chữ đó (nút chính
        /// của trang tác vụ: Chạy, Huỷ, Gán… nằm ở footer từ spec ⑧).
        public static void ClickRowContaining(DebugHubPanel panel, string fragment)
        {
            foreach (var row in Rows(panel))
            {
                if (row.label == null || !TextOf(row).Contains(fragment) || row.button == null) continue;
                Click(row.button);
                return;
            }
            foreach (var button in FooterButtons(panel))
            {
                if (!button.text.Contains(fragment) || !button.enabledSelf) continue;
                Click(button);
                return;
            }
            Assert.Fail($"không thấy row nào chứa \"{fragment}\"");
        }

        /// Nút footer đang hiện (trái → phải). Footer ẩn thì rỗng.
        public static List<Button> FooterButtons(DebugHubPanel panel)
        {
            var buttons = new List<Button>();
            var footer = Find<VisualElement>(panel, "Footer");
            if (footer == null || !footer.Shown()) return buttons;
            foreach (var name in new[] { "Previous", "Primary", "Next" })
            {
                var button = footer.Q<Button>(name);
                if (button != null && button.Shown()) buttons.Add(button);
            }
            return buttons;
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

        public static RepeatButton BuildRepeatButton()
        {
            var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH));
            return instance.GetComponentInChildren<RepeatButton>(true);
        }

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
