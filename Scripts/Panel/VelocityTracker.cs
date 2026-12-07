using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Vận tốc con trỏ lúc nhấc tay: lấy mẫu vị trí theo giờ thật, vận tốc = quãng đi trong <see cref="WINDOW"/> giây cuối. Ngón dừng
    /// lại trước khi nhấc (quá cửa sổ không có mẫu mới) thì vận tốc 0 — thả chậm là thả tại chỗ, không văng.
    internal sealed class VelocityTracker
    {
        internal const float WINDOW = 0.1f;
        private const int COUNT = 16;

        private readonly Vector2[] positions = new Vector2[COUNT];
        private readonly float[] times = new float[COUNT];
        private int head;
        private int fill;

        internal void Reset() => fill = 0;

        internal void Sample(Vector2 point, float time)
        {
            head = (head + 1) % COUNT;
            positions[head] = point;
            times[head] = time;
            fill = Mathf.Min(fill + 1, COUNT);
        }

        /// Vận tốc tới <paramref name="point"/> lúc <paramref name="now"/> (đơn vị của điểm / giây).
        internal Vector2 VelocityAt(Vector2 point, float now)
        {
            var fromPosition = point;
            var fromTime = now;
            for (var i = 0; i < fill; i++)
            {
                var index = (head - i + COUNT) % COUNT;
                fromPosition = positions[index];
                fromTime = times[index];
                if (now - fromTime >= WINDOW) break;
            }
            var elapsed = now - fromTime;
            return elapsed > 1e-3f ? (point - fromPosition) / elapsed : Vector2.zero;
        }
    }
}
