using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Chấm màu + chữ ngắn, Inline. Chạm để copy chữ như row giá trị. Thay chuỗi "yes/no", "(chưa có)", ✓✗⚠ của game.
    public sealed class StatusWidget : DebugWidget
    {
        private static readonly string[] Classes =
            { "widget-status--good", "widget-status--warn", "widget-status--bad", "widget-status--off" };

        private Func<Status> get;
        private VisualElement root;
        private Label text;
        private string current = string.Empty;

        public StatusWidget(Func<Status> get) => this.get = get;

        public override VisualElement Create()
        {
            root = new VisualElement();
            root.AddToClassList("widget-status");
            var dot = new VisualElement();
            dot.AddToClassList("widget-status__dot");
            root.Add(dot);
            root.Add(text = Ui.NewLabel("widget-status__text"));
            // Clickable giữ pointer lúc nhấn: LiveRefreshPaused bỏ nhịp dựng lại giữa nhấn và nhả. ClickEvent trần thì nhịp
            // Live rơi vào giữa là tháo element khỏi panel, mất cú chạm.
            root.AddManipulator(new Clickable(Copy));
            return root;
        }

        /// Chữ rỗng thì không copy: xoá mất clipboard của người dùng để lấy một dòng toast "đã copy ".
        private void Copy()
        {
            if (current.Length == 0) return;
            GUIUtility.systemCopyBuffer = current;
            // Chữ của game: qua Escape như mọi chỗ khác hiện dữ liệu.
            DebugHub.Panel?.ShowResult($"đã copy {LogText.Escape(current)}", false);
        }

        internal override bool Adopts => true;

        internal override bool Adopt(DebugWidget fresh)
        {
            if (fresh is not StatusWidget other) return false;
            get = other.get;
            return true;
        }

        internal override string Readout() => get().Text;

        public override void Update()
        {
            var status = get();
            var now = status.Text ?? string.Empty;
            // Chữ không đổi thì khỏi escape lại: Update chạy mỗi nhịp Live (plan 7.5).
            if (text.text.Length == 0 || !string.Equals(now, current)) text.text = LogText.Escape(now);
            current = now;
            var active = ClassOf(status.Level);
            foreach (var name in Classes) root.EnableInClassList(name, name == active);
        }

        /// Ánh xạ tường minh, không đánh chỉ số theo giá trị enum: đổi thứ tự StatusLevel không làm lệch màu.
        private static string ClassOf(StatusLevel level) => level switch
        {
            StatusLevel.Good => "widget-status--good",
            StatusLevel.Warn => "widget-status--warn",
            StatusLevel.Bad => "widget-status--bad",
            _ => "widget-status--off",
        };
    }
}
