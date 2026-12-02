using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Mọi cây UI của hub: ảnh chụp cho báo lỗi ẩn chúng trong một frame để ảnh là màn game sạch. Bản uGUI tắt từng Canvas (prefab,
    /// dock ghim, ô FPS, ô log nổi); bản UI Toolkit chỉ có một UIDocument (HubDocument) chứa mọi lớp — panel, bảng lệnh, bong bóng,
    /// dòng kết quả, dock, ô FPS, ô log nổi — nên ẩn gốc của nó (display: none) là đủ. HubDocument tự đăng ký lúc dựng lớp đầu tiên
    /// (máy chưa mở khoá không có gì); cái đã huỷ tự rụng.
    internal static class HubCanvases
    {
        private static readonly List<HubDocument> documents = new();

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => documents.Clear();

        internal static void Add(HubDocument document)
        {
            if (document && !documents.Contains(document)) documents.Add(document);
        }

        /// Ẩn gốc của mọi HubDocument đang hiện; trả đúng những gốc vừa ẩn để <see cref="Restore"/> chỉ hiện lại chúng (gốc đã ẩn từ
        /// trước — ví dụ game tự ẩn — giữ nguyên).
        internal static List<VisualElement> HideAll()
        {
            documents.RemoveAll(document => !document);
            var hidden = new List<VisualElement>();
            foreach (var document in documents)
            {
                var root = document.Root;
                if (root == null || !root.Shown()) continue;
                root.style.display = DisplayStyle.None;
                hidden.Add(root);
            }
            return hidden;
        }

        internal static void Restore(List<VisualElement> hidden)
        {
            if (hidden == null) return;
            foreach (var root in hidden) root.style.display = StyleKeyword.Null;
        }
    }
}
