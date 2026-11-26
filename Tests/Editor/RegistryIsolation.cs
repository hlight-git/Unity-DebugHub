using System.Collections.Generic;
using NUnit.Framework;

namespace Hlight.Debug.Hub.Tests
{
    /// Cả assembly test chạy trên registry rỗng: node game đăng ký lúc Play (còn lại khi project tắt domain reload) được cất
    /// trước test đầu tiên và trả lại sau test cuối. Không có bước này, trang Lệnh trong test vẽ cả cheat của game và gọi
    /// getter của chúng ngoài Play mode (vd. getter tạo object DontDestroyOnLoad → exception làm đỏ test).
    [SetUpFixture]
    public class RegistryIsolation
    {
        private List<DebugRegistry.Entry> saved;

        [OneTimeSetUp]
        public void StashGameNodes() => saved = DebugRegistry.StashEntries();

        [OneTimeTearDown]
        public void RestoreGameNodes() => DebugRegistry.RestoreEntries(saved);
    }
}
