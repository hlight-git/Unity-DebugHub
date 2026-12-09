using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Trang log trong panel (spec ① §5): ListView ảo hoá — hàng cao cố định, chỉ ~15 hàng thật, gán lại theo chỉ số.
    /// Panel thường dựng mọi row nên không chứa nổi vài nghìn log. Khi trang log mở, danh sách thay vùng cuộn của panel.
    internal sealed class LogView
    {
        internal const float ROW_HEIGHT = 128f;

        /// ListView cần một IList; dữ liệu thật đọc theo chỉ số từ LogModel.RowAt, list này chỉ giữ số phần tử.
        private readonly List<object> items = new();
        private readonly int[] shownCounts = { -1, -1, -1 };
        private DebugHubPanel panel;
        private ScrollView panelScroll;
        private LogModel model;
        private VisualElement bar;
        private ListView list;

        /// ScrollView bên trong ListView — lấy bằng Q<ScrollView>() vì thuộc tính scrollView không chắc public.
        private ScrollView listScroll;
        private Button chipLog;
        private Button chipWarning;
        private Button chipError;
        private Button chipCollapse;
        private Button chipUnity;

        /// "Báo lỗi" cuối thanh lọc: chỉ hiện khi project có kênh báo lỗi (`hub.report`). Báo lỗi là việc chính của tester khi đọc
        /// log, nên nằm ngay đây chứ không chìm trong Công cụ dev.
        private Button chipReport;
        private int reportCheckedAt = -1;
        private Button pill;
        private Label pillLabel;
        private VisualElement empty;
        private Label emptyLabel;
        private Button emptyReset;
        private bool pendingBottom;

        /// Vạch command chờ nhảy tới (model.RevealSeq lúc mở), xử lý ở Tick sau khi kéo log mới về; 0 = không.
        private long pendingReveal;
        private int newRows;
        private int seenVersion = -1;
        private int shownNewRows = -1;
        private int shownEmpty = -1;

        /// Đích cuộn chờ layout (px; float.MaxValue = đáy); âm = không chờ. Danh sách dài ra chỉ có chiều cao sau layout:
        /// đặt trước thì bị kẹp ở chiều cao cũ.
        private float scrollTarget = -1f;
        private bool autoScrolling;

        internal bool IsOpen { get; private set; }
        internal bool PillVisible => pill.Shown();
        internal int NewRows => newRows;
        internal ScrollView ScrollView => listScroll;

        internal const string REPORT_PATH = "hub.report";

        /// Chip "Báo lỗi" (test).
        internal Button ReportButton => chipReport;

        /// Số hàng UI đang gắn dữ liệu — để kiểm ảo hoá giữ ít hàng thật.
        internal int ActiveRowCount
        {
            get
            {
                var count = 0;
                list.Query<LogRowView>().ForEach(row => { if (row.Index >= 0) count++; });
                return count;
            }
        }

        internal void Build(DebugHubPanel owner, VisualElement window, ScrollView scroll)
        {
            panel = owner;
            panelScroll = scroll;

            bar = new VisualElement { name = "LogBar" };
            bar.AddToClassList("log-bar");
            chipLog = Chip("ChipLog", DebugHubIcon.Symbol.Info, "chip--log", () => model.Toggle(LogGroup.Log));
            chipWarning = Chip("ChipWarning", DebugHubIcon.Symbol.Warning, "chip--warning", () => model.Toggle(LogGroup.Warning));
            chipError = Chip("ChipError", DebugHubIcon.Symbol.Error, "chip--error", () => model.Toggle(LogGroup.Error));
            var spacer = new VisualElement();
            spacer.AddToClassList("log-bar__spacer");
            chipUnity = Chip("ChipUnity", null, null, () => model.UnityOnly = !model.UnityOnly, "Unity");
            chipCollapse = Chip("ChipCollapse", DebugHubIcon.Symbol.Collapse, null, () => model.Collapse = !model.Collapse, "Gộp");
            chipReport = Chip("ChipReport", null, "chip--report", OpenReport, "Báo lỗi");
            chipReport.Show(false);
            bar.Add(chipLog);
            bar.Add(chipWarning);
            bar.Add(chipError);
            bar.Add(spacer);
            bar.Add(chipUnity);
            bar.Add(chipCollapse);
            bar.Add(chipReport);
            bar.Show(false);
            window.Insert(window.IndexOf(scroll), bar);

            list = new ListView(items, ROW_HEIGHT, () => new LogRowView(OnRowClicked), (element, index) => Bind((LogRowView)element, index))
            {
                name = "LogList",
                virtualizationMethod = CollectionVirtualizationMethod.FixedHeight,
                selectionType = SelectionType.None,
                unbindItem = (element, _) => ((LogRowView)element).Index = -1,
            };
            list.AddToClassList("log-list");
            listScroll = list.Q<ScrollView>();
            Ui.Scrollable(listScroll);
            listScroll.verticalScroller.valueChanged += _ => OnScrolled();
            listScroll.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => OnListSized());
            list.Show(false);
            window.Insert(window.IndexOf(scroll) + 1, list);

            pill = Ui.NewButton("LogPill", "log-pill", () =>
            {
                model.Follow = true;
                pendingBottom = true;
            });
            pill.Add(new DebugHubIcon(DebugHubIcon.Symbol.Down));
            pill.Add(pillLabel = Ui.NewLabel("log-pill__label"));
            pill.Show(false);
            window.Add(pill);

            empty = new VisualElement { name = "LogEmpty" };
            empty.AddToClassList("log-empty");
            empty.Add(emptyLabel = Ui.NewLabel("log-empty__label"));
            empty.Add(emptyReset = Ui.NewButton("Reset", "log-empty__reset", () =>
            {
                model.ResetFilters();
                // Từ khoá nằm ở ô tìm của header: không đóng nó thì ô vẫn ghi chữ cũ mà danh sách đã bỏ lọc.
                panel.CloseSearch();
            }, "Bỏ lọc"));
            empty.Show(false);
            window.Add(empty);
        }

        /// Panel gọi từ Build của trang log. Không cuộn ở đây: Tick (LateUpdate) cuộn sau khi đã kéo log mới.
        internal void Open(LogModel logModel)
        {
            model = logModel;
            if (!IsOpen)
            {
                IsOpen = true;
                panelScroll.Show(false);
                list.Show(true);
                bar.Show(true);
                seenVersion = shownNewRows = shownEmpty = reportCheckedAt = -1;
                for (var i = 0; i < shownCounts.Length; i++) shownCounts[i] = -1;
            }
            if (model.RevealSeq > 0)
            {
                pendingReveal = model.RevealSeq;
                model.RevealSeq = 0;
                model.Follow = false;
                pendingBottom = false;
            }
            else if (model.Follow) pendingBottom = true;
        }

        internal void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            scrollTarget = -1f;
            panelScroll.Show(true);
            list.Show(false);
            bar.Show(false);
            pill.Show(false);
            empty.Show(false);
        }

        internal void Tick()
        {
            if (!IsOpen || model == null) return;

            var appended = model.Pull();
            // Version lúc dựng lần cuối, so ở đây chứ không đầu Tick: lọc/gộp/xoá chạy từ handler bấm, tức trước LateUpdate.
            var changed = appended > 0 || model.Version != seenVersion;
            seenVersion = model.Version;
            if (changed)
            {
                Resize();
                list.RefreshItems();
                // Bộ ghi bỏ log cũ cắt hàng ở đầu: đang đọc giữa danh sách (không bám đáy) thì lùi vị trí cuộn đúng chừng ấy hàng, để
                // các log đang đọc đứng yên thay vì trôi lên mỗi khi có log mới.
                if (!model.Follow && model.TrimmedRows > 0)
                {
                    autoScrolling = true;
                    try { listScroll.ScrollClamped(listScroll.scrollOffset.y - model.TrimmedRows * ROW_HEIGHT); }
                    finally { autoScrolling = false; }
                }
            }

            // Nhảy tới vạch: các hàng có sẵn (lần mở đầu kéo cả trăm hàng một lúc, phần lớn ở trên vạch) không phải "log mới".
            var revealed = pendingReveal > 0;
            if (revealed) Reveal();

            if (pendingBottom || (changed && model.Follow))
            {
                ScrollToBottom();
                pendingBottom = false;
            }
            else if (revealed) newRows = 0;
            else if (appended > 0) newRows += appended;
            if (model.Follow) newRows = 0;

            for (var group = 0; group < model.Seen.Length; group++) model.Seen[group] = LogRecorder.CountOf((LogGroup)group);
            UpdateChrome();
        }

        private void Resize()
        {
            var count = model.RowCount;
            if (items.Count > count) items.RemoveRange(count, items.Count - count);
            while (items.Count < count) items.Add(null);
        }

        /// Vạch command của lần chạy vừa rồi lên gần đầu khung (chừa một hàng phía trên), viền mint: log nó in ra nằm ngay dưới.
        /// Vạch không còn (bộ ghi đã bỏ, hoặc chưa ghi) thì về đáy như thường.
        private void Reveal()
        {
            var seq = pendingReveal;
            pendingReveal = 0;
            var index = model.IndexOfSeq(seq);
            if (index < 0)
            {
                pendingBottom = true;
                return;
            }
            model.SelectedSeq = seq;
            model.Follow = false;
            ScrollTo(Mathf.Max(0, index - 1) * ROW_HEIGHT);
            list.RefreshItems();
        }

        private void ScrollToBottom()
        {
            model.Follow = true;
            ScrollTo(float.MaxValue);
        }

        /// Đặt ngay (đủ khi danh sách không đổi cao) và giữ làm đích cho lần layout kế. ScrollView tự kẹp về [0, cuối].
        private void ScrollTo(float offset)
        {
            scrollTarget = offset;
            Apply();
        }

        private void Apply()
        {
            autoScrolling = true;
            try { listScroll.ScrollClamped(scrollTarget); }
            finally { autoScrolling = false; }
        }

        /// Danh sách đã cao đúng số hàng của mô hình. Lần layout đầu viewport có cỡ trước content: ScrollView kẹp vị trí
        /// theo content còn 0 và bắn valueChanged — không phải người dùng cuộn, cũng chưa phải lúc đặt đích. Sai số nửa
        /// hàng chứ không 1 pt: màn hẹp hơn 1080 px (pixels-per-point dưới 1) Yoga làm tròn theo pixel, chiều cao lệch
        /// ~1.5 pt — sai số 1 pt thì OnListSized/OnScrolled bỏ qua mãi, bám đáy / thôi bám hỏng ở vài số hàng. Lệch thật
        /// (thiếu/thừa hàng) luôn ≥ một hàng.
        private bool Settled => Mathf.Abs(listScroll.contentContainer.layout.height - items.Count * ROW_HEIGHT) < ROW_HEIGHT * 0.5f;

        private void OnListSized()
        {
            if (!IsOpen || model == null || !Settled) return;
            if (model.Follow) scrollTarget = float.MaxValue;
            if (scrollTarget >= 0f)
            {
                Apply();
                scrollTarget = -1f;
                return;
            }
            // Không có đích chờ mà danh sách đổi cao (lọc, log mới). Ngắn lại thì ListView tự kẹp vị trí ngay lúc
            // RefreshItems — khi chưa Settled nên OnScrolled bỏ qua — còn Elastic thì không kẹp gì. Kẹp về khung và tính
            // lại Follow như người dùng tự cuộn tới đó: bản uGUI ScrollTo(max) rồi onValueChanged bật lại Follow.
            if (listScroll.scrollOffset.y > listScroll.MaxScroll()) listScroll.ScrollClamped(float.MaxValue);
            model.Follow = AtBottom;
        }

        private bool AtBottom => listScroll.verticalScroller.value >= listScroll.verticalScroller.highValue - ROW_HEIGHT * 0.5f;

        /// Panel trả lại chỗ đang đọc khi quay về trang log (lùi từ chi tiết, mở lại panel): danh sách vừa ẩn nên vị
        /// trí đã bị kẹp về 0, đặt lại khi nó có chiều cao. Bám đáy thì Tick lo.
        internal void Restore(float offset)
        {
            if (!model.Follow) ScrollTo(offset);
        }

        private void OnScrolled()
        {
            if (autoScrolling || !IsOpen || model == null || !Settled) return;
            // Người dùng tự cuộn: bỏ đích đang chờ, không thì lần layout sau kéo họ về.
            scrollTarget = -1f;
            model.Follow = AtBottom;
        }

        private void Bind(LogRowView row, int index)
        {
            // ListView gắn hàng cả khi đổi cỡ hay cuộn, có thể trước khi Tick khớp `items` với mô hình vừa ngắn lại (bật Gộp
            // lúc danh sách ẩn rồi mở lại trang): bỏ qua hàng quá cuối, RefreshItems của Tick gắn lại ngay trong frame.
            if (index >= model.RowCount)
            {
                row.Index = -1;
                return;
            }
            var item = model.RowAt(index);
            var isSelected = item != null && item.Entry.Seq == model.SelectedSeq;
            if (row.Index == index && row.Version == model.Version && row.Selected == isSelected) return;
            row.Index = index;
            row.Version = model.Version;
            row.Selected = isSelected;
            if (item == null) row.BindMarker(LogText.Escape(model.NoteText()), false, false);
            else if (item.IsMarker) row.BindMarker(item.MarkerLine, true, isSelected);
            else row.BindEntry(item, model.Query, isSelected, model.Collapse);
        }

        private void OnRowClicked(LogRowView row)
        {
            if (row.Index == 0)
            {
                if (model.Cleared) model.Unclear();
                return;
            }
            var item = model.RowAt(row.Index);
            if (item == null || item.IsMarker) return;
            panel.Push(LogDetailPage.For(model, item));
        }

        /// Chỉ gán chữ khi con số đổi: trang đang mở mà không có log mới thì không cấp phát gì mỗi frame.
        private void UpdateChrome()
        {
            SetChip(chipLog, 0, model.IsShown(LogGroup.Log), model.Count(LogGroup.Log));
            SetChip(chipWarning, 1, model.IsShown(LogGroup.Warning), model.Count(LogGroup.Warning));
            SetChip(chipError, 2, model.IsShown(LogGroup.Error), model.Count(LogGroup.Error));
            chipCollapse.EnableInClassList("chip--off", !model.Collapse);
            // Chưa có log native (Editor) thì không có gì để lọc: ẩn chip, khỏi thành nút chết. Đang bật thì luôn hiện.
            var chipShown = model.HasNative || model.UnityOnly;
            if (chipUnity.Shown() != chipShown) chipUnity.Show(chipShown);
            chipUnity.EnableInClassList("chip--off", !model.UnityOnly);
            // Tra registry chỉ khi nó đổi (Version), không mỗi frame.
            if (reportCheckedAt != DebugRegistry.Version)
            {
                reportCheckedAt = DebugRegistry.Version;
                chipReport.Show(DebugRegistry.Find(REPORT_PATH, 0, out _));
            }

            var showPill = newRows > 0 && !model.Follow;
            if (pill.Shown() != showPill) pill.Show(showPill);
            if (showPill && shownNewRows != newRows)
            {
                shownNewRows = newRows;
                pillLabel.text = $"{LogText.Count(newRows)} log mới";
            }

            // 0 = có hàng log, 1 = chưa có log nào, 2 = có log nhưng bộ lọc ẩn hết, 3 = đã Xoá, chưa có log mới (Total không đếm log
            // đã ẩn). Đếm hàng log chứ không RowCount: vạch lệnh không bị lọc, còn một vạch là bản uGUI coi như "có hàng" và mất nút
            // Bỏ lọc (ảnh mốc 13d). Ca 3 không có Bỏ lọc: dòng ghi chú đầu danh sách đã có "hiện lại".
            var state = model.EntryRowCount > 0 ? 0 : model.Total > 0 ? 2 : model.Cleared ? 3 : 1;
            if (state == shownEmpty) return;
            shownEmpty = state;
            empty.Show(state != 0);
            emptyLabel.text = state == 1 ? "Chưa có log" : state == 3 ? "Đã xoá – chưa có log mới" : "Không có log khớp bộ lọc";
            emptyReset.Show(state == 2);
        }

        /// Form báo lỗi (thư mục `hub.report` của project), chồng lên trang log: ‹ là về log.
        private void OpenReport()
        {
            if (!DebugRegistry.Find(REPORT_PATH, 0, out var entry) || entry.Node is not FolderNode folder) return;
            panel.Push(NodeRenderer.FolderPage(folder, (node, values) => NodeRenderer.RunInspect(panel, node, values)));
        }

        private void SetChip(Button chip, int slot, bool on, int count)
        {
            chip.EnableInClassList("chip--off", !on);
            if (shownCounts[slot] == count) return;
            shownCounts[slot] = count;
            chip.Q<Label>().text = LogText.Count(count);
        }

        private static Button Chip(string name, DebugHubIcon.Symbol? symbol, string kind, System.Action onClick, string text = null)
        {
            var chip = Ui.NewButton(name, "chip", onClick);
            if (kind != null) chip.AddToClassList(kind);
            if (symbol.HasValue) chip.Add(new DebugHubIcon(symbol.Value));
            chip.Add(Ui.NewLabel("chip__label", text ?? "0"));
            return chip;
        }
    }
}
