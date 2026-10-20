using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Khung panel, dựng một lần bằng code. Mọi thứ về nhìn ở UI/DebugHub.uss — ở đây chỉ có cấu trúc. Window cao theo
    /// nội dung và dừng ở max-height nhờ flex: không còn đo hai lượt, không còn tự nới row theo chữ.
    public partial class DebugHubPanel
    {
        private bool built;
        private VisualElement overlay;
        private VisualElement window;
        private VisualElement searchRow;
        private Button backButton;
        private Button searchButton;
        private Button moreButton;
        private Button helpButton;
        private Button closeButton;
        private Button clearSearch;
        private Button subtitle;
        private Label title;
        private Label logBadge;
        private TextField searchInput;
        private ScrollView scroll;
        /// Dựng trong Build, không ở field initializer: Unity cấm tạo VisualElement trong constructor của MonoBehaviour.
        private DebugHubBar footer;
        private readonly LogView logView = new();

        /// Dựng lười: panel tắt sẵn trong prefab, EditMode test không gọi Awake.
        private void Build()
        {
            if (built) return;
            built = true;

            overlay = new VisualElement { name = "Panel" };
            overlay.AddToClassList("hub-overlay");
            overlay.Show(false);
            overlay.Add(Ui.NewButton("BG", "hub-backdrop", Close));
            // Neo trên chứ không căn giữa: mỗi trang cao một khác, căn giữa là header (back, ×) nhảy chỗ sau mỗi cú bấm và
            // mỗi phím gõ tìm. Khoảng trên = nửa phần dư khi window cao tối đa: trang đầy vẫn đứng đúng chỗ cũ.
            var top = new VisualElement { name = "Top", pickingMode = PickingMode.Ignore };
            top.style.flexShrink = 0;
            top.style.height = Length.Percent((1f - maxScreenHeight) * 50f);
            overlay.Add(top);

            window = new VisualElement { name = "Window" };
            window.AddToClassList("hub-window");
            window.style.maxWidth = maxWindowWidth;
            window.style.maxHeight = Length.Percent(maxScreenHeight * 100f);
            overlay.Add(window);
            window.Add(BuildHeader());

            scroll = new ScrollView(ScrollViewMode.Vertical) { name = "Scroll View" };
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            Ui.Scrollable(scroll);
            scroll.AddToClassList("hub-scroll");
            window.Add(scroll);
            logView.Build(this, window, scroll);
            footer = new DebugHubBar();
            footer.Root.Show(false);
            window.Add(footer.Root);
            window.Add(BuildTabs());

            document.Layer(HubLayer.Panel).Add(overlay);
        }

        private VisualElement BuildHeader()
        {
            var header = new VisualElement { name = "Header" };
            header.AddToClassList("hub-header");

            var top = new VisualElement();
            top.AddToClassList("hub-header__top");
            top.Add(backButton = Ui.NewButton("Back", "hub-header__back", Pop, "‹"));

            // Cột tiêu đề: dòng nhỏ (đường dẫn / address) TRÊN tiêu đề, cùng một hàng header — không còn một hàng 72 riêng.
            // Drill 4 tầng thì tiêu đề chỉ còn tên lá, dòng này nói mình đang ở đâu. Bấm cả cột là copy (vùng chạm cao bằng
            // header, không chỉ dòng chữ nhỏ).
            var heading = new VisualElement { name = "Heading" };
            heading.AddToClassList("hub-header__heading");
            heading.AddManipulator(new Clickable(CopySubtitle));
            heading.Add(subtitle = Ui.NewButton("Subtitle", "hub-header__subtitle", CopySubtitle));
            heading.Add(title = Ui.NewLabel("hub-header__title"));
            title.name = "Title";
            // Tiêu đề giữ font game (nhận diện của game), chữ nội dung có thể là font OS (HubDocument).
            var titleFont = HubDocument.TitleFont;
            if (titleFont) title.style.unityFontDefinition = FontDefinition.FromSDFFont(titleFont);
            top.Add(heading);

            var tools = new VisualElement { name = "Buttons" };
            tools.AddToClassList("hub-header__tools");
            tools.Add(searchButton = Ui.NewIconButton("Search", DebugHubIcon.Symbol.Search, ToggleSearch));
            tools.Add(moreButton = Ui.NewIconButton("More", DebugHubIcon.Symbol.More, () =>
            {
                if (stack.Count > 0) stack.Peek().Page.More?.Invoke(this);
            }));
            tools.Add(helpButton = Ui.NewIconButton("Help", DebugHubIcon.Symbol.Help, () => Push(HelpPage.Build())));
            top.Add(tools);
            top.Add(closeButton = Ui.NewButton("Close", "hub-header__close", Close, "×"));
            header.Add(top);

            searchRow = new VisualElement { name = "SearchRow" };
            searchRow.AddToClassList("hub-header__search");
            searchRow.Add(searchInput = new TextField { name = "SearchInput" });
            searchRow.Add(clearSearch = Ui.NewIconButton("ClearSearch", DebugHubIcon.Symbol.Close, ClearSearch));
            clearSearch.AddToClassList("hub-header__clear");
            searchInput.RegisterValueChangedCallback(e =>
            {
                pendingQuery = e.newValue;
                searchDue = Time.unscaledTime + 0.12f;
                clearSearch.Show(e.newValue.Length > 0);
            });
            searchRow.Show(false);
            header.Add(searchRow);

            var divider = new VisualElement();
            divider.AddToClassList("hub-header__divider");
            header.Add(divider);
            return header;
        }

        private void ToggleSearch()
        {
            if (searchRow.Shown()) CloseSearch();
            else OpenSearch();
        }

        /// Xoá từ khoá và gõ tiếp ngay: trên máy, giữ phím xoá từng chữ là cách duy nhất trước đây.
        private void ClearSearch()
        {
            searchInput.SetValueWithoutNotify(string.Empty);
            clearSearch.Show(false);
            Query = string.Empty;
            searchInput.Focus();
        }

        private void CopySubtitle()
        {
            if (stack.Count == 0 || string.IsNullOrEmpty(stack.Peek().Page.Subtitle)) return;
            GUIUtility.systemCopyBuffer = stack.Peek().Page.Subtitle;
            ShowResult("đã copy address", false);
        }

        private void ShowSubtitle(string address)
        {
            var has = !string.IsNullOrEmpty(address);
            subtitle.Show(has);
            subtitle.text = has ? LogText.Escape(TailOf(address, 40)) : string.Empty;
        }

        /// Cắt từ đầu: `…RootScope[0].PlayerSave.Profile` nói được mình đang ở đâu, còn
        /// `#Harvest.RootScope[0].Player…` thì không.
        internal static string TailOf(string address, int max)
        {
            return address.Length <= max ? address : "…" + address.Substring(address.Length - max + 1);
        }
    }
}
