using System;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Nút nổi mở hub: một ô đếm log mới chưa xem — Log / Cảnh báo / Lỗi — như nút nổi của IngameDebugConsole.
    public class DebugHubEntry : UnityEngine.MonoBehaviour
    {
        /// Số 0 mờ đi để số khác 0 nổi lên; vẫn hiện để ô không đổi hình.
        private const float ZERO_ALPHA = 0.45f;

        private static readonly string[] Names = { "Log", "Warning", "Error" };
        private static readonly DebugHubIcon.Symbol[] Icons =
            { DebugHubIcon.Symbol.Info, DebugHubIcon.Symbol.Warning, DebugHubIcon.Symbol.Error };

        [UnityEngine.SerializeField] private HubDocument document;
        [UnityEngine.SerializeField] private FloatingBubble floatingBubble;

        private VisualElement view;
        private readonly VisualElement[] groups = new VisualElement[3];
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
            return groups[(int)group].style.opacity.value;
        }

        private void SetCount(LogGroup group, long value)
        {
            labels[(int)group].text = LogText.Badge(value);
            groups[(int)group].style.opacity = value > 0 ? 1f : ZERO_ALPHA;
        }

        /// Dựng lười chứ không ở Awake: object lưu tắt trong prefab, EditMode test không gọi Awake.
        private void Build()
        {
            if (view != null) return;
            view = new VisualElement { name = "Entry" };
            view.AddToClassList("hub-entry");
            for (var i = 0; i < Names.Length; i++)
            {
                var group = groups[i] = new VisualElement { name = Names[i] };
                group.AddToClassList("hub-entry__count");
                group.AddToClassList("hub-entry__count--" + Names[i].ToLowerInvariant());
                group.Add(new DebugHubIcon(Icons[i]));
                group.Add(labels[i] = Ui.NewLabel("hub-entry__label", "0"));
                group.style.opacity = ZERO_ALPHA;
                view.Add(group);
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
