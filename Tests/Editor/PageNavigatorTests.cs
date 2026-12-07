using NUnit.Framework;

namespace Hlight.Debug.Hub.Tests
{
    /// Đường đi giữa các trang, không cần panel: lưu / khôi phục từ khoá và vị trí cuộn theo tầng.
    public class PageNavigatorTests
    {
        private static DebugPage Page(string title) => new(title, _ => { });

        [Test]
        public void Pop_RestoresTheQueryAndScrollSavedOnThatLevel()
        {
            var nav = new PageNavigator();
            nav.Resume(Page("gốc"));
            nav.Query = "tìm";
            nav.Save(120f);
            nav.Push(Page("con"));
            Assert.AreEqual(string.Empty, nav.Query, "trang mới: từ khoá trống");
            Assert.AreEqual(2, nav.Depth);

            Assert.IsTrue(nav.Pop());
            Assert.AreEqual("tìm", nav.Query);
            Assert.AreEqual(120f, nav.Top.Scroll);
        }

        [Test]
        public void Save_KeepsTextStillBeingTyped_OverTheAppliedQuery()
        {
            var nav = new PageNavigator();
            nav.Resume(Page("gốc"));
            nav.Query = "cũ";
            nav.Type("đang gõ", 1f);
            nav.Save(0f);
            Assert.IsNull(nav.Pending);
            Assert.AreEqual("đang gõ", nav.Top.Query);
        }

        [Test]
        public void PopOfTheLastLevel_ReportsClosed_AndResumeStartsAtTheRoot()
        {
            var nav = new PageNavigator();
            nav.Resume(Page("gốc"));
            Assert.IsFalse(nav.Pop());
            Assert.AreEqual(0, nav.Depth);
            Assert.IsNull(nav.TopOrNull);

            nav.Resume(Page("khác"));
            Assert.AreEqual("khác", nav.Top.Page.Title);
        }

        [Test]
        public void Resume_WithAStack_KeepsWhereItWas()
        {
            var nav = new PageNavigator();
            nav.Resume(Page("gốc"));
            nav.Push(Page("con"));
            nav.Query = "x";
            nav.Save(0f);
            nav.Resume(Page("gốc khác"));
            Assert.AreEqual("con", nav.Top.Page.Title);
            Assert.AreEqual("x", nav.Query);
        }

        [Test]
        public void Replace_SwapsTheTopWithoutGrowing()
        {
            var nav = new PageNavigator();
            nav.Resume(Page("gốc"));
            nav.Push(Page("log 1"));
            nav.Replace(Page("log 2"));
            Assert.AreEqual(2, nav.Depth);
            Assert.AreEqual("log 2", nav.Top.Page.Title);
        }
    }
}
