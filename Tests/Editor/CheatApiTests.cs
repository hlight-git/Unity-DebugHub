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
    /// P2 (uitk-mainline): mới mang phần không vẽ; test cần lớp UI còn ở `ugui-final` (xem reports/uitk-mainline/tests.csv).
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
    }
}
