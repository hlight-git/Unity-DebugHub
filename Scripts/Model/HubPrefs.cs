using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Một cửa cho mọi lần ghi PlayerPrefs xuống đĩa của hub: ghi ngay sau mỗi thay đổi (vuốt tắt app trên Android không có
    /// OnApplicationQuit để Unity tự ghi). Test bật <see cref="Deferred"/> để khỏi ghi đĩa (registry của máy dev) sau từng thao tác.
    internal static class HubPrefs
    {
        /// Bỏ qua <see cref="Save"/>: giá trị vẫn nằm trong PlayerPrefs (đọc lại được), chỉ không ép ghi xuống đĩa. Chỉ test bật.
        internal static bool Deferred { get; set; }

        internal static void Save()
        {
            if (!Deferred) PlayerPrefs.Save();
        }
    }
}
