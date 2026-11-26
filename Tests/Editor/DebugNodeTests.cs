using NUnit.Framework;

namespace Hlight.Debug.Hub.Tests
{
    public class DebugNodeTests
    {
        [Test]
        public void ActionNode_ClosesPanelByDefault_ValueNodeStays()
        {
            var action = Node.Action("run", () => { });
            var value = Node.Value("x", () => 1);

            Assert.AreEqual(DismissMode.ClosePanel, action.Dismiss);
            Assert.AreEqual(DismissMode.Stay, value.Dismiss);
        }

        [Test]
        public void ShowsResult_IsOffByDefault_ReportsOptsIn_SilentOptsOut()
        {
            var prefs = new PrefsSnapshot(ResultLine.KEY).Clear();
            ResultLine.Unload();
            try
            {
                Assert.IsFalse(Node.Action("run", () => { }).ShowsResult);
                Assert.IsFalse(Node.Action("run", () => { }).Stays().ShowsResult, "Stays() không còn tự hiện kết quả");
                Assert.IsTrue(Node.Action("run", () => { }).Reports().ShowsResult);
                Assert.IsFalse(Node.Action("run", () => { }).Stays().Silent().ShowsResult);
            }
            finally
            {
                prefs.Restore();
                ResultLine.Unload();
            }
        }

        /// "Tất cả" mở dòng kết quả cho lệnh không bày tỏ gì; `.Silent()` vẫn im; giá trị gán (ValueNode) vẫn không in khi thành công.
        [Test]
        public void ShowsResult_AllMode_OpensPlainActions_ButNotSilentOrValues()
        {
            var prefs = new PrefsSnapshot(ResultLine.KEY).Clear();
            ResultLine.Unload();
            try
            {
                ResultLine.All = true;
                Assert.IsTrue(Node.Action("run", () => { }).ShowsResult);
                Assert.IsFalse(Node.Action("run", () => { }).Silent().ShowsResult);
                Assert.IsFalse(Node.Value("v", () => 1, _ => { }).ShowsResult);
                Assert.IsTrue(Node.Value("v", () => 1, _ => { }).Reports().ShowsResult);
            }
            finally
            {
                prefs.Restore();
                ResultLine.Unload();
            }
        }

        [Test]
        public void FluentHelpers_KeepConcreteType()
        {
            ValueNode value = Node.Value("x", () => 1).Confirms();
            Assert.IsTrue(value.Confirm);
        }

        [Test]
        public void Section_IsInlineFolder()
        {
            var section = Node.Section("Spec", new DebugNode[] { Node.Text("a") });

            Assert.IsTrue(section.Inline);
            Assert.AreEqual("Spec", section.Label);
            Assert.AreEqual(1, System.Linq.Enumerable.Count(section.Children()));
        }

        [Test]
        public void ValueNode_ReadsDeclaredTypeFromGetter_NotFromCurrentValue()
        {
            object boxed = 7;
            var node = Node.Value<object>("x", () => boxed);

            Assert.AreEqual(typeof(object), node.Declared);
            Assert.AreEqual(7, node.Get());
        }
    }
}
