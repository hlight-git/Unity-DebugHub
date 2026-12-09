using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Hlight.Debug.Hub.Tests
{
    /// Mục Gần đây của trang Lệnh (thay nút repeat): luật ghi, khử trùng, giới hạn 6, nhớ qua phiên, chuyển khoá cũ,
    /// ẩn khi lệnh chưa đăng ký, chạy lại qua đúng luồng của trang Lệnh.
    ///
    /// P3c (uitk-mainline): dòng Gần đây trên trang Lệnh port từ `ugui-final`; icon chạy lại đọc row.lead.
    public class RecentsTests
    {
        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;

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
            if (panel) TestPanel.Destroy(panel);
            prefs.Restore();
        }

        private T Track<T>(T node) where T : DebugNode
        {
            registered.Add(node);
            return node;
        }

        private static List<string> Lines() => Recents.All.Select(item => item.Line).ToList();

        [Test]
        public void ActionsAndAssignments_AreRecorded_MostRecentFirst()
        {
            var level = 0;
            var scale = 1f;
            Track(DebugHub.Add(null, "recent.next", "d", () => { }));
            Track(DebugHub.Add<int>(null, "recent.goto", "d", v => level = v));
            Track(DebugHub.AddValue(null, "recent.scale", "d", () => scale, v => scale = v));

            DebugHub.Execute("recent.next", out _);
            DebugHub.Execute("recent.goto 5", out _);
            DebugHub.Execute("recent.scale 2", out _);
            DebugHub.Execute("recent.scale", out _);   // chỉ đọc: không ghi

            CollectionAssert.AreEqual(new[] { "recent.scale 2", "recent.goto 5", "recent.next" }, Lines());
            Assert.IsTrue(Recents.All[0].IsValue);
        }

        /// Chạy lại một dòng y hệt thì dời lên đầu, không thêm bản thứ hai; khác đối số là dòng khác.
        [Test]
        public void SameLine_MovesToTheTop_DifferentArgumentsAreDistinct()
        {
            Track(DebugHub.Add<int>(null, "recent.goto", "d", _ => { }));
            Track(DebugHub.Add(null, "recent.next", "d", () => { }));

            DebugHub.Execute("recent.goto 5", out _);
            DebugHub.Execute("recent.next", out _);
            DebugHub.Execute("recent.goto 6", out _);
            DebugHub.Execute("recent.goto 5", out _);

            CollectionAssert.AreEqual(new[] { "recent.goto 5", "recent.goto 6", "recent.next" }, Lines());
        }

        /// Một value chỉ một mục: gán lần sau thay giá trị cũ.
        [Test]
        public void AssigningAValueAgain_ReplacesItsEntry()
        {
            var scale = 1f;
            Track(DebugHub.AddValue(null, "recent.scale", "d", () => scale, v => scale = v));
            Track(DebugHub.Add(null, "recent.next", "d", () => { }));

            DebugHub.Execute("recent.scale 2", out _);
            DebugHub.Execute("recent.next", out _);
            DebugHub.Execute("recent.scale 3", out _);

            CollectionAssert.AreEqual(new[] { "recent.scale 3", "recent.next" }, Lines());
        }

        /// Công tắc bật/tắt ngay trên dòng của nó: không vào Gần đây (cả qua Execute).
        [Test]
        public void BoolSwitches_AreNotRecorded()
        {
            var on = false;
            Track(DebugHub.AddValue(null, "recent.flag", "d", () => on, v => on = v));

            DebugHub.Execute("recent.flag true", out _);

            Assert.IsTrue(on);
            Assert.AreEqual(0, Recents.All.Count);
        }

        [Test]
        public void KeepsTheSixLatest()
        {
            Track(DebugHub.Add<int>(null, "recent.goto", "d", _ => { }));
            for (var i = 1; i <= 8; i++) DebugHub.Execute($"recent.goto {i}", out _);

            Assert.AreEqual(Recents.MAX, Recents.All.Count);
            Assert.AreEqual("recent.goto 8", Recents.All[0].Line);
            Assert.AreEqual("recent.goto 3", Recents.All[Recents.MAX - 1].Line);
        }

        /// Đối số có khoảng trắng (quote) và path có khoảng trắng (iKit.Cheat đổi dấu cách thành no-break space) vẫn
        /// chạy lại được: path và đối số lưu tách riêng, nhớ qua phiên.
        [Test]
        public void SurvivesARestart_WithSpacesInPathAndArguments()
        {
            string said = null;
            var path = "recent.+100 Coin";
            var coins = 0;
            Track(DebugHub.Add(null, path, "d", () => coins += 100));
            Track(DebugHub.Add<string>(null, "recent.say", "d", v => said = v));

            DebugHub.Execute("recent.say \"xin chào\"", out _);
            Assert.IsTrue(DebugRegistry.Find(path, 0, out var entry));
            Assert.IsTrue(DebugRegistry.RunEntry(entry, new string[0], out _));

            Recents.Unload();   // như mở app lại: đọc từ PlayerPrefs

            var available = Recents.Available();
            Assert.AreEqual(2, available.Count);
            Assert.AreEqual(path, available[0].Item.Path);
            Assert.AreEqual(0, available[0].Item.Values().Length);
            CollectionAssert.AreEqual(new[] { "xin chào" }, available[1].Item.Values());
            said = null;
            Assert.IsTrue(DebugRegistry.RunEntry(available[1].Entry, available[1].Item.Values(), out _));
            Assert.AreEqual("xin chào", said);
            Assert.AreEqual(100, coins);
        }

        /// Mục lưu từ bản Tốc độ game là bốn nút chọn (`time.scale ×2`) đọc lên theo cú pháp hiện tại (`2`), các mục khác giữ nguyên.
        [Test]
        public void LegacyArguments_AreUpgradedOnLoad()
        {
            HubStore.SetString(Recents.KEY,
                "{\"items\":[{\"path\":\"time.scale\",\"args\":\"×2\",\"value\":true},{\"path\":\"coin.add\",\"args\":\"×2\",\"value\":false}]}");
            Recents.Unload();

            CollectionAssert.AreEqual(new[] { "time.scale 2", "coin.add ×2" }, Lines());
        }

        /// Lệnh của scene đã rời (owner bị huỷ): mục ẩn, không xoá; đăng ký lại là hiện lại.
        [Test]
        public void EntriesOfUnregisteredCommands_AreHidden_NotDeleted()
        {
            var owner = new GameObject("recent owner");
            try
            {
                DebugHub.Add(owner, "recent.scene", "d", () => { });
                DebugHub.Execute("recent.scene", out _);
                Assert.AreEqual(1, Recents.Available().Count);

                Object.DestroyImmediate(owner);

                Assert.AreEqual(0, Recents.Available().Count, "chưa đăng ký thì ẩn");
                Assert.AreEqual(1, Recents.All.Count, "nhưng không xoá");

                Track(DebugHub.Add(null, "recent.scene", "d", () => { }));
                Assert.AreEqual(1, Recents.Available().Count);
            }
            finally
            {
                if (owner) Object.DestroyImmediate(owner);
            }
        }

        /// Lần đầu chạy bản có Gần đây: lệnh cuối của nút repeat thành mục đầu, khoá cũ bị xoá.
        [Test]
        public void LegacyLastCommand_SeedsTheFirstEntry_ThenIsDeleted()
        {
            Track(DebugHub.Add<int>(null, "recent.goto", "d", _ => { }));
            Track(DebugHub.Add(null, "recent.next", "d", () => { }));
            DebugHub.Execute("recent.next", out _);
            HubStore.SetString(Recents.LEGACY_KEY, "recent.goto 7");
            HubStore.SetString(Recents.LEGACY_BUTTON_KEY, "1");
            Recents.Unload();

            CollectionAssert.AreEqual(new[] { "recent.goto 7", "recent.next" }, Lines());
            Assert.IsFalse(HubStore.HasKey(Recents.LEGACY_KEY));
            Assert.IsFalse(HubStore.HasKey(Recents.LEGACY_BUTTON_KEY), "cờ bật nút repeat cũ cũng xoá");

            Recents.Unload();
            CollectionAssert.AreEqual(new[] { "recent.goto 7", "recent.next" }, Lines(), "đã lưu theo định dạng mới");
        }

        /// Dòng Gần đây: `tên đối số`, value là `tên = giá trị`, dòng phụ là nhóm; mục ẩn không có dòng. Icon chạy lại ở đầu dòng.
        [Test]
        public void RecentRows_ShowNameAndArguments_OnTheCommandPage()
        {
            var scale = 1f;
            Track(DebugHub.Add<int>(null, "recent.goto", "d", _ => { }));
            Track(DebugHub.AddValue(null, "recent.scale", "d", () => scale, v => scale = v));
            DebugHub.Execute("recent.goto 5", out _);
            DebugHub.Execute("recent.scale 2", out _);
            Recents.Record("recent.gone", string.Empty, false);   // lệnh không đăng ký

            panel = TestPanel.Build();
            panel.Show(CommandsPage.Root());

            var rows = TestPanel.SectionRows(panel, "Gần đây");
            var labels = rows.ConvertAll(row => TestPanel.Plain(row.label.text));
            Assert.AreEqual(2, labels.Count);
            StringAssert.StartsWith("scale = 2", labels[0]);
            StringAssert.StartsWith("goto 5", labels[1]);
            StringAssert.Contains("recent", labels[1], "dòng phụ là nhóm của lệnh");
            Assert.AreEqual("2", TestPanel.SectionHeaderRow(panel, "Gần đây").detail.text, "số mục chỉ đếm mục đang hiện");
            Assert.IsNotNull(rows[0].lead, "icon chạy lại đầu dòng");
            Assert.AreEqual(DebugHubIcon.Symbol.Replay, rows[0].lead.symbol);
        }

        [Test]
        public void EmptyRecents_HaveNoSection()
        {
            Track(DebugHub.Add(null, "recent.next", "d", () => { }));
            panel = TestPanel.Build();
            panel.Show(CommandsPage.Root());

            Assert.IsFalse(panel.SectionIds.Contains(CommandsPage.RECENT_SECTION), "chưa chạy gì: không tốn tiêu đề cho chỗ trống");
        }

        /// Bấm một dòng Gần đây: chạy lại đúng đối số, qua luồng của trang Lệnh — `.Confirms()` thì bấm hai lần ngay trên dòng
        /// (lần đầu lên cò, lần hai chạy), không qua trang xác nhận.
        [Test]
        public void ClickingARecentRow_RunsItAgain_AfterAnInlineConfirm()
        {
            var got = 0;
            Track(DebugHub.Add<int>(null, "recent.wipe", "d", v => got = v).Confirms().Stays());
            DebugHub.Execute("recent.wipe 3", out _);
            got = 0;

            panel = TestPanel.Build();
            panel.Show(CommandsPage.Root());
            TestPanel.ClickRowInSection(panel, "Gần đây", "wipe 3");

            Assert.AreEqual(0, got, "bấm lần đầu chỉ lên cò");
            Assert.AreEqual(1, panel.StackDepth, "không mở trang xác nhận");
            StringAssert.StartsWith("Bấm lần nữa: ", panel.ArmedRow.label.text);

            TestPanel.ClickRowInSection(panel, "Gần đây", "wipe 3");
            Assert.AreEqual(3, got);
            Assert.IsNull(panel.ArmedRow);
        }

        /// Chạy lệnh xong trang Lệnh xin một nhịp làm mới (giá trị đang hiện đổi theo). Nhịp đó không được đảo thứ tự Gần đây:
        /// bấm lại đúng chỗ cũ phải chạy lại đúng lệnh cũ, không phải lệnh vừa trôi vào chỗ đó. Lần điều hướng sau mới xếp lại.
        [Test]
        public void RefreshAfterARun_KeepsRecentOrder_UntilTheNextNavigation()
        {
            var ranA = 0;
            var ranB = 0;
            Track(DebugHub.Add(null, "recent.alpha", "d", () => ranA++).Stays());
            Track(DebugHub.Add(null, "recent.bravo", "d", () => ranB++).Stays());
            DebugHub.Execute("recent.alpha", out _);
            DebugHub.Execute("recent.bravo", out _);
            ranA = ranB = 0;

            panel = TestPanel.Build();
            panel.Show(CommandsPage.Root());
            List<string> RecentLabels() => TestPanel.SectionRows(panel, "Gần đây").ConvertAll(row => TestPanel.Plain(row.label.text));
            StringAssert.StartsWith("bravo", RecentLabels()[0]);

            TestPanel.ClickRowInSection(panel, "Gần đây", "alpha");
            Assert.AreEqual(1, ranA);
            Assert.IsTrue(panel.TickLive(1000f), "lệnh xin một nhịp làm mới");
            var labels = RecentLabels();
            StringAssert.StartsWith("bravo", labels[0], "làm mới không đảo thứ tự");
            StringAssert.StartsWith("alpha", labels[1]);

            TestPanel.ClickRowInSection(panel, "Gần đây", "alpha");
            Assert.AreEqual(2, ranA, "chỗ cũ vẫn là lệnh cũ");
            Assert.AreEqual(0, ranB);

            panel.ShowFromRoot(CommandsPage.Root());
            StringAssert.StartsWith("alpha", RecentLabels()[0], "điều hướng thì xếp lại: mới nhất lên đầu");
        }

        /// Lệnh chưa có trong Gần đây chạy lúc panel mở: nhịp làm mới không chèn dòng mới lên đầu trang (đẩy mọi row bên dưới
        /// xuống dưới ngón tay).
        [Test]
        public void RefreshAfterARun_DoesNotInsertANewRecentRow()
        {
            Track(DebugHub.Add(null, "recent.alpha", "d", () => { }).Stays());
            Track(DebugHub.Add(null, "recent.bravo", "d", () => { }).Stays());
            DebugHub.Execute("recent.alpha", out _);

            panel = TestPanel.Build();
            panel.Show(CommandsPage.Root());
            Assert.AreEqual(1, TestPanel.SectionRows(panel, "Gần đây").Count);

            DebugHub.Execute("recent.bravo", out _);
            panel.RefreshLater();
            Assert.IsTrue(panel.TickLive(1000f));
            Assert.AreEqual(1, TestPanel.SectionRows(panel, "Gần đây").Count, "làm mới không thêm dòng");

            panel.ShowFromRoot(CommandsPage.Root());
            Assert.AreEqual(2, TestPanel.SectionRows(panel, "Gần đây").Count);
        }
    }
}
