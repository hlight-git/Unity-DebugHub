using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Chấm màu + chữ ngắn, Inline. Chạm để copy chữ như row giá trị. Thay chuỗi "yes/no", "(chưa có)", ✓✗⚠ của game.
    public sealed class StatusWidget : DebugWidget
    {
        private static readonly string[] Levels =
            { "widget-status--good", "widget-status--warn", "widget-status--bad", "widget-status--off" };

        private readonly Func<Status> get;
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
            root.RegisterCallback<ClickEvent>(_ =>
            {
                GUIUtility.systemCopyBuffer = current;
                DebugHub.Panel?.ShowResult($"đã copy {current}", false);
            });
            return root;
        }

        public override void Update()
        {
            var status = get();
            current = status.Text ?? string.Empty;
            text.text = LogText.Escape(current);
            for (var i = 0; i < Levels.Length; i++) root.EnableInClassList(Levels[i], (int)status.Level == i);
        }
    }
}
