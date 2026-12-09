using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Fixture của BrowseUxTests: một service C# thuần (không phải UnityEngine.Object) có cả giá trị lẫn method static.
    public static class BrowseUxFixture
    {
        public static int Coins = 5;
        public static string Label = "x";

        public static int AddCoins()
        {
            Coins += 10;
            UnityEngine.Debug.Log("browseux: added");
            return Coins;
        }

        public static void Silent() { }

        internal static void Reset()
        {
            Coins = 5;
            Label = "x";
        }
    }

    /// Class thường (có cả member instance lẫn static) cho trang member static: không có instance thì chỉ member static gọi được.
    public class BrowseUxMixed
    {
        public static int Shared = 1;
        public int Own = 2;

        public static int SharedTwice() => Shared * 2;
        public int OwnTwice() => Own * 2;
    }

    /// Luồng "tìm type → gọi method static → xem log → quay lại" của bộ duyệt (Công cụ dev › Duyệt): xếp hạng tìm kiếm, danh sách
    /// type, chip Giá trị / Method, kết quả method, mỗi tab giữ chồng trang và nút Log ở header trang sâu.
    public class BrowseUxTests
    {
        private const string FIXTURE = "Hlight.Debug.Hub.Tests.BrowseUxFixture";

        private DebugHubPanel panel;

        [SetUp]
        public void SetUp()
        {
            BrowseUxFixture.Reset();
            HubState.Current.MemberKind = NodeRenderer.MemberKind.Values;
            LogRecorder.Reset();
            LogModel.ResetShared();
            panel = TestPanel.Build();
        }

        [TearDown]
        public void TearDown()
        {
            TestPanel.Destroy(panel);
            LogRecorder.Reset();
            LogModel.ResetShared();
            HubState.Current.MemberKind = NodeRenderer.MemberKind.Values;
            BrowseUxFixture.Reset();
        }

        #region Xếp hạng tìm kiếm

        [Test]
        public void Rank_ExactBeatsPrefixBeatsWordBeatsInitialsBeatsContainsBeatsNamespace()
        {
            var exact = SearchRank.Score("Wallet", "wallet");
            var prefix = SearchRank.Score("WalletService", "wallet");
            var word = SearchRank.Score("PlayerWallet", "wallet");
            var initials = SearchRank.Score("WalletService", "ws");
            var contains = SearchRank.Score("Swallet", "wallet");
            var context = SearchRank.Score("Service", "wallet", "Game.Wallet.Service");

            Assert.Greater(exact, prefix);
            Assert.Greater(prefix, word);
            Assert.Greater(word, initials);
            Assert.Greater(initials, contains);
            Assert.Greater(contains, context);
            Assert.Greater(context, SearchRank.NONE);
            Assert.AreEqual(SearchRank.NONE, SearchRank.Score("Inventory", "wallet", "Game.Items"));
        }

        [Test]
        public void Rank_EveryWordMustMatch_InAnyOrder()
        {
            Assert.Greater(SearchRank.Score("AddCoin(String, Int64)", "coin add"), SearchRank.NONE);
            Assert.AreEqual(SearchRank.NONE, SearchRank.Score("AddCoin", "coin remove"));
        }

        [Test]
        public void Rank_WordStarts_FollowCaseUnderscoresAndAcronyms()
        {
            Assert.AreEqual(SearchRank.WORD, SearchRank.Score("addCoin", "coin"));
            Assert.AreEqual(SearchRank.WORD, SearchRank.Score("max_coin", "coin"));
            Assert.AreEqual(SearchRank.WORD, SearchRank.Score("HTTPServer", "server"));
            Assert.AreEqual(SearchRank.INITIALS, SearchRank.Score("HTTPServer", "hs"));
        }

        /// Một chữ có dấu chấm so với full name: gõ namespace vẫn tìm ra.
        [Test]
        public void Rank_DottedQuery_MatchesTheFullName()
        {
            Assert.AreEqual(SearchRank.PREFIX, SearchRank.Score("Application", "UnityEngine.App", "UnityEngine.Application"));
        }

        /// Type trùng tên đứng đầu, trước các type chỉ chứa chữ đó hay chỉ trùng ở namespace.
        [Test]
        public void SearchAll_PutsTheClosestNameFirst()
        {
            var found = TypeFinder.SearchAll("BrowseUxFixture");
            Assert.AreEqual(typeof(BrowseUxFixture), found[0]);
        }

        #endregion

        #region Danh sách type và trang member

        /// Chọn assembly xong là thấy type, không phải một dòng "N type" bắt đoán tên.
        [Test]
        public void Types_ListEveryTypeWithoutTyping()
        {
            panel.ShowFromRoot(BrowsePage.Types(typeof(BrowseUxFixture).Assembly));

            var labels = TestPanel.LabelsOf(panel);
            Assert.IsTrue(labels.Exists(l => l.Contains("–")), "danh sách dài có thanh trang");
            Assert.LessOrEqual(labels.Count(l => l.Length > 0), 44, "phân trang, không dựng hết một lần");
            Assert.IsFalse(labels.Exists(l => l.Contains("Bấm Tìm rồi gõ tên")));
        }

        /// Type không phải UnityEngine.Object không có instance để chọn: vào thẳng trang member static.
        [Test]
        public void PlainType_OpensItsStaticMembersDirectly()
        {
            panel.ShowFromRoot(BrowsePage.Open(typeof(BrowseUxFixture)));

            Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.Contains("Coins")));
            Assert.IsFalse(TestPanel.LabelsOf(panel).Exists(l => l.Contains("Member static")));
        }

        /// Trang member static (không có instance) chỉ liệt kê member static: method instance — kể cả ToString / GetType của object —
        /// gọi ra là "Non-static method requires a target", field instance thì không đọc được. Phần static của object
        /// (ReferenceEquals…) cũng bỏ: không thuộc type đang xem.
        [Test]
        public void StaticMemberPage_ListsOnlyStaticMembers()
        {
            panel.ShowFromRoot(BrowsePage.Open(typeof(BrowseUxMixed)));
            var values = TestPanel.LabelsOf(panel);
            Assert.IsTrue(values.Exists(l => l.Contains("Shared")), "field static");
            Assert.IsFalse(values.Exists(l => l.StartsWith("Own")), "field instance");

            TestPanel.PickChip(panel, "Method");
            var methods = TestPanel.LabelsOf(panel);
            Assert.IsTrue(methods.Exists(l => l.Contains("SharedTwice")), "method static");
            Assert.IsFalse(methods.Exists(l => l.Contains("OwnTwice")), "method instance");
            Assert.IsFalse(methods.Exists(l => l.Contains("ToString") || l.Contains("GetHashCode") || l.Contains("ReferenceEquals")),
                "method của object");
        }

        /// UnityEngine.Object vẫn qua bước chọn instance.
        [Test]
        public void UnityObjectType_StillOffersInstances()
        {
            panel.ShowFromRoot(BrowsePage.Open(typeof(Camera)));

            Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.Contains("Member static")));
        }

        [Test]
        public void MemberPage_ChipsSwitchBetweenValuesAndMethods()
        {
            panel.ShowFromRoot(BrowsePage.At(FIXTURE, "fx"));
            Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.Contains("Coins")));
            Assert.IsFalse(TestPanel.LabelsOf(panel).Exists(l => l.Contains("AddCoins")));

            TestPanel.PickChip(panel, "Method");

            Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.Contains("AddCoins")));
            Assert.IsFalse(TestPanel.LabelsOf(panel).Exists(l => l.StartsWith("Coins")));
        }

        /// Đang đi tìm method: trang member kế tiếp mở sẵn ở Method; lùi về trang cũ thì nó vẫn đúng chip của nó.
        [Test]
        public void MemberPage_NextPageOpensAtTheLastChosenChip()
        {
            panel.ShowFromRoot(BrowsePage.At(FIXTURE, "fx"));
            TestPanel.PickChip(panel, "Method");

            panel.Push(BrowsePage.At("Hlight.Debug.Hub.Tests.AddressFixture.Instance", "fixture"));
            Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.Contains("Doubled")), "mở ở Method");

            TestPanel.PickChip(panel, "Giá trị");
            panel.Pop();
            Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.Contains("AddCoins")), "trang cũ giữ chip của nó");
        }

        /// Ô tìm của trang member tìm cả method, không chỉ field / property.
        [Test]
        public void MemberSearch_FindsMethodsToo()
        {
            panel.ShowFromRoot(BrowsePage.At(FIXTURE, "fx"));
            panel.Query = "coins";

            var labels = TestPanel.LabelsOf(panel);
            Assert.IsTrue(labels.Exists(l => l.StartsWith("Coins")), "field khớp");
            Assert.IsTrue(labels.Exists(l => l.Contains("AddCoins")), "method khớp");
            Assert.IsFalse(labels.Exists(l => l.Contains("Label")));
        }

        #endregion

        #region Kết quả method và log

        /// Gọi method qua bộ duyệt là để xem nó trả gì: dòng kết quả hiện cả khi cài đặt là "chỉ lỗi".
        [Test]
        public void InspectMethod_ShowsItsResult_WithoutTheAllSetting()
        {
            Assert.IsFalse(ResultLine.All, "điều kiện đầu: mặc định chỉ lỗi");
            panel.ShowFromRoot(BrowsePage.At(FIXTURE, "fx"));
            TestPanel.PickChip(panel, "Method");

            TestPanel.ClickRowContaining(panel, "AddCoins");

            Assert.AreEqual(15, BrowseUxFixture.Coins);
            Assert.IsTrue(TestPanel.ResultShown(panel));
            StringAssert.Contains("15", TestPanel.ResultText(panel));
            StringAssert.Contains("browseux: added", TestPanel.ResultText(panel));
        }

        /// Method void không in gì vẫn có dòng kết quả: không thì ngoài cái nháy của row chẳng có gì báo lần bấm đã chạy (thấy trên máy
        /// với PlayerPrefs.Save).
        [Test]
        public void InspectMethod_WithNothingToShow_StillSaysItRan()
        {
            panel.ShowFromRoot(BrowsePage.At(FIXTURE, "fx"));
            TestPanel.PickChip(panel, "Method");

            TestPanel.ClickRowContaining(panel, "Silent");

            Assert.IsTrue(TestPanel.ResultShown(panel));
            StringAssert.Contains("Đã chạy", TestPanel.ResultText(panel));
            StringAssert.Contains("Silent", TestPanel.ResultText(panel));
        }

        /// Method có thể đổi giá trị đang hiện trên trang member (không Live): nhịp kế tiếp vá lại, không phải mở lại trang. Trang
        /// không Live mà không có gì xin thì nhịp đó không làm gì.
        [Test]
        public void InspectMethod_AsksForARefreshOnTheNextTick()
        {
            panel.ShowFromRoot(BrowsePage.At(FIXTURE, "fx"));
            TestPanel.PickChip(panel, "Method");
            Assert.IsFalse(panel.TickLive(1000f), "chưa chạy gì: không làm mới");

            TestPanel.ClickRowContaining(panel, "AddCoins");

            Assert.IsTrue(panel.TickLive(2000f), "đã xin một nhịp làm mới");
        }

        #endregion

        #region Tab và nút Log

        /// Đang ở sâu trong Lệnh, sang Log rồi về: đúng trang cũ, không phải gốc Lệnh.
        [Test]
        public void DeepCommandsPage_SurvivesATripToTheLogTab()
        {
            panel.Show(CommandsPage.Root());
            panel.Push(AdvancedPage.Root());
            panel.Push(BrowsePage.At(FIXTURE, "fx"));
            Assert.AreEqual(3, panel.StackDepth);

            panel.ShowTab(HubTab.Log);
            Assert.AreEqual(HubTab.Log, panel.CurrentTab);

            panel.ShowTab(HubTab.Commands);
            Assert.AreEqual(3, panel.StackDepth, "về đúng chồng trang cũ");
            Assert.AreEqual("fx", TestPanel.TitleOf(panel).text);

            panel.Pop();
            panel.Pop();
            Assert.AreEqual(HubTab.Commands, panel.CurrentTab, "đáy vẫn là gốc Lệnh");
        }

        /// Dock ghim mở danh sách ghim ở gốc Lệnh: về gốc, không đứng lại trang sâu.
        [Test]
        public void OpenTab_ToRoot_DropsTheDeepPages()
        {
            panel.Show(CommandsPage.Root());
            panel.Push(AdvancedPage.Root());

            panel.OpenTab(HubTab.Commands, toRoot: true);

            Assert.AreEqual(1, panel.StackDepth);
            Assert.AreEqual(HubTab.Commands, panel.CurrentTab);
        }

        [Test]
        public void LogButton_ShowsOnlyOnDeepCommandsPages()
        {
            panel.Show(CommandsPage.Root());
            Assert.IsFalse(panel.LogJumpShown, "gốc tab đã có tab Log");

            panel.Push(AdvancedPage.Root());
            Assert.IsTrue(panel.LogJumpShown);
            Assert.IsTrue(TestPanel.Find<UnityEngine.UIElements.Button>(panel, "LogJump").Shown());

            panel.ShowFromRoot(BrowsePage.At(FIXTURE, "fx"));
            Assert.IsFalse(panel.LogJumpShown, "chồng không thuộc tab nào: đổi tab sẽ bỏ nó");
        }

        /// Nút Log sau khi gọi method: sang Log, vạch của lần gọi được chọn (viền mint) và đứng gần đầu khung; về Lệnh là về method.
        [Test]
        public void LogButton_AfterARun_RevealsThatRun_AndCommandsComesBack()
        {
            LogRecorder.Start();
            panel.Show(CommandsPage.Root());
            panel.Push(BrowsePage.At(FIXTURE, "fx"));
            TestPanel.PickChip(panel, "Method");
            TestPanel.ClickRowContaining(panel, "AddCoins");
            var mark = LogRecorder.LastMark;
            Assert.Greater(mark, 0, "gọi method ghi một vạch vào dòng thời gian log");

            panel.JumpToLog();
            ((LogView)TestPanel.Field(panel, "logView")).Tick();

            Assert.AreEqual(HubTab.Log, panel.CurrentTab);
            Assert.AreEqual(mark, LogModel.Shared.SelectedSeq, "vạch của lần gọi được chọn");
            Assert.IsFalse(LogModel.Shared.Follow, "không kéo xuống đáy, đứng ở vạch");

            panel.ShowTab(HubTab.Commands);
            Assert.AreEqual(2, panel.StackDepth);
            Assert.AreEqual("fx", TestPanel.TitleOf(panel).text);
        }

        /// Lần đầu mở Log bằng nút ở header kéo cả mọi log có sẵn một lúc (phần lớn ở trên vạch): không được thành "N log mới" (thấy trên
        /// máy: "1.229 log mới" khi danh sách đang ở cuối). Log tới sau đó mới đếm.
        [Test]
        public void LogButton_DoesNotCountOldRowsAsNew()
        {
            LogRecorder.Start();
            for (var i = 0; i < 40; i++) UnityEngine.Debug.Log("browseux: before " + i);
            panel.Show(CommandsPage.Root());
            panel.Push(BrowsePage.At(FIXTURE, "fx"));
            TestPanel.PickChip(panel, "Method");
            TestPanel.ClickRowContaining(panel, "AddCoins");
            for (var i = 0; i < 40; i++) UnityEngine.Debug.Log("browseux: after " + i);

            panel.JumpToLog();
            var view = (LogView)TestPanel.Field(panel, "logView");
            view.Tick();
            Assert.AreEqual(0, view.NewRows, "log có sẵn không phải log mới");

            UnityEngine.Debug.Log("browseux: later");
            view.Tick();
            Assert.AreEqual(1, view.NewRows, "log tới sau mới đếm");
        }

        #endregion
    }
}
