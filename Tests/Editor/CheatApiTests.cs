using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hlight.Debug.Hub.Tests
{
    /// API cho nhiều cheat mà không rối: `.Presets()`, `.Shows()`, `DebugHub.GroupSummary`, `.Advanced()`, `DebugHub.PinSet`. Dựng
    /// bằng panel thật từ prefab; thời gian đưa vào bằng tay.
    ///
    /// P3c (uitk-mainline): GroupSummary / Advanced trên trang Lệnh port từ `ugui-final`; P3e: hàng chip bộ ghim (row kind `chiprow`,
    /// ChipStrip) thay ChipStrip component của uGUI.
    public class CheatApiTests
    {
        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;
        private float now;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            registered.Clear();
            Pins.ClearSets();
            now = 0f;
            DebugHubPanel.Clock = () => now;
            panel = TestPanel.Build();
        }

        [TearDown]
        public void TearDown()
        {
            DebugHubPanel.Clock = () => Time.unscaledTime;
            foreach (var node in registered) DebugHub.Remove(node);
            registered.Clear();
            DebugRegistry.SetSummary(null, "capisum", null);
            DebugRegistry.SetSummary(null, "capisub.inner", null);
            Pins.ClearSets();
            TestPanel.Destroy(panel);
            prefs.Restore();
        }

        private T Track<T>(T node) where T : DebugNode
        {
            registered.Add(node);
            return node;
        }

        private static List<string> Lines() => Recents.All.Select(item => item.Line).ToList();

        private DebugHubRow Row(string section, string name)
        {
            var row = TestPanel.SectionRows(panel, section).FirstOrDefault(r => TestPanel.Plain(r.label.text).StartsWith(name));
            Assert.IsNotNull(row, $"không thấy row \"{name}\" trong mục \"{section}\"");
            return row;
        }

        private static ChipStrip StripOf(DebugHubRow row)
        {
            Assert.IsNotNull(row.Chips, "row không có dải chip");
            return row.Chips;
        }

        #region Presets

        [Test]
        public void Short_UsesKAndM_AndKeepsTheSign()
        {
            Assert.AreEqual("100", NodeExtras.Short(100));
            Assert.AreEqual("1k", NodeExtras.Short(1000));
            Assert.AreEqual("1.5k", NodeExtras.Short(1500));
            Assert.AreEqual("10k", NodeExtras.Short(10_000));
            Assert.AreEqual("2M", NodeExtras.Short(2_000_000));
            Assert.AreEqual("-5", NodeExtras.Short(-5));
            Assert.AreEqual("0.5", NodeExtras.Short(0.5));
            Assert.AreEqual("+1k", NodeExtras.LabelOf(new NodePreset(1000, null), false));
            Assert.AreEqual("-100", NodeExtras.LabelOf(new NodePreset(-100, null), false));
            Assert.AreEqual("= 100", NodeExtras.LabelOf(new NodePreset(100, null), true));
            Assert.AreEqual("+1 phút", NodeExtras.LabelOf(new NodePreset(60, "+1 phút"), false));
        }


        [Test]
        public void ActionPresets_ShowUnderTheLabel_AndRunLikeThePlayButton()
        {
            var coins = 0;
            Track(DebugHub.Add<int>(null, "capi.coin", "Thêm coin", amount => coins += amount).Stays()
                .Presets(100, 1_000, 10_000));
            panel.ShowFromRoot(CommandsPage.Root());

            var row = Row("capi", "coin");
            CollectionAssert.AreEqual(new[] { "+100", "+1k", "+10k" }, TestPanel.ChipLabels(row));
            TestPanel.Layout(panel);
            Assert.GreaterOrEqual(StripOf(row).Root.layout.yMin, row.column.layout.yMax - 1f, "dải chip nằm dưới nhãn");

            TestPanel.Click(StripOf(row).Chips[1]);

            Assert.AreEqual(1000, coins);
            Assert.AreEqual("1000", row.Inline.Args[0].value, "ô đầu hiện giá trị của nút");
            CollectionAssert.AreEqual(new[] { "capi.coin 1000" }, Lines(), "vào Gần đây như ▶");
            LastArgs.Unload();
            panel.Refresh();
            Assert.AreEqual("1000", Row("capi", "coin").Inline.Args[0].value, "đối số lần trước");
        }

        [Test]
        public void ActionPresets_OnTheFirstParameter_KeepTheOtherArgument()
        {
            float seconds = 0f, speed = 0f;
            Track(DebugHub.Add<float, float>(null, "capi.skip", "d", (a, b) => { seconds = a; speed = b; }).Stays()
                .Defaults("1", "10").Preset(60, "+1 phút").Preset(600, "+10 phút"));
            panel.ShowFromRoot(CommandsPage.Root());

            var row = Row("capi", "skip");
            CollectionAssert.AreEqual(new[] { "+1 phút", "+10 phút" }, TestPanel.ChipLabels(row));
            TestPanel.Click(StripOf(row).Chips[1]);

            Assert.AreEqual(600f, seconds);
            Assert.AreEqual(10f, speed);
        }

        [Test]
        public void ActionPresets_Confirm_ArmPerButton()
        {
            var total = 0;
            Track(DebugHub.Add<int>(null, "capi.burn", "d", amount => total += amount).Stays().Confirms().Presets(1, 2));
            panel.ShowFromRoot(CommandsPage.Root());
            var row = Row("capi", "burn");
            var chips = StripOf(row).Chips;

            TestPanel.Click(chips[0]);
            Assert.AreEqual(0, total);
            Assert.AreSame(row, panel.ArmedRow);
            StringAssert.StartsWith("Bấm lần nữa: +1 · ", row.label.text);

            TestPanel.Click(chips[1]);
            Assert.AreEqual(0, total, "nút khác: lên cò lại, không chạy");
            StringAssert.StartsWith("Bấm lần nữa: +2 · ", row.label.text);

            TestPanel.Click(chips[1]);
            Assert.AreEqual(2, total);
            Assert.IsNull(panel.ArmedRow);
        }

        [Test]
        public void ValuePresets_AssignThroughTheRow()
        {
            var coins = 5;
            Track(DebugHub.AddValue(null, "capiv.coins", "d", () => coins, v => coins = v).Presets(100, 0));
            panel.ShowFromRoot(CommandsPage.Root());

            var row = Row("capiv", "coins");
            CollectionAssert.AreEqual(new[] { "= 100", "= 0" }, TestPanel.ChipLabels(row));
            TestPanel.Click(StripOf(row).Chips[0]);

            Assert.AreEqual(100, coins);
            Assert.AreEqual("100", row.Inline.Value.value);
            CollectionAssert.AreEqual(new[] { "capiv.coins 100" }, Lines());
        }

        [Test]
        public void Presets_OnNonNumericRows_AreIgnored()
        {
            Track(DebugHub.Add<string>(null, "capin.say", "d", _ => { }).Presets(1));
            var flag = false;
            Track(DebugHub.AddValue(null, "capin.flag", "d", () => flag, v => flag = v).Presets(1));
            panel.ShowFromRoot(CommandsPage.Root());

            foreach (var name in new[] { "say", "flag" })
            {
                var row = Row("capin", name);
                Assert.IsTrue(row.Chips == null || row.Chips.Count == 0, name);
            }
        }

        [Test]
        public void Presets_FromAPinnedRow_RunToo()
        {
            var coins = 0;
            Track(DebugHub.AddValue(null, "capip.coins", "d", () => coins, v => coins = v).Presets(50));
            Pins.Add("capip.coins", string.Empty);
            panel.ShowFromRoot(CommandsPage.Root());

            var row = TestPanel.SectionRows(panel, CommandsPage.PINS_SECTION).First(r => r.Chips != null && r.Chips.Count > 0);
            TestPanel.Click(StripOf(row).Chips[0]);

            Assert.AreEqual(50, coins);
        }

        /// Dải chip xuống dòng khi row hẹp (flex-wrap): row cao theo số dòng chip.
        [Test]
        public void ChipStrip_WrapsWhenTheRowIsNarrow()
        {
            Track(DebugHub.Add<int>(null, "capiw.coin", "d", _ => { }).Stays().Presets(1, 10, 100, 1000, 10_000, 100_000, 1_000_000));
            panel.ShowFromRoot(CommandsPage.Root());
            var row = Row("capiw", "coin");
            var strip = StripOf(row);
            TestPanel.Layout(panel);
            var height = row.layout.height;
            int ChipLines() => strip.Chips.Take(strip.Count).Select(c => Mathf.RoundToInt(c.layout.y)).Distinct().Count();
            var wide = ChipLines();

            row.style.width = 600f;
            TestPanel.Layout(panel);

            Assert.Greater(ChipLines(), wide, "hẹp thì xuống dòng");
            Assert.Greater(row.layout.height, height, "row cao theo số dòng chip");
        }

        #endregion

        #region Shows


        [Test]
        public void Shows_ReplacesTheDescription_AsTheSecondaryLine()
        {
            var level = 12;
            Track(DebugHub.Add<int>(null, "capis.go", "Nhảy tới level", v => level = v).Stays().Shows(() => $"đang ở {level}"));
            Track(DebugHub.Add(null, "capis.plain", "Chỉ có mô tả", () => { }).Stays());
            panel.ShowFromRoot(CommandsPage.Root());

            var go = Row("capis", "go").label.text;
            StringAssert.Contains("đang ở 12", TestPanel.Plain(go));
            StringAssert.DoesNotContain("Nhảy tới level", go);
            StringAssert.Contains("Chỉ có mô tả", Row("capis", "plain").label.text);
        }

        [Test]
        public void Shows_ThatThrows_ShowsNothingExtra_AndLogsOnce()
        {
            Track(DebugHub.Add(null, "capit.bad", "mô tả", () => { }).Stays()
                .Shows(() => throw new System.InvalidOperationException("hỏng")));
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Shows\\(\\) của 'bad' ném: hỏng"));

            panel.ShowFromRoot(CommandsPage.Root());
            var label = Row("capit", "bad").label.text;
            panel.Refresh();

            StringAssert.Contains("mô tả", label);
            LogAssert.NoUnexpectedReceived();
        }

        #endregion

        #region Group summary

        #endregion

        #region Advanced

        #endregion

        #region Pin sets

        [Test]
        public void PinSets_PinningWhileAPresetIsActive_EditsMine_AndSwitches()
        {
            Track(DebugHub.Add(null, "capips.a", "d", () => { }));
            Track(DebugHub.Add(null, "capips.b", "d", () => { }));
            DebugHub.PinSet("Test", "capips.b");
            Pins.SelectSet("Test");

            Assert.IsTrue(Pins.Contains("capips.b", string.Empty));
            Assert.IsTrue(Pins.Toggle("capips.a", string.Empty));

            Assert.IsNull(Pins.ActiveSet, "về Của tôi");
            CollectionAssert.AreEqual(new[] { "capips.a" }, Pins.All.Select(p => p.Line).ToList());

            Pins.SelectSet("Test");
            Assert.IsFalse(Pins.Toggle("capips.b", string.Empty), "bỏ ghim một ghim của bộ đặt sẵn: chỉ về Của tôi");
            Assert.IsNull(Pins.ActiveSet);
            CollectionAssert.AreEqual(new[] { "capips.a" }, Pins.All.Select(p => p.Line).ToList());
            CollectionAssert.AreEqual(new[] { "capips.b" }, PinSetLines("Test"));
        }

        private static List<string> PinSetLines(string name)
        {
            var was = Pins.ActiveSet;
            Pins.SelectSet(name);
            var lines = Pins.All.Select(p => p.Line).ToList();
            Pins.SelectSet(was);
            return lines;
        }

        #endregion

        [Test]
        public void GroupSummary_FollowsTheGroupTitle()
        {
            var level = 7;
            Track(DebugHub.Add(null, "capisum.win", "d", () => { }));
            DebugHub.GroupSummary("capisum", () => $"Lv {level}");
            panel.ShowFromRoot(CommandsPage.Root());

            StringAssert.Contains("Lv 7", TestPanel.SectionHeaderRow(panel, "capisum").label.text);

            level = 8;
            panel.Refresh();
            StringAssert.Contains("Lv 8", TestPanel.SectionHeaderRow(panel, "capisum").label.text);

            DebugHub.GroupSummary("capisum", null);
            panel.Refresh();
            StringAssert.DoesNotContain("Lv", TestPanel.SectionHeaderRow(panel, "capisum").label.text);
        }

        [Test]
        public void GroupSummary_OfASubfolderGroup_AndOwnerDies()
        {
            var owner = new GameObject("capi owner");
            Track(DebugHub.Add(null, "capisub.inner.a", "d", () => { }));
            Track(DebugHub.Add(null, "capisub.inner.b", "d", () => { }));
            Track(DebugHub.Add(null, "capisub.other.c", "d", () => { }));
            DebugHub.GroupSummary(owner, "capisub.inner", () => "bên trong");
            panel.ShowFromRoot(CommandsPage.Root());

            var id = CommandsPage.SubSectionId("capisub", "inner");
            StringAssert.Contains("bên trong", TestPanel.SectionHeaderRow(panel, id).label.text);

            Object.DestroyImmediate(owner);
            panel.Refresh();
            StringAssert.DoesNotContain("bên trong", TestPanel.SectionHeaderRow(panel, id).label.text);
        }

        [Test]
        public void GroupSummary_ThatThrows_LogsOnce()
        {
            Track(DebugHub.Add(null, "capisum.win", "d", () => { }));
            DebugHub.GroupSummary("capisum", () => throw new System.Exception("vỡ"));
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("GroupSummary của 'capisum' ném: vỡ"));

            panel.ShowFromRoot(CommandsPage.Root());
            panel.Refresh();

            Assert.IsNotNull(TestPanel.SectionHeaderRow(panel, "capisum"));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Advanced_GoesIntoACollapsedBlock_AtTheEndOfTheGroup()
        {
            Track(DebugHub.Add(null, "capia.reset", "d", () => { }).Advanced());
            Track(DebugHub.Add(null, "capia.win", "d", () => { }));
            Track(DebugHub.Add(null, "capia.unlock", "d", () => { }).Advanced());
            panel.ShowFromRoot(CommandsPage.Root());

            var labels = TestPanel.SectionLabels(panel, "capia").Select(TestPanel.Plain).ToList();
            Assert.AreEqual(2, labels.Count, string.Join(" | ", labels));
            StringAssert.StartsWith("win", labels[0]);
            StringAssert.Contains("Nâng cao (2)", labels[1]);

            TestPanel.ClickRowInSection(panel, "capia", "Nâng cao");
            Assert.IsTrue(CollapsedSections.Contains("capia#advanced"), "mở thì nhớ");
            labels = TestPanel.SectionLabels(panel, "capia").Select(TestPanel.Plain).ToList();
            Assert.AreEqual(4, labels.Count, string.Join(" | ", labels));
            StringAssert.StartsWith("reset", labels[2]);
            StringAssert.StartsWith("unlock", labels[3]);

            CollapsedSections.Unload();
            panel.Refresh();
            Assert.AreEqual(4, TestPanel.SectionLabels(panel, "capia").Count, "nhớ qua lần đọc lại");
        }

        [Test]
        public void Advanced_StillFoundByExecuteAndSearch()
        {
            var ran = 0;
            Track(DebugHub.Add(null, "capix.wipe", "xoá sạch", () => ran++).Advanced());
            Track(DebugHub.Add(null, "capix.win", "d", () => { }));

            Assert.IsTrue(DebugHub.Execute("capix.wipe"));
            Assert.AreEqual(1, ran);

            panel.ShowFromRoot(CommandsPage.Root());
            panel.Query = "capix.wipe";
            Assert.IsTrue(TestPanel.LabelsOf(panel).Exists(l => l.StartsWith("capix.wipe")));
        }

        [Test]
        public void Advanced_OnAFolderPage()
        {
            Track(DebugHub.Add(null, "capif.sub.deep.a", "d", () => { }));
            Track(DebugHub.Add(null, "capif.sub.deep.b", "d", () => { }).Advanced());
            panel.ShowFromRoot(CommandsPage.Root());
            panel.Push(CommandsPage.Folder(new[] { "capif", "sub", "deep" }, "deep"));

            var labels = TestPanel.LabelsOf(panel).Select(TestPanel.Plain).ToList();
            Assert.IsTrue(labels.Exists(l => l.StartsWith("a")));
            Assert.IsFalse(labels.Exists(l => l.StartsWith("b")));
            Assert.IsTrue(labels.Exists(l => l.Contains("Nâng cao (1)")));
        }

        /// Game không đặt bộ ghim nào: mục Đã ghim không có hàng chip.
        [Test]
        public void PinSets_NoChipRow_WhenTheGameDefinesNone()
        {
            Track(DebugHub.Add(null, "capips.a", "d", () => { }));
            panel.ShowFromRoot(CommandsPage.Root());

            Assert.IsNotNull(panel.SectionHeaderRow(CommandsPage.PINS_SECTION));
            Assert.IsFalse(TestPanel.Rows(panel).Exists(r => r.kind == "chiprow"));
        }

        /// Có bộ đặt sẵn: hàng chip "Của tôi" + từng bộ; chọn một bộ là mục Đã ghim đổi theo, nhớ qua phiên; bộ đặt sẵn chỉ đọc.
        [Test]
        public void PinSets_ChipRow_SelectsTheSet_AndRemembersIt()
        {
            Track(DebugHub.Add(null, "capips.a", "d", () => { }));
            Track(DebugHub.Add(null, "capips.b", "d", () => { }));
            Pins.Add("capips.a", string.Empty);
            DebugHub.PinSet("Test B", "capips.b", "capips.a");
            panel.ShowFromRoot(CommandsPage.Root());

            // Hàng chip không có nhãn (SectionRows chỉ lấy row có nhãn): tìm trong mọi row của trang.
            var chipRow = TestPanel.Rows(panel).First(r => r.kind == "chiprow");
            CollectionAssert.AreEqual(new[] { "Của tôi", "Test B" }, TestPanel.ChipLabels(chipRow));
            Assert.AreEqual(0, chipRow.Chips.Selected, "Của tôi đang chọn");
            Assert.AreEqual(1, Pins.Count);

            TestPanel.Click(chipRow.Chips.Chips[1]);

            Assert.AreEqual("Test B", Pins.ActiveSet);
            CollectionAssert.AreEqual(new[] { "capips.b", "capips.a" }, Pins.All.Select(p => p.Line).ToList());
            Assert.AreEqual("Test B", HubStore.GetString(Pins.SET_KEY));
            var again = TestPanel.Rows(panel).First(r => r.kind == "chiprow");
            Assert.AreEqual(1, again.Chips.Selected, "chip của bộ vừa chọn sáng");
            Pins.Unload();
            Assert.AreEqual("Test B", Pins.ActiveSet, "nhớ qua phiên");
            Assert.IsFalse(Pins.Move(0, 1), "bộ đặt sẵn chỉ đọc");
        }
    }
}
