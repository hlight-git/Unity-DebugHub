using System;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// "Giữ mở khi chơi": panel hạ xuống đáy vùng an toàn, cao <see cref="HEIGHT_FRACTION"/> vùng đó, bỏ nền tối và không đóng khi chạm
    /// ra ngoài — nửa trên vẫn chơi được trong lúc chỉnh lệnh. `×` / phím backquote vẫn đóng; Esc lùi trang / đóng ô tìm trước, tới gốc
    /// tab mới đóng. Lệnh `DismissMode.ClosePanel` coi như Stay (CommandsPage.RunNow). Phím dòng chỉ ăn khi bàn phím thuộc panel
    /// (<see cref="DebugHubPanel.Engaged"/>). Tắt = như cũ (giữa màn hình, nền tối).
    ///
    /// Lưu PlayerPrefs `DebugHub.KeepOpen` (1 / 0), đọc lần đầu có người hỏi — máy chưa mở khoá không đọc gì.
    internal static class HubKeepOpen
    {
        internal const string KEY = "DebugHub.KeepOpen";

        /// Chiều cao của window khi giữ mở, tỉ lệ theo chiều cao vùng an toàn. Cố định (không co theo nội dung) để panel không nhảy khi đổi trang.
        internal const float HEIGHT_FRACTION = 0.52f;

        private static bool? saved;

        /// Bắn sau khi giá trị đổi (không bắn khi gán lại đúng giá trị đang dùng). DebugHub nghe để dựng lại panel đang mở.
        internal static event Action Changed;

        internal static bool On
        {
            get => saved ??= PlayerPrefs.GetInt(KEY, 0) == 1;
            set
            {
                if (On == value) return;
                saved = value;
                PlayerPrefs.SetInt(KEY, value ? 1 : 0);
                HubPrefs.Save();
                Changed?.Invoke();
            }
        }

        /// Quên bản đã đọc: lần hỏi kế tiếp đọc lại PlayerPrefs. Cho test.
        internal static void Unload() => saved = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Unload();
            Changed = null;
        }
    }

    /// Clipboard của hub, qua một cửa để test thay được (`GUIUtility.systemCopyBuffer` trong EditMode là clipboard thật của máy dev).
    internal static class HubClipboard
    {
        private static Func<string> read = () => GUIUtility.systemCopyBuffer;
        private static Action<string> write = text => GUIUtility.systemCopyBuffer = text;

        internal static string Text
        {
            get => read();
            set => write(value);
        }

        /// Test: thay clipboard bằng hai hàm của mình. Gọi <see cref="Reset"/> lúc TearDown.
        internal static void Use(Func<string> getter, Action<string> setter)
        {
            read = getter;
            write = setter;
        }

        internal static void Reset()
        {
            read = () => GUIUtility.systemCopyBuffer;
            write = text => GUIUtility.systemCopyBuffer = text;
        }
    }
}
