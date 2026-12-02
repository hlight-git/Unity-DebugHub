using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Ô log nổi trên màn game (`view.logs`): vài log Unity mới nhất ở mép trên, dưới ô FPS — xem log trong lúc chơi mà không mở
    /// panel. Như ô FPS: canvas riêng không raycaster (không chặn chạm), vẫn hiện khi panel đóng / bong bóng ẩn, nhớ qua phiên,
    /// dựng lúc bật lần đầu. Chỉ log Unity và vạch lệnh: log native (logcat, os_log) quá nhiều, che hết màn.
    ///
    /// Đọc từ LogRecorder (máy được ghi log). Mỗi frame chỉ so số thứ tự log cuối; có log mới mới dựng lại chữ.
    internal sealed class LogOverlay : MonoBehaviour
    {
        private const string ENABLED_KEY = "DebugHub.LogOverlay";

        /// Cùng tầng với ô FPS, dưới canvas của hub: panel mở thì che ô này.
        private const int SORTING_ORDER = 32766;

        internal const int LINES = 5;
        internal const int LINE_CHARS = 140;

        private static LogOverlay instance;
        private static readonly Vector2 ComfyReference = new(1080f, 1920f);

        private readonly List<LogEntry> buffer = new();
        private RectTransform safeArea;
        private RectTransform box;
        private TMP_Text[] labels;
        private CanvasScaler scaler;
        private Rect appliedSafeArea;
        private Vector4 scaleSignature;
        private long shownSeq = -1;
        private bool fpsBelow;

        internal static bool Enabled
        {
            get => HubStore.GetInt(ENABLED_KEY) == 1;
            set
            {
                HubStore.SetInt(ENABLED_KEY, value ? 1 : 0);
                HubPrefs.Save();
                Refresh();
            }
        }

        /// DebugHub gọi lúc khởi động khi máy đã mở khoá: lần trước bật thì hiện lại ngay.
        internal static void Refresh()
        {
            if (!Application.isPlaying) return;
            if (Enabled && !instance) instance = Create();
            if (instance) instance.gameObject.SetActive(Enabled);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        /// Chữ của ô, cả các dòng nối bằng `\n` (cho test). Rỗng khi không có gì.
        internal static string Format(IReadOnlyList<LogEntry> entries) => string.Join("\n", Lines(entries));

        /// Mỗi log Unity một dòng `HH:mm:ss nội dung` (dòng đầu, cắt <see cref="LINE_CHARS"/>), màu theo loại; vạch lệnh `› lệnh`
        /// mờ. Chữ log là dữ liệu: qua LogText.Escape.
        internal static List<string> Lines(IReadOnlyList<LogEntry> entries)
        {
            var lines = new List<string>(entries.Count);
            var text = new StringBuilder();
            foreach (var entry in entries)
            {
                if (entry.Source != LogSource.Unity) continue;
                text.Clear();
                var time = entry.Time.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
                var color = entry.Kind == LogKind.Command ? Palette.DIM : LogText.ColorOf(entry.Type);
                text.Append("<color=").Append(Palette.DIM).Append('>').Append(time).Append("</color> ");
                text.Append("<color=").Append(color).Append('>');
                if (entry.Kind == LogKind.Command) text.Append("› ");
                text.Append(LogText.Escape(FirstLine(entry.Message))).Append("</color>");
                lines.Add(text.ToString());
            }
            return lines;
        }

        private static string FirstLine(string message)
        {
            if (string.IsNullOrEmpty(message)) return string.Empty;
            var end = message.IndexOf('\n');
            var line = end < 0 ? message : message.Substring(0, end);
            return line.Length > LINE_CHARS ? line.Substring(0, LINE_CHARS - 1) + "…" : line;
        }

        private static LogOverlay Create()
        {
            var root = new GameObject("DebugHub Logs", typeof(RectTransform));
            DontDestroyOnLoad(root);
            var canvas = root.AddComponent<Canvas>();
            HubCanvases.Add(canvas);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SORTING_ORDER;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceFor(HubDensity.Current);
            scaler.matchWidthOrHeight = 0.5f;

            var safeArea = new GameObject("SafeArea", typeof(RectTransform)).GetComponent<RectTransform>();
            safeArea.SetParent(root.transform, false);

            // Rộng hết vùng an toàn trừ lề, cao theo chữ.
            var box = new GameObject("Box", typeof(RectTransform)).GetComponent<RectTransform>();
            box.SetParent(safeArea, false);
            box.anchorMin = new Vector2(0f, 1f);
            box.anchorMax = new Vector2(1f, 1f);
            box.pivot = new Vector2(0.5f, 1f);
            box.offsetMin = new Vector2(12f, 0f);
            box.offsetMax = new Vector2(-12f, 0f);
            var background = box.gameObject.AddComponent<Image>();
            background.color = Palette.Deep.WithAlpha(0.75f);
            background.raycastTarget = false;
            var layout = box.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(20, 20, 8, 8);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            var fitter = box.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Một ô chữ mỗi dòng: TMP NoWrap + Ellipsis trên một ô nhiều dòng cắt cả phần chữ sau dòng đầu tiên bị tràn.
            var labels = new TMP_Text[LINES];
            for (var i = 0; i < LINES; i++)
            {
                var text = new GameObject("Line" + i, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
                text.transform.SetParent(box, false);
                text.fontSize = 32f;
                text.color = Palette.Text;
                text.raycastTarget = false;
                text.richText = true;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.overflowMode = TextOverflowModes.Ellipsis;
                text.gameObject.SetActive(false);
                labels[i] = text;
            }

            HubFont.Apply(root);

            var overlay = root.AddComponent<LogOverlay>();
            overlay.safeArea = safeArea;
            overlay.box = box;
            overlay.labels = labels;
            overlay.scaler = scaler;
            HubDensity.Changed += overlay.OnDensityChanged;
            HubScale.Changed += overlay.OnScaleChanged;
            overlay.scaleSignature = HubScale.Signature();
            overlay.PlaceBelowFps(FpsOverlay.Enabled);
            return overlay;
        }

        private static Vector2 ReferenceFor(DebugHubDensity density) => ComfyReference / HubScale.Effective(density);

        private void OnDensityChanged(DebugHubDensity density)
        {
            scaleSignature = HubScale.Signature();
            scaler.referenceResolution = ReferenceFor(density);
        }

        private void OnScaleChanged() => OnDensityChanged(HubDensity.Current);

        private void OnDestroy()
        {
            HubDensity.Changed -= OnDensityChanged;
            HubScale.Changed -= OnScaleChanged;
        }

        /// Ô FPS bật thì ô log đứng dưới nó (ô FPS cao ~72 đơn vị canvas kèm lề), tắt thì sát mép trên.
        private void PlaceBelowFps(bool fps)
        {
            fpsBelow = fps;
            box.anchoredPosition = new Vector2(0f, fps ? -96f : -12f);
        }

        private void Update()
        {
            var area = HubScreen.SafeArea;
            if (area != appliedSafeArea) ApplySafeArea(area);
            if (HubScale.Signature() != scaleSignature) OnDensityChanged(HubDensity.Current);
            if (FpsOverlay.Enabled != fpsBelow) PlaceBelowFps(!fpsBelow);

            var last = LogRecorder.LastSeq;
            if (last == shownSeq) return;
            shownSeq = last;
            buffer.Clear();
            // Lấy dư: log native xen giữa bị bỏ khi format.
            LogRecorder.CopySince(last - LINES * 8, buffer);
            var unity = new List<LogEntry>(LINES);
            for (var i = buffer.Count - 1; i >= 0 && unity.Count < LINES; i--)
            {
                if (buffer[i].Source == LogSource.Unity) unity.Insert(0, buffer[i]);
            }
            var lines = Lines(unity);
            for (var i = 0; i < labels.Length; i++)
            {
                var shown = i < lines.Count;
                if (shown) labels[i].text = lines[i];
                labels[i].gameObject.SetActive(shown);
            }
            box.gameObject.SetActive(lines.Count > 0);
        }

        private void ApplySafeArea(Rect area)
        {
            appliedSafeArea = area;
            var size = new Vector2(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
            safeArea.anchorMin = area.min / size;
            safeArea.anchorMax = area.max / size;
            safeArea.offsetMin = safeArea.offsetMax = Vector2.zero;
        }
    }
}
