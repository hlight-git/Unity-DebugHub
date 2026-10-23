using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Bốn khu của hub (spec ⑧ §3.1), mỗi khu một stack riêng. Thứ tự là thứ tự trên tab bar.
    internal enum HubTab
    {
        Commands,
        Log,
        Objects,
        Browse,
    }

    /// Tab bar dưới đáy window: đổi khu một chạm từ mọi độ sâu, nằm ở vùng ngón cái. Mỗi tab giữ stack của nó — đổi tab rồi
    /// quay lại là về đúng trang cũ; bấm tab đang mở là về gốc tab đó.
    public partial class DebugHubPanel
    {
        private static readonly (HubTab Tab, string Label, DebugHubIcon.Symbol Icon)[] TabSpecs =
        {
            (HubTab.Commands, "Lệnh", DebugHubIcon.Symbol.Prompt),
            (HubTab.Log, "Log", DebugHubIcon.Symbol.Log),
            (HubTab.Objects, "Objects", DebugHubIcon.Symbol.Cube),
            (HubTab.Browse, "Duyệt", DebugHubIcon.Symbol.Compass),
        };

        private readonly Stack<PageState>[] stacks = { new(), new(), new(), new() };
        private HubTab tab;
        private VisualElement tabBar;
        private readonly Button[] tabButtons = new Button[4];

        /// Stack của tab đang mở. Mọi điều hướng trong một khu (Push/Pop/Replace) đi trên nó như trước khi có tab.
        private Stack<PageState> stack => stacks[(int)tab];

        internal HubTab CurrentTab => tab;

        private static DebugPage RootOf(HubTab hubTab) => hubTab switch
        {
            HubTab.Log => LogPage.Build(),
            HubTab.Objects => ObjectsPage.Root(),
            HubTab.Browse => BrowsePage.Assemblies(),
            _ => CommandsPage.Root(),
        };

        private VisualElement BuildTabs()
        {
            tabBar = new VisualElement { name = "Tabs" };
            tabBar.AddToClassList("hub-tabs");
            foreach (var spec in TabSpecs)
            {
                var target = spec.Tab;
                var button = Ui.NewButton("Tab" + spec.Tab, "hub-tab", () => SelectTab(target));
                button.Add(new DebugHubIcon(spec.Icon));
                button.Add(Ui.NewLabel("hub-tab__label", spec.Label));
                tabButtons[(int)spec.Tab] = button;
                tabBar.Add(button);
            }
            // Chấm đỏ số lỗi chưa xem nằm trên tab Log: thấy từ mọi trang, không chỉ ở gốc Commands như trước.
            tabButtons[(int)HubTab.Log].Add(logBadge = Ui.NewLabel("hub-badge"));
            logBadge.name = "Badge";
            return tabBar;
        }

        /// Bấm tab. Tab khác: cất trạng thái trang đang xem, mở đỉnh stack của tab kia (gốc nếu chưa vào lần nào). Tab đang
        /// mở: về gốc của nó.
        internal void SelectTab(HubTab next)
        {
            if (stack.Count == 0 || !IsOpen) return;
            pendingQuery = null;
            if (next == tab)
            {
                if (stack.Count <= 1) return;
                while (stack.Count > 1) stack.Pop();
            }
            else
            {
                SavePageState();
                tab = next;
                if (stack.Count == 0) stack.Push(new PageState { Page = RootOf(next) });
            }
            query = stack.Peek().Query;
            Rebuild();
            RestoreScroll(stack.Peek().Scroll);
        }

        /// Mở thẳng một trang làm gốc của tab (bấm dòng kết quả → Log tại đúng lần chạy): bỏ đường đã đi trong tab đó.
        internal void OpenTab(HubTab target, DebugPage root)
        {
            if (stack.Count > 0 && IsOpen) SavePageState();
            tab = target;
            stack.Clear();
            stack.Push(new PageState { Page = root });
            pendingQuery = null;
            query = string.Empty;
            if (!IsOpen)
            {
                SetOpen(true);
            }
            Rebuild();
            RestoreScroll(0f);
        }

        /// Sau khi dựng/vá xong (mới biết trang có footer không): trang tác vụ có footer ẩn tab bar. Window co theo nội dung
        /// ở mọi trang (dừng ở max-height); chỉ trang log và chi tiết log (FixedHeight) cao cố định — danh sách ảo cần chiều
        /// cao, và Trước/Sau không làm footer nhảy.
        private void ApplyChrome(DebugPage page)
        {
            var task = FooterShown;
            tabBar.Show(!task);
            for (var i = 0; i < tabButtons.Length; i++) tabButtons[i].EnableInClassList("hub-tab--on", i == (int)tab);
            window.style.height = page.FixedHeight
                ? new StyleLength(Length.Percent(maxScreenHeight * 100f))
                : new StyleLength(StyleKeyword.Auto);
        }
    }
}
