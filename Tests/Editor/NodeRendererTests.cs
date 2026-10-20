using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Bảng "Row suy từ node" trong README. Kiểm bằng loại row panel dựng ra, không kiểm pixel.
    public class NodeRendererTests
    {
        private DebugHubPanel panel;

        [SetUp] public void SetUp() => panel = TestPanel.Build();
        [TearDown] public void TearDown() => TestPanel.Destroy(panel);

        [Test]
        public void ReadOnlyBool_IsTextRow_NotASwitch()
        {
            Render(Node.Value<bool>("flag", () => true, null));

            Assert.IsNull(TestPanel.Rows(panel)[0].toggle);
        }

        [Test]
        public void WritableNullString_HasAnEditor()
        {
            Render(Node.Value<string>("text", () => null, _ => { }));
            Assert.IsNotNull(TestPanel.Rows(panel)[0].input);
        }

        [Test]
        public void WritableNullable_HasAnEditor_AndAcceptsANumber()
        {
            int? stored = null;
            Render(Node.Value<int?>("maybe", () => stored, v => stored = v));

            var input = TestPanel.Rows(panel)[0].input;
            Assert.IsNotNull(input);
            Assert.AreEqual(TouchScreenKeyboardType.NumberPad, input.keyboardType);
        }

        [Test]
        public void NestedCommand_HonorsConfirmationAndDismiss()
        {
            var calls = 0;
            var node = new ActionNode { Label = "nested", Confirm = true, Dismiss = DismissMode.ClosePanel,
                Invoke = _ => calls++ };
            panel.ShowFromRoot(new DebugPage("root", p => p.AddText("root")));
            NodeRenderer.RunInspect(panel, node, System.Array.Empty<string>());
            Assert.AreEqual(0, calls);
            Assert.AreEqual(2, panel.StackDepth);
            TestPanel.ClickRowContaining(panel, "Huỷ");
            Assert.AreEqual(0, calls);
            NodeRenderer.RunInspect(panel, node, System.Array.Empty<string>());
            TestPanel.ClickRowContaining(panel, "Chạy");
            Assert.AreEqual(1, calls);
            Assert.IsFalse(panel.IsOpen);
        }

        /// Ô sai: nút Chạy ở footer mờ (không chạy được) và lỗi hiện ngay dưới ô — không phải bấm rồi mới biết.
        [Test]
        public void ParamsPage_InvalidArgument_DisablesRun_AndSaysWhyUnderTheField()
        {
            var calls = 0;
            var node = new ActionNode { Label = "action", Parameters = new[] { new DebugParameter("amount", typeof(int)) } };
            panel.ShowFromRoot(ParamsPage.For(node, (_, _) => calls++));
            var row = TestPanel.Rows(panel)[0];
            var run = TestPanel.FooterButtons(panel).Find(b => b.text == "Chạy");

            row.input.value = "invalid";
            Assert.IsFalse(run.enabledSelf, "còn ô sai thì chưa cho chạy");
            Assert.IsNotNull(row.error);
            Assert.IsTrue(row.error.Shown(), "lỗi nằm dưới ô");
            Assert.AreEqual(0, calls);

            row.input.value = "5";
            Assert.IsTrue(run.enabledSelf);
            Assert.IsFalse(row.error.Shown());
            TestPanel.Click(run);
            Assert.AreEqual(1, calls);
        }

        [Test]
        public void WritableBool_IsASwitch()
        {
            Render(Node.Value("flag", () => true, v => { }));

            Assert.IsNotNull(TestPanel.Rows(panel)[0].toggle);
        }

        /// Bug đã sửa ở bản uGUI: nút `…` của row input ép label thấp hơn một dòng và giấu mất tên field. Số chạy tại chỗ
        /// nằm cùng dòng (spec ⑧): ô nhập bên phải nhãn, row cao như row thường.
        [Test]
        public void WritableNumber_KeepsItsLabelVisible_WithTheMoreButton()
        {
            Render(Node.Value("Number", () => 1, v => { }));
            TestPanel.Layout(panel);

            var row = TestPanel.Rows(panel)[0];
            Assert.IsNotNull(row.more);
            Assert.GreaterOrEqual(row.label.layout.height, row.label.resolvedStyle.fontSize,
                "label bị ép thấp hơn một dòng chữ");
            Assert.LessOrEqual(row.label.worldBound.xMax, row.input.worldBound.xMin + 1f, "ô nhập đè lên tên field");
            Assert.AreEqual(row.label.worldBound.center.y, row.input.worldBound.center.y, 4f, "cùng dòng với nhãn");
            Assert.AreEqual(132f, row.layout.height, 1f, "row ô số cao như row thường");
        }

        [Test]
        public void WritableBool_HasMoreButton()
        {
            // ToggleRow từng thiếu nút `…` — Gán/Watch/Lưu vào $var không mở được cho bool.
            Render(Node.Value("flag", () => true, v => { }));

            Assert.IsNotNull(TestPanel.Rows(panel)[0].more);
        }

        [Test]
        public void ComponentField_OpensMembers_EvenThoughIdcCanParseIt()
        {
            var go = new GameObject("probe");
            try
            {
                Render(Node.Value<Transform>("tf", () => go.transform, null));
                Assert.IsNull(TestPanel.Rows(panel)[0].input, "Component không được thành ô nhập text");
                Assert.IsNotNull(TestPanel.Rows(panel)[0].detail, "phải là row nav");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void NullValue_IsTextRow_AndCannotBeOpened()
        {
            var clicked = false;
            Render(Node.Value<object>("thing", () => null, v => clicked = true));

            Assert.AreEqual(1, TestPanel.Rows(panel).Count);
            StringAssert.Contains("null", TestPanel.Rows(panel)[0].detail.text);
            Assert.IsFalse(clicked);
        }

        [Test]
        public void DestroyedUnityObject_CountsAsNull()
        {
            var go = new GameObject("dead");
            Object.DestroyImmediate(go);

            Render(Node.Value<GameObject>("go", () => go, null));

            StringAssert.Contains("null", TestPanel.Rows(panel)[0].detail.text);
        }

        [Test]
        public void ThrowingGetter_ShowsErrorRow_AndDoesNotEscape()
        {
            Assert.DoesNotThrow(() => Render(Node.Value<int>("boom",
                () => throw new System.InvalidOperationException("bùm"), null)));

            StringAssert.Contains("bùm", TestPanel.TextOf(TestPanel.Rows(panel)[0]));
        }

        [Test]
        public void InlineFolder_BuildsChildrenInPlace_WithATitleRow()
        {
            Render(Node.Section("Spec", new DebugNode[] { Node.Text("a"), Node.Text("b") }));

            Assert.AreEqual(3, TestPanel.Rows(panel).Count);
        }

        [Test]
        public void DynamicFolder_DoesNotCallChildrenWhileRenderingTheParentRow()
        {
            var calls = 0;
            Render(Node.Folder("heavy", () => { calls++; return new DebugNode[0]; }));

            Assert.AreEqual(0, calls, "dựng row cha mà đã gọi delegate của game");
        }

        /// Sửa một field trên Members page thành công mà không log gì thì phải
        /// im re, không bật một toast rỗng (RunInspect phải theo đúng luật của CommandsPage.Dispatch).
        [Test]
        public void SilentSuccessfulEdit_OnAMembersPage_DoesNotPopAToast()
        {
            var holder = new Holder();
            Render(Node.Value<Holder>("h", () => holder, null));
            TestPanel.ClickRowContaining(panel, "h");

            var row = TestPanel.Rows(panel).First(r => r.label.text.StartsWith("Number"));
            Assert.IsNotNull(row.input, "Number phải là ô nhập tại chỗ");
            TestPanel.Submit(row.input, "9");

            Assert.AreEqual(9, holder.Number, "giá trị vẫn phải ghi được");
            Assert.IsFalse(TestPanel.ToastOf(panel).activeSelf,
                "sửa field thành công không log gì thì không được bật toast rỗng");
        }

        private class Holder { public int Number = 1; }

        [Test]
        public void ThrowingFolder_ShowsAnErrorRow_InsteadOfBreakingThePanel()
        {
            Render(Node.Folder("info", () => throw new System.InvalidOperationException("chưa có level")));

            UnityEngine.TestTools.LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("chưa có level"));
            Assert.DoesNotThrow(() => TestPanel.ClickRowContaining(panel, "info"));

            Assert.AreEqual(2, panel.StackDepth, "trang folder vẫn mở");
            StringAssert.Contains("chưa có level", string.Join("|", TestPanel.LabelsOf(panel)));
        }

        /// Transform implement IEnumerable (duyệt con) nhưng là object có member thật: mở ra phải thấy
        /// position/rotation, danh sách con nằm ở một row riêng.
        [Test]
        public void Transform_OpensAsAnObject_WithItsChildrenOnASeparateRow()
        {
            var go = new GameObject("parent");
            new GameObject("child").transform.SetParent(go.transform);
            try
            {
                var cursor = new Cursor(typeof(Transform), go.transform, null);
                panel.ShowFromRoot(new DebugPage("t", p => NodeRenderer.RenderMembers(p, cursor, null)));

                var labels = TestPanel.LabelsOf(panel);
                Assert.IsTrue(labels.Exists(l => l.StartsWith("localPosition")), string.Join(" | ", labels));
                Assert.IsTrue(labels.Exists(l => l.StartsWith("Phần tử")));
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// Spec ④ §2.2: danh sách lấy lúc dựng trang (người nhận từ API). `$` đầu lựa chọn là dữ liệu, không phải biến.
        [Test]
        public void Choice_IsAPickerRow_AndPickingSetsTheValue()
        {
            var picked = "an";
            var node = Node.Choice("to", () => picked, v => picked = v, () => new[] { "an", "$bình" });
            panel.ShowFromRoot(new DebugPage("form",
                p => NodeRenderer.Render(p, node, (n, values) => NodeRenderer.RunInspect(p, n, values))));

            Assert.AreEqual("to", TestPanel.Rows(panel)[0].label.text);
            TestPanel.ClickRowContaining(panel, "to");
            TestPanel.ClickRowContaining(panel, "$bình");

            Assert.AreEqual("$bình", picked);
        }

        /// Class con chưa tải xong danh sách từ API (trả null): trang chọn trống, không phải trang lỗi.
        [Test]
        public void Choice_WithNoListYet_OpensAnEmptyPicker()
        {
            var node = Node.Choice("to", () => "", _ => { }, () => null);
            panel.ShowFromRoot(new DebugPage("form",
                p => NodeRenderer.Render(p, node, (n, values) => NodeRenderer.RunInspect(p, n, values))));

            TestPanel.ClickRowContaining(panel, "to");

            StringAssert.Contains("Chưa có lựa chọn nào.", string.Join("|", TestPanel.LabelsOf(panel)));
        }

        /// Ô nhập tại chỗ không nhận biến: chữ thật bắt đầu bằng `$` (giá gói IAP…) phải vào setter nguyên văn.
        [Test]
        public void InPlaceStringField_TakesLeadingDollarLiterally()
        {
            var stored = "";
            var node = Node.Value("title", () => stored, v => stored = v);
            panel.ShowFromRoot(new DebugPage("form",
                p => NodeRenderer.Render(p, node, (n, values) => NodeRenderer.RunInspect(p, n, values))));

            TestPanel.Submit(TestPanel.Rows(panel)[0].input, "$5 pack");

            Assert.AreEqual("$5 pack", stored);
        }

        /// Dòng giá trị: chuỗi chứa chính `</noparse>` không được đóng noparse rồi thành định dạng.
        [Test]
        public void ReadOnlyString_CannotCloseNoparse()
        {
            Render(Node.Value<string>("text", () => "</noparse><b>x", null));

            StringAssert.DoesNotContain("</noparse><b>", TestPanel.Rows(panel)[0].detail.text);
        }

        [Test]
        public void Choice_WhoseOptionsThrow_IsAnErrorRow()
        {
            Render(Node.Choice("to", () => "", _ => { }, () => throw new System.InvalidOperationException("chưa tải")));

            StringAssert.Contains("chưa tải", TestPanel.LabelsOf(panel)[0]);
        }

        /// Ô đầu nói loại row không cần đọc màu chữ (spec ⑧ §3.3): ▶ chạy, thùng rác đỏ cho lệnh phải xác nhận, thư mục.
        [Test]
        public void LeadIcon_TellsTheKindOfRow()
        {
            panel.ShowFromRoot(new DebugPage("t", p =>
            {
                NodeRenderer.Render(p, Node.Action("run", () => { }), (_, _) => { });
                NodeRenderer.Render(p, Node.Action("wipe", () => { }).Confirms(), (_, _) => { });
                NodeRenderer.Render(p, Node.Folder("sub", () => new DebugNode[0]), (_, _) => { });
                NodeRenderer.Render(p, Node.Value("n", () => 1, _ => { }), (_, _) => { });
            }));
            var rows = TestPanel.Rows(panel);
            DebugHubIcon.Symbol? Lead(int i) => rows[i].lead?.Q<DebugHubIcon>().symbol;

            Assert.AreEqual(DebugHubIcon.Symbol.Play, Lead(0));
            Assert.AreEqual(DebugHubIcon.Symbol.Trash, Lead(1));
            Assert.IsTrue(rows[1].ClassListContains("row--danger"));
            Assert.IsFalse(rows[0].ClassListContains("row--danger"));
            Assert.AreEqual(DebugHubIcon.Symbol.Folder, Lead(2));
            Assert.IsNull(rows[3].lead, "row giá trị không có ô đầu: nhãn chính là nội dung");
        }

        /// Giá trị chỉ đọc ngắn nằm cùng dòng bên phải nhãn (row cao như row thường); dài thì xuống dưới nhãn, không cắt.
        [Test]
        public void ReadOnlyValue_ShortOnTheRight_LongBelowTheLabel()
        {
            panel.ShowFromRoot(new DebugPage("t", p =>
            {
                NodeRenderer.Render(p, Node.Value<int>("short", () => 42, null), (_, _) => { });
                NodeRenderer.Render(p, Node.Value<string>("long", () => "một chuỗi dài hơn mười sáu ký tự", null), (_, _) => { });
            }));
            TestPanel.Layout(panel);
            var rows = TestPanel.Rows(panel);

            Assert.IsTrue(rows[0].detail.ClassListContains("row__detail--compact"));
            Assert.AreEqual(rows[0].label.worldBound.center.y, rows[0].detail.worldBound.center.y, 4f);
            Assert.AreEqual(132f, rows[0].layout.height, 1f);
            Assert.IsFalse(rows[1].detail.ClassListContains("row__detail--compact"));
            Assert.GreaterOrEqual(rows[1].detail.worldBound.yMin, rows[1].label.worldBound.yMax - 1f);
        }

        private void Render(DebugNode node)
        {
            panel.ShowFromRoot(new DebugPage("t", p => NodeRenderer.Render(p, node, (_, _) => { })));
        }
    }
}
