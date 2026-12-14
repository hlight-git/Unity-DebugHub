using System;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Nút nổi mở hub: một dòng đếm log mới chưa xem `log/cảnh báo/lỗi` (vd. `6/0/0`), mỗi số một màu (mờ / vàng / đỏ), không
    /// icon — gọn hơn ba hàng icon + số của bản cũ, ít che màn chơi.
    public class DebugHubEntry : UnityEngine.MonoBehaviour
    {
        /// Số 0 mờ đi để số khác 0 nổi lên; vẫn hiện để ô không đổi hình.
        private const float ZERO_ALPHA = 0.45f;

        private static readonly string[] Names = { "Log", "Warning", "Error" };

        [UnityEngine.SerializeField] private HubDocument document;
        [UnityEngine.SerializeField] private FloatingBubble floatingBubble;

        private VisualElement view;
        private readonly Label[] labels = new Label[3];

        public event Action Clicked;

        /// Bong bóng kéo được của entry: dock ghim bám theo nó và ẩn khi nó đang bị kéo.
        internal FloatingBubble Bubble => floatingBubble;

        /// Bật cả hai: object (Update của bubble) và element (vẽ, nhận chạm).
        public bool Activating
        {
            get => gameObject.activeInHierarchy;
            set
            {
                if (value == gameObject.activeInHierarchy) return;
                Build();
                view.Show(value);
                gameObject.SetActive(value);
            }
        }

        internal VisualElement View
        {
            get
            {
                Build();
                return view;
            }
        }

        /// Log Unity mới chưa xem theo loại, từ lần mở trang log gần nhất (spec ① §5.1). Quá 99 thì 99+.
        public void SetCounts(long logs, long warnings, long errors)
        {
            Build();
            SetCount(LogGroup.Log, logs);
            SetCount(LogGroup.Warning, warnings);
            SetCount(LogGroup.Error, errors);
        }

        internal string CountText(LogGroup group)
        {
            Build();
            return labels[(int)group].text;
        }

        internal float CountOpacity(LogGroup group)
        {
            Build();
            return labels[(int)group].style.opacity.value;
        }

        private void SetCount(LogGroup group, long value)
        {
            labels[(int)group].text = LogText.Badge(value);
            labels[(int)group].style.opacity = value > 0 ? 1f : ZERO_ALPHA;
        }

        /// Dựng lười chứ không ở Awake: object lưu tắt trong prefab, EditMode test không gọi Awake.
        private void Build()
        {
            if (view != null) return;
            view = new VisualElement { name = "Entry" };
            view.AddToClassList("hub-entry");
            for (var i = 0; i < Names.Length; i++)
            {
                // Gạch chéo giữa hai số: màu trung tính, luôn rõ (số 0 mờ, gạch thì không).
                if (i > 0) view.Add(Ui.NewLabel("hub-entry__slash", "/"));
                var label = labels[i] = Ui.NewLabel("hub-entry__label", "0");
                label.name = Names[i];
                label.AddToClassList("hub-entry__label--" + Names[i].ToLowerInvariant());
                label.style.opacity = ZERO_ALPHA;
                view.Add(label);
            }
            view.Show(false);
            document.Layer(HubLayer.Bubble).Add(view);
            floatingBubble.Attach(view);
            floatingBubble.Tapped += () => Clicked?.Invoke();
            // Kéo vào X là tester cố ý tắt bong bóng: nhớ cho phiên sau.
            floatingBubble.Dismissed += () =>
            {
                DebugHub.Visible = false;
                DebugHub.RememberEntry(false);
            };
        }
    }
}
