using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    public class FloatingBubbleTests
    {
        private const BindingFlags PRIVATE = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameObject instance;
        private int edgeBackup;
        private float alongBackup;
        private int entryBackup;

        [SetUp]
        public void SetUp()
        {
            edgeBackup = HubStore.GetInt("DebugHub.BubbleEdge", -1);
            alongBackup = HubStore.GetFloat("DebugHub.BubbleAlong", -1f);
            entryBackup = HubStore.GetInt(DebugHub.ENTRY_VISIBLE_KEY, -1);
        }

        [TearDown]
        public void TearDown()
        {
            if (instance) Object.DestroyImmediate(instance);
            if (edgeBackup < 0) HubStore.DeleteKey("DebugHub.BubbleEdge");
            else HubStore.SetInt("DebugHub.BubbleEdge", edgeBackup);
            if (alongBackup < 0f) HubStore.DeleteKey("DebugHub.BubbleAlong");
            else HubStore.SetFloat("DebugHub.BubbleAlong", alongBackup);
            if (entryBackup < 0) HubStore.DeleteKey(DebugHub.ENTRY_VISIBLE_KEY);
            else HubStore.SetInt(DebugHub.ENTRY_VISIBLE_KEY, entryBackup);
        }

        [Test]
        public void DraggingOntoTheTarget_CapturesTheBubble_AndReleasingDismisses()
        {
            var bubble = BuildBubble(FloatingBubble.Edge.Left);
            var target = GetPrivate<VisualElement>(bubble, "dismissTarget");
            Assert.IsFalse(target.Shown());

            var dismissed = false;
            bubble.Dismissed += () => dismissed = true;
            bubble.BeginDrag(bubble.Position);
            Assert.IsTrue(target.Shown());
            bubble.Drag(GetPrivate<Vector2>(bubble, "dismissPosition"));
            bubble.EndDrag();

            Assert.IsTrue(dismissed);
            Assert.IsFalse(target.Shown());
        }

        /// Chạm rồi nhấc tại chỗ là bấm; nhích quá ngưỡng là kéo, không bấm — thay cho SuppressClick của bản uGUI.
        [Test]
        public void Tap_IsAClick_DragPastTheThreshold_IsNot()
        {
            var bubble = BuildBubble(FloatingBubble.Edge.Left);
            var view = GetPrivate<VisualElement>(bubble, "view");
            var taps = 0;
            var drags = 0;
            bubble.Tapped += () => taps++;
            bubble.DragStateChanged += dragging => { if (dragging) drags++; };
            var center = view.worldBound.center;

            TestPanel.Mouse(view, EventType.MouseDown, center);
            TestPanel.Mouse(view, EventType.MouseUp, center);
            Assert.AreEqual(1, taps);
            Assert.AreEqual(0, drags);

            var away = center + new Vector2(200f, 0f);
            TestPanel.Mouse(view, EventType.MouseDown, center);
            TestPanel.Mouse(view, EventType.MouseDrag, away);
            TestPanel.Mouse(view, EventType.MouseUp, away);
            Assert.AreEqual(1, taps, "kéo không phải bấm");
            Assert.AreEqual(1, drags);
        }

        /// Mất pointer giữa chừng (vuốt cạnh/back của Android, touch bị huỷ) không có PointerUp: kéo vẫn phải kết thúc
        /// như một cú thả thường — không kẹt ở trạng thái kéo, không bị tính là kéo vào X.
        [Test]
        public void CaptureLostMidDrag_EndsTheDrag_WithoutDismissing() =>
            AssertPressEndsCleanly(view =>
            {
                view.ReleasePointer(PointerId.mousePointerId);
                // PointerCaptureOutEvent do dispatcher bắn ở tick kế tiếp; EditMode không có tick nên gọi hộ.
                typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.PointerCaptureHelper")
                    .GetMethod("ProcessPointerCapture", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                    .Invoke(null, new object[] { view.panel, PointerId.mousePointerId });
            });

        [Test]
        public void PointerCancelledMidDrag_EndsTheDrag_WithoutDismissing() =>
            AssertPressEndsCleanly(view =>
            {
                using var cancel = PointerCancelEvent.GetPooled(new Event { type = EventType.MouseUp, button = 0 });
                cancel.target = view;
                view.SendEvent(cancel);
            });

        /// Tắt bubble giữa lúc đang bấm: panel vẫn giữ capture của ngón đó, không thả thì pointer mồ côi.
        [Test]
        public void DisabledMidPress_ReleasesThePointerCapture()
        {
            var bubble = BuildBubble(FloatingBubble.Edge.Left);
            var view = GetPrivate<VisualElement>(bubble, "view");
            TestPanel.Mouse(view, EventType.MouseDown, view.worldBound.center);
            Assert.IsTrue(view.HasPointerCapture(PointerId.mousePointerId));

            typeof(FloatingBubble).GetMethod("OnDisable", PRIVATE).Invoke(bubble, null);

            Assert.IsFalse(view.HasPointerCapture(PointerId.mousePointerId));
        }

        /// Ẩn giữa lúc kéo (hub.hide, ghim `.HidesHub()` qua Alt+N): báo kết thúc kéo — không thì dock ghim (ẩn khi bong bóng đang
        /// kéo) tưởng nó vẫn kéo. Bật lại: một cú chạm vẫn là bấm.
        [Test]
        public void DisabledMidDrag_ReportsTheDragEnded_AndTheNextTapStillClicks()
        {
            var bubble = BuildBubble(FloatingBubble.Edge.Left);
            var view = GetPrivate<VisualElement>(bubble, "view");
            var dragEnds = 0;
            var taps = 0;
            bubble.DragStateChanged += dragging => { if (!dragging) dragEnds++; };
            bubble.Tapped += () => taps++;
            var center = view.worldBound.center;
            TestPanel.Mouse(view, EventType.MouseDown, center);
            TestPanel.Mouse(view, EventType.MouseDrag, center + new Vector2(200f, 0f));
            Assert.IsTrue(bubble.IsDragging);

            typeof(FloatingBubble).GetMethod("OnDisable", PRIVATE).Invoke(bubble, null);
            Assert.IsFalse(bubble.IsDragging);
            Assert.AreEqual(1, dragEnds);
            Assert.IsFalse(GetPrivate<VisualElement>(bubble, "dismissTarget").Shown(), "vùng X ẩn theo");

            typeof(FloatingBubble).GetMethod("OnEnable", PRIVATE).Invoke(bubble, null);
            TestPanel.Layout(bubble.GetComponent<DebugHubEntry>());
            var again = view.worldBound.center;
            TestPanel.Mouse(view, EventType.MouseDown, again);
            TestPanel.Mouse(view, EventType.MouseUp, again);
            Assert.AreEqual(1, taps);
        }

        /// Kéo vào X là tester cố ý tắt bong bóng: nhớ qua phiên (EntryVisible = 0) — phiên sau không tự hiện, chỉ cử chỉ gọi lại /
        /// `` ` `` (Reveal) mới hiện và ghi lại 1.
        [Test]
        public void DraggingIntoTheTarget_RemembersTheHiddenBubble_ForTheNextSession()
        {
            HubStore.SetInt(DebugHub.ENTRY_VISIBLE_KEY, 1);
            var bubble = BuildBubble(FloatingBubble.Edge.Right);
            var view = GetPrivate<VisualElement>(bubble, "view");
            var dismissed = 0;
            bubble.Dismissed += () => dismissed++;
            var center = view.worldBound.center;
            var target = GetPrivate<VisualElement>(bubble, "dismissTarget");

            TestPanel.Mouse(view, EventType.MouseDown, center);
            TestPanel.Mouse(view, EventType.MouseDrag, center + new Vector2(-40f, 40f));
            TestPanel.Layout(bubble.GetComponent<DebugHubEntry>());
            var x = target.worldBound.center;
            TestPanel.Mouse(view, EventType.MouseDrag, x);
            TestPanel.Mouse(view, EventType.MouseUp, x);

            Assert.AreEqual(1, dismissed, "thả trong vùng X là ẩn");
            Assert.AreEqual(0, HubStore.GetInt(DebugHub.ENTRY_VISIBLE_KEY, -1), "nhớ cho phiên sau");
        }

        private void AssertPressEndsCleanly(System.Action<VisualElement> losePointer)
        {
            var bubble = BuildBubble(FloatingBubble.Edge.Left);
            var view = GetPrivate<VisualElement>(bubble, "view");
            var dismissTarget = GetPrivate<VisualElement>(bubble, "dismissTarget");
            var taps = 0;
            var dragEnds = 0;
            var dismissed = false;
            bubble.Tapped += () => taps++;
            bubble.DragStateChanged += dragging => { if (!dragging) dragEnds++; };
            bubble.Dismissed += () => dismissed = true;
            var center = view.worldBound.center;

            TestPanel.Mouse(view, EventType.MouseDown, center);
            TestPanel.Mouse(view, EventType.MouseDrag, center + new Vector2(200f, 0f));
            Assert.IsTrue(bubble.IsDragging, "đã kéo quá ngưỡng");
            Assert.IsTrue(dismissTarget.Shown());

            losePointer(view);

            Assert.IsFalse(bubble.IsDragging, "mất pointer thì kết thúc kéo");
            Assert.IsFalse(dismissTarget.Shown(), "vùng X ẩn lại");
            Assert.AreEqual(1, dragEnds, "thứ bám theo bong bóng nghe DragStateChanged(false)");
            Assert.IsFalse(dismissed, "không phải thả vào X");
            Assert.AreEqual(0, taps);

            var again = view.worldBound.center;
            TestPanel.Mouse(view, EventType.MouseDown, again);
            TestPanel.Mouse(view, EventType.MouseUp, again);
            Assert.AreEqual(1, taps, "chạm kế tiếp vẫn là một lần bấm, không bị nuốt");
        }

        /// Kéo nhanh tới chỗ, dừng lại rồi mới nhấc tay: quãng đứng yên nằm trong cửa sổ đo nên vận tốc là 0.
        [Test]
        public void FingerRestingBeforeLift_HasNoVelocity()
        {
            var bubble = BuildBubble(FloatingBubble.Edge.Left);
            bubble.Sample(Vector2.zero, 10f);
            bubble.Sample(new Vector2(200f, 0f), 10.05f);
            Assert.AreEqual(Vector2.zero, bubble.VelocityAt(new Vector2(200f, 0f), 10.6f));
            Assert.AreEqual(4000f, bubble.VelocityAt(new Vector2(200f, 0f), 10.05f).x, 1f);
        }

        /// Một luật chiếu đà thay cho mọi ngưỡng: đà nhỏ ở lại mép gần, đà lớn sang mép kia, y dừng ở điểm chiếu.
        [Test]
        public void Release_DocksToTheSideOfTheProjectedRestPoint()
        {
            var bubble = BuildBubble(FloatingBubble.Edge.Left);
            var start = bubble.Position;

            bubble.Release(new Vector2(800f, 0f));
            Assert.AreEqual(FloatingBubble.Edge.Left, bubble.DockedEdge, "đà nhẹ không qua nổi nửa màn hình");

            bubble.Release(new Vector2(4800f, 300f));
            Assert.AreEqual(FloatingBubble.Edge.Right, bubble.DockedEdge, "hất mạnh sang phải");
            var target = GetPrivate<Vector2>(bubble, "target");
            Assert.AreEqual(start.y + 300f * GetPrivate<float>(bubble, "momentum"), target.y, 1f);

            var before = bubble.Position;
            typeof(FloatingBubble).GetMethod("StepSpring", PRIVATE).Invoke(bubble, new object[] { 1f / 60f });
            Assert.Greater(bubble.Position.x, before.x, "lò xo nhận nguyên đà tay, chuyển động nối liền cú thả");
        }

        private FloatingBubble BuildBubble(FloatingBubble.Edge edge)
        {
            HubStore.SetInt("DebugHub.BubbleEdge", (int)edge);
            HubStore.SetFloat("DebugHub.BubbleAlong", 0.5f);
            instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.hlight.debug-hub/Prefabs/DebugHub.prefab"));
            var entry = instance.GetComponentInChildren<DebugHubEntry>(true);
            entry.Activating = true;
            TestPanel.Layout(entry);
            var bubble = entry.GetComponent<FloatingBubble>();
            // EditMode không gọi OnEnable cho component thường.
            typeof(FloatingBubble).GetMethod("OnEnable", PRIVATE).Invoke(bubble, null);
            Assert.IsTrue(GetPrivate<bool>(bubble, "initialized"), "đặt bubble cần layout");
            TestPanel.Layout(entry);
            return bubble;
        }

        private static T GetPrivate<T>(object target, string name) =>
            (T)target.GetType().GetField(name, PRIVATE).GetValue(target);
    }
}
