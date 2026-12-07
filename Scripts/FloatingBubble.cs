using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Chat head kiểu Messenger — mọi hành vi quy về một mô hình:
    /// - Kéo: bubble dính ngón tay. Lại gần nút X thì bị hút hẳn vào tâm X; ra khỏi vùng (rộng hơn vùng hút,
    ///   để khỏi giật ra-vào ở rìa) thì lò xo đưa về ngón tay rồi dính tay tiếp. Thả lúc đang bị hút = ẩn.
    /// - Thả: chiếu đà — điểm dừng = chỗ nhấc tay + vận tốc × momentum. Nửa màn hình chứa điểm đó quyết định
    ///   mép trái/phải, y dừng đúng ở điểm đó. Không có ngưỡng "ném" hay "đặt chỗ": thả nhẹ thì đà nhỏ, tự về
    ///   mép gần; hất mạnh thì đà lớn, tự sang mép bên kia.
    /// - Sau khi thả: lò xo nhận nguyên vận tốc tay, nên chuyển động nối liền cú thả.
    ///
    /// Toán chạy trong hệ "gốc giữa màn hình, y hướng lên" như anchoredPosition của bản uGUI; chỉ đầu vào (pointer của
    /// UI Toolkit) và đầu ra (translate) đổi hệ. DebugHubEntry dựng nội dung rồi Attach; bubble lo vị trí và kéo.
    public class FloatingBubble : MonoBehaviour
    {
        public enum Edge { Left, Right }

        private const string EdgeKey = "DebugHub.BubbleEdge";
        private const string AlongKey = "DebugHub.BubbleAlong";
        private const float MaxReleaseSpeed = 4800f;
        private const float FlightOverflow = 34f;
        private const float CaptureRadius = 150f;
        private const float ReleaseRadius = 230f;
        private const float CatchUpDistance = 8f;

        /// Nhích dưới ngưỡng này rồi nhấc là bấm, quá là kéo — như pixelDragThreshold của EventSystem (10 px) trên
        /// canvas tham chiếu 1080.
        private const float DragThreshold = 20f;

        /// Vận tốc thả đo trên chừng này giây cuối tính tới lúc nhấc tay, như VelocityTracker của Android.
        /// Ngón tay đứng yên trước khi nhấc thì quãng đứng yên nằm trong phép đo — vận tốc tự về 0.
        private const float VelocityWindow = 0.1f;
        private const int SampleCount = 16;

        [SerializeField] private float snapSpeed = 14f;
        [Tooltip("Giây đà khi thả: điểm dừng = chỗ nhấc tay + vận tốc × momentum. Lớn = ném đi xa hơn.")]
        [SerializeField, Min(0.05f)] private float momentum = 0.18f;

        private readonly Vector2[] samplePositions = new Vector2[SampleCount];
        private readonly float[] sampleTimes = new float[SampleCount];
        private int sampleHead;
        private int sampleFill;

        private VisualElement view;
        private VisualElement dismissTarget;
        private Vector2 dismissPosition;
        private Vector2 position;
        private bool pressing;
        private int pressId;
        private Vector2 pressAt;

        private bool initialized;
        private bool isDragging;
        private bool captured;
        private bool following;
        private Vector2 pointerOffset;
        private Vector2 finger;
        private Vector2 target;
        private Vector2 springVelocity;
        private Vector2 canvasSize;
        private Edge dockedEdge;
        private float visualScale = 1f;
        private float scaleVelocity;
        private float desiredScale = 1f;
        private Rect lastSafeArea;

        public event Action<bool> DragStateChanged;
        public event Action Dismissed;

        /// Chạm rồi nhấc mà chưa kéo quá ngưỡng.
        public event Action Tapped;

        public bool IsDragging => isDragging;
        public Edge DockedEdge => dockedEdge;

        /// Đã nằm yên ở mép: không kéo, không trượt. Thứ bám theo bong bóng hỏi cái này để khỏi dời theo mỗi frame.
        public bool Settled { get; private set; }

        /// Tâm bubble trong hệ gốc giữa, y hướng lên. Gán là đặt luôn element.
        internal Vector2 Position
        {
            get => position;
            private set
            {
                position = value;
                Ui.PlaceCentered(view, value);
            }
        }

        /// NaN khi entry chưa từng dựng (dock / dòng kết quả hỏi trước khi có bubble): chỗ gọi bỏ qua như chưa có layout.
        internal Vector2 Size => view?.layout.size ?? new Vector2(float.NaN, float.NaN);

        /// Lớp Bubble phủ kín màn hình nên cỡ của nó là cỡ "canvas".
        private Vector2 ScreenSize => view.parent.layout.size;

        /// DebugHubEntry gọi một lần khi dựng. Vùng X nằm dưới bubble nên chèn trước entry trong cùng lớp.
        internal void Attach(VisualElement entryView)
        {
            view = entryView;
            dismissTarget = new VisualElement { name = "Bubble Dismiss", pickingMode = PickingMode.Ignore };
            dismissTarget.AddToClassList("hub-dismiss");
            dismissTarget.Add(new DebugHubIcon(DebugHubIcon.Symbol.Close));
            dismissTarget.Show(false);
            view.parent.Insert(view.parent.IndexOf(view), dismissTarget);

            view.RegisterCallback<PointerDownEvent>(OnPointerDown);
            view.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            view.RegisterCallback<PointerUpEvent>(OnPointerUp);
            // Mất pointer giữa chừng (Android vuốt cạnh/back, touch bị huỷ) thì không có PointerUp: kết thúc như thả thường.
            view.RegisterCallback<PointerCaptureOutEvent>(e => CancelPress(e.pointerId));
            view.RegisterCallback<PointerCancelEvent>(e => CancelPress(e.pointerId));
            // Cỡ đổi (ô đếm thành "99+", xoay màn hình) hay vừa có layout lần đầu: đặt lại theo tâm đang giữ.
            view.RegisterCallback<GeometryChangedEvent>(_ => Ui.PlaceCentered(view, position));
            dismissTarget.RegisterCallback<GeometryChangedEvent>(_ => Ui.PlaceCentered(dismissTarget, dismissPosition));
            HideUntilPlaced();
        }

        private void OnEnable()
        {
            if (view == null) return;
            HideUntilPlaced();
            initialized = false;
            TryInitialize();
        }

        private void OnDisable()
        {
            // Panel vẫn giữ capture của ngón đang bấm: không thả thì pointer mồ côi, thả sau khi gỡ pressing để
            // PointerCaptureOut không kết thúc kéo (và lưu mép) giữa lúc đang tắt.
            var held = pressing;
            // Ẩn giữa lúc kéo (hub.hide, ghim `.HidesHub()` qua Alt+N): báo kết thúc kéo ở đây — không thì dock ghim (ẩn lúc kéo)
            // và thứ bám theo bong bóng tưởng nó còn đang kéo tới lần kéo sau.
            var wasDragging = isDragging;
            isDragging = false;
            captured = false;
            pressing = false;
            springVelocity = Vector2.zero;
            desiredScale = visualScale = 1f;
            if (wasDragging) DragStateChanged?.Invoke(false);
            if (view == null) return;
            if (held) view.ReleasePointer(pressId);
            view.style.scale = new Scale(Vector3.one);
            dismissTarget.Show(false);
        }

        /// Chưa đặt chỗ thì đừng hiện ở góc trên-trái và đừng nhận chạm.
        private void HideUntilPlaced()
        {
            view.style.opacity = 0f;
            view.pickingMode = PickingMode.Ignore;
        }

        private bool TryInitialize()
        {
            var screen = ScreenSize;
            var own = Size;
            if (!(screen.x >= 2f && screen.y >= 2f && own.x >= 2f && own.y >= 2f)) return false;

            canvasSize = screen;
            lastSafeArea = HubScreen.SafeArea;
            PositionDismissTarget();

            // Bản cũ còn lưu Top/Bottom (2/3): quy về phải.
            dockedEdge = HubStore.GetInt(EdgeKey, (int)Edge.Right) == (int)Edge.Left ? Edge.Left : Edge.Right;
            target = Dock(dockedEdge, HubStore.GetFloat(AlongKey, 0.65f));
            Position = target;
            view.style.scale = new Scale(Vector3.one);
            springVelocity = Vector2.zero;
            initialized = true;
            view.style.opacity = 1f;
            view.pickingMode = PickingMode.Position;
            return true;
        }

        private void OnPointerDown(PointerDownEvent e)
        {
            // Chỉ nút chính (chạm/bút cũng là 0): như Button.onClick bản uGUI — chuột phải/giữa không mở hub, không kéo.
            if (pressing || e.button != 0) return;
            pressing = true;
            pressId = e.pointerId;
            pressAt = e.position;
            view.CapturePointer(e.pointerId);
        }

        private void OnPointerMove(PointerMoveEvent e)
        {
            if (!pressing || e.pointerId != pressId) return;
            if (!isDragging)
            {
                if (((Vector2)e.position - pressAt).sqrMagnitude < DragThreshold * DragThreshold) return;
                BeginDrag(ToCanvas(pressAt));
            }
            Drag(ToCanvas(e.position));
        }

        private void OnPointerUp(PointerUpEvent e)
        {
            if (!pressing || e.pointerId != pressId) return;
            pressing = false;
            view.ReleasePointer(e.pointerId);
            if (isDragging) EndDrag();
            else Tapped?.Invoke();
        }

        /// Kết thúc kéo như một cú thả thường (chiếu đà, ghim mép), không phải thả vào X: không bắn Dismissed.
        /// Chỉ nhận pointer đang bấm — ngón thứ hai bị huỷ không được kéo theo ngón thứ nhất.
        private void CancelPress(int pointerId)
        {
            if (!pressing || pointerId != pressId) return;
            pressing = false;
            if (!isDragging) return;
            captured = false;
            EndDrag();
        }

        /// Toạ độ panel (gốc trên-trái, y hướng xuống) → hệ của toán bubble.
        private Vector2 ToCanvas(Vector2 point) =>
            new(point.x - canvasSize.x * 0.5f, canvasSize.y * 0.5f - point.y);

        internal void BeginDrag(Vector2 pointer)
        {
            if (!initialized && !TryInitialize()) return;
            isDragging = true;
            captured = false;
            following = true;
            springVelocity = Vector2.zero;
            pointerOffset = Position - pointer;
            finger = Position;
            sampleFill = 0;
            Sample(finger, Time.realtimeSinceStartup);
            desiredScale = 1.08f;
            dismissTarget.Show(true);
            dismissTarget.style.opacity = 0.72f;
            dismissTarget.style.scale = new Scale(Vector3.one);
            DragStateChanged?.Invoke(true);
        }

        internal void Drag(Vector2 pointer)
        {
            if (!isDragging) return;
            var now = Time.realtimeSinceStartup;
            var fingerDelta = pointer + pointerOffset - finger;
            finger += fingerDelta;
            Sample(finger, now);

            var wasCaptured = captured;
            captured = Vector2.Distance(finger, dismissPosition) < (captured ? ReleaseRadius : CaptureRadius);
            if (captured && !wasCaptured)
            {
                // Bị hút đi với chính đà của ngón tay, không khựng lại rồi mới bay.
                following = false;
                springVelocity = VelocityAt(finger, now);
            }
            target = captured ? dismissPosition : finger;
            // Vừa thoát khỏi X: bubble đi theo tay ngay, lò xo chỉ co khoảng hở — đuổi theo đích đang chạy thì
            // tay càng nhanh càng trễ, đọc như dây thun.
            if (following) Position = finger;
            else if (!captured) Position += fingerDelta;

            dismissTarget.style.opacity = captured ? 1f : 0.72f;
            dismissTarget.style.scale = new Scale(Vector3.one * (captured ? 1.12f : 1f));
            desiredScale = captured ? 0.76f : 1.08f;
        }

        internal void EndDrag()
        {
            if (!isDragging) return;
            isDragging = false;
            desiredScale = 1f;
            dismissTarget.Show(false);
            DragStateChanged?.Invoke(false);

            if (captured)
            {
                captured = false;
                Dismissed?.Invoke();
                return;
            }
            Release(VelocityAt(finger, Time.realtimeSinceStartup));
        }

        /// Chiếu đà ra điểm dừng, chọn mép theo nửa màn hình chứa điểm đó.
        internal void Release(Vector2 velocity)
        {
            var bounds = Bounds();
            var rest = Position + velocity * momentum;
            dockedEdge = rest.x < bounds.center.x ? Edge.Left : Edge.Right;
            target = Dock(dockedEdge, Mathf.InverseLerp(bounds.yMin, bounds.yMax, rest.y));
            springVelocity = velocity;
            Save();
        }

        internal void Sample(Vector2 point, float time)
        {
            sampleHead = (sampleHead + 1) % SampleCount;
            samplePositions[sampleHead] = point;
            sampleTimes[sampleHead] = time;
            sampleFill = Mathf.Min(sampleFill + 1, SampleCount);
        }

        /// Quãng đường ngón tay đi trong VelocityWindow cuối (tính tới `now`) chia cho thời gian.
        internal Vector2 VelocityAt(Vector2 point, float now)
        {
            var fromPosition = point;
            var fromTime = now;
            for (var i = 0; i < sampleFill; i++)
            {
                var index = (sampleHead - i + SampleCount) % SampleCount;
                fromPosition = samplePositions[index];
                fromTime = sampleTimes[index];
                if (now - fromTime >= VelocityWindow) break;
            }
            var elapsed = now - fromTime;
            return elapsed > 1e-3f
                ? Vector2.ClampMagnitude((point - fromPosition) / elapsed, MaxReleaseSpeed)
                : Vector2.zero;
        }

        private void Update()
        {
            if (view == null) return;
            if (!initialized)
            {
                TryInitialize();
                return;
            }
            // Nằm yên thì không gán gì: đổi style mỗi frame là panel tính lại mỗi frame.
            if (!Mathf.Approximately(visualScale, desiredScale))
            {
                visualScale = Mathf.SmoothDamp(visualScale, desiredScale, ref scaleVelocity,
                    0.075f, Mathf.Infinity, Time.unscaledDeltaTime);
                if (Mathf.Abs(visualScale - desiredScale) < 0.001f) visualScale = desiredScale;
                view.style.scale = new Scale(Vector3.one * visualScale);
            }
            var deltaTime = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            if (isDragging)
            {
                Settled = false;
                if (following) return;
                // Bị hút vào X, hoặc vừa thoát ra và đang đuổi theo ngón tay.
                StepSpring(deltaTime);
                if (!captured && (finger - Position).sqrMagnitude < CatchUpDistance * CatchUpDistance)
                {
                    following = true;
                    Position = finger;
                }
                return;
            }
            var screen = ScreenSize;
            if ((screen != canvasSize && screen.x >= 2f) || HubScreen.SafeArea != lastSafeArea)
            {
                var along = Along(target);
                canvasSize = screen;
                lastSafeArea = HubScreen.SafeArea;
                PositionDismissTarget();
                target = Dock(dockedEdge, along);
            }
            Settled = StepSpring(deltaTime);
        }

        /// true = đã nằm yên ở target.
        private bool StepSpring(float deltaTime)
        {
            var current = Position;
            if (current == target && springVelocity == Vector2.zero) return true;
            if (deltaTime <= 0f) return false;
            var distance = target - current;
            if (distance.sqrMagnitude < 0.08f && springVelocity.sqrMagnitude < 9f)
            {
                Position = target;
                springVelocity = Vector2.zero;
                return true;
            }

            // x: hơi thiếu cản để nảy nhẹ vào mép. y sau khi thả: cản tới hạn với ω = 1/momentum — lò xo đó nhận
            // vận tốc v thì trôi đúng v × momentum rồi dừng, tức đúng điểm Release đã chiếu, không vượt.
            var frequency = Mathf.Max(6f, snapSpeed);
            var frequencyY = isDragging ? frequency : 1f / momentum;
            springVelocity += new Vector2(
                distance.x * frequency * frequency - springVelocity.x * frequency * 1.35f,
                distance.y * frequencyY * frequencyY - springVelocity.y * frequencyY * 2f) * deltaTime;
            var next = current + springVelocity * deltaTime;
            var flightBounds = Bounds();
            var min = flightBounds.min - Vector2.one * FlightOverflow;
            var max = flightBounds.max + Vector2.one * FlightOverflow;
            if (next.x < min.x || next.x > max.x)
            {
                next.x = Mathf.Clamp(next.x, min.x, max.x);
                springVelocity.x *= -0.18f;
            }
            if (next.y < min.y || next.y > max.y)
            {
                next.y = Mathf.Clamp(next.y, min.y, max.y);
                springVelocity.y *= -0.18f;
            }
            Position = next;
            return false;
        }

        private Vector2 Dock(Edge edge, float along)
        {
            var bounds = Bounds();
            return new Vector2(edge == Edge.Left ? bounds.xMin : bounds.xMax,
                Mathf.Lerp(bounds.yMin, bounds.yMax, Mathf.Clamp01(along)));
        }

        private float Along(Vector2 point)
        {
            var bounds = Bounds();
            return Mathf.InverseLerp(bounds.yMin, bounds.yMax, point.y);
        }

        private void Save()
        {
            HubStore.SetInt(EdgeKey, (int)dockedEdge);
            HubStore.SetFloat(AlongKey, Along(target));
            HubPrefs.Save();
        }

        /// Vùng tâm bubble được đứng: safe area thu vào nửa cỡ bubble, nới 18 cho bóng đổ chạm mép. Safe area tính theo
        /// pixel màn hình, gốc dưới-trái — cùng chiều y với hệ của toán này.
        private Rect Bounds()
        {
            var half = Size * 0.5f;
            var safe = HubScreen.SafeArea;
            var sx = canvasSize.x / Mathf.Max(1f, HubScreen.Width);
            var sy = canvasSize.y / Mathf.Max(1f, HubScreen.Height);
            var origin = -canvasSize * 0.5f;
            var min = new Vector2(origin.x + safe.xMin * sx, origin.y + safe.yMin * sy);
            var max = new Vector2(origin.x + safe.xMax * sx, origin.y + safe.yMax * sy);
            return Rect.MinMaxRect(min.x + half.x - 18f, min.y + half.y - 18f,
                max.x - half.x + 18f, max.y - half.y + 18f);
        }

        private void PositionDismissTarget()
        {
            var safeBottom = -canvasSize.y * 0.5f + HubScreen.SafeArea.yMin / Mathf.Max(1f, HubScreen.Height) * canvasSize.y;
            dismissPosition = new Vector2(0f, safeBottom + 105f);
            Ui.PlaceCentered(dismissTarget, dismissPosition);
        }
    }
}
