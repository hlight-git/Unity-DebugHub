using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// P4 (uitk-mainline): màu mới của bản bus-go (lên cò đỏ, viền dòng chọn, ghim chưa ghim, dòng kết quả, chip dock, nút chọn đang
    /// bật…) là biến `--hub-*` của Tokens.uss — một USS kéo vào Theme Override đổi được, như `ThemeOverride_AlsoRecolorsRichText` với màu
    /// rich text. Fixture ThemeTokens.uss gán mỗi token một màu thuần để nhận ra.
    public class ThemeTokensTests
    {
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;
        private PinDock dock;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            panel = TestPanel.Build();
            var probe = AssetDatabase.LoadAssetAtPath<StyleSheet>("Packages/com.hlight.debug-hub/Tests/Editor/Fixtures/ThemeTokens.uss");
            Assert.IsNotNull(probe);
            typeof(HubDocument).GetField("themeOverride", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(panel.GetComponentInParent<HubDocument>(true), probe);
        }

        [TearDown]
        public void TearDown()
        {
            dock?.Release();
            dock = null;
            TestPanel.Destroy(panel);
            prefs.Restore();
            Palette.ResetColors();
        }

        /// Màu 8-bit làm tròn khác 1e-5 của so sánh Color của Unity: so từng kênh với sai số 0.01.
        private static void AssertColor(Color expected, Color actual, string what)
        {
            Assert.AreEqual(expected.r, actual.r, 0.01f, what + " (r)");
            Assert.AreEqual(expected.g, actual.g, 0.01f, what + " (g)");
            Assert.AreEqual(expected.b, actual.b, 0.01f, what + " (b)");
        }

        [Test]
        public void ThemeOverride_RecolorsArmedRow_FocusRing_IdlePin_AndTheResultLine()
        {
            panel.Show(new DebugPage("Theme", page =>
            {
                page.AddAction("Wipe", () => { }, confirm: true);
                page.AttachPin(PinTarget.Dead(new Pins.Pin("theme.wipe", string.Empty)));
            }));
            var row = TestPanel.Rows(panel)[0];
            TestPanel.Click(row.button);
            panel.FocusRow(row);
            panel.ShowReport("xong", false);
            TestPanel.Layout(panel);

            AssertColor(Color.red, row.Q(className: "row__armed").resolvedStyle.backgroundColor, "--hub-armed");
            AssertColor(Color.green, row.Q(className: "row__focus").resolvedStyle.borderTopColor, "--hub-focus");
            AssertColor(Color.blue, row.Pin.Icon.Q(className: "icon").resolvedStyle.color, "--hub-pin-idle");
            AssertColor(new Color(1f, 1f, 0f), panel.Toast.View.resolvedStyle.backgroundColor, "--hub-result");
        }

        [Test]
        public void ThemeOverride_RecolorsDockChips_AndTheSelectedChipOfARow()
        {
            Pins.Add("theme.gone", string.Empty);
            var bubble = TestPanel.BubbleOf(panel);
            dock = PinDock.Create(panel, () => bubble, () => true, () => false);
            dock.Tick(0f);
            panel.Show(new DebugPage("Theme", page => page.AddChipRow(new[] { "Của tôi", "Bộ 1" }, 0, _ => { })));
            TestPanel.Layout(panel);
            TestPanel.Layout(dock.Chips[0].Root);

            AssertColor(Color.magenta, dock.Chips[0].Root.resolvedStyle.backgroundColor, "--hub-dock-chip");
            var chip = TestPanel.Rows(panel)[0].Chips.Chips[0];
            AssertColor(Color.cyan, chip.resolvedStyle.backgroundColor, "--hub-raised (chip đang chọn của hàng bộ ghim)");
        }
    }
}
