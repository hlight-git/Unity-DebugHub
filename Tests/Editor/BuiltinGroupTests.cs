using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hlight.Debug.Hub.Tests
{
    /// Lệnh có sẵn của hub trên trang chủ: tên tiếng Việt (Label) mà path giữ nguyên, một nhóm **Hệ thống** cuối trang (PlayerPrefs,
    /// SDK ở Nâng cao), Tua nhanh có +1 phút / +10 phút, Tốc độ game chọn ×0.5 ×1 ×2 ×5.
    public class BuiltinGroupTests
    {
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;
        private GameObject host;
        private float scale;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            scale = Time.timeScale;
            host = new GameObject("builtin");
            host.AddComponent<BuiltinCommands>().Initialize();
            panel = TestPanel.Build();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = scale;
            Object.DestroyImmediate(host);
            TestPanel.Destroy(panel);
            prefs.Restore();
        }

        private static DebugNode NodeAt(string path)
        {
            Assert.IsTrue(DebugRegistry.Find(path, out var entry), path);
            return entry.Node;
        }

        [Test]
        public void Labels_AreVietnamese_PathsUnchanged()
        {
            Assert.AreEqual("Tốc độ game", NodeAt("time.scale").Label);
            Assert.AreEqual("Tua nhanh", NodeAt("time.skip 60 10").Label);
            Assert.AreEqual("Ô FPS", NodeAt("view.fps").Label);
            Assert.AreEqual("Đọc PlayerPrefs", NodeAt("prefs.get k").Label);
            Assert.AreEqual("Ghi PlayerPrefs", NodeAt("prefs.set k v Int").Label);
            // Ba lệnh ép kiểu cũ: vẫn chạy (dòng lệnh, ghim, Gần đây cũ) nhưng không chiếm trang Lệnh — `prefs.set` thay cả ba.
            Assert.AreEqual("Ghi PlayerPrefs (chuỗi)", NodeAt("prefs.set.str k v").Label);
            Assert.AreEqual("Ghi PlayerPrefs (số nguyên)", NodeAt("prefs.set.int k 1").Label);
            Assert.AreEqual("Ghi PlayerPrefs (số thực)", NodeAt("prefs.set.float k 1").Label);
            foreach (var path in new[] { "prefs.set.str k v", "prefs.set.int k 1", "prefs.set.float k 1" })
                Assert.IsTrue(NodeAt(path).offPage, path);
            foreach (var path in new[] { "time.scale", "time.skip 1 2", "view.fps", "prefs.get k", "prefs.set k v Int" })
                Assert.LessOrEqual(NodeAt(path).Description.Length, 60, path);
        }

        [Test]
        public void HomePage_HasOneSystemGroup_Last_WithAMutedTitle()
        {
            panel.ShowFromRoot(CommandsPage.Root());

            var ids = panel.SectionIds;
            Assert.AreEqual(CommandsPage.SYSTEM_SECTION, ids.Last());
            foreach (var old in new[] { "time", "prefs", "view", "sdk", "console", "set" })
                Assert.IsFalse(ids.Contains(old), $"không còn nhóm \"{old}\"");
            var header = TestPanel.SectionHeaderRow(panel, CommandsPage.SYSTEM_SECTION).label.text;
            StringAssert.Contains($"<color={Palette.MUTED}>Hệ thống</color>", header);

            var labels = TestPanel.SectionLabels(panel, CommandsPage.SYSTEM_SECTION).Select(TestPanel.Plain).ToList();
            StringAssert.StartsWith("Tốc độ game", labels[0]);
            StringAssert.StartsWith("Tua nhanh", labels[1]);
            StringAssert.StartsWith("Ô FPS", labels[2]);
            StringAssert.StartsWith("Ô log nổi", labels[3]);
            StringAssert.StartsWith("Bộ nhớ", labels[4]);
            StringAssert.Contains("Nâng cao (", labels[5]);
            Assert.AreEqual(6, labels.Count, "PlayerPrefs / SDK / dọn bộ nhớ nằm trong Nâng cao, thu gọn");
        }

        /// Bộ nhớ: chỉ đọc, ra `… · GC … MB`; dọn rác in GC trước → sau (luôn hiện, `.Reports()`).
        [Test]
        public void Memory_ReadsASummary_AndGcReports()
        {
            Assert.IsTrue(DebugHub.Execute("mem.used", out var used), used);
            StringAssert.Contains("· GC ", used);
            StringAssert.EndsWith(" MB", used);
            Assert.IsNull(((ValueNode)NodeAt("mem.used")).Set, "chỉ đọc");

            Assert.IsTrue(DebugHub.Execute("mem.gc", out var gc), gc);
            StringAssert.StartsWith("GC: ", gc);
            Assert.IsTrue(NodeAt("mem.gc").advanced);
            Assert.IsTrue(NodeAt("mem.unload").advanced);

            var info = DeviceInfo.Text();
            StringAssert.Contains("Bộ nhớ\n", info);
            StringAssert.Contains("GC dùng / heap: ", info);
        }

        /// Ô log nổi: mỗi log Unity một dòng, giờ + dòng đầu, chữ game qua Escape; log native bỏ qua; vạch lệnh có `›`.
        [Test]
        public void LogOverlay_FormatsUnityLogsOnly_OneLineEach()
        {
            var time = new System.DateTime(2026, 12, 2, 9, 5, 7);
            var text = LogOverlay.Format(new[]
            {
                new LogEntry(1, time, LogType.Error, "hỏng <b>x</b>\nstack", null, LogKind.Log, LogSource.Unity),
                new LogEntry(2, time, LogType.Log, "từ SDK", null, LogKind.Log, LogSource.Native, "AppLovin"),
                new LogEntry(3, time, LogType.Log, "coin.add 100", null, LogKind.Command, LogSource.Unity),
            });
            var lines = text.Split('\n');
            Assert.AreEqual(2, lines.Length);
            StringAssert.Contains("09:05:07", lines[0]);
            StringAssert.Contains(LogText.Escape("hỏng <b>x</b>"), lines[0]);
            StringAssert.DoesNotContain("stack", text);
            StringAssert.DoesNotContain("từ SDK", text);
            StringAssert.Contains("› ", lines[1]);
            Assert.AreEqual(string.Empty, LogOverlay.Format(new LogEntry[0]));
        }

        [Test]
        public void TimeSkip_HasMinutePresets_AndSaneDefaults()
        {
            panel.ShowFromRoot(CommandsPage.Root());
            var row = TestPanel.SectionRows(panel, CommandsPage.SYSTEM_SECTION)
                .First(r => TestPanel.Plain(r.label.text).StartsWith("Tua nhanh"));

            Assert.IsTrue(row.TryGetComponent<ChipStrip>(out var strip));
            Assert.AreEqual("+1 phút", strip.TextOf(0).text);
            Assert.AreEqual("+10 phút", strip.TextOf(1).text);
            Assert.AreEqual("60", row.Inline.Args[0].text);
            Assert.AreEqual("10", row.Inline.Args[1].text);
        }

        /// Tốc độ game: ô số (−/+, gõ tốc độ bất kỳ) và nút đặt sẵn ×0.5 ×1 ×2 ×5 dưới nhãn. Số âm / quá trần báo lỗi, không đổi gì.
        [Test]
        public void TimeScale_IsANumberRow_WithMultiplierPresets_AndTakesAnySpeed()
        {
            panel.ShowFromRoot(CommandsPage.Root());
            DebugHubRow Row() => TestPanel.SectionRows(panel, CommandsPage.SYSTEM_SECTION)
                .First(r => TestPanel.Plain(r.label.text).StartsWith("Tốc độ game"));
            Assert.IsNotNull(Row().Inline.Value, "ô số gõ tay được");
            Assert.IsTrue(Row().TryGetComponent<ChipStrip>(out var strip));
            CollectionAssert.AreEqual(new[] { "×0.5", "×1", "×2", "×5" },
                Enumerable.Range(0, strip.Chips.Count).Select(i => strip.TextOf(i).text).ToArray());

            strip.Chips[2].onClick.Invoke();
            Assert.AreEqual(2f, Time.timeScale);

            Assert.IsTrue(DebugHub.Execute("time.scale 0.25"));
            Assert.AreEqual(0.25f, Time.timeScale);
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("Tốc độ phải từ 0"));
            Assert.IsFalse(DebugHub.Execute("time.scale -1", out _));
            Assert.AreEqual(0.25f, Time.timeScale);

            panel.Refresh();
            StringAssert.Contains("×0.25", TestPanel.SectionHeaderRow(panel, CommandsPage.SYSTEM_SECTION).label.text,
                "tóm tắt của nhóm");
        }

        /// Ghim / dòng Gần đây lưu từ bản Tốc độ game là bốn nút chọn (`time.scale ×2`) vẫn chạy: đọc lên là `time.scale 2`.
        [Test]
        public void TimeScale_LegacyMultiplierArguments_UpgradeOnLoad()
        {
            Assert.AreEqual("2", LegacyArguments.Upgrade("time.scale", "×2"));
            Assert.AreEqual("0.5", LegacyArguments.Upgrade("Time.Scale", "x0.5"));
            Assert.AreEqual("0.25", LegacyArguments.Upgrade("time.scale", "0.25"), "đã là số: để nguyên");
            Assert.AreEqual("×abc", LegacyArguments.Upgrade("time.scale", "×abc"), "không phải số: để parse báo lỗi");
            Assert.AreEqual("×2", LegacyArguments.Upgrade("coin.add", "×2"), "lệnh khác không đụng");

            Assert.IsTrue(Pins.TryParse("time.scale ×2", out var pin));
            Assert.AreEqual("2", pin.Arguments);
            Assert.IsTrue(Pins.TryResolve(pin, out var entry));
            Assert.IsTrue(DebugRegistry.RunEntry(entry, pin.Values(), out var message), message);
            Assert.AreEqual(2f, Time.timeScale);
        }

        [Test]
        public void Palette_FindsBuiltins_ByVietnameseName()
        {
            var items = PaletteSearch.Build("tốc độ", null);
            Assert.IsTrue(items.Exists(item => item.Entry != null && item.Entry.Path == "time.scale"));
        }
    }
}
