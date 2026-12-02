using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Ô log nổi trên màn game (`view.logs`): vài log Unity mới nhất ở mép trên, dưới ô FPS — xem log trong lúc chơi mà không mở
    /// panel. Như ô FPS: element trong lớp <see cref="HubLayer.Overlay"/> của HubDocument (cùng thước với hub), không nhận chạm, vẫn hiện
    /// khi panel đóng / bong bóng ẩn, nhớ qua phiên, dựng lúc bật lần đầu. Chỉ log Unity và vạch lệnh: log native (logcat, os_log) quá
    /// nhiều, che hết màn.
    ///
    /// Đọc từ LogRecorder (máy được ghi log). Mỗi frame chỉ so số thứ tự log cuối; có log mới mới dựng lại chữ.
    internal sealed class LogOverlay
    {
        private const string ENABLED_KEY = "DebugHub.LogOverlay";

        internal const int LINES = 5;
        internal const int LINE_CHARS = 140;

        /// Mép trên của ô: sát vùng an toàn, hoặc dưới ô FPS khi ô FPS bật (ô FPS cao ~72 đơn vị kèm lề). Đơn vị panel.
        internal const float TOP = 12f;
        internal const float BELOW_FPS = 96f;

        private static LogOverlay instance;

        private readonly List<LogEntry> buffer = new();
        private readonly List<LogEntry> unity = new(LINES);
        private readonly VisualElement safe;
        private readonly VisualElement box;
        private readonly Label[] labels = new Label[LINES];
        private Rect appliedSafe;
        private long shownSeq = -1;
        private bool fpsAbove;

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

        /// Ô đang bật (test, bộ chụp). Bật mà chưa có log nào thì hộp ẩn.
        internal static bool Shown => instance != null && instance.safe.Shown();

        /// Element gốc của ô (vùng an toàn), null khi chưa dựng.
        internal static VisualElement Root => instance?.safe;

        /// Hộp chữ (ẩn khi chưa có log).
        internal static VisualElement Box => instance?.box;

        /// DebugHub gọi lúc khởi động khi máy đã mở khoá: lần trước bật thì hiện lại ngay. Không có hub (EditMode test) thì không dựng gì.
        internal static void Refresh()
        {
            if (!Application.isPlaying) return;
            if (Enabled && (instance == null || instance.safe.panel == null)) instance = Create(DebugHub.OverlayLayer());
            if (instance == null) return;
            instance.safe.Show(Enabled);
            // Bật lại: dựng chữ ngay ở nhịp kế dù không có log mới.
            instance.shownSeq = -1;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        /// Dựng ô trong <paramref name="layer"/>; null khi không có lớp (không có hub).
        internal static LogOverlay Create(VisualElement layer) => layer == null ? null : new LogOverlay(layer);

        private LogOverlay(VisualElement layer)
        {
            safe = new VisualElement { name = "LogOverlay", pickingMode = PickingMode.Ignore };
            safe.AddToClassList("hub-overlay-safe");
            // Rộng hết vùng an toàn trừ lề, cao theo chữ.
            box = new VisualElement { name = "Box", pickingMode = PickingMode.Ignore };
            box.AddToClassList("hub-log-overlay");
            box.Show(false);
            safe.Add(box);
            // Một nhãn mỗi dòng: nowrap + `…` cắt đúng từng dòng.
            for (var i = 0; i < LINES; i++)
            {
                var label = Ui.NewLabel("hub-log-overlay__line");
                label.pickingMode = PickingMode.Ignore;
                label.enableRichText = true;
                label.Show(false);
                box.Add(labels[i] = label);
            }
            layer.Add(safe);
            ApplySafeArea(HubScreen.SafeArea);
            PlaceBelowFps(FpsOverlay.Enabled);
        }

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

        /// DebugHub.Update gọi mỗi frame.
        internal static void Tick()
        {
            if (instance == null || !instance.safe.Shown()) return;
            instance.Update();
        }

        private void Update()
        {
            var area = HubScreen.SafeArea;
            if (area != appliedSafe) ApplySafeArea(area);
            if (FpsOverlay.Enabled != fpsAbove) PlaceBelowFps(!fpsAbove);

            var last = LogRecorder.LastSeq;
            if (last == shownSeq) return;
            shownSeq = last;
            buffer.Clear();
            // Lấy dư: log native xen giữa bị bỏ khi format.
            LogRecorder.CopySince(last - LINES * 8, buffer);
            unity.Clear();
            for (var i = buffer.Count - 1; i >= 0 && unity.Count < LINES; i--)
            {
                if (buffer[i].Source == LogSource.Unity) unity.Insert(0, buffer[i]);
            }
            var lines = Lines(unity);
            for (var i = 0; i < labels.Length; i++)
            {
                var shown = i < lines.Count;
                if (shown) labels[i].text = lines[i];
                labels[i].Show(shown);
            }
            box.Show(lines.Count > 0);
        }

        /// Ô FPS bật thì ô log đứng dưới nó, tắt thì sát mép trên.
        private void PlaceBelowFps(bool fps)
        {
            fpsAbove = fps;
            box.style.marginTop = fps ? BELOW_FPS : TOP;
        }

        private void ApplySafeArea(Rect area)
        {
            appliedSafe = area;
            HubScreen.Inset(safe, area);
        }
    }
}
