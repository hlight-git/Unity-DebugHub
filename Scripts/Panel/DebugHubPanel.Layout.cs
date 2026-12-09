using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Khung panel, dựng một lần bằng code. Mọi thứ về nhìn ở UI/*.uss — ở đây chỉ có cấu trúc:
    ///
    /// Panel (lớp phủ cả màn, không nhận chạm) › Safe (vùng an toàn) › Sheet (ngăn kéo neo cạnh, xem SheetController) › tay nắm +
    /// Window (header, vùng cuộn, footer). Window cỡ theo nấc của ngăn chứ không theo nội dung: đổi trang không làm panel nhảy.
    ///
    /// Header ở gốc tab: hai tab Lệnh / Log (chấm đếm trên Log), nút nấc, `⋯`, `×`; trang Lệnh thêm ô tìm dưới tab. Sâu hơn gốc:
    /// `‹` + tiêu đề, kính lúp khi trang tìm được, `⋯` khi trang có thao tác, `×`.
    public partial class DebugHubPanel
    {
        private bool built;
        private VisualElement overlay;
        private VisualElement window;
        private VisualElement searchRow;
        private VisualElement tabStrip;
        private readonly Button[] tabs = new Button[HubTabs.Names.Length];
        private Button backButton;
        private Button searchButton;
        private Button keepButton;
        private Button moreButton;
        private Button closeButton;
        private Button clearSearch;
        private Button subtitle;
        private Button searchBar;
        private Label searchKeyHint;
        private Label title;
        private Label logBadge;

        /// Nút Log ở header trang sâu của tab Lệnh (tab chỉ hiện ở gốc): sang Log một chạm, chồng trang Lệnh giữ nguyên. Chấm đếm như tab.
        private Button logJump;
        private Label logJumpBadge;

        /// Vạch command đã nhảy tới bằng nút Log: bấm lại lần nữa (không chạy gì mới) thì về chỗ đang đọc, không kéo lại.
        private long revealedMark;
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

            // Không còn nền tối: Nửa màn chạm ra ngoài ngăn là xuống game, Toàn màn thì chẳng còn "ngoài".
            overlay = new VisualElement { name = "Panel", pickingMode = PickingMode.Ignore };
            overlay.AddToClassList("hub-overlay");
            overlay.Show(false);
            safe = new VisualElement { name = "Safe", pickingMode = PickingMode.Ignore };
            safe.AddToClassList("hub-safe");
            overlay.Add(safe);
            sheet = new VisualElement { name = "Sheet" };
            sheet.AddToClassList("hub-sheet");
            safe.Add(sheet);
            drawer = new SheetController(this, safe, sheet);

            window = new VisualElement { name = "Window" };
            window.AddToClassList("hub-window");
            window.RegisterCallback<GeometryChangedEvent>(OnWindowSized);
            // Phím của ô nhập trong window (ô tìm, ô của row): DebugHubPanel.Keys.
            WireFieldKeys(window);
            sheet.Add(window);
            var header = BuildHeader();
            window.Add(header);

            scroll = new ScrollView(ScrollViewMode.Vertical) { name = "Scroll View" };
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            Ui.Scrollable(scroll);
            scroll.AddToClassList("hub-scroll");
            window.Add(scroll);
            logView.Build(this, window, scroll);
            drawer.PullFrom(window, header, () => VisibleScroll);
            footer = new DebugHubBar();
            footer.Root.Show(false);
            window.Add(footer.Root);

            document.Layer(HubLayer.Panel).Add(overlay);
        }

        private VisualElement BuildHeader()
        {
            var header = new VisualElement { name = "Header" };
            header.AddToClassList("hub-header");

            var top = new VisualElement { name = "Top" };
            top.AddToClassList("hub-header__top");
            top.Add(backButton = Ui.NewButton("Back", "hub-header__back", Pop, "‹"));
            top.Add(title = Ui.NewLabel("hub-header__title"));
            title.name = "Title";
            // Tiêu đề dùng font của cả hub (font OS khi có, HubDocument) như bản uGUI — font game đậm của bản UI Toolkit cũ lệch mốc.

            // Hai tab chiếm đúng chỗ của tiêu đề (gốc tab thì tiêu đề ẩn).
            tabStrip = new VisualElement { name = "Tabs" };
            tabStrip.AddToClassList("hub-tabs");
            for (var i = 0; i < tabs.Length; i++)
            {
                var tab = (HubTab)i;
                tabs[i] = Ui.NewButton("Tab " + HubTabs.Names[i], "hub-tab", () => ShowTab(tab), HubTabs.Names[i]);
                tabStrip.Add(tabs[i]);
            }
            // Số lỗi + cảnh báo chưa xem: góc phải của tab Log.
            tabs[(int)HubTab.Log].Add(logBadge = Ui.NewLabel("hub-badge"));
            logBadge.name = "Badge";
            logBadge.pickingMode = PickingMode.Ignore;
            top.Add(tabStrip);

            var tools = new VisualElement { name = "Buttons" };
            tools.AddToClassList("hub-header__tools");
            tools.Add(logJump = Ui.NewIconButton("LogJump", DebugHubIcon.Symbol.Log, JumpToLog));
            logJump.Add(logJumpBadge = Ui.NewLabel("hub-badge"));
            logJumpBadge.name = "Badge";
            logJumpBadge.pickingMode = PickingMode.Ignore;
            tools.Add(searchButton = Ui.NewIconButton("Search", DebugHubIcon.Symbol.Search, ToggleSearch));
            // Nút nấc (gốc tab): cửa sổ nửa dưới, sáng ngọc khi Nửa màn — bấm đổi Nửa ↔ Toàn như bấm tay nắm.
            tools.Add(keepButton = Ui.NewIconButton("Detent", DebugHubIcon.Symbol.Keep, ToggleDetent));
            keepButton.AddToClassList("hub-header__keep");
            tools.Add(moreButton = Ui.NewIconButton("More", DebugHubIcon.Symbol.More, OpenMenu));
            top.Add(tools);
            top.Add(closeButton = Ui.NewButton("Close", "hub-header__close", Dismiss, "×"));
            header.Add(top);

            // Dòng address dưới tiêu đề: drill 4 tầng thì tiêu đề chỉ còn tên lá, dòng này nói mình đang ở đâu. Bấm là copy.
            header.Add(subtitle = Ui.NewButton("Subtitle", "hub-header__subtitle", CopySubtitle));

            // Ô tìm của trang Lệnh: một nút trông như ô tìm, bấm là mở bảng lệnh (DebugHubPanel.Palette). Ô tìm thật của
            // header nằm cùng chỗ, cho trang sâu hơn (kính lúp) và lúc đang tìm.
            searchBar = Ui.NewButton("SearchBar", "hub-header__bar", () => OpenPalette());
            var lens = new DebugHubIcon(DebugHubIcon.Symbol.Search);
            lens.AddToClassList("hub-header__bar-icon");
            searchBar.Add(lens);
            var hint = Ui.NewLabel("hub-header__bar-text", "Tìm lệnh…");
            hint.pickingMode = PickingMode.Ignore;
            searchBar.Add(hint);
            // Gợi ý phím ở mép phải, chỉ ở Gọn (chuột, bàn phím).
            searchBar.Add(searchKeyHint = Ui.NewLabel("hub-header__bar-key", PaletteKeyHint));
            searchKeyHint.name = "KeyHint";
            searchKeyHint.pickingMode = PickingMode.Ignore;
            header.Add(searchBar);

            searchRow = new VisualElement { name = "SearchRow" };
            searchRow.AddToClassList("hub-header__search");
            searchRow.Add(searchInput = new TextField { name = "SearchInput" });
            searchRow.Add(clearSearch = Ui.NewIconButton("ClearSearch", DebugHubIcon.Symbol.Close, ClearSearch));
            clearSearch.AddToClassList("hub-header__clear");
            searchInput.RegisterValueChangedCallback(e =>
            {
                nav.Type(e.newValue, Time.unscaledTime + 0.12f);
                clearSearch.Show(e.newValue.Length > 0);
            });
            // Chữ từ bàn phím ảo không bị bôi. Xong = rời ô (từ khoá vẫn áp sau 0,12 s như lúc gõ).
            SoftKeyboard.Attach(searchInput);
            searchRow.Show(false);
            header.Add(searchRow);

            var divider = new VisualElement();
            divider.AddToClassList("hub-header__divider");
            header.Add(divider);
            return header;
        }

        /// Phím mở bảng lệnh như hiện ở ô tìm: Cmd trên máy Apple, Ctrl nơi khác.
        internal static string PaletteKeyHint =>
            Application.platform is RuntimePlatform.OSXPlayer or RuntimePlatform.OSXEditor or RuntimePlatform.IPhonePlayer
                ? "Cmd K"
                : "Ctrl K";

        /// Gợi ý phím trên ô tìm của trang Lệnh; null trước khi header dựng.
        internal Label SearchKeyHint => searchKeyHint;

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
            if (nav.Depth == 0 || string.IsNullOrEmpty(nav.Top.Page.Subtitle)) return;
            GUIUtility.systemCopyBuffer = nav.Top.Page.Subtitle;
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

        #region Tab

        /// Panel đang ở gốc một tab (đáy stack là trang Lệnh / Log): header hiện hai tab thay cho tiêu đề.
        internal bool TabsShown => nav.Depth == 1 && nav.Top.Page.Tab.HasValue;

        /// Tab đang mở; null khi đang ở trang sâu hơn gốc.
        internal HubTab? CurrentTab => TabsShown ? nav.Top.Page.Tab : null;

        /// Đổi tab. Mỗi tab giữ chồng trang riêng (PageNavigator.Switch): về một tab là về đúng trang, đúng chỗ cuộn lúc rời nó — kể cả
        /// trang sâu (đang gọi method ở Duyệt, sang Log xem rồi bấm Lệnh là về lại method đó). <paramref name="toRoot"/>: về gốc tab, bỏ các
        /// tầng phía trên (dock ghim mở danh sách ghim ở gốc Lệnh).
        internal void ShowTab(HubTab tab, bool toRoot = false)
        {
            if (nav.Depth == 0 || !IsOpen) return;
            if (nav.RootTab == tab)
            {
                if (nav.Depth == 1 || !toRoot) return;
                SavePageState();
                nav.PopToRoot();
            }
            else
            {
                SavePageState();
                if (!nav.Switch(tab)) nav.Push(HubTabs.PageOf(tab));
                else if (toRoot) nav.PopToRoot();
            }
            Rebuild();
            RestoreScroll(nav.Top.Scroll);
        }

        /// Nút Log hiện ở trang sâu của tab Lệnh (không ở gốc tab — đã có tab Log —, không ở chồng không thuộc tab nào: đổi tab sẽ bỏ nó).
        internal bool LogJumpShown => !TabsShown && nav.Depth > 1 && nav.RootTab == HubTab.Commands;

        /// Sang tab Log. Có lệnh / method vừa chạy (vạch mới chưa nhảy tới) thì mở ở gốc Log, cuộn tới vạch đó: log nó in ra nằm ngay
        /// dưới. Bấm tab Lệnh là về đúng trang này.
        internal void JumpToLog()
        {
            var mark = LogRecorder.LastMark;
            var fresh = mark > revealedMark;
            if (fresh)
            {
                LogModel.Shared.RevealSeq = mark;
                revealedMark = mark;
            }
            ShowTab(HubTab.Log, toRoot: fresh);
        }

        private void PaintTabs(HubTab current)
        {
            for (var i = 0; i < tabs.Length; i++) tabs[i].EnableInClassList("hub-tab--on", i == (int)current);
        }

        /// Chấm đếm của tab Log đang hiện số nào; -1 = chưa vẽ.
        private long badgeShown = -1;

        /// Lỗi + cảnh báo Unity chưa xem, như ô đếm trên bong bóng (log native không tính). Ở tab Log thì ẩn: đang xem. Update gọi
        /// mỗi frame khi đang ở gốc tab — chỉ so một số nguyên, gán chữ khi đổi.
        private void RefreshLogBadge(bool force)
        {
            var seen = LogModel.Shared.Seen;
            var unseen = LogRecorder.CountOf(LogGroup.Error) - seen[(int)LogGroup.Error] +
                         LogRecorder.CountOf(LogGroup.Warning) - seen[(int)LogGroup.Warning];
            if (CurrentTab == HubTab.Log) unseen = 0;
            if (!force && unseen == badgeShown) return;
            badgeShown = unseen;
            logBadge.Show(unseen > 0);
            logJumpBadge.Show(unseen > 0);
            if (unseen > 0) logBadge.text = logJumpBadge.text = LogText.Badge(unseen);
        }

        #endregion
    }
}
