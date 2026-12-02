using NUnit.Framework;

namespace Hlight.Debug.Hub.Tests
{
    /// Cửa ghi PlayerPrefs của hub. Test khác bật Deferred nên không bao giờ đi qua nhánh ghi thật — chỗ đó từng tự gọi lại chính nó
    /// (tràn stack ở mọi lần đổi cài đặt trên máy thật).
    public class HubPrefsTests
    {
        [Test]
        public void Save_WhenNotDeferred_WritesWithoutRecursing()
        {
            var was = HubPrefs.Deferred;
            HubPrefs.Deferred = false;
            try
            {
                Assert.DoesNotThrow(HubPrefs.Save);
            }
            finally
            {
                HubPrefs.Deferred = was;
            }
        }
    }
}
