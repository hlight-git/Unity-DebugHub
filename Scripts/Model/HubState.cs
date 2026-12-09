using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Trạng thái trong RAM của hub ngoài registry và bộ ghi log: bản đọc sẵn của mọi cài đặt lưu theo máy (ghim, Gần đây, đối số lần
    /// trước, mục thu gọn, nhóm mở, nấc ngăn kéo, mật độ, cỡ chữ, dòng kết quả, dock ghim) và model của trang Log.
    ///
    /// Các lớp tĩnh (<see cref="Pins"/>, <see cref="Recents"/>, <see cref="HubSheet"/>…) vẫn là API — chúng chỉ đọc / ghi phần của mình ở
    /// <see cref="Current"/>. Một chỗ giữ, một chỗ xoá: vào Play khi tắt domain reload thì <see cref="Reset"/> thay cả bộ; test thay bản
    /// cài đặt bằng <see cref="ReloadPrefs"/> thay vì nhớ gọi Unload của từng kho. Kho mới: thêm trường vào <see cref="Prefs"/>.
    ///
    /// Không thuộc về đây: <see cref="DebugRegistry"/> (game đăng ký từ mọi nơi, trước cả khi có hub) và LogRecorder (thread nền ghi
    /// từ lúc khởi động) — hai cái đó toàn cục thật.
    internal sealed class HubState
    {
        internal static HubState Current { get; private set; } = new();

        /// Bản đọc sẵn của cài đặt lưu theo máy. Thay bản mới = lần hỏi sau mỗi kho đọc lại HubStore.
        internal Prefs Saved { get; private set; } = new();

        /// Model của trang Log: sống suốt phiên, nên lọc / gộp / xoá giữ nguyên qua các lần mở.
        internal LogModel Log { get; set; } = new();

        /// Chip Giá trị / Method chọn gần nhất ở trang member (NodeRenderer.MemberView): trang member mới mở theo nó. Theo phiên, không lưu.
        internal NodeRenderer.MemberKind MemberKind { get; set; } = NodeRenderer.MemberKind.Values;

        /// Bỏ hết trạng thái (vào Play, kể cả khi tắt domain reload).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset() => Current = new HubState();

        /// Quên mọi cài đặt đã đọc: lần hỏi sau đọc lại HubStore. Model log giữ nguyên.
        internal static void ReloadPrefs() => Current.Saved = new Prefs();

        internal sealed class Prefs
        {
            internal readonly Pins.State pins = new();
            internal readonly Recents.State recents = new();
            internal readonly LastArgs.State lastArgs = new();
            internal readonly CollapsedSections.State collapsed = new();
            internal readonly OpenGroup.State openGroup = new();
            internal readonly ResultLine.State resultLine = new();
            internal readonly HubSheet.State sheet = new();
            internal readonly HubDensity.State density = new();
            internal readonly HubScale.State scale = new();
            internal readonly PinDock.State dock = new();
        }
    }
}
