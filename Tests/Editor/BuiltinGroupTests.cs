using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hlight.Debug.Hub.Tests
{
    /// Lệnh có sẵn của hub trên trang chủ: tên tiếng Việt (Label) mà path giữ nguyên, một nhóm **Hệ thống** cuối trang (PlayerPrefs,
    /// SDK ở Nâng cao), Tua nhanh có +1 phút / +10 phút, Tốc độ game chọn ×0.5 ×1 ×2 ×5.
    ///
    /// P2 (uitk-mainline): mới mang phần không vẽ; test cần lớp UI còn ở `ugui-final` (xem reports/uitk-mainline/tests.csv).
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
