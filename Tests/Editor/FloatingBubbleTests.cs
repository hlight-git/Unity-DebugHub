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

        [SetUp]
        public void SetUp()
        {
            edgeBackup = PlayerPrefs.GetInt("DebugHub.BubbleEdge", -1);
            alongBackup = PlayerPrefs.GetFloat("DebugHub.BubbleAlong", -1f);
        }

        [TearDown]
        public void TearDown()
        {
            if (instance) Object.DestroyImmediate(instance);
            if (edgeBackup < 0) PlayerPrefs.DeleteKey("DebugHub.BubbleEdge");
            else PlayerPrefs.SetInt("DebugHub.BubbleEdge", edgeBackup);
            if (alongBackup < 0f) PlayerPrefs.DeleteKey("DebugHub.BubbleAlong");
            else PlayerPrefs.SetFloat("DebugHub.BubbleAlong", alongBackup);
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

            Send(view, EventType.MouseDown, center);
            Send(view, EventType.MouseUp, center);
            Assert.AreEqual(1, taps);
            Assert.AreEqual(0, drags);

            var away = center + new Vector2(200f, 0f);
            Send(view, EventType.MouseDown, center);
            Send(view, EventType.MouseDrag, away);
            Send(view, EventType.MouseUp, away);
            Assert.AreEqual(1, taps, "kéo không phải bấm");
            Assert.AreEqual(1, drags);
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
            PlayerPrefs.SetInt("DebugHub.BubbleEdge", (int)edge);
            PlayerPrefs.SetFloat("DebugHub.BubbleAlong", 0.5f);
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

        /// Sự kiện pointer từ Event của IMGUI, gửi thẳng vào element (đồng bộ, không qua hit test).
        private static void Send(VisualElement target, EventType type, Vector2 position)
        {
            var source = new Event { type = type, mousePosition = position, button = 0 };
            EventBase pointer = type switch
            {
                EventType.MouseDown => PointerDownEvent.GetPooled(source),
                EventType.MouseUp => PointerUpEvent.GetPooled(source),
                _ => PointerMoveEvent.GetPooled(source),
            };
            using (pointer)
            {
                pointer.target = target;
                target.SendEvent(pointer);
            }
        }

        private static T GetPrivate<T>(object target, string name) =>
            (T)target.GetType().GetField(name, PRIVATE).GetValue(target);
    }
}
