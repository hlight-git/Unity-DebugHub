using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Icon vector nhỏ: nét đều ở mọi tỉ lệ, không cần glyph hay texture. Màu = `color` của element (USS, hoặc gán
    /// thẳng). Hình do <see cref="Parts"/> mô tả trong ô [-0.5, 0.5], y hướng lên — nguyên toạ độ của bản uGUI.
    public sealed class DebugHubIcon : VisualElement
    {
        public enum Symbol
        {
            Search, Tools, Close, Star, Disc, Replay, StarFilled, Log, More, Info, Warning, Error, Collapse, Down, Check,
            Play, Trash, Folder, Prompt, Cube, Compass, Help, Back,
        }

        /// Bản uGUI vẽ nét dày 2 × 0.032 cạnh ô.
        private const float STROKE = 0.064f;

        private static readonly Dictionary<Symbol, List<Part>> Cache = new();
        private Symbol shape;

        public DebugHubIcon(Symbol symbol)
        {
            shape = symbol;
            AddToClassList("icon");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public Symbol symbol
        {
            get => shape;
            set
            {
                if (shape == value) return;
                shape = value;
                MarkDirtyRepaint();
            }
        }

        /// Gán tại chỗ (sao yêu thích, màu do trang truyền vào); không gán thì theo USS.
        public Color color
        {
            get => resolvedStyle.color;
            set
            {
                style.color = value;
                MarkDirtyRepaint();
            }
        }

        /// Một nét (Filled = false) hoặc một mảng tô (Filled = true); Closed nối điểm cuối về điểm đầu.
        internal readonly struct Part
        {
            public readonly Vector2[] Points;
            public readonly bool Filled;
            public readonly bool Closed;

            public Part(Vector2[] points, bool filled, bool closed)
            {
                Points = points;
                Filled = filled;
                Closed = closed;
            }
        }

        internal static List<Part> Parts(Symbol symbol)
        {
            if (Cache.TryGetValue(symbol, out var cached)) return cached;
            var parts = new List<Part>();
            void Line(Vector2 a, Vector2 b) => parts.Add(new Part(new[] { a, b }, false, false));
            void Path(bool closed, params Vector2[] points) => parts.Add(new Part(points, false, closed));
            void Ring(Vector2 center, float radius) => parts.Add(new Part(Circle(center, radius, 24), false, true));
            void Disc(Vector2 center, float radius) => parts.Add(new Part(Circle(center, radius, 32), true, true));

            switch (symbol)
            {
                case Symbol.Search:
                    Ring(new Vector2(-0.10f, 0.10f), 0.28f);
                    Line(new Vector2(0.10f, -0.10f), new Vector2(0.38f, -0.38f));
                    break;
                case Symbol.Tools:
                    for (var i = 0; i < 3; i++)
                    {
                        var y = 0.28f - i * 0.28f;
                        var x = i == 1 ? 0.16f : -0.14f;
                        Line(new Vector2(-0.4f, y), new Vector2(x - 0.09f, y));
                        Line(new Vector2(x + 0.09f, y), new Vector2(0.4f, y));
                        Ring(new Vector2(x, y), 0.09f);
                    }
                    break;
                case Symbol.Close:
                    Line(new Vector2(-0.28f, -0.28f), new Vector2(0.28f, 0.28f));
                    Line(new Vector2(-0.28f, 0.28f), new Vector2(0.28f, -0.28f));
                    break;
                case Symbol.Star:
                case Symbol.StarFilled:
                    var star = new Vector2[10];
                    for (var i = 0; i < star.Length; i++)
                    {
                        var angle = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                        star[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (i % 2 == 0 ? 0.38f : 0.17f);
                    }
                    parts.Add(new Part(star, symbol == Symbol.StarFilled, true));
                    break;
                case Symbol.Replay:
                    // Mũi tên vòng hở. Hình vẽ, không phải glyph: font mobile bị strip thì glyph thành ô vuông.
                    const int segments = 20;
                    const float start = 0.35f;
                    const float sweep = 4.75f;
                    var arc = new Vector2[segments + 1];
                    for (var i = 0; i <= segments; i++)
                    {
                        var angle = start + sweep * i / segments;
                        arc[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.31f;
                    }
                    Path(false, arc);
                    var tip = arc[segments];
                    Line(tip, tip + new Vector2(-0.19f, 0.02f));
                    Line(tip, tip + new Vector2(-0.04f, 0.19f));
                    break;
                case Symbol.Log:
                    for (var i = 0; i < 3; i++)
                    {
                        var y = 0.24f - i * 0.24f;
                        Disc(new Vector2(-0.30f, y), 0.05f);
                        Line(new Vector2(-0.14f, y), new Vector2(0.36f, y));
                    }
                    break;
                case Symbol.More:
                    for (var i = -1; i <= 1; i++) Disc(new Vector2(i * 0.26f, 0f), 0.06f);
                    break;
                case Symbol.Check:
                    Path(false, new Vector2(-0.30f, 0.02f), new Vector2(-0.08f, -0.22f), new Vector2(0.34f, 0.26f));
                    break;
                case Symbol.Info:
                    Disc(Vector2.zero, 0.16f);
                    break;
                case Symbol.Warning:
                    Path(true, new Vector2(0f, 0.36f), new Vector2(0.38f, -0.30f), new Vector2(-0.38f, -0.30f));
                    Line(new Vector2(0f, 0.12f), new Vector2(0f, -0.08f));
                    Disc(new Vector2(0f, -0.19f), 0.035f);
                    break;
                case Symbol.Error:
                    Ring(Vector2.zero, 0.36f);
                    Line(new Vector2(-0.14f, -0.14f), new Vector2(0.14f, 0.14f));
                    Line(new Vector2(-0.14f, 0.14f), new Vector2(0.14f, -0.14f));
                    break;
                case Symbol.Collapse:
                    // Hai tấm chồng nhau: tấm trước đủ bốn cạnh, tấm sau chỉ lộ góc trên-phải.
                    Path(true, new Vector2(-0.34f, -0.34f), new Vector2(0.14f, -0.34f), new Vector2(0.14f, 0.10f),
                        new Vector2(-0.34f, 0.10f));
                    Path(false, new Vector2(-0.18f, 0.10f), new Vector2(-0.18f, 0.26f), new Vector2(0.30f, 0.26f),
                        new Vector2(0.30f, -0.18f), new Vector2(0.14f, -0.18f));
                    break;
                case Symbol.Down:
                    Line(new Vector2(0f, 0.32f), new Vector2(0f, -0.30f));
                    Line(new Vector2(-0.22f, -0.08f), new Vector2(0f, -0.30f));
                    Line(new Vector2(0.22f, -0.08f), new Vector2(0f, -0.30f));
                    break;
                case Symbol.Play:
                    // Tam giác đặc lệch phải một chút: trọng tâm thị giác vào giữa ô.
                    parts.Add(new Part(new[] { new Vector2(-0.20f, 0.32f), new Vector2(0.34f, 0f), new Vector2(-0.20f, -0.32f) },
                        true, true));
                    break;
                case Symbol.Trash:
                    Line(new Vector2(-0.36f, 0.22f), new Vector2(0.36f, 0.22f));
                    Path(false, new Vector2(-0.12f, 0.22f), new Vector2(-0.12f, 0.34f), new Vector2(0.12f, 0.34f),
                        new Vector2(0.12f, 0.22f));
                    Path(false, new Vector2(-0.26f, 0.22f), new Vector2(-0.20f, -0.36f), new Vector2(0.20f, -0.36f),
                        new Vector2(0.26f, 0.22f));
                    break;
                case Symbol.Folder:
                    Path(true, new Vector2(-0.40f, -0.30f), new Vector2(0.40f, -0.30f), new Vector2(0.40f, 0.18f),
                        new Vector2(0.02f, 0.18f), new Vector2(-0.08f, 0.30f), new Vector2(-0.40f, 0.30f));
                    break;
                case Symbol.Back:
                    Path(false, new Vector2(0.12f, 0.30f), new Vector2(-0.18f, 0f), new Vector2(0.12f, -0.30f));
                    break;
                case Symbol.Prompt:
                    Path(false, new Vector2(-0.36f, 0.22f), new Vector2(-0.08f, 0f), new Vector2(-0.36f, -0.22f));
                    Line(new Vector2(0.02f, -0.26f), new Vector2(0.38f, -0.26f));
                    break;
                case Symbol.Cube:
                    Path(true, new Vector2(0f, 0.40f), new Vector2(0.36f, 0.20f), new Vector2(0.36f, -0.20f),
                        new Vector2(0f, -0.40f), new Vector2(-0.36f, -0.20f), new Vector2(-0.36f, 0.20f));
                    Path(false, new Vector2(-0.36f, 0.20f), new Vector2(0f, 0f), new Vector2(0.36f, 0.20f));
                    Line(new Vector2(0f, 0f), new Vector2(0f, -0.40f));
                    break;
                case Symbol.Compass:
                    Ring(Vector2.zero, 0.38f);
                    parts.Add(new Part(new[] { new Vector2(0.17f, 0.17f), new Vector2(0.06f, -0.06f), new Vector2(-0.17f, -0.17f),
                        new Vector2(-0.06f, 0.06f) }, true, true));
                    break;
                case Symbol.Help:
                    // Dấu hỏi vẽ bằng nét: font của game có thể không có glyph `?` đẹp ở cỡ icon.
                    const int hook = 14;
                    var curve = new Vector2[hook + 2];
                    for (var i = 0; i <= hook; i++)
                    {
                        var angle = Mathf.PI * 1.05f - i * (Mathf.PI * 1.45f) / hook;
                        curve[i] = new Vector2(0f, 0.16f) + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.20f;
                    }
                    curve[hook + 1] = new Vector2(0f, -0.12f);
                    Path(false, curve);
                    Disc(new Vector2(0f, -0.30f), 0.045f);
                    break;
                default:
                    Disc(Vector2.zero, 0.48f);
                    break;
            }
            Cache[symbol] = parts;
            return parts;
        }

        private static Vector2[] Circle(Vector2 center, float radius, int segments)
        {
            var points = new Vector2[segments];
            for (var i = 0; i < segments; i++)
            {
                var angle = i * Mathf.PI * 2f / segments;
                points[i] = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }
            return points;
        }

        private void Draw(MeshGenerationContext context)
        {
            var rect = contentRect;
            var scale = Mathf.Min(rect.width, rect.height);
            if (!(scale > 0f)) return;
            var painter = context.painter2D;
            painter.strokeColor = resolvedStyle.color;
            painter.fillColor = resolvedStyle.color;
            painter.lineWidth = STROKE * scale;
            painter.lineCap = LineCap.Butt;
            painter.lineJoin = LineJoin.Miter;
            foreach (var part in Parts(shape))
            {
                painter.BeginPath();
                painter.MoveTo(Map(part.Points[0]));
                for (var i = 1; i < part.Points.Length; i++) painter.LineTo(Map(part.Points[i]));
                if (part.Closed) painter.ClosePath();
                if (part.Filled) painter.Fill();
                else painter.Stroke();
            }

            Vector2 Map(Vector2 point) => rect.center + new Vector2(point.x, -point.y) * scale;
        }
    }
}
