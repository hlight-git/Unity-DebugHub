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
        private List<DebugRegistry.Entry> saved;
        private PrefsSnapshot prefs;

        [OneTimeSetUp]
        public void StashGameNodes()
        {
            saved = DebugRegistry.StashEntries();
            HubPrefs.Deferred = true;
            prefs = PrefsSnapshot.CommandPage();
        }

        [OneTimeTearDown]
        public void RestoreGameNodes()
        {
            prefs.Restore();
            HubPrefs.Deferred = false;
            UnityEngine.PlayerPrefs.Save();
            DebugRegistry.RestoreEntries(saved);
        }
    }
}
