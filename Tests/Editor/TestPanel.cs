using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub.Tests
{
    /// Dựng panel từ prefab thật cho test. Pool trả row về Content ở trạng thái inactive, nên
    /// "row đang hiện" vẫn là "child đang active" — template cũng inactive và không bao giờ
    /// nằm trong spawnedRows.
    internal static class TestPanel
    {
        private const string PREFAB_PATH = "Packages/com.hlight.debug-hub/Prefabs/DebugHub.prefab";

        private static readonly Dictionary<DebugHubPanel, GameObject> roots = new();

        public static DebugHubPanel Build()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH);
            Assert.IsNotNull(prefab, "DebugHub prefab not found");
            var instance = Object.Instantiate(prefab);
            // Font test cho mọi chữ (xem TestFont): không đụng asset font của game.
            TestFont.Apply(instance);
            var panel = instance.GetComponentInChildren<DebugHubPanel>(true);
            Assert.IsNotNull(panel, "DebugHubPanel component missing on prefab");
            roots[panel] = instance;
            HubSheet.Assume(DebugHubSheet.Full);
            return panel;
        }

        /// Gốc prefab của panel (CanvasScaler của hub, bong bóng): dock ghim dựng từ đây.
        public static GameObject RootOf(DebugHubPanel panel) => roots[panel];

        public static void Destroy(DebugHubPanel panel)
        {
            if (panel && roots.TryGetValue(panel, out var root)) Object.DestroyImmediate(root);
            roots.Remove(panel);
        }

        public static List<DebugHubRow> Rows(DebugHubPanel panel)
        {
            return (List<DebugHubRow>)Field("spawnedRows").GetValue(panel);
        }

        public static List<string> LabelsOf(DebugHubPanel panel)
        {
            var labels = new List<string>();
            foreach (var row in Rows(panel))
            {
                if (row && row.label) labels.Add(row.label.text);
            }
            return labels;
        }

        public static void ClickRowContaining(DebugHubPanel panel, string fragment)
        {
            foreach (var row in Rows(panel))
            {
                if (!row || !row.label || !row.label.text.Contains(fragment) || !row.button) continue;
                row.button.onClick.Invoke();
                return;
            }
            Assert.Fail($"không thấy row nào chứa \"{fragment}\"");
        }

        /// Row nút chọn có nhãn mở đầu bằng <paramref name="label"/>: lựa chọn đang sáng (null khi không có row đó).
        public static string SelectedSegment(DebugHubPanel panel, string label)
        {
            var inline = SegmentsRow(panel, label);
            if (!inline || inline.Selected < 0) return null;
            return SegmentText(inline.Segments[inline.Selected]);
        }

        /// Bấm lựa chọn <paramref name="option"/> của row nút chọn có nhãn mở đầu bằng <paramref name="label"/>.
        public static void PickSegment(DebugHubPanel panel, string label, string option)
        {
            var inline = SegmentsRow(panel, label);
            Assert.IsTrue(inline, $"không thấy row nút chọn \"{label}\"");
            for (var i = 0; i < inline.SegmentCount; i++)
            {
                if (SegmentText(inline.Segments[i]) != option) continue;
                inline.Segments[i].onClick.Invoke();
                return;
            }
            Assert.Fail($"row \"{label}\" không có lựa chọn \"{option}\"");
        }

        /// Chữ của một nút chọn, bỏ lớp `<noparse>` mà panel bọc quanh dữ liệu.
        private static string SegmentText(UnityEngine.UI.Button segment) =>
            segment.GetComponentInChildren<TMPro.TMP_Text>(true).text.Replace("<noparse>", string.Empty).Replace("</noparse>", string.Empty);

        private static InlineControls SegmentsRow(DebugHubPanel panel, string label)
        {
            foreach (var row in Rows(panel))
            {
                if (row && row.label && row.label.text.StartsWith(label) && row.Inline && row.Inline.SegmentCount > 0)
                    return row.Inline;
            }
            return null;
        }

        /// Đọc một field private của panel. Test về layout phải xem được `window`/`scrollRect` mà không
        /// mở chúng ra public chỉ vì test.
        public static object Field(DebugHubPanel panel, string name) => Field(name).GetValue(panel);

        /// Dòng address dưới tiêu đề. Nó nằm trong Header nên không có trong spawnedRows.
        public static string SubtitleOf(DebugHubPanel panel)
        {
            var text = (TMPro.TMP_Text)Field(panel, "subtitle");
            return text == null || !text.gameObject.activeSelf ? string.Empty : text.text;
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

        public static ScrollRect ScrollOf(DebugHubPanel panel) => (ScrollRect)Field("scrollRect").GetValue(panel);

        public static Button SearchButtonOf(DebugHubPanel panel) => (Button)Field("searchButton").GetValue(panel);

        public static GameObject ToastOf(DebugHubPanel panel) => ((DebugHubToast)Field("toast").GetValue(panel)).gameObject;

        /// Dòng kết quả đang hiện (bật) hay không.
        public static bool ResultShown(DebugHubPanel panel) => ToastOf(panel).activeSelf;

        /// Nút "Giữ mở khi chơi" ở header (dựng bằng code cùng lúc với ba tab).
        public static Button KeepButtonOf(DebugHubPanel panel) => (Button)Field("keepButton").GetValue(panel);

        /// Nền tối cũ quanh window (ngăn kéo luôn tắt nó).
        public static Button BackgroundOf(DebugHubPanel panel) => (Button)Field("backgroundButton").GetValue(panel);

        /// Khung window của panel.
        public static RectTransform WindowOf(DebugHubPanel panel) => (RectTransform)Field("window").GetValue(panel);

        /// Nút `⋯` ở header.
        public static Button MoreButtonOf(DebugHubPanel panel) => (Button)Field("moreButton").GetValue(panel);

        /// Nút của một tab (dựng bằng code lúc panel dựng trang đầu tiên).
        public static Button TabOf(DebugHubPanel panel, HubTab tab) => ((Button[])Field("tabs").GetValue(panel))[(int)tab];

        /// Dải tab ở header (cha của ba nút tab).
        public static GameObject TabStripOf(DebugHubPanel panel) => ((RectTransform)Field("tabStrip").GetValue(panel)).gameObject;

        /// Chấm đếm lỗi + cảnh báo trên tab Log.
        public static GameObject LogBadgeOf(DebugHubPanel panel) => ((TMPro.TMP_Text)Field("logBadge").GetValue(panel)).transform.parent.gameObject;

        /// Row tiêu đề của mục có id hoặc tên này.
        public static DebugHubRow SectionHeaderRow(DebugHubPanel panel, string title)
        {
            var row = panel.SectionHeaderRow(title);
            if (!row) Assert.Fail($"không có mục \"{title}\"");
            return row;
        }

        /// Row nằm trong một mục: sau tiêu đề của nó, trước tiêu đề mục kế tiếp. Trang Lệnh có lệnh của mọi nhóm (kể cả của
        /// test khác còn đăng ký): tìm trong đúng mục thì không bấm nhầm. Nhóm lệnh thu gọn sẵn (mỗi lúc một nhóm mở): mặc định
        /// mở nhóm đó trước, như người dùng bấm vào tên nhóm; <paramref name="open"/> = false để xem đúng trạng thái đang có.
        public static List<DebugHubRow> SectionRows(DebugHubPanel panel, string title, bool open = true)
        {
            if (open) panel.OpenSection(title);
            var header = panel.SectionHeaderRow(title);
            var rows = new List<DebugHubRow>();
            if (!header) return rows;
            var inside = false;
            foreach (var row in Rows(panel))
            {
                if (!row || !row.label) continue;
                if (row == header) { inside = true; continue; }
                if (!inside) continue;
                if (panel.IsSectionHeader(row)) break;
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
                if (!Plain(row.label.text).Contains(fragment) || !row.button) continue;
                row.button.onClick.Invoke();
                return;
            }
            Assert.Fail($"mục \"{title}\" không có row nào chứa \"{fragment}\"");
        }

        /// Nhãn bỏ vỏ `<noparse>` của dữ liệu đã Escape (đối số ở dòng Gần đây): so trên chữ nhìn thấy.
        public static string Plain(string label) => label.Replace("<noparse>", string.Empty).Replace("</noparse>", string.Empty);

        private static FieldInfo Field(string name)
        {
            return typeof(DebugHubPanel).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        }
    }

    /// Giữ PlayerPrefs của máy dev qua test: chụp các khoá (chuỗi) lúc SetUp, trả lại đúng như cũ lúc TearDown — kể cả
    /// "chưa có khoá". Gần đây có cache trong RAM nên trả xong thì bỏ cache.
    internal sealed class PrefsSnapshot
    {
        private const string NOT_A_STRING = "not a string";

        /// Kiểu của giá trị đã chụp: PlayerPrefs không nói kiểu, đọc sai kiểu thì trả giá trị mặc định. Cờ của dock ghim là int.
        private enum Kind { Missing, Text, Integer, Real }

        private readonly List<(string Key, Kind Kind, string Text, int Integer, float Real)> saved = new();

        public PrefsSnapshot(params string[] keys)
        {
            foreach (var key in keys)
            {
                var kind = Kind.Missing;
                var text = PlayerPrefs.GetString(key, NOT_A_STRING);
                var integer = 0;
                var real = 0f;
                if (!PlayerPrefs.HasKey(key)) kind = Kind.Missing;
                else if (text != NOT_A_STRING) kind = Kind.Text;
                else if ((integer = PlayerPrefs.GetInt(key, int.MinValue)) != int.MinValue) kind = Kind.Integer;
                else
                {
                    kind = Kind.Real;
                    real = PlayerPrefs.GetFloat(key);
                }
                saved.Add((key, kind, text, integer, real));
            }
        }

        /// Xoá hết các khoá đã chụp: test bắt đầu từ máy sạch.
        public PrefsSnapshot Clear()
        {
            foreach (var item in saved) PlayerPrefs.DeleteKey(item.Key);
            UnloadCaches();
            return this;
        }

        public void Restore()
        {
            foreach (var (key, kind, text, integer, real) in saved)
            {
                switch (kind)
                {
                    case Kind.Text: PlayerPrefs.SetString(key, text); break;
                    case Kind.Integer: PlayerPrefs.SetInt(key, integer); break;
                    case Kind.Real: PlayerPrefs.SetFloat(key, real); break;
                    default: PlayerPrefs.DeleteKey(key); break;
                }
            }
            UnloadCaches();
        }

        /// Bản đọc sẵn trong RAM của các kho có cache: lần hỏi sau đọc lại PlayerPrefs.
        private static void UnloadCaches()
        {
            Recents.Unload();
            LastArgs.Unload();
            Pins.Unload();
            PinDock.Unload();
            HubDensity.Unload();
            ResultLine.Unload();
            HubSheet.Unload();
            // Panel dựng cho test chạy theo luật Toàn màn (lệnh đóng panel, phím dòng); test của ngăn kéo tự Unload để lấy mặc định.
            HubSheet.Assume(DebugHubSheet.Full);
            CollapsedSections.Unload();
            OpenGroup.Unload();
        }

        /// Các khoá trang Lệnh ghi: Gần đây (và khoá cũ của nút repeat), mục thu gọn, nhóm yêu thích, đối số lần chạy trước của row
        /// inline, bộ ghim, hai cờ của dock ghim, chế độ dòng kết quả, nấc và phía của ngăn kéo.
        public static PrefsSnapshot CommandPage() => new PrefsSnapshot(Recents.KEY, Recents.LEGACY_KEY,
            CollapsedSections.KEY, "DebugHub.CommandCategoryFavorites", LastArgs.KEY, Pins.KEY, Pins.SET_KEY, PinDock.ENABLED_KEY,
            PinDock.COLLAPSED_KEY, ResultLine.KEY, OpenGroup.KEY, HubSheet.KEY, HubSheet.FLIP_PORTRAIT_KEY, HubSheet.FLIP_LANDSCAPE_KEY).Clear();
    }
}
