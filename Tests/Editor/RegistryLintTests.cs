using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hlight.Debug.Hub.Tests
{
    /// Nhắc trong Editor khi trang Lệnh dựng: nhóm quá 12 dòng, nhãn dài quá 28 ký tự, từ 3 lệnh cùng thư mục chỉ khác số. Cảnh báo
    /// (không lỗi), một lần mỗi chỗ.
    public class RegistryLintTests
    {
        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            registered.Clear();
            RegistryLint.Reset();
            panel = TestPanel.Build();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var node in registered) DebugHub.Remove(node);
            registered.Clear();
            RegistryLint.Reset();
            TestPanel.Destroy(panel);
            prefs.Restore();
        }

        private void Add(string path, bool advanced = false)
        {
            var node = DebugHub.Add(null, path, null, () => { });
            if (advanced) node.Advanced();
            registered.Add(node);
        }

        [Test]
        public void GroupOverTwelveRows_Warns_Once()
        {
            for (var i = 0; i < 13; i++) Add($"lintg.cmd{(char)('a' + i)}");
            LogAssert.Expect(LogType.Warning, new Regex(@"\[DebugHub\] Nhóm 'lintg' có 13 dòng \(> 12\).*\.Advanced\(\)"));

            panel.ShowFromRoot(CommandsPage.Root());
            Add("lintz.other");
            panel.Refresh();

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void AdvancedRows_DoNotCount()
        {
            for (var i = 0; i < 11; i++) Add($"linta.cmd{(char)('a' + i)}");
            Add("linta.rare1", true);
            Add("linta.rare2", true);

            panel.ShowFromRoot(CommandsPage.Root());

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void LongLabel_Warns()
        {
            Add("lintl.Một nhãn rất dài vượt quá hai mươi tám ký tự");
            LogAssert.Expect(LogType.Warning, new Regex(@"Nhãn 'Một nhãn rất dài.*\(lintl\..*\) dài \d+ ký tự \(> 28\)"));

            panel.ShowFromRoot(CommandsPage.Root());

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void SiblingsThatDifferOnlyByNumbers_SuggestPresets()
        {
            Add("lintn.+100 Coin");
            Add("lintn.+1000 Coin");
            Add("lintn.+10000 Coin");
            Add("lintn.Coin = 0");
            LogAssert.Expect(LogType.Warning, new Regex(@"3 lệnh trong 'lintn' chỉ khác số .*\.Presets\(\)"));

            panel.ShowFromRoot(CommandsPage.Root());

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void TwoNumberedSiblings_AreFine()
        {
            Add("lintt.Level 1");
            Add("lintt.Level 2");
            Add("lintu.Level 3");

            panel.ShowFromRoot(CommandsPage.Root());

            LogAssert.NoUnexpectedReceived();
        }
    }
}
