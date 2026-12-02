using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Hlight.Debug.Hub.Tests
{
    /// Phần thuần của bảng lệnh: bỏ dấu, tìm mờ và điểm, tách đối số sau tên, xếp hạng, ô trống (Gần đây, Đã ghim). Không dựng UI.
    public class PaletteSearchTests
    {
        public enum Quality { Low, Medium, High }

        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            registered.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var node in registered) DebugHub.Remove(node);
            registered.Clear();
            prefs.Restore();
        }

        private T Track<T>(T node) where T : DebugNode
        {
            registered.Add(node);
            return node;
        }

        private static PaletteItem Find(List<PaletteItem> items, string path) =>
            items.FirstOrDefault(item => item.Entry != null && item.Entry.Path == path);

        #region Fold, fuzzy

        /// Bỏ dấu tiếng Việt (cả đ), chữ thường, giữ nguyên độ dài để tô đúng chữ khớp.
        [Test]
        public void Fold_StripsVietnameseMarks_AndKeepsLength()
        {
            Assert.AreEqual("bat tat duong coin", PaletteSearch.Fold("Bật Tắt Đường Coin"));
            Assert.AreEqual("Bật Tắt".Length, PaletteSearch.Fold("Bật Tắt").Length);
            Assert.AreEqual("hieu ung", PaletteSearch.Fold("Hiệu ứng"));
        }

        /// Chữ gõ xuất hiện theo thứ tự trong tên, không phân biệt hoa thường / dấu; khoảng trắng trong chữ gõ bỏ qua.
        [Test]
        public void Fuzzy_MatchesInOrder_IgnoringCaseSpacesAndMarks()
        {
            Assert.IsTrue(PaletteSearch.Fuzzy("gtl", "GoToLevel", out _, out var marks));
            CollectionAssert.AreEqual(new[] { 0, 2, 4 }, marks);
            Assert.IsTrue(PaletteSearch.Fuzzy("bat am", "Bật âm thanh", out _, out _));
            Assert.IsTrue(PaletteSearch.Fuzzy("go to", "goto", out _, out _));
            Assert.IsFalse(PaletteSearch.Fuzzy("xyz", "goto", out _, out _));
            Assert.IsFalse(PaletteSearch.Fuzzy("tg", "goto", out _, out _), "đúng thứ tự");
            Assert.IsTrue(PaletteSearch.Fuzzy(string.Empty, "goto", out var empty, out _));
            Assert.AreEqual(0f, empty);
        }

        /// Đầu từ (cả camelCase) hơn giữa từ; liền nhau hơn rời rạc; trải xa bị trừ.
        [Test]
        public void Fuzzy_PrefersWordStarts_Runs_AndTightMatches()
        {
            Assert.IsTrue(PaletteSearch.Fuzzy("gl", "goto level", out var words, out _));
            Assert.IsTrue(PaletteSearch.Fuzzy("gl", "angle", out var middle, out _));
            Assert.Greater(words, middle, "đầu từ");

            Assert.IsTrue(PaletteSearch.Fuzzy("gl", "GotoLevel", out var camel, out _));
            Assert.Greater(camel, middle, "chữ hoa giữa camelCase là đầu từ");

            Assert.IsTrue(PaletteSearch.Fuzzy("ab", "ab", out var run, out _));
            Assert.IsTrue(PaletteSearch.Fuzzy("ab", "axb", out var gap, out _), "viết tắt trong một từ");
            Assert.Greater(run, gap, "liền nhau");

            Assert.IsTrue(PaletteSearch.Fuzzy("ad", "a d", out var near, out _));
            Assert.IsTrue(PaletteSearch.Fuzzy("ad", "a xxxxxxxx d", out var far, out _));
            Assert.Greater(near, far, "trải xa bị trừ");
        }

        /// Khớp lỏng bị bỏ: chữ khớp phải ở đầu từ, liền chữ trước, hoặc cùng từ với chữ trước — không nhảy sang giữa một từ khác.
        [Test]
        public void Fuzzy_RejectsLooseMatches_ButKeepsAbbreviations()
        {
            Assert.IsFalse(PaletteSearch.Fuzzy("coin", "Đưa mọi công tắc về mặc định", out _, out _),
                "co ở \"công\" rồi in ở giữa \"định\"");
            Assert.IsFalse(PaletteSearch.Fuzzy("coin", "Giới hạn cạnh ngắn (px) của cổng", out _, out _));
            Assert.IsFalse(PaletteSearch.Fuzzy("ab", "a xb", out _, out _), "b đơn lẻ giữa từ khác");
            Assert.IsFalse(PaletteSearch.Fuzzy("d", "mod", out _, out _), "một chữ giữa từ");

            Assert.IsTrue(PaletteSearch.Fuzzy("gtl", "Go To Level", out _, out var initials));
            CollectionAssert.AreEqual(new[] { 0, 3, 6 }, initials, "đầu mỗi từ");
            Assert.IsTrue(PaletteSearch.Fuzzy("sel", "Select Level", out _, out _), "đoạn liền");
            Assert.IsTrue(PaletteSearch.Fuzzy("gt", "goto", out _, out _), "viết tắt trong một từ");
            Assert.IsTrue(PaletteSearch.Fuzzy("cfg", "Config", out _, out _));
            Assert.IsTrue(PaletteSearch.Fuzzy("oin", "Coin", out _, out _), "đoạn liền mở đầu giữa từ");
            Assert.IsTrue(PaletteSearch.Fuzzy("coin", "+100 Coin", out _, out _));
        }

        #endregion

        #region Arguments

        /// Ma trận tách đối số: số cho lệnh và giá trị, bool on/off/bật/tắt, enum và Node.Choice theo tiền tố, sai số tham số thì không
        /// khớp cách tách đó.
        [Test]
        public void Build_SplitsArgumentsAfterTheName()
        {
            var level = 0;
            var coin = 0;
            var fps = true;
            var quality = Quality.High;
            var mode = "Lỗi";
            Track(DebugHub.Add<int>(null, "pal.goto", "d", v => level = v));
            Track(DebugHub.AddValue(null, "pal.coin", "d", () => coin, v => coin = v));
            Track(DebugHub.AddValue(null, "pal.fps", "d", () => fps, v => fps = v));
            Track(DebugHub.AddValue(null, "pal.quality", "d", () => quality, v => quality = v));
            Track(DebugRegistry.Register(null, "pal.results",
                Node.Choice("results", () => mode, v => mode = v, () => new[] { "Lỗi", "Tất cả" })));
            Track(DebugHub.Add<int, int>(null, "pal.warp", "d", (a, b) => { }));

            CollectionAssert.AreEqual(new[] { "30" }, Find(PaletteSearch.Build("goto 30", null), "pal.goto").Values);
            CollectionAssert.AreEqual(new[] { "50000" }, Find(PaletteSearch.Build("coin 50000", null), "pal.coin").Values);
            CollectionAssert.AreEqual(new[] { "false" }, Find(PaletteSearch.Build("fps off", null), "pal.fps").Values);
            CollectionAssert.AreEqual(new[] { "true" }, Find(PaletteSearch.Build("fps bật", null), "pal.fps").Values);
            CollectionAssert.AreEqual(new[] { "false" }, Find(PaletteSearch.Build("fps 0", null), "pal.fps").Values);
            CollectionAssert.AreEqual(new[] { "Low" }, Find(PaletteSearch.Build("quality lo", null), "pal.quality").Values);
            CollectionAssert.AreEqual(new[] { "High" }, Find(PaletteSearch.Build("quality high", null), "pal.quality").Values);
            CollectionAssert.AreEqual(new[] { "Tất cả" }, Find(PaletteSearch.Build("results tat", null), "pal.results").Values);

            Assert.IsNull(Find(PaletteSearch.Build("warp 3", null), "pal.warp"), "2 tham số mà gõ 1: không khớp");
            CollectionAssert.AreEqual(new[] { "3", "4" }, Find(PaletteSearch.Build("warp 3 4", null), "pal.warp").Values);
            Assert.IsNull(Find(PaletteSearch.Build("goto abc", null), "pal.goto"), "chữ không phải số");
            Assert.IsNull(Find(PaletteSearch.Build("quality zz", null), "pal.quality"));
            Assert.IsNull(Find(PaletteSearch.Build("goto", null), "pal.goto").Values, "chỉ có tên: chưa có đối số");
        }

        /// ParseArgs theo node: giá trị chỉ đọc không nhận đối số; lệnh không tham số không nhận đối số; rỗng là rỗng.
        [Test]
        public void ParseArgs_RespectsNodeShape()
        {
            var readOnly = Node.Value("level", () => 3);
            var go = Node.Action("go", () => { });
            Assert.IsNull(PaletteSearch.ParseArgs(readOnly, new[] { "4" }));
            Assert.IsNull(PaletteSearch.ParseArgs(go, new[] { "4" }));
            CollectionAssert.IsEmpty(PaletteSearch.ParseArgs(go, new string[0]));
            var scale = Node.Value("scale", () => 1f, _ => { });
            CollectionAssert.AreEqual(new[] { "1.5" }, PaletteSearch.ParseArgs(scale, new[] { "1,5" }), "dấu phẩy thập phân");
        }

        /// Gõ cả nhóm trước tên (`level go 5`): khớp qua `nhóm tên`, vẫn đọc được đối số.
        [Test]
        public void Build_MatchesCategoryAndName()
        {
            var level = 0;
            Track(DebugHub.Add<int>(null, "pal.level.go", "d", v => level = v));
            Track(DebugHub.Add(null, "pal.other.go", "d", () => { }));

            var items = PaletteSearch.Build("level go 5", null);
            var item = Find(items, "pal.level.go");
            Assert.IsNotNull(item);
            CollectionAssert.AreEqual(new[] { "5" }, item.Values);
            Assert.AreEqual("go", item.Name);
            Assert.AreEqual("pal › level", item.Category);
        }

        #endregion

        #region Ranking

        /// Có đối số hợp lệ được cộng điểm; lệnh vừa chạy được cộng chút; lệnh hub có trong kết quả, dưới lệnh game cùng điểm.
        [Test]
        public void Build_Ranks_ArgumentsRecentsAndHubCommands()
        {
            Track(DebugHub.Add(null, "pal.alpha.speed", "d", () => { }));
            Track(DebugHub.Add(null, "pal.beta.speed", "d", () => { }));
            Recents.Record("pal.beta.speed", string.Empty, false);

            var items = PaletteSearch.Build("speed", null);
            Assert.AreEqual("pal.beta.speed", items[0].Entry.Path, "vừa chạy lên trước");

            var hub = new List<HubCommand> { new("Mở Log", () => { }), new("Trợ giúp", () => { }) };
            var log = PaletteSearch.Build("mo log", hub);
            Assert.AreEqual("Mở Log", log[0].Hub?.Name, "bỏ dấu: \"mo log\" ra \"Mở Log\"");
            Assert.AreEqual("hub", log[0].Category);
        }

        /// Tên lá đúng bằng chữ gõ (bỏ dấu, hoa thường) lên đầu; tên lá bắt đầu bằng chữ gõ trên khớp giữa từ — bất kể thứ tự đăng ký.
        [Test]
        public void Build_RanksExactLeaf_ThenLeafPrefix_ThenTheRest()
        {
            Track(DebugHub.Add(null, "pal.cheat.addcoin", "d", () => { }));
            Track(DebugHub.Add(null, "pal.cheat.plus", "d", () => { }));
            Track(DebugHub.Add(null, "pal.cheat.coins", "d", () => { }));
            Track(DebugHub.AddValue(null, "pal.cheat.coin", "d", () => 0, _ => { }));
            Track(DebugHub.Add(null, "pal.cheat.x", "d", () => { }));
            // Tên lá có khoảng trắng và dấu: đăng ký theo path, tên lá = đoạn cuối.
            Track(DebugRegistry.Register(null, "pal.cheat.+100 Coin", Node.Action("+100 Coin", () => { })));
            Track(DebugRegistry.Register(null, "pal.cheat.Đưa mọi công tắc về mặc định", Node.Action("Đưa mọi công tắc về mặc định", () => { })));

            var items = PaletteSearch.Build("coin", null).Where(item => item.Entry != null && item.Entry.Path.StartsWith("pal.")).ToList();
            var names = items.Select(item => item.Name).ToList();

            Assert.AreEqual("coin", names[0], "đúng tên lá: đầu tiên");
            Assert.AreEqual("coins", names[1], "bắt đầu bằng chữ gõ: trên khớp giữa từ");
            CollectionAssert.Contains(names, "+100 Coin");
            Assert.Less(names.IndexOf("coins"), names.IndexOf("+100 Coin"));
            Assert.Less(names.IndexOf("coins"), names.IndexOf("addcoin"));
            CollectionAssert.DoesNotContain(names, "Đưa mọi công tắc về mặc định", "khớp lỏng bị bỏ");
        }

        /// Không phân biệt dấu / hoa thường / khoảng trắng khi so tên lá, cả với lệnh của hub.
        [Test]
        public void Build_ExactLeaf_IgnoresMarksCaseAndSpaces()
        {
            Track(DebugHub.Add(null, "pal.go.togo", "d", () => { }));
            Track(DebugRegistry.Register(null, "pal.go.Go To Level", Node.Action("Go To Level", () => { })));
            Track(DebugRegistry.Register(null, "pal.go.Select Level = 30", Node.Action("Select Level = 30", () => { })));

            var gtl = PaletteSearch.Build("gtl", null);
            Assert.AreEqual("Go To Level", Find(gtl, "pal.go.Go To Level")?.Name);

            var exact = PaletteSearch.Build("gotolevel", null);
            Assert.AreEqual("Go To Level", exact[0].Name);

            var sel = PaletteSearch.Build("sel 30", null);
            Assert.IsNotNull(sel.Find(item => item.Name == "Select Level = 30"), "sel + đối số 30 vẫn ra Select Level = 30");

            var hub = new List<HubCommand> { new("Giữ mở khi chơi", () => { }), new("Mở Log", () => { }) };
            Assert.AreEqual("Giữ mở khi chơi", PaletteSearch.Build("GIU MO KHI CHOI", hub)[0].Hub?.Name);
            Assert.AreEqual("Mở Log", PaletteSearch.Build("mo", hub)[0].Hub?.Name, "tên bắt đầu bằng chữ gõ");
        }

        /// Tên lá trùng với lệnh khác thì Tab / Enter điền cả nhóm để lần tìm sau vẫn ra đúng lệnh.
        [Test]
        public void FillText_UsesTheGroup_WhenTheLeafIsShared()
        {
            Track(DebugHub.Add<int>(null, "pal.coin.add", "d", _ => { }));
            Track(DebugHub.Add<int>(null, "pal.gem.add", "d", _ => { }));
            Track(DebugHub.Add<int>(null, "pal.goto", "d", _ => { }));

            var add = Find(PaletteSearch.Build("coin add", null), "pal.coin.add");
            Assert.AreEqual("pal coin add", PaletteSearch.FillText(add));
            Assert.AreEqual("goto", PaletteSearch.FillText(Find(PaletteSearch.Build("goto", null), "pal.goto")));

            var again = PaletteSearch.Build(PaletteSearch.FillText(add) + " 5", null);
            Assert.AreEqual("pal.coin.add", again[0].Entry.Path);
            CollectionAssert.AreEqual(new[] { "5" }, again[0].Values);
        }

        /// Ô trống: Gần đây (kèm đối số đã chạy) rồi Đã ghim; mục mà lệnh chưa đăng ký bỏ qua.
        [Test]
        public void Build_EmptyQuery_ListsRecentsThenPins()
        {
            Track(DebugHub.Add<int>(null, "pal.goto", "d", _ => { }));
            Track(DebugHub.Add(null, "pal.reset", "d", () => { }));
            Recents.Record("pal.goto", "12", false);
            Recents.Record("pal.gone", string.Empty, false);
            Pins.Add("pal.reset", string.Empty);
            Pins.Add("pal.dead", string.Empty);

            var items = PaletteSearch.Build("  ", null);
            Assert.AreEqual(2, items.Count);
            Assert.AreEqual(PaletteSearch.RECENT_GROUP, items[0].Group);
            Assert.AreEqual("pal.goto", items[0].Entry.Path);
            CollectionAssert.AreEqual(new[] { "12" }, items[0].Values);
            Assert.AreEqual(PaletteSearch.PINS_GROUP, items[1].Group);
            Assert.AreEqual("pal.reset", items[1].Entry.Path);
            Assert.IsNull(items[1].Values);
        }

        #endregion
    }
}
