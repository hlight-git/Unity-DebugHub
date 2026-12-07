using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Trang demo widget theo từng bậc (spec ⑥): `hub.demo.widgets`, chỉ Editor / Development build. Viết như code của
    /// project — chỉ API public — để đọc là thấy mỗi bậc tốn bao nhiêu dòng. Dữ liệu giả lập chạy theo "Tốc độ giả lập".
    /// ponytail: bản để xem — user xem rồi chọn giữ làm ví dụ mẫu hay bỏ.
    internal static class WidgetDemo
    {
        private enum Quality { Low, Medium, High }

        /// Bậc 2: kiểu riêng của demo. Đăng ký kiểu có sẵn (Vector2Int…) là đổi mọi chỗ trong game — Register là toàn cục.
        private readonly struct Health
        {
            public readonly int Current;
            public readonly int Max;

            public Health(int current, int max)
            {
                Current = current;
                Max = max;
            }
        }

        private static readonly string[] Sizes = { "S", "M", "L", "XL", "XXL" };
        private static readonly List<(string label, float value)> sizeCounts = new();
        private static readonly Color[] Swatches =
        {
            new(0.35f, 0.75f, 0.95f), new(0.60f, 0.87f, 0.83f), new(0.55f, 0.85f, 0.45f), new(0.91f, 0.69f, 0.29f),
            new(0.90f, 0.28f, 0.30f), new(0.80f, 0.45f, 0.90f), new(0.95f, 0.95f, 0.95f), new(0.25f, 0.30f, 0.40f),
        };
        private static readonly float[] Speeds = { 0.5f, 1f, 2f };

        private static float speed = 1f;
        private static Color tint = Swatches[0];
        private static bool online = true;
        private static Quality quality = Quality.Medium;

        /// Thời gian giả lập: tiến theo `speed`, chỉ khi trang đang mở (Children gọi mỗi nhịp Live).
        private static float clock;
        private static float lastReal;

        internal static void Register(MonoBehaviour owner)
        {
            if (!UnityEngine.Debug.isDebugBuild) return;
            DebugHub.Register<Health>(node =>
                new ProgressWidget(() =>
                {
                    var health = (Health)node.Get();
                    return (health.Current, health.Max);
                }));
            // Demo cho người viết cheat (xem widget mỗi bậc trông ra sao), không phải lệnh của game: theo UX bus-go, lệnh của chính hub
            // nằm trong nhóm Hệ thống cuối trang Lệnh, không chen vào nhóm của game (trước đây hiện thành nhóm `demo` ở gốc). Hiếm
            // dùng: khối Nâng cao của Hệ thống. Path giữ nguyên — bảng lệnh / Execute vẫn tìm được `hub.demo.widgets`.
            var folder = DebugHub.AddFolder(owner, "hub.demo.widgets", "Widget theo từng bậc (chỉ Editor / Development).", Page,
                live: true);
            if (folder == null) return;
            folder.system = true;
            folder.Advanced().Label = "Demo widget";
        }

        private static IEnumerable<DebugNode> Page()
        {
            var now = Time.unscaledTime;
            // Mở lại trang sau lâu không nhảy cóc.
            clock += Mathf.Min(now - lastReal, 0.5f) * speed;
            lastReal = now;

            yield return Node.Section("Bậc 0 — không viết gì: hub chọn row theo kiểu", new DebugNode[]
            {
                Node.Value("Màu", () => tint, value => tint = value),
                Node.Value("Online", () => online, value => online = value),
                Node.Value("Chất lượng", () => quality, value => quality = value),
            });

            yield return Node.Section("Bậc 1 — widget dựng sẵn, mỗi cái một dòng", new DebugNode[]
            {
                Node.Status("Máy chủ", () => !online ? Status.Off("tắt (gạt Online)")
                    : Mathf.Repeat(clock, 6f) < 4f ? Status.Good("đã kết nối") : Status.Warn("đang thử lại")),
                Node.Progress("Tải asset", () => (Mathf.Floor(Mathf.Repeat(clock * 12f, 101f)), 100f)),
                Node.Bars("Quả theo cỡ", SizeCounts),
                Node.Slider("Tốc độ giả lập", () => speed, value => speed = value, 0f, 4f,
                    "Kéo để các widget khác chạy nhanh / chậm."),
            });

            yield return Node.Section("Bậc 2 — Register<T>: kiểu riêng hiện thành thanh", new DebugNode[]
            {
                Node.Value("Máu (Health)", () => new Health(Mathf.RoundToInt(50f + 45f * Mathf.Sin(clock)), 100)),
            });

            yield return Node.Section("Bậc 3 — tự dựng", new DebugNode[]
            {
                Node.Widget("FPS", () => new FpsGraph(), "Lớp con DebugWidget, tự vẽ bằng Painter2D."),
                Node.Custom("Tốc độ", SpeedButtons, HighlightSpeed),
                Node.Custom("Bảng màu", ColorGrid, block: true, description: "Chạm một ô: ô Màu ở bậc 0 đổi theo."),
            });
        }

        private static IReadOnlyList<(string label, float value)> SizeCounts()
        {
            sizeCounts.Clear();
            for (var i = 0; i < Sizes.Length; i++)
                sizeCounts.Add((Sizes[i], Mathf.Round(12f + 9f * Mathf.Sin(clock * 0.8f + i * 1.3f))));
            return sizeCounts;
        }

        #region Bậc 3 — Node.Custom: hai lambda, không cần lớp

        private static VisualElement SpeedButtons()
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            foreach (var value in Speeds)
            {
                var button = new Button(() => speed = value) { text = $"{value}×", userData = value };
                button.style.width = 100;
                button.style.height = 88;
                button.style.marginLeft = 10;
                button.style.fontSize = 42;
                button.style.borderTopLeftRadius = button.style.borderTopRightRadius =
                    button.style.borderBottomLeftRadius = button.style.borderBottomRightRadius = 20;
                row.Add(button);
            }
            return row;
        }

        /// Update đọc `speed` sống (static), không bắt giá trị lúc dựng: widget của project giữ factory của lượt đầu.
        private static void HighlightSpeed(VisualElement row)
        {
            foreach (var child in row.Children())
            {
                var active = Mathf.Approximately((float)child.userData, speed);
                child.style.backgroundColor = active ? new Color(0.6f, 0.87f, 0.83f) : new Color(0.07f, 0.11f, 0.17f);
                child.style.color = active ? new Color(0.07f, 0.11f, 0.17f) : new Color(0.84f, 0.88f, 0.94f);
            }
        }

        private static VisualElement ColorGrid()
        {
            var grid = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            foreach (var color in Swatches)
            {
                var swatch = new Button(() => tint = color);
                swatch.style.width = 112;
                swatch.style.height = 112;
                swatch.style.marginRight = 16;
                swatch.style.marginBottom = 16;
                swatch.style.backgroundColor = color;
                swatch.style.borderTopLeftRadius = swatch.style.borderTopRightRadius =
                    swatch.style.borderBottomLeftRadius = swatch.style.borderBottomRightRadius = 24;
                grid.Add(swatch);
            }
            return grid;
        }

        #endregion

        /// Bậc 3 — lớp con DebugWidget: đường FPS 3 giây gần nhất. Tự hẹn nhịp 50 ms (nhịp Live 0.25 s quá thưa cho đồ thị),
        /// vẽ bằng Painter2D, màu nét lấy theo chữ của hub (kế thừa từ ô widget) nên đổi theme là đổi theo.
        private sealed class FpsGraph : DebugWidget
        {
            private const int Capacity = 60;
            private const float Ceiling = 120f;

            private readonly float[] samples = new float[Capacity];
            private int head;
            private int count;
            private VisualElement graph;
            private Label text;

            public override WidgetLayout Layout => WidgetLayout.Block;

            public override VisualElement Create()
            {
                var root = new VisualElement();
                text = new Label { enableRichText = false };
                root.Add(text);
                graph = new VisualElement { style = { height = 180, marginTop = 8 } };
                graph.generateVisualContent += Draw;
                root.Add(graph);
                graph.schedule.Execute(Sample).Every(50);
                return root;
            }

            private void Sample()
            {
                var dt = Time.unscaledDeltaTime;
                samples[head] = dt > 0f ? 1f / dt : 0f;
                head = (head + 1) % Capacity;
                count = Mathf.Min(count + 1, Capacity);
                text.text = $"{samples[(head + Capacity - 1) % Capacity]:0} fps";
                graph.MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext context)
            {
                var rect = graph.contentRect;
                if (count < 2 || rect.width <= 0f) return;
                var painter = context.painter2D;
                painter.lineWidth = 4f;
                painter.strokeColor = graph.resolvedStyle.color;
                painter.BeginPath();
                for (var i = 0; i < count; i++)
                {
                    var sample = samples[(head - count + i + Capacity) % Capacity];
                    var point = new Vector2(rect.width * i / (Capacity - 1),
                        rect.height * (1f - Mathf.Clamp01(sample / Ceiling)));
                    if (i == 0) painter.MoveTo(point);
                    else painter.LineTo(point);
                }
                painter.Stroke();
            }
        }
    }
}
