using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Panel duy nhất của debug hub. Nội dung do page dựng ra qua các hàm Add*; điều hướng bằng stack.
    /// Đáy stack là gốc một tab (Lệnh / Log): header hiện hai tab; đổi tab = thay đáy stack. Mở sâu hơn thì header là ‹ + tiêu đề;
    /// ‹ lùi từng bước; × đóng panel (stack giữ nguyên). Window là một ngăn kéo neo cạnh màn hình (DebugHubPanel.Sheet).
    ///
    /// Ngôn ngữ hình ảnh: row tối + chevron = đi sang page khác, row tối + tên accent = chạy ngay,
    /// row nền accent = hành động chính của page (một cái mỗi page), row tối + switch = bật/tắt.
    public partial class DebugHubPanel : MonoBehaviour
    {
        [SerializeField] private HubDocument document;
        [Tooltip("Dòng kết quả nổi cạnh bong bóng. Nằm ngoài panel nên vẫn thấy sau khi panel đóng.")]
        [SerializeField] private DebugHubToast toast;

        private string query = string.Empty;

        private sealed class PageState
        {
            public DebugPage Page;
            public string Query = string.Empty;
            public bool SearchOpen;

            /// Px từ đầu danh sách (UI Toolkit: 0 = đầu).
            public float Scroll;

            public int Offset;
        }

        private readonly Stack<PageState> stack = new();
        private float nextRefresh;
        private bool refreshLater;
        private string pendingQuery;
        private float searchDue;
        private string lastBuildError;
        private float restoreTo;

        public bool IsOpen => gameObject.activeSelf;

        /// Trang trên cùng là danh sách log (không tính trang chi tiết).
        internal bool TopIsLog => stack.Count > 0 && stack.Peek().Page.IsLog;

        /// Nội dung dòng kết quả lần cuối (rỗng khi đã ẩn / chưa hiện gì). Test đọc cái này thay vì bới vào toast.
        public string LastResult { get; private set; } = string.Empty;

        /// Số tầng đang mở. Test dùng để biết một cú bấm đã pop hay chưa.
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
                Build();
                searchInput.SetValueWithoutNotify(query);
                if (stack.Count == 0) return;
                stack.Peek().Offset = 0;
                if (query.Length > 0) stack.Peek().SearchOpen = true;
                Rebuild();
                RestoreScroll(0f);
            }
        }

        internal void OpenSearch()
        {
            if (stack.Count == 0 || !stack.Peek().Page.Searchable) return;
            stack.Peek().SearchOpen = true;
            // Header theo trạng thái tìm: ô tìm của trang Lệnh nhường chỗ cho ô thật, kính lúp hiện để đóng.
            ApplyHeader(stack.Peek().Page);
            searchInput.Focus();
        }

        internal void CloseSearch()
        {
            if (stack.Count > 0) stack.Peek().SearchOpen = false;
            Build();
            searchRow.Show(false);
            searchButton.EnableInClassList("hub-tool--on", false);
            Query = string.Empty;
            if (stack.Count > 0) ApplyHeader(stack.Peek().Page);
        }

        private void Update()
        {
            if (!IsOpen || stack.Count == 0) return;
            // Trượt vào / ra, chạy về nấc (DebugHubPanel.Motion). Trượt ra xong là Close: panel không còn mở thì thôi frame này.
            TickSheetMotion(Time.unscaledDeltaTime);
            if (!IsOpen) return;
            TickTimers();
            // Xoay máy, ẩn / hiện status bar, đổi cỡ Game view: xếp lại ngăn (qua ngưỡng lưới thì OnWindowSized dựng lại trang).
            KeepSheetPlaced();
            // Rẻ mỗi frame lúc panel mở: so một số nguyên, chỉ gán chữ khi đổi.
            if (TabsShown) RefreshLogBadge(false);
            if (pendingQuery != null)
            {
                if (Time.unscaledTime >= searchDue) Query = pendingQuery;
                return;
            }
            TickLive(Time.unscaledTime);
        }

        /// Nhịp làm mới của trang Live (4 lần/giây) và của RefreshLater. true khi vừa làm mới. Update gọi với giờ thật; test gọi tay.
        internal bool TickLive(float now)
        {
            if (stack.Count == 0 || !IsOpen) return false;
            if (!stack.Peek().Page.Live && !refreshLater) return false;
            if (now < nextRefresh) return false;
            nextRefresh = now + 0.25f;

            // Bỏ nhịp khi người dùng đang **gõ** trong nội dung, hoặc đang giữ pointer trên element của nội dung (nút đang
            // nhấn, slider đang kéo): dựng lại là tháo element đó khỏi panel — mất pointer, cú bấm/kéo đứt. Ô tìm nằm ở
            // header, ngoài vùng dựng lại: chặn theo nó là trang bộ chọn không bao giờ hiện được gợi ý về từ thread nền
            // đúng lúc đang gõ.
            if (LiveRefreshPaused) return false;

            refreshLater = false;
            Refresh();
            return true;
        }

        /// Trang log mở thì danh sách kéo log mới mỗi frame — sau Update để thấy cả log in trong frame này.
        private void LateUpdate() => logView.Tick();

        /// Panel mở = object bật. Màu theme đổi lúc đang mở thì chữ màu đã dựng là màu cũ: xin một nhịp dựng lại. Đang đóng
        /// thì lần mở sau tự dựng lại.
        private void OnEnable() => Palette.Changed += RefreshLater;

        private void OnDisable() => Palette.Changed -= RefreshLater;

        /// Chỉ ô nhập mới là "đang gõ": Button nhận focus ngay lúc bấm và giữ nó sau khi nhả, nên đếm mọi element có focus
        /// là một cú bấm nút trong trang Live làm trang đó hết làm mới cho tới khi focus đi chỗ khác. Focus nằm ở một ô nhập
        /// (TextField, và cả IntegerField/FloatField của widget project) hoặc ở phần chữ bên trong nó.
        private bool TypingInContent()
        {
            var focused = overlay.focusController?.focusedElement as VisualElement;
            return focused != null && scroll.contentContainer.Contains(focused) && focused.InTextInput();
        }

        /// Nhịp Live bỏ qua lượt này: đang gõ, đang giữ pointer trên element của nội dung, có row đang lên cò hoặc đang giữ −/+ (luật
        /// bản uGUI: dựng lại là mất cò / nhả nút).
        internal bool LiveRefreshPaused => TypingInContent() || HoldingPointerInContent() || InlineBusy;

        private bool HoldingPointerInContent()
        {
            var panel = scroll.panel;
            if (panel == null) return false;
            for (var id = 0; id < PointerId.maxPointers; id++)
                if (panel.GetCapturingElement(id) is VisualElement held && scroll.contentContainer.Contains(held)) return true;
            return false;
        }

        /// Xin **một** nhịp dựng lại ở lượt refresh kế tiếp, cho trang không Live. Trang bộ chọn gọi cái này khi còn chờ
        /// gợi ý từ thread nền, và thôi gọi khi kết quả đã về.
        internal void RefreshLater() => refreshLater = true;

        /// Mở panel. Đóng panel không xoá stack nên lần mở sau về đúng page đang xem lúc đóng;
        /// <paramref name="root"/> chỉ dùng khi chưa có gì trong stack.
        internal void Show(DebugPage root)
        {
            if (stack.Count > 0 && IsOpen) SavePageState();
            if (stack.Count == 0) stack.Push(new PageState { Page = root });
            var opening = !IsOpen;
            SetOpen(true);
            PlaceSheet();
            // Mở lại giữa lúc trượt ra: quay đầu từ chỗ đang đứng. Mở từ đóng: trượt vào từ ngoài mép.
            if (SheetClosing)
            {
                var from = MotionStart();
                CancelClosing();
                ForgetSheetDrag();
                PlaceSheet();
                AnimateExtentFrom(from, 0f);
            }
            else if (opening) SlideIn();
            query = stack.Peek().Query;
            Rebuild();
            RestoreScroll(stack.Peek().Scroll);
        }

        /// Về page gốc, bỏ đường đã đi.
        internal void ShowFromRoot(DebugPage root)
        {
            stack.Clear();
            query = string.Empty;
            pendingQuery = null;
            Show(root);
        }

        /// Cho dòng kết quả biết bong bóng ở đâu để đứng cạnh nó (DebugHub gọi một lần lúc Awake; hỏi mỗi lần hiện, bong bóng ẩn thì
        /// dòng về giữa đáy). Không gọi thì luôn ở giữa đáy.
        internal void SetResultAnchor(Func<VisualElement> bubble) => toast.SetBubble(bubble);

        /// Dòng kết quả (test, bộ chụp).
        internal DebugHubToast Toast => toast;

        /// Báo một việc vừa làm (copy, ghim, theo dõi…). **Lỗi luôn hiện**; còn lại chỉ hiện khi người dùng bật "Tất cả" (`hub.results`) —
        /// row / chip loé lên đã là phản hồi. Muốn hiện bất kể cài đặt (kết quả mà người ta xin đọc) thì <see cref="ShowReport"/>.
        public void ShowResult(string text, bool error)
        {
            if (error || ResultLine.All) ShowReport(text, error);
        }

        /// Hiện dòng kết quả không qua cài đặt "Tất cả": lỗi, kết quả của lệnh `.Reports()`, "Đang gửi…". Tự ẩn sau 1,5 s (3 s với lỗi);
        /// không chặn chạm, không bấm được. Ngăn Nửa màn neo Dưới đang mở thì dòng đứng trên mép ngăn.
        internal void ShowReport(string text, bool error)
        {
            LastResult = text ?? string.Empty;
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
            RestoreScroll(0f);
        }

        internal void Pop()
        {
            pendingQuery = null;
            if (stack.Count > 0) stack.Pop();
            if (stack.Count == 0)
            {
                ForgetSheetDrag();
                StopSheetMotion();
                ForgetFocus();
                loweredByBack = false;
                Clear();
                ReleaseWidgets();
                SetOpen(false);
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
            RestoreScroll(0f);
        }

        /// Trang log gọi từ Build của nó: danh sách log thay vùng cuộn của row.
        internal void ShowLog(LogModel model) => logView.Open(model);

        /// Bấm ra ngoài panel: đóng hẳn bất kể đang ở page nào, khác với Pop() (lùi từng bước qua nút back).
        /// Giữ nguyên stack: mở lại là về đúng page đang xem.
        public void Close()
        {
            // Chưa dựng = chưa mở lần nào, không có gì để đóng. DebugHub.Visible = false gọi cả trên máy chưa mở khoá: đừng
            // dựng cả panel chỉ để ẩn nó.
            if (!built) return;
            ForgetSheetDrag();
            StopSheetMotion();
            ForgetFocus();
            loweredByBack = false;
            if (IsOpen) SavePageState();
            Clear();
            ReleaseWidgets();
            SetOpen(false);
        }

        /// Làm mới trang hiện tại: vá tại chỗ trước, cấu trúc đổi mới dựng lại toàn bộ (giữ vị trí cuộn). Trang Live gọi cái
        /// này 4 lần/giây.
        internal void Refresh()
        {
            if (stack.Count == 0 || !IsOpen) return;
            if (TryPatch())
            {
                keepAnchor = null;
                return;
            }
            var offset = VisibleScroll.scrollOffset.y;
            // Đang kéo lố / lò xo đang kéo về (ngoài [0, cuối]): giữ nguyên, không kẹp. RestoreScroll kẹp về biên, nên trang Live
            // giật nội dung về biên giữa cú kéo lố rồi nhảy lại mỗi nhịp (đo trên trang demo: −156 → 0 mỗi 0.25 s).
            var overscrolled = !logView.IsOpen && (offset < 0f || offset > scroll.MaxScroll());
            Rebuild();
            if (!overscrolled)
            {
                RestoreScroll(offset);
                return;
            }
            keepAnchor = null;
            scroll.contentContainer.UnregisterCallback<GeometryChangedEvent>(OnContentSized);
            scroll.scrollOffset = new Vector2(0f, offset);
        }

        /// Bộ đo cuộn vùng nội dung đang hiện (cả trang log) tới t: 0 = đầu, 1 = cuối.
        internal void BenchScroll(float t) => VisibleScroll.ScrollClamped(Mathf.Clamp01(t) * VisibleScroll.MaxScroll());

        /// Vùng cuộn đang hiện: danh sách log khi trang log mở (nó thay vùng row), không thì vùng row.
        private ScrollView VisibleScroll => logView.IsOpen ? logView.ScrollView : scroll;

        /// Mở/đóng là cả hai: GameObject (Update, IsOpen) và element (vẽ, nhận chạm). Đóng thì ẩn chứ không gỡ.
        private void SetOpen(bool open)
        {
            Build();
            // display:none không lấy focus đi: ô tìm của header còn giữ focus thì HubKeyboard tưởng đang gõ, phím toàn cục chết.
            if (!open && overlay.focusController?.focusedElement is VisualElement focused && overlay.Contains(focused)) focused.Blur();
            gameObject.SetActive(open);
            overlay.Show(open);
        }

        private void SavePageState()
        {
            if (stack.Count == 0) return;
            var state = stack.Peek();
            state.Query = pendingQuery ?? query;
            state.Scroll = VisibleScroll.scrollOffset.y;
            pendingQuery = null;
        }

        /// Đặt ngay (đúng khi nội dung giữ chiều cao) và đặt lại ở lần layout kế: nội dung vừa dựng lại thì phải chờ
        /// layout mới biết cao bao nhiêu — đặt trước là bị kẹp về 0.
        /// ponytail: lần layout kế không đổi cỡ thì callback nằm chờ tới lần đổi cỡ sau (trang tự lớn lên) và kéo về
        /// restoreTo; Rebuild kế tiếp ghi đè nó. Thành vấn đề thì huỷ callback khi người dùng cuộn.
        private void RestoreScroll(float offset)
        {
            // Trang log: vị trí là của danh sách log, đặt khi danh sách có chiều cao — LogView lo.
            if (logView.IsOpen)
            {
                logView.Restore(offset);
                return;
            }
            restoreTo = offset;
            scroll.ScrollClamped(offset);
            scroll.contentContainer.UnregisterCallback<GeometryChangedEvent>(OnContentSized);
            scroll.contentContainer.RegisterCallback<GeometryChangedEvent>(OnContentSized);
        }

        private void OnContentSized(GeometryChangedEvent _)
        {
            scroll.contentContainer.UnregisterCallback<GeometryChangedEvent>(OnContentSized);
            // Vừa mở / thu một tiêu đề: giữ tiêu đề đó đứng yên thay vì giữ số px đã cuộn (xem ToggleKeeping).
            if (KeepAnchor()) return;
            scroll.ScrollClamped(restoreTo);
        }

        private void Rebuild()
        {
            if (stack.Count == 0 || !IsOpen) return;
            Build();
            refreshLater = false;
            // Mọi trang đều qua đây: rời trang log thì trả vùng cuộn của row về.
            logView.Close();
            Clear();
            // Sau Clear: row của trang cũ đã tháo khỏi panel (FocusOut, detach của widget chạy xong) rồi mới tới Release,
            // cùng thứ tự với Close().
            BeginWidgets();
            var page = stack.Peek().Page;
            ApplyHeader(page);
            gridBuilt = buildingGrid = GridWanted(page);

            // Chỗ duy nhất mọi trang đi qua, nên cũng là chỗ duy nhất bắt lỗi: folder của game ném (chưa load
            // level, service chưa có) thì trang hiện một dòng lỗi, không dừng giữa chừng.
            try
            {
                BuildContent(page);
                lastBuildError = null;
            }
            catch (Exception exception)
            {
                LogBuildError(exception);
                AddError("Trang này bị lỗi", lastBuildError);
            }
            finally
            {
                buildingGrid = false;
                nextNarrow = false;
            }
            // Ghép sau khi trang dựng xong: Attach* còn sửa row vừa dựng, và chỉ lúc hết trang mới biết row hẹp cuối có bạn không.
            if (gridBuilt) PairNarrowRows();

            // Sau cả lỗi trang: widget của row đã dựng vẫn cần Update, row đã mất vẫn cần Release.
            EndWidgets();
            builtHalf = SheetHalf;
            Builds++;
            // Dòng chọn bằng phím: element mới, khoá cũ (DebugHubPanel.Keys).
            ReapplyFocus();
        }

        /// Trang Live làm mới 4 lần/giây: cùng một lỗi chỉ log một lần. Chung cho lượt vá và dựng lại.
        private void LogBuildError(Exception exception)
        {
            var message = exception.Unwrap().Message;
            if (message != lastBuildError) UnityEngine.Debug.LogException(exception);
            lastBuildError = message;
        }

        /// Header theo trang trên cùng: hai tab ở gốc tab, ‹ + tiêu đề khi sâu hơn; nút; ô tìm; chấm đếm; subtitle — chỉ gán giá trị, dùng
        /// chung cho dựng lại và vá.
        private void ApplyHeader(DebugPage page)
        {
            var searching = page.Searchable && stack.Peek().SearchOpen;
            var tabbed = TabsShown;
            searchRow.Show(searching);
            searchInput.SetValueWithoutNotify(query);
            clearSearch.Show(query.Length > 0);
            searchInput.textEdition.placeholder = page.CommandBar ? "Tìm tất cả lệnh…" : SearchPlaceholder(page.Title);
            title.Show(!tabbed);
            title.text = page.Title;
            tabStrip.Show(tabbed);
            if (tabbed) PaintTabs(page.Tab.Value);
            backButton.Show(stack.Count > 1);
            // Trang Lệnh có ô tìm riêng dưới tab: kính lúp chỉ hiện lúc đang tìm, để đóng ô tìm.
            searchButton.Show(page.Searchable && (!page.CommandBar || searching));
            searchButton.EnableInClassList("hub-tool--on", searching);
            moreButton.Show(tabbed || page.Menu != null);
            PaintKeep(tabbed);
            searchBar.Show(page.CommandBar && !searching);
            searchKeyHint.Show(density == DebugHubDensity.Compact);
            // Gọn: điều khiển trong row (−/+, nút chọn, ô đối số, chip) nhỏ hơn, cho chuột — trên cỡ đã thu của cả hub (PanelSettings).
            window.EnableInClassList("hub-window--compact", density == DebugHubDensity.Compact);
            RefreshLogBadge(true);
            ShowSubtitle(page.Subtitle);
        }

        private string placeholderTitle;
        private string placeholder;

        /// Chữ mờ của ô tìm theo tên trang, ghép lại chỉ khi tên đổi: ApplyHeader chạy mỗi lượt vá (plan 7.5: GC nhịp Live).
        private string SearchPlaceholder(string pageTitle)
        {
            if (placeholder != null && string.Equals(placeholderTitle, pageTitle)) return placeholder;
            placeholderTitle = pageTitle;
            return placeholder = $"Tìm trong {pageTitle}…";
        }

        private void BuildContent(DebugPage page)
        {
            // Trang nhập liệu/xác nhận không bị thay bằng kết quả command search.
            if (string.IsNullOrEmpty(query) || !page.Searchable) page.Build?.Invoke(this);
            else if (page.Search != null) page.Search(this, query);
        }
    }
}
