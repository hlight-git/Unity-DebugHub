using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Hlight.Debug.Hub.Tests
{
    /// Mục "Vừa chạy" ở gốc Commands (spec ⑧ §3.4): lệnh vừa chạy hiện ở đầu, bấm là chạy lại qua đúng cửa.
    public class RecentCommandsTests
    {
        private DebugHubPanel panel;
        private readonly List<DebugNode> registered = new();
        private int pings;

        [SetUp]
        public void SetUp()
        {
            panel = TestPanel.Build();
            pings = 0;
            registered.Add(DebugHub.Add(null, "recenttest.ping", "Đếm.", () => pings++));
            registered.Add(DebugHub.Add<int>(null, "recenttest.take", "Nhận số.", amount => { }));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var node in registered) DebugHub.Remove(node);
            registered.Clear();
            RecentCommands.Clear();
            TestPanel.Destroy(panel);
        }

        private DebugRegistry.Entry Entry(string path) => DebugRegistry.All.First(e => e.Path == path);

        [Test]
        public void NothingRunYet_NoSection()
        {
            panel.ShowFromRoot(CommandsPage.Root());
            Assert.IsFalse(TestPanel.LabelsOf(panel).Any(l => l.Contains("Vừa chạy")));
        }

        [Test]
        public void RanCommand_ShowsAtTheTop_AndTappingRunsItAgain()
        {
            CommandsPage.RunNow(panel, Entry("recenttest.ping"), new string[0]);
            Assert.AreEqual(1, pings);

            panel.ShowFromRoot(CommandsPage.Root());
            var labels = TestPanel.LabelsOf(panel);
            var section = labels.FindIndex(l => l == "Vừa chạy");
            Assert.GreaterOrEqual(section, 0, string.Join(" | ", labels));
            Assert.IsTrue(labels[section + 1].Contains("recenttest.ping"), labels[section + 1]);
            Assert.IsTrue(labels.Contains("Tất cả"), "có mục Vừa chạy thì cây lệnh có tiêu đề riêng");

            TestPanel.ClickRowContaining(panel, "recenttest.ping");
            Assert.AreEqual(2, pings);
        }

        [Test]
        public void SameLineTwice_IsOneRow_ShowsArguments_AndKeepsTheNewestFirst()
        {
            CommandsPage.RunNow(panel, Entry("recenttest.take"), new[] { "5" });
            CommandsPage.RunNow(panel, Entry("recenttest.ping"), new string[0]);
            CommandsPage.RunNow(panel, Entry("recenttest.take"), new[] { "5" });

            var live = RecentCommands.Live();
            CollectionAssert.AreEqual(new[] { "recenttest.take 5", "recenttest.ping" }, live.Select(r => r.Line).ToArray());
        }

        [Test]
        public void FailedRun_SaysWhyUnderTheLine()
        {
            CommandsPage.RunNow(panel, Entry("recenttest.take"), new[] { "abc" });
            panel.ShowFromRoot(CommandsPage.Root());

            var row = TestPanel.Rows(panel).First(r => r.label.text.Contains("recenttest.take"));
            Assert.IsTrue(row.desc.Shown());
            StringAssert.Contains("vừa xong", row.desc.text);
            StringAssert.Contains("<color=", row.desc.text, "lỗi tô màu");
        }

        [Test]
        public void RemovedCommand_DropsOutOfTheList()
        {
            CommandsPage.RunNow(panel, Entry("recenttest.ping"), new string[0]);
            DebugHub.Remove(registered[0]);

            Assert.IsEmpty(RecentCommands.Live());
        }

        [Test]
        public void KeepsAtMostCapacity_ShowsAtMostShown()
        {
            for (var i = 0; i < RecentCommands.CAPACITY + 2; i++)
                CommandsPage.RunNow(panel, Entry("recenttest.take"), new[] { i.ToString() });

            Assert.AreEqual(RecentCommands.SHOWN, RecentCommands.Live().Count);
            Assert.AreEqual($"recenttest.take {RecentCommands.CAPACITY + 1}", RecentCommands.Live()[0].Line);
        }
    }
}
