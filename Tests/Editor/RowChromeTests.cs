using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Mô tả và phần phụ của row: dòng phụ một dòng (Gọn) / tối đa hai dòng (Thoáng) cắt `…`, tooltip mô tả đầy đủ sau 0,45 s rê
    /// chuột, dòng đầu của menu giữ dòng, nút `…` chỉ hiện khi rê ở Gọn, row sáng khi rê (chỉ Gọn), thụt bậc, loé khi chạy.
    ///
    /// P3a (uitk-mainline): viết lại từ bản uGUI — đo bằng MeasureTextSize của chính nhãn thay cho TMP GetPreferredValues; cắt `…`
    /// là max-height + text-overflow của nhãn (class row__label--clamped); rê chuột là row.Light()/Unlight() (PointerEnter/Leave).
    public class RowChromeTests
    {
        private const string LONG =
            "Mô tả rất dài để thử cắt dòng: nhảy tới level đã chọn, level phải có trong bộ level đang cài, không thì báo lỗi ở dòng kết quả và không đổi gì cả.";

        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;
        private float now;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            registered.Clear();
            now = 0f;
            DebugHubPanel.Clock = () => now;
            HubDensity.HoverAvailable = true;
            panel = TestPanel.Build();
            // Một cột: row hẹp ở Gọn không ghép đôi (lưới có test riêng ở DensityTests).
            panel.GridMinWindowWidth = float.MaxValue;
        }

        [TearDown]
        public void TearDown()
        {
            DebugHubPanel.Clock = () => Time.unscaledTime;
            HubDensity.HoverAvailable = !Application.isMobilePlatform;
            foreach (var node in registered) DebugHub.Remove(node);
            registered.Clear();
            TestPanel.Destroy(panel);
            prefs.Restore();
        }

        private T Track<T>(T node) where T : DebugNode
        {
            registered.Add(node);
            return node;
        }

        private DebugHubRow Row(string section, string name)
        {
            var row = TestPanel.SectionRows(panel, section).FirstOrDefault(r => TestPanel.Plain(r.label.text).StartsWith(name));
            Assert.IsNotNull(row, $"không thấy row \"{name}\" trong mục \"{section}\"");
            return row;
        }

        private static float Height(Label label, string text) =>
            label.MeasureTextSize(text, label.contentRect.width, VisualElement.MeasureMode.Exactly, 0f,
                VisualElement.MeasureMode.Undefined).y;

        /// Mở mục rồi layout hai lượt: lượt đầu cho bề ngang, GeometryChanged của nhãn kẹp dòng phụ, lượt hai áp chiều cao.
        private void Show(DebugHubDensity density, string section)
        {
            panel.Density = density;
            panel.ShowFromRoot(CommandsPage.Root());
            TestPanel.SectionRows(panel, section);
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);
        }

        [Test]
        public void Compact_LongDescription_IsOneLine_WithEllipsis()
        {
            Track(DebugHub.Add(null, "chrome.go", LONG, () => { }).Stays());
            Track(DebugHub.Add(null, "chrome.short", "Ngắn.", () => { }).Stays());
            Show(DebugHubDensity.Compact, "chrome");

            var row = Row("chrome", "go");
            var label = row.label;
            var oneLine = Height(label, "go\n<size=90%>Ặgỷ</size>");
            Assert.IsTrue(label.ClassListContains("row__label--clamped"), "cắt `…`");
            Assert.LessOrEqual(label.layout.height, oneLine + 2f, "nhãn + đúng một dòng mô tả");
            Assert.IsTrue(row.TooltipNeeded);
            Assert.AreEqual(LONG, row.Tooltip);

            Assert.IsFalse(Row("chrome", "short").TooltipNeeded, "mô tả ngắn không cần tooltip");
        }

        [Test]
        public void Comfy_LongDescription_IsAtMostTwoLines()
        {
            Track(DebugHub.Add(null, "chrome.go", LONG + " " + LONG, () => { }).Stays());
            Show(DebugHubDensity.Comfy, "chrome");

            var label = Row("chrome", "go").label;
            var twoLines = Height(label, "go\n<size=90%>Ặgỷ\nẶgỷ</size>");
            Assert.IsTrue(label.ClassListContains("row__label--clamped"));
            Assert.LessOrEqual(label.layout.height, twoLines + 2f);
            Assert.Greater(label.layout.height, Height(label, "go\n<size=90%>Ặgỷ</size>") + 2f, "Thoáng: hai dòng, không phải một");
        }

        [Test]
        public void Tooltip_ShowsAfterTheHoverDelay_AndHidesOnExit()
        {
            Track(DebugHub.Add(null, "chrome.go", LONG, () => { }).Stays());
            Show(DebugHubDensity.Compact, "chrome");
            var row = Row("chrome", "go");

            row.Light();
            now = DebugHubPanel.TOOLTIP_DELAY - 0.1f;
            panel.TickTimers();
            Assert.IsFalse(panel.TooltipShown, "chưa đủ 0,45 s");

            now = DebugHubPanel.TOOLTIP_DELAY + 0.01f;
            panel.TickTimers();
            Assert.IsTrue(panel.TooltipShown);
            Assert.AreEqual(LONG, panel.TooltipText);

            row.Unlight();
            Assert.IsFalse(panel.TooltipShown);

            row.Light();
            now += 1f;
            panel.TickTimers();
            Assert.IsTrue(panel.TooltipShown);
            TestPanel.ScrollOf(panel).verticalScroller.value += 1f;
            Assert.IsFalse(panel.TooltipShown, "cuộn là ẩn");
        }

        [Test]
        public void Tooltip_ShowsTheDescription_WhenShowsReplacedIt()
        {
            Track(DebugHub.Add(null, "chrome.lv", "Nhảy tới level", () => { }).Stays().Shows(() => "đang ở 12"));
            Show(DebugHubDensity.Compact, "chrome");
            var row = Row("chrome", "lv");
            Assert.IsTrue(row.TooltipNeeded);

            row.Light();
            now = 1f;
            panel.TickTimers();
            Assert.AreEqual("Nhảy tới level", panel.TooltipText);
        }

        [Test]
        public void MoreButton_Compact_OnlyWhileHovered_ComfyAlways()
        {
            var count = 1;
            Track(DebugHub.AddValue(null, "chrome.count", "d", () => count, v => count = v));
            Show(DebugHubDensity.Compact, "chrome");
            var row = Row("chrome", "count");
            // Panel EditMode tự gửi PointerEnter khi layout đặt row dưới chỗ chuột của Editor đang nằm: bắt đầu từ "không rê".
            row.Unlight();
            TestPanel.Layout(panel);

            Assert.IsTrue(row.MoreOnHover);
            Assert.AreEqual(Visibility.Hidden, row.more.resolvedStyle.visibility, "Gọn: ẩn khi không rê (vẫn chừa chỗ)");
            Assert.IsTrue(row.more.Shown(), "cột `…` vẫn chiếm chỗ: row không nhảy khi rê");
            row.Light();
            TestPanel.Layout(panel);
            Assert.AreEqual(Visibility.Visible, row.more.resolvedStyle.visibility);
            row.Unlight();
            TestPanel.Layout(panel);
            Assert.AreEqual(Visibility.Hidden, row.more.resolvedStyle.visibility);
            panel.FocusRow(row);
            TestPanel.Layout(panel);
            Assert.AreEqual(Visibility.Visible, row.more.resolvedStyle.visibility, "chọn bằng phím cũng hiện");

            Show(DebugHubDensity.Comfy, "chrome");
            row = Row("chrome", "count");
            Assert.IsFalse(row.MoreOnHover);
            Assert.AreEqual(Visibility.Visible, row.more.resolvedStyle.visibility, "Thoáng như cũ");
        }

        [Test]
        public void PinMenu_StartsWithTheFullDescription()
        {
            Track(DebugHub.Add(null, "chrome.go", LONG, () => { }).Stays());
            Show(DebugHubDensity.Comfy, "chrome");
            Assert.IsTrue(DebugRegistry.Find("chrome.go", out var entry));

            panel.OpenPinMenu(PinTarget.Live(entry, "go"));

            var first = TestPanel.Rows(panel).First(r => r.label != null && r.Shown());
            StringAssert.Contains(LONG, first.label.text);
            Assert.IsNull(first.button, "dòng chữ, không bấm được");
        }

        /// Row sáng khi rê chuột — chỉ ở Gọn. Thoáng (ngón tay) thì không: trên màn chạm "enter" đến cùng lúc nhấn, không có "leave"
        /// tới lần chạm sau, row sẽ sáng kẹt. Đổi sang Thoáng lúc đang sáng thì tắt ngay.
        [Test]
        public void Hover_LightsRowsInCompact_AndIsOffInComfy()
        {
            Track(DebugHub.Add(null, "chrome.a", "d", () => { }).Stays());
            Show(DebugHubDensity.Compact, "chrome");
            var row = Row("chrome", "a");
            // Panel EditMode dùng chung giữa các test (cùng PanelSettings): chuột của test trước có thể còn nằm trên chỗ row này vừa
            // dựng, và panel gửi PointerEnter sau lượt layout — tắt trước khi đo màu thường.
            row.Unlight();
            TestPanel.Layout(panel);
            var normal = row.resolvedStyle.backgroundColor;

            row.Light();
            TestPanel.Layout(panel);
            Assert.IsTrue(row.Lit);
            Assert.AreNotEqual(normal, row.resolvedStyle.backgroundColor);
            row.Unlight();
            TestPanel.Layout(panel);
            Assert.AreEqual(normal, row.resolvedStyle.backgroundColor);

            row.Light();
            panel.Density = DebugHubDensity.Comfy;
            Assert.IsFalse(row.Lit, "đổi sang Thoáng: tắt sáng");
            row = Row("chrome", "a");
            row.Light();
            Assert.IsFalse(row.Lit, "ngón tay: không hover (sáng kẹt sau khi chạm)");
        }

        /// Row của nhóm đang mở thụt một bậc (vạch dọc mờ ở lề), row Nâng cao của nhóm thêm một bậc; tiêu đề nhóm không thụt.
        [Test]
        public void GroupRows_AreIndented_AdvancedOneMore()
        {
            Track(DebugHub.Add(null, "chrome.a", "d", () => { }).Stays());
            Track(DebugHub.Add(null, "chrome.rare", "d", () => { }).Stays().Advanced());
            CollapsedSections.Toggle(CommandsPage.AdvancedId("chrome"));
            Show(DebugHubDensity.Comfy, "chrome");

            Assert.AreEqual(0, TestPanel.SectionHeaderRow(panel, "chrome").Indent);
            var a = Row("chrome", "a");
            Assert.AreEqual(1, a.Indent);
            Assert.IsNotNull(a.Q("IndentGuide"));
            Assert.AreEqual(2, Row("chrome", "rare").Indent);
            Assert.Greater(a.label.worldBound.xMin, TestPanel.SectionHeaderRow(panel, "chrome").label.worldBound.xMin + 30f,
                "nhãn dời vào");
        }

        /// Chạy một row: row loé (lớp accent mờ dần).
        [Test]
        public void RunningARow_FlashesIt()
        {
            Track(DebugHub.Add(null, "chrome.go", "d", () => { }).Stays());
            panel.ShowFromRoot(CommandsPage.Root());
            var row = Row("chrome", "go");

            TestPanel.Click(row.button);

            Assert.IsTrue(row.Flashing);
            Assert.IsNotNull(row.Q(FlashOverlay.NAME));
        }

        /// Menu cài đặt của hub dựng trong WithoutRowActions: không gắn `…` cho row giá trị.
        [Test]
        public void WithoutRowActions_LeavesValueRowsWithoutMore()
        {
            var on = false;
            panel.ShowFromRoot(new DebugPage("menu", p =>
            {
                p.WithoutRowActions(() => NodeRenderer.Render(p, Node.Value("flag", () => on, v => on = v), (_, _) => { }));
                NodeRenderer.Render(p, Node.Value("other", () => on, v => on = v), (_, _) => { });
            }));
            var rows = TestPanel.Rows(panel);

            Assert.IsNull(rows[0].more);
            Assert.IsNotNull(rows[1].more);
        }

        /// Ghim chết: nhãn mờ gạch ngang, dòng phụ "chưa có trong cảnh này", bấm được (báo lại ở dòng kết quả).
        [Test]
        public void DeadPin_IsMutedAndStruck_AndStillClickable()
        {
            var clicked = 0;
            panel.ShowFromRoot(new DebugPage("pins", p => p.AddDeadPin("Shots.Gone", () => clicked++)));
            var row = TestPanel.Rows(panel)[0];

            StringAssert.Contains("<s>Shots.Gone</s>", row.label.text);
            StringAssert.Contains("chưa có trong cảnh này", row.label.text);
            TestPanel.Click(row.button);
            Assert.AreEqual(1, clicked);
        }
    }
}
