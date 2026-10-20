using System;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Hợp đồng DebugWidget (spec ⑥ §5, §6): vòng đời qua các lần dựng lại, luật lỗi, chỗ trong row.
    public class WidgetTests
    {
        private DebugHubPanel panel;

        [SetUp]
        public void SetUp() => panel = TestPanel.Build();

        [TearDown]
        public void TearDown() => TestPanel.Destroy(panel);

        private sealed class Counts
        {
            public int Created, Updated, Released;
        }

        private sealed class Probe : DebugWidget
        {
            private readonly Counts counts;
            public VisualElement Element;

            public Probe(Counts counts) => this.counts = counts;

            public override VisualElement Create()
            {
                counts.Created++;
                return Element = new Label("probe");
            }

            public override void Update() => counts.Updated++;

            public override void Release() => counts.Released++;
        }

        private static void Render(DebugHubPanel page, DebugNode node) => NodeRenderer.Render(page, node, (_, _) => { });

        private static DebugPage Live(params DebugNode[] nodes) =>
            new("live", page => { foreach (var node in nodes) Render(page, node); }, live: true);

        [Test]
        public void LivePage_KeepsTheSameWidget_AndUpdatesEachRebuild()
        {
            var counts = new Counts();
            Probe probe = null;
            panel.Show(Live(Node.Widget("A", () => probe = new Probe(counts))));
            var element = probe.Element;

            for (var i = 0; i < 3; i++) panel.Refresh();

            Assert.AreEqual(1, counts.Created);
            Assert.AreEqual(4, counts.Updated, "1 lần ngay sau Create + 3 lần làm mới");
            Assert.AreSame(TestPanel.Rows(panel)[0], element.parent.parent, "đúng element cũ, trong row đang hiện");
        }

        [Test]
        public void LeavingThePage_ReleasesOnce_AndComingBackCreatesAgain()
        {
            var counts = new Counts();
            panel.Show(Live(Node.Widget("A", () => new Probe(counts))));

            panel.Push(new DebugPage("other", page => page.AddText("x")));
            Assert.AreEqual(1, counts.Released);
            Assert.AreEqual(0, panel.WidgetCount);

            panel.Pop();
            Assert.AreEqual(2, counts.Created, "quay lại là Create lại");

            panel.Close();
            Assert.AreEqual(2, counts.Released, "đóng hub cũng Release");
        }

        [Test]
        public void RowGone_ReleasesItsWidget_AndDuplicateLabelsAreTwoWidgets()
        {
            var counts = new Counts();
            var both = true;
            panel.Show(new DebugPage("p", page =>
            {
                Render(page, Node.Widget("A", () => new Probe(counts)));
                if (both) Render(page, Node.Widget("A", () => new Probe(counts)));
            }, live: true));
            Assert.AreEqual(2, counts.Created, "hai row trùng nhãn là hai widget");

            both = false;
            panel.Refresh();

            Assert.AreEqual(1, counts.Released);
            Assert.AreEqual(1, panel.WidgetCount);
        }

        [Test]
        public void CreateThrows_OnlyThatRowIsAnError_LoggedOnce()
        {
            LogAssert.Expect(LogType.Exception, new Regex("create boom"));
            panel.Show(Live(
                Node.Custom("Hỏng", () => throw new InvalidOperationException("create boom")),
                Node.Value("Số", () => 1)));

            for (var i = 0; i < 3; i++) panel.Refresh();

            var labels = TestPanel.LabelsOf(panel);
            Assert.AreEqual(2, labels.Count, "row khác vẫn dựng");
            StringAssert.Contains("Hỏng", labels[0]);
            StringAssert.Contains("create boom", labels[0]);
        }

        [Test]
        public void UpdateThrows_RowBecomesAnError_UpdateNotCalledAgain()
        {
            var calls = 0;
            LogAssert.Expect(LogType.Exception, new Regex("update boom"));
            panel.Show(Live(Node.Custom("Hỏng", () => new Label(), _ =>
            {
                calls++;
                throw new InvalidOperationException("update boom");
            })));

            for (var i = 0; i < 3; i++) panel.Refresh();

            Assert.AreEqual(1, calls);
            StringAssert.Contains("update boom", TestPanel.LabelsOf(panel)[0]);
        }

        /// Create trả null là lỗi của widget, không phải của trang: row đó thành dòng lỗi, các row sau vẫn dựng.
        [Test]
        public void CreateReturnsNull_OnlyThatRowIsAnError_LoggedOnce()
        {
            LogAssert.Expect(LogType.Exception, new Regex("Create trả null"));
            panel.Show(Live(
                Node.Custom("Rỗng", () => null),
                Node.Value("Số", () => 1)));

            for (var i = 0; i < 3; i++) panel.Refresh();

            var labels = TestPanel.LabelsOf(panel);
            Assert.AreEqual(2, labels.Count, "row sau vẫn dựng, không phải 'Trang này bị lỗi'");
            StringAssert.Contains("Rỗng", labels[0]);
            StringAssert.Contains("Create trả null", labels[0]);
        }

        private sealed class LayoutThrows : DebugWidget
        {
            public override WidgetLayout Layout => throw new InvalidOperationException("layout boom");

            public override VisualElement Create() => new Label();
        }

        [Test]
        public void LayoutThrows_OnlyThatRowIsAnError_LoggedOnce()
        {
            LogAssert.Expect(LogType.Exception, new Regex("layout boom"));
            panel.Show(Live(
                Node.Widget("Hỏng", () => new LayoutThrows()),
                Node.Value("Số", () => 1)));

            for (var i = 0; i < 3; i++) panel.Refresh();

            var labels = TestPanel.LabelsOf(panel);
            Assert.AreEqual(2, labels.Count);
            StringAssert.Contains("layout boom", labels[0]);
        }

        /// Update ném ở nhịp sau (không phải lần đầu ngay trong AddWidget): lỗi bắt ở cuối lượt dựng, qua EndWidgets.
        [Test]
        public void UpdateThrowsOnALaterRebuild_LivePage_RowBecomesAnError_UpdateNotCalledAgain()
        {
            var calls = 0;
            LogAssert.Expect(LogType.Exception, new Regex("later boom"));
            panel.Show(Live(Node.Custom("Hỏng", () => new Label(), _ =>
            {
                if (++calls > 1) throw new InvalidOperationException("later boom");
            })));

            for (var i = 0; i < 3; i++) panel.Refresh();

            Assert.AreEqual(2, calls, "lần 2 ném, từ đó hub thôi gọi");
            StringAssert.Contains("later boom", TestPanel.LabelsOf(panel)[0]);
        }

        /// Trang không Live không có nhịp: Update ném ở lượt dựng này thì row lượt này vẫn là widget, nên hub phải xin một
        /// lượt dựng nữa để row thành dòng lỗi (refreshLater), và chỉ một lượt.
        [Test]
        public void UpdateThrowsOnALaterRebuild_StaticPage_AsksOneMoreRefreshToShowTheError()
        {
            var calls = 0;
            LogAssert.Expect(LogType.Exception, new Regex("later boom"));
            panel.Show(new DebugPage("static", page => Render(page, Node.Custom("Hỏng", () => new Label(), _ =>
            {
                if (++calls > 1) throw new InvalidOperationException("later boom");
            }))));
            Assert.IsFalse((bool)TestPanel.Field(panel, "refreshLater"));

            panel.Refresh();

            Assert.AreEqual(2, calls);
            StringAssert.DoesNotContain("later boom", TestPanel.LabelsOf(panel)[0], "lượt này row vẫn là widget");
            Assert.IsTrue((bool)TestPanel.Field(panel, "refreshLater"), "đã xin một lượt dựng nữa");

            panel.Refresh();

            StringAssert.Contains("later boom", TestPanel.LabelsOf(panel)[0]);
            Assert.AreEqual(2, calls);
            Assert.IsFalse((bool)TestPanel.Field(panel, "refreshLater"), "chỉ một lượt, không xin thêm");
        }

        /// Nhịp Live dựng lại row: element đang giữ pointer (nút đang nhấn, slider đang kéo) bị tháo khỏi panel là mất
        /// pointer — cú bấm / cú kéo đứt. Như luật đang gõ: bỏ nhịp tới khi nhả.
        [Test]
        public void LiveRefresh_PausesWhileAPointerIsHeldInTheContent()
        {
            panel.Show(new DebugPage("p", page => page.AddButton("Nút", () => { }), live: true));
            TestPanel.Layout(panel);
            var button = TestPanel.Rows(panel)[0].button;
            Assert.IsFalse(panel.LiveRefreshPaused);

            TestPanel.Mouse(button, EventType.MouseDown, button.worldBound.center);
            Assert.IsTrue(panel.LiveRefreshPaused, "đang nhấn nút trong nội dung");

            TestPanel.Mouse(button, EventType.MouseUp, button.worldBound.center);
            Assert.IsFalse(panel.LiveRefreshPaused);
        }

        /// Button giữ focus sau khi nhả: chỉ ô nhập mới được tính là đang gõ, không thì một cú bấm nút là trang Live hết
        /// làm mới. Còn ô nhập đang focus thì vẫn bỏ nhịp.
        [Test]
        public void LiveRefresh_PausesWhileTypingInAField_ButNotForAFocusedButton()
        {
            panel.Show(new DebugPage("p", page =>
            {
                page.AddButton("Nút", () => { });
                page.AddField("Số", typeof(int), "1", null, _ => { });
            }, live: true));
            TestPanel.Layout(panel);
            var rows = TestPanel.Rows(panel);

            rows[0].button.Focus();
            Assert.IsFalse(panel.LiveRefreshPaused, "nút có focus không phải đang gõ");

            rows[1].input.Focus();
            Assert.IsTrue(panel.LiveRefreshPaused, "đang gõ trong ô nhập");
        }

        /// IntegerField/FloatField cũng là ô nhập, không chỉ TextField: widget của project dùng chúng thì nhịp Live phải
        /// bỏ lượt khi đang gõ, không thì dựng lại giữa chừng là mất ô đang gõ.
        [Test]
        public void LiveRefresh_PausesWhileTypingInAnyTextInput_NotOnlyATextField()
        {
            IntegerField field = null;
            panel.Show(Live(Node.Custom("Số", () => field = new IntegerField())));
            TestPanel.Layout(panel);
            Assert.IsFalse(panel.LiveRefreshPaused);

            field.Q(className: TextInputBaseField<int>.inputUssClassName).Focus();

            Assert.IsTrue(panel.LiveRefreshPaused, "đang gõ trong IntegerField");
        }

        /// Cùng nhãn mà game đổi loại widget giữa hai nhịp: giữ widget cũ là hiện sai loại (Update của nó đọc getter của
        /// loại cũ). Đổi loại = widget mới; cái cũ Release đúng một lần.
        [Test]
        public void SameLabel_ChangingTheWidgetKind_RecreatesTheWidget()
        {
            var kind = true;
            panel.Show(new DebugPage("p", page => Render(page, kind
                ? Node.Progress("X", () => (1f, 2f))
                : Node.Status("X", () => Status.Good("ok"))), live: true));
            Assert.IsNotNull(TestPanel.Rows(panel)[0].Q(className: "widget-progress"));

            kind = false;
            panel.Refresh();

            var row = TestPanel.Rows(panel)[0];
            Assert.IsNotNull(row.Q(className: "widget-status"), "đã đổi sang Status");
            Assert.IsNull(row.Q(className: "widget-progress"), "không còn thanh tiến độ cũ");
            Assert.AreEqual(1, panel.WidgetCount);
        }

        [Test]
        public void SameLabel_ChangingTheWidgetKind_ReleasesTheOldOneOnce()
        {
            var counts = new Counts();
            var kind = true;
            panel.Show(new DebugPage("p", page => Render(page, kind
                ? Node.Widget("X", () => new Probe(counts))
                : Node.Status("X", () => Status.Good("ok"))), live: true));

            kind = false;
            for (var i = 0; i < 3; i++) panel.Refresh();

            Assert.AreEqual(1, counts.Released);
            Assert.AreEqual(1, panel.WidgetCount);
        }

        /// Widget của project giữ trạng thái factory đã bắt lần đầu: hub không gọi lại factory mỗi nhịp (tốn, và nó dựng
        /// instance mới vô ích). Chỉ widget dựng sẵn mới nhận getter của node mới.
        [Test]
        public void ProjectWidget_FactoryIsCalledOnce_NotEveryTick()
        {
            var counts = new Counts();
            var factoryCalls = 0;
            panel.Show(Live(Node.Widget("A", () =>
            {
                factoryCalls++;
                return new Probe(counts);
            })));

            for (var i = 0; i < 3; i++) panel.Refresh();

            Assert.AreEqual(1, factoryCalls);
        }

        [Test]
        public void FactoryReturnsNull_RowIsAnError_WithAReadableMessage()
        {
            LogAssert.Expect(LogType.Exception, new Regex("widget factory trả null"));
            panel.Show(Live(
                Node.Widget("Rỗng", () => null),
                Node.Value("Số", () => 1)));

            var labels = TestPanel.LabelsOf(panel);
            Assert.AreEqual(2, labels.Count);
            StringAssert.Contains("widget factory trả null", labels[0]);
        }

        private sealed class AttachProbe : DebugWidget
        {
            private VisualElement element;
            public bool AttachedAtRelease;

            public override VisualElement Create() => element = new Label("probe");

            public override void Release() => AttachedAtRelease = element.panel != null;
        }

        /// Rời trang: row cũ tháo khỏi panel TRƯỚC khi widget bị Release, như lúc đóng hub — FocusOut / detach của chính
        /// widget chạy xong rồi mới tới Release, không phải sau.
        [Test]
        public void LeavingThePage_DetachesTheRowsBeforeReleasingTheWidgets()
        {
            var probe = new AttachProbe();
            panel.Show(Live(Node.Widget("A", () => probe)));

            panel.Push(new DebugPage("other", page => page.AddText("x")));

            Assert.IsFalse(probe.AttachedAtRelease, "Release chạy khi element đã rời panel");
        }

        /// Hàng widget Inline với chữ rất dài: ô widget phải co lại và cắt trong row, không đẩy ra ngoài mép.
        [Test]
        public void InlineWidget_WithLongText_ShrinksInsideTheRow()
        {
            panel.Show(Live(Node.Status("Dài", () => Status.Bad(new string('x', 120)))));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);

            var row = TestPanel.Rows(panel)[0];
            var widget = row.Q(className: "row__widget");
            Assert.LessOrEqual(widget.worldBound.xMax, row.worldBound.xMax - 27f, "padding phải của row là 28");
            Assert.LessOrEqual(widget.worldBound.width, row.layout.width * 0.46f, "tối đa ~45% row");
            var text = widget.Q<Label>(className: "widget-status__text");
            Assert.LessOrEqual(text.worldBound.xMax, widget.worldBound.xMax + 0.5f, "chữ co lại trong ô widget, không tràn ra");
        }

        /// Label trần trong Node.Custom (không class của hub) vẫn đọc được: ô widget truyền chữ + màu của hub xuống.
        [Test]
        public void RawLabelInCustom_InheritsTheHubTextLook()
        {
            panel.Show(Live(Node.Custom("Thô", () => new Label("x"))));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);

            var label = TestPanel.Rows(panel)[0].Q(className: "row__widget").Q<Label>();
            // --hub-font-detail: 40 khi font OS nạp được (gốc có hub--system-font), 46 với font game.
            var systemFont = panel.GetComponentInParent<UIDocument>(true).rootVisualElement.ClassListContains("hub--system-font");
            Assert.AreEqual(systemFont ? 40f : 46f, label.resolvedStyle.fontSize, 0.01f, "--hub-font-detail");
            ColorUtility.TryParseHtmlString("#C9D4E3", out var expected);
            var color = label.resolvedStyle.color;
            Assert.AreEqual(expected.r, color.r, 0.01f, "--hub-text-label (r)");
            Assert.AreEqual(expected.g, color.g, 0.01f, "--hub-text-label (g)");
            Assert.AreEqual(expected.b, color.b, 0.01f, "--hub-text-label (b)");
        }

        [Test]
        public void Custom_InlineSitsBesideTheLabel_BlockSitsBelow()
        {
            panel.Show(Live(
                Node.Custom("Trong", () => new Label("i")),
                Node.Custom("Dưới", () => new Label("b"), block: true)));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);
            var rows = TestPanel.Rows(panel);

            Assert.IsTrue(rows[0].ClassListContains("row--widget"));
            var inline = rows[0].Q(className: "row__widget");
            Assert.GreaterOrEqual(inline.worldBound.xMin, rows[0].label.worldBound.xMax - 0.5f, "Inline: bên phải nhãn");

            Assert.IsTrue(rows[1].ClassListContains("row--widget-block"));
            var block = rows[1].Q(className: "row__widget");
            Assert.GreaterOrEqual(block.worldBound.yMin, rows[1].label.worldBound.yMax - 0.5f, "Block: dưới nhãn");
        }
    }
}
