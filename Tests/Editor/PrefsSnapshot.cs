using System.Collections.Generic;

namespace Hlight.Debug.Hub.Tests
{
    /// Giữ PlayerPrefs của máy dev qua test: chụp các khoá (chuỗi) lúc SetUp, trả lại đúng như cũ lúc TearDown — kể cả
    /// "chưa có khoá". Gần đây có cache trong RAM nên trả xong thì bỏ cache.
    internal sealed class PrefsSnapshot
    {
        private const string NOT_A_STRING = "not a string";

        /// Kiểu của giá trị đã chụp: PlayerPrefs không nói kiểu, đọc sai kiểu thì trả giá trị mặc định. Cờ của dock ghim là int.
        private enum Kind { Missing, Text, Integer, Real }

        private readonly List<(string Key, Kind Kind, string Text, int Integer, float Real)> saved = new();

        public PrefsSnapshot(params string[] keys)
        {
            foreach (var key in keys)
            {
                var kind = Kind.Missing;
                var text = HubStore.GetString(key, NOT_A_STRING);
                var integer = 0;
                var real = 0f;
                if (!HubStore.HasKey(key)) kind = Kind.Missing;
                else if (text != NOT_A_STRING) kind = Kind.Text;
                else if ((integer = HubStore.GetInt(key, int.MinValue)) != int.MinValue) kind = Kind.Integer;
                else
                {
                    kind = Kind.Real;
                    real = HubStore.GetFloat(key);
                }
                saved.Add((key, kind, text, integer, real));
            }
        }

        /// Xoá hết các khoá đã chụp: test bắt đầu từ máy sạch.
        public PrefsSnapshot Clear()
        {
            foreach (var item in saved) HubStore.DeleteKey(item.Key);
            UnloadCaches();
            return this;
        }

        public void Restore()
        {
            foreach (var (key, kind, text, integer, real) in saved)
            {
                switch (kind)
                {
                    case Kind.Text: HubStore.SetString(key, text); break;
                    case Kind.Integer: HubStore.SetInt(key, integer); break;
                    case Kind.Real: HubStore.SetFloat(key, real); break;
                    default: HubStore.DeleteKey(key); break;
                }
            }
            UnloadCaches();
        }

        /// Bản đọc sẵn trong RAM của các kho có cache: lần hỏi sau đọc lại PlayerPrefs.
        private static void UnloadCaches()
        {
            Recents.Unload();
            LastArgs.Unload();
            Pins.Unload();
            PinDock.Unload();
            HubDensity.Unload();
            ResultLine.Unload();
            HubSheet.Unload();
            // Panel dựng cho test chạy theo luật Toàn màn (lệnh đóng panel, phím dòng); test của ngăn kéo tự Unload để lấy mặc định.
            HubSheet.Assume(DebugHubSheet.Full);
            CollapsedSections.Unload();
            OpenGroup.Unload();
        }

        /// Các khoá trang Lệnh ghi: Gần đây (và khoá cũ của nút repeat), mục thu gọn, nhóm yêu thích, đối số lần chạy trước của row
        /// inline, bộ ghim, hai cờ của dock ghim, chế độ dòng kết quả, nấc và phía của ngăn kéo.
        public static PrefsSnapshot CommandPage() => new PrefsSnapshot(Recents.KEY, Recents.LEGACY_KEY,
            CollapsedSections.KEY, "DebugHub.CommandCategoryFavorites", LastArgs.KEY, Pins.KEY, Pins.SET_KEY, PinDock.ENABLED_KEY,
            PinDock.COLLAPSED_KEY, ResultLine.KEY, OpenGroup.KEY, HubSheet.KEY, HubSheet.FLIP_PORTRAIT_KEY, HubSheet.FLIP_LANDSCAPE_KEY).Clear();
    }
}
