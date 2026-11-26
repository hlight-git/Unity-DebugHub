using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Panel duy nhất của debug hub. Nội dung do page dựng ra qua các hàm Add*; điều hướng bằng stack.
    /// Đáy stack là gốc một tab (Lệnh / Log): header hiện hai tab; đổi tab = thay đáy stack. Mở sâu hơn thì
    /// header là ‹ + tiêu đề; ‹ lùi từng bước; × đóng panel (stack giữ nguyên). Window là một ngăn kéo neo cạnh màn hình
    /// (DebugHubPanel.Sheet).
    ///
    /// Ngôn ngữ hình ảnh: row tối + chevron = đi sang page khác, row tối + tên accent = chạy ngay,
    /// row nền accent = hành động chính của page (một cái mỗi page), row tối + switch = bật/tắt.
    public partial class DebugHubPanel : MonoBehaviour
    {
        /// Tên của command chạy ngay. Đủ để đọc ra "bấm là chạy" mà không phải tô nền cả row.
        private static readonly Color AccentColor = new Color(0.60f, 0.87f, 0.83f);

        [SerializeField] private Button backgroundButton;
        [SerializeField] private Button backButton;
        [SerializeField] private TMP_Text title;
        [Tooltip("Dòng address dưới tiêu đề; bấm là copy.")]
        [SerializeField] private TMP_Text subtitle;
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private RectTransform content;
        [SerializeField] private RectTransform window;
        [Tooltip("Dòng kết quả nổi cạnh bong bóng (giữa đáy khi bong bóng ẩn). Nằm ngoài panel nên vẫn thấy sau khi panel đóng.")]
        [SerializeField] private DebugHubToast toast;

        [Header("Log")]
        [SerializeField] private LogView logView;
        [Tooltip("Số lỗi + cảnh báo chưa xem. Ẩn/hiện qua object cha (Badge), được dời sang tab Log lúc dựng header.")]
        [SerializeField] private TMP_Text logBadge;
        [Tooltip("Nút ⋯: ở gốc tab mở trang Thêm (thao tác của trang + mục của hub), trang khác mở thao tác của trang.")]
        [SerializeField] private Button moreButton;
        [Tooltip("Hàng nút ghim đáy window, ngoài vùng cuộn (trang chi tiết log). Tắt mặc định; bật qua ShowBar.")]
        [SerializeField] private DebugHubBar footer;

        [Header("Header")]
        [SerializeField] private TMP_InputField searchInput;
        [SerializeField] private Button searchButton;
        [SerializeField] private Button closeButton;

        private string query = string.Empty;

        [Header("Row templates (inactive children of content)")]
        [SerializeField] private DebugHubRow buttonTemplate;
        [SerializeField] private DebugHubRow navTemplate;
        [SerializeField] private DebugHubRow actionTemplate;
        [SerializeField] private DebugHubRow toggleTemplate;
        [SerializeField] private DebugHubRow inputTemplate;
        [SerializeField] private DebugHubRow textTemplate;

        private sealed class PageState
        {
            public DebugPage Page;
            public string Query = string.Empty;
            public bool SearchOpen;
            public float Scroll = 1f;
            public int Offset;
        }

        private readonly Stack<PageState> stack = new();
        private float nextRefresh;
        private bool refreshLater;
        private string pendingQuery;
        private float searchDue;
        private Vector2 fittedCanvasSize;
        private Rect fittedSafeArea;
        private string lastBuildError;
        private DebugHubDensity density = DebugHubDensity.Comfy;

        /// Đang dựng một trang lưới ở mật độ Gọn: Spawn đánh dấu row hẹp để PairNarrowRows ghép. Chỉ đúng trong Rebuild.
        private bool buildingGrid;

        /// Window đủ rộng cho lưới hai cột lúc dựng trang lần cuối (WideEnoughForGrid).
        private bool wideAtBuild;

        public bool IsOpen => gameObject.activeSelf;

        /// Hệ số cỡ mà DebugHub đang áp cho CanvasScaler (HubScale.Effective). Chưa gán (panel dựng riêng, test) thì theo mật độ.
        /// Hằng tính theo pixel thật (bề rộng tối đa của window, bảng lệnh) chia cho số này.
        internal float UiScale
        {
            get => uiScale > 0f ? uiScale : HubDensity.ScaleOf(density);
            set => uiScale = value;
        }

        private float uiScale;

        /// Mật độ của panel. Mặc định Thoáng = đúng hình của prefab, nên panel dựng riêng (test) không đổi gì; DebugHub gán
        /// giá trị thật (<see cref="HubDensity"/>) lúc hub hiện và mỗi lần nó đổi. Đổi lúc panel mở thì dựng lại trang đang
        /// xem, giữ nguyên stack, từ khoá và vị trí cuộn. Cỡ chữ/dòng không đổi ở đây: DebugHub đổi CanvasScaler.
        internal DebugHubDensity Density
        {
            get => density;
            set
            {
                if (density == value) return;
                density = value;
                Refresh();
            }
        }

        internal bool TopIsFixedHeight => stack.Count > 0 && stack.Peek().Page.FixedHeight;

        /// Trang trên cùng là danh sách log (tab Log), không tính trang chi tiết.
        internal bool TopIsLog => stack.Count > 0 && stack.Peek().Page.IsLog;

        /// Nội dung dòng kết quả lần cuối đã hiện (rỗng = không hiện / đã ẩn). Test đọc cái này thay vì bới vào toast.
        public string LastResult { get; private set; }

        /// Số tầng đang mở. Test dùng để biết một cú bấm đã pop hay chưa thay vì giả định
        /// Awake có chạy hay không.
        internal int StackDepth => stack.Count;

        /// Từ khoá của trang hiện tại. Ô nhập ở Header để giữ focus khi content được dựng lại.
        /// Gán trực tiếp áp ngay; thao tác gõ qua UI được gom trong 120 ms để tránh dựng lại mỗi ký tự.
        internal string Query
        {
            get => query;
            set
            {
                value ??= string.Empty;
                pendingQuery = null;
                if (query == value) return;
                query = value;
                searchInput.SetTextWithoutNotify(query);
                if (stack.Count == 0) return;
                stack.Peek().Offset = 0;
                if (query.Length > 0) stack.Peek().SearchOpen = true;
                Rebuild();
                RestoreScroll(1f);
            }
        }

        internal void OpenSearch()
        {
            if (stack.Count == 0 || !stack.Peek().Page.Searchable) return;
            stack.Peek().SearchOpen = true;
            ApplyHeader(stack.Peek().Page);
            FitWindowToContent();
            searchInput.Select();
            searchInput.ActivateInputField();
        }

        internal void CloseSearch()
        {
            if (stack.Count > 0) stack.Peek().SearchOpen = false;
            searchInput.gameObject.SetActive(false);
            Query = string.Empty;
            if (stack.Count > 0)
            {
                ApplyHeader(stack.Peek().Page);
                FitWindowToContent();
            }
        }

        private void Awake()
        {
            backgroundButton.onClick.AddListener(BackgroundClicked);
            backButton.onClick.AddListener(Pop);
            closeButton.onClick.AddListener(Close);

            searchButton.onClick.AddListener(() =>
            {
                if (searchInput.gameObject.activeSelf) CloseSearch();
                else OpenSearch();
            });
            searchInput.onValueChanged.AddListener(value =>
            {
                pendingQuery = value;
                searchDue = Time.unscaledTime + 0.12f;
            });
            if (subtitle.TryGetComponent<Button>(out var copy))
            {
                copy.onClick.AddListener(() =>
                {
                    if (stack.Count == 0 || string.IsNullOrEmpty(stack.Peek().Page.Subtitle)) return;
                    GUIUtility.systemCopyBuffer = stack.Peek().Page.Subtitle;
                    ShowResult("đã copy address", false);
                });
            }
            moreButton.onClick.AddListener(OpenMenu);
        }

        private void Update()
        {
            if (!IsOpen || stack.Count == 0) return;
            TickTimers();
            // Cỡ canvas hoặc vùng an toàn đổi (xoay máy, kể cả xoay 180° chỉ đổi bên tai thỏ; ẩn/hiện status bar): xếp lại ngăn.
            if (((RectTransform)transform).rect.size != fittedCanvasSize || HubScreen.SafeArea != fittedSafeArea)
            {
                // Qua ngưỡng lưới hai cột (xoay máy, đổi cỡ chữ, đổi cỡ Game view): dựng lại trang, giữ stack.
                if (WideEnoughForGrid() != wideAtBuild)
                {
                    Refresh();
                    return;
                }
                var position = scrollRect.verticalNormalizedPosition;
                FitWindowToContent();
                RestoreScroll(position);
            }
            // Hai việc rẻ mỗi frame lúc panel mở: so một số nguyên, so vị trí cuộn. Chỉ gán khi đổi.
            if (TabsShown) RefreshLogBadge(false);
            if (pendingQuery != null)
            {
                if (Time.unscaledTime >= searchDue) Query = pendingQuery;
                return;
            }
            TickLive(Time.unscaledTime);
        }

        /// Nhịp dựng lại của trang Live (4 lần/giây) và của RefreshLater. true khi vừa dựng lại. Update gọi với giờ thật; test gọi tay.
        internal bool TickLive(float now)
        {
            if (stack.Count == 0 || !IsOpen) return false;
            if (!stack.Peek().Page.Live && !refreshLater) return false;
            if (now < nextRefresh) return false;
            nextRefresh = now + 0.25f;

            // Chỉ bỏ nhịp khi người dùng đang **gõ**. currentSelectedGameObject != null là sai:
            // Button/Toggle cũng giữ selection sau khi bấm nên panel sẽ đứng hình vĩnh viễn.
            // Cũng bỏ nhịp khi một row đang lên cò (`.Confirms()`, chờ bấm lần hai) hoặc đang giữ −/+: dựng lại là trả row về pool —
            // mất cò (bấm lần hai thành lần đầu) và nhả nút đang giữ.
            if (RowArming.Armed != null) return false;
            foreach (var row in spawnedRows)
            {
                if (!row) continue;
                if (row.input && row.input.isFocused) return false;
                var inline = row.Inline;
                if (inline && (inline.IsFocused || inline.Holding)) return false;
            }
            // KHÔNG chặn theo searchInput: nó nằm trong Header, **ngoài** `content`, nên Rebuild() không
            // đụng tới nó và focus không mất. Chặn ở đây là trang bộ chọn không bao giờ hiện được kết quả
            // gợi ý (kết quả về từ thread nền đúng lúc người dùng đang gõ).

            refreshLater = false;
            Refresh();
            return true;
        }

        /// Xin **một** nhịp dựng lại ở lượt refresh kế tiếp, cho trang không Live. Trang bộ chọn gọi cái
        /// này khi còn chờ gợi ý từ thread nền, và thôi gọi khi kết quả đã về — Live 4 lần/giây trên một
        /// danh sách 170 assembly là ~0,35 s mỗi nhịp, trong khi chỉ lúc chờ mới cần dựng lại.
        internal void RefreshLater() => refreshLater = true;

        /// Mở panel. Đóng panel không xoá stack nên lần mở sau về đúng page đang xem lúc đóng;
        /// <paramref name="root"/> chỉ dùng khi chưa có gì trong stack.
        internal void Show(DebugPage root)
        {
            if (stack.Count > 0 && IsOpen) SavePageState();
            if (stack.Count == 0) stack.Push(new PageState { Page = root });
            gameObject.SetActive(true);
            query = stack.Peek().Query;
            Rebuild();
            RestoreScroll(stack.Peek().Scroll);
        }

        /// Về page gốc, bỏ đường đã đi. Không đặt tên Reset: MonoBehaviour.Reset là magic method của
        /// Unity (menu Reset trong inspector), để trùng tên chỉ gây nhầm.
        internal void ShowFromRoot(DebugPage root)
        {
            stack.Clear();
            query = string.Empty;
            pendingQuery = null;
            Show(root);
        }

        /// Cho dòng kết quả biết bong bóng ở đâu để đứng cạnh nó (DebugHub gọi một lần lúc Awake; hỏi mỗi lần hiện, bong bóng ẩn thì
        /// dòng về giữa đáy). Không gọi thì luôn ở giữa đáy.
        internal void SetResultAnchor(Func<RectTransform> bubble) => toast.SetBubble(bubble);

        /// Dòng kết quả đang hiện (test).
        internal DebugHubToast Toast => toast;

        /// Báo một việc vừa làm (copy, ghim, theo dõi…). **Lỗi luôn hiện**; còn lại chỉ hiện khi người dùng bật "Tất cả" (`hub.results`) —
        /// row / chip loé lên đã là phản hồi. Muốn hiện bất kể cài đặt (kết quả mà người ta xin đọc) thì <see cref="ShowReport"/>.
        public void ShowResult(string text, bool error)
        {
            if (error || ResultLine.All) ShowReport(text, error);
        }

        /// Hiện dòng kết quả không qua cài đặt "Tất cả": lỗi, và kết quả của lệnh `.Reports()` hay "Đang gửi…". Tự ẩn sau 1,5 s
        /// (3 s với lỗi); không chặn chạm, không bấm được.
        internal void ShowReport(string text, bool error)
        {
            LastResult = text;
            toast.SetFloor(DockedTop);
            toast.Show(text, error);
        }

        public void HideResult()
        {
            LastResult = string.Empty;
            toast.Hide();
        }

        internal void Push(DebugPage page)
        {
            SavePageState();
            stack.Push(new PageState { Page = page });
            query = string.Empty;
            Rebuild();
            RestoreScroll(1f);
        }

        internal void Pop()
        {
            pendingQuery = null;
            if (stack.Count > 0) stack.Pop();
            if (stack.Count == 0)
            {
                // Lùi khỏi trang cuối = đóng: quên dòng chọn và trả bàn phím như Close.
                ForgetFocus();
                Clear();
                gameObject.SetActive(false);
                return;
            }
            query = stack.Peek().Query;
            Rebuild();
            RestoreScroll(stack.Peek().Scroll);
        }

        /// Thay trang trên cùng (Trước/Sau ở trang chi tiết): đi qua mười log không chất mười tầng stack.
        internal void Replace(DebugPage page)
        {
            SavePageState();
            if (stack.Count > 0) stack.Pop();
            stack.Push(new PageState { Page = page });
            query = string.Empty;
            Rebuild();
            RestoreScroll(1f);
        }

        /// Trang log gọi từ Build của nó: LogView mượn ScrollRect, giấu Content của row.
        internal void ShowLog(LogModel model) => logView.Open(this, scrollRect, model);

        /// Bấm ra ngoài panel: đóng hẳn bất kể đang ở page nào, khác với Pop() (lùi từng bước qua nút back).
        ///
        /// Giữ nguyên stack: mở lại là về đúng page đang xem, khỏi bò lại từ root mỗi lần — nhất là với
        /// DismissMode.HideHub (ẩn hub để xem game rồi gọi lại tiếp tục làm việc đang làm).
        public void Close()
        {
            dragExtent = null;
            loweredByBack = false;
            if (handle && handle.TryGetComponent<SheetHandle>(out var grip)) grip.Forget();
            if (IsOpen) SavePageState();
            ForgetFocus();
            Clear();
            gameObject.SetActive(false);
        }

        /// Dựng lại trang hiện tại mà giữ vị trí scroll. Trang Live gọi cái này 4 lần/giây.
        internal void Refresh()
        {
            if (stack.Count == 0 || !IsOpen) return;
            var scroll = scrollRect.verticalNormalizedPosition;
            Rebuild();
            scrollRect.verticalNormalizedPosition = scroll;
            SyncScrollbar();
        }

        private void SavePageState()
        {
            if (stack.Count == 0) return;
            var state = stack.Peek();
            state.Query = pendingQuery ?? query;
            state.Scroll = scrollRect.verticalNormalizedPosition;
            pendingQuery = null;
        }

        private void RestoreScroll(float position)
        {
            scrollRect.StopMovement();
            scrollRect.verticalNormalizedPosition = position;
            SyncScrollbar();
        }

        private void Rebuild()
        {
            if (stack.Count == 0 || !IsOpen) return;
            refreshLater = false;
            // Mọi trang đều qua đây: rời trang log thì trả ScrollRect về Content của row.
            logView.Close();
            Clear();
            var page = stack.Peek().Page;
            ApplyHeader(page);

            // Trang nhập liệu/xác nhận không bị thay bằng kết quả command search.
            var browsing = string.IsNullOrEmpty(query) || !page.Searchable;
            // Kết quả tìm giữ một cột: nhãn là full path, nửa chiều ngang thì cắt mất phần nói lệnh nằm ở đâu.
            wideAtBuild = WideEnoughForGrid();
            buildingGrid = density == DebugHubDensity.Compact && page.Grid && browsing && wideAtBuild;

            // Chỗ duy nhất mọi trang đi qua, nên cũng là chỗ duy nhất bắt lỗi: folder của game ném (chưa load
            // level, service chưa có) thì trang hiện một dòng lỗi, không dừng giữa chừng với window sai cỡ.
            try
            {
                if (browsing) page.Build?.Invoke(this);
                else if (page.Search != null) page.Search(this, query);
                lastBuildError = null;
            }
            catch (Exception exception)
            {
                var message = exception.Unwrap().Message;
                // Trang Live dựng lại 4 lần/giây: cùng một lỗi chỉ log một lần.
                if (message != lastBuildError) UnityEngine.Debug.LogException(exception);
                lastBuildError = message;
                AddError("Trang này bị lỗi", message);
            }
            if (buildingGrid) PairNarrowRows();
            buildingGrid = false;

            FitWindowToContent();
            ReapplyFocus();
            builtHalf = SheetHalf;
            Builds++;
        }

        /// Số lần dựng trang (test đếm: đổi nấc chỉ dựng lại một lần).
        internal int Builds { get; private set; }

    }
}
