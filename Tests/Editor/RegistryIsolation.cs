using System.Collections.Generic;
using NUnit.Framework;

namespace Hlight.Debug.Hub.Tests
{
    /// Cả assembly test chạy trên registry rỗng: node game đăng ký lúc Play (còn lại khi project tắt domain reload) được cất
    /// trước test đầu tiên và trả lại sau test cuối. Không có bước này, trang Lệnh trong test vẽ cả cheat của game và gọi
    /// getter của chúng ngoài Play mode (vd. getter tạo object DontDestroyOnLoad → exception làm đỏ test).
    ///
    /// Cùng lúc: PlayerPrefs không ép ghi đĩa sau từng thao tác, và trạng thái trang Lệnh của máy dev (Gần đây, ghim, nhóm mở…)
    /// được cất rồi trả lại — test chạy lệnh mà không tự chụp (nhiều test UI cũ của bản UI Toolkit) không để lại dòng Gần đây
    /// giả. Bản uGUI còn cài một font TMP cho chữ của hub trong test — bản UI Toolkit không cần: chữ dùng font của HubDocument.
    [SetUpFixture]
    public class RegistryIsolation
    {
        /// Màn tham chiếu của hub (1080 × 1920, HubScale.Reference).
        internal static readonly UnityEngine.Vector2Int SCREEN = new(1080, 1920);

        /// PanelSettings.ApplyPanelSettings (internal): panel đọc lại cỡ của targetTexture ngay, không đợi player loop.
        private static readonly System.Reflection.MethodInfo ApplyPanelSettings = typeof(UnityEngine.UIElements.PanelSettings).GetMethod(
            "ApplyPanelSettings", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        private List<DebugRegistry.Entry> saved;
        private PrefsSnapshot prefs;

        [OneTimeSetUp]
        public void StashGameNodes()
        {
            saved = DebugRegistry.StashEntries();
            // Màn cố định cho cả assembly: cỡ chữ, vùng an toàn, layout không đổi theo cỡ Game view đang mở (346×756 của Simulator
            // từng làm đỏ 7 test layout / bấm).
            HubScreen.Simulate(SCREEN);
            HubScreen.ApplySimulated = settings => ApplyPanelSettings?.Invoke(settings, null);
            HubPrefs.Deferred = true;
            prefs = PrefsSnapshot.CommandPage();
        }

        [OneTimeTearDown]
        public void RestoreGameNodes()
        {
            prefs.Restore();
            HubScreen.StopSimulating();
            HubScreen.ApplySimulated = null;
            HubPrefs.Deferred = false;
            UnityEngine.PlayerPrefs.Save();
            DebugRegistry.RestoreEntries(saved);
        }
    }
}
