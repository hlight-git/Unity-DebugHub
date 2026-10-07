using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Nút nổi cạnh entry: bấm là chạy lại lệnh cuối. Giữ **dòng lệnh** chứ không giữ tham chiếu node — nhờ vậy chạy lại
    /// đúng tham số đã chạy và sống qua lần mở app sau.
    public class RepeatButton : MonoBehaviour
    {
        private const string ENABLED_KEY = "DebugHub.RepeatButton";
        private const float GAP = 12f;

        [SerializeField] private HubDocument document;
        [SerializeField] private FloatingBubble bubble;

        private Button view;
        private Label label;

        public bool Enabled
        {
            get => PlayerPrefs.GetInt(ENABLED_KEY) == 1;
            set
            {
                PlayerPrefs.SetInt(ENABLED_KEY, value ? 1 : 0);
                PlayerPrefs.Save();
                Refresh();
            }
        }

        /// Dựng lười: chỉ khi lần đầu cần hiện.
        internal Button View
        {
            get
            {
                if (view != null) return view;
                view = Ui.NewButton("RepeatButton", "hub-repeat", Run);
                view.Add(new DebugHubIcon(DebugHubIcon.Symbol.Replay));
                view.Add(label = Ui.NewLabel("hub-repeat__label"));
                view.Show(false);
                // Bề rộng theo tên lá: đo xong (layout) mới đặt được mép ngoài thẳng mép entry.
                view.RegisterCallback<GeometryChangedEvent>(_ => PositionNextToBubble());
                document.Layer(HubLayer.Bubble).Add(view);
                return view;
            }
        }

        public void Refresh()
        {
            var line = DebugRegistry.LastCommand;

            // Bật mà chưa có lệnh nào thì ẩn hẳn: một nút rỗng bấm ra lỗi thì tệ hơn là không có nút.
            // Và luôn tôn trọng Visible: LastCommandChanged bắn bất kể hub đang ẩn hay hiện, không check
            // thì một lệnh chạy qua DebugHub.Execute (code game) trong lúc hub đang ẩn có chủ đích sẽ tự bật nút lên.
            var visible = DebugHub.Visible && Enabled && !string.IsNullOrEmpty(line);
            SetShown(visible);
            if (visible) Present(line);
        }

        /// Object (LateUpdate) và element đi cùng nhau. Ẩn khi chưa từng dựng thì khỏi dựng.
        internal void SetShown(bool shown)
        {
            if (view != null || shown) View.Show(shown);
            gameObject.SetActive(shown);
        }

        /// Nhãn là tên lá của lệnh sẽ chạy: một nút một chạm chạy lại thứ không nhìn thấy là gì thì không ai dám bấm.
        internal void Present(string line)
        {
            var path = line.Split(' ')[0];
            var dot = path.LastIndexOf('.');
            _ = View;
            label.text = dot >= 0 ? path.Substring(dot + 1) : path;
            PositionNextToBubble();
        }

        /// DebugHub gọi, không phải Awake: object lưu inactive trong prefab và chỉ bật khi đã có lệnh.
        internal void Initialize()
        {
            bubble.DragStateChanged += OnBubbleDragStateChanged;
            DebugRegistry.LastCommandChanged += Refresh;
            Refresh();
        }

        /// Cặp với Initialize, cũng do DebugHub gọi: OnDestroy không chạy trên object chưa từng active.
        internal void Release()
        {
            DebugRegistry.LastCommandChanged -= Refresh;
            bubble.DragStateChanged -= OnBubbleDragStateChanged;
        }

        /// Bubble chỉ dời lúc trượt về mép sau khi thả (lúc kéo thì nút này ẩn) — đứng yên thì không đụng style.
        private void LateUpdate()
        {
            if (!bubble.Settled) PositionNextToBubble();
        }

        private void OnBubbleDragStateChanged(bool dragging)
        {
            // Kéo bubble phải đọc như một vật dưới ngón tay: nút phụ biến mất, thả xong hiện lại cạnh nó.
            if (dragging) SetShown(false);
            else Refresh();
        }

        /// Dưới entry (entry ở nửa dưới màn hình thì trên), mép ngoài thẳng mép ngoài entry: đặt cạnh thì nhãn dài lòi
        /// vào giữa màn hình. Hệ gốc giữa, y hướng lên: y ≥ 0 là nửa trên.
        internal void PositionNextToBubble()
        {
            if (view == null) return;
            var own = view.layout.size;
            var entry = bubble.Size;
            if (float.IsNaN(own.x) || float.IsNaN(entry.x)) return;
            var alignX = (entry.x - own.x) * 0.5f;
            var x = bubble.DockedEdge == FloatingBubble.Edge.Right ? alignX : -alignX;
            var gapY = entry.y * 0.5f + own.y * 0.5f + GAP;
            var y = bubble.Position.y >= 0f ? -gapY : gapY;
            Ui.PlaceCentered(view, bubble.Position + new Vector2(x, y));
        }

        private void Run() => DebugHub.Repeat(DebugRegistry.LastCommand);
    }
}
