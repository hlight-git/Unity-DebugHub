using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Công tắc trên chip của dock ghim: rãnh bo tròn hai đầu + núm tròn, vẽ bằng lưới đỉnh (không sprite) nên tròn đều ở mọi
    /// cỡ canvas, cả Gọn lẫn Thoáng. Bật: rãnh màu accent, núm bên phải; tắt: rãnh xám, núm bên trái.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ChipSwitch : MaskableGraphic
    {
        private const int SEGMENTS = 20;

        /// Núm nhỏ hơn rãnh chừng này (tỉ lệ chiều cao) mỗi phía.
        private const float KNOB_INSET = 0.12f;

        internal static readonly Color TrackOff = new(0.25f, 0.30f, 0.38f);
        private static readonly Color Knob = new(0.95f, 0.96f, 0.98f);

        private bool on;

        internal bool On
        {
            get => on;
            set
            {
                if (on == value) return;
                on = value;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            if (rect.width <= 0f || rect.height <= 0f) return;
            var radius = Mathf.Min(rect.height, rect.width) * 0.5f;
            var y = rect.center.y;
            var left = new Vector2(rect.xMin + radius, y);
            var right = new Vector2(rect.xMax - radius, y);
            var track = on ? DebugHubPanel.Accent : TrackOff;

            // Rãnh: thân chữ nhật giữa hai tâm + hai nửa tròn.
            Quad(mesh, new Vector2(left.x, y - radius), new Vector2(right.x, y + radius), track);
            Disc(mesh, left, radius, track);
            Disc(mesh, right, radius, track);

            var knob = radius * (1f - KNOB_INSET * 2f);
            Disc(mesh, on ? right : left, knob, Knob);
        }

        private static void Quad(VertexHelper mesh, Vector2 min, Vector2 max, Color color)
        {
            if (max.x <= min.x) return;
            var start = mesh.currentVertCount;
            mesh.AddVert(new Vector3(min.x, min.y), color, Vector2.zero);
            mesh.AddVert(new Vector3(min.x, max.y), color, Vector2.zero);
            mesh.AddVert(new Vector3(max.x, max.y), color, Vector2.zero);
            mesh.AddVert(new Vector3(max.x, min.y), color, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }

        private static void Disc(VertexHelper mesh, Vector2 center, float radius, Color color)
        {
            var first = mesh.currentVertCount;
            mesh.AddVert(center, color, Vector2.zero);
            for (var i = 0; i <= SEGMENTS; i++)
            {
                var angle = i * Mathf.PI * 2f / SEGMENTS;
                mesh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, color, Vector2.zero);
                if (i > 0) mesh.AddTriangle(first, first + i, first + i + 1);
            }
        }
    }
}
